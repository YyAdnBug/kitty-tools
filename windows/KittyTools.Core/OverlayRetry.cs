// 截图翻译盖回时合批请求出错后要不要逐段补（mac AppDelegate.retriesSegments(after:)，第七轮体检 E18；PLAN-v42 R220 / 块 4 复查 C15）：
// 试过的服务里有一家被截断（批太长，逐段更短、补得回来；截断的不一定是最后一家）才补；别的错（断网、密钥不对、服务报错、没有译文）
// 逐段再来一遍也一样错，直接报。哪个错算「截断」由调用方认（TranslateError 在 App 里），这里只管判断，配单测。
namespace KittyTools.Core;

public static class OverlayRetry
{
    public static bool RetriesSegments<T>(IEnumerable<T> failures, Func<T, bool> truncated) => failures.Any(truncated);
}
