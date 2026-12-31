// 刘海岛跳动条跟着声音跳（PLAN-v67）：高低怎么算、静着时怎么办。期望值照 mac AudioLevelsTests。真的去听要出声，见 HANDTEST 4648 起。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class IslandBarsTests
{
    /// <summary>一段纯音过一遍，出五段的响度。</summary>
    private static float[] Loudness(double hz, double volume = 0.5, double rate = 48000)
    {
        var bands = new SoundBands(rate);
        bands.Feed(Enumerable.Range(0, (int)(rate / 2)).Select(index => (float)(volume * Math.Sin(2 * Math.PI * hz * index / rate))).ToArray());
        return bands.Take();
    }

    [TestMethod]
    public void TonesLandInTheirBand()
    {
        for (var band = 0; band < SoundBands.Count; band++)
        {
            var heard = Loudness(SoundBands.Centers[band]);
            Assert.AreEqual(band, Array.IndexOf(heard, heard.Max()));
        }

        // 蓝牙通话那种 8 kHz：最高一段的中心越过一半，不能发散
        Assert.IsTrue(Loudness(1000, rate: 8000).Sum() < 5);
    }

    [TestMethod]
    public void TakeStartsOver()
    {
        var bands = new SoundBands(48000);
        Assert.AreEqual(0f, bands.Take().Sum());
        bands.Feed(new float[512]);
        Assert.AreEqual(0f, bands.Take().Sum());
        // 坏样本之后还能接着听
        bands.Feed(new[] { float.NaN, 1f });
        Assert.AreEqual(0f, bands.Take().Sum());
        bands.Feed(Enumerable.Range(0, 4800).Select(index => (float)Math.Sin(index * 0.1)).ToArray());
        Assert.IsTrue(bands.Take().Sum() > 0.1);
    }

    [TestMethod]
    public void BarsFollowLoudness()
    {
        var bars = new BarLevels();
        // 只有低音：正中那根最高、到顶
        var bass = new[] { 0.3f, 0, 0, 0, 0 };
        var quiet = new float[SoundBands.Count];
        var heights = bars.Step(bass);
        Assert.AreEqual(5, heights.Length);
        Assert.AreEqual(1, heights[2], 0.001);
        Assert.AreEqual(heights.Max(), heights[2]);
        // 一下子没声了：慢慢落，不是一拍到底
        var after = bars.Step(quiet);
        Assert.IsTrue(after[2] < heights[2] && after[2] > 0.5);
        for (var beat = 0; beat < 10; beat++)
        {
            heights = bars.Step(quiet);
        }

        Assert.IsTrue(heights.All(height => Math.Abs(height - heights[0]) < 0.001 && height > 0));
        // 音量小十倍的歌一样到顶（和自己最近最响的比）；底噪不放大
        Assert.AreEqual(1, new BarLevels().Step(bass.Select(value => value / 10).ToArray())[2], 0.001);
        Assert.IsTrue(new BarLevels().Step(Enumerable.Repeat(0.0002f, 5).ToArray()).All(height => height < 0.3));
    }

    /// <summary>静着时怎么办：听到过又哑了重开一次，重开了还是静的就等着、一出声接着跳；这台电脑上从来没听到过的才停手。</summary>
    [TestMethod]
    public void WaitsOutSilence()
    {
        static List<BarSilence.Next> Run(BarSilence silence, int beats, bool silent, bool known)
            => Enumerable.Range(0, beats).Select(_ => silence.Step(silent, known)).Where(next => next != BarSilence.Next.Listen).ToList();

        var fresh = new BarSilence();
        Assert.AreEqual(0, Run(fresh, BarSilence.Patience - 1, silent: true, known: false).Count);
        CollectionAssert.AreEqual(new[] { BarSilence.Next.GiveUp }, Run(fresh, 1, silent: true, known: false));
        var heard = new BarSilence();
        Assert.AreEqual(0, Run(heard, 3, silent: false, known: true).Count);
        CollectionAssert.AreEqual(new[] { BarSilence.Next.Rebuild }, Run(heard, BarSilence.Patience, silent: true, known: true));
        // 重开的那一份：静一个小时也只说一次，不停手、不来回重开；出了声又从头数
        var rebuilt = new BarSilence();
        CollectionAssert.AreEqual(new[] { BarSilence.Next.Wait }, Run(rebuilt, 72000, silent: true, known: true));
        Assert.AreEqual(0, Run(rebuilt, 1, silent: false, known: true).Count);
        Assert.AreEqual(0, rebuilt.Beats);
        CollectionAssert.AreEqual(new[] { BarSilence.Next.Rebuild }, Run(rebuilt, BarSilence.Patience, silent: true, known: true));
    }
}
