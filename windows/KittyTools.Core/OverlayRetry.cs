// 截图翻译盖回时哪些错要逐段补、一批没成别的照翻（mac AppDelegate+ShotText.swift 的 retriesSegments / toleratingFailures / inParallel；
// PLAN-v42 R220、PLAN-v64）。哪个错算「截断」「被拦下」由调用方认（TranslateError 在 App 里），这里只管判断和调度，配单测。
namespace KittyTools.Core;

public static class OverlayRetry
{
    /// <summary>
    /// 合批请求出错后要不要逐段再请求一遍：试过的服务里有一家被截断（批太长，逐段更短、补得回来；截断的不一定是最后一家），
    /// 或者被审核拦下（多半只是其中一段）才补；别的错（断网、密钥不对、服务报错、没有译文）逐段再来一遍也一样错。
    /// </summary>
    public static bool RetriesSegments<T>(IEnumerable<T> failures, Func<T, bool> retriable) => failures.Any(retriable);

    /// <summary>
    /// 最多 limit 个一起跑、一个完成补下一个，结果按下标放回；一个没成只是那个位置空着（null），别的照跑。还一个都没成、已经有 limit 个没成
    /// 就不往下试了（断网、密钥不对：剩下的一个个等超时也一样），连同一个都没成的抛最后一个错。取消照样往外抛、其余的停。
    /// finished(完成了几个) 每完成一个在调用方的线程上调一次；failed 拿到每个没成的错（记日志用）。
    /// </summary>
    public static async Task<List<T?>> ToleratingFailuresAsync<T>(
        int count, int limit, Func<int, CancellationToken, Task<T>> work, CancellationToken cancellationToken,
        Action<int>? finished = null, Action<Exception>? failed = null)
        where T : class
    {
        var results = new T?[count];
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var running = new List<(Task<T> Task, int Index)>();
        var (next, done, failures) = (0, 0, 0);
        Exception? failure = null;
        void Launch()
        {
            if (next < count)
            {
                var index = next++;
                running.Add((work(index, stop.Token), index));
            }
        }

        try
        {
            for (var slot = 0; slot < Math.Max(1, limit); slot++)
            {
                Launch();
            }

            while (running.Count > 0)
            {
                var ready = await Task.WhenAny(running.Select(item => item.Task));
                var at = running.FindIndex(item => ReferenceEquals(item.Task, ready));
                var index = running[at].Index;
                running.RemoveAt(at);
                done++;
                try
                {
                    results[index] = await ready;
                }
                catch (Exception ex) when (ex is not OperationCanceledException && !cancellationToken.IsCancellationRequested)
                {
                    failure = ex;
                    failures++;
                    failed?.Invoke(ex);
                    if (failures == done && done >= limit)
                    {
                        throw;
                    }
                }

                finished?.Invoke(done);
                Launch();
            }
        }
        catch
        {
            stop.Cancel();
            // 被叫停的那几个的错没人等：看一眼，免得落进「没人接的异常」
            foreach (var (task, _) in running)
            {
                _ = task.ContinueWith(left => _ = left.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            }

            throw;
        }

        if (failure is not null && failures == count)
        {
            throw failure;
        }

        return results.ToList();
    }
}
