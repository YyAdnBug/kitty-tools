// 英文表的「Upload」区（PLAN-v51 截图上传）：mac 原话的英文在 L10nTable.Mac.cs，这里只有说到凭据管理器、这台电脑、提示的几句。写法见 L10nTable.Capture.cs。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Upload() =>
    [
        // Core：出错的话
        ("这台电脑的时间和服务器差太多", "This PC’s clock is too far off from the server"),

        // 设置 › 截图 › 上传
        ("S3 兼容存储：AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、七牛、MinIO 都行，填接入地址、存储桶和一对密钥。WebDAV 用单独的一套账号和文件夹，和同步的分开。Secret、密码存在这台电脑的凭据管理器里；这几样都不跟着导出和同步。",
            "S3-compatible storage: AWS S3, Cloudflare R2, Alibaba Cloud OSS, Tencent Cloud COS, Qiniu and MinIO all work; enter the endpoint, bucket and a key pair. WebDAV uses its own account and folder, separate from sync. The secret and password are stored in Credential Manager on this PC; none of this is exported or synced."),
        ("截图拷贝、存储、另存为之后自动传上去。传完时剪贴板没被别处改过，链接就替换刚拷的图（开着剪贴板历史时图还在历史里）；改过的话不动剪贴板，提示上给「拷贝链接」。钉图、识字、截图翻译不传。",
            "Screenshots are uploaded after you copy, save or save as. If nothing else was copied in the meantime, the link replaces the copied image (with Clipboard History on, the image stays there); otherwise the clipboard is left alone and the notice offers “Copy Link”. Pinning, text recognition and screenshot translation don’t upload."),

        // 上传的表单
        ("Secret 存在这台电脑的凭据管理器里，不跟着导出和同步。填了公开访问地址（自定义域名、CDN，对着存储桶的根），链接就用它拼。",
            "The secret is stored in Credential Manager on this PC and isn’t exported or synced. If you enter a public URL (custom domain or CDN pointing at the bucket root), links are built from it."),
        ("密码存在这台电脑的凭据管理器里。文件夹没有的话上传时新建；公开访问地址对着这个文件夹，不填时链接是 WebDAV 的地址，多半要登录才看得到。",
            "The password is stored in Credential Manager on this PC. The folder is created on the first upload if it doesn’t exist. The public URL points at this folder; without it, links use the WebDAV address, which usually needs a login to view."),
        ("Secret 存不进凭据管理器", "Couldn’t save the secret to Credential Manager"),
    ];
}
