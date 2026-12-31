// 设置同步在 App 里的那一半（PLAN-v21 第 2 批）：两本账（settings 和 mac 互认、windows-settings 只在 Windows 之间）跟 App 一样长，
// 设置一存（SettingsService.Changed）就在 UI 线程空下来时比一遍、记改的时刻（mac SettingsSync.noteChanges / recordChanges）；
// 每轮同步由 SyncFolder.Sources 用它们新建两个 SettingsSyncSource。读写设置走 SettingsSyncFields，
// 存过的键、透传、改的时刻都跟着 settings.json 一起存（D6）。落了同步来的设置之后照常 Save：ShellRuntime 看着 Changed
// 自己跟上（热键重注册、外观和强调色、功能起停、停用名单、自动检查更新，同导入），剪贴板历史当场按新的保留天数、图片上限清一遍；清掉了几条、
// 两个快捷键撞了同一个组合都用轻提示说一声（Tell）。
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class SettingsSyncState
{
    private static Host? _host;
    private static DispatcherQueue? _dispatcher;
    private static bool _queued;

    public static SettingsSyncBook? Settings { get; private set; }

    public static SettingsSyncBook? Windows { get; private set; }

    public static void Start(SyncLedger ledger, DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
        _host = new Host(ledger);
        var firstCount = SettingsService.Current.SyncStoredKeys is null;
        Settings = new SettingsSyncBook(SettingsSync.Kind, SettingsSyncMap.Shared, SettingsSyncMap.FindShared, _host);
        Windows = new SettingsSyncBook(SettingsSync.WindowsKind, SettingsSyncFields.WindowsKeys, SettingsSyncFields.FindWindows, _host);
#if DEBUG
        if (SettingsSyncFields.Missing.FirstOrDefault() is { } missing)
        {
            Log.Error("settings-sync.missing-field " + missing);
        }
#endif
        // 升级上来第一次算出的「存过的键」（D4：和本机默认不一样的）当场存下来，之后改回默认也还算存过
        if (firstCount)
        {
            _host.Save(landed: false);
        }

        SettingsService.Changed += Queue;
    }

    /// <summary>设置存了：攒到 UI 线程空下来再比（一次改好几项只比一回；比完要存时自己再存一次，那次不再引起比较）。</summary>
    private static void Queue()
    {
        if (_queued || _host is null || _host.Saving || _dispatcher is null)
        {
            return;
        }

        _queued = true;
        _dispatcher.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            _queued = false;
            var settings = Settings?.Note() == true;
            var windows = Windows?.Note() == true;
            if (settings || windows)
            {
                _host.Save(landed: false);
            }
        });
    }

    private sealed class Host(SyncLedger ledger) : SettingsSyncHost
    {
        private HashSet<string>? _stored;

        public bool Saving { get; private set; }

        private static Settings Current => SettingsService.Current;

        public override HashSet<string> Stored
            => _stored ??= new HashSet<string>(Current.SyncStoredKeys ?? new List<string>(), StringComparer.Ordinal);

        public override long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public override bool Busy
            => RecordingHost.IsRecording || AudioHost.IsRecording || StatusScreenHost.Active || SettingsWindow.RecordingHotKey ||
               CommandKeyRecorder.AnyRecording;

        public override SettingValue? Read(SettingKey key) => SettingsSyncFields.Read(Current, key);

        public override SettingValue? Default(SettingKey key) => SettingsSyncFields.Default(key);

        public override void Write(SettingKey key, SettingValue? value) => SettingsSyncFields.Write(Current, key, value);

        public override bool Accept(SettingKey key, SettingValue value) => SettingsSyncFields.Accept(key, value);

        public override bool Tracking(string kind) => Current.SyncEnabled || ledger.Read(kind) is not null;

        /// <summary>第一次合跟着别的电脑换了几项：两类一起算，这一轮完了说一声（PLAN-v21 第 4 批）。</summary>
        public override void Followed(string kind, int count)
        {
            _followed += count;
            Log.Info($"settings-sync.followed kind={kind} count={count}");
            Tell();
        }

        private int _followed;

        /// <summary>换了保留设置当场清掉的历史有几条。</summary>
        private int _pruned;

        private (string First, string Second)? _clash;

        private bool _telling;

        /// <summary>这一轮落下来的事攒到一起说一次（提示只有一块地方，一条接一条弹，后面的会把前面的盖掉）：快捷键撞了最要紧，只说它。</summary>
        private void Tell()
        {
            if (_telling || _dispatcher is not { } dispatcher)
            {
                return;
            }

            _telling = true;
            dispatcher.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                var (followed, pruned, clash) = (_followed, _pruned, _clash);
                (_followed, _pruned, _clash, _telling) = (0, 0, null, false);
                if (clash is { } pair)
                {
                    NoticeHost.Show(T("同步来的两个快捷键撞了"),
                        T("「{0}」和「{1}」用了同一个组合，后一个注册不上", SettingsDefaults.RowTitleShown(pair.First), SettingsDefaults.RowTitleShown(pair.Second)),
                        NoticeTone.Warning, NoticeActions.AppSettings("hotkeys"));
                }
                else if (followed > 0)
                {
                    NoticeHost.Show(T("设置跟着已经在同步的电脑换了"), pruned > 0
                        ? L10n.Clauses(new[] { T("换了 {0} 项", followed), T("按新的设置清掉了 {0} 条历史", pruned) })
                        : T("换了 {0} 项；之后两边都改过的，后改的留下", followed), NoticeTone.Normal);
                }
                else if (pruned > 0)
                {
                    NoticeHost.ShowWith(T("同步换了剪贴板的保留设置"), T("按新的设置清掉了 {0} 条历史", pruned), NoticeTone.Normal, Glyphs.Update, null);
                }
            });
        }

        public override Dictionary<string, string> Passthrough(string kind) => kind == SettingsSync.Kind
            ? Current.SyncPassthrough ??= new Dictionary<string, string>(StringComparer.Ordinal)
            : Current.SyncPassthroughWindows ??= new Dictionary<string, string>(StringComparer.Ordinal);

        public override Dictionary<string, long> Times(string kind) => kind == SettingsSync.Kind
            ? Current.SyncChangedAt ??= new Dictionary<string, long>(StringComparer.Ordinal)
            : Current.SyncChangedAtWindows ??= new Dictionary<string, long>(StringComparer.Ordinal);

        public override void Save(bool landed)
        {
            Current.SyncStoredKeys = Stored.Order(StringComparer.Ordinal).ToList();
            Saving = true;
            try
            {
                SettingsService.Save();
            }
            finally
            {
                Saving = false;
            }

            if (landed)
            {
                // 落下来的也让另一本看一眼（settings 落了主题，windows-settings 跟着记下）
                Queue();
                Log.Info("settings-sync.landed");
                // 换了保留天数、图片上限：当场按新的清（mac settingsImported），不然要等下一次复制或重开
                _pruned += ClipboardService.Instance?.EnforceLimits() ?? 0;
                var bindings = SettingsDefaults.DefaultHotKeys.Select(entry => new KeyValuePair<string, string>(
                    entry.Action, SettingsSyncFields.Read(Current, SettingsSyncMap.HotKey(entry.Action))?.Text ?? string.Empty));
                _clash = SettingsSync.Clash(bindings) ?? _clash;
                if (_pruned > 0 || _clash is not null)
                {
                    Tell();
                }
            }
        }
    }
}
