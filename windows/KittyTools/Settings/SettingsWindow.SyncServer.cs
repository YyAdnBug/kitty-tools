// 设置 › 通用「同步」里「连接服务器…」的对话框（PLAN-v19 V5，照 mac Settings/SyncServerForm.swift）：填 WebDAV 服务器的地址、
// 文件夹、用户名和密码。「测试连接」看连不连得上、能不能写，结果写在对话框里、不关；「连接」先看服务器上那个文件夹
// （SyncServer.InspectAsync），已经有别的电脑在同步就在同一个对话框里换成问句（ContentDialog 不能再叠一个），再开
// （Syncer.EnableServerAsync）。网络都在线程池上。两个按钮都先 args.Cancel = true：对话框只在连成了（Hide）或者点「取消」时关。
// 正在测试 / 连接时也能「取消」、Esc（PLAN-v26 I4，照 mac 0.10.1 U2）：请求在后台走完，结果丢掉、什么都不记、不开同步。
using KittyTools.Core.Notes;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private static string SyncServerExplanation =>
        T("文件夹没有的话连接时新建，每台电脑填同一个。密码存在这台电脑的凭据管理器里；有的服务要在网页上另外生成给第三方应用用的密码。");

    /// <summary>UI 截图自检：对话框打开后填的东西和要按的按钮（"test" / "connect" / "join" / 别的 = 只填不按）。</summary>
    internal sealed record SyncServerProbeFill(string Address, string Folder, string User, string Password, string Action);

    private SyncServerProbeFill? _syncServerFill;

    /// <summary>UI 截图自检（只在测试档）：弹「连接服务器…」对话框，fill 不是 null 就填好、按一下；关它用 CloseDialogsForProbe。</summary>
    internal void OpenSyncServerForProbe(SyncServerProbeFill? fill)
    {
        _syncServerFill = fill;
        _ = ConnectSyncServerAsync();
    }

    /// <summary>UI 截图自检：页面滚到标题是 title 的那一节（「同步」）的顶上。</summary>
    internal void ScrollToSectionForProbe(string title)
    {
        _scroll.UpdateLayout();
        foreach (var child in _content.Children)
        {
            if (child is FrameworkElement element && Texts(element).Contains(title))
            {
                var top = element.TransformToVisual((UIElement)_scroll.Content).TransformPoint(default).Y;
                _scroll.ChangeView(null, Math.Max(0, top - 8), null, disableAnimation: true);
                return;
            }
        }

        static IEnumerable<string> Texts(DependencyObject node)
        {
            if (node is TextBlock block)
            {
                yield return block.Text;
            }

            for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node); index++)
            {
                foreach (var text in Texts(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, index)))
                {
                    yield return text;
                }
            }
        }
    }

    private async Task ConnectSyncServerAsync()
    {
        if (Syncer.Instance is not { } syncer)
        {
            return;
        }

        try
        {
            var address = new TextBox { Header = T("服务器地址"), PlaceholderText = "https://dav.example.com/dav/" };
            var folder = new TextBox { Header = T("文件夹"), Text = "Kitty Tools 同步", PlaceholderText = "Kitty Tools 同步" }; // 默认文件夹名：存进设置、几台电脑要填同一个，永远不翻（PLAN-v37 §3）
            var user = new TextBox { Header = T("用户名") };
            var password = new PasswordBox { Header = T("密码"), MaxLength = 256 };
            var note = new TextBlock
            {
                Text = SyncServerExplanation,
                FontSize = Theme.Size.Caption,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.SecondaryText(),
            };
            var insecure = new TextBlock
            {
                Text = T("这个地址没加密（http），密码和同步的内容在网上都是明文的"),
                FontSize = Theme.Size.Caption,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.Caution(),
                Visibility = Visibility.Collapsed,
            };
            var spinner = new ProgressRing
            {
                IsActive = false,
                Width = 16,
                Height = 16,
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Top,
            };
            var line = new Grid { ColumnSpacing = 8 };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.Children.Add(spinner);
            Grid.SetColumn(note, 1);
            line.Children.Add(note);
            var form = new StackPanel { Spacing = 10, Width = 400 };
            // 表单页头下面那一句（mac SyncServerForm 的 detail）
            form.Children.Add(new TextBlock
            {
                Text = T("几台电脑连同一个服务器上的同一个文件夹，不在一个网络里也能同步。"),
                TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.SecondaryText(),
            });
            form.Children.Add(address);
            form.Children.Add(folder);
            form.Children.Add(user);
            form.Children.Add(password);
            form.Children.Add(line);
            form.Children.Add(insecure);

            var title = T("连接 WebDAV 服务器");
            var dialog = new ContentDialog
            {
                RequestedTheme = Theme.ElementTheme,
                Title = title,
                Content = form,
                PrimaryButtonText = T("连接"),
                SecondaryButtonText = T("测试连接"),
                CloseButtonText = T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = _shell.XamlRoot,
            };

            var working = false;
            var cancelled = false;
            WebDavAccount? joining = null;

            // 填的样子拼成的账号：地址不像（不是 http(s)、没有主机）、没填用户名或密码时是 null
            WebDavAccount? Account()
            {
                var name = user.Text.Trim();
                return name.Length == 0 || password.Password.Length == 0 ||
                       WebDav.Folder(address.Text, folder.Text) is not { } url
                    ? null
                    : new WebDavAccount(url, name, password.Password);
            }

            void Refresh()
            {
                var ready = !working && Account() is not null;
                dialog.IsPrimaryButtonEnabled = joining is not null ? !working : ready;
                dialog.IsSecondaryButtonEnabled = joining is null && ready;
                foreach (var field in new Control[] { address, folder, user, password })
                {
                    field.IsEnabled = !working;
                }

                spinner.IsActive = working;
                spinner.Visibility = working ? Visibility.Visible : Visibility.Collapsed;
                // 转圈藏着时不留列间距，说明文和下面的橙字左边对齐
                line.ColumnSpacing = working ? 8 : 0;
                insecure.Visibility = address.Text.Trim().StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            void Say(string text, bool problem)
            {
                note.Text = text;
                note.Foreground = problem ? Theme.Caution() : Theme.SecondaryText();
            }

            void Edited()
            {
                Say(SyncServerExplanation, problem: false);
                Refresh();
            }

            // 问「合在一起？」之后没连成：换回表单，说为什么
            void BackToForm(string problem)
            {
                joining = null;
                dialog.Title = title;
                dialog.Content = form;
                dialog.PrimaryButtonText = T("连接");
                dialog.SecondaryButtonText = T("测试连接");
                Say(problem, problem: true);
                Refresh();
            }

            async Task TestAsync()
            {
                if (Account() is not { } account)
                {
                    return;
                }

                working = true;
                Refresh();
                var dav = syncer.Dav(account);
                var (test, failure) = await Task.Run(() => SyncServer.TestAsync(dav));
                working = false;
                if (cancelled)
                {
                    return;
                }

                Say(
                    test switch
                    {
                        ServerTest.Ready => T("连上了，能读能写"),
                        ServerTest.Missing => T("连上了；服务器上还没有这个文件夹，连接时会新建"),
                        _ => failure?.Message ?? T("没连上"),
                    },
                    problem: test == ServerTest.Failed);
                Refresh();
            }

            async Task EnableAsync(WebDavAccount account)
            {
                working = true;
                Refresh();
                var problem = await syncer.EnableServerAsync(account, () => cancelled);
                working = false;
                if (cancelled)
                {
                    return;
                }

                if (problem is not null)
                {
                    BackToForm(problem);
                    return;
                }

                _ = syncer.RoundAsync(manual: true);
                BuildPage("general");
                dialog.Hide();
            }

            // 先看服务器上那个文件夹：有别的电脑在同步（格式不比这一版新）就先问，不然直接开
            async Task ConnectAsync()
            {
                if (Account() is not { } account)
                {
                    return;
                }

                working = true;
                Refresh();
                var dav = syncer.Dav(account);
                var device = SyncDevice.Instance?.Id ?? string.Empty;
                var seen = await Task.Run(() => SyncServer.InspectAsync(dav, device));
                working = false;
                if (cancelled)
                {
                    return;
                }

                if (seen.Failure is { } failure)
                {
                    Say(failure.Message, problem: true);
                    Refresh();
                    return;
                }

                if (seen.Marker is { } marker && marker.Format <= NoteSyncFolder.Format && seen.Devices > 0)
                {
                    joining = account;
                    dialog.Title = T("和服务器上这个文件夹里已经在同步的电脑合在一起？");
                    dialog.Content = new TextBlock
                    {
                        Text = (seen.Notes > 0
                            ? T("这个文件夹里已经有 {0} 台电脑在同步，有 {1} 条便签（含「最近删除」里的）。", seen.Devices, seen.Notes)
                            : T("这个文件夹里已经有 {0} 台电脑在同步。", seen.Devices)) + JoinNote,
                        TextWrapping = TextWrapping.Wrap,
                        MaxWidth = 420,
                        HorizontalAlignment = HorizontalAlignment.Left,
                    };
                    dialog.PrimaryButtonText = T("合在一起");
                    dialog.SecondaryButtonText = string.Empty;
                    Refresh();
                    return;
                }

                await EnableAsync(account);
            }

            address.TextChanged += (_, _) => Edited();
            folder.TextChanged += (_, _) => Edited();
            user.TextChanged += (_, _) => Edited();
            password.PasswordChanged += (_, _) => Edited();
            dialog.PrimaryButtonClick += (sender, args) =>
            {
                args.Cancel = true;
                if (!working)
                {
                    _ = joining is { } pending ? EnableAsync(pending) : ConnectAsync();
                }
            };
            dialog.SecondaryButtonClick += (sender, args) =>
            {
                args.Cancel = true;
                if (!working)
                {
                    _ = TestAsync();
                }
            };
            dialog.Closing += (_, _) =>
            {
                // 正在测试 / 连接时关掉（「取消」、Esc）：后台那次请求走完后什么都不记（EnableServerAsync 在写设置之前看 cancelled）
                if (working)
                {
                    cancelled = true;
                    Log.Info("settings.sync-server-cancelled");
                }
            };
            Refresh();
            if (Paths.IsTestProfile && _syncServerFill is { } fill)
            {
                // UI 截图自检（PLAN-v19 第 7 条）：填好再按一下「测试连接」「连接」，或连上「合在一起」（只对本机的测试服务器）
                _syncServerFill = null;
                address.Text = fill.Address;
                folder.Text = fill.Folder;
                user.Text = fill.User;
                password.Password = fill.Password;
                DispatcherQueue.TryEnqueue(async () =>
                {
                    // 对话框还没排版时改 Text 不一定发 TextChanged：按钮、http 橙字按填好的样子刷一遍
                    Refresh();
                    switch (fill.Action)
                    {
                        case "test":
                            await TestAsync();
                            break;
                        case "connect":
                            await ConnectAsync();
                            break;
                        case "join":
                            await ConnectAsync();
                            if (joining is { } pending)
                            {
                                await EnableAsync(pending);
                            }

                            break;
                    }
                });
            }

            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            Log.Error("settings.sync-server-failed", ex);
        }
    }

    /// <summary>UI 截图自检：弹「更新密码…」对话框（关它用 CloseDialogsForProbe）。</summary>
    internal void OpenSyncPasswordForProbe() => _ = UpdateSyncPasswordAsync();

    /// <summary>连服务器时「停止同步…」先确认（mac 0.10.1 U2）：默认按钮是「取消」。</summary>
    private async Task<bool> ConfirmStopServerAsync()
    {
        var dialog = new ContentDialog
        {
            RequestedTheme = _shell.ActualTheme,
            Title = T("停止和服务器同步？"),
            Content = new TextBlock
            {
                Text = T("服务器上的东西留着，这台电脑上的也不动；凭据管理器里的密码会删掉，以后再连要重新填，同步的东西也要整份重新下载一遍。"),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 420,
            },
            PrimaryButtonText = T("停止同步"),
            CloseButtonText = T("取消"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = _shell.XamlRoot,
        };
        // 「停止同步」是危险操作：危险色（mac role: .destructive）
        dialog.PrimaryButtonStyle = DangerButtonStyle();
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>确认框里危险的那颗按钮：字用危险色（mac confirmationDialog 的 role: .destructive），别的照系统按钮。</summary>
    private static Style DangerButtonStyle()
    {
        var style = new Style(typeof(Button)) { BasedOn = Theme.Style("DefaultButtonStyle") };
        style.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Critical()));
        return style;
    }

    /// <summary>
    /// 「更新密码…」（mac 0.10.1 E1）：服务器不认密码、凭据管理器里没有密码时同步那一行给它。只换凭据管理器里的密码，
    /// 镜像和它的账都留着；换完马上同步一轮（用户主动的）。
    /// </summary>
    private async Task UpdateSyncPasswordAsync()
    {
        if (Syncer.Instance is not { } syncer)
        {
            return;
        }

        try
        {
            // 照 mac SyncPasswordForm：一句说明，下面服务器、用户名（只看）、密码三行，按钮「更新」
            var settings = SettingsService.Current;
            var password = new PasswordBox { MaxLength = 256 };
            AutomationProperties.SetName(password, T("密码"));
            var note = new TextBlock
            {
                Text = T("只换这台电脑凭据管理器里存的密码；同步的数据都留着，换好马上接着同步。"),
                TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.SecondaryText(),
            };
            var rows = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
            rows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            void AddRow(int row, string label, FrameworkElement value)
            {
                rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var name = new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(name, row);
                rows.Children.Add(name);
                value.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(value, row);
                Grid.SetColumn(value, 1);
                rows.Children.Add(value);
            }

            // 网址给人看的样子（中文的文件夹名不显示成 %E5…）
            var server = settings.SyncServer ?? string.Empty;
            AddRow(0, T("服务器"), new TextBlock
            {
                Text = Uri.UnescapeDataString(server),
                Foreground = Theme.SecondaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            });
            AddRow(1, T("用户名"), new TextBlock
            {
                Text = settings.SyncServerUser ?? string.Empty,
                Foreground = Theme.SecondaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            });
            AddRow(2, T("密码"), password);
            var form = new StackPanel { Spacing = 12, Width = 380 };
            form.Children.Add(note);
            form.Children.Add(rows);
            var dialog = new ContentDialog
            {
                RequestedTheme = _shell.ActualTheme,
                Title = T("更新密码"),
                Content = form,
                PrimaryButtonText = T("更新"),
                CloseButtonText = T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                IsPrimaryButtonEnabled = false,
                XamlRoot = _shell.XamlRoot,
            };
            password.PasswordChanged += (_, _) => dialog.IsPrimaryButtonEnabled = password.Password.Length > 0;
            dialog.PrimaryButtonClick += (_, args) =>
            {
                if (syncer.UpdatePassword(password.Password) is { } problem)
                {
                    args.Cancel = true;
                    note.Text = problem;
                    note.Foreground = Theme.Caution();
                }
            };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                BuildPage("general");
            }
        }
        catch (Exception ex)
        {
            Log.Error("settings.sync-password-failed", ex);
        }
    }
}
