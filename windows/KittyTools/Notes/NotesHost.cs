// 便签这一族在运行时的总管（PLAN-v13 第 2 批起；照 mac AppDelegate 里 finishLaunchingNotes / applyFeatures 的便签那几段）：
// - 启动：打开便签库（打不开时记下，界面起来以后问一次怎么恢复）、图片目录、到期清理（「最近删除」满 30 天、没人引用的图满 30 天）、
//   示例便签；之后的窗口（快速记一条、全部便签、屏幕边缘那叠、浮动便签）各批接到这里。
// - **数据层不跟着功能开关走**（mac-native §1「功能开关」）：便签功能关着时库照开、每日备份照做、到期照删，只是入口全藏。
// - Flush：锁屏、睡眠、退出前把攒着的打字落下去。
// - 每日维护（ScheduleBackup 时跟着走：启动、锁屏 / 解锁、睡眠唤醒）：到期清理 + 便签库的每日备份（线程池上）。
// - 记下选中的字（PLAN-v29 N1，mac noteFromSelection / recordAsNote，4322f41d）：全局动作、启动器、托盘；翻译浮窗原文那一排、翻译历史的
//   Ctrl+K「记成便签」也走 RecordAsNote。取字同划词翻译（SelectionReader）；便签正文里选的读便签自己的选区，不发 Ctrl+C。
using System.Runtime.InteropServices;
using System.Text;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static partial class NotesHost
{
    private static DateTime _maintainedDay;

    /// <summary>正在取选中的字（备份剪贴板 → Ctrl+C → 还原）：忙时忽略重复的。</summary>
    private static bool _readingSelection;

    public static NoteStore? Store => NoteStore.Instance;

    /// <summary>启动时调一次（UI 线程）。</summary>
    public static void Start(DispatcherQueue queue)
    {
        var store = NotesRecovery.OpenOrRecord(queue);
        if (store is not null)
        {
            Ready(store);
            return;
        }

        if (NotesRecovery.Needed is not null)
        {
            // 界面起来以后再问（同 Recovery：启动时同步等对话框等不到 XamlRoot）。
            queue.TryEnqueue(async () =>
            {
                if (await NotesRecovery.AskAndRepairAsync(queue, ExportedNotes()) is { } repaired)
                {
                    Ready(repaired);
                }
            });
        }
        else if (NotesRecovery.Unavailable is not null)
        {
            // 更新版本写的（退回了旧版本）：不问，启动时说一次，不然便签全没了像是丢了（mac openNotes）
            queue.TryEnqueue(() => NoticeHost.Show(T("便签这次用不了"), T("数据是更新版本写的，更新后照常可用"), NoticeTone.Warning,
                NoticeActions.Open(Paths.DataDirectory) with { Title = T("打开文件夹") }));
        }
    }

    private static void Ready(NoteStore store)
    {
        store.Images = new NoteImageStore(Paths.NotesImagesDirectory);
        store.IsOpen = id => NoteEditing.IsOpen(id) || NoteFloats.IsFloating(id);
        store.IsComposing = NoteEditing.IsComposing;
        Maintain(force: true);
        var settings = SettingsService.Current;
        var step = NoteSample.Next(settings.NotesSampleAdded, settings.NotesDeckEnabled, store.Book.All.Count);
        if (step != NoteSample.Step.Skip)
        {
            if (step == NoteSample.Step.Add)
            {
                var binding = SettingsDefaults.EffectiveBinding(settings, HotKeyActions.NoteCapture);
                var key = binding.VirtualKey == 0 ? null : Core.HotKeyRules.Display(binding.VirtualKey, binding.Modifiers);
                var left = settings.NotesDeckEdge == "left";
                store.Create(Core.L10n.IsEnglish
                    ? NoteSample.Body(left ? "left" : "right", key, english: true)
                    : NoteSample.Body(left ? "左" : "右", key));
            }

            settings.NotesSampleAdded = true;
            SettingsService.Save();
        }

        Log.Info($"notes.ready count={store.Book.All.Count}");
        NoteFloats.RestoreAtLaunch();
        NoteDeck.Refresh();
    }

    /// <summary>「新建便签」（快捷键、托盘、主界面、启动器、药丸的右键菜单；同 mac newNote）：屏幕边缘那叠开得了就建一条在那叠里打开，
    /// 开不了（总开关关着、哪块屏都放不了）在全部便签窗口里新建。</summary>
    public static void NewNote()
    {
        if (Usable() is null)
        {
            return;
        }

        if (!NoteDeck.OpenNew())
        {
            NotesWindow.NewNote();
        }
    }

    /// <summary>打开某一条（快速记一条存完那句轻提示上的「打开」，可能是很久以后点的）：还在、那叠开得了就在那叠里，
    /// 不然去全部便签窗口里它在的地方（没了就只打开窗口）。</summary>
    public static void Open(string id)
    {
        if (Usable() is not { } store)
        {
            return;
        }

        if (store.Book.Find(id) is { IsActive: true } && NoteDeck.Open(id))
        {
            return;
        }

        NotesWindow.ShowNote(id);
    }

    /// <summary>
    /// 把选中的字记成一条便签（全局动作「记下选中的字」、启动器、托盘）：读选区同划词翻译——自家浮层在前台时先收起、把前台还给原来的程序；
    /// 便签正文里选的读便签自己的选区。没选中字时顶部提示说一声。正在截图时响一声（同划词翻译）。
    /// ponytail: 和划词翻译各有各的「忙」：两个键在半秒内一起按，两次「备份剪贴板 → Ctrl+C → 还原」会交错；真碰上再合成一把锁
    /// </summary>
    public static async void NoteFromSelection()
    {
        if (Usable() is null || _readingSelection || TranslateHost.IsSelectionBusy)
        {
            return;
        }

        if (ScreenshotSession.IsActive)
        {
            SystemSound.Beep();
            return;
        }

        if (NoteEditing.Focused() is { } editor)
        {
            // 便签正文里：读它自己的选区（图片令牌去掉，同划词翻译）
            var selected = NoteImages.Stripping(editor.SelectedText);
            if (string.IsNullOrWhiteSpace(selected))
            {
                NoticeHost.Show(T("没有选中文字"), string.Empty, NoticeTone.Warning);
                return;
            }

            RecordAsNote(selected);
            return;
        }

        _readingSelection = true;
        try
        {
            // 固定着、键盘在别的程序里的剪贴板面板不动（mac yieldKeyForSelection 只收是 key 的）
            if (OverlayHost.HasKeyboard)
            {
                OverlayHost.Hide(restoreForeground: true);
            }

            if (TranslateHost.IsVisible && Foreground.IsOurs(Foreground.Get()))
            {
                TranslateHost.Hide(restoreForeground: true);
            }

            var text = await SelectionReader.ReadAsync(CancellationToken.None);
            if (string.IsNullOrWhiteSpace(text))
            {
                NoticeHost.Show(T("没有选中文字"), string.Empty, NoticeTone.Warning);
                return;
            }

            RecordAsNote(text);
        }
        catch (Exception ex)
        {
            Log.Error("notes.selection-failed", ex);
        }
        finally
        {
            _readingSelection = false;
        }
    }

    /// <summary>
    /// 把一段字记成一条新便签（选中的字、翻译浮窗的原文、翻译历史的原文；mac recordAsNote）：同快速记一条记成新便签——去掉首尾空白、
    /// 标题空着（列表里显示正文第一行），超过单条上限不存；顶部提示「已记下」+ 它的标题，带「打开」。
    /// </summary>
    public static void RecordAsNote(string text)
    {
        if (Usable() is not { } store)
        {
            return;
        }

        var body = NoteText.TrimSpacesAndNewlines(text.Replace("\r\n", "\n").Replace('\r', '\n'));
        if (body.Length == 0)
        {
            NoticeHost.Show(T("没有选中文字"), string.Empty, NoticeTone.Warning);
            return;
        }

        if (Encoding.UTF8.GetByteCount(body) > Note.MaxBodyBytes)
        {
            NoticeHost.Show(T("太长了，一条便签最多 1 MB"), string.Empty, NoticeTone.Warning);
            return;
        }

        var id = store.Create(body).Id;
        Log.Info("notes.recorded-selection");
        if (store.SaveProblem is { } problem)
        {
            // 字在内存里、仓库会自己再试（同快速记一条）
            NoticeHost.Show(T("记下了，但还没存上"), problem, NoticeTone.Warning);
        }
        else
        {
            NoticeHost.Show(T("已记下"), store.Book.Find(id)?.DisplayTitle ?? string.Empty, NoticeTone.Success,
                new NoticeAction(T("打开"), () => Open(id), Opens: true));
        }
    }

    /// <summary>功能开关改了（ShellRuntime.ApplyFeatures 调）：关 = 落盘、收起快速记一条、关掉全部便签窗口、浮着的收起（固定着的位置留着，
    /// 打开后放回原处）、那叠收起；开 = 固定着的浮回去、那叠出来。数据层照旧（库开着、备份、到期清理）。</summary>
    public static void ApplyFeature()
    {
        if (Features.IsOn(Feature.Notes))
        {
            NoteFloats.RestoreAtLaunch();
        }
        else
        {
            Flush();
            NoteCaptureWindow.HideIfOpen();
            NotesWindow.CloseIfOpen();
            NoteFloats.CloseAll();
        }

        NoteDeck.Refresh();
    }

    /// <summary>便签这次用得了吗（用不了时说一句）。</summary>
    private static NoteStore? Usable()
    {
        if (Store is null)
        {
            NoticeHost.Show(T("便签这次用不了"), NotesRecovery.Unavailable ?? T("便签的数据打不开"), NoticeTone.Warning);
        }

        return Store;
    }

    /// <summary>退出前（托盘、主界面、启动器的「退出」，装更新重启）：攒着的改动落不下去就问一句（同 mac flushBeforeQuit）——
    /// 重试 / 继续退出（这些改动会丢）/ 取消。返回 false = 不退了。关机、注销（WM_ENDSESSION）没法问，不走这里。</summary>
    public static bool ConfirmQuit()
    {
        if (Store is not { } store)
        {
            return true;
        }

        while (!store.Flush())
        {
            // MB_CANCELTRYCONTINUE | MB_ICONWARNING | MB_SETFOREGROUND | MB_TOPMOST：没有窗口也能弹
            var answer = MessageBox(IntPtr.Zero,
                T("便签有改动没存上（{0}）。\n点「继续」退出的话，这些改动会丢。", store.SaveProblem ?? T("原因不明")),
                Paths.ProductName, 0x6 | 0x30 | 0x10000 | 0x40000);
            switch (answer)
            {
                case 10: // IDTRYAGAIN
                    continue;
                case 11: // IDCONTINUE
                    Log.Warn("notes.quit-unsaved");
                    return true;
                default:
                    return false;
            }
        }

        return true;
    }

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(IntPtr hwnd, string text, string caption, uint type);

    /// <summary>锁屏、睡眠、退出前：把攒着的打字落下去。</summary>
    public static void Flush() => Store?.Flush();

    /// <summary>每天一次的清理：「最近删除」满 30 天的真删、没人引用满 30 天的图删（便签这次用不了时不清）。</summary>
    public static void Maintain(bool force = false)
    {
        if (Store is not { } store || (!force && _maintainedDay == DateTime.Today))
        {
            return;
        }

        _maintainedDay = DateTime.Today;
        var purged = store.PurgeExpired();
        if (purged > 0)
        {
            Log.Info($"notes.trash-purged count={purged}");
        }

        // 快速记一条的草稿里贴的图也算有人引用（PLAN-v26 N2）
        var referenced = store.Book.ReferencedImages;
        referenced.UnionWith(NoteCaptureWindow.DraftImages());
        store.Images?.Purge(referenced, NoteStore.Now);
    }

    /// <summary>便签库的每日备份（线程池上调）；便签这次用不了、还没问怎么恢复的时候不备（别拿坏的库顶掉好的备份）。</summary>
    public static void BackupIfDue(string directory, DateTime now)
    {
        if (NotesRecovery.Needed is null && File.Exists(Path.Combine(directory, NotesBackupPlan.DatabaseName)))
        {
            NotesBackup.Run(directory, now);
        }
    }

    /// <summary>每日 JSON 备份里最近一份带着几条便签（打不开时的对话框说一句「之后还能导回来」）。</summary>
    private static (DateTime Day, int Count)? ExportedNotes()
    {
        try
        {
            foreach (var path in ArchiveService.BackupFiles("Kitty Tools 自动备份 *.json"))
            {
                if (ArchiveService.Decode(File.ReadAllText(path)) is { Notes: { Count: > 0 } notes })
                {
                    return (File.GetLastWriteTime(path).Date, notes.Count);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.exported-scan-failed {ex.GetType().Name}");
        }

        return null;
    }
}
