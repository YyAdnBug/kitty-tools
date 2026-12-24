// 压缩 / 转 GIF 中途取消的自检（HANDTEST 4139、4140，2026-12-24 Windows 核验时加的）：`--video-cancel-probe=<目录>`，只在测试档；
// 目录里先放一段 source.mp4（要够长，压得完要好几秒的）。
// 刚出来「正在压缩… 0%」就取消、压到一半再取消：都不冒出「已压缩」、文件夹里不多文件；进度被别的提示换掉之后取消：那条提示还在，
// 上面的按钮点得动。不碰剪贴板、不发按键，结果写 <目录>\report.md，跑完就退。
using System.Text;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class VideoCancelProbe
{
    public const string ArgumentPrefix = "--video-cancel-probe=";

    public static async Task RunAsync(string directory)
    {
        var report = new StringBuilder("# 压缩、转 GIF 中途取消（PLAN-v54）\n\n");
        var failures = 0;
        void Check(bool ok, string text)
        {
            failures += ok ? 0 : 1;
            report.Append(ok ? "- ok " : "- **不对** ").Append(text).Append('\n');
        }

        var source = Path.Combine(directory, "source.mp4");
        try
        {
            await Task.Delay(1500);
            int Files() => Directory.GetFiles(directory, "source*").Length;
            async Task<bool> UntilAsync(Func<bool> done, int milliseconds)
            {
                for (var waited = 0; waited < milliseconds; waited += 20)
                {
                    if (done())
                    {
                        return true;
                    }

                    await Task.Delay(20);
                }

                return done();
            }

            // 4140：0% 刚出来、压到一半
            foreach (var late in new[] { false, true })
            {
                NoticeHost.HideForProbe();
                var job = CompressionService.CompressAsync(source, showCard: false);
                Check(await UntilAsync(() => NoticeHost.TextForProbe.StartsWith("正在压缩", StringComparison.Ordinal), 2000), $"出来了「{NoticeHost.TextForProbe}」");
                if (late)
                {
                    Check(await UntilAsync(() => CompressionService.Progress > 0.05, 20000), $"压到 {CompressionService.Progress:P0}");
                }

                CompressionService.Cancel();
                var stopped = await Task.WhenAny(job, Task.Delay(8000)) == job;
                Check(stopped && await job is null, $"4140 {(late ? "压到一半" : "0% 刚出来")}取消：停了");
                await Task.Delay(1200);
                Check(Files() == 1, $"4140 文件夹里没多文件（{Files()} 个）");
                Check(NoticeHost.TextForProbe.Length == 0, $"4140 进度收起、不另说（{NoticeHost.TextForProbe}）");
            }

            // 4139：进度被「撤销」那条换掉之后再取消
            foreach (var gif in new[] { true, false })
            {
                NoticeHost.HideForProbe();
                Task<string?> job = gif ? GifService.ConvertAsync(source, showCard: false) : CompressionService.CompressAsync(source, showCard: false);
                Check(await UntilAsync(() => (gif ? GifService.Progress : CompressionService.Progress) > 0.02, 20000), gif ? "GIF 转起来了" : "压起来了");
                var pressed = false;
                NoticeHost.Show("便签已删除", "探针", NoticeTone.Normal, new NoticeAction("撤销", () => pressed = true));
                await Task.Delay(900);
                Check(NoticeHost.TextForProbe.StartsWith("便签已删除", StringComparison.Ordinal), $"4139 进度还在走，那条没被换掉（{NoticeHost.TextForProbe}）");
                if (gif)
                {
                    GifService.Cancel(source);
                }
                else
                {
                    CompressionService.Cancel();
                }

                Check(await Task.WhenAny(job, Task.Delay(8000)) == job && await job is null, $"4139 {(gif ? "转 GIF" : "压缩")}取消：停了");
                await Task.Delay(500);
                Check(NoticeHost.TextForProbe.StartsWith("便签已删除", StringComparison.Ordinal), "4139 「撤销」那条还在");
                Check(NoticeHost.PressForProbe("撤销") && pressed, "4139 「撤销」点得动");
                Check(Files() == 1, "4139 文件夹里没多文件");
            }
        }
        catch (Exception ex)
        {
            Check(false, $"出错 {ex.GetType().Name} {ex.Message}");
        }

        report.Append(failures == 0 ? "\n全部通过。\n" : $"\n{failures} 项不对。\n");
        await File.WriteAllTextAsync(Path.Combine(directory, "report.md"), report.ToString());
        Environment.Exit(failures == 0 ? 0 : 1);
    }
}
