// 设置 › 截图 › 上传（PLAN-v51，照 mac ScreenshotTab.uploadPage 和 ShotUploadForm.swift）：截图页的推进行、子页三行
// （传到哪、截完自动上传、链接拷贝成）和「设置…」的表单。传的逻辑在 Core ShotUpload，执行在 Screenshot/ShotUploader.cs。
// - 换一种、拨开关都原地改字，不整页重建（重建时整页的开关都闪一下）；只有表单存完重建一次。
// - Secret / 密码只进凭据管理器：存过时框里留空 = 不改。WebDAV 换了服务器（主机、端口、协议）或用户名时要重新填——存着的密码不发给新主机；
//   S3 的 Secret 只拿来签名、不出网，换了接入地址照样能用。
// - 别的字段存进设置（这台电脑自己的，不导出、不同步）：存之前规范化（地址去掉查询串），地址里带用户名密码的不收（设置里不留明文密码）。
// - 「测试连接」往前缀 / 文件夹里写一个小文件再删掉，在线程池上跑；对话框关掉就取消在跑的。
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>截图页「上传 ›」：行尾说传到哪、开没开自动上传。</summary>
    private void AddUploadRow()
    {
        var value = SettingsSummary.ShotUpload(ShotUploader.Destination, SettingsService.Current.ShotUploadAuto);
        var row = AddSubpageRow(T("上传"), string.Empty, () => OpenSubpage("screenshot", "upload"), value, look: ("capture", Glyphs.Upload));
        // 有的主机名六十来个字（R2 的接入地址）：行尾那段自己不会截断，给个上限，别把标题和 › 挤出去
        if (row.Content is UIElement content && LineIn(content, value.Text) is { } line)
        {
            line.MaxWidth = 280;
        }
    }

    private void BuildScreenshotUpload()
    {
        var settings = SettingsService.Current;
        // 页头那一句和推进行行尾是同一句
        string Status() => SettingsSummary.ShotUpload(ShotUploader.Destination, settings.ShotUploadAuto).Text;
        var shown = Status();
        AddSubpageHeader("screenshot", "upload", shown);

        Border? serviceCard = null;
        Border? autoCard = null;
        Border? formatCard = null;
        ToggleSwitch? auto = null;

        static string ServiceNote() => ShotUploader.Destination ?? T("还没设置，点「设置…」填");
        string AutoNote() => ShotUploader.Destination is not { } place
            ? T("先设置传到哪")
            : settings.ShotUploadAuto ? T("截完传到 {0}", place) : T("拷贝、存储完就传，链接进剪贴板");
        string Sample() => ShotUpload.LinkText(settings.ShotUploadFormat, "https://…/a.png");

        void Refresh()
        {
            if (serviceCard is null || autoCard is null || auto is null)
            {
                return;
            }

            SettingsUi.SetDescription(serviceCard, ServiceNote());
            SettingsUi.SetDescription(autoCard, AutoNote());
            auto.IsEnabled = ShotUploader.Destination is not null;
            if (LineIn(_pinned, shown) is { } line)
            {
                shown = Status();
                line.Text = shown;
            }
        }

        var service = SettingsUi.Combo(new[] { T("S3 兼容存储"), "WebDAV" }, settings.ShotUploadService == ShotUpload.DavService ? 1 : 0, index =>
        {
            settings.ShotUploadService = index == 1 ? ShotUpload.DavService : ShotUpload.S3Service;
            SettingsService.Save();
            Refresh();
        }, T("传到哪"));
        var edit = new Button { Content = T("设置…"), VerticalAlignment = VerticalAlignment.Center };
        edit.Click += (_, _) => _ = EditShotUploadAsync();
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        controls.Children.Add(service);
        controls.Children.Add(edit);
        serviceCard = Anchor("screenshot.uploadService", AddCard(SettingsUi.Card(T("传到哪"), ServiceNote(), controls,
            info: T("S3 兼容存储：AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、七牛、MinIO 都行，填接入地址、存储桶和一对密钥。WebDAV 用单独的一套账号和文件夹，和同步的分开。Secret、密码存在这台电脑的凭据管理器里；这几样都不跟着导出和同步。"))));

        // 没填好时只灰开关，行上说先去填（mac 只 disabled 开关）；开着的照样留着，填好就接着用
        auto = SettingsUi.Toggle(settings.ShotUploadAuto, value =>
        {
            settings.ShotUploadAuto = value;
            SettingsService.Save();
            Refresh();
        }, T("截完自动上传"));
        auto.IsEnabled = ShotUploader.Destination is not null;
        autoCard = Anchor("screenshot.uploadAuto", AddCard(SettingsUi.Card(T("截完自动上传"), AutoNote(), auto,
            info: T("截图拷贝、存储、另存为之后自动传上去。传完时剪贴板没被别处改过，链接就替换刚拷的图（开着剪贴板历史时图还在历史里）；改过的话不动剪贴板，提示上给「拷贝链接」。钉图、识字、截图翻译不传。"))));

        var formats = new[] { "url", "markdown", "html" };
        formatCard = Anchor("screenshot.uploadFormat", AddSegmented(T("链接拷贝成"), Sample(), new[] { T("网址"), "Markdown", "HTML" },
            Math.Max(0, Array.IndexOf(formats, settings.ShotUploadFormat)), index =>
            {
                settings.ShotUploadFormat = formats[index];
                SettingsService.Save();
                if (formatCard is not null)
                {
                    SettingsUi.SetDescription(formatCard, Sample());
                }
            }, T("网址可以直接打开；Markdown 和 HTML 贴进文档、网页就是一张图。")));
        _content.Children.Add(SettingsUi.Footnote(T("截图原样传上去、不加密，拿到链接的人都看得到。")));
    }

    /// <summary>root 里正写着 text 的那一行字；没有是 null。</summary>
    private static TextBlock? LineIn(UIElement root, string text) => root switch
    {
        TextBlock line => line.Text == text ? line : null,
        Panel panel => panel.Children.Select(child => LineIn(child, text)).FirstOrDefault(line => line is not null),
        Border { Child: { } child } => LineIn(child, text),
        _ => null,
    };

    /// <summary>UI 截图自检：弹上传的表单（填的是设置里现在选的那一种）；关它用 CloseDialogsForProbe。</summary>
    internal void OpenShotUploadForProbe() => _ = EditShotUploadAsync();

    /// <summary>「设置…」：填选着的那一种的连接信息。「存储」要填全、地址没毛病、有密钥才亮；「测试连接」结果写在表单里、不关。</summary>
    private async Task EditShotUploadAsync()
    {
        try
        {
            var usesDav = SettingsService.Current.ShotUploadService == ShotUpload.DavService;
            var savedS3 = SettingsService.Current.ShotUploadS3 ?? new ShotUploadS3();
            var savedDav = SettingsService.Current.ShotUploadWebDav ?? new ShotUploadDav();
            var secretName = Credentials.Target(usesDav ? ShotUpload.DavPasswordKey : ShotUpload.S3SecretKey);
            // 凭据管理器里有没有只在打开时看一次
            var stored = Credentials.Get(secretName) is { Length: > 0 };

            var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var fields = new List<Control>();
            var secret = new PasswordBox { MaxLength = 256 };

            void AddRow(string label, Control field)
            {
                var row = grid.RowDefinitions.Count;
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var name = new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                AutomationProperties.SetName(field, label);
                Grid.SetRow(name, row);
                Grid.SetRow(field, row);
                Grid.SetColumn(field, 1);
                grid.Children.Add(name);
                grid.Children.Add(field);
                fields.Add(field);
            }

            TextBox Field(string label, string value, string placeholder = "")
            {
                // 都是地址、名字、编号：不查拼写（不画红波浪线）
                var input = new TextBox { Text = value, PlaceholderText = placeholder, IsSpellCheckEnabled = false };
                AddRow(label, input);
                return input;
            }

            TextBox address;
            TextBox publicUrl;
            CheckBox? pathStyle = null;
            Func<(ShotUploadS3? S3, ShotUploadDav? Dav)> read;
            var publicHint = T("可不填，如 {0}", "https://img.example.com");
            if (usesDav)
            {
                address = Field(T("服务器地址"), savedDav.Address, "https://dav.example.com/dav/");
                var folder = Field(T("文件夹"), savedDav.Folder, "Kitty Tools");
                var user = Field(T("用户名"), savedDav.User);
                AddRow(T("密码"), secret);
                publicUrl = Field(T("公开访问地址"), savedDav.PublicUrl, publicHint);
                read = () => (null, new ShotUploadDav { Address = address.Text, Folder = folder.Text, User = user.Text, PublicUrl = publicUrl.Text });
            }
            else
            {
                address = Field(T("接入地址"), savedS3.Endpoint, "https://s3.us-east-1.amazonaws.com");
                var region = Field(T("区域"), savedS3.Region, T("us-east-1，R2 填 auto"));
                var bucket = Field(T("存储桶"), savedS3.Bucket);
                var keyId = Field("Access Key ID", savedS3.AccessKeyId);
                AddRow("Secret", secret);
                var prefix = Field(T("路径前缀"), savedS3.Prefix, "screenshots");
                publicUrl = Field(T("公开访问地址"), savedS3.PublicUrl, publicHint);
                var style = new CheckBox { Content = T("用路径风格（主机/存储桶，MinIO 多半要勾）"), IsChecked = savedS3.PathStyle };
                pathStyle = style;
                fields.Add(style);
                read = () => (new ShotUploadS3
                {
                    Endpoint = address.Text,
                    Region = region.Text,
                    Bucket = bucket.Text,
                    AccessKeyId = keyId.Text,
                    Prefix = prefix.Text,
                    PublicUrl = publicUrl.Text,
                    PathStyle = style.IsChecked == true,
                }, null);
            }

            // 没有结果时这一行说密钥存在哪、链接怎么拼；测过换成结果，再改任何一框又换回来
            var explanation = usesDav
                ? T("密码存在这台电脑的凭据管理器里。文件夹没有的话上传时新建；公开访问地址对着这个文件夹，不填时链接是 WebDAV 的地址，多半要登录才看得到。")
                : T("Secret 存在这台电脑的凭据管理器里，不跟着导出和同步。填了公开访问地址（自定义域名、CDN，对着存储桶的根），链接就用它拼。");
            static TextBlock Small(string text, Brush color)
                => new() { Text = text, FontSize = Theme.Size.Caption, TextWrapping = TextWrapping.Wrap, Foreground = color };
            var note = Small(explanation, Theme.SecondaryText());
            var problemLine = Small(string.Empty, Theme.Caution());
            var insecureLine = Small(T("这个地址没加密（http），密钥签名和截图在网上都是明文的"), Theme.Caution());
            var spinner = new ProgressRing { IsActive = false, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Top };
            var mark = new FontIcon
            {
                Glyph = Glyphs.CheckCircle,
                FontSize = Theme.Size.Body,
                Foreground = Theme.SecondaryText(),
                VerticalAlignment = VerticalAlignment.Top,
                Visibility = Visibility.Collapsed,
            };
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.Children.Add(spinner);
            line.Children.Add(mark);
            Grid.SetColumn(note, 1);
            line.Children.Add(note);
            var remarks = new StackPanel { Spacing = 4 };
            remarks.Children.Add(line);
            remarks.Children.Add(problemLine);
            remarks.Children.Add(insecureLine);

            var form = new StackPanel { Spacing = 10, Width = 440 };
            form.Children.Add(new TextBlock
            {
                Text = usesDav ? T("单独的一套账号和文件夹，和同步用的分开。") : T("AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、七牛、MinIO 都行。"),
                TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.SecondaryText(),
            });
            form.Children.Add(grid);
            if (pathStyle is not null)
            {
                form.Children.Add(pathStyle);
            }

            form.Children.Add(remarks);
            var dialog = new ContentDialog
            {
                RequestedTheme = Theme.ElementTheme,
                Title = usesDav ? "WebDAV" : T("S3 兼容存储"),
                Content = EdgeScroll.ToRightEdge(new ScrollViewer { Content = form, MaxHeight = 480 }),
                PrimaryButtonText = T("存储"),
                SecondaryButtonText = T("测试连接"),
                CloseButtonText = T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = _shell.XamlRoot,
            };
            CancellationTokenSource? running = null;

            // 存着的能不能接着用：WebDAV 要还是同一台服务器上的同一个账号
            bool Reusable() => stored && (read().Dav?.SameAccount(savedDav) ?? true);

            string? AddressProblem()
            {
                if (ShotUpload.HasCredentials(address.Text) || ShotUpload.HasCredentials(publicUrl.Text))
                {
                    return T("地址里别带用户名和密码，填到下面的框里");
                }

                return publicUrl.Text.Trim().Length > 0 && ShotUpload.BaseUrl(publicUrl.Text) is null
                    ? T("公开访问地址要是 http 或 https 开头的网址")
                    : null;
            }

            void Refresh()
            {
                var (s3, dav) = read();
                var problem = AddressProblem();
                var reusable = Reusable();
                var idle = running is null;
                var ready = idle && problem is null && (s3?.IsComplete ?? dav?.IsComplete ?? false) && (secret.Password.Length > 0 || reusable);
                dialog.IsPrimaryButtonEnabled = ready;
                dialog.IsSecondaryButtonEnabled = ready;
                foreach (var field in fields)
                {
                    field.IsEnabled = idle;
                }

                secret.PlaceholderText = reusable ? T("已存，不改就留空") : stored ? T("换了服务器或用户名，重新填") : string.Empty;
                spinner.IsActive = !idle;
                spinner.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
                // 前面没东西时不留列间距，这一行和下面的橙字左边对齐
                line.ColumnSpacing = idle && mark.Visibility == Visibility.Collapsed ? 0 : 8;
                problemLine.Text = problem ?? string.Empty;
                problemLine.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
                insecureLine.Visibility = address.Text.Trim().StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
            }

            void Say(string text, bool problem = false, bool done = false)
            {
                note.Text = text;
                note.Foreground = problem ? Theme.Caution() : Theme.SecondaryText();
                mark.Visibility = done ? Visibility.Visible : Visibility.Collapsed;
                Refresh();
            }

            async Task TestAsync()
            {
                var (s3, dav) = read();
                // 框空着用存着的那个，点了「测试连接」才读出来
                var key = secret.Password.Length > 0 ? secret.Password : Credentials.Get(secretName) ?? string.Empty;
                var target = new ShotUploadTarget(s3?.Normalized(), dav?.Normalized(), key);
                using var cancel = new CancellationTokenSource();
                running = cancel;
                Say(explanation);
                ShotUploadFailure? failure = null;
                try
                {
                    await Task.Run(() => ShotUpload.TestAsync(target, WebDavTransport.CreateForUpload(), cancel.Token));
                }
                catch (Exception ex)
                {
                    failure = (ex as ShotUploadException)?.Failure ?? new ShotUploadFailure(ShotUploadError.Network);
                }

                running = null;
                // 表单已经关了（「取消」、Esc）：什么都不说
                if (cancel.IsCancellationRequested)
                {
                    return;
                }

                Log.Info($"settings.upload-test {failure?.Logged ?? "ok"}");
                Say(failure?.Message ?? T("连上了，能写进去"), problem: failure is not null, done: failure is null);
                ScreenReader.AnnounceSettled(note, () => note.Text);
            }

            foreach (var field in fields)
            {
                switch (field)
                {
                    case TextBox box:
                        box.TextChanged += (_, _) => Say(explanation);
                        break;
                    case PasswordBox password:
                        password.PasswordChanged += (_, _) => Say(explanation);
                        break;
                    case CheckBox check:
                        check.Click += (_, _) => Say(explanation);
                        break;
                }
            }

            dialog.PrimaryButtonClick += (_, args) =>
            {
                // 密钥先存：存不进就不关、说一声（只存了配置的话看着像存好了，一传又说没填全）
                if (secret.Password.Length > 0 && !Credentials.Set(secretName, secret.Password))
                {
                    args.Cancel = true;
                    Say(usesDav ? T("密码存不进凭据管理器") : T("Secret 存不进凭据管理器"), problem: true);
                    return;
                }

                var (s3, dav) = read();
                if (usesDav)
                {
                    SettingsService.Current.ShotUploadWebDav = dav?.Normalized();
                }
                else
                {
                    SettingsService.Current.ShotUploadS3 = s3?.Normalized();
                }

                SettingsService.Save();
            };
            dialog.SecondaryButtonClick += (_, args) =>
            {
                args.Cancel = true;
                if (running is null)
                {
                    _ = TestAsync();
                }
            };
            dialog.Closing += (_, _) => running?.Cancel();
            Refresh();
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                RebuildIfShowing("screenshot", "upload");
            }
        }
        catch (Exception ex)
        {
            Log.Error("settings.upload-failed", ex);
        }
    }
}
