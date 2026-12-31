// 划词取词：先用 UI Automation 读焦点元素的选中文字（MTA 线程，500 ms 超时）；
// 读不到再「备份剪贴板 → 发 Ctrl+C → 等剪贴板序号变化（最多 500 ms）→ 读文本 → 还原」。
// UIA 明确说「焦点在系统的输入框里、选中的是空的」时就是没选中，不发 Ctrl+C 白等（PLAN-v41 R211，mac 11c0fc8a，issue #81；判断在 Core SelectionRead）。
// 剪贴板没动（没选中）就不写回去；没等到的那一下可能晚到，放手后再盯 1.5 秒（ClipboardService.WatchLateCopyAsync，PLAN-v70 §8）。
// 0.12.1 起（PLAN-v70 R429 R430）：网页里会丢段落的先 Ctrl+C、拿不到再用 UIA 读到的；密码框当没选中；
// 拷来的是文件、是编辑器没选中时拷的整行，不拿去翻；CurrentAsync 只看 UIA（译文粘回去前后核对选区用，不碰剪贴板）。
// 调用方保证：取到词之前不显示翻译浮窗（先显示会抢走原窗口的焦点，选区就没了）。
// ponytail: UIA 的超时只是不再等结果，卡住的 COM 调用要等它自己返回；第一版接受。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Accessibility;

namespace KittyTools;

internal static class SelectionReader
{
    public static async Task<string?> ReadAsync(CancellationToken cancellationToken)
    {
        // 原样返回（不去首尾空白）：替换原文时照它补回原选区首尾的空白和换行（PLAN-v9-translate B7），判空交给调用方。
        var read = await ReadViaUiaAsync(cancellationToken);
        var kind = Outcome(read);
        switch (kind)
        {
            case SelectionReadKind.Text:
                Log.Info($"selection.uia chars={read.Text!.Trim().Length}");
                return read.Text;
            case SelectionReadKind.Empty:
                // 只记框架名（Win32 / XAML 这种），不记字
                Log.Info($"selection.empty-input framework={read.Framework}");
                return null;
        }

        var copied = await ReadViaClipboardAsync(cancellationToken);
        if (copied is null && kind == SelectionReadKind.Web)
        {
            Log.Info($"selection.uia-web chars={read.Text!.Trim().Length}");
            return read.Text;
        }

        Log.Info(copied is null ? "selection.none" : $"selection.clipboard chars={copied.Length}");
        return copied;
    }

    /// <summary>现在选中的是什么，只问 UIA、不碰剪贴板（译文粘回去前后核对用）。</summary>
    public static async Task<(SelectionReadKind Kind, string? Text)> CurrentAsync()
    {
        var read = await ReadViaUiaAsync(CancellationToken.None);
        return (Outcome(read), read.Text);
    }

    private static SelectionReadKind Outcome(UiaRead read)
        => read.IsPassword ? SelectionReadKind.Empty : SelectionRead.Outcome(read.ControlType, read.Framework, read.Text);

    /// <summary>
    /// UIA 读到的：选中的字（读失败 null；有文字模式、没选中是 ""）、焦点元素的控件类型和框架（读不到 null）；密码框不读字。
    /// </summary>
    private readonly record struct UiaRead(string? Text, int? ControlType, string? Framework, bool IsPassword = false);

    private static async Task<UiaRead> ReadViaUiaAsync(CancellationToken cancellationToken)
    {
        try
        {
            var task = Task.Run(ReadViaUia, cancellationToken);
            var finished = await Task.WhenAny(task, Task.Delay(500, cancellationToken));
            if (finished != task)
            {
                return default;
            }

            return await task;
        }
        catch (OperationCanceledException)
        {
            return default;
        }
        catch
        {
            return default;
        }
    }

    private static unsafe UiaRead ReadViaUia()
    {
        var initialized = false;
        try
        {
            var result = PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED);
            initialized = result.Succeeded;
            if (CUIAutomation.CreateInstance<IUIAutomation>(out var automation).Failed || automation is null)
            {
                return default;
            }

            try
            {
                var focused = automation->GetFocusedElement();
                if (focused is null)
                {
                    return default;
                }

                try
                {
                    // 焦点元素是什么（报空信不信得过，Core SelectionRead）：读不到就当不知道
                    int? type = null;
                    string? framework = null;
                    try
                    {
                        // 密码框里的字绝不读出来，也不发 Ctrl+C
                        if (focused->CurrentIsPassword)
                        {
                            return new UiaRead(null, null, null, IsPassword: true);
                        }

                        type = (int)focused->CurrentControlType;
                        var id = focused->CurrentFrameworkId;
                        try
                        {
                            framework = id.ToString();
                        }
                        finally
                        {
                            PInvoke.SysFreeString(id);
                        }
                    }
                    catch
                    {
                        // 没这两个属性的元素：照旧走 Ctrl+C 兜底
                    }

                    UiaRead Read(string? text) => new(text, type, framework);
                    var unknown = focused->GetCurrentPattern(UIA_PATTERN_ID.UIA_TextPatternId);
                    if (unknown is null)
                    {
                        return Read(null);
                    }

                    try
                    {
                        if (unknown->QueryInterface(out IUIAutomationTextPattern* pattern).Failed || pattern is null)
                        {
                            return Read(null);
                        }

                        try
                        {
                            var ranges = pattern->GetSelection();
                            if (ranges is null)
                            {
                                return Read(null);
                            }

                            try
                            {
                                // 读成功了、一段选区都没有 = 没选中（输入框里光标停着时多半是一段空的选区，同样是 ""）
                                if (ranges->Length <= 0)
                                {
                                    return Read(string.Empty);
                                }

                                var range = ranges->GetElement(0);
                                if (range is null)
                                {
                                    return Read(null);
                                }

                                try
                                {
                                    // REVIEW R58：以前取 2048 个字符，长选区后面直接丢掉、也不说一声。
                                    // 取全文，长度交给 TranslateCoordinator 那道 32 KB 检查（超了会提示分段）。
                                    var text = range->GetText(-1);
                                    try
                                    {
                                        return Read(text.ToString() ?? string.Empty);
                                    }
                                    finally
                                    {
                                        PInvoke.SysFreeString(text);
                                    }
                                }
                                finally
                                {
                                    range->Release();
                                }
                            }
                            finally
                            {
                                ranges->Release();
                            }
                        }
                        finally
                        {
                            pattern->Release();
                        }
                    }
                    finally
                    {
                        unknown->Release();
                    }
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
            return default;
        }
        finally
        {
            if (initialized)
            {
                PInvoke.CoUninitialize();
            }
        }
    }

    /// <summary>按格式名登记过的号（系统范围内同名同号）。</summary>
    private static readonly uint WebCustomData = Register(SelectionRead.WebCustomData);
    private static readonly uint[] LineCopies = SelectionRead.LineCopyFormats.Select(Register).ToArray();

    private static unsafe uint Register(string name)
    {
        fixed (char* p = name)
        {
            return PInvoke.RegisterClipboardFormat(new PCWSTR(p));
        }
    }

    /// <summary>刚拷来的其实不是选中的字：编辑器里什么都没选、拷了整行（文件由 ReadPlainText 认，给 null）。</summary>
    private static bool IsWholeLine()
        => LineCopies.Any(format => format != 0 && PInvoke.IsClipboardFormatAvailable(format)) ||
           (WebCustomData != 0 && PInvoke.IsClipboardFormatAvailable(WebCustomData) &&
            ClipboardFormats.ReadForProbe(WebCustomData)?[WebCustomData] is { } data && SelectionRead.IsEmptyEditorSelection(data));

    /// <summary>发了 Ctrl+C 最多等剪贴板动多久（毫秒）。mac 看「拷贝」菜单是灰的就少等，Windows 没有统一的菜单可读，一律等满。</summary>
    private const int CopyWaitMs = 500;

    private static async Task<string?> ReadViaClipboardAsync(CancellationToken cancellationToken)
    {
        var service = ClipboardService.Instance;
        var target = Foreground.Get();
        if (service is null || target == default)
        {
            return null;
        }

        var targetElevated = Foreground.IsProcessElevated(Foreground.PidOf(target));
        var selfElevated = Foreground.IsProcessElevated((uint)Environment.ProcessId);
        if (targetElevated && !selfElevated)
        {
            // SendInput 会被系统悄悄拦掉：不去改用户剪贴板。
            return null;
        }

        if (ClipboardFormats.SnapshotLoses())
        {
            // 剪贴板里是 CAD 图元这类还原不回去的东西：不发 Ctrl+C，免得还原后只剩一张图（issue #68 D2）。
            Log.Info("selection.skip-clipboard reason=unrestorable");
            return null;
        }

        // 上一次划词的 Ctrl+C 还没等到：对面欠着两下，取到字以后另一下还会来
        var owed = service.AwaitingLateCopy;
        service.PauseForSelection();
        // 停在晾衣绳 / 角落卡 / 钉图上临时挂着的 Ctrl+C 先撤掉，不然这一下落到卡片上、拷的是截图（块 4 复查 B8，mac HoverKeyPanel.releaseAll）
        KeyActivity.ReleaseAll();
        var lent = ClipboardFormats.Lending;
        if (ClipboardFormats.CaptureSnapshot() is not { } backup)
        {
            // 原来的内容存不全：不借，不然放不回去（v62-review-clip 第 2 条）
            Log.Info("selection.skip-clipboard reason=no-backup");
            ClipboardFormats.EndBorrow();
            service.ResumeAfterSelection();
            return null;
        }

        var before = PInvoke.GetClipboardSequenceNumber();
        var sent = false;
        try
        {
            sent = Keyboard.SendCtrlC();
            if (!sent)
            {
                return null;
            }

            var deadline = Environment.TickCount64 + CopyWaitMs;
            while (Environment.TickCount64 < deadline)
            {
                if (PInvoke.GetClipboardSequenceNumber() != before)
                {
                    break;
                }

                try
                {
                    await Task.Delay(12, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
            }

            if (PInvoke.GetClipboardSequenceNumber() == before)
            {
                return null;
            }

            // 有的程序先清空再写：动了却还没有字的，再看两回
            var text = ClipboardFormats.ReadPlainText();
            for (var round = 0; text is null && round < 2; round++)
            {
                try
                {
                    await Task.Delay(12, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return null;
                }

                text = ClipboardFormats.ReadPlainText();
            }

            if (!string.IsNullOrWhiteSpace(text) && IsWholeLine())
            {
                Log.Info("selection.whole-line");
                return null;
            }

            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        finally
        {
            var untouched = PInvoke.GetClipboardSequenceNumber() == before;
            if (untouched && !lent)
            {
                // 剪贴板没动：里面还是用户那一份，写回去反而少了各家自己的格式（Excel 的单元格、剪切的文件）
                ClipboardFormats.EndBorrow();
            }
            else if (!ClipboardFormats.RestoreSnapshot(backup))
            {
                _ = ClipboardService.ReturnLaterAsync(backup, PInvoke.GetClipboardSequenceNumber());
            }

            service.ResumeAfterSelection();
            if (sent && (untouched || owed))
            {
                _ = service.WatchLateCopyAsync(backup, target);
            }
        }
    }
}
