// 晾衣绳的动作（PLAN-v42 R218，照 mac Screenshot/ClotheslineMotion.swift，2026-12-09 重做第 1 批，参数照 mac 那组）：纯函数，配单测 ClotheslineTests。
// Windows 每张卡是一扇不透明的小窗，转不了（MAC-DIFF），所以只搬 mac 里**挪位置**的那几根弹簧，绕夹子的摆（角度）不搬：
// ① 卡片换了位置（取下一张、别的补位、固定的挪到最左）沿那一排滑过去（mac 的 slide 弹簧，glide 那么快、几乎不冲过头）；
// ② 卡片挂上来 / 取下，那儿鼓一个包（高斯形状 × sin 包络，两端钉死）往下压 / 往上弹，旁边的卡跟着沉一下、弹一下；
// ③ 出来是受重力往下掉，到位那一刻整排往下一沉再弹回（同样是弹簧）。
// 全都静下来就算停（调用方停掉逐帧，Whisker §8：不能有常驻的循环动画）。坐标是 DIP、原点在这一排左上、y 向下。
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

        public void Advance(double h, double target, double period, double damping)
        {
            var omega = 2 * Math.PI / period;
            var acceleration = -omega * omega * (Value - target) - 2 * damping * omega * Velocity;
            Velocity += acceleration * h;
            Value += Velocity * h;
        }

        public readonly bool Still(double target, double distance, double speed)
            => Math.Abs(Value - target) < distance && Math.Abs(Velocity) < speed;
    }

    private sealed class Card
    {
        public Spring X;
        public double Target;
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
    /// 挂上一张（mac catchCard，Windows 不飞过来：横向速度是 0、往下的速度按最小的一半给）：卡片落在 x（左边），
    /// 那一排在夹子那一点 pin 往下砸一下（mac 砸的是夹子落的那一点，不是卡片左边）。
    /// </summary>
    public void Catch(string id, double x, double pin, int segment)
    {
        _cards[id] = new Card { X = new Spring(x), Target = x };
        var rope = 2 * Math.PI / RopePeriod;
        _bumps.Add(new Bump { X = pin, Segment = segment, Depth = new Spring(0, Dip * rope * 0.5) });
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
           _cards.Values.All(card => card.X.Still(card.Target, 0.05, 0.5));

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
            card.X.Advance(h, card.Target, SlidePeriod, SlideDamping);
        }
    }

    /// <summary>掉到位：两头拉住，整排往下一沉（掉得越快沉得越多，最少一半）。</summary>
    private void Land(double speed)
    {
        var omega = 2 * Math.PI / SinkPeriod;
        _sinking.Velocity += Sink * omega * Math.Clamp(speed / 1000, 0.5, 1);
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
        }
    }
}
