// 公开网址认发送方的那一半：exe 的 Authenticode 签名（复查 C §7.2 #54，同 mac verifiedTeam）。
// WinVerifyTrust（WINTRUST_ACTION_GENERIC_VERIFY_V2，不弹界面、不查吊销、只用缓存里的网址：认来源不该等网络）验过签名，
// 再从同一份验证状态里取签名者证书的名字（WTHelperProvDataFromStateData → WTHelperGetProvSignerFromChain → CertGetNameStringW）——
// 只认验过的那张证书，不另外读文件里的签名块（没验过的签名块谁都能拷一份贴上去）。
// 只看 exe 自带的签名：系统程序（目录签名，catalog）这里验不过，照旧按路径认；它们大都在中转名单里，Windows 目录下的另外只开 https / http。
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class PublicLinks
{
    /// <summary>exe 的签名有效时签名者的名字（证书的简单显示名），没签名、验不过、读不到给 null。Program.Main 里认发送方时调（几十毫秒）。</summary>
    internal static unsafe string? Publisher(string path)
    {
        try
        {
            fixed (char* file = path)
            {
                var info = new WinTrustFileInfo { Size = (uint)sizeof(WinTrustFileInfo), FilePath = (IntPtr)file };
                var data = new WinTrustData
                {
                    Size = (uint)sizeof(WinTrustData),
                    UiChoice = 2, // WTD_UI_NONE
                    RevocationChecks = 0, // WTD_REVOKE_NONE
                    UnionChoice = 1, // WTD_CHOICE_FILE
                    File = (IntPtr)(&info),
                    StateAction = 1, // WTD_STATEACTION_VERIFY：留着验证状态，下面取签名者
                    ProviderFlags = 0x10 /* WTD_REVOCATION_CHECK_NONE */ | 0x1000, /* WTD_CACHE_ONLY_URL_RETRIEVAL */
                };
                var action = GenericVerifyV2;
                var result = WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                try
                {
                    return result == 0 ? SignerName(data.StateData) : null;
                }
                finally
                {
                    data.StateAction = 2; // WTD_STATEACTION_CLOSE
                    _ = WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"links.publisher-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>验证状态里第一个签名者的证书名字。CRYPT_PROVIDER_SGNR 里证书链指针在第 16 字节（x86 / x64 / ARM64 一样），
    /// CRYPT_PROVIDER_CERT 里证书在一个 DWORD 之后、按指针对齐。</summary>
    private static string? SignerName(IntPtr state)
    {
        var provider = WTHelperProvDataFromStateData(state);
        if (provider == IntPtr.Zero)
        {
            return null;
        }

        var signer = WTHelperGetProvSignerFromChain(provider, 0, false, 0);
        if (signer == IntPtr.Zero)
        {
            return null;
        }

        var chain = Marshal.ReadIntPtr(signer, 16);
        var certificate = chain == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(chain, IntPtr.Size);
        if (certificate == IntPtr.Zero)
        {
            return null;
        }

        var buffer = new char[256];
        var length = CertGetNameString(certificate, 4 /* CERT_NAME_SIMPLE_DISPLAY_TYPE */, 0, IntPtr.Zero, buffer, (uint)buffer.Length);
        var name = length > 1 ? new string(buffer, 0, (int)length - 1).Trim() : string.Empty;
        return name.Length > 0 ? name : null;
    }

    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustFileInfo
    {
        public uint Size;
        public IntPtr FilePath;
        public IntPtr FileHandle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint Size;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr File;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }

    [LibraryImport("wintrust.dll")]
    private static partial int WinVerifyTrust(IntPtr window, ref Guid action, ref WinTrustData data);

    [LibraryImport("wintrust.dll")]
    private static partial IntPtr WTHelperProvDataFromStateData(IntPtr state);

    [LibraryImport("wintrust.dll")]
    private static partial IntPtr WTHelperGetProvSignerFromChain(IntPtr provider, uint signer, [MarshalAs(UnmanagedType.Bool)] bool counterSigner,
        uint counterSignerIndex);

    [LibraryImport("crypt32.dll", EntryPoint = "CertGetNameStringW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CertGetNameString(IntPtr certificate, uint type, uint flags, IntPtr typeParameter, [Out] char[] name, uint size);
}
