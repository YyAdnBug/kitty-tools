// 睡眠关蓝牙（PLAN-v31，照 mac BluetoothSnoozeTests：a61fe002）的纯函数：睡下去时关不关、外接显示器怎么认、设置页「上次」那一行。
// 开关蓝牙、电源和合盖通知不测（HANDTEST 2460 起）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class BluetoothSnoozeTests
{
    [TestMethod]
    public void TurnsOffOnlyWhenItShould()
    {
        // 只在合上盖子时关（默认）：合上了才关
        Assert.IsTrue(BluetoothSnoozeRules.ShouldTurnOff(lidOnly: true, lidClosed: true, externalDisplay: false, bluetoothOn: true));
        Assert.IsFalse(BluetoothSnoozeRules.ShouldTurnOff(lidOnly: true, lidClosed: false, externalDisplay: false, bluetoothOn: true));
        // 每次睡眠都关
        Assert.IsTrue(BluetoothSnoozeRules.ShouldTurnOff(lidOnly: false, lidClosed: false, externalDisplay: false, bluetoothOn: true));
        // 接着外接显示器时不关（合盖接外接屏，蓝牙键鼠要能叫醒它）；本来就关着的不碰
        Assert.IsFalse(BluetoothSnoozeRules.ShouldTurnOff(lidOnly: false, lidClosed: true, externalDisplay: true, bluetoothOn: true));
        Assert.IsFalse(BluetoothSnoozeRules.ShouldTurnOff(lidOnly: false, lidClosed: true, externalDisplay: false, bluetoothOn: false));
    }

    [TestMethod]
    public void SleepAgainBeforeItReopens()
    {
        // 期望值照 mac sleepAgainBeforeItReopens：醒来叫它打开、还没开起来就又睡了
        static BluetoothSleepStep Step(bool held, bool lidOnly, bool lidClosed, bool external, bool on)
            => BluetoothSnoozeRules.SleepStep(held, lidOnly, lidClosed, external, on);
        Assert.AreEqual(BluetoothSleepStep.TurnOff, Step(true, true, true, false, false));
        Assert.AreEqual(BluetoothSleepStep.Keep, Step(true, true, true, true, false));
        Assert.AreEqual(BluetoothSleepStep.Keep, Step(true, true, false, false, true));
        Assert.AreEqual(BluetoothSleepStep.Nothing, Step(false, true, true, false, false));
        Assert.AreEqual(BluetoothSleepStep.TurnOff, Step(false, true, true, false, true));
    }

    [TestMethod]
    public void ExternalDisplaysAreTheNonBuiltInOnes()
    {
        const int Internal = int.MinValue; // DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL
        const int Hdmi = 5;
        const int DisplayPortExternal = 10;
        const int DisplayPortEmbedded = 11;
        const int Miracast = 15;
        Assert.IsFalse(BluetoothSnoozeRules.HasExternalDisplay(new[] { Internal }));
        Assert.IsFalse(BluetoothSnoozeRules.HasExternalDisplay(new[] { DisplayPortEmbedded }), "eDP 是电脑自己的屏");
        Assert.IsFalse(BluetoothSnoozeRules.HasExternalDisplay(Array.Empty<int>()));
        Assert.IsTrue(BluetoothSnoozeRules.HasExternalDisplay(new[] { Internal, Hdmi }));
        Assert.IsTrue(BluetoothSnoozeRules.HasExternalDisplay(new[] { DisplayPortExternal }), "合盖只亮着外接屏");
        Assert.IsTrue(BluetoothSnoozeRules.HasExternalDisplay(new[] { Internal, Miracast }), "投屏也算");
    }

    [TestMethod]
    public void HistoryLine()
    {
        var off = new DateTime(2026, 12, 6, 23, 5, 0);
        Assert.AreEqual("还没关过", BluetoothSnoozeRules.History(held: false, reopen: true, offAt: null, onAt: null));
        Assert.AreEqual("12月6日 23:05 关掉，醒来会打开", BluetoothSnoozeRules.History(held: true, reopen: true, off, null));
        Assert.AreEqual("12月6日 23:05 关掉，醒来不会自动打开", BluetoothSnoozeRules.History(held: true, reopen: false, off, null));
        // 同一天打开的只写时刻；隔天的写日期
        Assert.AreEqual("12月6日 23:05 关掉，23:40 打开",
            BluetoothSnoozeRules.History(held: false, reopen: true, off, off.AddMinutes(35)));
        Assert.AreEqual("12月6日 23:05 关掉，12月7日 7:30 打开",
            BluetoothSnoozeRules.History(held: false, reopen: true, off, new DateTime(2026, 12, 7, 7, 30, 0)));
        // 关了没再打开（「醒来时重新打开」关着、用户自己开的不记）：只写关的那一刻；开的那一刻比关的早（上一次的）也一样
        Assert.AreEqual("12月6日 23:05 关掉", BluetoothSnoozeRules.History(held: false, reopen: false, off, null));
        Assert.AreEqual("12月6日 23:05 关掉", BluetoothSnoozeRules.History(held: false, reopen: true, off, off.AddDays(-1)));
    }
}
