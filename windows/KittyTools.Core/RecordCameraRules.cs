// 录屏叠加摄像头的纯规则（PLAN-v52，照 mac Screenshot/RecordCamera.swift、ScreenRecorder.swift 的 cameraAllowed / deniedNotice；期望值照 mac 单测）：
// 小窗三档多大、默认摆在录制区域的右下角（压着录制条 / 控制条 / 按键胶囊就往上抬）、拖出屏幕夹回来、换大小按中心、悬停控件放哪；
// 挑哪个摄像头、画面读多大、开不起来算哪一种、系统隐私设置让不让用、授权不够时怎么说；
// 录单个窗口时小窗画到画面的哪里（WGC 只抓那扇窗口，小窗不在里面，得自己画进去）。
// 坐标是物理像素、原点左上（mac 是点、原点左下）；写着 Dip 的乘那块屏的缩放。
namespace KittyTools.Core;

/// <summary>小窗的三档（mac RecordCamera.Size）；设置里存 small / medium / large，和 mac 同一个键、同样的值。</summary>
public enum CameraSize
{
    Small,
    Medium,
    Large,
}

/// <summary>开一次摄像头的结果（mac RecordCamera.Start）。</summary>
public enum CameraStart
{
    /// <summary>开起来了。</summary>
    Live,
    /// <summary>系统的隐私设置不让用。</summary>
    NoAccess,
    /// <summary>这台电脑没有摄像头。</summary>
    NoCamera,
    /// <summary>有摄像头，这会儿开不了（被别的程序独占、驱动出错）：开关不动，下次再试。</summary>
    Unavailable,
}

/// <summary>系统「隐私和安全性 › 相机」让不让这个程序用（桌面程序没有「还没问过」这一态）。</summary>
public enum CameraAccess
{
    Allowed,
    /// <summary>整页关着：「相机访问」或「让应用访问你的相机」。</summary>
    Denied,
    /// <summary>只有最下面那个「允许桌面应用访问你的相机」关着。</summary>
    DeniedForDesktopApps,
}

/// <summary>系统列出来的一路画面：第几组、组里第几路；是不是彩色的（红外、深度那几路不要）、是不是预览流、装在屏幕这一面还是背面。</summary>
public readonly record struct CameraSource(int Group, int Index, bool Color, bool Preview, bool Front, bool Back);

public static class RecordCameraRules
{
    /// <summary>默认位置离区域右边、底边（和要让开的东西）多远。</summary>
    public const double MarginDip = 24;

    /// <summary>悬停控件离小窗多远。</summary>
    public const double ControlsGapDip = 8;

    /// <summary>指针离开小窗和控件后等多久再收控件（从小窗挪到控件要经过中间的空隙）。</summary>
    public const int HideControlsMs = 400;

    /// <summary>
    /// 读画面时短边最多多少像素：大号在 200% 缩放的屏上直径 520，够一比一（再高的缩放放大一点点，摄像头的画面看不出来）；
    /// 再大就是白拷——每秒 30 帧，1280 × 720 要搬 110 MB，960 × 540 是 62 MB。
    /// </summary>
    public const int ReadShortSide = 540;

    /// <summary>开着却这么久没有新画面就当断开了（有的驱动拔掉时不报错；暗处最慢也有每秒几帧）。</summary>
    public const int StalledMs = 5000;

    public static double Diameter(CameraSize size) => size switch
    {
        CameraSize.Small => 120,
        CameraSize.Large => 260,
        _ => 180,
    };

    /// <summary>设置里存的值；认不出的按中号。</summary>
    public static CameraSize Parse(string? value) => value switch
    {
        "small" => CameraSize.Small,
        "large" => CameraSize.Large,
        _ => CameraSize.Medium,
    };

    public static string Key(CameraSize size) => size switch
    {
        CameraSize.Small => "small",
        CameraSize.Large => "large",
        _ => "medium",
    };

    public static string Title(CameraSize size) => size switch
    {
        CameraSize.Small => T("小号"),
        CameraSize.Large => T("大号"),
        _ => T("中号"),
    };

    // ---- 摆位

    /// <summary>
    /// 默认位置（mac defaultFrame）：区域和可见区（工作区）相交的那块的右下角，离右边、底边各 margin（整屏录制 = 工作区，躲开任务栏）；
    /// 压着 avoid 里的东西（框选时的录制条，录制时的控制条、按键胶囊）就抬到它上面 margin 处，抬了又压着别的再抬；
    /// 区域比小窗还小时照样右下角对齐、往左上伸出去。最后整个夹进可见区。
    /// </summary>
    public static PixelRect DefaultFrame(int diameter, PixelRect region, WorkArea visible, int margin, IReadOnlyList<PixelRect>? avoid = null)
    {
        var right = Math.Min(region.Right, visible.Right);
        var bottom = Math.Min(region.Bottom, visible.Bottom);
        if (right <= Math.Max(region.X, visible.Left) || bottom <= Math.Max(region.Y, visible.Top))
        {
            // 区域整个在可见区外面（只框了任务栏）：按区域自己算，下面夹回来
            (right, bottom) = (region.Right, region.Bottom);
        }

        var frame = new PixelRect(right - margin - diameter, bottom - margin - diameter, diameter, diameter);
        var blockers = avoid ?? Array.Empty<PixelRect>();
        for (var round = 0; round < blockers.Count; round++)
        {
            int? top = null;
            foreach (var blocker in blockers)
            {
                if (Overlaps(blocker, frame) && blocker.Y < (top ?? int.MaxValue))
                {
                    top = blocker.Y;
                }
            }

            if (top is not { } lift)
            {
                break;
            }

            frame = frame with { Y = lift - margin - diameter };
        }

        return MonitorLayout.Clamp(frame, visible);
    }

    /// <summary>
    /// 拖完夹回来（mac clamped）：整个小窗留在一块屏里——中心落在的那块，不在任何屏上就挑离中心最近的那块；没有屏原样。
    /// </summary>
    public static PixelRect Clamped(PixelRect frame, IReadOnlyList<WorkArea> screens)
    {
        var x = frame.X + frame.Width / 2.0;
        var y = frame.Y + frame.Height / 2.0;
        WorkArea? home = null;
        var nearest = double.MaxValue;
        foreach (var screen in screens)
        {
            var dx = Math.Max(Math.Max(screen.Left - x, 0), x - screen.Right);
            var dy = Math.Max(Math.Max(screen.Top - y, 0), y - screen.Bottom);
            var distance = dx * dx + dy * dy;
            if (distance < nearest)
            {
                nearest = distance;
                home = screen;
            }
        }

        return home is { } area ? MonitorLayout.Clamp(frame, area) : frame;
    }

    /// <summary>按中心换成 diameter 的大小（mac resized）。</summary>
    public static PixelRect Resized(PixelRect frame, int diameter) => new(
        (int)Math.Round(frame.X + frame.Width / 2.0 - diameter / 2.0),
        (int)Math.Round(frame.Y + frame.Height / 2.0 - diameter / 2.0),
        diameter, diameter);

    /// <summary>悬停控件的左上角（mac controlsOrigin）：小窗正下方居中、隔 gap；下面放不下（出了那块屏的底）放上面；左右夹进屏。</summary>
    public static (int X, int Y) ControlsOrigin(int width, int height, PixelRect bubble, WorkArea screen, int gap)
    {
        var below = bubble.Bottom + gap;
        var y = below + height <= screen.Bottom ? below : bubble.Y - gap - height;
        var x = (int)Math.Round(bubble.X + bubble.Width / 2.0 - width / 2.0);
        return (Math.Clamp(x, screen.Left, Math.Max(screen.Left, screen.Right - width)), y);
    }

    /// <summary>点在圆里（四周留给投影的那一圈不算小窗）。</summary>
    public static bool Hits(PixelRect circle, int x, int y)
    {
        var radius = circle.Width / 2.0;
        var dx = x + 0.5 - (circle.X + radius);
        var dy = y + 0.5 - (circle.Y + radius);
        return dx * dx + dy * dy <= radius * radius;
    }

    /// <summary>
    /// 按键胶囊最宽时占的那一条（录着「显示按键」时小窗要让开它；同 WgcEffects 画的位置：水平居中、离底边 16）。
    /// 胶囊按视频的像素画：outputWidth 是视频多宽，「标准」清晰度缩过的，放回屏幕上按比例大一圈。
    /// </summary>
    public static PixelRect KeycapBand(PixelRect region, int outputWidth)
    {
        var zoom = outputWidth <= 0 ? 1 : (double)region.Width / outputWidth;
        var width = (int)Math.Round(Math.Max(0, RecordingOverlay.KeycapWidth(RecordingOverlay.LongestKeycap, outputWidth)) * zoom);
        return new PixelRect(
            region.X + (region.Width - width) / 2,
            region.Bottom - (int)Math.Round((RecordingOverlay.KeycapHeight + RecordingOverlay.KeycapBottom) * zoom),
            width, (int)Math.Round(RecordingOverlay.KeycapHeight * zoom));
    }

    // ---- 画面

    /// <summary>
    /// 小窗画到视频的哪里（录单个窗口，和截屏那一下小窗让开时）：frame 是小窗此刻在屏幕上的框，source 是被录的那一块在屏幕上的框
    /// （窗口的可见边框 / 选区），content 是抓到的那一帧多大，output 是视频多大。帧和视频不一样大时等比缩放、居中（同 WgcScaler.Draw）。
    /// </summary>
    public static RectD InVideo(PixelRect frame, PixelRect source, int contentWidth, int contentHeight, int outputWidth, int outputHeight)
    {
        if (contentWidth <= 0 || contentHeight <= 0)
        {
            return default;
        }

        var scale = Math.Min((double)outputWidth / contentWidth, (double)outputHeight / contentHeight);
        var left = (outputWidth - contentWidth * scale) / 2;
        var top = (outputHeight - contentHeight * scale) / 2;
        return new RectD(
            left + (frame.X - source.X) * scale, top + (frame.Y - source.Y) * scale, frame.Width * scale, frame.Height * scale);
    }

    /// <summary>读画面的大小：短边封顶 <see cref="ReadShortSide"/>、等比、取偶数；本来就小的原样。</summary>
    public static (int Width, int Height) ReadSize(int width, int height)
    {
        var shortSide = Math.Min(width, height);
        return shortSide <= ReadShortSide
            ? RecordingPipeline.EvenSize(width, height)
            : RecordingPipeline.EvenSize(
                (int)Math.Round((double)width * ReadShortSide / shortSide), (int)Math.Round((double)height * ReadShortSide / shortSide));
    }

    /// <summary>画面里取哪一块铺满圆（正中的正方形，mac resizeAspectFill）。</summary>
    public static RectD SquareCrop(int width, int height)
    {
        var side = Math.Min(width, height);
        return new RectD((width - side) / 2.0, (height - side) / 2.0, side, side);
    }

    /// <summary>
    /// 用哪个摄像头：只要彩色的（带红外的笔记本会多列一路）；先挑装在屏幕这一面的，再是外接的（系统说不出在哪一面），背面的垫底；
    /// 同一个里先用预览流。一样的按系统列出来的先后。没有彩色的是 null（没有摄像头）。
    /// </summary>
    public static CameraSource? Pick(IEnumerable<CameraSource> sources)
    {
        CameraSource? best = null;
        var top = -1;
        foreach (var source in sources)
        {
            var score = (source.Front ? 4 : source.Back ? 0 : 2) + (source.Preview ? 1 : 0);
            if (source.Color && score > top)
            {
                (best, top) = (source, score);
            }
        }

        return best;
    }

    // ---- 授权和开不起来

    /// <summary>
    /// 注册表里系统记的三个值（ConsentStore\webcam：整台电脑的、这个用户的、桌面程序的；「Deny」= 关着，读不到当开着）。
    /// </summary>
    public static CameraAccess Access(string? machine, string? user, string? desktopApps)
    {
        static bool Off(string? value) => string.Equals(value, "Deny", StringComparison.OrdinalIgnoreCase);
        return Off(machine) || Off(user) ? CameraAccess.Denied : Off(desktopApps) ? CameraAccess.DeniedForDesktopApps : CameraAccess.Allowed;
    }

    /// <summary>
    /// 开摄像头时抛出来的错误算哪一种：拒绝访问 = 没授权；MF_E_NO_CAPTURE_DEVICES_AVAILABLE、MF_E_NOT_FOUND = 没有摄像头；
    /// 别的（0xC00D3704 被别的程序占着、驱动出错……）都是这会儿开不了。
    /// </summary>
    public static CameraStart Failure(int hresult) => unchecked((uint)hresult) switch
    {
        0x80070005 => CameraStart.NoAccess,
        0xC00DABE0 or 0xC00D36D5 => CameraStart.NoCamera,
        _ => CameraStart.Unavailable,
    };

    /// <summary>
    /// 开录前授权不够时的那条提示（mac deniedNotice；Windows 显示按键不要授权，只有麦克风和摄像头）：两样都没拿到并成一条
    /// ——提示是一条顶一条，各说各的话前一条看不到。都拿到了是 null。
    /// </summary>
    public static (string Title, string Detail)? DeniedNotice(bool microphone, bool camera) => (microphone, camera) switch
    {
        (false, false) => null,
        (true, false) => (T("没有麦克风授权"), T("这段录屏不带麦克风")),
        (false, true) => (T("没有摄像头授权"), T("这段录屏不带摄像头")),
        _ => (T("没有麦克风和摄像头授权"), T("这段录屏不带麦克风和摄像头")),
    };

    /// <summary>录制中在控制条上打开、系统却不让用时，去哪里放开（mac「在系统设置里允许后再打开」；Windows 说清是哪一个开关）。</summary>
    public static string AllowHint(CameraAccess access) => access == CameraAccess.DeniedForDesktopApps
        ? T("在 设置 › 隐私和安全性 › 相机 里打开「允许桌面应用访问你的相机」")
        : T("在 设置 › 隐私和安全性 › 相机 里允许后再打开");

    private static bool Overlaps(PixelRect one, PixelRect other)
        => one.X < other.Right && other.X < one.Right && one.Y < other.Bottom && other.Y < one.Bottom;
}
