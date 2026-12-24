// 第一次打开的引导（PLAN-v54）：期望值照 mac SettingsListTests.onboardingResumesWhereItStopped、onboardingOnlyChangesLoginItemWhenTouched。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OnboardingRulesTests
{
    /// <summary>没走完的从做到的那一屏接着开；没记过的、认不得的从头来。</summary>
    [TestMethod]
    public void ResumesWhereItStopped()
    {
        Assert.AreEqual(OnboardingRules.Try, OnboardingRules.Resume(OnboardingRules.Try));
        Assert.AreEqual(OnboardingRules.Tray, OnboardingRules.Resume(OnboardingRules.Tray));
        Assert.AreEqual(OnboardingRules.Welcome, OnboardingRules.Resume(OnboardingRules.Welcome));
        Assert.AreEqual(OnboardingRules.Welcome, OnboardingRules.Resume(null));
        Assert.AreEqual(OnboardingRules.Welcome, OnboardingRules.Resume("permissions"));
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
