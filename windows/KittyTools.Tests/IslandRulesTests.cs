// 刘海岛（PLAN-v61）的纯规则：点一下、轮下一张、推多远算数、键盘换选中、快捷动作的先后和两边的动作名。规格在 KittyTools.Core/IslandRules.cs。
using KittyTools.Core;

namespace KittyTools.Tests;

[TestClass]
public sealed class IslandRulesTests
{
    private static readonly CapsuleSlot[] Slots =
    {
        new("media", CapsuleActivityKind.Media, DateTime.UnixEpoch),
        new("record", CapsuleActivityKind.Record, DateTime.UnixEpoch),
        new("reminder", CapsuleActivityKind.Reminder, DateTime.UnixEpoch),
        new("progress", CapsuleActivityKind.Progress, DateTime.UnixEpoch),
    };

    [TestMethod]
    public void ClickFollowsWhatIsShown()
    {
        Assert.AreEqual(IslandStep.Open, IslandRules.Click(IslandFace.Rest, false));
        Assert.AreEqual(IslandStep.Close, IslandRules.Click(IslandFace.Board, false));
        Assert.AreEqual(IslandStep.Turn, IslandRules.Click(IslandFace.Card, false));
        Assert.AreEqual(IslandStep.None, IslandRules.Click(IslandFace.Notice, false));
        foreach (var face in Enum.GetValues<IslandFace>())
        {
            Assert.AreEqual(IslandStep.None, IslandRules.Click(face, isDoubleClick: true));
        }
    }

    [TestMethod]
    public void TurnGoesByImportanceThenBoard()
    {
        var order = new List<string>();
        var at = IslandRules.Board;
        for (var step = 0; step < 5; step++)
        {
            at = IslandRules.Turn(Slots, at)!;
            order.Add(at);
        }

        CollectionAssert.AreEqual(new[] { "record", "progress", "reminder", "media", IslandRules.Board }, order);
        Assert.AreEqual("media", IslandRules.Turn(Slots, IslandRules.Board, -1));
        Assert.AreEqual("record", IslandRules.Turn(Slots, "gone"));
        Assert.IsNull(IslandRules.Turn(Array.Empty<CapsuleSlot>(), IslandRules.Board));
        Assert.AreEqual(IslandRules.Board, IslandRules.Turn(Array.Empty<CapsuleSlot>(), "gone"));
    }

    [TestMethod]
    public void PullIsOneToOneThenHalf()
    {
        Assert.AreEqual(0, IslandRules.Pulled(-5, 100));
        Assert.AreEqual(0, IslandRules.Pulled(50, 0));
        Assert.AreEqual(50, IslandRules.Pulled(50, 100));
        Assert.AreEqual(75, IslandRules.Pulled(100, 100));
        Assert.AreEqual(100, IslandRules.Pulled(400, 100));
    }

    [TestMethod]
    public void CommitsPastHalfOrWhenFlicked()
    {
        Assert.IsTrue(IslandRules.Commits(50, 100, 0));
        Assert.IsFalse(IslandRules.Commits(49, 100, 599));
        Assert.IsTrue(IslandRules.Commits(9, 100, 600));
        Assert.IsFalse(IslandRules.Commits(8, 100, 5000));
        Assert.IsFalse(IslandRules.Commits(50, 0, 5000));
    }

    [TestMethod]
    public void GesturesPickOneDirection()
    {
        Assert.IsTrue(IslandRules.IsPull(0, 6));
        Assert.IsFalse(IslandRules.IsPull(0, 5));
        Assert.IsFalse(IslandRules.IsPull(10, 15));
        Assert.IsTrue(IslandRules.IsSkip(-36, 10));
        Assert.IsFalse(IslandRules.IsSkip(35, 0));
        Assert.IsFalse(IslandRules.IsSkip(40, 40));
    }

    [TestMethod]
    public void KeyboardWrapsAround()
    {
        Assert.AreEqual(0, IslandRules.Move(-1, 1, 6));
        Assert.AreEqual(0, IslandRules.Move(-1, -1, 6), "还没选中时不管往哪边都是第一个（mac moved）");
        Assert.AreEqual(0, IslandRules.Move(5, 1, 6));
        Assert.AreEqual(5, IslandRules.Move(0, -1, 6));
        Assert.AreEqual(-1, IslandRules.Move(0, 1, 0));
    }

    [TestMethod]
    public void OrderDropsUnknownAndFillsMissing()
    {
        CollectionAssert.AreEqual(IslandRules.Actions.ToList(), IslandRules.Order(null));
        CollectionAssert.AreEqual(
            new[] { "record", "ocr", "screenshot", "screenshotTranslate", "audioRecord", "noteCapture" },
            IslandRules.Order("record\nnope\nocr\nrecord"));
        Assert.AreEqual("ocr\nrecord", IslandRules.StoreOff(IslandRules.Off("record\nnope\nocr")));
    }

    [TestMethod]
    public void ActionNamesRoundTripWithMac()
    {
        var stored = string.Join('\n', IslandRules.Actions) + "\nsomethingNew";
        var mac = IslandRules.ToMac(stored);
        StringAssert.Contains(mac, "recognizeText");
        StringAssert.Contains(mac, "screenRecord");
        Assert.AreEqual(stored, IslandRules.FromMac(mac));
    }

    [TestMethod]
    public void MarqueeOnlyRollsWhenItDoesNotFit()
    {
        Assert.AreEqual(0, IslandRules.MarqueeOverflow(100, 100.4));
        Assert.AreEqual(0, IslandRules.MarqueeOverflow(100.8, 100));
        Assert.AreEqual(0, IslandRules.MarqueeOverflow(100, 0));
        Assert.AreEqual(60, IslandRules.MarqueeOverflow(160, 100));

        // 多出 60：滚 2 秒，一个来回 7 秒
        var (total, leave, tail, back) = IslandRules.MarqueeBeat(60);
        Assert.AreEqual(7, total, 1e-9);
        Assert.AreEqual(1.5, leave * total, 1e-9);
        Assert.AreEqual(3.5, tail * total, 1e-9);
        Assert.AreEqual(5, back * total, 1e-9);
        Assert.AreEqual(0, IslandRules.MarqueeOffset(60, 1));
        Assert.AreEqual(30, IslandRules.MarqueeOffset(60, 2.5), 1e-9);
        Assert.AreEqual(60, IslandRules.MarqueeOffset(60, 4), 1e-9);
        Assert.AreEqual(30, IslandRules.MarqueeOffset(60, 6), 1e-9);
        Assert.AreEqual(0, IslandRules.MarqueeOffset(60, 7.5), 1e-9);
    }
}
