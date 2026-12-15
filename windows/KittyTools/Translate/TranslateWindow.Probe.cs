// 翻译浮窗给屏上逐帧自检（MotionScreenProbe）用的一步一步的操作：直接调按钮背后的那几个方法，不发合成按键 / 鼠标。只在测试档用。
namespace KittyTools;

internal sealed partial class TranslateWindow
{
    /// <summary>collapse / expand（第一张卡收起、展开）、swap（互换语言）、history / history-off（开关翻译历史）。</summary>
    internal void MotionStep(string step)
    {
        switch (step)
        {
            case "collapse" or "expand" when _coordinator.Cards.Count > 0:
                ToggleCollapse(_coordinator.Cards[0].Service.Id);
                break;
            case "swap":
                SwapLanguages();
                break;
            case "history":
                ShowHistory(true);
                break;
            case "history-off":
                ShowHistory(false);
                break;
        }
    }
}
