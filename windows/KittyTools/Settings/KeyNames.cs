// 标点那几颗键上印的字（PLAN-v73 R463）：问当前的键盘布局，接给 Core HotKeyRules.Display——快捷键页、速查表、菜单、主界面写的键都跟着。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;

namespace KittyTools;

internal static partial class KeyNames
{
    // 程序一起来就接上：写键名的地方很多（托盘、主界面、启动器），不等设置窗打开
    [ModuleInitializer]
    internal static void Wire() => HotKeyRules.PrintedKey = Printed;

    /// <summary>没加修饰键时这颗键打出的字；死键（法语的 ^）是最高位带标记，去掉它就是那个字。</summary>
    private static char Printed(uint virtualKey) => (char)(MapVirtualKeyExW(virtualKey, 2 /* MAPVK_VK_TO_CHAR */, GetKeyboardLayout(0)) & 0xFFFF);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyExW(uint code, uint mapType, IntPtr layout);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetKeyboardLayout(uint thread);
}
