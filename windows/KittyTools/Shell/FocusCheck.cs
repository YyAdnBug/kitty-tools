using Windows.Win32;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Accessibility;

namespace KittyTools;

internal static class FocusCheck
{
    /// <summary>焦点是不是密码框（UIA IsPassword，自家和别的程序的都认）；问不到当不是。在线程池里调。</summary>
    internal static unsafe bool FocusIsPassword()
    {
        var initialized = PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED).Succeeded;
        try
        {
            if (CUIAutomation.CreateInstance<IUIAutomation>(out var automation).Failed || automation is null)
            {
                return false;
            }

            try
            {
                var focused = automation->GetFocusedElement();
                if (focused is null)
                {
                    return false;
                }

                try
                {
                    return focused->CurrentIsPassword;
                }
                finally
                {
                    focused->Release();
                }
            }
            finally
            {
                automation->Release();
            }
        }
        catch
        {
            return false;
        }
        finally
        {
            if (initialized)
            {
                PInvoke.CoUninitialize();
            }
        }
    }
}
