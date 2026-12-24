// 设置里收成一行、点进去编辑的那几项的小字（PLAN-v18 L4，mac FeaturesPage.summary 8bbc2f8d）：纯函数，配单测。
// 网页搜索那一行在 WebSearch.Summary。
// PLAN-v28 X1：推进行行尾的状态（次要字色写在 › 左边，中文不超过 10 个字；Problem 是橙字），子页页头那一句用同一个函数。
namespace KittyTools.Core;

public static class SettingsSummary
{
    /// <summary>通用页「功能」那一行：关着的少列关着的，开着的少列开着的。features：按显示顺序的（名字，开没开）。</summary>
    public static string Features(IReadOnlyList<(string Title, bool On)> features)
    {
        var opened = features.Where(feature => feature.On).Select(feature => feature.Title).ToList();
        var closed = features.Where(feature => !feature.On).Select(feature => feature.Title).ToList();
        if (closed.Count == 0)
        {
            return T("{0} 个功能都开着", features.Count);
        }

        if (opened.Count == 0)
        {
            return T("{0} 个功能都关着", features.Count);
        }

        return closed.Count <= opened.Count
            ? T("开着 {0} 个；关着：{1}", opened.Count, L10n.List(closed))
            : T("开着：{0}；另外 {1} 个关着", L10n.List(opened), closed.Count);
    }

    /// <summary>推进行行尾：文字和是不是问题（橙字）。</summary>
    public readonly record struct RowValue(string Text, bool Problem = false);

    /// <summary>
    /// 通用 › 同步：没开「关」/ 正在同步「正在同步…」/ 好了「x 分钟前」/ 停了橙「停了」/ 等确认橙「等你确认」（同 mac SyncSection 的口径）。
    /// state 是 Syncer 的状态（idle / syncing / busy / stopped / confirm），lastSync 是 Unix 毫秒（0 = 还没同步过）。
    /// </summary>
    public static RowValue Sync(bool enabled, string? state, long lastSync, DateTimeOffset now)
    {
        if (!enabled)
        {
            return new RowValue(T("关"));
        }

        return state switch
        {
            "stopped" => new RowValue(T("停了"), true),
            "confirm" => new RowValue(T("等你确认"), true),
            "syncing" => new RowValue(T("正在同步…")),
            _ when lastSync <= 0 => new RowValue(T("开着")),  // mac SyncSection：开着、还没同步过一轮
            _ => new RowValue(Ago(DateTimeOffset.FromUnixTimeMilliseconds(lastSync), now)),
        };
    }

    /// <summary>「刚刚」「12 分钟前」「3 小时前」「昨天」「11月3日」。</summary>
    public static string Ago(DateTimeOffset at, DateTimeOffset now)
    {
        var local = at.ToOffset(now.Offset);
        var minutes = (now - local).TotalMinutes;
        if (minutes < 1)
        {
            return T("刚刚");
        }

        if (minutes < 60)
        {
            return T("{0} 分钟前", (int)minutes);
        }

        if (local.Date == now.Date)
        {
            return T("{0} 小时前", (int)(minutes / 60));
        }

        // 日期写成格式项（PLAN-v37 §3）：英文表里是 {0:MMM d}，按界面语言的 Culture 出月份名
        return local.Date == now.Date.AddDays(-1) ? T("昨天") : T("{0:M月d日}", local);
    }

    /// <summary>
    /// 通用 › 备份与导出导入：自动备份开着写最近一份的时刻（今天 09:12 / 昨天 22:40 / 11月3日），没备成橙「没备成」；关着「自动备份关着」。
    /// latest：最近一份每日备份的时刻（没有是 null）；failed：另存的那份没写成（ArchiveService.CopyProblem）。
    /// </summary>
    public static RowValue Backup(bool daily, DateTime? latest, bool failed, DateTime now)
    {
        if (!daily)
        {
            return new RowValue(T("自动备份关着"));
        }

        if (failed)
        {
            return new RowValue(T("没备成"), true);
        }

        if (latest is not { } at)
        {
            return new RowValue(T("还没有备份"));
        }

        return at.Date == now.Date ? new RowValue(T("今天 {0:HH:mm}", at))
            : at.Date == now.Date.AddDays(-1) ? new RowValue(T("昨天 {0:HH:mm}", at))  // mac SettingsBackup.when 带时刻
            : new RowValue(T("{0:M月d日}", at));
    }

    /// <summary>截图 › 上传（PLAN-v51，mac uploadValue）：传到哪；开着截完自动上传的多说一声。没填好不是出错，不用橙字。</summary>
    public static RowValue ShotUpload(string? destination, bool auto)
        => new(destination is null ? T("还没设置") : auto ? T("{0} · 自动上传", destination) : destination);

    /// <summary>截图 › 截图历史：开「30 天 · 2 GB」（0 写「一直留着」「不限」）/ 关「关」。</summary>
    public static RowValue ShotHistory(bool on, int days, int megabytes)
    {
        if (!on)
        {
            return new RowValue(T("关"));
        }

        var keep = days <= 0 ? T("一直留着") : T("{0} 天", days);
        var size = megabytes <= 0 ? T("不限") : megabytes % 1024 == 0 ? $"{megabytes / 1024} GB" : $"{megabytes} MB";
        return new RowValue($"{keep} · {size}");
    }

    /// <summary>
    /// 翻译 › 翻译服务（PLAN-v53，mac servicesValue）：缺配置的先说（橙字），一个都没开也是橙字；否则列开着的，超过三个写「等 N 个」。
    /// enabled：开着的服务的显示名（按列表顺序）；problems：其中缺配置的。
    /// </summary>
    public static RowValue Services(IReadOnlyList<string> enabled, IReadOnlyList<string> problems)
        => problems.Count switch
        {
            1 => new RowValue(T("{0} 缺配置", problems[0]), true),
            > 1 => new RowValue(T("{0} 个服务缺配置", problems.Count), true),
            _ when enabled.Count == 0 => new RowValue(T("一个都没开"), true),
            _ when enabled.Count > 3 => new RowValue(T("{0} 等 {1} 个", L10n.List(enabled.Take(3)), enabled.Count)),
            _ => new RowValue(L10n.List(enabled)),
        };

    /// <summary>截图 › 框选与截取（PLAN-v53，mac captureValue）：「圆角 8 点 · 工具栏靠右」/「直角 · 工具栏居中」。</summary>
    public static RowValue Capture(double radius, string? toolbar)
    {
        var side = toolbar == "center" ? T("工具栏居中") : T("工具栏靠右");
        return new RowValue(radius > 0 ? T("圆角 {0} 点 · {1}", (int)radius, side) : T("直角 · {0}", side));
    }

    /// <summary>翻译 › 翻译历史：开「最多 5000 条」/「不限」/ 关「关」。</summary>
    public static RowValue TranslateHistory(bool on, int limit)
        => !on ? new RowValue(T("关")) : limit <= 0 ? new RowValue(T("不限")) : new RowValue(T("最多 {0} 条", limit));

    /// <summary>翻译 › 查词与朗读：发音那一项的短名，大模型按词典回答开着时前面加「词典 · 」。</summary>
    public static RowValue Lookup(bool wordMode, int voice)
    {
        var name = WordVoiceChoice.Short[Math.Clamp(voice, 0, WordVoiceChoice.Short.Length - 1)];
        return new RowValue(wordMode ? T("词典 · {0}", name) : name);
    }

    /// <summary>启动器 › 脚本命令：开「n 个脚本」，有读不成的橙「n 个有问题」；关「关」。</summary>
    public static RowValue Scripts(bool enabled, int count, int broken)
        => !enabled ? new RowValue(T("关"))
            : broken > 0 ? new RowValue(T("{0} 个有问题", broken), true)
            : new RowValue(T("{0} 个脚本", count));  // mac 0 个也写「0 个脚本」

    /// <summary>便签 › 屏幕边缘：「开着 · 右边」/「开着 · 左边」/「关」。</summary>
    public static RowValue Deck(bool enabled, string? edge)
        => !enabled ? new RowValue(T("关")) : new RowValue(edge == "left" ? T("开着 · 左边") : T("开着 · 右边"));

    /// <summary>启动器 › 应用：「n 个别名」（没有时不写）。</summary>
    public static RowValue Apps(int aliases) => new(aliases > 0 ? T("{0} 个别名", aliases) : string.Empty);
}
