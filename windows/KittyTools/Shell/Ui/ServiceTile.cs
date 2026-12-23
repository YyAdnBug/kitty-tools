// 服务方块（PLAN-v7 §2.1，18 / 24 两档，照 mac ServiceTile）：有官方 logo 用 logo（选哪张见 Core 的 ServiceBadge.Logo），
// 自带底色的满版图直接裁圆角（合成层裁剪），只有图形的垫白底、四周留 14%，0.5 发丝线；认不出是谁的自建 AI 服务和哔哩哔哩 Index、阿里云
// 用官网图标（PLAN-v41 复查 MD:106，Translate/ServiceIcons：取的时候是色块、到了交叉淡变，settle；关了动画效果时 0.2 s 纯淡变）；
// 都没有的用品牌色块（上下渐变：下面一档和黑按 15% 混）+ 白色粗体首字（放不下按比例缩，mac monogramTile）。
// logo 是从 mac 的 Assets.xcassets/ServiceLogo 拷来的（mac 是 SVG 的四张在 Mac 上渲成 128 px PNG），只用图片素材，不引依赖。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace KittyTools.Ui;

internal static class ServiceTile
{
    public static Border Create(TranslateServiceConfig service, double size = 18)
    {
        var tile = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size * 0.225),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var logo = ServiceBadge.Logo(service.Kind, service.Protocol, service.BaseUrl, service.Name);
        if (logo is not null)
        {
            var source = new BitmapImage(new Uri($"ms-appx:///Resources/ServiceLogo/{logo}.png"));
            if (ServiceBadge.IsFullBleed(logo))
            {
                // 满版图用 Image + 合成层的圆角裁剪（Border 不裁子元素）。以前用 ImageBrush 铺底，用户真机上智谱、有道
                // 时不时是一块空方块（2026-11-17）：ImageBrush 里按地址懒加载的 BitmapImage 有时不解码，Image 一直正常。
                var image = new Image { Source = source, Stretch = Stretch.UniformToFill };
                ClipRounded(image, size);
                tile.Child = image;
            }
            else
            {
                tile.Background = new SolidColorBrush(Colors.White);
                tile.Padding = new Thickness(size * 0.14);
                tile.Child = new Image { Source = source, Stretch = Stretch.Uniform };
            }

            Hairline(tile);
            return tile;
        }

        if (ServiceIcons.HostFor(service) is { } host)
        {
            // 官网图标：内存里有就直接用；磁盘上有就先空着等读完（一两帧，不先闪一下色块）；都没有先是色块，取到了交叉淡变
            var layers = new Grid();
            tile.Child = layers;
            var shown = ServiceIcons.Cached(host);
            if (shown is not null)
            {
                ShowIcon(tile, layers, shown, size, fade: false);
            }
            else if (!ServiceIcons.HasFile(host))
            {
                layers.Children.Add(Monogram(service, size));
            }

            _ = LoadSiteIconAsync(tile, layers, service, host, size, shown);
            return tile;
        }

        tile.Child = Monogram(service, size);
        return tile;
    }

    /// <summary>
    /// 磁盘缓存 → 联网（没有缓存或满 7 天才取，ServiceIcons.LoadAsync）：取到的和眼下显示的不是同一张时换上，
    /// 和底下那层交叉淡变（mac ZStack + .transition(.opacity) + settle）。
    /// </summary>
    private static async Task LoadSiteIconAsync(
        Border tile, Grid layers, TranslateServiceConfig service, string host, double size, ServiceIcons.Icon? shown)
    {
        if (shown is null)
        {
            shown = await ServiceIcons.ReadAsync(host);
            if (shown is not null)
            {
                ShowIcon(tile, layers, shown, size, fade: false);
            }
            else if (layers.Children.Count == 0)
            {
                layers.Children.Add(Monogram(service, size));
            }
        }

        if (await ServiceIcons.LoadAsync(host) && ServiceIcons.Cached(host) is { } fresh && !ReferenceEquals(fresh, shown))
        {
            ShowIcon(tile, layers, fresh, size, fade: true);
        }
    }

    /// <summary>换上一张官网图标：四角透明的垫白底留 14%，满版的直接裁圆角；fade 时新图从 0 淡入、底下那层淡出后拿掉。</summary>
    private static void ShowIcon(Border tile, Grid layers, ServiceIcons.Icon icon, double size, bool fade)
    {
        var image = new Image { Stretch = Stretch.Uniform };
        _ = SetSourceAsync(image, icon.Png);
        FrameworkElement layer;
        if (icon.OnPlate)
        {
            layer = new Border
            {
                Background = new SolidColorBrush(Colors.White),
                Padding = new Thickness(size * 0.14),
                CornerRadius = tile.CornerRadius,
                Child = image,
            };
        }
        else
        {
            ClipRounded(image, size);
            layer = image;
        }

        var previous = layers.Children.OfType<FrameworkElement>().ToList();
        layers.Children.Add(layer);
        Hairline(tile);
        if (!fade || previous.Count == 0)
        {
            foreach (var old in previous)
            {
                layers.Children.Remove(old);
            }

            return;
        }

        Motion.SettleIn(layer);
        foreach (var old in previous)
        {
            Motion.Crossfade(old, show: false, fromZero: false, animate: true, done: () => layers.Children.Remove(old));
        }
    }

    private static async Task SetSourceAsync(Image image, byte[] png)
    {
        try
        {
            image.Source = await ImageCodec.ToBitmapAsync(png);
        }
        catch (Exception ex)
        {
            Log.Warn($"serviceicon.show-failed {ex.GetType().Name}");
        }
    }

    /// <summary>品牌色块 + 白色首字（mac monogramTile：上下渐变、heavy、放不下缩到 0.6）。</summary>
    private static Border Monogram(TranslateServiceConfig service, double size)
    {
        var brand = ServiceBadge.Color(service.Kind, service.Protocol, service.Name);
        var color = Color.FromArgb(255, (byte)(brand >> 16), (byte)(brand >> 8), (byte)brand);
        var lower = Color.FromArgb(color.A, (byte)(color.R * 0.85), (byte)(color.G * 0.85), (byte)(color.B * 0.85));
        var fill = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 1),
        };
        fill.GradientStops.Add(new GradientStop { Color = color, Offset = 0 });
        fill.GradientStops.Add(new GradientStop { Color = lower, Offset = 1 });
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size * 0.225),
            Background = fill,
            Padding = new Thickness(size * 0.08, 0, size * 0.08, 0),
            Child = new Viewbox
            {
                StretchDirection = StretchDirection.DownOnly,
                Child = new TextBlock
                {
                    Text = ServiceBadge.Letter(TranslateCardView.DisplayName(service.Name)),
                    FontSize = size * 0.55,
                    FontWeight = FontWeights.ExtraBold,
                    Foreground = new SolidColorBrush(Colors.White),
                },
            },
        };
    }

    private static void Hairline(Border tile)
    {
        tile.BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0));
        tile.BorderThickness = new Thickness(0.5);
    }

    /// <summary>合成层的圆角裁剪（Border 不裁子元素）。</summary>
    private static void ClipRounded(FrameworkElement element, double size)
    {
        var radius = (float)(size * 0.225);
        element.SizeChanged += (_, args) =>
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);
            var geometry = visual.Compositor.CreateRoundedRectangleGeometry();
            geometry.Size = new Vector2((float)args.NewSize.Width, (float)args.NewSize.Height);
            geometry.CornerRadius = new Vector2(radius, radius);
            visual.Clip = visual.Compositor.CreateGeometricClip(geometry);
        };
    }
}
