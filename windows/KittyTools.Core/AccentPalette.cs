// PLAN-v7 U5：强调色 8 档（跟随系统 + 蓝 / 紫 / 品牌粉 / 红 / 橙 / 黄 / 绿 / 石墨）。
// 纯数据 + 对比度计算，界面层（Theme）再变成 WinUI 的 Color / Brush，配单测。
//
// 浅色 / 深色取苹果系统色；「键帽 / 图标上的符号」用黑还是白由相对亮度决定，不靠人肉记，
// 保证 ≥ 3:1 的图形对比（正文的 4.5:1 在 Kitty.AccentText 上另外保证）。
namespace KittyTools.Core;

public sealed record AccentDefinition(string Key, string Name, uint Light, uint Dark, bool DarkTextOnAccent);

public static class AccentPalette
{
    // 浅 / 深两档照 mac Shell/Accent.swift 的 fixed（macOS 15.7 系统设置里各强调色实测的 controlAccentColor，不是同名的
    // systemXxx；块 4 复查 A1）：品牌粉深浅同值 #FF4D7E（深色若提亮，白字只剩 2.7:1），截图家族的 HUD 取深色那一档。
    public static IReadOnlyList<AccentDefinition> All { get; } = new[]
    {
        new AccentDefinition("blue", "蓝", 0x007AFF, 0x007AFF, false),
        new AccentDefinition("purple", "紫", 0x953D96, 0xA550A7, false),
        new AccentDefinition("pink", "品牌粉", 0xFF4D7E, 0xFF4D7E, false),
        new AccentDefinition("red", "红", 0xE0383E, 0xFF5257, false),
        new AccentDefinition("orange", "橙", 0xF7821B, 0xF7821B, true),
        new AccentDefinition("yellow", "黄", 0xFFC726, 0xFFC600, true),
        new AccentDefinition("green", "绿", 0x62BA46, 0x62BA46, true),
        new AccentDefinition("graphite", "石墨", 0x989898, 0x8C8C8C, true),
    };

    public static AccentDefinition Default => All.First(item => item.Key == "pink");

    public static AccentDefinition? Find(string? key)
        => key is null ? null : All.FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>设置里存的旧值（brand）当作品牌粉。</summary>
    public static AccentDefinition FromSetting(string? setting, bool dark)
    {
        if (string.Equals(setting, "brand", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(setting, "system", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(setting))
        {
            return Default;
        }

        return Find(setting) ?? Default;
    }

    public static uint Value(AccentDefinition definition, bool dark) => dark ? definition.Dark : definition.Light;

    /// <summary>WCAG 相对亮度。</summary>
    public static double RelativeLuminance(uint rgb)
    {
        static double Channel(uint value)
        {
            var channel = value / 255.0;
            return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }

        var r = Channel((rgb >> 16) & 0xFF);
        var g = Channel((rgb >> 8) & 0xFF);
        var b = Channel(rgb & 0xFF);
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    /// <summary>WCAG 对比度（1–21）。</summary>
    public static double Contrast(uint a, uint b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        var lighter = Math.Max(la, lb);
        var darker = Math.Min(la, lb);
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>填充上面的符号色：深色字用 0x1A1A1A（不是纯黑，避免过硬）。</summary>
    public static uint OnAccent(uint background)
        => Contrast(background, 0x1A1A1Au) >= Contrast(background, 0xFFFFFFu) ? 0x1A1A1Au : 0xFFFFFFu;

    /// <summary>
    /// 强调文字，保证 ≥ 4.5:1：浅色背景上往黑里压（比填充深一档），深色背景上往白里提（mac ink.dark 是混 37% 白；
    /// 原来深色也往黑里压，紫色换成 mac 的 #A550A7 后对比度不够也压不上去）。
    /// </summary>
    public static uint AccentText(uint background, bool dark)
    {
        var target = dark ? 0x101010u : 0xFFFFFFu;
        for (var amount = 0.0; amount <= 0.8; amount += 0.05)
        {
            var candidate = dark ? Mix(background, 0xFFFFFF, amount) : Scale(background, 1 - amount);
            if (Contrast(candidate, target) >= 4.5)
            {
                return candidate;
            }
        }

        return background;
    }

    /// <summary>
    /// 截图家族强调色填充上的符号色（mac AccentPalette.onColor）：白字够非文本 3:1 就用白（品牌粉 3.2、蓝 4.0），
    /// 不够（橙、绿、浅色的石墨、黄）用 black 0.85。返回 ARGB。
    /// </summary>
    public static uint OnFill(uint fill) => Contrast(0xFFFFFF, fill) >= 3 ? 0xFFFFFFFFu : 0xD9000000u;

    /// <summary>按比例混到另一种颜色（0 = 不变，1 = 全是 other）。</summary>
    public static uint Mix(uint rgb, uint other, double amount)
    {
        static uint Channel(uint a, uint b, int shift, double t)
            => (uint)Math.Clamp(Math.Round(((a >> shift) & 0xFF) * (1 - t) + ((b >> shift) & 0xFF) * t), 0, 255) << shift;

        return Channel(rgb, other, 16, amount) | Channel(rgb, other, 8, amount) | Channel(rgb, other, 0, amount);
    }

    /// <summary>按比例混合到黑 / 白（0 = 不变，1 = 纯黑）。</summary>
    public static uint Scale(uint rgb, double factor)
    {
        var r = (uint)Math.Clamp(Math.Round(((rgb >> 16) & 0xFF) * factor), 0, 255);
        var g = (uint)Math.Clamp(Math.Round(((rgb >> 8) & 0xFF) * factor), 0, 255);
        var b = (uint)Math.Clamp(Math.Round((rgb & 0xFF) * factor), 0, 255);
        return (r << 16) | (g << 8) | b;
    }
}
