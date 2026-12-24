// 自动更新整条流水线（下载 → 校验 → 解压 → 找入口 → 比版本 → 覆盖），配单测和
// `--update-e2e` 自检。AutoUpdater 只负责提示、进度和重启，实际步骤都在这里，测试可以
// 用本地 file:// 传输 + 真 zip + 临时安装目录把成功和两条失败路（sha256 错、替换被占用回滚）
// 完整跑一遍，不用再照 HANDTEST 手工搭目录。
//
// 约定：
// - 失败时把「走到哪一步」和归哪一类（UpdateFailure.Kind：网络、磁盘满……）一起返回，调用方据此选提示文字；
// - 安装目录没有写权限、下载失败、解压失败、没 exe、版本对不上都算失败，旧版本一律不动；
// - 覆盖失败由 UpdateInstaller 自己回滚，这里只把失败透出来；
// - 下载的 zip 无论成败都在 finally 删掉，staging 留给调用方清理；
// - 校验、解压、覆盖都是同步的重活（整包 80 MB），AutoUpdater 整条放在主线程外跑（Task.Run）。
using System.IO.Compression;

namespace KittyTools.Core;

/// <summary>
/// Sha256：清单里写的（PLAN-gitcode）。有它就只核它、不取 .sha256——GitCode 那份清单签过名、sha256 跟着可信，GitCode 上的 .sha256 没签名；
/// 没有（API 那条路）才取 HashUrl。Build：清单里写的构建号（PLAN-v58），有它就连它一起核（测试版的包每版同一个地址、同一个版本号）。
/// </summary>
public sealed record UpdatePlan(string Version, string ZipUrl, string? HashUrl, string AssetName, string? Sha256 = null, string? Build = null);

public enum UpdateStep
{
    Download,
    Hash,
    Extract,
    Entry,
    Version,
    Install,
}

public sealed record UpdateFlowResult(
    bool Ok,
    UpdateStep Step,
    string? Error,
    IReadOnlyList<string> Installed,
    string? EntryDirectory,
    UpdateFailure.Kind Kind = UpdateFailure.Kind.Other)
{
    public static UpdateFlowResult Failed(UpdateStep step, string error, UpdateFailure.Kind kind = UpdateFailure.Kind.Other)
        => new(false, step, error, Array.Empty<string>(), null, kind);
}

public static class UpdateFlow
{
    /// <summary>
    /// 跑完整条流水线。传输用调用方给的两个函数（正常是 UpdateHttp，测试可以给假的），
    /// 版本号和构建号由 <paramref name="readVersion"/> 从解压出来的 exe 读（正常是 ReadVersion，读不到给 null）。
    /// 等于 PrepareAsync + Install（后台下好、退出时再装的那条路两步分开调，PLAN-v11 F7）。
    /// </summary>
    public static async Task<UpdateFlowResult> RunAsync(
        UpdatePlan plan,
        string downloadDirectory,
        string stagingDirectory,
        string installDirectory,
        Func<string, string, Action<long, long?>?, CancellationToken, Task> downloadAsync,
        Func<string, CancellationToken, Task<string>> getTextAsync,
        Func<string, AppVersion?> readVersion,
        Action<long, long?>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(installDirectory))
        {
            return UpdateFlowResult.Failed(UpdateStep.Install, "安装目录不存在");
        }

        var prepared = await PrepareAsync(
            plan, downloadDirectory, stagingDirectory, downloadAsync, getTextAsync, readVersion, progress, cancellationToken);
        return prepared.Ok ? Install(prepared.EntryDirectory!, installDirectory) : prepared;
    }

    /// <summary>
    /// 下载 → 校验 → 解压 → 找入口 → 比版本，不动安装目录。成了返回 Ok、Step = Version、EntryDirectory = 解压出来的那个
    /// 「Kitty Tools」文件夹（之后交给 Install）。下载的 zip 无论成败都删掉，staging 留给调用方。
    /// </summary>
    public static async Task<UpdateFlowResult> PrepareAsync(
        UpdatePlan plan,
        string downloadDirectory,
        string stagingDirectory,
        Func<string, string, Action<long, long?>?, CancellationToken, Task> downloadAsync,
        Func<string, CancellationToken, Task<string>> getTextAsync,
        Func<string, AppVersion?> readVersion,
        Action<long, long?>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(downloadDirectory);
        Directory.CreateDirectory(stagingDirectory);
        var zip = Path.Combine(downloadDirectory, plan.AssetName);
        var step = UpdateStep.Download;
        try
        {
            await downloadAsync(plan.ZipUrl, zip, progress, cancellationToken);
            // 点了「取消」，哪怕刚好下完也算取消（mac）
            cancellationToken.ThrowIfCancellationRequested();
            // 服务器没报大小的，进度一路是「不知道」：下完了说一声 100%，界面好换成「正在安装」
            progress?.Invoke(1, 1);

            step = UpdateStep.Hash;
            string? expected;
            if (UpdateHash.IsHex(plan.Sha256))
            {
                expected = plan.Sha256;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(plan.HashUrl))
                {
                    return UpdateFlowResult.Failed(UpdateStep.Hash, "这个版本没有附 .sha256");
                }

                var hashText = await getTextAsync(plan.HashUrl, cancellationToken);
                expected = UpdateHash.ExpectedFor(hashText, Path.GetFileName(zip));
            }

            if (expected is null || !UpdateHash.FileMatches(zip, expected))
            {
                return UpdateFlowResult.Failed(UpdateStep.Hash, "下载的更新包校验对不上");
            }

            step = UpdateStep.Extract;
            ZipFile.ExtractToDirectory(zip, stagingDirectory, overwriteFiles: true);

            step = UpdateStep.Entry;
            var entry = UpdateInstaller.FindEntryDirectory(stagingDirectory, "KittyTools.exe");
            if (entry is null)
            {
                return UpdateFlowResult.Failed(UpdateStep.Entry, "更新包里没有 KittyTools.exe");
            }

            step = UpdateStep.Version;
            // 版本号对得上，清单写了构建号的连构建号一起（mac isGenuine）
            var staged = readVersion(Path.Combine(entry, "KittyTools.exe"));
            if (staged is null || staged.Version != plan.Version || (plan.Build is not null && staged.Build != plan.Build))
            {
                return UpdateFlowResult.Failed(
                    UpdateStep.Version,
                    $"更新包的版本对不上（期望 {plan.Version}+{plan.Build}，实际 {staged?.Version ?? "?"}+{staged?.Build}）");
            }

            return new UpdateFlowResult(true, UpdateStep.Version, null, Array.Empty<string>(), entry);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // 没人点取消的 TaskCanceledException 是连接超时（HttpClient），照失败算
            return UpdateFlowResult.Failed(step, $"{ex.GetType().Name} 0x{ex.HResult:X8}", UpdateFailure.Classify(ex));
        }
        finally
        {
            UpdateDownload.TryDelete(zip);
            UpdateDownload.TryDelete(UpdateDownload.PartialPath(zip));
        }
    }

    /// <summary>把 PrepareAsync 解压出来的那个文件夹覆盖进安装目录（失败由 UpdateInstaller 自己回滚）。</summary>
    public static UpdateFlowResult Install(string entryDirectory, string installDirectory)
    {
        try
        {
            if (!Directory.Exists(installDirectory))
            {
                return UpdateFlowResult.Failed(UpdateStep.Install, "安装目录不存在");
            }

            var result = UpdateInstaller.Install(entryDirectory, installDirectory);
            return result.Ok
                ? new UpdateFlowResult(true, UpdateStep.Install, null, result.Installed, entryDirectory)
                : UpdateFlowResult.Failed(UpdateStep.Install, result.Error ?? "覆盖安装失败", result.Kind);
        }
        catch (Exception ex)
        {
            return UpdateFlowResult.Failed(UpdateStep.Install, $"{ex.GetType().Name} 0x{ex.HResult:X8}", UpdateFailure.Classify(ex));
        }
    }

    /// <summary>从 exe 的版本资源读是哪一版（ProductVersion，同正在跑的那一版的读法 UpdateReleases.Running）；读不出、不像版本号是 null。</summary>
    public static AppVersion? ReadVersion(string exePath)
    {
        try
        {
            var version = UpdateReleases.Running(System.Diagnostics.FileVersionInfo.GetVersionInfo(exePath).ProductVersion, string.Empty);
            return version.Version.Length == 0 ? null : version;
        }
        catch
        {
            return null;
        }
    }
}
