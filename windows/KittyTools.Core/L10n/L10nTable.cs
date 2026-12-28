// 英文的字典表（PLAN-v37 A）：几张分区的表叠成一张。表都是生成或手写的 C# 源文件（AOT 能用、不用反射、不读资源文件），
// 只在界面是英文、第一次查字时建一次（中文界面一次都不建）。
// - L10nTable.Mac.cs：从 mac 的 String Catalog 导入的，生成的，别手改（windows/tools/l10n-mac.py）。
// - 其余每一区一个文件，各写各的，并行抽字时不改同一个文件（PLAN-v37 §2）：Shell（A：托盘、提示、设置窗外框、通用页、语言）、
//   Settings（B：设置窗各页）、Panels（C：剪贴板、启动器、翻译、主界面）、Capture（D：截图、录制、钉图、长截图、截图历史）、
//   Notes（E：便签、提醒、状态屏、插件、关于、欢迎引导、更新日志）。
// 后叠的盖先叠的：mac 的英文说的是 mac 的东西（⌘、访达、菜单栏）时，在自己区的表里写一条同键的 Windows 说法。
// 各区之间同一个键只许写一次（单测 L10nTests.WindowsTablesDoNotRepeat）。
namespace KittyTools.Core;

public static partial class L10nTable
{
    /// <summary>叠的先后（区名给单测报错用）。</summary>
    public static IReadOnlyList<(string Part, (string Key, string En)[] Entries)> Parts() =>
    [
        ("Mac", Mac()),
        // mac 删掉、Windows 还在用的（PLAN-v47）；别的区写了同键的照样盖过它
        ("Kept", Kept()),
        // PLAN-v58（日志、诊断包、测试版频道、更新检查、外部推送的例子）
        ("Log", Log()),
        ("Shell", Shell()),
        ("Settings", Settings()),
        ("Panels", Panels()),
        ("Capture", Capture()),
        // PLAN-v51（截图上传）
        ("Upload", Upload()),
        ("Notes", Notes()),
        // PLAN-v40（块 2，剪贴板的转换、粘贴队列、暂停记录 ▸）
        ("Clip", Clip()),
        // PLAN-v49（启动器、翻译跟上 mac 0.12.0）
        ("Launch", Launch()),
        // PLAN-v60（增量翻译、AI 服务的附加请求参数）
        ("Translate", Translate()),
        // PLAN-v50（截图：在图上选字、涂黑、不透明、晾衣绳从哪里叫出来）
        ("Shot", Shot()),
        // PLAN-v57（顶部胶囊的文件暂存、间隔提醒、便签）
        ("Island", Island()),
        // PLAN-v56（输入块：鼠标按键、平滑滚动、保持唤醒、睡眠关蓝牙）
        ("Input", Input()),
        // PLAN-v55（窗口布局、窗口切换器、启动器搜窗口）
        ("WindowTools", WindowTools()),
        // PLAN-v54（托盘图标、插件介绍页）
        ("Calm", Calm()),
    ];

    internal static Dictionary<string, string> Build()
    {
        var table = new Dictionary<string, string>(6000, StringComparer.Ordinal);
        foreach (var (_, entries) in Parts())
        {
            foreach (var (key, english) in entries)
            {
                table[key] = english;
            }
        }

        return table;
    }
}
