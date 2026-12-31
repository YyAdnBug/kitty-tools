// 别的程序带按钮问你一句（PLAN-v67，mac issue #113 第二步：Shell/AskWire.swift）：App 和旁边那个命令行小工具（kitty-ask.exe）之间的约定。
// 两边引的是同一份（KittyTools.Ask 引 Core），不抄两份。只放纯函数，配单测 NotifyAskTests（期望值照 mac AskWireTests）。
//
// 小工具连上 App 的命名管道、各自核过对方的 exe，发一行 JSON（NotifyAsk），等一行回答：点了第几个按钮（"0"…），或者一个词（Refusal，没有选择）。
// 按钮的编号留在小工具里，不交给 App。听着的那一头在 App 的 Shell/PublicLinks.AskPipe.cs，问不问、排队、上岛在 PublicLinks.Ask.cs。
//
// 字太长、有看不见的字符时**整条不收，不截短**（和 NotifyLink.Clean 相反）：批准一条命令时，看不到的那一截可能正是要紧的。
// 小工具先查一遍（好告诉调用方哪里不对），App 收到后按不可信输入再查一遍。
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KittyTools.Core;

/// <summary>一问。Buttons 第一个是「同意」那一类（小工具只对它返回 0）；Timeout：多少秒没点算没有选择（从发出时算，排队、第一次问你允不允许都算在里面）。</summary>
public sealed record NotifyAsk(string Title, string? Body, IReadOnlyList<string> Buttons, int Timeout)
{
    /// <summary>没有选择的几种。词发布后只加不改（和 mac 一样）；认不出的词调用方一律当没有选择。</summary>
    public enum Refusal
    {
        /// <summary>到点没点。</summary>
        Timeout,

        /// <summary>你关掉了（×、上滑、Esc）。</summary>
        Closed,

        /// <summary>这个来源没被允许，或者问着时被撤了。</summary>
        Blocked,

        /// <summary>排满了、问得太频繁。</summary>
        Busy,

        /// <summary>Kitty 没开、连不上、锁屏、全屏程序正占着。</summary>
        Unavailable,
    }

    /// <summary>一条消息（连结尾的换行）最多多少字节。</summary>
    public const int MaxMessage = 8192;

    public const int TitleLimit = 80;
    public const int BodyLimit = 300;
    public const int BodyLines = 6;
    public const int MaxButtons = 3;
    public const int ButtonLimit = 12;
    public const int MinTimeout = 5;
    public const int MaxTimeout = 600;
    public const int DefaultTimeout = 60;

    /// <summary>小工具的文件名（和 App 的 exe 放在一起）；两头核对方就看是不是同一个文件夹里的这一个。</summary>
    public const string ToolName = "kitty-ask.exe";

    public const string AppName = "KittyTools.exe";

    /// <summary>管道叫什么：数据目录的名字 + 会话号（几个人同时登录、装了 Dev 版时各用各的）。</summary>
    public static string PipeName(string dataFolderName, int session) => $"{dataFolderName}.Ask.{session.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>发给小工具的那一行（不带换行）。</summary>
    public static string Line(int button) => button.ToString(CultureInfo.InvariantCulture);

    public static string Line(Refusal refusal) => refusal switch
    {
        Refusal.Timeout => "timeout",
        Refusal.Closed => "closed",
        Refusal.Blocked => "blocked",
        Refusal.Busy => "busy",
        _ => "unavailable",
    };

    public static Refusal? RefusalOf(string line)
    {
        foreach (var refusal in Enum.GetValues<Refusal>())
        {
            if (Line(refusal) == line)
            {
                return refusal;
            }
        }

        return null;
    }

    /// <summary>哪里不对（给写脚本的人看的英文，不进界面）；null = 能收。</summary>
    [JsonIgnore]
    public string? Problem
    {
        get
        {
            // 收到的 JSON 里可能就没有这几样
            if (string.IsNullOrWhiteSpace(Title))
            {
                return "--title is empty";
            }

            if (Count(Title) > TitleLimit)
            {
                return $"--title is longer than {TitleLimit}";
            }

            if (!IsPlain(Title))
            {
                return "--title has a line break or an invisible character";
            }

            if (Body is not null)
            {
                if (Count(Body) > BodyLimit)
                {
                    return $"--body is longer than {BodyLimit}";
                }

                // 空行也算行：用一串空行把要紧的字顶下去也不行
                if (Body.Split('\n').Length > BodyLines)
                {
                    return $"--body has more than {BodyLines} lines";
                }

                if (!IsPlain(Body, lines: true))
                {
                    return "--body has an invisible character";
                }
            }

            if (Buttons is null || Buttons.Count is 0 or > MaxButtons)
            {
                return "give 1 to 3 --button";
            }

            foreach (var text in Buttons)
            {
                if (string.IsNullOrWhiteSpace(text))
                {
                    return "a button has no text";
                }

                if (Count(text) > ButtonLimit)
                {
                    return $"a button's text is longer than {ButtonLimit}";
                }

                if (!IsPlain(text))
                {
                    return "a button's text has an invisible character";
                }
            }

            if (Buttons.Distinct(StringComparer.Ordinal).Count() != Buttons.Count)
            {
                return "two buttons have the same text";
            }

            return Timeout is < MinTimeout or > MaxTimeout ? $"--timeout is {MinTimeout} to {MaxTimeout} seconds" : null;
        }
    }

    private static int Count(string text) => new StringInfo(text).LengthInTextElements;

    /// <summary>
    /// 每个字都看得见：控制字符（换行按 lines）、格式字符（改文字方向的、零宽的）、行 / 段分隔符、系统不画的填充字符都不行；emoji 里连接用的
    /// U+200D、变体选择符照收；一个字上最多叠 4 个附加符号（再多会画到上下几行上）。
    /// </summary>
    public static bool IsPlain(string text, bool lines = false)
    {
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            if (element == "\n")
            {
                if (!lines)
                {
                    return false;
                }

                continue;
            }

            var runes = element.EnumerateRunes().ToArray();
            var marks = 0;
            for (var index = 0; index < runes.Length; index++)
            {
                var rune = runes[index];
                if (rune.Value == 0x200D)
                {
                    if (index == 0 || index + 1 >= runes.Length || !IsEmoji(runes[index + 1]))
                    {
                        return false;
                    }

                    continue;
                }

                if (rune.Value is 0xFE0F or 0xFE0E)
                {
                    if (!IsEmoji(runes[0]))
                    {
                        return false;
                    }

                    continue;
                }

                switch (Rune.GetUnicodeCategory(rune))
                {
                    case UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Format
                        or UnicodeCategory.Surrogate:
                        return false;
                    case UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark:
                        marks++;
                        break;
                }

                // 落单的代理项（坏的 UTF-16）枚举出来是替换字符
                if (rune == Rune.ReplacementChar || IsIgnorable(rune.Value))
                {
                    return false;
                }
            }

            if (marks > 4)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Unicode 的 Default_Ignorable_Code_Point（.NET 没有这个属性）：系统什么都不画的那些。</summary>
    private static bool IsIgnorable(int value)
        => value is 0x00AD or 0x034F or 0x061C or (>= 0x115F and <= 0x1160) or (>= 0x17B4 and <= 0x17B5) or (>= 0x180B and <= 0x180F) or
            (>= 0x200B and <= 0x200F) or (>= 0x202A and <= 0x202E) or (>= 0x2060 and <= 0x206F) or 0x3164 or (>= 0xFE00 and <= 0xFE0F) or 0xFEFF or
            0xFFA0 or (>= 0xFFF0 and <= 0xFFF8) or (>= 0x1BCA0 and <= 0x1BCA3) or (>= 0x1D173 and <= 0x1D17A) or (>= 0xE0000 and <= 0xE0FFF);

    /// <summary>Unicode 的 Emoji 属性（.NET 没有）：放宽到整段，只用来认「连接符、变体选择符是跟着 emoji 的」。</summary>
    private static bool IsEmoji(Rune rune)
        => rune.Value is (>= 0x1F000 and <= 0x1FAFF) or (>= 0x2600 and <= 0x27BF) or (>= 0x2190 and <= 0x21FF) or (>= 0x2300 and <= 0x23FF) or
            (>= 0x2B00 and <= 0x2BFF) or (>= 0x25A0 and <= 0x25FF) or (>= 0x2934 and <= 0x2935) or (>= '0' and <= '9') or '#' or '*' or
            0x00A9 or 0x00AE or 0x203C or 0x2049 or 0x2122 or 0x2139 or 0x24C2 or 0x3030 or 0x303D or 0x3297 or 0x3299;

    /// <summary>编成一行（结尾带换行）；太大是 null。</summary>
    [JsonIgnore]
    public byte[]? Message
    {
        get
        {
            var json = JsonSerializer.SerializeToUtf8Bytes(this, NotifyAskJson.Default.NotifyAsk);
            return json.Length + 1 <= MaxMessage ? [.. json, (byte)'\n'] : null;
        }
    }

    /// <summary>收到的一行（不带换行）；拆不开、有哪里不对都是 null。</summary>
    public static NotifyAsk? Decode(ReadOnlySpan<byte> message)
    {
        if (message.Length >= MaxMessage)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(message, NotifyAskJson.Default.NotifyAsk) is { Problem: null } ask ? ask : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(NotifyAsk))]
internal sealed partial class NotifyAskJson : JsonSerializerContext;
