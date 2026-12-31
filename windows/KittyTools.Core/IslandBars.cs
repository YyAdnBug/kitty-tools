// 刘海岛跳动条的高低怎么算（PLAN-v67，mac Shell/AudioBands.swift、AudioLevels.Silence；纯函数，配单测 IslandBarsTests，期望值照 mac）：
// 一段声音 → 五段频率各有多响（SoundBands，在采声音的线程上算）→ 五根条各多高（BarLevels，一拍一次）→ 一直没声音时怎么办（BarSilence）。
// 听声音、开关在 App 的 Shell/NoticeAudio.cs，画在 Shell/NoticeBars.cs。
namespace KittyTools.Core;

/// <summary>
/// 五个带通滤波器（RBJ 的二阶带通，峰值增益 1）。不用 FFT：条只有五根，要的是「低音来了、镲响了」，不要频谱；这样也不用攒窗口、在采声音的线程上不分配。
/// </summary>
public sealed class SoundBands
{
    public const int Count = 5;

    /// <summary>每一段的中心（Hz）：底鼓、贝斯、人声、咬字、镲。</summary>
    public static readonly double[] Centers = { 90, 240, 650, 1700, 4500 };

    private readonly float[] _gain = new float[Count];
    private readonly float[] _a1 = new float[Count];
    private readonly float[] _a2 = new float[Count];
    private readonly float[] _z1 = new float[Count];
    private readonly float[] _z2 = new float[Count];
    private readonly float[] _sum = new float[Count];
    private int _samples;

    public SoundBands(double sampleRate)
    {
        for (var band = 0; band < Count; band++)
        {
            // 采样率低得离谱（通话用的蓝牙麦 8 kHz）时别越过一半，不然滤波器会发散
            var angle = 2 * Math.PI * Math.Min(Centers[band], sampleRate * 0.4) / sampleRate;
            var alpha = Math.Sin(angle) / (2 * 0.9);
            _gain[band] = (float)(alpha / (1 + alpha));
            _a1[band] = (float)(-2 * Math.Cos(angle) / (1 + alpha));
            _a2[band] = (float)((1 - alpha) / (1 + alpha));
        }
    }

    public void Feed(ReadOnlySpan<float> samples)
    {
        for (var band = 0; band < Count; band++)
        {
            var (gain, a1, a2, z1, z2, sum) = (_gain[band], _a1[band], _a2[band], _z1[band], _z2[band], _sum[band]);
            foreach (var sample in samples)
            {
                var input = gain * sample;
                var output = input + z1;
                z1 = z2 - a1 * output;
                z2 = -input - a2 * output;
                sum += output * output;
            }

            (_z1[band], _z2[band], _sum[band]) = (z1, z2, sum);
        }

        _samples += samples.Length;
    }

    /// <summary>上次取走以来每一段的响度（均方根）；一个样本都没有、全是零时都是 0。</summary>
    public float[] Take()
    {
        var loudness = new float[Count];
        if (_samples > 0)
        {
            // 送来过坏样本（非数、无穷大）：滤波器里留着它，之后全是坏的——清掉重来
            if (_sum.All(float.IsFinite))
            {
                for (var band = 0; band < Count; band++)
                {
                    loudness[band] = MathF.Sqrt(_sum[band] / _samples);
                }
            }
            else
            {
                Array.Clear(_z1);
                Array.Clear(_z2);
            }
        }

        Array.Clear(_sum);
        _samples = 0;
        return loudness;
    }
}

/// <summary>
/// 五段响度 → 五根条各多高（占最高的几成）。每一段只和自己最近最响的时候比：轻的歌、音量小的歌一样跳，低音重的歌也不会只有中间那根动。
/// </summary>
public sealed class BarLevels
{
    /// <summary>一拍多久（条这么久换一次高低，中间由动画补）。</summary>
    public const int BeatMilliseconds = 50;

    /// <summary>从左到右各看哪一段：低音在正中、越高越靠边，中间高两头矮的样子就出来了。</summary>
    private static readonly int[] Order = { 3, 1, 0, 2, 4 };

    /// <summary>每根最高、最矮到几成。</summary>
    private static readonly float[] Ceiling = { 0.66f, 0.86f, 1, 0.82f, 0.6f };
    private const float Bottom = 0.18f;

    /// <summary>比最近最响的轻多少分贝就落到底。</summary>
    private const float Range = 14;

    /// <summary>「最近最响」一拍降多少（20 拍一秒：约 2.5 秒降一半）；底线约 −54 dB，再轻的不放大（底噪）。</summary>
    private const float Fade = 0.986f;
    private const float Floor = 0.002f;

    /// <summary>往下落一拍最多落多少：上得快、下得慢。</summary>
    private const float Fall = 0.2f;

    private readonly float[] _peak = Enumerable.Repeat(Floor, SoundBands.Count).ToArray();
    private readonly float[] _level = new float[SoundBands.Count];

    /// <summary>停着时每根多高：暂停 / 缓冲时矮一截；在播、但没在听时高一截。</summary>
    public static readonly double[] Rest = { 0.2, 0.3, 0.42, 0.3, 0.2 };
    public static readonly double[] Lively = { 0.42, 0.78, 1, 0.64, 0.36 };

    public double[] Step(IReadOnlyList<float> loudness)
    {
        for (var band = 0; band < SoundBands.Count; band++)
        {
            _peak[band] = Math.Max(Math.Max(_peak[band] * Fade, loudness[band]), Floor);
            var below = -20 * MathF.Log10(Math.Max(loudness[band], 1e-6f) / _peak[band]);
            _level[band] = Math.Max(Math.Max(1 - below / Range, _level[band] - Fall), 0);
        }

        var heights = new double[SoundBands.Count];
        for (var bar = 0; bar < heights.Length; bar++)
        {
            heights[bar] = Bottom + (Ceiling[bar] - Bottom) * _level[Order[bar]];
        }

        return heights;
    }
}

/// <summary>一直全是零时怎么办：一份采集从开到关用一个，一拍问一次。</summary>
public sealed class BarSilence
{
    public enum Next
    {
        Listen,

        /// <summary>听着听着哑了：重开一份。</summary>
        Rebuild,

        /// <summary>接着等，慢点看（一秒 4 次）。</summary>
        Wait,

        /// <summary>停手，换歌、暂停再放时再试。</summary>
        GiveUp,
    }

    /// <summary>连着这么多拍全是零才算静了（5 秒）。</summary>
    public const int Patience = 100;

    /// <summary>响度不超过它算没声音。</summary>
    public const float Threshold = 1e-6f;

    private bool _heard;

    /// <summary>连着静了几拍。</summary>
    public int Beats { get; private set; }

    /// <summary>wasHeard：这台电脑上以前听到过。</summary>
    public Next Step(bool isSilent, bool wasHeard)
    {
        if (!isSilent)
        {
            Beats = 0;
            _heard = true;
            return Next.Listen;
        }

        Beats++;
        if (Beats != Patience)
        {
            return Next.Listen;
        }

        // 听着听着哑了：是真静了还是这一份坏了（采样率变了、换了输出设备）分不出来，重开一次；重开了还是静的就等着
        return _heard ? Next.Rebuild : wasHeard ? Next.Wait : Next.GiveUp;
    }
}
