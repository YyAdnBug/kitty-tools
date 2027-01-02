// 英文表的「Translate」区（PLAN-v60）：翻译浮窗的增量翻译、AI 服务的附加请求参数。mac 还没有这两样；它做的时候照这里的说法，
// 句子进了 L10nTable.Mac.cs 以后这里同样的删掉。写法同别的区（L10nTable.cs 文件头）。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Translate() =>
    [
        // ---- 翻译浮窗：增量翻译
        ("增量翻译", "Keep Adding Text"),
        ("增量翻译：打开后，新划词、复制、截图的文字接在后面，整篇重新翻译",
            "Keep Adding Text: when on, text you select, copy or capture next is added below, and the whole text is translated again"),
        ("增量翻译已打开：新划词、复制、截图的文字接在后面，整篇重新翻译。点一下关闭，按 Esc 关掉浮窗也会关",
            "Keep Adding Text is on: text you select, copy or capture next is added below, and the whole text is translated again. Click to turn off; closing the panel with Esc also turns it off"),
        ("增量翻译已打开", "Keep Adding Text on"),
        ("增量翻译已关闭", "Keep Adding Text off"),
        ("这一段没接上", "Not added"),
        ("接上就超过 32 KB 上限了；先清空，再从头接", "The text would go over the 32 KB limit. Clear it, then start again"),
        ("没取到选中的文字", "Couldn’t get the selected text"),
        ("前面接好的都还在", "The text you already added is still here"),
        // ---- 翻译浮窗：清空（PLAN-v76 R516；mac 那句写的是 ⌘Z）
        ("清空（Ctrl+Z 找回原文）", "Clear (Ctrl+Z brings the text back)"),
        // ---- 设置 › 翻译 › AI 服务：附加请求参数
        ("附加请求参数", "Extra Request Parameters"),
        ("一个 JSON 对象，逐项加进请求里；和程序自己带的参数同名时用你写的",
            "A JSON object. Each entry is added to the request and replaces the app’s own value of the same name"),
        ("比如调温度、限制输出长度、开关思考，字段名照服务商的文档写。写了思考相关的参数，就不再自动关思考；写了 max_tokens，就不用程序的上限。model、messages、stream、system 由程序填，不能写。只加进请求的内容，不改请求头。",
            "Use it to set the temperature, limit the output length, or turn thinking on or off. Take the field names from your provider’s documentation. If you set a thinking parameter, the app no longer turns thinking off for you; if you set max_tokens, the app’s own limit isn’t used. The app fills in model, messages, stream and system, so you can’t set those. This only changes the request body, not the headers."),
        ("翻译浮窗、划词翻译并替换、截图翻译和「测试连接」都带上，只留在这台电脑、不跟着同步。内容明文存在设置和导出的文件里，别把密钥写在这里。",
            "Sent with every translation and with Test Connection. Kept on this PC and not synced. It’s stored as plain text in your settings and in exported files, so don’t put keys here."),
        ("第 {0} 行第 {1} 个字附近写错了，不是正确的 JSON。", "Not valid JSON: check line {0}, near character {1}."),
        ("要写成花括号括起来的一个 JSON 对象。", "This has to be one JSON object in curly braces."),
        ("「{0}」由程序填，不能写在这里。", "“{0}” is filled in by the app and can’t be set here."),
        ("「{0}」写了两遍。", "“{0}” appears twice."),
        ("太长了，最多 {0} 个字。", "Too long. The limit is {0} characters."),
        ("{0}改好之前不带附加参数。", "{0} Until it’s fixed, no extra parameters are sent."),
        ("{0}改好之前沿用上一次写对的。", "{0} Until it’s fixed, the last valid version is used."),
    ];
}
