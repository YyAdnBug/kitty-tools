// 翻译浮窗的短时缓存（issue #70，2026-12-05 拍板页 https://claude.ai/artifact/5nWf1kffsgsuqBYDwxiZaW「全部按推荐」，
// 对标 OpenAI Translator 的内存 LRU）：同一个服务（整份配置）、同一次请求（预处理后的原文、源、目标、单词模式、讲解）
// 5 分钟内再翻，直接给上次完整翻好的结果，不再请求服务。纯值类型，由 TranslateCoordinator 拿着：
// - 只在内存里：不落盘、不进日志 / 备份 / 同步；锁屏、退出、清空翻译历史时清空（TranslateCoordinator.forgetCache）
// - 只存完整翻完的：出错、截断、被取消、空结果都不存（存的那一下在 TranslateCoordinator.run 的 .done 里）
// - 只给翻译浮窗用：「划词翻译并替换」、截图盖回不查也不存（重做多半是嫌上次的不好）
// - 键是整份配置：改了模型、地址、附加要求、讲解开关、名字……自然对不上，不另外判断「改了设置」。密钥在钥匙串、不在键里：
//   只存翻成功的，换密钥不影响
// - 卡片「重新翻译」、⌘R 绕过并用新结果覆盖（大模型每次的说法可能不一样，想换一种说法就点它）
// - 5 分钟从存进去那一刻算（命中不续期）；超过 50 条丢最久没用到的那条。时间用 ContinuousClock（睡眠也走）

nonisolated struct TranslateCache {
  struct Key: Hashable, Sendable {
    let service: TranslateService
    let request: TranslateRequest
  }

  static let lifetime: Duration = .seconds(5 * 60)
  static let limit = 50

  private struct Entry {
    var text: String
    let stored: ContinuousClock.Instant
    var used: ContinuousClock.Instant
  }

  private var entries: [Key: Entry] = [:]

  var count: Int { entries.count }

  /// 5 分钟内存过的完整结果；过期的顺手扔掉
  mutating func text(for key: Key, now: ContinuousClock.Instant) -> String? {
    guard let entry = entries[key] else { return nil }
    guard now - entry.stored < Self.lifetime else {
      entries[key] = nil
      return nil
    }
    entries[key]?.used = now
    return entry.text
  }

  /// 存一条完整翻完的结果（同一个键覆盖）：先扔掉过期的，多出上限就丢最久没用到的
  mutating func store(_ text: String, for key: Key, now: ContinuousClock.Instant) {
    entries = entries.filter { now - $0.value.stored < Self.lifetime }
    entries[key] = Entry(text: text, stored: now, used: now)
    if entries.count > Self.limit,
      let oldest = entries.min(by: { $0.value.used < $1.value.used })?.key
    {
      entries[oldest] = nil
    }
  }

  mutating func removeAll() { entries = [:] }
}
