// 晾衣绳的动作（PLAN-v42 R218，照 mac Screenshot/ClotheslineMotion.swift，2026-12-09 重做第 1 批，参数照 mac 那组）：纯函数，配单测 ClotheslineTests。
// 绳子本身是一条静止的弧线（ClotheslineLayout），动全在几根弹簧上：
// ① 每张卡是挂在夹子上的小摆（块 4 复查 C2 补上）：角度是一根阻尼弹簧，挂上来时起摆、拷贝时轻晃、沿绳子滑到新位置时被横向加速度带着晃、
//    出来到位时左右交替晃一下。摆着的那一两秒卡片画进分层窗口里转（ClotheslineLayer），静下来换回不透明的小窗——所以 Windows 静止时停在 0，
//    不停在 mac 那一点小歪上（小窗转不了，MAC-DIFF）；
// ② 卡片换了位置（取下一张、别的补位、固定的挪到最左）沿绳子滑过去（mac 的 slide 弹簧，glide 那么快、几乎不冲过头）；
// ③ 卡片挂上来 / 取下，绳子那儿鼓一个包（高斯形状 × sin 包络，两端钉死）往下压 / 往上弹；
// ④ 出来是受重力往下掉，到位那一刻整根往下一沉再弹回（同样是弹簧）。
// 全都静下来就算停（调用方停掉逐帧，Whisker §8：不能有常驻的循环动画）。坐标是 DIP、原点在这一排左上、y 向下；
// 角度是弧度、顺时针为正（绕夹子转，卡片下沿往左摆是正）。Windows 记的是卡片左边的 x（mac 记夹子那一点，差一个不变的量）。
namespace KittyTools.Core;

public sealed class ClotheslineMotion
{
    // ---- 参数（同 mac）

    /// <summary>卡片落上来那一下往下砸多少（DIP）、那一个包多宽（高斯的 σ）、弹回来的快慢。</summary>
    public const double Dip = 10;

    public const double BumpWidth = 95;

    public const double RopePeriod = 0.5;

    public const double RopeDamping = 0.3;

    /// <summary>取下时那儿往上弹（砸下去的这么多倍）。</summary>
    public const double ReleaseLift = 0.6;

    /// <summary>出来时的重力（DIP/秒²）；到位时整排一沉多少、弹回来的快慢。</summary>
    public const double Gravity = 3600;

    public const double Sink = 10;

    public const double SinkPeriod = 0.42;

    public const double SinkDamping = 0.28;

    /// <summary>沿那一排滑到新位置：和 glide 一样快，几乎不冲过头。</summary>
    public const double SlidePeriod = 0.35;

    public const double SlideDamping = 0.9;

    /// <summary>积分步长（最快的弹簧周期 0.35 s，1/240 s 一步稳定）、一帧最多算多长（卡了很久之后别一口气补一大串）。</summary>
    public const double Step = 1.0 / 240;

    public const double MaxFrame = 1.0 / 20;

    /// <summary>
    /// 挂上来时第一下摆多大（mac swingMax / swingFloor：横向速度 200 以上给满，再慢也给八成；Windows 不飞过来，横向速度是 0，就是八成 9.6°）。
    /// </summary>
    public const double SwingMax = 12 * Math.PI / 180;

    public const double SwingFloor = 0.8;

    /// <summary>摆一下多久、阻尼比（0.33：摆两三下，一秒多就看不出动了）。</summary>
    public const double SwingPeriod = 0.8;

    public const double SwingDamping = 0.33;

    /// <summary>从 0 起、带着初速度 v 摆，有阻尼时第一下只到 v / ω 的这么多（ζ = 0.33 时约 0.65）：起摆的初速度除以它，第一下就是要的那么大。</summary>
    public static readonly double FirstPeak = FirstPeakOf(SwingDamping);

    /// <summary>离静止角最多偏多少：滑得很猛时也不会翻过去。</summary>
    public const double SwingLimit = 0.3;

    /// <summary>拷贝时轻晃一下。</summary>
    public const double CopyNudge = 3 * Math.PI / 180;

    /// <summary>出来到位时每张卡晃多少（左右交替，按编号在这个范围里取：同一张每次一样）。</summary>
    public const double LandNudgeLow = 2 * Math.PI / 180;

    public const double LandNudgeHigh = 3.5 * Math.PI / 180;

    /// <summary>摆长（夹子到卡片中心）和「沿绳子滑过去被带着晃」的系数。</summary>
    public const double Pivot = 52;

    public const double Coupling = 0.04;

    /// <summary>一根阻尼弹簧：Value 往 target 回（给周期和阻尼比，半隐式欧拉一步）。</summary>
    public struct Spring
    {
        public double Value;
        public double Velocity;

        public Spring(double value, double velocity = 0)
        {
            Value = value;
            Velocity = velocity;
        }

        /// <summary>走一步，返回这一步的加速度（「沿绳子滑过去被带着晃」用它）；force 是另加的加速度。</summary>
        public double Advance(double h, double target, double period, double damping, double force = 0)
        {
            var omega = 2 * Math.PI / period;
            var acceleration = -omega * omega * (Value - target) - 2 * damping * omega * Velocity + force;
            Velocity += acceleration * h;
            Value += Velocity * h;
            return acceleration;
        }

        public readonly bool Still(double target, double distance, double speed)
            => Math.Abs(Value - target) < distance && Math.Abs(Velocity) < speed;
    }

    private sealed class Card
    {
        public Spring X;
        public double Target;

        /// <summary>绕夹子的角度（往 0 回：Windows 静止时不歪）。</summary>
        public Spring Angle;
    }

    private sealed class Bump
    {
        public double X;
        public int Segment;
        public Spring Depth;
    }

    private readonly Dictionary<string, Card> _cards = new();
    private readonly List<Bump> _bumps = new();
    private Spring _sinking;

    /// <summary>正在往下掉：离到位还有多高（DIP，往上为正）、下落速度。null = 没在掉。</summary>
    private (double Height, double Speed)? _fall;

    // ---- 摆上、拿掉

    /// <summary>摆上一张：新的直接静止在排好的位置；已经在的只换目标，沿那一排滑过去。</summary>
    public void Place(string id, double target)
    {
        if (_cards.TryGetValue(id, out var card))
        {
            card.Target = target;
            return;
        }

        _cards[id] = new Card { X = new Spring(target), Target = target };
    }

    /// <summary>直接摆到目标上（不滑）：换了一边的（固定的挪到最左）不横穿整块屏。</summary>
    public void Snap(string id)
    {
        if (_cards.TryGetValue(id, out var card))
        {
            card.X = new Spring(card.Target);
        }
    }

    /// <summary>只留这几张（取下的、挂不下的拿掉）。</summary>
    public void Keep(IReadOnlyCollection<string> ids)
    {
        foreach (var id in _cards.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            _cards.Remove(id);
        }
    }

    /// <summary>
    /// 接住一张（mac catchCard）：卡片落在 x（左边）、正着开始摆，绳子在夹子那一点 pin 往下砸一下（mac 砸的是夹子落的那一点，不是卡片左边）。
    /// velocityX / velocityY 是飞过来那张落到时的速度（DIP / 秒，y 向下）：横向 200 以上摆满 SwingMax、再慢也给八成，往左飞来往左摆；
    /// 往下的速度 / 300 夹在 0.5…1 定砸多深。不飞的（GIF、关了动画效果、录屏开着时挂上的）速度是 0：往右摆八成、按最小的一半砸。
    /// </summary>
    public void Catch(string id, double x, double pin, int segment, double velocityX = 0, double velocityY = 0)
    {
        var omega = 2 * Math.PI / SwingPeriod;
        var swing = SwingMax * Math.Clamp(Math.Abs(velocityX) / 200, SwingFloor, 1);
        _cards[id] = new Card
        {
            X = new Spring(x), Target = x, Angle = new Spring(0, (velocityX < 0 ? 1 : -1) * swing * omega / FirstPeak),
        };
        var rope = 2 * Math.PI / RopePeriod;
        var blow = Math.Clamp(velocityY / 300, 0.5, 1);
        _bumps.Add(new Bump { X = pin, Segment = segment, Depth = new Spring(0, Dip * rope * blow) });
    }

    /// <summary>轻晃一下（拷贝）：给角速度一个冲量，摆起来大约 angle 那么大（mac nudge）。</summary>
    public void Nudge(string id, double angle)
    {
        if (_cards.TryGetValue(id, out var card))
        {
            card.Angle.Velocity += angle * 2 * Math.PI / SwingPeriod;
        }
    }

    /// <summary>取下：那儿往上一弹（卡片自己的离场是窗口往下坠，不在这里）。</summary>
    public void Release(double x, int segment)
    {
        var rope = 2 * Math.PI / RopePeriod;
        _bumps.Add(new Bump { X = x, Segment = segment, Depth = new Spring(0, -Dip * rope * ReleaseLift) });
    }

    /// <summary>从 height 那么高（屏幕顶边上面藏着）开始受重力往下掉。</summary>
    public void StartFalling(double height) => _fall = (Math.Max(height, 0), 0);

    // ---- 读

    /// <summary>整排还在上面多高（DIP，往上为正；没在掉是 0）。</summary>
    public double Lifted => _fall?.Height ?? 0;

    public double? X(string id) => _cards.TryGetValue(id, out var card) ? card.X.Value : null;

    /// <summary>这张此刻绕夹子转了多少（弧度，顺时针为正）。</summary>
    public double Angle(string id) => _cards.TryGetValue(id, out var card) ? card.Angle.Value : 0;

    /// <summary>这张还在摆（角度没回到 0、或者还有角速度）：调用方据此把它画进分层窗口里转，停了换回小窗。</summary>
    public bool Swinging(string id) => _cards.TryGetValue(id, out var card) && !card.Angle.Still(0, 0.0005, 0.005);

    public int Count => _cards.Count;

    public int BumpCount => _bumps.Count;

    /// <summary>那一排在 x 处此刻被压下去多少（DIP，往下为正）：这一段上的几个包 + 整排一沉。from / to 是这一段的两端（两端钉死）。</summary>
    public double Offset(double x, int segment, double from, double to)
    {
        var length = to - from;
        if (length <= 0)
        {
            return 0;
        }

        var t = Math.Clamp((x - from) / length, 0, 1);
        var offset = _sinking.Value * 4 * t * (1 - t);
        var ends = Math.Sin(Math.PI * t);
        foreach (var bump in _bumps)
        {
            if (bump.Segment != segment)
            {
                continue;
            }

            var distance = (x - bump.X) / BumpWidth;
            offset += bump.Depth.Value * Math.Exp(-distance * distance) * ends;
        }

        return offset;
    }

    /// <summary>全都静下来了（调用方据此停掉逐帧）。</summary>
    public bool IsAtRest
        => _fall is null && _bumps.Count == 0 && _sinking.Still(0, 0.02, 0.2) &&
           _cards.Values.All(card => card.X.Still(card.Target, 0.05, 0.5) && card.Angle.Still(0, 0.0005, 0.005));

    // ---- 走

    /// <summary>走 dt 秒（按真过去的时间走，帧率掉了也一样快；一帧最多补 MaxFrame）。</summary>
    public void Advance(double dt)
    {
        var left = Math.Clamp(dt, 0, MaxFrame);
        while (left > 1e-9)
        {
            var h = Math.Min(Step, left);
            left -= h;
            AdvanceOnce(h);
        }

        _bumps.RemoveAll(bump => Math.Abs(bump.Depth.Value) < 0.02 && Math.Abs(bump.Depth.Velocity) < 0.2);
    }

    private void AdvanceOnce(double h)
    {
        if (_fall is { } falling)
        {
            var speed = falling.Speed + Gravity * h;
            var height = falling.Height - speed * h;
            if (height <= 0)
            {
                _fall = null;
                Land(speed);
            }
            else
            {
                _fall = (height, speed);
            }
        }

        foreach (var bump in _bumps)
        {
            bump.Depth.Advance(h, 0, RopePeriod, RopeDamping);
        }

        _sinking.Advance(h, 0, SinkPeriod, SinkDamping);
        foreach (var card in _cards.Values)
        {
            var pull = card.X.Advance(h, card.Target, SlidePeriod, SlideDamping);
            card.Angle.Advance(h, 0, SwingPeriod, SwingDamping, -Coupling * pull / Pivot);
            // 顶到上限：停在那儿、往外的速度清掉（不然一直贴着上限）
            if (Math.Abs(card.Angle.Value) > SwingLimit)
            {
                card.Angle.Value = Math.Clamp(card.Angle.Value, -SwingLimit, SwingLimit);
                card.Angle.Velocity = 0;
            }
        }
    }

    /// <summary>掉到位：两头把绳子拉住，整根往下一沉（掉得越快沉得越多，最少一半），挂着的卡左右交替晃一下。</summary>
    private void Land(double speed)
    {
        var omega = 2 * Math.PI / SinkPeriod;
        _sinking.Velocity += Sink * omega * Math.Clamp(speed / 1000, 0.5, 1);
        var swing = 2 * Math.PI / SwingPeriod;
        var index = 0;
        foreach (var (id, card) in _cards.OrderBy(pair => pair.Value.Target))
        {
            var amount = LandNudgeLow + (LandNudgeHigh - LandNudgeLow) * Fraction(id);
            card.Angle.Velocity += (index % 2 == 0 ? 1 : -1) * amount * swing;
            index++;
        }
    }

    /// <summary>编号散成 0…1（同一张每次一样，mac fraction：FNV-1a、GUID 按 RFC 字节序；认不出的按 UTF-8 字节）。</summary>
    public static double Fraction(string id)
    {
        Span<byte> bytes = stackalloc byte[16];
        ReadOnlySpan<byte> source = Guid.TryParse(id, out var guid) && guid.TryWriteBytes(bytes, bigEndian: true, out _)
            ? bytes
            : System.Text.Encoding.UTF8.GetBytes(id);
        var hash = 0xCBF29CE484222325UL;
        foreach (var value in source)
        {
            hash = unchecked((hash ^ value) * 0x00000100000001B3UL);
        }

        return (double)(hash % 10_000) / 10_000;
    }

    private static double FirstPeakOf(double damping)
    {
        var rest = Math.Sqrt(1 - damping * damping);
        return Math.Exp(-damping / rest * Math.Atan(rest / damping));
    }

    /// <summary>直接跑到静止（系统关了动画效果、截图自检）。</summary>
    public void Settle()
    {
        _fall = null;
        _bumps.Clear();
        _sinking = default;
        foreach (var card in _cards.Values)
        {
            card.X = new Spring(card.Target);
            card.Angle = default;
        }
    }
}
