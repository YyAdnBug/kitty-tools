// 设置 › 翻译（照 mac Settings/TranslateTab + TranslateServiceDetail，PLAN-v9-translate 8e、PLAN-v53）：
// 外面：快捷键 ›、浮窗位置 ｜ 语言（第一 / 第二语言，选成同一种就互换）｜「翻译服务 ›」一行（行尾写开着哪几个 / 谁缺配置）｜ 行为（复制即译、自动复制、
// 截图翻译、复制识别出的原文）｜ 查词与朗读 › ｜ 翻译历史 › ｜ 按键 ｜ 高级…（译文字号连一张真卡片预览、面板大小、接换行）。
// 「翻译服务」子页：整张列表（一行一个，点一行再推进到详情，右键上移下移删除），标题右边的「+」：没加的内置服务、「AI 服务」子菜单里 9 家预设 +
// 自定义 / Azure，加完直接进详情。
// 服务详情（D3）从列表里再推进一层（「‹ 翻译服务」回列表），改了就存，没有「保存」：启用、各服务自己的选项、密钥（预先填好，改了就存）、
// 模型列表（地址和 Key 齐了自动取 /models，打字时下拉匹配的，↻ 重取）、AI 服务的附加请求参数（PLAN-v60 §2，写错的不存、红字说哪里错）、测试连接（「Hello, world」英译中，成功自动启用）、删除自建 AI 服务。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private static string FontSample => T("SwiftUI 提供了声明 App 界面所需的视图、控件和布局结构。");

    /// <summary>「翻译服务」子页里再推进去的服务详情（服务 id）；null = 列表。</summary>
    private string? _serviceDetail;

    /// <summary>刚从「添加服务」新建的 AI 服务：详情页把光标放进 API Key。</summary>
    private bool _focusServiceKey;

    /// <summary>
    /// 设置 › 翻译（PLAN-v28 §1.5，照 mac TranslateTab）：页头总开关 ｜ 快捷键、浮窗位置 ｜ 语言 ｜ 翻译服务 ›（PLAN-v53 收成一行，十来个服务时整张列表占半屏）｜
    /// 行为（复制即译、自动复制译文、截图翻译（在浮窗里看 / 盖回原图）、复制识别出的原文）｜ 查词与朗读 › ｜ 翻译历史 › ｜ 按键 ｜ 高级…（译文字号、面板大小、接换行）。
    /// </summary>
    private void BuildTranslate()
    {
        var store = TranslateServiceStore.Instance;
        if (store is null)
        {
            AddHeader(PageHeader("translate"));
            _content.Children.Add(new TextBlock { Text = T("翻译服务还没准备好。"), Foreground = Theme.SecondaryText() });
            return;
        }

        // 同步换了服务列表（第四轮体检 E19）就重建这一页：详情页也照编号接到新的那份上（OnSyncChanged）。
        _shownServices = store.Services;
        if (_serviceDetail is { } detail && store.Find(detail) is { } service)
        {
            BuildServiceDetail(store, service);
            return;
        }

        _serviceDetail = null;
        switch (_subpage)
        {
            case "services":
                BuildTranslateServices(store);
                return;
            case "lookup":
                BuildTranslateLookup();
                return;
            case "history":
                BuildTranslateHistory();
                return;
            case SettingsIndex.Advanced:
                BuildTranslateAdvanced(store);
                return;
        }

        Log.Info("settings.translate.build-start");
        var settings = SettingsService.Current;
        AddHeader(PageHeader("translate"));
        // 总开关在页头（设置焕新 A3）；历史的保留、导出清空和按键那几行功能关着也能用。
        AddFeatureToggle(Feature.Translate);
        // 浮窗位置（PLAN-v44，同 mac 44d44fe1：从「行为」挪到第一组；三张缩略图）
        Anchor("translate.panelPosition", AddPanelPositionRow(T("浮窗位置"), settings.TranslateWindowPosition, value => settings.TranslateWindowPosition = value,
            T("划词、截图翻译、复制即译时出现的位置：屏幕上方是鼠标所在屏幕的上方正中，跟随鼠标是光标旁边；输入翻译总在上次拖到的位置。")));

        // ---- 语言
        _content.Children.Add(SettingsUi.Section(T("语言"), null,
            T("目标语言选「自动」时：原文是第一语言就译成第二语言，否则译成第一语言（简繁中文算同一种）。源语言和目标语言在翻译浮窗顶部切换，会一直记住。")));
        var langs = Enum.GetValues<Lang>();
        var titles = langs.Select(lang => lang.DisplayTitle()).ToArray(); // Title() 是中文（给提示词），显示用 C 的 DisplayTitle
        var (first, second) = store.Languages;
        Anchor("translate.first", AddCombo(T("第一语言"), string.Empty, titles, Array.IndexOf(langs, first), index => SetLanguage(isFirst: true, langs[index])));
        Anchor("translate.second", AddCombo(T("第二语言"), string.Empty, titles, Array.IndexOf(langs, second), index => SetLanguage(isFirst: false, langs[index])));

        // ---- 翻译服务：单独一组，一行推进去
        _content.Children.Add(new Border { Height = 8 });
        AddSubpageRow(T("翻译服务"), string.Empty, () => OpenSubpage("translate", "services"), ServicesValue(store));

        // ---- 行为
        _content.Children.Add(SettingsUi.Section(T("行为")));
        // 复制即译三档（PLAN-v29 T3，同 mac）：两个设置合成一个下拉——CopyTranslate 开着就是每次复制（托盘、浮窗上的开关也是它），
        // 关着再看连按两下 Ctrl+C
        Anchor("translate.copyToTranslate", AddCombo(T("复制即译"), string.Empty, new[] { T("关"), T("每次复制"), T("连按两下 Ctrl+C") },
            settings.CopyTranslate ? 1 : settings.TranslateCopyTwice ? 2 : 0, index =>
            {
                settings.CopyTranslate = index == 1;
                settings.TranslateCopyTwice = index == 2;
                SettingsService.Save();
                TranslateHost.ApplyCopyTranslate();
            }, T("网址、路径和数字不翻。")));
        Border? copyRecognized = null;
        string CopyRecognizedInfo() => settings.TranslateAutoCopy
            ? T("识别出来就放进剪贴板；译文出来后，剪贴板换成译文（开着「自动复制译文」）。")
            : T("识别出来就放进剪贴板，Ctrl+V 能直接粘贴；关着时只记进剪贴板历史。");
        Anchor("translate.autoCopy", AddToggle(T("自动复制译文"), string.Empty, settings.TranslateAutoCopy, isOn =>
        {
            settings.TranslateAutoCopy = isOn;
            SettingsService.Save();
            SettingsUi.SetInfo(copyRecognized, CopyRecognizedInfo());
        }, T("复制即译弹出的翻译不会自动复制，免得覆盖你刚复制的原文。")));
        // 截图翻译的两行（PLAN-v41 R209，mac f0c40a27 可发现性 L1：issue #74 问过的不放「高级」）。两种结果各一张缩略图（PLAN-v53）；键照旧。
        // 删掉了的选项（PLAN-v73，mac 3f5dfef9，默认盖回原图；浮条上的「在浮窗里看」照常）：改过才列
        RetiredRow("translate.overlay", () => AddCard(Thumbnails.Row(T("截图翻译"),
            index => index == 1 ? T("译文按原来的位置盖回图上") : T("在翻译浮窗里看，能对比几个服务"),
            T("盖回原图：截图翻译和截图工具栏里的「翻译」都留在截图页里，译文按原来的位置盖回图上，可以接着标注、复制、保存。在浮窗里看：能对比几个服务、复制译文。"),
            new[] { T("在浮窗里看"), T("盖回原图") }, index => Thumbnails.TranslateOverlay(index == 1), settings.TranslateScreenshotOverlay ? 1 : 0, index =>
            {
                settings.TranslateScreenshotOverlay = index == 1;
                SettingsService.Save();
            })));
        copyRecognized = Anchor("translate.copyRecognized", AddToggle(T("截图翻译时复制识别出的原文"), string.Empty,
            settings.TranslateCopyRecognized, isOn =>
            {
                settings.TranslateCopyRecognized = isOn;
                SettingsService.Save();
            }, CopyRecognizedInfo()));

        // ---- 查词与朗读、翻译历史（推进去的子页；历史管数据，翻译关着也进得去）
        _content.Children.Add(new Border { Height = 8 });
        AddSubpageRow(T("查词与朗读"), string.Empty, () => OpenSubpage("translate", "lookup"),
            SettingsSummary.Lookup(settings.TranslateWordLookup, WordVoiceChoice.Index(settings.TranslateWordRecording, settings.TranslateWordAccent)));
        // 两个推进行各在一个框里（mac 两个 Section）
        _content.Children.Add(new Border { Height = 8 });
        Ungated(AddSubpageRow(T("翻译历史"), string.Empty, () => OpenSubpage("translate", "history"),
            SettingsSummary.TranslateHistory(settings.TranslateHistoryEnabled, settings.TranslateHistoryLimit)));

        _content.Children.Add(new Border { Height = 8 });
        // 跟着功能变灰（同 mac：翻译关着时快捷键页也没有这一节）
        Anchor("translate.keys", AddShortcutsRow("translate", T("翻译浮窗里的按键"),
            T("Enter 翻译，Ctrl+1–9 复制结果，Ctrl+H 看历史"),
            T("Ctrl+R 重新翻译；划词来的翻译可以「替换原文」。")));
        AddAdvancedRow("translate");
        Log.Info($"settings.translate.build-done services={store.Services.Count}");
    }

    /// <summary>「翻译服务 ›」行尾和子页页头那一句（mac servicesValue）：缺配置的先说（橙字），一个都没开也是橙字，否则列开着的。</summary>
    private static SettingsSummary.RowValue ServicesValue(TranslateServiceStore store)
    {
        var enabled = store.Services.Where(service => service.Enabled).ToList();
        return SettingsSummary.Services(
            enabled.Select(service => TranslateKinds.DisplayName(service.Name)).ToList(),
            enabled.Where(service => ServiceStatus(store, service).Problem).Select(service => TranslateKinds.DisplayName(service.Name)).ToList());
    }

    /// <summary>
    /// 设置 › 翻译 › 翻译服务（PLAN-v53，mac servicesPage）：整张列表，「+」在组标题右边；点一行推进到那个服务的详情，没有「−」
    /// （删除在详情页底部、右键、键盘 Delete）。
    /// </summary>
    private void BuildTranslateServices(TranslateServiceStore store)
    {
        AddSubpageHeader("translate", "services", () => ServicesValue(store));
        var listName = T("翻译服务（拖动排序）");
        _addServiceButton = AddServiceButton(store);
        // PLAN-v29 T5：照 mac（mac 是「除了系统翻译（离线，macOS 26 起），原文都要…」；Windows 没有能用的系统翻译，去掉前半句）
        _content.Children.Add(Anchor("translate.services", (FrameworkElement)SettingsUi.Section(T("已添加的服务"), null,
            T("原文都要联网发给所选的服务。拖动调整顺序，结果按这个顺序显示；排在最前、翻译成功的那个服务的结果写入历史、用于自动复制和收藏。点一行进入设置。删掉的内置服务可以从「+」加回来，密钥还在。"),
            ListEditBar(listName, _addServiceButton))));
        // 拖动排序（mac 有序列表，N12）；右键的上移 / 下移照旧。
        var services = store.Services.ToList();
        var serviceRows = services.Select((service, index) => ServiceRow(store, service, index, services.Count)).ToList();
        _content.Children.Add(ReorderableList(serviceRows, listName, order =>
        {
            // 页面开着时同步换了列表：别拿建页时那份把别的电脑刚改的盖掉，换成新的（第四轮体检 E19）。
            if (!ReferenceEquals(store.Services, _shownServices))
            {
                NoticeHost.Show(T("翻译服务刚从别的电脑同步过来"), T("这一页换成了最新的，再拖一次"), NoticeTone.Warning);
            }
            else
            {
                store.ReplaceServices(order.Select(index => services[index]).ToList());
            }

            BuildPage("translate");
        }));
        if (TranslateServiceStore.BuiltinZhipuKey is null)
        {
            _content.Children.Add(SettingsUi.Footnote(T("这个构建没有内置智谱 key：要使用免费的智谱，请点进去填自己的 API Key。")));
        }
    }

    /// <summary>设置 › 翻译 › 查词与朗读：大模型按词典回答、英文单词发音（真人 / 系统声音 × 美音 / 英音，一个下拉）、朗读速度。</summary>
    private void BuildTranslateLookup()
    {
        var settings = SettingsService.Current;
        var voice = WordVoiceChoice.Index(settings.TranslateWordRecording, settings.TranslateWordAccent);
        // 页头一句同推进行行尾（mac lookupValue）
        AddSubpageHeader("translate", "lookup", () => SettingsSummary.Lookup(settings.TranslateWordLookup,
            WordVoiceChoice.Index(settings.TranslateWordRecording, settings.TranslateWordAccent)));
        // 两组「查词」「朗读」（mac TranslateTab 查词与朗读子页）
        _content.Children.Add(SettingsUi.Section(T("查词")));
        // 一整行标题、没有 ⓘ（mac TranslateTab：「查单个词时不自动复制…」挂在系统词典那一行，Windows 没有那一行）
        Anchor("translate.wordMode", AddToggle(T("查单个词时大模型按词典回答（读音、词性、例句）"), string.Empty, settings.TranslateWordLookup, isOn =>
        {
            settings.TranslateWordLookup = isOn;
            SettingsService.Save();
        }));
        _content.Children.Add(SettingsUi.Section(T("朗读")));
        // 英文单词发音（PLAN-v28 X7：真人发音的开关和美音 / 英音合成一个下拉，键不变、只写变了的那个）
        // 试听：照现在选的念一个词（真人发音开着时会把这个词发给有道，同浮窗里的喇叭）
        var voices = SettingsUi.Combo(WordVoiceChoice.Titles, voice, index =>
        {
            var (recording, accent) = WordVoiceChoice.Writes(settings.TranslateWordRecording, settings.TranslateWordAccent, index);
            if (recording is { } on)
            {
                settings.TranslateWordRecording = on;
            }

            if (accent is { } chosen)
            {
                settings.TranslateWordAccent = chosen;
            }

            SettingsService.Save();
        }, T("英文单词发音"));
        _content.Children.Add(Anchor("translate.pronunciation", SettingsUi.Card(T("英文单词发音"), T("真人发音会把单词发给有道"),
            SettingsUi.Beside(SettingsUi.Audition(T("试听"), () => Speech.ToggleWord("hello")), voices),
            info: T("取不到时用系统声音。句子用系统声音，可以在 Windows 设置 › 时间和语言 › 语音 里添加音质更好的声音。"))));
        // 横排单选（同 mac radioGroup：四档）；试听照现在选的速度用系统声音读一句（界面是什么语言就读什么语言的）
        var speeds = SettingsUi.Radios(
            SpeechSpeed.Titles.Select(speed => speed.Any(c => c is >= '\u4e00' and <= '\u9fff') ? T(speed) : speed).ToArray(), SpeechSpeed.IndexOf(settings.TranslateSpeechSpeed), index =>
            {
                settings.TranslateSpeechSpeed = SpeechSpeed.Choices[index];
                SettingsService.Save();
            }, T("朗读速度"));
        var hear = SettingsUi.Audition(T("试听"), () =>
        {
            var sample = T("这是朗读速度的试听，原文、译文和单词都按这个速度读。");
            Speech.Toggle(sample, Langs.Detect(sample)?.Code());
        });
        _content.Children.Add(Anchor("translate.speechSpeed", SettingsUi.Card(T("朗读速度"), T("原文、译文和单词的小喇叭都按它读，练听力可以放慢"),
            SettingsUi.Beside(hear, speeds))));
    }

    /// <summary>设置 › 翻译 › 翻译历史：记录翻译历史、最多保留几条、导出和清空。翻译关着也能进来导出、清空（管数据）。</summary>
    private void BuildTranslateHistory()
    {
        var settings = SettingsService.Current;
        // 页头一句同推进行行尾（mac：关 / 不限 / 最多 5000 条）
        AddSubpageHeader("translate", "history", () => SettingsSummary.TranslateHistory(settings.TranslateHistoryEnabled, settings.TranslateHistoryLimit));
        Border? limitCard = null;
        Anchor("translate.history", AddToggle(T("记录翻译历史"), string.Empty, settings.TranslateHistoryEnabled, isOn =>
        {
            settings.TranslateHistoryEnabled = isOn;
            SettingsService.Save();
            if (limitCard is not null)
            {
                SetCardEnabled(limitCard, isOn);
            }
        }));
        // 删掉了的选项（PLAN-v53）：改过才列
        limitCard = (Border?)RetiredRow("translate.historyLimit", () =>
        {
            var limits = new[] { 1000, 5000, 0 };
            return Ungated(AddCard(SettingsUi.Card(T("历史最多保留"), string.Empty,
                SettingsUi.Segmented(new[] { T("1000 条"), T("5000 条"), T("不限") },
                    Math.Max(0, Array.IndexOf(limits, settings.TranslateHistoryLimit)), index =>
                    {
                        settings.TranslateHistoryLimit = limits[index];
                        SettingsService.Save();
                    }, T("历史最多保留")),
                info: T("收藏的记录不算在保留条数里、永不清理。"))));
        });
        if (limitCard is not null)
        {
            SetCardEnabled(limitCard, settings.TranslateHistoryEnabled);
        }

        var exportMenu = new MenuFlyout();
        foreach (var (favoritesOnly, anki, title) in HistoryMenu.Exports)
        {
            var item = new MenuFlyoutItem { Text = title };
            item.Click += (_, _) => _ = HistoryMenu.ExportAsync(AppWindow.Id, favoritesOnly, anki);
            exportMenu.Items.Add(item);
        }

        var export = new DropDownButton { Content = T("导出…"), Flyout = exportMenu };
        // 关着「记录翻译历史」也能清（旧记录还在）；和浮窗「⋯」菜单同一个确认框、同一句结果。
        var clear = new Button { Content = T("清空翻译历史…"), Foreground = Theme.Critical() };
        clear.Click += (_, _) => _ = HistoryMenu.ConfirmClearAsync(_content.XamlRoot);
        var historyButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        historyButtons.Children.Add(export);
        historyButtons.Children.Add(clear);
        _content.Children.Add(Ungated(Anchor("translate.historyExport", SettingsUi.Card(T("导出和清空"), string.Empty, historyButtons))));
    }

    /// <summary>设置 › 翻译 › 高级：译文字号（连一张真卡片预览）、面板大小、翻译前接换行（截图翻译那两行 PLAN-v41 挪到外面「行为」）。</summary>
    private void BuildTranslateAdvanced(TranslateServiceStore store)
    {
        AddAdvancedHeader("translate");
        var settings = SettingsService.Current;
        // 译文字号：滑块 + 一张真卡片（第一个服务）跟着变
        var preview = new TranslateCardView(store.Services.FirstOrDefault() ?? TranslateServiceStore.Builtin(TranslateKinds.Zhipu),
            () => { }, () => { }, () => { }, () => { });
        preview.Root.IsHitTestVisible = false;
        AutomationProperties.SetAccessibilityView(preview.Root, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        void Preview(double scale) => preview.Update(
            new TranslateCard { Service = store.Services.FirstOrDefault() ?? TranslateServiceStore.Builtin(TranslateKinds.Zhipu), State = CardState.Done, Text = FontSample },
            0, scale, collapsed: false, copied: false, Lang.ZhHans);
        var percent = new TextBlock
        {
            Width = 44,
            TextAlignment = TextAlignment.Right,
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            VerticalAlignment = VerticalAlignment.Center,
            Text = $"{settings.TranslateFontScale:P0}",
        };
        var slider = new Slider
        {
            Minimum = 0.8,
            Maximum = 1.6,
            StepFrequency = 0.1,
            SmallChange = 0.1,
            Value = settings.TranslateFontScale,
            Width = 220,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(slider, T("译文字号"));
        // 卡片里的字跟着滑块长大、变小（mac .animation(follow, value: fontScale)）；关了动画效果时当场换
        var follow = new FrameSpring(Preview);
        preview.Root.Unloaded += (_, _) => follow.Stop();
        slider.ValueChanged += (_, args) =>
        {
            var before = settings.TranslateFontScale;
            var scale = Math.Round(args.NewValue, 1);
            settings.TranslateFontScale = scale;
            SettingsService.Save();
            percent.Text = $"{scale:P0}";
            if (Motion.Reduced || preview.Root.XamlRoot is null)
            {
                follow.Stop();
                Preview(scale);
            }
            else
            {
                follow.Start(before, scale, Motion.Follow);
            }
        };
        var sizeControls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        sizeControls.Children.Add(slider);
        sizeControls.Children.Add(percent);
        Preview(settings.TranslateFontScale);
        // 一组「译文字号」：「大小」那一行，下面一张真卡片跟着变（mac「高级…」）；面板大小、接换行是另一组
        _content.Children.Add(SettingsUi.Section(T("译文字号")));
        _content.Children.Add(Anchor("translate.fontScale", SettingsUi.Card(T("大小"), string.Empty, sizeControls)));
        _content.Children.Add(SettingsUi.Row(preview.Root));
        _content.Children.Add(new Border { Height = 8 });
        Anchor("translate.panelSize", AddPanelSizeCard(
            () => Math.Abs(settings.TranslateWindowWidth - TranslateSession.DefaultWidth) > 0.5 || settings.TranslateWindowMaxHeight is not null,
            () =>
            {
                settings.TranslateWindowWidth = TranslateSession.DefaultWidth;
                settings.TranslateWindowMaxHeight = null;
            }, T("拖浮窗的边改大小"), T("拖左右两边改宽度，拖下边改最高多高（内容少时照样变矮）。")));
        Anchor("translate.removeNewlines", AddToggle(T("翻译前把同一段里的换行接起来（适合 PDF 复制的文字）"), string.Empty, settings.TranslateJoinLines, isOn =>
        {
            settings.TranslateJoinLines = isOn;
            SettingsService.Save();
        }, T("PDF 里复制出来的文字常常一行一断：开着时先把同一段里的行接起来再翻，空行照样分段。")));
    }

    /// <summary>第一 / 第二语言选成同一种（简繁也算）就互换，免得「自动」变成中译中。</summary>
    private void SetLanguage(bool isFirst, Lang lang)
    {
        var settings = SettingsService.Current;
        var (first, second) = Langs.Pair(settings.TranslateFirstLanguage, settings.TranslateSecondLanguage);
        var other = isFirst ? second : first;
        var old = isFirst ? first : second;
        if (lang.SameLanguage(other))
        {
            other = old;
        }

        settings.TranslateFirstLanguage = (isFirst ? lang : other).Code();
        settings.TranslateSecondLanguage = (isFirst ? other : lang).Code();
        SettingsService.Save();
        TranslateHost.MarkLanguagesChanged();
        BuildPage("translate");
    }

    /// <summary>
    /// 一个服务一行（mac ServiceListRow）：服务图标 24、名称 + 状态、启用开关、›；点一行进详情，右键 设置… / 上移 / 下移 / 删除。
    /// 内置的直接删（「添加服务」里能加回来，密钥留着），自建的 AI 服务先确认、连密钥一起删。
    /// 排序靠拖（外面的 ReorderableList），右键的上移 / 下移是给键盘和读屏的。
    /// </summary>
    private Border ServiceRow(TranslateServiceStore store, TranslateServiceConfig service, int index, int count)
    {
        var (status, problem) = ServiceStatus(store, service);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        Border? statusCard = null;
        controls.Children.Add(SettingsUi.Toggle(service.Enabled, isOn =>
        {
            service.Enabled = isOn;
            store.Save();
            // 只改这一行的状态说明（以前整页重建，别的服务的开关跟着闪）。
            if (statusCard is not null)
            {
                var (text, bad) = ServiceStatus(store, service);
                SettingsUi.SetDescription(statusCard, text, bad);
            }
        }, T("启用「{0}」", TranslateKinds.DisplayName(service.Name))));
        controls.Children.Add(SettingsUi.Chevron());
        // 不花钱的标「免费」（PLAN-v22 F3）：微软填了自己的 Key 走 Azure 就不标；标了时智谱默认名里的「（免费）」去掉，不说两遍
        var free = TranslateSession.ShowsFree(service.Kind, hasOwnKey: store.Secret(service) is not null);
        var card = SettingsUi.Card(
            // 显示名用 C 的（没改过名的内置服务按界面语言翻，PLAN-v37 C）；标了「免费」时去掉括号里的说明，同卡片标题的短名
            free && service.Name.EndsWith("（免费）", StringComparison.Ordinal) ? TranslateCardView.DisplayName(service.Name) : TranslateKinds.DisplayName(service.Name),
            status,
            controls,
            () => OpenServiceDetail(service.Id),
            leading: ServiceTile.Create(service, 24),
            problem: problem,
            tag: free ? T("免费") : null);
        statusCard = card;

        var menu = new MenuFlyout();
        void Add(string text, bool enabled, Action action, bool danger = false)
            => SettingsUi.AddRowAction(menu, card, text, enabled, action, danger);

        void Move(int offset)
        {
            store.Services.RemoveAt(index);
            store.Services.Insert(index + offset, service);
            store.Save();
            BuildPage("translate");
        }

        Add(T("设置…"), true, () => OpenServiceDetail(service.Id));
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(T("上移"), index > 0, () => Move(-1));
        Add(T("下移"), index < count - 1, () => Move(1));
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(service.Kind == TranslateKinds.Ai ? T("删除…") : T("删除"), true, () => _ = RemoveServiceAsync(store, service), danger: true);
        card.ContextFlyout = menu;
        return card;
    }

    /// <summary>推进到一个服务的详情：压在「翻译服务」子页上面，‹ 退回列表（mac navigation.path = [services, id]）。</summary>
    private void OpenServiceDetail(string id, bool focusKey = false)
    {
        SetSubpage("translate", "services");
        _serviceDetail = id;
        _focusServiceKey = focusKey;
        BuildPage("translate");
    }

    private void CloseServiceDetail()
    {
        _serviceDetail = null;
        BuildPage("translate");
    }

    /// <summary>内置的直接删；自建 AI 先确认（连凭据管理器里的密钥一起删）。</summary>
    private async Task RemoveServiceAsync(TranslateServiceStore store, TranslateServiceConfig service)
    {
        if (service.Kind == TranslateKinds.Ai)
        {
            var dialog = new ContentDialog
            {
                RequestedTheme = Theme.ElementTheme,
                Title = T("删除「{0}」？", TranslateKinds.DisplayName(service.Name)),
                Content = T("会同时删除它保存在凭据管理器里的密钥。"),
                PrimaryButtonText = T("删除"),
                CloseButtonText = T("取消"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = _content.XamlRoot,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
        }

        store.Remove(service.Id);
        _serviceDetail = null;
        BuildPage("translate");
    }

    /// <summary>
    /// 「添加服务」（组标题右边的「+」）：还没加的内置服务（带图标；不花钱的一节「免费」排最前，其余一节「要填密钥」，PLAN-v22 F2）｜
    /// 「AI 服务」子菜单（9 家预设 + 自定义 / Azure）。
    /// 内置的加回来直接启用（密钥是删之前留下的）；AI 服务等测试连接成功再自动启用。加完推进详情（AI 服务光标落在 API Key）。
    /// </summary>
    private Button AddServiceButton(TranslateServiceStore store)
    {
        // 「+」贴着右边：菜单往左展开（同别的列表）
        var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
        var missing = store.MissingBuiltins.ToList();
        foreach (var (title, kinds) in new[]
                 {
                     (T("免费"), missing.Where(TranslateSession.IsFreeKind).ToList()),
                     (T("要填密钥"), missing.Where(kind => !TranslateSession.IsFreeKind(kind)).ToList()),
                 })
        {
            if (kinds.Count == 0)
            {
                continue;
            }

            // WinUI 的 MenuFlyout 没有分节标题：用一行不能点的小字代替（mac Section）
            menu.Items.Add(new MenuFlyoutItem { Text = title, IsEnabled = false, FontSize = 12 });
            foreach (var kind in kinds)
            {
                // 智谱的默认名带着「（免费）」：已经在「免费」那一节里了
                var item = new MenuFlyoutItem
                {
                    Text = TranslateCardView.DisplayName(TranslateKinds.DefaultName(kind)),
                    Icon = MenuLogo(TranslateServiceStore.Builtin(kind)),
                };
                item.Click += (_, _) =>
                {
                    var service = store.AddBuiltin(kind);
                    service.Enabled = true;
                    store.Save();
                    OpenServiceDetail(service.Id);
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new MenuFlyoutSeparator());
        }

        // 子菜单是复数的「AI 服务」，新建服务的默认名是单数：显式键（同 mac）
        var ai = new MenuFlyoutSubItem { Text = L10n.Id("translate.add.aiServices", "AI 服务") };
        foreach (var preset in TranslatePresets.Ai)
        {
            var item = new MenuFlyoutItem { Text = preset.Name, Icon = MenuLogo(preset.Create()) };
            item.Click += (_, _) => OpenServiceDetail(store.AddAi(preset).Id, focusKey: true);
            ai.Items.Add(item);
        }

        ai.Items.Add(new MenuFlyoutSeparator());
        var custom = new MenuFlyoutItem { Text = T("自定义（OpenAI 兼容）…") };
        custom.Click += (_, _) => OpenServiceDetail(store.AddCustomAi().Id, focusKey: true);
        ai.Items.Add(custom);
        var azure = new MenuFlyoutItem { Text = "Azure OpenAI…" };
        azure.Click += (_, _) =>
        {
            var service = store.AddCustomAi();
            service.Name = "Azure OpenAI";
            service.Protocol = "azure";
            store.Save();
            OpenServiceDetail(service.Id, focusKey: true);
        };
        ai.Items.Add(azure);
        menu.Items.Add(ai);
        var add = new Button { Flyout = menu };
        AutomationProperties.SetName(add, T("添加翻译服务"));
        ToolTipService.SetToolTip(add, T("添加翻译服务"));
        return add;
    }

    private Button? _addServiceButton;

    /// <summary>UI 截图自检（PLAN-v22 F2）：在「翻译服务」子页打开「+」的菜单；CloseAddServiceMenuForProbe 关它。</summary>
    internal void OpenAddServiceMenuForProbe()
    {
        if (_addServiceButton is { Flyout: { } flyout } button)
        {
            // 平时菜单是单独的弹出窗口（可以伸出设置窗），只抓设置窗拍不到：自检里关在窗口里画。
            // 关在窗口里时菜单的亚克力在抓图里是透明的（底下的服务行透上来），垫一层卡片实色
            flyout.ShouldConstrainToRootBounds = true;
            if (flyout is MenuFlyout menu)
            {
                var style = new Style(typeof(MenuFlyoutPresenter)) { BasedOn = Theme.Style("DefaultMenuFlyoutPresenterStyle") };
                style.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Brush("Kitty.CardSolid", Theme.Argb(255, 251, 251, 251))));
                menu.MenuFlyoutPresenterStyle = style;
            }

            flyout.ShowAt(button);
        }
    }

    internal void CloseAddServiceMenuForProbe() => _addServiceButton?.Flyout?.Hide();

    /// <summary>菜单项上的服务 logo（没有官方 logo 的就不放图标）。</summary>
    private static IconElement? MenuLogo(TranslateServiceConfig service)
        => ServiceBadge.Logo(service.Kind, service.Protocol, service.BaseUrl, service.Name) is { } logo
            ? new ImageIcon { Source = new BitmapImage(new Uri($"ms-appx:///Resources/ServiceLogo/{logo}.png")) }
            : null;

    /// <summary>服务行和详情页头的状态字（mac settingsStatus）：缺了要填的、且服务开着时算问题（橙字）。</summary>
    private static (string Text, bool Problem) ServiceStatus(TranslateServiceStore store, TranslateServiceConfig service)
    {
        var (text, missing) = service.Kind switch
        {
            TranslateKinds.Zhipu => store.Secret(service) is null && TranslateServiceStore.BuiltinZhipuKey is null
                ? (T("未填密钥"), true)
                : (TranslatePresets.ZhipuModel(service.Model), false),
            TranslateKinds.Ai => AiProviderStatus(store, service),
            TranslateKinds.DeepL => service.UsesDeepLX == true
                ? string.IsNullOrWhiteSpace(service.BaseUrl) ? (T("未填 DeepLX 地址"), true) : (T("DeepLX（自建）"), false)
                : store.Secret(service) is null ? (T("未填密钥"), true) : (T("官方 API"), false),
            // 「免费」是服务行上的标签（PLAN-v22 F3），这里不再写
            TranslateKinds.Microsoft => (store.Secret(service) is null ? T("Edge 接口") : T("Azure 翻译"), false),
            TranslateKinds.YoudaoDict => (T("只查单词"), false),
            TranslateKinds.Bilibili => (BiliIndexProvider.Model(service.Model), false),
            // 系统翻译、不认识的种类：留在列表里（同步、导出原样带回去），翻译时不开卡（V2、V3）
            TranslateKinds.Apple => (T("只在 Mac 上能用"), false),
            _ when !TranslateKinds.IsRunnable(service.Kind) => (T("这一版不认识这个服务，更新后可用"), false),
            _ => TranslateKinds.SecretFields(service.Kind).All(field => store.Secret(service, field) is not null)
                ? (T("已填密钥"), false)
                : (T("未填密钥"), true),
        };
        return (text, missing && service.Enabled);
    }

    private static (string, bool) AiProviderStatus(TranslateServiceStore store, TranslateServiceConfig service)
    {
        var protocol = AiEndpoint.ParseProtocol(service.Protocol);
        if (protocol != AiProtocol.Anthropic && string.IsNullOrWhiteSpace(service.BaseUrl))
        {
            return (T("未填服务地址"), true);
        }

        // 公网地址没填 Key 的不发请求（第四轮体检 E20，AiServiceProvider 同一条），这里先说清楚；先说 Key 再说模型（mac settingsStatus 的顺序）。
        if (store.Secret(service) is null && AiEndpoint.Resolve(service.BaseUrl, protocol) is { } url &&
            !AiEndpoint.IsLocalNetwork(url))
        {
            return (T("未填 API Key"), true);
        }

        if (string.IsNullOrWhiteSpace(service.Model))
        {
            return (T("未填模型"), true);
        }

        return ($"{ProtocolTitle(protocol)} · {service.Model.Trim()}", false);
    }

    private static string ProtocolTitle(AiProtocol protocol) => protocol switch
    {
        AiProtocol.Azure => "Azure OpenAI",
        AiProtocol.Anthropic => "Anthropic",
        _ => T("OpenAI 兼容"),
    };

    // ---- 服务详情（子页）

    private void BuildServiceDetail(TranslateServiceStore store, TranslateServiceConfig service)
    {
        // 页头：40 的服务图标 + 状态（改了就跟着变）；名称在工具栏里，‹ 回「翻译服务」那张列表
        var (rename, status) = AddDetailHeader(T("翻译服务"), TranslateKinds.DisplayName(service.Name), ServiceTile.Create(service, 40));
        void RefreshStatus()
        {
            var (text, problem) = ServiceStatus(store, service);
            rename(TranslateKinds.DisplayName(service.Name));
            status.Text = text;
            status.Foreground = problem ? Theme.Caution() : Theme.SecondaryText();
        }

        RefreshStatus();

        // 改了设置或密钥，上一次的测试结果就收掉（mac 2027-01-01：原来一直写着，说的是改之前的）；那一行在下面建
        Action? dropOldResult = null;
        void Save()
        {
            store.Save();
            RefreshStatus();
            dropOldResult?.Invoke();
        }

        // 单独一组框里的一行（mac Section { DangerButton }）。内置的也能在这里删（mac 2027-01-01，原来只有列表里能删）：规矩同列表，
        // 自建的先确认、内置的直接删（「+」里能加回来，密钥留着）
        void AddDelete()
        {
            var delete = new Button { Content = service.Kind == TranslateKinds.Ai ? T("删除…") : T("删除"), Foreground = Theme.Critical() };
            delete.Click += (_, _) => _ = RemoveServiceAsync(store, service);
            _content.Children.Add(SettingsUi.Row(delete));
        }

        // ---- 启用 + 各服务自己的选项
        var enabled = SettingsUi.Toggle(service.Enabled, isOn =>
        {
            service.Enabled = isOn;
            Save();
        }, T("启用"));
        _content.Children.Add(SettingsUi.Card(T("启用"), string.Empty, enabled, info: T("开着时翻译浮窗里多一张它的结果卡，按服务列表里的顺序排。")));

        AutoSuggestBox? modelBox = null;
        var models = new List<string>();
        Button? refresh = null;
        ProgressRing? fetching = null;
        DispatcherQueueTimerHolder? autoFetch = null;
        // ↻ 能不能点（mac：取不了列表时灰掉）：地址、协议、Key 变了重算
        Action? syncRefresh = null;
        PasswordBox? apiKey = null;

        switch (service.Kind)
        {
            case TranslateKinds.Zhipu:
                var zhipuModels = new[] { "glm-4-flash", "glm-4.7-flash" };
                _content.Children.Add(SettingsUi.Card(T("模型"), string.Empty,
                    SettingsUi.Segmented(zhipuModels, Array.IndexOf(zhipuModels, TranslatePresets.ZhipuModel(service.Model)), index =>
                    {
                        service.Model = zhipuModels[index];
                        Save();
                    }, T("模型"))));
                break;
            case TranslateKinds.Bilibili:
                // 三种规模，段上的字去掉共同的前缀（Index-Translate-35B-A3B → 35B-A3B），不然放不下；隐私说明在这一组的页脚（下面）
                var indexModels = BiliIndexProvider.Models;
                _content.Children.Add(SettingsUi.Card(T("模型"), string.Empty,
                    SettingsUi.Segmented(indexModels.Select(model => model.Replace("Index-Translate-", string.Empty)).ToArray(),
                        Array.IndexOf(indexModels, BiliIndexProvider.Model(service.Model)), index =>
                        {
                            service.Model = indexModels[index];
                            Save();
                        }, T("模型"))));
                break;
            case TranslateKinds.Ai:
                var name = Field(service.Name, T("名称"), text =>
                {
                    if (text.Trim().Length > 0)
                    {
                        service.Name = text.Trim();
                        Save();
                    }
                });
                _content.Children.Add(SettingsUi.Card(T("名称"), string.Empty, name));
                var protocols = new[] { AiProtocol.OpenAi, AiProtocol.Azure, AiProtocol.Anthropic };
                var address = Field(service.BaseUrl ?? string.Empty, AddressHint(AiEndpoint.ParseProtocol(service.Protocol)), text =>
                {
                    service.BaseUrl = text.Trim();
                    Save();
                    autoFetch?.Restart();
                    syncRefresh?.Invoke();
                });
                _content.Children.Add(SettingsUi.Card(T("协议"), string.Empty,
                    SettingsUi.Segmented(protocols.Select(ProtocolTitle).ToArray(),
                        Array.IndexOf(protocols, AiEndpoint.ParseProtocol(service.Protocol)), index =>
                        {
                            service.Protocol = protocols[index].ToString().ToLowerInvariant();
                            address.PlaceholderText = AddressHint(protocols[index]);
                            Save();
                            autoFetch?.Restart();
                            syncRefresh?.Invoke();
                        }, T("协议"))));
                _content.Children.Add(SettingsUi.Card(T("服务地址"), string.Empty, address));

                modelBox = new AutoSuggestBox
                {
                    Text = service.Model ?? string.Empty,
                    PlaceholderText = T("如 gpt-4o-mini"),
                    Width = 236,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                AutomationProperties.SetName(modelBox, T("模型"));
                modelBox.TextChanged += (box, args) =>
                {
                    if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
                    {
                        box.ItemsSource = AiEndpoint.ModelSuggestions(models, box.Text);
                    }

                    service.Model = box.Text.Trim();
                    Save();
                };
                modelBox.GotFocus += (box, _) =>
                {
                    if (box is AutoSuggestBox suggest && models.Count > 0)
                    {
                        suggest.ItemsSource = AiEndpoint.ModelSuggestions(models, suggest.Text);
                        suggest.IsSuggestionListOpen = true;
                    }
                };
                fetching = new ProgressRing { Width = 16, Height = 16, IsActive = false, Visibility = Visibility.Collapsed };
                refresh = new Button
                {
                    Content = new FontIcon { Glyph = Glyphs.Refresh, FontSize = 13 },
                    Padding = new Thickness(6),
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0),
                };
                ToolTipService.SetToolTip(refresh, T("重新读取服务端的模型列表"));
                AutomationProperties.SetName(refresh, T("重新读取模型列表"));
                var modelRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
                modelRow.Children.Add(modelBox);
                modelRow.Children.Add(refresh);
                modelRow.Children.Add(fetching);
                _content.Children.Add(SettingsUi.Card(T("模型"), string.Empty, modelRow));
                break;
            case TranslateKinds.DeepL:
                var deepLx = Field(service.BaseUrl ?? string.Empty, T("如 http://127.0.0.1:1188/translate"), text =>
                {
                    service.BaseUrl = text.Trim();
                    Save();
                });
                var deepLxCard = SettingsUi.Card(T("DeepLX 地址"), string.Empty, deepLx);
                deepLxCard.Visibility = service.UsesDeepLX == true ? Visibility.Visible : Visibility.Collapsed;
                _content.Children.Add(SettingsUi.Card(T("接口"), string.Empty,
                    SettingsUi.Segmented(new[] { T("官方 API"), T("DeepLX（自建）") }, service.UsesDeepLX == true ? 1 : 0, index =>
                    {
                        service.UsesDeepLX = index == 1;
                        deepLxCard.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
                        Save();
                    }, T("接口"))));
                _content.Children.Add(deepLxCard);
                break;
            case TranslateKinds.Microsoft:
                _content.Children.Add(SettingsUi.Card(T("区域"), string.Empty, Field(service.Region ?? string.Empty, T("填了 Key 才需要，如 eastasia"), text =>
                {
                    service.Region = text.Trim().Length == 0 ? null : text.Trim();
                    Save();
                })));
                break;
            case TranslateKinds.Aliyun:
                // 要先开通机器翻译、再建 AccessKey（PLAN-v49 T1，mac 2026-12-18）：两个控制台各一颗按钮
                var activate = new Button { Content = T("开通") };
                activate.Click += (_, _) => LauncherOpeners.Start("https://mt.console.aliyun.com/basic");
                var createKey = new Button { Content = T("建 AccessKey") };
                createKey.Click += (_, _) => LauncherOpeners.Start("https://ram.console.aliyun.com/users");
                _content.Children.Add(SettingsUi.Card(
                    T("开通和密钥"),
                    T("先开通机器翻译，再建一个只授权机器翻译的 RAM 用户、用它的 AccessKey"),
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { activate, createKey } },
                    info: T("RAM 用户在 访问控制 › 用户 里建，授权 AliyunMTFullAccess。主账号的 AccessKey 能动整个账号，不建议填。")));
                break;
        }

        // 第一组的页脚（mac 详情页：哔哩哔哩 2026-11-27 用户要的；智谱是产品体检 D3，新装默认就是它，开着复制即译时每次复制的外语都发过去）
        if (service.Kind == TranslateKinds.Bilibili)
        {
            _content.Children.Add(SettingsUi.Footnote(
                T("要翻译的文字会发到哔哩哔哩的服务器。官方没有公布这个接口的使用条款和隐私说明；默认的 35B-A3B 是官方标明的预览版，效果和能不能用都可能变化。")));
        }
        else if (service.Kind == TranslateKinds.Zhipu)
        {
            _content.Children.Add(SettingsUi.Footnote(T("要翻译的文字会发到智谱的服务器；开着复制即译时，复制的文字也会发过去。")));
        }
        else if (service.Kind == TranslateKinds.Aliyun)
        {
            // 文字发到哪、免费额度用完会扣钱（mac 2026-12-18）
            _content.Children.Add(SettingsUi.Footnote(T("要翻译的文字会发到阿里云（华东 1 杭州）的服务器。每月前 100 万字符免费，超出后按量收费、记在你的阿里云账单上。")));
        }

        // 系统翻译、不认识的种类：只有启用开关（V2、V3）
        if (!TranslateKinds.IsRunnable(service.Kind))
        {
            _content.Children.Add(SettingsUi.Footnote(service.Kind == TranslateKinds.Apple
                ? T("系统翻译用的是 Mac 自带的翻译，这台电脑上用不了；留着是为了同步和导出时原样带回 Mac。")
                : T("这一版不认识这个服务（可能来自更新版本或 Mac），更新后可用；留着是为了同步和导出时原样带回去。")));
            AddDelete();
            return;
        }

        // ---- 浮窗里的回答（PLAN-v26 T3，mac 0.10.1 issue #35）：大模型服务才有；讲解关着存 null，附加要求空着存 null、截到上限
        if (TranslateCardView.IsStreamingKind(service.Kind))
        {
            _content.Children.Add(SettingsUi.Section(T("浮窗里的回答")));
            _content.Children.Add(SettingsUi.Card(T("讲解外文句子"), T("查一句外文时给出译文、三到五个重点词和句型；单个词照 查词 的设置"),
                SettingsUi.Toggle(service.ExplainsSentences == true, isOn =>
                {
                    service.ExplainsSentences = isOn ? true : null;
                    Save();
                }, T("讲解外文句子")), info: T("只讲译成第一语言的一句外文；几句话、长段落照常只给译文。")));
            // 一段话：标题和说明在上、整行宽的输入框在下（右对齐的单行框放不下几句话）
            var extra = new TextBox
            {
                Text = service.ExtraPrompt ?? string.Empty,
                PlaceholderText = T("如：术语保留英文；每个词多给一个例句"),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 64,
                MaxHeight = 150,
            };
            AutomationProperties.SetName(extra, T("附加要求"));
            extra.TextChanged += (_, _) =>
            {
                service.ExtraPrompt = ExtraPrompt.Stored(extra.Text);
                Save();
            };
            var extraTexts = new StackPanel { Spacing = 2 };
            extraTexts.Children.Add(new TextBlock { Text = T("附加要求"), FontSize = 14 });
            extraTexts.Children.Add(new TextBlock
            {
                Text = T("接在内置的提示词后面，翻译、查词、讲解都用"),
                FontSize = Theme.FontSize("Kitty.FontSize.Label"),
                Foreground = Theme.SecondaryText(),
                TextWrapping = TextWrapping.Wrap,
            });
            var extraInfo = SettingsUi.InfoButton(T("附加要求"), T("比如写「更口语一些」「术语保留英文」，翻译、查词、讲解时都照着做。"));
            extraInfo.VerticalAlignment = VerticalAlignment.Top;
            var extraHead = new Grid { ColumnSpacing = 8 };
            extraHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            extraHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            extraHead.Children.Add(extraTexts);
            Grid.SetColumn(extraInfo, 1);
            extraHead.Children.Add(extraInfo);
            var extraRow = SettingsUi.Row(new StackPanel { Spacing = 6, Children = { extraHead, extra } });
            SettingsUi.RevealsInfo(extraRow, extraInfo);
            _content.Children.Add(extraRow);
            _content.Children.Add(SettingsUi.Footnote(
                T("只在翻译浮窗里用；划词翻译并替换、截图翻译盖回截图照旧只要译文。讲解比译文长，用的额度也多。")));
        }

        // ---- 密钥：预先填好已存的（掩码显示），改了就存；清空就删掉。不用 key 的（有道词典）没有这一节
        var secretFields = TranslateKinds.SecretFields(service.Kind);
        if (secretFields.Length > 0)
        {
            _content.Children.Add(SettingsUi.Section(T("密钥")));
        }

        foreach (var field in secretFields)
        {
            var box = new PasswordBox
            {
                Password = store.Secret(service, field) ?? string.Empty,
                PlaceholderText = SecretPrompt(service.Kind),
                Width = 260,
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(box, TranslateKinds.SecretLabel(service.Kind, field));
            box.PasswordChanged += (_, _) =>
            {
                var value = box.Password.Trim();
                store.SetSecret(service, value.Length == 0 ? null : value, field);
                RefreshStatus();
                dropOldResult?.Invoke();
                autoFetch?.Restart();
                syncRefresh?.Invoke();
            };
            _content.Children.Add(SettingsUi.Card(TranslateKinds.SecretLabel(service.Kind, field), string.Empty, box));
            apiKey ??= box;
        }

        if (secretFields.Length > 0)
        {
            _content.Children.Add(SettingsUi.Footnote(T("只存在这台电脑的凭据管理器里。")));
        }

        // ---- 附加请求参数（PLAN-v60 §2）：自建的 AI 服务才有，免费的内置服务不给
        if (service.Kind == TranslateKinds.Ai)
        {
            _content.Children.Add(SettingsUi.Section(T("附加请求参数")));
            _content.Children.Add(ExtraBodyRow(service, Save));
            _content.Children.Add(SettingsUi.Footnote(
                T("翻译浮窗、划词翻译并替换、截图翻译和「测试连接」都带上，只留在这台电脑、不跟着同步。内容明文存在设置和导出的文件里，别把密钥写在这里。")));
        }

        // ---- 测试连接：没有组标题的一组（mac Section + 页脚）；前面是一张卡时（有道词典只有「启用」）隔开，别连进上一组的框
        if (_content.Children.LastOrDefault() is not TextBlock)
        {
            _content.Children.Add(new Border { Height = 8 });
        }

        var test = new Button { Content = T("测试连接") };
        var busy = new ProgressRing { Width = 16, Height = 16, IsActive = false, Visibility = Visibility.Collapsed };
        var resultIcon = new FontIcon { FontSize = 13, Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
        var resultText = new TextBlock
        {
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 360,
            IsTextSelectionEnabled = true,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // 结果说的是哪一份配置：只有「启用」不算（测试成功会自己打开它）。带着密钥，只在内存里比，不进日志
        string Configuration() => string.Join('\n', new[]
        {
            service.Name, service.Model, service.BaseUrl, service.Protocol, service.Region, service.UsesDeepLX?.ToString(),
            service.ExplainsSentences?.ToString(), service.ExtraPrompt, service.ExtraBody,
        }.Concat(secretFields.Select(field => store.Secret(service, field))));
        string? shownFor = null;
        void ShowResult(bool? ok, string text)
        {
            shownFor = ok is null ? null : Configuration();
            resultIcon.Visibility = ok is null ? Visibility.Collapsed : Visibility.Visible;
            resultIcon.Glyph = ok == true ? Glyphs.Check : Glyphs.Error;
            resultIcon.Foreground = ok == true
                ? Theme.Success()
                : Theme.Critical();
            resultText.Text = text;
        }

        dropOldResult = () =>
        {
            if (shownFor is not null && shownFor != Configuration())
            {
                ShowResult(null, string.Empty);
            }
        };
        test.Click += async (_, _) =>
        {
            test.IsEnabled = false;
            busy.IsActive = true;
            busy.Visibility = Visibility.Visible;
            ShowResult(null, string.Empty);
            var asked = Configuration();
            var (ok, text) = await TestServiceAsync(service);
            // 测的时候又改了：这个结果说的是改之前的，不写、也不打开启用
            if (asked == Configuration())
            {
                ShowResult(ok, text);
                // 新加的服务配好了就能用：测试成功时把启用打开。
                if (ok && !service.Enabled)
                {
                    service.Enabled = true;
                    enabled.IsOn = true;
                    Save();
                }
            }

            busy.IsActive = false;
            busy.Visibility = Visibility.Collapsed;
            test.IsEnabled = true;
        };
        var testRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        testRow.Children.Add(test);
        testRow.Children.Add(busy);
        testRow.Children.Add(resultIcon);
        testRow.Children.Add(resultText);
        _content.Children.Add(SettingsUi.Row(testRow));
        _content.Children.Add(SettingsUi.Footnote(TranslateKinds.IsDictionary(service.Kind)
            ? T("查一次 hello。")
            : T("用「Hello, world」做一次英译中。")));

        AddDelete();

        // ---- 模型列表：地址（Anthropic 可空）和 Key（本机 / 局域网不要）齐了就后台取一次，停手 0.6 s 再取；取不到不报错，点 ↻ 才报
        if (service.Kind == TranslateKinds.Ai && modelBox is not null && refresh is not null && fetching is not null)
        {
            var box = modelBox;
            var spinner = fetching;
            var button = refresh;
            syncRefresh = () => button.IsEnabled = !spinner.IsActive && CanFetchModels(store, service);
            async Task FetchAsync(bool quiet)
            {
                if (!CanFetchModels(store, service))
                {
                    if (!quiet)
                    {
                        ShowResult(false, T("先填服务地址和 API Key"));
                    }

                    return;
                }

                spinner.IsActive = true;
                spinner.Visibility = Visibility.Visible;
                button.IsEnabled = false;
                if (!quiet)
                {
                    ShowResult(null, string.Empty);
                }

                try
                {
                    var list = await FetchModelsAsync(store, service);
                    models.Clear();
                    models.AddRange(list);
                    if (!quiet)
                    {
                        ShowResult(list.Count > 0, list.Count > 0 ? T("找到 {0} 个模型，在「模型」里打字时会列出来", list.Count) : T("服务端没有返回模型"));
                    }
                }
                catch (Exception ex)
                {
                    if (!quiet)
                    {
                        ShowResult(false, ex is TranslateError ? ex.Message : ErrorText.For(ex));
                    }
                }
                finally
                {
                    spinner.IsActive = false;
                    spinner.Visibility = Visibility.Collapsed;
                    syncRefresh?.Invoke();
                }
            }

            button.Click += (_, _) => _ = FetchAsync(quiet: false);
            var timer = new DispatcherQueueTimerHolder(_content.DispatcherQueue, TimeSpan.FromSeconds(0.6), () => _ = FetchAsync(quiet: true));
            autoFetch = timer;
            syncRefresh?.Invoke();
            timer.Restart();
            box.Unloaded += (_, _) => timer.Stop();
        }

        if (_focusServiceKey && apiKey is not null)
        {
            _focusServiceKey = false;
            var focus = apiKey;
            DispatcherQueue.TryEnqueue(() => focus.Focus(FocusState.Programmatic));
        }
    }

    /// <summary>
    /// 附加请求参数那一行：一句说明 + ⓘ、整行宽的多行框、框下的红字。边写边查：写对了当场存；写错的不存（沿用上一次写对的），
    /// 停手 0.6 秒或离开输入框才出红字——写到一半的 JSON 总是错的，每个字都跳红字没法写。
    /// </summary>
    private static Border ExtraBodyRow(TranslateServiceConfig service, Action save)
    {
        var box = new TextBox
        {
            Text = service.ExtraBody ?? string.Empty,
            PlaceholderText = "{\"temperature\": 0.3}",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            IsSpellCheckEnabled = false,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 13,
            MaxLength = ExtraBody.MaxLength,
            MinHeight = 64,
            MaxHeight = 190,
        };
        AutomationProperties.SetName(box, T("附加请求参数"));
        var problem = new TextBlock
        {
            FontSize = 12,
            Foreground = Theme.Critical(),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };
        AutomationProperties.SetLiveSetting(problem, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        void ShowProblem()
        {
            var wrong = ExtraBody.Read(box.Text).Problem;
            problem.Text = wrong is null
                ? string.Empty
                : service.ExtraBody is null
                    ? T("{0}改好之前不带附加参数。", ExtraBodyProblemText(wrong))
                    : T("{0}改好之前沿用上一次写对的。", ExtraBodyProblemText(wrong));
            problem.Visibility = wrong is null ? Visibility.Collapsed : Visibility.Visible;
            AutomationProperties.SetHelpText(box, problem.Text);
        }

        var timer = new DispatcherQueueTimerHolder(box.DispatcherQueue, TimeSpan.FromSeconds(0.6), ShowProblem);
        box.TextChanged += (_, _) =>
        {
            if (ExtraBody.Read(box.Text).Problem is not null)
            {
                timer.Restart();
                return;
            }

            timer.Stop();
            ShowProblem();
            var stored = ExtraBody.Stored(box.Text);
            if (stored != service.ExtraBody)
            {
                service.ExtraBody = stored;
                save();
            }
        };
        box.LostFocus += (_, _) => ShowProblem();
        box.Unloaded += (_, _) => timer.Stop();

        var note = new TextBlock
        {
            Text = T("一个 JSON 对象，逐项加进请求里；和程序自己带的参数同名时用你写的"),
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var info = SettingsUi.InfoButton(T("附加请求参数"),
            T("比如调温度、限制输出长度、开关思考，字段名照服务商的文档写。写了思考相关的参数，就不再自动关思考；写了 max_tokens，就不用程序的上限。model、messages、stream、system 由程序填，不能写。只加进请求的内容，不改请求头。"));
        info.VerticalAlignment = VerticalAlignment.Top;
        var head = new Grid { ColumnSpacing = 8 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(note);
        Grid.SetColumn(info, 1);
        head.Children.Add(info);
        var row = SettingsUi.Row(new StackPanel { Spacing = 6, Children = { head, box, problem } });
        SettingsUi.RevealsInfo(row, info);
        return row;
    }

    /// <summary>附加请求参数错在哪（ExtraBody.Read），一整句。</summary>
    private static string ExtraBodyProblemText(ExtraBodyProblem problem) => problem.Kind switch
    {
        ExtraBodyProblemKind.Syntax => T("第 {0} 行第 {1} 个字附近写错了，不是正确的 JSON。", problem.Line, problem.Column),
        ExtraBodyProblemKind.NotObject => T("要写成花括号括起来的一个 JSON 对象。"),
        ExtraBodyProblemKind.Reserved => T("「{0}」由程序填，不能写在这里。", problem.Field),
        ExtraBodyProblemKind.Duplicate => T("「{0}」写了两遍。", problem.Field),
        _ => T("太长了，最多 {0} 个字。", ExtraBody.MaxLength),
    };

    /// <summary>设置页里的一行输入框：改了就存（每个字都存，没有「保存」）。</summary>
    private static TextBox Field(string text, string placeholder, Action<string> changed)
    {
        var box = new TextBox { Text = text, PlaceholderText = placeholder, Width = 260, VerticalAlignment = VerticalAlignment.Center };
        box.TextChanged += (_, _) => changed(box.Text);
        return box;
    }

    private static string AddressHint(AiProtocol protocol) => protocol switch
    {
        AiProtocol.Azure => T("https://<资源名>.openai.azure.com/openai/v1"),
        AiProtocol.Anthropic => T("留空即 https://api.anthropic.com"),
        _ => T("https://api.openai.com/v1 或本机 http://127.0.0.1:11434/v1"),
    };

    /// <summary>密钥框的提示（mac SecretField.prompt）。</summary>
    private static string SecretPrompt(string kind) => kind switch
    {
        TranslateKinds.Zhipu => TranslateServiceStore.BuiltinZhipuKey is not null ? T("留空使用内置免费额度") : string.Empty,
        TranslateKinds.Ai => T("本机模型可留空"),
        TranslateKinds.DeepL => T("免费版以 :fx 结尾"),
        TranslateKinds.Microsoft => T("留空使用免费的 Edge 接口"),
        _ => string.Empty,
    };

    private static bool CanFetchModels(TranslateServiceStore store, TranslateServiceConfig service)
    {
        var protocol = AiEndpoint.ParseProtocol(service.Protocol);
        return AiEndpoint.Resolve(service.BaseUrl, protocol) is { } url &&
               (store.Secret(service) is not null || AiEndpoint.IsLocalNetwork(url));
    }

    /// <summary>读服务端的模型列表（mac AIService.fetchModels）：15 秒超时。</summary>
    private static async Task<List<string>> FetchModelsAsync(TranslateServiceStore store, TranslateServiceConfig service)
    {
        var protocol = AiEndpoint.ParseProtocol(service.Protocol);
        if (AiEndpoint.Resolve(service.BaseUrl, protocol) is not { } chat || AiEndpoint.ModelsUrl(chat, protocol) is not { } url)
        {
            throw new TranslateError(T("服务地址不正确"), TranslateErrorKind.Config);
        }

        var key = store.Secret(service) ?? string.Empty;
        var headers = new Dictionary<string, string>();
        switch (protocol)
        {
            case AiProtocol.Azure:
                headers["api-key"] = key;
                break;
            case AiProtocol.Anthropic:
                headers["x-api-key"] = key;
                headers["anthropic-version"] = "2023-06-01";
                break;
            default:
                if (key.Length > 0)
                {
                    headers["Authorization"] = "Bearer " + key;
                }

                break;
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        return AiEndpoint.ParseModels(await TranslateHttp.GetTextAsync(url, headers, cts.Token));
    }

    /// <summary>测试连接（B14）：「Hello, world」英译中（两个词，开着查词也不会走单词模式），20 秒超时。</summary>
    private static async Task<(bool Ok, string Text)> TestServiceAsync(TranslateServiceConfig service)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            // 有道词典只查单词：测试查 hello
            var request = TranslateKinds.IsDictionary(service.Kind)
                ? new TranslateRequest("hello", Lang.En, Lang.ZhHans, true)
                : new TranslateRequest("Hello, world", Lang.En, Lang.ZhHans);
            var latest = string.Empty;
            await foreach (var piece in TranslateServiceStore.Translate(service, request, cts.Token))
            {
                latest = piece;
            }

            return string.IsNullOrWhiteSpace(latest) ? (false, T("服务没有返回内容")) : (true, latest);
        }
        catch (TranslateError error)
        {
            return (false, error.Message);
        }
        catch (OperationCanceledException)
        {
            return (false, T("超时（20 秒）"));
        }
        catch (Exception ex)
        {
            return (false, ErrorText.For(ex));
        }
    }

    /// <summary>停手一会儿再做（模型列表：改地址、Key 时每个字都会触发，最后一下过 0.6 s 才取）。</summary>
    private sealed class DispatcherQueueTimerHolder
    {
        private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _timer;

        public DispatcherQueueTimerHolder(Microsoft.UI.Dispatching.DispatcherQueue queue, TimeSpan delay, Action run)
        {
            _timer = queue.CreateTimer();
            _timer.Interval = delay;
            _timer.IsRepeating = false;
            _timer.Tick += (_, _) => run();
        }

        public void Restart()
        {
            _timer.Stop();
            _timer.Start();
        }

        public void Stop() => _timer.Stop();
    }
}
