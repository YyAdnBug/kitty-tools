// 启动器里的文件、文件夹直接拖出去（PLAN-v69，issue #114，照 mac 11555c43：LauncherModel+MultiSelect.dragged + Clipboard/ClipDrag.preview）：
// 给的和「拷贝文件」同一份，只请求「复制」（资源管理器在同一个盘上默认是移动，会把用户的原文件搬走）。跟着指针的是一张卡：24 图标 + 标题，
// 左右 10、间距 10、高同列表的一行、最宽 320，窗口底色 0.92 + 发丝线；几个时后面带个数。
using System.Globalization;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;

namespace KittyTools;

internal static class LauncherDrag
{
    /// <summary>stage：画卡时临时放一下的那一层（要在界面树里才画得出来）；icon：被拖的那一行的图标。</summary>
    public static async void Start(DragStartingEventArgs e, Panel stage, IReadOnlyList<LauncherItem> items, ImageSource? icon)
    {
        if (items.Count == 0)
        {
            e.Cancel = true;
            return;
        }

        var deferral = e.GetDeferral();
        try
        {
            e.Data.Properties.Title = "Kitty Tools";
            e.Data.RequestedOperation = DataPackageOperation.Copy;
            e.AllowedOperations = DataPackageOperation.Copy;
            var paths = items.Select(item => item.Target.TrimEnd('\\')).ToList();
            // 看是文件还是文件夹、取 StorageItem 都要碰盘：不在界面线程上
            var files = await Task.Run(async () =>
            {
                var found = new List<IStorageItem>();
                foreach (var path in paths)
                {
                    found.Add(Directory.Exists(path)
                        ? await StorageFolder.GetFolderFromPathAsync(path)
                        : await StorageFile.GetFileFromPathAsync(path));
                }

                return found;
            });
            e.Data.SetStorageItems(files);
            await SetCardAsync(e.DragUI, stage, items[0], items.Count, icon);
            Log.Info($"launcher.drag count={items.Count}");
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.drag-failed {ex.GetType().Name}");
            e.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    private static async Task SetCardAsync(DragUI ui, Panel stage, LauncherItem item, int count, ImageSource? icon)
    {
        var scale = stage.XamlRoot?.RasterizationScale ?? 1;
        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(icon is null
            ? KindTile.Create(KindTile.FamilyOf(item.Kind, item.Target), item.IsFolder ? Glyphs.OpenFolder : Glyphs.FileFilled, 24)
            : new Image { Source = icon, Width = 24, Height = 24, Stretch = Stretch.Uniform });
        var title = new TextBlock
        {
            Text = item.Title,
            FontSize = Theme.FontSize("Kitty.FontSize.Subtitle"),
            Foreground = Theme.PrimaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(title, 1);
        row.Children.Add(title);
        if (count > 1)
        {
            var badge = new Border
            {
                Height = 18,
                MinWidth = 18,
                Padding = new Thickness(5, 0, 5, 0),
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Theme.AccentColor),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = count.ToString(CultureInfo.CurrentCulture),
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Theme.OnAccentColor),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            Grid.SetColumn(badge, 2);
            row.Children.Add(badge);
        }

        var card = new Border
        {
            Child = row,
            Height = LauncherListLayout.RowHeight,
            MaxWidth = 320,
            Padding = new Thickness(10, 0, 10, 0),
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = new SolidColorBrush(Theme.Value(0xFBFBFB, 0x2B2B2B)) { Opacity = 0.92 },
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
        };
        var hidden = new Canvas { Width = 0, Height = 0, Opacity = 0, IsHitTestVisible = false, Children = { card } };
        stage.Children.Add(hidden);
        try
        {
            hidden.UpdateLayout();
            var picture = new RenderTargetBitmap();
            await picture.RenderAsync(card);
            var pixels = await picture.GetPixelsAsync();
            if (picture.PixelWidth > 0 && picture.PixelHeight > 0)
            {
                var bitmap = SoftwareBitmap.CreateCopyFromBuffer(
                    pixels, BitmapPixelFormat.Bgra8, picture.PixelWidth, picture.PixelHeight, BitmapAlphaMode.Premultiplied);
                bitmap.DpiX = 96 * scale;
                bitmap.DpiY = 96 * scale;
                ui.SetContentFromSoftwareBitmap(bitmap, new Windows.Foundation.Point(card.ActualWidth / 2, card.ActualHeight / 2));
            }
        }
        catch (Exception ex)
        {
            // 画不出来就照旧用系统截下来的那一行
            Log.Warn($"launcher.drag-card-failed {ex.GetType().Name}");
        }
        finally
        {
            stage.Children.Remove(hidden);
        }
    }
}
