// 第一次打开的引导（PLAN-v54）：期望值照 mac SettingsListTests.onboardingAsksForOneKey、onboardingOnlyChangesLoginItemWhenTouched。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OnboardingRulesTests
{
    /// <summary>第一屏请他按剪贴板；它用不了时换启动器、截图；都用不了就没有第一屏。</summary>
    [TestMethod]
    public void AsksForOneKey()
    {
        Assert.AreEqual("clipboard", OnboardingRules.Asks(_ => true));
        Assert.AreEqual("launcher", OnboardingRules.Asks(action => action != "clipboard"));
        Assert.AreEqual("screenshot", OnboardingRules.Asks(action => action == "screenshot"));
        Assert.IsNull(OnboardingRules.Asks(_ => false));
    }

    /// <summary>没走完的从做到的那一屏接着开；没记过的、认不得的（以前三屏时没存过，手改的）从头来。</summary>
    [TestMethod]
    public void ResumesWhereItStopped()
    {
        Assert.AreEqual(OnboardingRules.Try, OnboardingRules.Resume(OnboardingRules.Try));
        Assert.AreEqual(OnboardingRules.First, OnboardingRules.Resume(OnboardingRules.First));
        Assert.AreEqual(OnboardingRules.First, OnboardingRules.Resume(null));
        Assert.AreEqual(OnboardingRules.First, OnboardingRules.Resume("tray"));
    }

    /// <summary>动过勾选框才照它改开机启动；没动过的只有首次、勾着、还没开的去开。</summary>
    [TestMethod]
    public void ChangesAutostartOnlyWhenTouched()
    {
        Assert.IsNull(OnboardingRules.LoginChange(touched: false, wanted: true, firstRun: false, enabled: true));
        Assert.IsNull(OnboardingRules.LoginChange(touched: false, wanted: true, firstRun: true, enabled: true));
        Assert.AreEqual(true, OnboardingRules.LoginChange(touched: false, wanted: true, firstRun: true, enabled: false));
        Assert.IsNull(OnboardingRules.LoginChange(touched: false, wanted: true, firstRun: false, enabled: false));
        Assert.IsNull(OnboardingRules.LoginChange(touched: false, wanted: false, firstRun: true, enabled: false));
        Assert.AreEqual(false, OnboardingRules.LoginChange(touched: true, wanted: false, firstRun: true, enabled: true));
        Assert.IsNull(OnboardingRules.LoginChange(touched: true, wanted: false, firstRun: false, enabled: false));
        Assert.AreEqual(true, OnboardingRules.LoginChange(touched: true, wanted: true, firstRun: false, enabled: false));
        Assert.IsNull(OnboardingRules.LoginChange(touched: true, wanted: true, firstRun: false, enabled: true));
    }
}
