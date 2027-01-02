// 截图遮罩里的 HUD 菜单什么时候开、什么时候收（PLAN-v50，mac SelectionView+Toolbar.swift 的 present / closesMenu；画法在 HudMenu.cs）。
// - 同时只开一个：再按一下开它的那颗钮就收起（按组名认），按别的 ▾ 直接换成新的。
// - 点菜单外面：按在图上、栏上空白处只收菜单，这一下不做别的，右键也一样（在别的屏上按右键也先收它，选区留着）；按在钮上，先收菜单、
//   那颗钮照常。
// - 键盘：Esc 只收菜单；别的键先收菜单再照常做（mac 是各个动作里收）。修饰键自己不算。
// - 选区一变、工具栏让位 / 藏起 / 换成录制条，也收。
// - 菜单不抢焦点：打着字时选字号，输入框照旧拿着键盘。
using KittyTools.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    private HudMenu? _menu;

    /// <summary>开菜单那一刻的选区：变了就收（PositionToolbar）。</summary>
    private RectD _menuSelection;

    /// <summary>这一下右键按下时收了菜单：松手时的 RightTapped 就不再回到待选（RightTapsThrough）。</summary>
    private bool _rightClosedMenu;

    /// <summary>根上看着：画布、文字输入框、尺寸输入框、工具栏上的按键和按下都先经过这里（构造函数里调一次）。</summary>
    private void WatchMenu()
    {
        // 隧道事件：比画布和输入框自己的先到
        _root.PreviewKeyDown += (_, e) =>
        {
            if (_menu is null || HotKeyRules.IsModifierKey((uint)e.Key))
            {
                return;
            }

            DismissMenu();
            e.Handled = e.Key == Windows.System.VirtualKey.Escape;
        };
        _root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, e) =>
        {
            // 等着新的键、刚说完改成了什么时点一下鼠标：不改了，提示收起，这一下照常（mac mouseDown 先 stopRebind）
            StopRebind();
            _rightClosedMenu = false;
            // 按在图上的由 OnPointerPressed 收（它要把这一下吃掉；选字的右键菜单也是在那里刚开的）
            if (_menu is not { } menu || Within(e.OriginalSource, _cursorHost))
            {
                return;
            }

            var point = e.GetCurrentPoint(_root);
            var at = new PointD(point.Position.X, point.Position.Y);
            var again = menu.Owner.Contains(at) && point.Properties.IsRightButtonPressed == menu.ByRightClick;
            if (!menu.Frame.Contains(at) && !again)
            {
                DismissMenu();
                _rightClosedMenu = point.Properties.IsRightButtonPressed;
            }
        }), handledEventsToo: true);
        // 松左键的时刻（IsStrayCopy）：按钮会把松手标成处理过的，所以挂在根上、处理过的也要
        _root.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, e) =>
        {
            if (e.GetCurrentPoint(_root).Properties.PointerUpdateKind == Microsoft.UI.Input.PointerUpdateKind.LeftButtonReleased)
            {
                _releasedAt = Environment.TickCount64;
            }
        }), handledEventsToo: true);
    }

    private static bool Within(object source, DependencyObject container)
    {
        for (var node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, container))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 开一个菜单（开着别的就换掉）。anchor 是它挂在谁下面；owner 是再按一下会自己收起它的那一块（开它的钮，默认就是 anchor），
    /// byRightClick 说认的是右键。都是 DIP。
    /// </summary>
    private void PresentMenu(
        string label, IReadOnlyList<HudMenu.Entry> entries, RectD anchor, RectD? owner = null, bool byRightClick = false)
        => PresentMenu(
            new HudMenu(label, entries, MenuClosed) { Owner = owner ?? anchor, ByRightClick = byRightClick }, anchor);

    private void PresentMenu(HudMenu menu, RectD anchor)
    {
        DismissMenu();
        _menuSelection = _session.Selection;
        _menu = menu;
        _menu.Show(_root, anchor, _screen.Width / _scale, _screen.Height / _scale);
        MenuChanged();
    }

    private void MenuClosed()
    {
        _menu = null;
        MenuChanged();
    }

    private void DismissMenu() => _menu?.Dismiss();

    /// <summary>开着菜单就收起，交回收没收。</summary>
    internal bool ClosesMenu()
    {
        if (_menu is null)
        {
            return false;
        }

        DismissMenu();
        return true;
    }

    /// <summary>尺寸胶囊让开菜单，画布上换一遍它的影子和指着的手柄。</summary>
    private void MenuChanged()
    {
        UpdateSizeCapsule();
        UpdateCursor();
        _canvas.Invalidate();
    }

    /// <summary>开着的正是这个菜单：收起、交回 true（再按一下同一颗钮）。</summary>
    private bool ClosesMenu(string label)
    {
        if (_menu is not { } menu || menu.Label != label)
        {
            return false;
        }

        menu.Dismiss();
        return true;
    }

    /// <summary>一颗钮占着的地方（DIP）。</summary>
    private RectD FrameOf(FrameworkElement element) => FrameOf(_root, element);

    /// <summary>element 在 root 里占着的地方（长图标注窗口也用）。</summary>
    internal static RectD FrameOf(UIElement root, FrameworkElement element)
    {
        root.UpdateLayout();
        var at = element.TransformToVisual(root).TransformPoint(default);
        return new RectD(at.X, at.Y, element.ActualWidth, element.ActualHeight);
    }

    /// <summary>栏上一颗钮按下去做的事（mac onClick）：输入着尺寸的先按输入的改选区，菜单先收，再做。</summary>
    private RoutedEventHandler Act(Action run) => (_, _) =>
    {
        EndSizeEditing(commit: true);
        DismissMenu();
        run();
    };
}
