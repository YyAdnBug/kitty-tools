// 截图翻译「盖回原图」的边翻边显示：哪几段的译文到了先记着，把到了的贴上去给人看，不等全部翻完（2026-12-30）。

/// 一次只贴一遍：贴的时候又到了几段，贴完再贴一遍（合成、贴回整屏都要时间，一段排一遍会越落越后）
final class OverlayPreview {
  private var texts: [String]
  private let draw: ([String]) async -> Void
  private var drawing: Task<Void, Never>?
  private var isStale = false
  /// 一共要翻几段（有的段本来就不用翻）：都到齐了就不贴了，最后那张马上来
  var expected = Int.max

  /// count：一共几段；draw 收到的数组按段的顺序，还没到的是空串
  init(count: Int, draw: @escaping ([String]) async -> Void) {
    texts = Array(repeating: "", count: count)
    self.draw = draw
  }

  /// 下标 → 译文
  func arrived(_ translations: [Int: String]) {
    let news = translations.filter { !$1.isEmpty && texts[$0] != $1 }
    guard !news.isEmpty else { return }
    for (index, text) in news { texts[index] = text }
    guard texts.filter({ !$0.isEmpty }).count < expected else { return }
    isStale = true
    guard drawing == nil else { return }
    drawing = Task {
      while isStale, !Task.isCancelled {
        isStale = false
        await draw(texts)
      }
      drawing = nil
    }
  }

  /// 翻完、没翻成、停了都要调：不再贴，并等正在贴的那一遍完（不然它晚到，会盖掉最后那张）
  func finish() async {
    drawing?.cancel()
    await drawing?.value
  }
}
