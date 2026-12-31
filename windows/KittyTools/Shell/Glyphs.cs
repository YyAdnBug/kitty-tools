// 图标的码点只放这一处，按动作用名字取。同一个动作全 App 用同一个图标，和 mac 同一个位置上的一一对应。
// 字在自己的图标字体里（Resources/KittyIcons.ttf，PLAN-v75：源在仓库根 icons/ui/，在 Mac 上跑 swift icons/build-icons.swift ui 生成），
// XAML 里的 FontIcon 自动用它（App.xaml 换了 SymbolThemeFontFamily）；自己画的地方（GDI、Win2D）用同一次生成的路径 IconPaths。
// E7xx–F7xx 沿用 Segoe Fluent Icons 的码点，E6xx 是它没有的。要加一个：画 svg、写进 icons/ui/codepoints.txt、重新生成、这里起名字。
namespace KittyTools;

internal static class Glyphs
{
    public const string Copy = "\uE8C8";
    public const string Paste = "\uE77F";
    public const string Cut = "\uE8C6";
    public const string Delete = "\uE74D";
    public const string Save = "\uE74E";
    public const string Favorite = "\uE734";
    public const string FavoriteFilled = "\uE735";
    public const string Pin = "\uE718";
    public const string Unpin = "\uE77A";
    public const string Settings = "\uE713";
    public const string Search = "\uE721";

    /// <summary>筛选（剪贴板 Tab 筛选面板开着时搜索线的线头，mac line.3.horizontal.decrease；截图历史筛到空也用它）。</summary>
    public const string Filter = "\uE71C";

    /// <summary>取消收藏（划掉的星，mac star.slash）。</summary>
    public const string Unfavorite = "\uE8D9";
    public const string Close = "\uE711";
    /// <summary>眼睛（截图翻译卡片的「看原文」，PLAN-v18 S9）。</summary>
    public const string View = "\uE890";
    public const string Add = "\uE710";
    public const string ChevronDown = "\uE70D";
    public const string ChevronUp = "\uE70E";
    public const string ChevronLeft = "\uE76B";
    public const string ChevronRight = "\uE76C";
    public const string More = "\uE712";
    public const string Crop = "\uE7A8";
    public const string Undo = "\uE7A7";
    public const string Redo = "\uE7A6";
    // 下面几项对着 mac 的符号挑（HotKeyCenter.symbol）。E7B8 是个收纳盒，以前误当成截图用了。
    /// <summary>剪贴板历史（mac doc.on.clipboard）：剪贴板夹子，和「复制」那两张叠着的纸分开。</summary>
    public const string ClipboardHistory = "\uE77F";
    /// <summary>识字（mac text.viewfinder）：取景框里几行字。</summary>
    public const string Ocr = "\uF714";
    /// <summary>在图上选字（mac character.cursor.ibeam）：一个字母挨着 I 形光标。</summary>
    public const string PickText = "\uE8AC";
    /// <summary>截图翻译（mac translate）：「A字」。</summary>
    public const string Translate = "\uE8C1";
    /// <summary>输入 / 划词翻译（mac character.bubble）：带字的气泡。</summary>
    public const string TextTranslate = "\uE8BD";

    // 截图的标注工具（mac Annotation.Tool.symbol）
    /// <summary>矩形（mac rectangle）：圆角矩形框。</summary>
    public const string ToolRectangle = "\uE7FB";
    /// <summary>箭头（mac arrow.up.right）。</summary>
    public const string ToolArrow = "\uE8AD";
    /// <summary>画笔（mac scribble.variable）：一道涂鸦线。</summary>
    public const string ToolPen = "\uF463";
    /// <summary>文字（mac t.square）：方框里一个 T。</summary>
    public const string ToolText = "\uE97E";
    /// <summary>马赛克（mac checkerboard.rectangle）：网格。</summary>
    public const string ToolMosaic = "\uE80A";

    /// <summary>椭圆：空心圆环。</summary>
    public const string ToolEllipse = "\uEA3A";
    /// <summary>直线（mac line.diagonal）。</summary>
    public const string ToolLine = "\uE600";

    /// <summary>序号（mac 1.circle）。</summary>
    public const string ToolCounter = "\uE602";
    /// <summary>荧光笔。</summary>
    public const string ToolHighlighter = "\uE7E6";
    /// <summary>聚光灯（mac circle.square.fill）。</summary>
    public const string ToolSpotlight = "\uE601";

    public const string Play = "\uE768";
    public const string Pause = "\uE769";
    public const string Record = "\uE7C8";

    /// <summary>长截图（截图工具栏，ScrollUpDown）。</summary>
    public const string LongScreenshot = "\uEC8F";

    /// <summary>录制条开关关着时的图形（开着用 Volume / Microphone / TouchPointer / Keyboard）。</summary>
    public const string VolumeOff = "\uE74F";
    public const string MicrophoneOff = "\uEC54";
    public const string TouchPointer = "\uE7C9";
    public const string Mouse = "\uE962";
    public const string KeyboardFilled = "\uE609";

    /// <summary>录制条上「显示点按」关着时（mac cursorarrow；开着是 TouchPointer）。</summary>
    public const string Cursor = "\uE61A";
    public const string Microphone = "\uE720";

    /// <summary>
    /// 摄像头（mac video.fill / video.slash.fill）：录制条、控制条上的开和关，摄像头小窗没画面时中间那个大的。
    /// </summary>
    public const string VideoFilled = "\uEA0C";
    public const string VideoOff = "\uE641";

    /// <summary>截图历史里的录屏、录音（mac video / waveform）。</summary>
    public const string Video = "\uE642";
    public const string Waveform = "\uE643";
    public const string Volume = "\uE767";
    public const string Folder = "\uE8B7";
    /// <summary>一块盘（设置「搜索范围」，mac externaldrive.fill）。</summary>
    public const string Drive = "\uEDA2";

    /// <summary>文件暂存（mac tray；收纳盒，便签那叠的归档菜单也用这个字形）。</summary>
    public const string Shelf = "\uE7B8";

    /// <summary>转成 GIF（mac photo.stack，一叠照片）。</summary>
    public const string Gif = "\uE8B9";

    /// <summary>压缩（mac arrow.down.right.and.arrow.up.left，两个往里的箭头）。</summary>
    public const string Compress = "\uE73F";

    /// <summary>移动到 / 实心文件夹 / 压缩包（mac arrowshape.turn.up.right.fill、folder.fill、doc.zipper）。</summary>
    public const string MoveToFolder = "\uE8DE";
    public const string OpenFolder = "\uE838";
    public const string ZipFolder = "\uF012";

    /// <summary>新建收藏夹（mac folder.badge.plus）。</summary>
    public const string NewFolder = "\uE8F4";

    /// <summary>同步连着 WebDAV 服务器（mac server.rack，PLAN-v19）。</summary>
    public const string Server = "\uE8CE";

    /// <summary>吸管（截图标注从截图里取色，PLAN-v18 S18）。</summary>
    public const string Eyedropper = "\uEF3C";
    public const string OpenInNewWindow = "\uE8A7";
    public const string Link = "\uE71B";
    public const string CommandPrompt = "\uE756";
    public const string TerminalFilled = "\uE603";
    public const string Globe = "\uE774";

    /// <summary>货币（mac banknote）。</summary>
    public const string Banknote = "\uE8C7";

    /// <summary>启动器计算那一行的「=」（mac equal）。</summary>
    public const string EqualTo = "\uE94E";

    /// <summary>启动器 Ctrl+K（PLAN-v49，照 mac 的符号）：粘贴、补全到搜索框、取消收藏、关掉这条命令、打开方式…。</summary>
    public const string ReturnKey = "\uE751";
    public const string StarOff = "\uE8D9";
    public const string Blocked = "\uECE4";
    public const string OpenWith = "\uE7AC";

    /// <summary>执行菜单项、插件、保持唤醒（mac filemenu.and.selection、puzzlepiece.extension、cup.and.saucer）；色块和提示里用实心的，菜单里用空心的。</summary>
    public const string Menu = "\uE700";
    public const string Puzzle = "\uE62B";
    public const string PuzzleFilled = "\uEA86";
    public const string Cafe = "\uE62C";
    public const string CafeFilled = "\uEC32";
    public const string Clock = "\uE823";
    public const string Info = "\uE946";
    public const string Warning = "\uE7BA";
    public const string Error = "\uEA39";
    public const string Check = "\uE73E";
    public const string App = "\uE71D";
    public const string Port = "\uE968";
    public const string History = "\uE81C";
    public const string Edit = "\uE70F";

    /// <summary>备注（mac note.text）：和「编辑」的铅笔、「片段」的标记分开。</summary>
    public const string Comment = "\uE90A";
    public const string SaveAs = "\uE792";
    public const string Star = "\uE734";
    public const string Keyboard = "\uE765";
    public const string Palette = "\uE790";
    public const string Image = "\uEB9F";
    public const string File = "\uE8A5";
    public const string Code = "\uE943";

    /// <summary>剪贴板行上的「带格式」标记（mac bold.italic.underline）。</summary>
    public const string RichText = "\uE8D3";

    /// <summary>剪贴板行上的「片段」标记（mac text.badge.star）。</summary>
    public const string Snippet = "\uE70B";

    /// <summary>剪贴板行上的收藏星（实心，Kitty.Favorite 黄）。</summary>
    public const string StarFilled = "\uE735";

    /// <summary>减号（管理收藏夹里删一个，mac 的「−」）。</summary>
    public const string Remove = "\uE738";

    /// <summary>移出收藏夹、移出片段（mac folder.badge.minus / text.badge.minus）：东西还在，和「删除」的垃圾桶分开。</summary>
    public const string RemoveFrom = "\uECC9";
    public const string SnippetRemove = "\uE620";

    public const string Text = "\uE8D2";
    public const string Up = "\uE74A";
    public const string Down = "\uE74B";
    public const string Refresh = "\uE72C";

    /// <summary>回车键（放大预览的「粘贴」胶囊，mac arrow.turn.down.left）。</summary>
    public const string Return = "\uE751";
    public const string Update = "\uE895";

    /// <summary>下载（「更新到 x」「到发布页下载 x」、下载中那一行；mac arrow.down.circle.fill）。「检查更新」是 Update。</summary>
    public const string Download = "\uE896";

    public const string Shutdown = "\uE7E8";
    public const string Lock = "\uE72E";
    public const string Sleep = "\uE708";
    public const string Brightness = "\uE706";
    public const string Recycle = "\uE74D";

    // 启动器对齐 mac（PLAN-v9-launcher）：系统命令、Ctrl+K 菜单用到的。
    public const string Monitor = "\uE7F4";
    public const string SignOut = "\uE77B";
    public const string VolumeUp = "\uE995";
    public const string VolumeDown = "\uE993";
    public const string Command = "\uE756";

    /// <summary>两个方向的箭头（翻译浮窗的互换钮、划词翻译并替换）。</summary>
    public const string Swap = "\uE8AB";

    /// <summary>钥匙（翻译卡的配置问题：缺密钥、缺地址）。</summary>
    public const string Key = "\uE8D7";

    /// <summary>清空输入（圆里一个叉）。</summary>
    public const string ClearInput = "\uE894";

    /// <summary>增量翻译：新文字接在后面（PLAN-v60 §1，mac text.append）。</summary>
    public const string AddTo = "\uECC8";

    /// <summary>已固定（实心图钉）。</summary>
    public const string Pinned = "\uE840";

    /// <summary>往回的箭头（替换原文）。</summary>
    public const string ReplaceBack = "\uE7A7";

    /// <summary>四个方块（mac square.grid.2x2）：启动器 Ctrl+K「放到主界面」（PLAN-v41，MAC-DIFF 那条去掉）。</summary>
    public const string Grid = "\uF0E2";
    public const string GridFilled = "\uE614";

    /// <summary>启动器多选的勾选圆（PLAN-v41 复查 L18，mac checkmark.circle.fill / circle）。</summary>
    public const string CheckCircle = "\uEC61";

    public const string Circle = "\uEA3A";

    /// <summary>启动器看脚本全文那一页底栏的色块（PLAN-v41 复查 MD:74，mac exclamationmark.shield.fill）。</summary>
    public const string Shield = "\uEA18";

    /// <summary>笑脸（状态和提醒图标格子最后一格「系统表情」，PLAN-v16 E1；R107 前叫「其他表情」）。</summary>
    public const string Emoji = "\uE76E";

    /// <summary>屏幕边缘的便签（mac sidebar.right）；靠左边时是 DockLeft。</summary>
    public const string DockRight = "\uE90D";
    public const string DockLeft = "\uE90C";

    // PLAN-v29 第 6 批（截图其余）
    /// <summary>藏起工具栏（mac eye.slash，截图键 hideBars）。</summary>
    public const string Hide = "\uED1A";

    /// <summary>共享…（mac square.and.arrow.up）。</summary>
    public const string Share = "\uE72D";

    public const string ZoomIn = "\uE8A3";

    /// <summary>「完成」：标注存回截图历史、不出图（mac tray.and.arrow.down）。</summary>
    public const string SaveToHistory = "\uE61E";

    /// <summary>上传并拷贝链接（PLAN-v51，mac icloud.and.arrow.up）：截图历史右边那一列。</summary>
    public const string Upload = "\uE898";

    /// <summary>S3 兼容存储（PLAN-v51，mac cloud.fill）：上传「设置…」的页头。</summary>
    public const string Cloud = "\uE753";

    /// <summary>记下选中的字 / 记成便签（PLAN-v29 N1；mac note.text.badge.plus）。</summary>
    public const string NoteFromSelection = "\uE61F";

    /// <summary>粘贴队列（PLAN-v40 R201；mac list.number）。Ctrl+K「排成队列」、提示、全局动作「粘贴下一条」。</summary>
    public const string Queue = "\uE8FD";

    /// <summary>一叠窗口（切换当前程序的窗口，PLAN-v55；mac macwindow.on.rectangle）；Window 是一扇（mac macwindow）。</summary>
    public const string WindowStack = "\uE923";
    public const string Window = "\uE62D";

    /// <summary>朗读中喇叭的三档波纹（PLAN-v41 复查 T26，mac speaker.wave 的 variableColor）：三档轮换。</summary>
    public const string VolumeWave1 = "\uE993";
    public const string VolumeWave2 = "\uE994";
    public const string VolumeWave3 = "\uE995";

    /// <summary>书（mac character.book.closed：翻译浮窗「启用的服务只能查单词」）。</summary>
    public const string Dictionary = "\uE82D";
    public const string DictionaryFilled = "\uE631";

    // PLAN-v75：照 mac 补齐的（以前和别的动作共用一个字，或者 Segoe 里没有）
    public const string SettingsFilled = "\uE605";
    public const string FileFilled = "\uE606";

    /// <summary>纯文本（粘贴为纯文本，mac doc.plaintext）。</summary>
    public const string PlainText = "\uE607";

    /// <summary>在文件里搜、查看日志（mac doc.text.magnifyingglass）。</summary>
    public const string FileSearch = "\uE608";
    public const string ClipboardFilled = "\uE736";
    public const string ClockFilled = "\uE60A";

    /// <summary>从常用中移除（mac clock.badge.xmark）。</summary>
    public const string Forget = "\uE60B";
    public const string Timer = "\uE60C";
    public const string Alarm = "\uE60D";
    public const string AlarmFilled = "\uEA8F";

    /// <summary>退出应用（mac xmark.circle）、强制退出（xmark.octagon）、清空历史（xmark.bin）。</summary>
    public const string QuitApp = "\uE60E";
    public const string ForceQuit = "\uE60F";
    public const string ClearAll = "\uE610";

    /// <summary>知道了（mac checkmark.circle）。</summary>
    public const string CheckRing = "\uE611";

    /// <summary>取不到图标的程序（mac app.dashed）、别的程序发来的提示（app.badge.fill）、空心的圆角方块（app）。</summary>
    public const string AppPlaceholder = "\uE612";
    public const string AppBadge = "\uE613";
    public const string AppOutline = "\uE7AC";
    public const string PlayOutline = "\uE615";
    public const string PlayCircle = "\uE616";
    public const string PauseCircle = "\uE617";
    public const string StopCircle = "\uE618";

    /// <summary>打开录像（mac play.rectangle）。</summary>
    public const string OpenVideo = "\uE619";
    public const string Archive = "\uE61B";

    /// <summary>剪贴板面板「全部」那一枚（mac tray.full）。</summary>
    public const string TrayFull = "\uE61D";

    /// <summary>复制成 Markdown 链接、复制原文 / 标题（mac text.badge.plus、text.quote）。</summary>
    public const string MarkdownLink = "\uE621";
    public const string Quote = "\uE622";
    public const string List = "\uE623";

    /// <summary>举手（mac hand.raised.fill）：权限、状态屏不遮屏的胶囊和托盘角标。</summary>
    public const string RaisedHand = "\uE624";
    public const string EmptyRecycleBin = "\uE625";
    public const string ScreenSaver = "\uE626";

    /// <summary>用浏览器打开。mac 是 safari（指南针），那个样子只许指 Apple 的浏览器，这里画带地址栏的窗口。</summary>
    public const string Browser = "\uE627";
    public const string GlobeFilled = "\uE628";
    public const string Vpn = "\uE629";
    public const string Unlocked = "\uE785";
    public const string Bolt = "\uE62E";

    /// <summary>文字转换（mac TextTransform.symbol）。</summary>
    public const string Uppercase = "\uE8E8";
    public const string Lowercase = "\uE8E7";
    public const string Capitalized = "\uE632";
    public const string Tidy = "\uE75C";
    public const string OneLine = "\uE8E4";
    public const string Chinese = "\uE633";
    public const string Percent = "\uE634";
    public const string Number = "\uE635";
    public const string Braces = "\uE636";
    public const string CompactLines = "\uE637";

    /// <summary>管理收藏夹（mac folder.badge.gearshape）。</summary>
    public const string ManageFolders = "\uE638";
    public const string AddFilled = "\uE63B";


    // 资源管理器右键（mac FinderMenuPreview）
    public const string Tag = "\uE63D";
    public const string CopyTo = "\uE63A";
    public const string ArchiveFilled = "\uE61C";
    public const string NewFile = "\uE63E";
    public const string CopyPath = "\uE63F";
    public const string QrCode = "\uED14";

    /// <summary>标注（mac pencil.tip.crop.circle；样子是自己的：圈里一支铅笔）：和「编辑」的铅笔分开。</summary>
    public const string Annotate = "\uE640";

    /// <summary>深色模式（mac circle.lefthalf.filled）。</summary>
    public const string Contrast = "\uE644";

    /// <summary>朗读，还没念时（mac speaker.wave.2）。</summary>
    public const string VolumeOutline = "\uE645";

    /// <summary>快速记一条（mac square.and.pencil）、全部便签（rectangle.split.2x1）。</summary>
    public const string Compose = "\uE646";
    public const string Columns = "\uE647";

    /// <summary>回到原来的（mac arrow.counterclockwise）：恢复默认、上次区域；刚更新完（sparkles）；文件不在了（questionmark.folder）。</summary>
    public const string Reset = "\uE64E";
    public const string Sparkles = "\uE64F";
    public const string MissingFolder = "\uE648";

    /// <summary>叠着的几块（mac square.on.square）：截图历史里选了好几条、窗口在别的桌面上。</summary>
    public const string Stack = "\uE649";
    public const string InfoFilled = "\uE64A";
    public const string WarningFilled = "\uE814";
    public const string TextTranslateFilled = "\uE64C";

    /// <summary>窗口切换器的外观（mac rectangle.on.rectangle）、框选与截取（viewfinder）、翻译服务（square.stack.3d.up.fill）、正在播放（music.note）。</summary>
    public const string Cascade = "\uE64D";
    public const string Viewfinder = "\uE740";

    /// <summary>几条滑杆（mac slider.horizontal.3）：截图工具栏的「更多」、右键菜单的「自定菜单…」。</summary>
    public const string StyleSliders = "\uE9E9";
    public const string Layers = "\uE81E";
    public const string Music = "\uEC4F";

    // 便签（mac NotesWindow）
    public const string Tasks = "\uE9D5";
    public const string Sort = "\uE8CB";
    public const string TaskDone = "\uE73A";
    public const string TaskOpen = "\uE739";
    public const string Export = Share;
    public const string Import = Save;
}
