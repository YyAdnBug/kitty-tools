// 录音的电平历史（PLAN-v43 R230 / C3 C7，照 mac AudioRecorder.Levels）：HUD 要最近 3 s（24 根，20 Hz 采样、每根 2.5 个样本 = 125 ms，取最大），
// 录音卡的波形图要整段的包络（最多 256 个桶：满了两两合并、每桶样本数加倍，录几个小时也不涨）。纯数据，配单测（期望值照 mac AudioRecorderTests）。
namespace KittyTools.Core;

public sealed class AudioLevels
{
    public const int Bars = 24;

    public const int EnvelopeLimit = 256;

    /// <summary>电平每秒采几次（mac meterRate）。</summary>
    public const int MeterRate = 20;

    private readonly List<float> _recent = new();
    private readonly List<float> _envelope = new();
    private int _samples;
    private int _perBucket = 1;
    private int _lastBucketFill;

    /// <summary>最近几根（旧 → 新），最多 Bars 根。</summary>
    public IReadOnlyList<float> Recent => _recent;

    /// <summary>整段的包络（旧 → 新），每桶取最大。</summary>
    public IReadOnlyList<float> Envelope => _envelope;

    public void Add(float power)
    {
        // 第 n 个样本落在第 2n/5 根（每根 2.5 个样本：3、2、3、2…），和上一个样本不在同一根就开新的一根
        if (_samples == 0 || _samples * 2 / 5 != (_samples - 1) * 2 / 5)
        {
            _recent.Add(power);
            if (_recent.Count > Bars)
            {
                _recent.RemoveRange(0, _recent.Count - Bars);
            }
        }
        else
        {
            _recent[^1] = Math.Max(_recent[^1], power);
        }

        _samples++;
        if (_envelope.Count == 0 || _lastBucketFill == _perBucket)
        {
            if (_envelope.Count == EnvelopeLimit)
            {
                var merged = new List<float>(EnvelopeLimit / 2);
                for (var index = 0; index < _envelope.Count; index += 2)
                {
                    merged.Add(Math.Max(_envelope[index], _envelope[Math.Min(index + 1, _envelope.Count - 1)]));
                }

                _envelope.Clear();
                _envelope.AddRange(merged);
                _perBucket *= 2;
            }

            _envelope.Add(power);
            _lastBucketFill = 1;
        }
        else
        {
            _envelope[^1] = Math.Max(_envelope[^1], power);
            _lastBucketFill++;
        }
    }

    /// <summary>包络按条数重新分组（mac resample）：每条取那一段的最大；比条数少时按比例重复；空的没有条。</summary>
    public static float[] Resample(IReadOnlyList<float> values, int count)
    {
        if (values.Count == 0 || count <= 0)
        {
            return Array.Empty<float>();
        }

        var result = new float[count];
        for (var index = 0; index < count; index++)
        {
            var from = index * values.Count / count;
            var to = Math.Max(from + 1, (index + 1) * values.Count / count);
            var peak = values[from];
            for (var at = from + 1; at < to; at++)
            {
                peak = Math.Max(peak, values[at]);
            }

            result[index] = peak;
        }

        return result;
    }
}
