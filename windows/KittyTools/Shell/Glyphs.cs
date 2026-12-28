// PLAN-v7 §2.1：Segoe Fluent Icons 的码点只放这一处，按动作用名字取。
// 同一个动作全 App 用同一个图标（托盘、快捷键页、启动器、截图工具栏、剪贴板操作菜单）。
// 不再拿 ↖ ▭ ✎ ■ 这种 Unicode 字符当图标。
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
    public const string Camera = "\uE722";
    // 下面几项对着 mac 的符号挑（HotKeyCenter.symbol）。E7B8 是个收纳盒，以前误当成截图用了。
    /// <summary>剪贴板历史（mac doc.on.clipboard）：剪贴板夹子，和「复制」那两张叠着的纸分开。</summary>
    public const string ClipboardHistory = "\uE77F";
    /// <summary>截图（mac camera.viewfinder）：剪刀 + 虚线框。</summary>
    public const string Screenshot = "\uE924";
    /// <summary>识字（mac text.viewfinder）：一段字。</summary>
    public const string Ocr = "\uF714";
    /// <summary>在图上选字（mac character.cursor.ibeam）：一个字母挨着 I 形光标。</summary>
    public const string PickText = "\uE8AC";
    /// <summary>截图翻译（mac translate）：「A字」。</summary>
    public const string Translate = "\uE8C1";
    public const string ScreenshotTranslate = Translate;
    /// <summary>输入 / 划词翻译（mac character.bubble）：带字的气泡。</summary>
    public const string TextTranslate = "\uE8BD";

    // 截图的标注工具，对着 mac Annotation.Tool.symbol 挑。以前矩形是文档（E7C3）、箭头是 ⇄（E8AB）、
    // 马赛克是任务视图（E7C4）。
    /// <summary>矩形（mac rectangle）：圆角矩形框。</summary>
    public const string ToolRectangle = "\uE7FB";
    /// <summary>箭头（mac arrow.up.right）。</summary>
    public const string ToolArrow = "\uE8AD";
    /// <summary>画笔（mac scribble.variable）：一道涂鸦线。</summary>
    public const string ToolPen = "\uF463";
    /// <summary>文字（mac t.square；Fluent 里没有方框里的 T，用单个「A」）。</summary>
    public const string ToolText = "\uE97E";
    /// <summary>马赛克（mac checkerboard.rectangle）：网格。</summary>
    public const string ToolMosaic = "\uE80A";

    // PLAN-v9 第 5b 批补的五种（mac circle / line.diagonal / highlighter / 1.circle / circle.square.fill）。
    /// <summary>椭圆：空心圆环。</summary>
    public const string ToolEllipse = "\uEA3A";
    /// <summary>直线：Fluent 没有斜线，用横线（E738）转 −45° 画（见 SelectionOverlayWindow.BuildToolbar）。</summary>
    public const string ToolLine = "\uE738";
    /// <summary>荧光笔。</summary>
    public const string ToolHighlighter = "\uE7E6";
    /// <summary>聚光灯：亮度（太阳）。序号没有合适的字形，工具栏上直接画带圈的 1。</summary>
    public const string ToolSpotlight = "\uE706";

    public const string Play = "\uE768";
    public const string Pause = "\uE769";
    public const string Stop = "\uE71A";
    public const string Record = "\uE7C8";

    /// <summary>长截图（截图工具栏，ScrollUpDown）。</summary>
    public const string LongScreenshot = "\uEC8F";

    /// <summary>录制条开关关着时的图形（开着用 Volume / Microphone / TouchPointer / Keyboard）。</summary>
    public const string VolumeOff = "\uE74F";
    public const string MicrophoneOff = "\uEC54";
    public const string TouchPointer = "\uE7C9";
    public const string Mouse = "\uE962";
    public const string KeyboardOutline = "\uE92E";
    public const string Microphone = "\uE720";

    /// <summary>
    /// 摄像头小窗没画面时中间那个大的（mac video.fill：摄像机；PLAN-v52）。录制条、控制条上那颗两态都自己画（SelectionOverlayWindow.CameraMark）：
    /// 带斜杠的「关」两套图标字体里都没有。
    /// </summary>
    public const string VideoFilled = "\uEA0C";
    public const string Volume = "\uE767";
    public const string Folder = "\uE8B7";
    /// <summary>一块盘（设置「搜索范围」，mac externaldrive.fill；Segoe 的 HardDrive）。</summary>
    public const string Drive = "\uEDA2";

    /// <summary>文件暂存（mac tray；收纳盒，便签那叠的归档菜单也用这个字形）。</summary>
    public const string Shelf = "\uE7B8";

    /// <summary>转成 GIF（mac photo.stack，一叠照片；PLAN-v42 待核字形）。</summary>
    public const string Gif = "\uE8B9";

    /// <summary>压缩（mac arrow.down.right.and.arrow.up.left，两个往里的箭头 = BackToWindow；PLAN-v42 待核字形）。</summary>
    public const string Compress = "\uE73F";

    /// <summary>移动到 / 打开的文件夹 / 压缩文件夹（资源管理器右键的几项，PLAN-v45）。</summary>
    public const string MoveToFolder = "\uE8DE";
    public const string OpenFolder = "\uE838";
    public const string ZipFolder = "\uF012";

    /// <summary>新建收藏夹（mac folder.badge.plus；NewFolder）。</summary>
    public const string NewFolder = "\uE8F4";

    /// <summary>同步连着 WebDAV 服务器（mac server.rack；MapDrive：映射的网络驱动器，PLAN-v19）。</summary>
    public const string Server = "\uE8CE";

    /// <summary>吸管（截图标注从截图里取色，PLAN-v18 S18）。</summary>
    public const string Eyedropper = "\uEF3C";
    public const string OpenInNewWindow = "\uE8A7";
    public const string Link = "\uE71B";
    public const string CommandPrompt = "\uE756";
    public const string Globe = "\uE774";
    public const string Calculator = "\uE8EF";

    /// <summary>启动器计算那一行的「=」（mac equal；Segoe 的 CalculatorEqualTo）。</summary>
    public const string EqualTo = "\uE94E";

    /// <summary>启动器 Ctrl+K（PLAN-v49，照 mac 的符号）：粘贴、补全到搜索框、取消收藏、关掉这条命令、打开方式…。</summary>
    public const string ReturnKey = "\uE751";
    public const string TabKey = "\uE7FD";
    public const string StarOff = "\uE8D9";
    public const string Blocked = "\uECE4";
    public const string OpenWith = "\uE7AC";

    /// <summary>启动器 Ctrl+K 第一行：执行菜单项、去设置里添加插件、开始保持唤醒（mac filemenu、puzzlepiece、cup）。</summary>
    public const string Menu = "\uE700";
    public const string Puzzle = "\uEA86";
    public const string Cafe = "\uEC32";
    public const string Clock = "\uE823";
    public const string Info = "\uE946";
    public const string Warning = "\uE7BA";
    public const string Error = "\uEA39";
    public const string Check = "\uE73E";
    public const string App = "\uE71D";
    public const string Port = "\uE968";
    public const string History = "\uE81C";
    public const string Edit = "\uE70F";

    /// <summary>备注（mac note.text；Comment，气泡）：和「编辑」的铅笔、「片段」的便签分开。</summary>
    public const string Comment = "\uE90A";
    public const string SaveAs = "\uE792";
    public const string Star = "\uE734";
    public const string Keyboard = "\uE765";
    public const string Palette = "\uE790";
    public const string Language = "\uE8C1";
    public const string Image = "\uEB9F";
    public const string File = "\uE8A5";
    public const string Code = "\uE943";

    /// <summary>剪贴板行上的「带格式」标记（mac textformat）。</summary>
    public const string RichText = "\uE8D3";

    /// <summary>剪贴板行上的「片段」标记（mac text.badge.star）。</summary>
    public const string Snippet = "\uE70B";

    /// <summary>剪贴板行上的收藏星（实心，Kitty.Favorite 黄）。</summary>
    public const string StarFilled = "\uE735";

    /// <summary>减号（管理收藏夹里删一个，mac 的「−」）。</summary>
    public const string Remove = "\uE738";

    /// <summary>移出收藏夹、移出片段（mac 带减号的那两个；RemoveFrom）：东西还在，和「删除」的垃圾桶分开。</summary>
    public const string RemoveFrom = "\uECC9";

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

    /// <summary>朗读中（喇叭 + 声波）。</summary>
    public const string VolumeOn = "\uE995";

    /// <summary>清空输入（圆里一个叉）。</summary>
    public const string ClearInput = "\uE894";

    /// <summary>增量翻译：新文字接在后面（PLAN-v60 §1，Segoe 的 AddTo；以后 mac 用 text.append）。</summary>
    public const string AddTo = "\uECC8";

    /// <summary>已固定（实心图钉）。</summary>
    public const string Pinned = "\uE840";

    /// <summary>往回的箭头（替换原文）。</summary>
    public const string ReplaceBack = "\uE7A7";
    public const string Minimize = "\uE921";

    /// <summary>主界面（PLAN-v10 §5）。</summary>
    public const string Home = "\uE80F";

    /// <summary>四个方块（Segoe GridView；mac square.grid.2x2）：启动器 Ctrl+K「放到主界面」（PLAN-v41，MAC-DIFF 那条去掉）。</summary>
    public const string Grid = "\uF0E2";

    /// <summary>启动器多选的勾选圆（PLAN-v41 复查 L18，mac checkmark.circle.fill / circle）：CompletedSolid、CircleRing。</summary>
    public const string CheckCircle = "\uEC61";

    public const string Circle = "\uEA3A";

    /// <summary>启动器看脚本全文那一页底栏的色块（PLAN-v41 复查 MD:74，mac exclamationmark.shield.fill）：Shield。</summary>
    public const string Shield = "\uEA18";

    /// <summary>笑脸（状态和提醒图标格子最后一格「系统表情」，PLAN-v16 E1；R107 前叫「其他表情」）。</summary>
    public const string Emoji = "\uE76E";

    /// <summary>屏幕边缘的便签（mac sidebar.right）：Segoe 的 DockRight。</summary>
    public const string DockRight = "\uE90D";

    // PLAN-v29 第 6 批（截图其余）
    /// <summary>藏起工具栏（mac eye.slash，截图键 hideBars）。</summary>
    public const string Hide = "\uED1A";

    /// <summary>共享…（mac square.and.arrow.up）。</summary>
    public const string Share = "\uE72D";

    public const string ZoomIn = "\uE8A3";
    public const string ZoomOut = "\uE71F";

    /// <summary>「完成」：标注存回截图历史、不出图（mac tray.and.arrow.down）。</summary>
    public const string SaveToHistory = Download;

    /// <summary>上传并拷贝链接（PLAN-v51，mac icloud.and.arrow.up；Upload）：截图历史右边那一列。</summary>
    public const string Upload = "\uE898";

    /// <summary>S3 兼容存储（PLAN-v51，mac cloud.fill；Cloud）：上传「设置…」的页头。</summary>
    public const string Cloud = "\uE753";

    /// <summary>
    /// 记下选中的字 / 记成便签（PLAN-v29 N1；mac 用的是 SF 的 note.text.badge.plus，不在共用的功能图标里）：Segoe 的 QuickNote（便签 + 笔），
    /// 和「片段」的标记同一个字形（剪贴板面板里那几处），各在各的地方不会挨着。
    /// </summary>
    public const string NoteFromSelection = "\uE70B";

    /// <summary>粘贴队列（PLAN-v40 R201；mac 是 SF 的 list.number）：Segoe 的 BulletedList。Ctrl+K「排成队列」、提示、全局动作「粘贴下一条」。</summary>
    public const string Queue = "\uE8FD";

    /// <summary>一叠窗口（切换当前程序的窗口，PLAN-v55；mac 是 SF 的 macwindow.on.rectangle）：Segoe 的 ChromeRestore。</summary>
    public const string WindowStack = "\uE923";

    /// <summary>朗读中喇叭的三档波纹（PLAN-v41 复查 T26，mac speaker.wave 的 variableColor）：Segoe 的 Volume1 / Volume2 / Volume3 轮换。</summary>
    public const string VolumeWave1 = "\uE993";
    public const string VolumeWave2 = "\uE994";
    public const string VolumeWave3 = "\uE995";

    /// <summary>书（mac character.book.closed：翻译浮窗「启用的服务只能查单词」）：Segoe 的 Dictionary。</summary>
    public const string Dictionary = "\uE82D";
}
