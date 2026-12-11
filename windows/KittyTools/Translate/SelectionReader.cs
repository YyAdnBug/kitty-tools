// 划词取词：先用 UI Automation 读焦点元素的选中文字（MTA 线程，500 ms 超时）；
// 读不到再「备份剪贴板 → 发 Ctrl+C → 等剪贴板序号变化（最多 500 ms）→ 读文本 → 还原」。
// UIA 明确说「焦点在系统的输入框里、选中的是空的」时就是没选中，不发 Ctrl+C 白等（PLAN-v41 R211，mac 11c0fc8a，issue #81；判断在 Core SelectionRead）。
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
        switch (SelectionRead.Outcome(read.ControlType, read.Framework, read.Text))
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
        Log.Info(copied is null ? "selection.none" : $"selection.clipboard chars={copied.Length}");
        return copied;
    }

    /// <summary>UIA 读到的：选中的字（读失败 null；有文字模式、没选中是 ""）、焦点元素的控件类型和框架（读不到 null）。</summary>
    private readonly record struct UiaRead(string? Text, int? ControlType, string? Framework);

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

        service.PauseForSelection();
        // 停在晾衣绳 / 角落卡 / 钉图上临时挂着的 Ctrl+C 先撤掉，不然这一下落到卡片上、拷的是截图（块 4 复查 B8，mac HoverKeyPanel.releaseAll）
        KeyActivity.ReleaseAll();
        var backup = ClipboardFormats.CaptureSnapshot();
        try
        {
            var before = PInvoke.GetClipboardSequenceNumber();
            if (!Keyboard.SendCtrlC())
            {
                return null;
            }

            var deadline = Environment.TickCount64 + 500;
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

            var text = ClipboardFormats.ReadPlainText();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        finally
        {
            if (backup is not null)
            {
                ClipboardFormats.RestoreSnapshot(backup);
            }

            service.ResumeAfterSelection();
        }
    }
}
