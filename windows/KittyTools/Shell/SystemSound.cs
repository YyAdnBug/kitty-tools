// 系统提示音（没有可做的事时响一声，同 mac NSSound.beep）。
namespace KittyTools;

internal static partial class SystemSound
{
    public static void Beep() => MessageBeep(0xFFFFFFFF);

    /// <summary>面板自己的快捷键这时候做不了（PLAN-v76 panels R512）：响一声；按住连发只响头一下。</summary>
    public static void Beep(Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (!e.KeyStatus.WasKeyDown)
        {
            Beep();
        }
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool MessageBeep(uint type);
}
