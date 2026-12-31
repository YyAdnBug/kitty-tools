// 截完一键贴进 App（PLAN-v63，mac 9a833139 Screenshot/ShotPaste.swift）：工具栏上的「贴进 App」= 拷贝 + 切到那个程序的窗口 + 替用户按 Ctrl+V。
// 第一次点先选（▾ 里列着：贴过的在前，再是屏幕上从前到后的窗口是谁的，最后是最小化的、在别的桌面上的），选过就记住：
// 钮换成那个程序的图标，以后点一下直接贴。没有设置、不记你用过哪些程序：只存自己贴过的那几个（Settings.ScreenshotPasteApps，这台电脑自己的）。
// 贴之前认准了才按：那个程序真到了前台、有接键盘的窗口、剪贴板里还是这张图；等不到就只留在剪贴板里，提示说一声。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static class ShotPaste
{
    /// <summary>一个能贴的程序：记住它用的编号、它最靠前的那扇窗口（名字、取图标的键也在里面）。</summary>
    internal sealed record Target(string Id, SwitcherEntry Window);

    /// <summary>
    /// 能贴的程序（mac targets）：开着窗口的，去掉我们自己和资源管理器（往文件夹里贴图不如存储；往桌面上贴也是）。
    /// 编号是 exe 名（装在带版本号的文件夹里的程序，升级以后还认得），商店应用是它的应用编号。
    /// </summary>
    public static List<Target> Targets()
    {
        var own = Environment.ProcessPath?.ToLowerInvariant();
        var found = new Dictionary<string, Target>(StringComparer.OrdinalIgnoreCase);
        var shown = new List<string>();
        var others = new List<string>();
        // 从上到下，最小化的、在别的桌面上的排在后面：一个程序取它露着的那扇
        foreach (var window in OpenWindows.List(Array.Empty<string>()).OrderBy(window => window.State == SwitcherState.Shown ? 0 : 1))
        {
            var id = window.App.StartsWith("aumid:", StringComparison.Ordinal) ? window.App : Path.GetFileName(window.App);
            if (window.App == own || window.App.StartsWith("pid:", StringComparison.Ordinal) || id.Length == 0 || id == "explorer.exe" ||
                !found.TryAdd(id, new Target(id, window)))
            {
                continue;
            }

            (window.State == SwitcherState.Shown ? shown : others).Add(id);
        }

        return ShotPasteRules.Order(Remembered, shown, others).Select(id => found[id]).ToList();
    }

    private static IReadOnlyList<string> Remembered => SettingsService.Current.ScreenshotPasteApps ?? new List<string>();

    /// <summary>点一下就贴的那个：上次贴过、还开着的。</summary>
    public static Target? Preferred(IEnumerable<Target> targets)
    {
        var byId = targets.ToDictionary(target => target.Id, StringComparer.OrdinalIgnoreCase);
        return Remembered.Select(id => byId.GetValueOrDefault(id)).FirstOrDefault(target => target is not null);
    }

    public static void Remember(Target target)
    {
        SettingsService.Current.ScreenshotPasteApps = ShotPasteRules.Remember(target.Id, Remembered);
        SettingsService.Save();
    }

    /// <summary>
    /// 图已经在剪贴板里、遮罩也收了：切到它、等它到了前台，按 Ctrl+V（mac paste + pasteShot）。贴不成时图还在剪贴板里，说一声怎么自己贴。
    /// ponytail: 只等到它的窗口在前台，不管光标在不在输入框里（聊天程序切回来时一般就在上次那个输入框）；有人说贴不进去再读焦点元素。
    /// </summary>
    public static async Task PasteAsync(Target target)
    {
        var window = target.Window.Id;
        OpenWindows.Focus(window);
        var pid = Foreground.PidOf(new HWND(window));
        var outcome = "not-ready";
        if (Foreground.IsProcessElevated(pid) && !Foreground.IsProcessElevated((uint)Environment.ProcessId))
        {
            outcome = "admin-blocked";
        }
        else
        {
            var deadline = Environment.TickCount64 + 2000;
            // 连着三次都在前台才按：刚切过来的那一下，键盘可能还没到
            for (var ready = 0; Environment.TickCount64 < deadline;)
            {
                ready = OpenWindows.Find(new[] { target.Window }, (IntPtr)Foreground.Get()) is null ? 0 : ready + 1;
                if (ready == 3)
                {
                    // 剪贴板换成别的了就不按（延迟画的那一份被读走时号会变，所以看主人是不是还是我们，不比号）
                    outcome = Foreground.IsOurs(PInvoke.GetClipboardOwner()) && Keyboard.SendCtrlV() ? "pasted" : outcome;
                    break;
                }

                await Task.Delay(40);
            }
        }

        Log.Info($"screenshot.paste to={Log.Exe(target.Id)} result={outcome}");
        if (outcome != "pasted")
        {
            NoticeHost.Show(
                T("已拷贝，按 Ctrl+V 粘贴"),
                outcome == "admin-blocked" ? T("目标窗口以管理员身份运行，请手动粘贴") : T("没等到那个 App 的窗口"), NoticeTone.Warning);
        }
    }
}
