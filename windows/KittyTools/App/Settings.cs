// 设置：settings.json，带 version，源生成 JSON；写入走临时文件 + File.Replace；
// 读不出来时改名成 settings.broken-<时间>.json，再用默认值启动。
// Save 和 Changed 只许在 UI 线程上用（热键注册、XAML 资源都只认 UI 线程）；Debug 下断言，Release 下自动转回 UI 线程。
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.UI.Dispatching;

namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    public int Version { get; set; } = 7;

    public string Theme { get; set; } = "system";

    public string Accent { get; set; } = "brand";

    public bool AutoCheckUpdates { get; set; } = true;

    /// <summary>已经轻提示过的版本；每个版本只提示一次。</summary>
    public string? NotifiedUpdateVersion { get; set; }

    /// <summary>「跳过这个版本」跳过的那一版（PLAN-v11 F7）：托盘、主界面、启动器底栏不再挂「更新到 x」；更新的版本出来照常。</summary>
    public string? UpdateSkippedVersion { get; set; }

    /// <summary>有新版本时在后台下好，退出时装上，下次打开就是新版本（PLAN-v11 F7，mac X11）。关机 / 注销时不装。</summary>
    public bool UpdateInstallOnQuit { get; set; } = true;

    /// <summary>
    /// 抢先体验（PLAN-v58 测试版频道，mac updateEarlyAccess，默认关）：更新检查也问测试版的清单（windows-beta），4 小时一次。用户的选择，
    /// 跟着同步和导出走（同「自动检查更新」）；关掉时手上发现的、后台下好的测试版都不要了（UpdateService.EarlyAccessChanged）。
    /// </summary>
    public bool UpdateEarlyAccess { get; set; }

    public bool CopyTranslate { get; set; }

    /// <summary>
    /// 复制即译「连按两下 Ctrl+C」（PLAN-v29 T3，mac translateCopyTwice，默认关）：CopyTranslate（= 每次复制）关着时，选中后很快按两次
    /// Ctrl+C 才弹翻译；CopyTranslate 开着时这一项不起作用。托盘、浮窗上的「复制即译」只管 CopyTranslate（同 mac）。
    /// </summary>
    public bool TranslateCopyTwice { get; set; }

    /// <summary>保留天数：1 / 7 / 30 / 90 / 365 / 0（永久）。</summary>
    public int ClipboardRetentionDays { get; set; } = 7;

    /// <summary>普通图片总占用上限（MB），0 = 不限。</summary>
    public int ClipboardImageBudgetMB { get; set; } = 512;

    public bool ClipboardBlockSensitive { get; set; } = true;

    /// <summary>链接预览（第三版 §5）：选中「只有一个网址」的文本时取标题 / 描述 / 头图。</summary>
    public bool LinkPreviews { get; set; } = true;

    // PLAN-v9-clipboard 6g（= PLAN-v9 C1，默认值照 mac Prefs）。字段名进了 settings.json，以后别改。

    /// <summary>显示透镜：选中的条目原地展开预览；关掉就是纯列表（mac clipboardShowPreview，默认开）。</summary>
    public bool ClipboardShowLens { get; set; } = true;

    /// <summary>打关键词展开片段（PLAN-v26 C5，mac clipboardSnippetExpand，默认开；没有片段设关键词时不听键盘）。</summary>
    public bool ClipboardSnippetExpand { get; set; } = true;

    /// <summary>
    /// 在这些应用里不展开片段（PLAN-v30 §1，mac clipboardSnippetExcluded；设置 › 片段 › 高级）：exe 名，认法同「不记录」那张（ClipboardSourceRules）。
    /// null = 0.5.0 之前存的设置（那时展开借剪贴板「不记录」的名单）：加载时照抄那一张（SettingsDefaults.Apply），升级后不展开的程序不变；
    /// 新装是同一个默认（几个密码管理器，同 mac 默认 = 剪贴板「不记录」的默认）。只在 Windows 之间同步（C 组，mac 存 bundle id）。
    /// </summary>
    public List<string>? ClipboardSnippetExcluded { get; set; }

    /// <summary>
    /// 用 Win+V 打开剪贴板（issue #66，Windows 独有，默认关；钩子是 Shell/WinVHook）。这台电脑自己的：不在同步对照表里，不导出、不同步、
    /// 不跟着恢复默认（别的电脑不该替这台装上键盘钩子）。
    /// </summary>
    public bool ClipboardWinV { get; set; }

    /// <summary>列表里直接显示图片（PLAN-v26 C2，mac clipboardImageRows，默认开）。</summary>
    public bool ClipboardImageRows { get; set; } = true;

    /// <summary>单击条目直接粘贴（mac clipboardPasteOnClick，默认关）。</summary>
    public bool ClipboardPasteOnClick { get; set; }

    /// <summary>
    /// 剪贴板面板出现在哪（PLAN-v12 N2，mac clipboardPanelPosition b923b882，值也同 mac，跟着导出导入）：
    /// top = 鼠标所在屏的上方正中（默认）/ mouse = 光标右下（放不下翻到左边 / 上边）/ last = 上次拖到的地方（没拖过按屏幕上方）。
    /// 启动器同一套（LauncherPanelPosition）。
    /// </summary>
    public string ClipboardPanelPosition { get; set; } = "top";

    /// <summary>
    /// 剪贴板面板的样子（PLAN-v39，mac clipboardStyle，issue #88，值同 mac，跟着导出和同步）：list = 屏幕上方的列表（默认）/
    /// cards = 屏幕底部横跨的一排卡片。卡片固定在屏幕底部，不看「面板位置」「面板大小」。
    /// </summary>
    public string ClipboardStyle { get; set; } = "list";

    /// <summary>启动器出现在哪（mac launcherPanelPosition）：同 ClipboardPanelPosition。</summary>
    public string LauncherPanelPosition { get; set; } = "top";

    /// <summary>
    /// 主界面（PLAN-v29 M1 M2，设置 › 通用 › 托盘；键名、存法同 mac homeOrder / homeHidden / homeGrouped / homeCommands）：
    /// 格子挪过的先后、藏掉的格子、放上来的启动器命令都是一行一个编号（读的时候过 Core HomeLayout.Ids，不信它）；空着 = 照原来的先后、全显示。
    /// 格子的编号是 Windows 的动作名，和 mac 的不一样：只在 Windows 之间同步（C 组），跟着导出导入。
    /// 原来的 HomeIconStyle（单色 / 彩色）同 mac d59f21eb 删了：旧 settings.json 里的值读的时候丢掉，导入、同步来的当不认识的键。
    /// </summary>
    public string HomeOrder { get; set; } = string.Empty;

    public string HomeHidden { get; set; } = string.Empty;

    /// <summary>主界面按功能分组（默认开）；关掉是一整片、没有节标题。</summary>
    public bool HomeGrouped { get; set; } = true;

    public string HomeCommands { get; set; } = string.Empty;

    /// <summary>
    /// 设置 › 通用「提示」的另三行（PLAN-v29 G1，mac 0.10.5 a200851e，键照 mac、和 mac 互认）：停多久（islandNoticeLength：short / standard / long，
    /// 默认 standard，Core NoticeRules）、全屏时藏起来（islandHidesInFullScreen，默认关）、截图录屏时藏起来（islandHidesFromCapture，默认关：
    /// 别的程序截得到，Kitty Tools 自己录屏、截图时照样不进，见 Shell/Notice.cs）。
    /// </summary>
    public string NoticeLength { get; set; } = "standard";

    public bool NoticeHidesInFullScreen { get; set; }

    public bool NoticeHidesFromCapture { get; set; }

    /// <summary>
    /// 顶部胶囊的活动（PLAN-v34，设置 › 通用「顶部胶囊」；Shell/NoticeActivities.cs）：录屏录音的计时、
    /// 一小时以内的提醒倒数（默认开；mac 刘海岛上一直挂、没有这两个开关：Windows 独有，进 C 组）、正在播放（mac islandNowPlaying，默认关）
    /// 和它的跳动条、进度条的颜色（mac islandMediaColor：artwork 封面的颜色 / accent 强调色 / white 白色）。
    /// </summary>
    public bool CapsuleRecording { get; set; } = true;

    public bool CapsuleReminder { get; set; } = true;

    public bool CapsuleNowPlaying { get; set; }

    public string CapsuleMediaColor { get; set; } = "artwork";

    /// <summary>
    /// 指针停在顶部胶囊（活动收着的那颗）上自动展开成卡片、停多久（秒，0.1–3）（PLAN-v45 块 7 复查 C §7.5，mac islandHoverExpands /
    /// islandHoverDelay，键照 mac、和 mac 互认）：默认关（同 mac，点了才展开）、0.3 秒。Shell/NoticeActivities.cs 读。
    /// </summary>
    public bool IslandHoverExpands { get; set; }

    public double IslandHoverDelay { get; set; } = 0.3;

    /// <summary>
    /// 剪贴板面板、启动器上次被拖到的左上角（物理像素；null = 没拖过）。这台电脑自己的状态，不在导出清单里
    /// （同 mac 的 frameName：只有用户拖过才记）。
    /// </summary>
    public int? ClipboardPanelLeft { get; set; }

    public int? ClipboardPanelTop { get; set; }

    public int? LauncherPanelLeft { get; set; }

    public int? LauncherPanelTop { get; set; }

    /// <summary>空搜索框里在收藏后面列「常用」（PLAN-v16 L1，mac launcherShowsFrequent，默认开，跟着导出导入）。</summary>
    public bool LauncherShowsFrequent { get; set; } = true;

    /// <summary>
    /// 三块主面板拖出来的大小（PLAN-v14 V11，同 mac 不注册默认值）：剪贴板 / 启动器的宽（DIP，560–1200）、最多露几行（x.5，6.5–14.5）、
    /// 翻译浮窗最高多高（DIP）。都是这台电脑自己的状态，不在导出清单里；null = 默认（720 宽、8.5 行、自动）。
    /// 翻译浮窗的宽照旧 TranslateWindowWidth。
    /// </summary>
    public double? ClipboardPanelWidth { get; set; }

    public double? LauncherPanelWidth { get; set; }

    public double? ClipboardPanelRows { get; set; }

    public double? LauncherPanelRows { get; set; }

    public double? TranslateWindowMaxHeight { get; set; }

    /// <summary>默认粘贴为纯文本：打开后 Enter 粘纯文本、Shift+Enter 保留格式（mac clipboardPastePlainByDefault，默认关）。</summary>
    public bool ClipboardPastePlain { get; set; }

    /// <summary>识别图片中的文字，用于搜索（mac clipboardImageOcr，默认开）。</summary>
    public bool ClipboardImageOcr { get; set; } = true;

    /// <summary>退出时 / 锁屏时清空普通历史（收藏、片段、收藏夹里的不清；mac 默认都关）。</summary>
    public bool ClipboardClearOnQuit { get; set; }

    public bool ClipboardClearOnLock { get; set; }

    public List<string> ClipboardExcludedApps { get; set; } = new()
    {
        "KeePass.exe",
        "KeePassXC.exe",
        "1Password.exe",
        "Bitwarden.exe",
    };

    // 翻译：语言、浮窗、服务列表。服务列表 null = 从没存过（默认只有智谱）；空列表 = 用户全删了。
    public string? TranslateFirstLanguage { get; set; } = "zh-Hans";

    public string? TranslateSecondLanguage { get; set; } = "en";

    /// <summary>浮窗上固定的源语言，null = 自动。</summary>
    public string? TranslateSource { get; set; }

    /// <summary>浮窗上固定的目标语言，null = 自动（第一 ⇄ 第二语言）。</summary>
    public string? TranslateTarget { get; set; }

    public bool TranslateAutoCopy { get; set; }

    /// <summary>
    /// 浮窗位置：top = 屏幕上方（默认，2026-10-29 用户要求：鼠标所在屏的上方正中，同启动器）；mouse = 跟随鼠标（同 mac，旧版存 pointer，
    /// 读设置时换掉，REVIEW R83）；last = 上次位置。
    /// 只管划词、复制即译、截图翻译、剪贴板「翻译」；输入翻译总在上次的位置（mac）。上次的位置（X / Y，像素）不管哪种都记。
    /// </summary>
    public string TranslateWindowPosition { get; set; } = "top";

    public double TranslateWindowX { get; set; }

    public double TranslateWindowY { get; set; }

    /// <summary>浮窗宽（DIP），最窄 420（mac 的默认宽，只能往宽里拖）。</summary>
    public double TranslateWindowWidth { get; set; } = 420;

    /// <summary>翻译前把同一段里的换行接起来（PDF 复制出来的段落；mac translateDeleteNewline，默认关）。</summary>
    public bool TranslateJoinLines { get; set; }

    /// <summary>截图翻译时把识别出的原文也写进剪贴板（默认只记进剪贴板历史；mac translateCopyRecognized）。</summary>
    public bool TranslateCopyRecognized { get; set; }

    /// <summary>译文字号倍数 0.8–1.6，一步 0.1（浮窗 Ctrl+= / Ctrl+- / Ctrl+0 和设置里的滑块同一个值）。</summary>
    public double TranslateFontScale { get; set; } = 1.0;

    /// <summary>朗读速度（SpeechSpeed 的四档之一，mac translateSpeechSpeed）：所有喇叭的系统声音都按它读。</summary>
    public double TranslateSpeechSpeed { get; set; } = 1.0;

    /// <summary>折起来的服务卡（服务 id），重启后还折着。</summary>
    public List<string>? TranslateCollapsedServices { get; set; }

    public bool TranslatePinned { get; set; }

    /// <summary>翻译历史开关（第三版 §3.1）。</summary>
    public bool TranslateHistoryEnabled { get; set; } = true;

    /// <summary>普通历史保留条数：1000 / 5000 / 0（不限）；收藏的不算、永不淘汰。</summary>
    public int TranslateHistoryLimit { get; set; } = 5000;

    /// <summary>查词（单词模式）开关（第三版 §3.4）。</summary>
    public bool TranslateWordLookup { get; set; } = true;

    /// <summary>
    /// 截图翻译时把译文直接盖回截图上（PLAN-v16 S1，mac translateScreenshotOverlay，跟着导出导入）：截图翻译和截图工具栏的「翻译」
    /// 都留在截图页里、译文按原来的位置盖回图上。PLAN-v64（mac 0.12.1）起默认开，设置里那一行只给特意关过的人留着：关着时译文在翻译浮窗里看。
    /// </summary>
    public bool TranslateScreenshotOverlay { get; set; } = true;

    /// <summary>英文单词用真人发音（有道词典的录音；关掉或取不到时用系统声音，PLAN-v14 V8，键名同 mac translateWordRecording）。</summary>
    public bool TranslateWordRecording { get; set; } = true;

    /// <summary>英文单词的发音：us（美音，默认）/ uk（英音），同 mac translateWordAccent。</summary>
    public string TranslateWordAccent { get; set; } = "us";


    // 同步（第五版）：用户选的同步文件夹、开关和各类（PLAN-v12 加了提醒）。
    public bool SyncEnabled { get; set; }

    public string? SyncFolder { get; set; }

    /// <summary>连 WebDAV 服务器同步时（PLAN-v19）：服务器上同步的那个文件夹的网址（以 / 结尾）和用户名；密码在凭据管理器
    /// （Syncer.PasswordName）。这时 SyncFolder 指着数据目录里的镜像（sync-server/&lt;编号&gt;）。这台电脑自己的：
    /// 不进导出（ArchiveService 是一个键一个键手写的），Windows 也不同步设置。</summary>
    public string? SyncServer { get; set; }

    public string? SyncServerUser { get; set; }

    public bool SyncClips { get; set; } = true;

    public bool SyncVocabulary { get; set; } = true;

    public bool SyncEngines { get; set; } = true;

    public bool SyncServices { get; set; } = true;

    /// <summary>同步状态屏的状态列表（PLAN-v12 第 7 批）。</summary>
    public bool SyncStatuses { get; set; } = true;

    /// <summary>同步提醒列表（PLAN-v12 N6）。</summary>
    public bool SyncReminders { get; set; } = true;

    // PLAN-v21：设置、快捷键、功能开关的同步（settings 和 windows-settings 两类，设置页一行）。下面几项是这台电脑自己的账，不导出。

    /// <summary>同步设置与快捷键。null = 还没定过（升级上来、已经开着同步的人：先不勾，PLAN-v21 D7）。</summary>
    public bool? SyncSettings { get; set; }

    /// <summary>同步启动器收藏（PLAN-v21 第 3 批，只在 Windows 之间）。null = 还没定过（同 SyncSettings）。</summary>
    public bool? SyncLauncher { get; set; }

    /// <summary>存过的设置项（SettingKey.Field；PLAN-v21 D4：和本机默认不一样过的、同步落下来过的才同步）。</summary>
    public List<string>? SyncStoredKeys { get; set; }

    /// <summary>settings 一类的透传：这一版不认识 / 落不下的，原样交回去（mac syncPassthrough.settings）。</summary>
    public Dictionary<string, string>? SyncPassthrough { get; set; }

    /// <summary>windows-settings 一类的透传。</summary>
    public Dictionary<string, string>? SyncPassthroughWindows { get; set; }

    /// <summary>settings 一类每项改的时刻（毫秒；mac syncChangedAt.settings）。</summary>
    public Dictionary<string, long>? SyncChangedAt { get; set; }

    /// <summary>windows-settings 一类每项改的时刻。</summary>
    public Dictionary<string, long>? SyncChangedAtWindows { get; set; }

    /// <summary>截图快速保存的文件夹；空 = 系统的「屏幕截图」文件夹。</summary>
    public string? ScreenshotSaveFolder { get; set; }

    /// <summary>保留截图历史（PLAN-v8 H3）：关掉后不再记、已记的留着。</summary>
    public bool ShotHistory { get; set; } = true;

    /// <summary>识字后把同一段里的换行接起来（PLAN-v9 V2，默认关，同 mac 的 ocrJoinLines）；截图翻译也看它（mac 的截图翻译总是接，0.1.0 用户要留原文换行）。</summary>
    public bool OcrJoinLines { get; set; }

    /// <summary>截图标注每个工具上次的样式（PLAN-v9-annotate Y8，同 mac 的 screenshotToolStyles）：工具存盘名 → 「颜色,粗细,选项」。</summary>
    public Dictionary<string, string>? ScreenshotToolStyles { get; set; }

    /// <summary>上一次截图的区域（物理像素，只在内存里，不进导出文件；第三版 §7）。</summary>
    public int ScreenshotLastX { get; set; }

    public int ScreenshotLastY { get; set; }

    public int ScreenshotLastWidth { get; set; }

    public int ScreenshotLastHeight { get; set; }

    /// <summary>呼出面板时挤压弹开（剪贴板、启动器、翻译浮窗共用，同 mac panelSqueezeEntrance，默认关）。</summary>
    public bool PanelSqueezeEntrance { get; set; }

    /// <summary>触控板触感（PLAN-v63 §8，mac haptics，默认开）：截图吸附、缩略图、刘海岛的都归它。</summary>
    public bool Haptics { get; set; } = true;

    /// <summary>每天自动备份设置与数据（PLAN-v9 G2，默认开，同 mac）。这台电脑自己的状态，不跟着导出导入走。</summary>
    public bool DailyBackup { get; set; } = true;

    /// <summary>每天那份另存一份到这个文件夹（PLAN-v9 G2；null = 不另存）。</summary>
    public string? BackupCopyFolder { get; set; }

    /// <summary>截图历史留几天（PLAN-v9 S8）：7 / 30（默认）/ 90 / 0 = 一直留着。</summary>
    public int ShotHistoryDays { get; set; } = Core.ShotHistoryRules.DefaultDays;

    /// <summary>截图历史最多占用多少 MB（PLAN-v9 S8）：1024 / 2048（默认）/ 5120 / 0 = 不限。</summary>
    public int ShotHistoryMegabytes { get; set; } = 2048;

    /// <summary>截图时播放快门声（PLAN-v9 S6，默认开，同 mac）：拷贝、存储、钉图时响。</summary>
    public bool ScreenshotShutterSound { get; set; } = true;

    /// <summary>截图带上鼠标指针（PLAN-v11 F5，mac X8，默认关）：按快捷键那一刻的指针画进冻结帧。</summary>
    public bool ScreenshotCursor { get; set; }

    /// <summary>截图、录屏时隐藏桌面图标（PLAN-v11 F6，mac X9，默认关）：截的那一下、录的整段，完了显示回来。</summary>
    public bool CaptureHideDesktopIcons { get; set; }

    /// <summary>
    /// 截完图放哪（PLAN-v9 S7）：card = 角落缩略图（默认）/ clothesline = 挂到屏幕顶上那一排（晾衣绳，PLAN-v35 D4，同 mac）/
    /// none = 都不要（照样进截图历史）。
    /// </summary>
    public string ShotPlacement { get; set; } = "card";

    /// <summary>
    /// 晾衣绳上挂着的、固定着的那几条截图历史编号（PLAN-v42 R217，mac Prefs.clotheslinePegged / clotheslineKept）：重新打开、更新之后挂回去，
    /// 先后和固定照旧；关掉截图、「截完图放哪」换成别的才清，退出不清。这台电脑自己的：不在导出白名单里、不在同步表里（同 mac 不注册默认值）。
    /// </summary>
    public List<string>? ClotheslinePegged { get; set; }

    public List<string>? ClotheslineKept { get; set; }

    /// <summary>
    /// 长截图自动滚动的速度（PLAN-v12 N3，mac scrollCaptureSpeed）：slow / normal（默认）/ fast = 每秒滚出 0.3 / 0.6 / 1.2 个选区高
    /// （Core ScrollPacer）。在长截图预览面板上换，记住上次；不在设置页里。
    /// </summary>
    public string ScrollCaptureSpeed { get; set; } = "normal";

    /// <summary>
    /// 截图工具栏、录屏的录制条贴选区哪边（PLAN-v12 N4，mac screenshotToolbarAlign 0f83c117，跟着导出导入）：
    /// right = 栏的右边线对齐选区右边线（默认：从左上往右下拖完，完成钮就在鼠标旁边）/ center = 选区下方居中。长图标注照旧居中。
    /// </summary>
    public string ScreenshotToolbarAlign { get; set; } = "right";

    /// <summary>
    /// 截图拷贝为（PLAN-v15，mac screenshotCopyAs 2026-11-06，跟着导出导入）：image = 剪贴板里放图像（默认）/ file = 放一个 PNG 文件，
    /// 同在资源管理器里复制一个文件——只搬文字和文件的跨电脑剪贴板（USB 对拷线的配套软件、有的远程工具）也传得过去。
    /// </summary>
    public string ScreenshotCopyAs { get; set; } = "image";

    /// <summary>
    /// 框选时保持屏幕原色（PLAN-v16 S2，mac screenshotKeepsColors，跟着导出导入）：打开后框选不压暗（整屏和洞外都不压）、
    /// 悬停的窗口只描边不填粉、放大镜的十字带只描线。默认关。截图、截图翻译 / 识字、录屏的框选都管。
    /// </summary>
    public bool ScreenshotKeepsColors { get; set; }

    /// <summary>
    /// 只冻结鼠标所在的屏幕（2026-12-20 用户反馈：副屏在放视频，截主屏时不想它也停住；mac captureFreezesPointerScreen，跟着导出导入和同步）：
    /// 按快捷键时只截鼠标那块屏、只在那块屏上盖遮罩，别的屏照常显示，选区跨不出这块屏；还没框选时点到别的程序就收起。默认关。
    /// 截图、截图翻译 / 识字、录屏的框选都管；截取上次区域不开遮罩，不受它影响。
    /// </summary>
    public bool CaptureFreezesPointerScreen { get; set; }

    /// <summary>
    /// 截图存成 JPG（PLAN-v29 S5，mac screenshotSavesJPEG，默认关；设置 › 截图 › 高级）：存储、另存为、拖出去、拷贝成文件、共享的是 JPG
    /// （质量 0.85，透明处铺白）；拷贝成图像照旧是 PNG，截图历史里留的原图不跟。读它用 ScreenshotOutput.Format。
    /// </summary>
    public bool ScreenshotSavesJpeg { get; set; }

    /// <summary>
    /// 高缩放的屏按 100% 大小存（PLAN-v29 S5，mac screenshotSavesOneX「Retina 屏按 1 倍大小存」，默认关）：同上那几份 + 拷贝成图像都按截的那块屏的
    /// 显示缩放缩回去（150% 的长宽各缩到三分之二）；截图历史里留的原图不跟。
    /// </summary>
    public bool ScreenshotSavesOneX { get; set; }

    /// <summary>钉图上的字可以直接选（PLAN-v26 S8，mac pinSelectsText，默认开）。</summary>
    public bool PinSelectsText { get; set; } = true;

    /// <summary>识别元素时也认网页里的元素（PLAN-v26 S6，mac screenshotFindsWebElements，默认关）。</summary>
    public bool ScreenshotFindsWebElements { get; set; }

    /// <summary>框选时显示操作提示（PLAN-v26 S1，mac screenshotShowsHint，默认开）。</summary>
    public bool ScreenshotShowsHint { get; set; } = true;

    /// <summary>框选时的放大镜（mac screenshotLoupe）：full 放大镜和色值 / loupe 只显示放大镜 / off 不显示。</summary>
    public string ScreenshotLoupe { get; set; } = "full";

    /// <summary>窗口截图带阴影（PLAN-v26 S3，mac screenshotWindowShadow，默认开）。</summary>
    public bool ScreenshotWindowShadow { get; set; } = true;

    /// <summary>
    /// 截图圆角（DIP，0–24；PLAN-v26 S4 / D5 = A：Windows 框选默认直角，mac 默认和系统窗口一样）。两边默认不一样，不进设置同步。
    /// </summary>
    public double ScreenshotCornerRadius { get; set; }

    /// <summary>延时截图等几秒（mac screenshotDelay，5 / 10，默认 5）。</summary>
    public int ScreenshotDelay { get; set; } = 5;

    /// <summary>
    /// 框选时悬停识别窗口里的元素（PLAN-v20 E1，mac screenshotFindsElements，跟着导出导入）：指针停在按钮、侧栏、列表上就框出那一块，
    /// 滚轮换一层大小，Tab 只认窗口。默认关（同 mac）。截图翻译、识字不认元素。
    /// </summary>
    public bool ScreenshotFindsElements { get; set; }

    // 录制（第四版）：帧率、保存目录、上次没写完的临时文件（闪退恢复用）。
    public int RecordFps { get; set; } = Core.RecorderRules.DefaultFps;

    public string? RecordDirectory { get; set; }

    /// <summary>
    /// 「进行中」的录屏、录音（PLAN-v66 第二轮，RecordingSaves）：还没真存好的那几段的临时文件，存好了才划掉，下次启动照它找回。
    /// 这台电脑自己的，不导出、不同步。
    /// </summary>
    public List<string>? RecordingPending { get; set; }

    public List<string>? AudioPending { get; set; }

    /// <summary>0.8.0 以前各只记一个：启动时并进上面两列，不再写。</summary>
    public string? RecordingTempPath { get; set; }

    public string? AudioTempPath { get; set; }

    /// <summary>录制中显示点按圈（第四版第 3 批，默认关）。</summary>
    public bool RecordClicks { get; set; }

    /// <summary>录制中显示快捷键胶囊（默认关）。</summary>
    public bool RecordKeys { get; set; }

    /// <summary>显示按键时只显示快捷键（PLAN-v9 R4）：默认 false = 全部按键（同 mac；打的字也会录进去）。</summary>
    public bool RecordKeysShortcutsOnly { get; set; }

    /// <summary>录屏的清晰度（PLAN-v9 R5）：original = 原样（默认）/ standard = 长边封顶 1920。</summary>
    public string RecordSharpness { get; set; } = "original";

    /// <summary>录屏开始前倒数几秒（PLAN-v9 R2）：0 / 3（默认）/ 5。</summary>
    public int RecordCountdown { get; set; } = 3;

    /// <summary>录屏里录不录鼠标光标（PLAN-v9 R3，默认录）。</summary>
    public bool RecordCursor { get; set; } = true;

    /// <summary>录屏时录系统声音（默认开，PLAN-v6 第 2 批）。</summary>
    public bool RecordSystemSound { get; set; } = true;

    /// <summary>录屏时录麦克风（默认关）。</summary>
    public bool RecordMicrophone { get; set; }

    /// <summary>
    /// 录制条最前面的「GIF」开关（PLAN-v43 R224，mac 0.11.0 issue #73 screenRecordGIF；默认关、记住上次、设置页不重复）：开着时这次不录声音
    /// （系统声音、麦克风两个开关自己记的值不动、在录制条上变灰），录满 1 分钟自动停，停下后自动转成 GIF、只留 GIF；转不成 / 取消就存成录屏。
    /// </summary>
    public bool RecordGif { get; set; }

    /// <summary>
    /// 用哪个麦克风（PLAN-v11 F12，mac X18）：WASAPI 的端点 Id，null = 跟随系统（默认）。PLAN-v43 R226 起录屏、录音共用（mac 第七轮体检 N8，原来只管录屏）。
    /// 选的设备录的时候不在（拔了、关了）就用系统默认的，开录时提示一句。不导出、不同步（跟着这台电脑的设备）。
    /// </summary>
    public string? RecordMicrophoneDevice { get; set; }

    /// <summary>
    /// 按录音快捷键后立即开始；关着时先在屏幕底部出控制条，点「开始」或再按一次才录（REVIEW R28）。
    /// 默认关（PLAN-v9 V4，同 mac：先让人看见录的是哪一路、电平动不动）。
    /// </summary>
    public bool RecordInstantStart { get; set; }

    /// <summary>
    /// 录音录什么（PLAN-v9 V5）：microphone（默认，同 mac）/ system / both。和录屏的 RecordSystemSound / RecordMicrophone 分开；
    /// 选了麦克风却用不了（隐私设置里关着）时 AudioHost 改成 system 并提示。
    /// </summary>
    public string AudioSource { get; set; } = "microphone";

    public List<TranslateServiceConfig>? TranslateServices { get; set; }

    /// <summary>启动器的网页搜索列表；null = 从没存过（默认前 8 个，Bing 兜底）。</summary>
    public List<KittyTools.Core.SearchEngine>? LauncherSearchEngines { get; set; }

    // 启动器对齐 mac（PLAN-v9-launcher，2026-10-28）。字段名进了 settings.json、跟着设置导出，以后别改。

    /// <summary>呼出时切到英文输入法（mac launcherRomanInput，默认关；PLAN-v9 L1）。</summary>
    public bool LauncherRomanInput { get; set; }

    /// <summary>有本地结果时也显示兜底搜索（mac launcherFallbackAlways，默认关；PLAN-v9 L4）。</summary>
    public bool LauncherFallbackAlways { get; set; }

    /// <summary>启动器「命令」表（PLAN-v18 L2，Core LauncherCommandTable）：改过的别名（编号 → 打的原样，空串 = 不要别名），只存改过的。</summary>
    public Dictionary<string, string>? LauncherCommandAliases { get; set; }

    /// <summary>启动器「命令」表里关掉的命令编号。</summary>
    public List<string>? LauncherCommandsOff { get; set; }

    /// <summary>启动器每条命令的快捷键（PLAN-v18 L3）：编号 → 「Ctrl+Alt+K」写法。</summary>
    public Dictionary<string, string>? LauncherCommandHotKeys { get; set; }

    /// <summary>应用别名（PLAN-v18 L5，Core AppAliases）：键（aumid: / exe:）→ 别名。</summary>
    public Dictionary<string, string>? LauncherAppAliases { get; set; }

    /// <summary>用户加的应用文件夹和单个程序（PLAN-v18 §6 A4）：文件夹往下扫两层；.exe / .lnk 是单个程序。</summary>
    public List<string>? LauncherAppFolders { get; set; }

    /// <summary>「从启动器里隐藏」的应用（§6 A5）：目标路径（小写）。</summary>
    public List<string>? LauncherHiddenApps { get; set; }

    /// <summary>脚本命令（PLAN-v18 L1）：整个开关，默认开。</summary>
    public bool LauncherScripts { get; set; } = true;

    /// <summary>自己加的脚本文件夹（PLAN-v18 L1，这台电脑自己的路径，不导出）。</summary>
    public List<string>? LauncherScriptFolders { get; set; }

    /// <summary>把运行过的程序也列出来（§6 A3 / P1，读资源管理器的 UserAssist）：默认开，只在本机、不导出。</summary>
    public bool LauncherRecentPrograms { get; set; } = true;

    /// <summary>
    /// 装了 Everything 并且它在运行时，启动器的文件搜索用它（PLAN-v25 F11）：默认开，检测不到就照旧用 Windows 搜索的索引。
    /// 跟着设置导出导入（launcherUseEverything，Windows 自己的键，mac 不认）。
    /// </summary>
    public bool LauncherUseEverything { get; set; } = true;

    /// <summary>书签开着的浏览器 id；null = 从没设过（Edge、Chrome，PLAN-v9 V1）。</summary>
    public List<string>? LauncherBookmarkBrowsers { get; set; }

    /// <summary>也搜浏览历史的浏览器 id（书签也开着才算）；null = 都没开。</summary>
    public List<string>? LauncherHistoryBrowsers { get; set; }

    /// <summary>
    /// 汇率换算用过的货币（PLAN-v12 N1，mac Prefs.launcherRecentCurrencies）：候选里排最前，最多 8 种。这台电脑自己的，
    /// 不在导出清单里（ArchiveService.PreferencesOf 是白名单）。
    /// </summary>
    public List<string>? LauncherRecentCurrencies { get; set; }

    // 状态屏（PLAN-v12 N5，mac Prefs.statusScreen*）。

    /// <summary>状态列表（Core 的 StatusPreset，键名同 mac：id / title / detail / symbol / style / power / autoEndMinutes）；null = 自带的三个。</summary>
    public List<KittyTools.Core.StatusPreset>? StatusScreenPresets { get; set; }

    /// <summary>有人碰键盘鼠标时显示怎么退出（默认开）。</summary>
    public bool StatusScreenExitHint { get; set; } = true;

    /// <summary>按状态屏的全局快捷键时直接进入排在最前面的状态（默认关：先出一排预览卡片，选一个再进）。</summary>
    public bool StatusScreenHotKeyEntersFirst { get; set; }

    /// <summary>告示上的动画（表情动、进入时的出场、甩一下、冒眼睛；默认开）。</summary>
    public bool StatusScreenAnimations { get; set; } = true;

    /// <summary>
    /// 自动下载动画表情（R107，mac Prefs.emojiPackDownloads，默认开）：「动画表情」里挑的第一次用到时从本仓库的 release 下载那个动画；
    /// 关掉就不联网，已经下好的照用。设置 › 状态屏「动画」、设置 › 提醒「图标」两处是同一个。跟着导出导入、同步（同 mac）。
    /// </summary>
    public bool EmojiPackDownloads { get; set; } = true;

    /// <summary>「动画表情」气泡里的「常用」：最近挑过的表情包编号，逗号隔开、最多 18 个（mac Prefs.emojiPackRecent，留在本机：不导出、不同步）。</summary>
    public string? EmojiPackRecent { get; set; }

    // 保持唤醒（插件，PLAN-v20 K1，mac Prefs.keepAwake*）：手动开的那一段不存（不跨重启）。

    /// <summary>定时（Core KeepAwakeSchedule 的 JSON，键同 mac；null / 空 = 默认的工作日 9:00–18:00、关着）。跟着导出导入，不同步。</summary>
    public string? KeepAwakeSchedule { get; set; }

    /// <summary>保持唤醒时屏幕也不熄（默认开：要的就是防息屏；关了只防系统睡）。</summary>
    public bool KeepAwakeDisplay { get; set; } = true;

    /// <summary>
    /// 「这些 App 开着时」保持唤醒（PLAN-v45 R242，mac keepAwakeApps）：exe 名（mac 存 bundle id）。跟着这台电脑，不同步（同 mac localKeys）；
    /// 导出时写成 keepAwakeWinApps（mac 读到不认识的键丢掉）。
    /// </summary>
    public List<string> KeepAwakeApps { get; set; } = new();

    // 平滑滚动（插件，PLAN-v31，键名同 mac Prefs.smoothScroll*）。程度、距离和 mac 同步；反向、屏幕边上的滚轮跟着这台电脑的鼠标和屏幕，
    // 只跟着导出导入（同 mac localKeys）；停用名单存 exe 名，只在 Windows 之间同步（导出的键另起 smoothScrollExcludedExes）。

    /// <summary>平滑程度 0–100（默认 50；0 = 不平滑、只反向）。</summary>
    public int SmoothScrollStrength { get; set; } = 50;

    /// <summary>滚动距离（百分比 50–300，默认 100）。</summary>
    public int SmoothScrollSpeed { get; set; } = 100;

    public bool SmoothScrollReverseVertical { get; set; }

    public bool SmoothScrollReverseHorizontal { get; set; }

    /// <summary>在这些程序里停用（exe 名，不分大小写；自带的虚拟机、远程桌面、全屏游戏不用放进来）。</summary>
    public List<string> SmoothScrollExcludedApps { get; set; } = new();

    /// <summary>指针顶在屏幕这条边上拨滚轮做什么：off（默认）/ brightness / volume（mac 键 smoothScrollEdgeLeft…）。</summary>
    public string SmoothScrollEdgeLeft { get; set; } = "off";

    public string SmoothScrollEdgeRight { get; set; } = "off";

    public string SmoothScrollEdgeTop { get; set; } = "off";

    public string SmoothScrollEdgeBottom { get; set; } = "off";

    // 睡眠关蓝牙（插件，PLAN-v31，键名同 mac Prefs.bluetoothSnooze*）。两个开关和 mac 同步；下面三个是这台电脑自己的账，不导出、不同步。

    /// <summary>只在合上盖子时关（默认开；关掉 = 每次睡眠都关）。</summary>
    public bool BluetoothSnoozeLidOnly { get; set; } = true;

    /// <summary>醒来时重新打开蓝牙（默认开；只打开睡前自己关掉的）。</summary>
    public bool BluetoothSnoozeReopen { get; set; } = true;

    /// <summary>睡前是我们关的、还没打开（先记再关：关了没记上 = 醒来不开）。</summary>
    public bool BluetoothSnoozeHeld { get; set; }

    /// <summary>上次关、开的时刻（Unix 秒，同 mac；0 = 没有）。</summary>
    public double BluetoothSnoozeOffAt { get; set; }

    public double BluetoothSnoozeOnAt { get; set; }

    // App 快捷键（插件，PLAN-v32，键同 mac Prefs.appShortcuts*）。

    /// <summary>单独按住一个键叫出来（默认开；关了只能用快捷键页设的组合打开）。跟着导出导入、同步（和 mac 互认）。</summary>
    public bool AppShortcutsHold { get; set; } = true;

    /// <summary>按住多久（毫秒，Core HoldKeys.DelayChoices：600 / 1000 / 2000，默认 1000；认不出的按 1 秒）。跟着导出导入、同步（和 mac 互认）。</summary>
    public int AppShortcutsDelay { get; set; } = 1000;

    /// <summary>
    /// 按住哪个键（Core HoldKeys：control / alt / shift / win，默认 control；认不出的按 Ctrl）。跟着导出导入，只在 Windows 之间同步
    /// （mac 存的是 command / option / control / shift，⌘ 在 Windows 上没有对应，同全局快捷键）。
    /// </summary>
    public string AppShortcutsHoldKey { get; set; } = "control";

    // 资源管理器右键（插件，PLAN-v33，键名同 mac Prefs.finderMenu* / finderCompress*）。每一项开不开、跳过的名单、解压后移到回收站和 mac 同步；
    // 「其他格式和选项…」上次选的三样是这台电脑的界面状态，不导出、不同步（同 mac 不注册默认值）。

    public bool FinderMenuNewFile { get; set; } = true;

    public bool FinderMenuCopyPath { get; set; } = true;

    public bool FinderMenuCopyName { get; set; } = true;

    public bool FinderMenuCopyText { get; set; } = true;

    public bool FinderMenuTransfer { get; set; } = true;

    public bool FinderMenuCompress { get; set; } = true;

    public bool FinderMenuExtract { get; set; } = true;

    // PLAN-v45（mac 2026-12-09「访达右键下一版」）：复制到从移动到拆出来、图片的两项，都默认显示（同 mac defaultOn）

    public bool FinderMenuCopyTo { get; set; } = true;

    public bool FinderMenuTranslateText { get; set; } = true;

    public bool FinderMenuPin { get; set; } = true;

    /// <summary>
    /// 每一项显示时放不放第一层（mac finderMenuTop&lt;名字&gt;）：键是 ExplorerMenuRules.Key（NewFile…），没有这一项 = 默认（ExplorerMenuRules.DefaultTop）。
    /// 同步、导出时一项一个键（和 mac 互认）；这里只是存法。
    /// </summary>
    public Dictionary<string, bool>? FinderMenuTop { get; set; }

    /// <summary>右键菜单里显示图标（mac finderMenuIcons，issue #85，默认开）：关掉后整个菜单（第一层、「Kitty Tools」和它里面）都不带图标。跟着导出、同步。</summary>
    public bool FinderMenuIcons { get; set; } = true;

    /// <summary>压缩时另外跳过的名字（逗号隔开，同 mac；默认空）。</summary>
    public string FinderCompressSkip { get; set; } = string.Empty;

    /// <summary>解压后把压缩包移到回收站（默认关）。</summary>
    public bool FinderTrashAfterExtract { get; set; }

    public string? FinderCompressFormat { get; set; }

    public string? FinderCompressLevel { get; set; }

    public bool FinderCompressSeparately { get; set; }

    /// <summary>
    /// 右键「移动到 ▸」「复制到 ▸」里用「选择文件夹…」最近选过的（完整路径，最近的在前，存 5 个、列 3 个；PLAN-v45 复查，同 mac finderRecentFolders）。
    /// 这台电脑自己的状态，不导出、不同步（同 mac 不注册默认值）。
    /// </summary>
    public List<string>? FinderRecentFolders { get; set; }

    /// <summary>上次进入的状态（选状态的面板默认选中它）。这台电脑自己的状态，不导出。</summary>
    public string? StatusScreenLastPreset { get; set; }

    // 其他 App 发来的提示（PLAN-v45 R241，mac Prefs.externalNotices / externalSources / externalSound）：这台电脑自己的，不导出、不同步
    // （同 mac 不注册默认值：别人给的文件不该能打开它、改名单）。

    /// <summary>接收其他 App 发来的提示（默认关）。开着时才登记 kittytools:// 网址（PublicLinks.Apply）。</summary>
    public bool ExternalNotices { get; set; }

    /// <summary>问过的来源（允许 / 不允许、上次发来；Core PublicLinkRules 管增删，最多 50 个）。</summary>
    public List<KittyTools.Core.ExternalSource>? ExternalSources { get; set; }

    /// <summary>网址里带 sound=1 时响哪一声（提醒的声音编号；null = 玻璃，空串 = 不响）。</summary>
    public string? ExternalSound { get; set; }

    // 提醒（PLAN-v12 N6，mac Prefs.reminders / remindersState / remindersSnoozeMinutes）。

    /// <summary>提醒列表（Core 的 Reminder）；null = 没存过（三条示例，都关着）。</summary>
    public List<KittyTools.Core.Reminder>? Reminders { get; set; }

    /// <summary>每条处理到哪一刻、推到几点、暂停到几点：这台电脑自己的，不导出、不同步。</summary>
    public KittyTools.Core.ReminderState? RemindersState { get; set; }

    /// <summary>「稍后」推几分钟（5 / 10 / 15 / 30，默认 5）。</summary>
    public int RemindersSnoozeMinutes { get; set; } = 5;

    /// <summary>
    /// 开会、通话时到点的提醒那一档（PLAN-v45 块 7 复查，mac remindersDuringFocus：light 只挂在顶部胶囊上 / hold 开完再响 / normal 照常，
    /// 默认 light；mac 专注模式开着时也用这一档）。和下一个合起来读：Core ReminderCalls.Setting。
    /// </summary>
    public string RemindersDuringFocus { get; set; } = KittyTools.Core.ReminderCalls.Light;

    /// <summary>开会、通话时也算（mac remindersDuringCalls，默认开）：别的程序正在用麦克风时，到点的提醒照上面那一档出。</summary>
    public bool RemindersDuringCalls { get; set; } = true;

    // 便签（PLAN-v13，键名同 mac Prefs.notes*；设置窗、那叠、浮动便签、全部便签窗口读它们）。

    /// <summary>正文字号（13 / 15 / 17 / 20，默认 15；不在档位里的按 15）。</summary>
    public int NotesFontSize { get; set; } = 15;

    /// <summary>Markdown 样式（默认开；关着时只认任务方框和文字颜色）。</summary>
    public bool NotesMarkdown { get; set; } = true;

    /// <summary>行距：compact 1.2 / standard 1.45（默认）/ relaxed 1.7。</summary>
    public string NotesLineSpacing { get; set; } = "standard";

    /// <summary>在屏幕边缘显示便签（默认开；有了第一条便签才出现）。</summary>
    public bool NotesDeckEnabled { get; set; } = true;

    /// <summary>right（默认）/ left。</summary>
    public string NotesDeckEdge { get; set; } = "right";

    /// <summary>main 主显示器（默认）/ all 所有显示器 / chosen 指定的那块（NotesDeckChosenDisplay）。</summary>
    public string NotesDeckDisplay { get; set; } = "main";

    /// <summary>tabs 带标题的标签（默认）/ chips 只有色块。</summary>
    public string NotesDeckStyle { get; set; } = "tabs";

    /// <summary>small / standard（默认）/ large。</summary>
    public string NotesDeckSize { get; set; } = "standard";

    /// <summary>鼠标离边多近算靠过去（DIP，默认 14）。</summary>
    public int NotesDeckSense { get; set; } = 14;

    public bool NotesDeckAlwaysFanned { get; set; }

    public bool NotesDeckHidesPill { get; set; }

    public bool NotesDeckPreview { get; set; } = true;

    public bool NotesDeckOpensOnHover { get; set; }

    public bool NotesDeckOverFullScreen { get; set; }

    /// <summary>打开的便签多大：small / medium（默认）/ large / extraLarge。</summary>
    public string NotesDeckNoteSize { get; set; } = "medium";

    // 下面这几样是这台电脑自己的状态（mac 不注册默认值、不跟导出走；ArchiveService 的导出清单是白名单，本来就不带）。

    /// <summary>药丸的纵向位置（0–1，工作区里从上往下的比例）；null = 默认（中间偏上）。</summary>
    public double? NotesDeckPosition { get; set; }

    /// <summary>指定的那块显示器（设备名）。</summary>
    public string? NotesDeckChosenDisplay { get; set; }

    /// <summary>「便签在屏幕右边缘」那句提示说过没有。</summary>
    public bool NotesDeckHintShown { get; set; }

    /// <summary>示例便签放过没有（只放一次）。</summary>
    public bool NotesSampleAdded { get; set; }

    /// <summary>浮动便签拉过的大小「宽,高」（DIP）。</summary>
    public string? NotesFloatSize { get; set; }

    /// <summary>固定着浮在屏幕上的每一张在哪：一组 {"id", "frame", "display"}（NoteFloatLayout.Place.ToStored / NoteFloatSet.Restorable，同 mac）。</summary>
    public List<Dictionary<string, string>>? NotesFloatPlaces { get; set; }

    /// <summary>最近用过的自定义纸色（「#RRGGBB」，最多 8 个；NotePaper.RecentColors 读）。</summary>
    public List<string>? NotesRecentColors { get; set; }

    /// <summary>全部便签窗口上次用的显示方式：wall 便签墙（默认）/ list 列表。</summary>
    public string? NotesWindowLayout { get; set; }

    /// <summary>全部便签窗口「全部」的排法（PLAN-v26 N4，mac notesWindowSort）：null / "manual" 手动顺序，"modified" 最近修改。这台电脑自己的，不同步。</summary>
    public string? NotesWindowSort { get; set; }

    /// <summary>全部便签窗口上次在哪、多大（x, y, 宽, 高，物理像素；mac 记住窗口位置）。这台电脑自己的，不同步。</summary>
    public List<int>? NotesWindowBounds { get; set; }

    /// <summary>同步便签（PLAN-v13 第 3 批；默认开，跟着便签功能开关）。</summary>
    public bool SyncNotes { get; set; } = true;

    public List<HotKeySetting> HotKeys { get; set; } = new();

    /// <summary>在这些应用里停用快捷键（PLAN-v17 H1，Core HotKeyBlock）：「exe 名」= 全部，「exe 名|动作,动作」= 只停这几个。默认空。</summary>
    public List<string> HotKeyBlockedApps { get; set; } = new();

    /// <summary>截图时的键（PLAN-v18 S3，Core ShotKeys）：id → 「Ctrl+S」写法，空串 = 清除了，没有这一项 = 默认。</summary>
    public Dictionary<string, string>? ScreenshotKeys { get; set; }

    /// <summary>全屏游戏时停用快捷键（PLAN-v17 H7 / W1）：默认开。</summary>
    public bool HotKeyBlockFullscreen { get; set; } = true;

    /// <summary>
    /// 功能开关（第三版 §2.3）：clipboard / translate / launcher / screenshot → 开没开。
    /// 没存过的当开；关掉只停入口和后台工作，数据层照常。
    /// </summary>
    public Dictionary<string, bool>? Features { get; set; }

    /// <summary>设置侧栏收起了的组（组标题；PLAN-v16 G2，这台电脑自己的，不导出不同步）。</summary>
    public List<string>? SettingsCollapsedGroups { get; set; }

    /// <summary>设置侧栏最底下「已关闭」那组展开着没有（默认收起）。</summary>
    public bool SettingsShowsOffFeatures { get; set; }

    /// <summary>设置窗上次停在哪一页（PLAN-v23 W1，同 mac Prefs.settingsPage；这台电脑自己的，不导出不同步）。</summary>
    public string? SettingsLastPage { get; set; }

    /// <summary>设置窗上次的位置和大小：物理像素的 x、y、宽、高（PLAN-v23 W2，同 mac setFrameAutosaveName；这台电脑自己的）。</summary>
    public List<int>? SettingsWindowBounds { get; set; }

    /// <summary>
    /// 新功能标记的账（PLAN-v16 G3，这台电脑自己的，不导出不同步）：各版本第一次打开的时刻（Unix 毫秒，0 = 很久以前）、碰过哪几个；
    /// 上次运行的版本（升级上来才标，新装不标）。
    /// </summary>
    public Dictionary<string, long>? WhatsNewStarted { get; set; }

    public List<string>? WhatsNewTouched { get; set; }

    public string? LastRunVersion { get; set; }

    /// <summary>
    /// 界面语言（PLAN-v37 A，mac InterfaceLanguage / Prefs.appleLanguages）：system 跟随系统、zh-Hans 简体中文、en English。
    /// 启动时读一次（Core L10n.Start），改了要重新打开才生效。这台电脑自己的：不导出、不同步（同 mac 不注册默认值）。
    /// 0.5.0 之前没有它：升级上来、系统是英文的定成 zh-Hans（SettingsService.Load 的 Version 4）。
    /// </summary>
    public string InterfaceLanguage { get; set; } = "system";
}

/// <summary>一个翻译服务的非密钥配置（密钥在凭据管理器，字段名见 SecretField）。</summary>
internal sealed class TranslateServiceConfig
{
    public string Id { get; set; } = string.Empty;

    /// <summary>zhipu / google / deepl / microsoft / ai。</summary>
    public string Kind { get; set; } = "ai";

    public string Name { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public string? Model { get; set; }

    public string? BaseUrl { get; set; }

    /// <summary>openai / azure / anthropic。</summary>
    public string? Protocol { get; set; } = "openai";

    /// <summary>微软翻译填了 key 时的区域。</summary>
    public string? Region { get; set; }

    /// <summary>DeepL 走自建 DeepLX；null = 从没写过（同步时要和 false 区分，R32）。</summary>
    public bool? UsesDeepLX { get; set; }

    /// <summary>浮窗里遇到一句外文时讲解（mac 0.10.1 issue #35，只有大模型服务有）；关着存 null（同步时不写）。</summary>
    public bool? ExplainsSentences { get; set; }

    /// <summary>附加要求（ExtraPrompt.Stored 过的；空着是 null）。</summary>
    public string? ExtraPrompt { get; set; }

    /// <summary>
    /// 附加请求参数（PLAN-v60 §2，只有自建的 AI 服务有）：用户写的 JSON 原文，写对了才存（ExtraBody）；空着是 null。
    /// 只留在这台电脑：不进同步（SyncFolder.FromSync 按编号带过来），导出文件里带。
    /// </summary>
    public string? ExtraBody { get; set; }
}

internal sealed class HotKeySetting
{
    public string Action { get; set; } = string.Empty;

    public uint Modifiers { get; set; }

    public uint VirtualKey { get; set; }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(Settings))]
internal partial class SettingsJsonContext : JsonSerializerContext
{
}

internal static class SettingsService
{
    private static readonly object Gate = new();
    private static Settings _current = new();
    private static DispatcherQueue? _dispatcher;

    public static Settings Current => _current;

    public static bool IsNew { get; private set; }

    /// <summary>这次启动是新装（或设置文件坏了重来）：Save 不清它，欢迎引导和「上次运行的版本」都看它（R69：
    /// 启动时 WhatsNewHost.Adopt、示例便签都会先 Save，IsNew 到 ShellRuntime 看的时候已经是 false）。</summary>
    public static bool FirstRun { get; private set; }

    public static event Action? Changed;

    /// <summary>这次启动替用户把界面定成了中文（升级保持中文，PLAN-v37）：「已更新到」那条提示读它。</summary>
    public static bool KeptChinese { get; private set; }

    /// <summary>启动时定语言用的那一项（L10n.Start 按它定的）：设置里改了、和它不一样才提示重新打开（mac InterfaceLanguage.storedAtLaunch）。</summary>
    public static string LanguageAtLaunch { get; set; } = "system";

    /// <summary>当前在不在 UI 线程上（没有 dispatcher 时当作在：Load 之前的调用都发生在启动线程上）。</summary>
    public static bool OnUiThread => _dispatcher is null || _dispatcher.HasThreadAccess;

    public static void Load()
    {
        _dispatcher ??= DispatcherQueue.GetForCurrentThread();
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Paths.DataDirectory);
                if (!File.Exists(Paths.SettingsFile))
                {
                    _current = new Settings();
                    IsNew = true;
                    FirstRun = true;
                    SettingsDefaults.Apply(_current);
                    // 新装只开剪贴板、启动器、翻译、截图（PLAN-v16 G2，同 mac seedNewInstall）：默认值不变，把各个开关明写进设置。
                    // 测试档要 KITTY_SEED_FEATURES=1 才写（自检、截图的新档照旧全开）。
                    if (!Paths.IsTestProfile || Environment.GetEnvironmentVariable("KITTY_SEED_FEATURES") == "1")
                    {
                        _current.Features = Core.SettingsSidebar.SeedNewInstall(KittyTools.Features.AllKeys, _current.Features);
                        SeedNewInstall(_current);
                    }

                    return;
                }

                var json = File.ReadAllText(Paths.SettingsFile);
                var loaded = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.Settings);
                if (loaded is null)
                {
                    throw new JsonException("settings.json 反序列化结果是 null");
                }

                _current = loaded;
                SettingsDefaults.Apply(_current);
                IsNew = false;
                if (_current.Version < 1)
                {
                    _current.Version = 1;
                }

                // 0.6.0 之前没有「录屏系统声音」这个字段；JSON 里缺了会解成 false，这里补回默认开。
                if (_current.Version < 2)
                {
                    _current.RecordSystemSound = true;
                    _current.Version = 2;
                }

                // 默认快捷键对齐 mac（2026-11-18）：还是旧默认值的截图 / 截取上次区域 / 划词翻译换成新的，改过的不动。
                if (_current.Version < 3)
                {
                    var stored = _current.HotKeys.ToDictionary(
                        h => h.Action,
                        h => new Core.HotKeyDefaultsMigration.Binding((Core.HotKeyModifiers)h.Modifiers, h.VirtualKey),
                        StringComparer.Ordinal);
                    foreach (var (action, binding) in Core.HotKeyDefaultsMigration.Plan(stored))
                    {
                        var setting = _current.HotKeys.First(h => h.Action == action);
                        setting.Modifiers = (uint)binding.Modifiers;
                        setting.VirtualKey = binding.VirtualKey;
                        Log.Info($"settings.hotkey-default-moved {action}");
                    }

                    // 不当场存：下次随别的改动一起写；没存之前再加载一遍结果一样
                    _current.Version = 3;
                }

                // 升级保持中文（PLAN-v37 A，mac InterfaceLanguage.keepChineseOnUpgrade）：带英文的版本第一次打开、没自己选过语言、
                // 按系统会落到英文的定成简体中文（以前一直是中文，一升级突然变英文不对）；「已更新到」那条提示说一声能换。新装跟系统。
                if (_current.Version < 4)
                {
                    if (Core.L10n.KeepChineseOnUpgrade(true, _current.InterfaceLanguage, SystemLanguages()) is { } kept)
                    {
                        _current.InterfaceLanguage = kept;
                        KeptChinese = true;
                        Log.Info("settings.language-kept-chinese");
                    }

                    _current.Version = 4;
                }

                // 5 原来是把没改过的「提示显示在」换到顶部；2026-12-30 起一律在顶部，那一项删了（旧文件里的 NoticePosition 读的时候丢掉）
                _current.Version = Math.Max(_current.Version, 5);

                // 「锁屏后停」改成默认关（PLAN-v72，mac 27f3a799）：没动过的跟着关，动过的不变
                if (_current.Version < 6)
                {
                    _current.KeepAwakeStopOnLock = Core.KeepAwakePlan.StopOnLockAfterUpgrade(_current.KeepAwakeStopOnLock, _current.SyncStoredKeys);
                    _current.Version = 6;
                }

                // 截图翻译盖回原图、识字在图上选字成了默认（PLAN-v64，mac 0.12.1）：文件里存着全部字段，关着的分不出是默认还是特意关的，
                // 看「存过的键」——没动过的跟着新默认开，特意关过的不变。不当场存，没存之前再加载一遍结果一样；不记成改动、不推给别的电脑
                if (_current.Version < 7)
                {
                    _current.TranslateScreenshotOverlay = Core.NewInstallDefaults.FollowsNewDefault(
                        _current.TranslateScreenshotOverlay, nameof(Settings.TranslateScreenshotOverlay), _current.SyncStoredKeys);
                    _current.ScreenshotPicksText = Core.NewInstallDefaults.FollowsNewDefault(
                        _current.ScreenshotPicksText, nameof(Settings.ScreenshotPicksText), _current.SyncStoredKeys);
                    _current.Version = 7;
                }

                // 帧率只剩 30 / 60（PLAN-v9 V3）：以前存的 15 读成 30。
                _current.RecordFps = Core.RecorderRules.NormalizeFps(_current.RecordFps);
                // 保留普通历史不在档位上的规整到最近一档（同 mac Prefs 迁移；设置页、清理按同一个值）
                _current.ClipboardRetentionDays = Core.RetentionChoice.Normalize(_current.ClipboardRetentionDays);
            }
            catch (Exception ex)
            {
                IsNew = true;
                FirstRun = true;
                _current = new Settings();
                SettingsDefaults.Apply(_current);
                Log.Error("settings.load-failed", ex);
                QuarantineBrokenFile();
            }
        }
    }

    public static void Save()
    {
        // 第二版 §2 P0：Save 和 Changed 只许在 UI 线程上跑。更新检查的线程池回调以前直接 Save，
        // 结果热键从错的线程上重注册全部失效、改主题颜色还会跨线程访问 XAML 资源。
        if (!OnUiThread)
        {
            Log.Error("settings.save-off-ui-thread");
            Debug.Assert(false, "SettingsService.Save 只能在 UI 线程调用");
            _dispatcher?.TryEnqueue(Save);
            return;
        }

        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Paths.DataDirectory);
                var json = JsonSerializer.Serialize(_current, SettingsJsonContext.Default.Settings);
                var temporary = Paths.SettingsFile + ".tmp";
                File.WriteAllText(temporary, json);
                if (File.Exists(Paths.SettingsFile))
                {
                    File.Replace(temporary, Paths.SettingsFile, null);
                }
                else
                {
                    File.Move(temporary, Paths.SettingsFile);
                }

                IsNew = false;
            }
            catch (Exception ex)
            {
                Log.Error("settings.save-failed", ex);
            }
        }

        Changed?.Invoke();
    }

    public static void MarkStarted()
    {
        if (IsNew)
        {
            IsNew = false;
            Save();
        }
    }

    /// <summary>
    /// 新装才明写的几项（PLAN-v29 G4，mac ed4e96ca 产品体检 A7 A8 C2，规则在 Core NewInstallDefaults）：剪贴板普通历史留 30 天、
    /// 翻译第一语言跟系统语言、书签开系统默认浏览器和 Chrome。默认值本身不改，升级上来的（settings.json 在）不走这里。
    /// </summary>
    private static void SeedNewInstall(Settings settings)
    {
        settings.ClipboardRetentionDays = Core.NewInstallDefaults.ClipboardRetentionDays;
        if (Core.NewInstallDefaults.TranslateLanguages(SystemLanguages()) is { } languages)
        {
            settings.TranslateFirstLanguage = languages.First;
            settings.TranslateSecondLanguage = languages.Second;
        }

        settings.LauncherBookmarkBrowsers = Core.NewInstallDefaults.BookmarkBrowsers(
            KittyTools.Browsers.DefaultId(), KittyTools.Browsers.All.Select(browser => browser.Id).ToList(), KittyTools.Browsers.DefaultBookmarkIds);
    }

    /// <summary>系统的语言列表（设置 › 时间和语言 › 语言里的先后，「zh-Hans-CN」这种）；读不出来用界面语言那一个。</summary>
    internal static IReadOnlyList<string> SystemLanguages()
    {
        try
        {
            return global::Windows.System.UserProfile.GlobalizationPreferences.Languages.ToList();
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.system-languages-failed {ex.GetType().Name}");
            return new[] { System.Globalization.CultureInfo.CurrentUICulture.Name };
        }
    }

    private static void QuarantineBrokenFile()
    {
        try
        {
            if (!File.Exists(Paths.SettingsFile))
            {
                return;
            }

            var broken = Path.Combine(Paths.DataDirectory, $"settings.broken-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Move(Paths.SettingsFile, broken, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Error("settings.quarantine-failed", ex);
        }
    }
}
