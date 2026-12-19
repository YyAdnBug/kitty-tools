// macOS 的分组表单会把首屏外的行也排好、建好控件。先放首屏，再按顺序补组，每批之间让出主线程给下一次点击。
// 搜索、直达和读屏要能立即找到任意一行，屏外截图也要一次画全。用 PolishProbeTests 的 KITTY_POLISH_SETTINGS_QUICK=pages 量。

import SwiftUI

/// 同一批里的组一起出现。序号从 1 开始，表单外用 buildsLaterSections(batches:) 指定总批数。
struct LaterSections<Content: View>: View {
  let batch: Int
  let content: () -> Content
  @Environment(\.settingsBatch) private var through

  init(_ batch: Int = 1, @ViewBuilder content: @escaping () -> Content) {
    self.batch = batch
    // 到这一批才求值。否则即使还没排到，Menu 里的应用枚举等也会抢在第一帧执行。
    self.content = content
  }

  var body: some View {
    if batch <= (through?.value ?? .max) { content() }
  }
}

extension View {
  func buildsLaterSections(batches: Int = 1, prepareEditors: (@MainActor () -> Void)? = nil)
    -> some View
  {
    modifier(LaterSectionsHost(batches: batches, prepareEditors: prepareEditors))
  }
}

private struct LaterSectionsHost: ViewModifier {
  let batches: Int
  let prepareEditors: (@MainActor () -> Void)?
  @Environment(\.appearsActive) private var appearsActive
  @Environment(\.accessibilityVoiceOverEnabled) private var voiceOver
  @Environment(\.accessibilitySwitchControlEnabled) private var switchControl
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  @Environment(SettingsPageSession.self) private var session: SettingsPageSession?
  @State private var progress = SettingsBuildProgress()

  private var immediate: Bool {
    !appearsActive || voiceOver || switchControl || navigation?.highlighted != nil
      || navigation?.focusedHotKeys != nil
  }

  // task 可能在布局过程中启动。等本轮布局和提交结束再计时，免得上一批耗掉等待时间。
  // 一次性观察，不持有窗口或视图。
  private func waitForLayout() async {
    await withCheckedContinuation { continuation in
      let observer = CFRunLoopObserverCreateWithHandler(
        nil, CFRunLoopActivity.beforeWaiting.rawValue, false, CFIndex.max
      ) { _, _ in continuation.resume() }
      CFRunLoopAddObserver(CFRunLoopGetMain(), observer, .commonModes)
    }
  }

  func body(content: Content) -> some View {
    // 补齐后不再观察可见性和搜索词，命中缓存时免得两张表单一起重排。
    let through = progress.value
    let paused = through < batches && session?.active == false
    // 表单补齐后不再限制行数。脚本库可能随后才刷新，多出一批时也不能藏起末尾几行。
    let ready = through >= batches || (!paused && immediate) ? Int.max : through
    content
      .environment(\.settingsBatch, ready == .max && through != .max ? nil : progress)
      .task(id: paused ? -1 : ready) {
        guard session?.active != false else { return }
        // 直达后即使描边消失也不再收回，免得丢掉滚动位置和焦点。
        guard ready < batches else {
          if through != .max { progress.value = .max }
          return
        }
        do {
          if let prepareEditors {
            // 命令表的输入框有时还要在下一轮排版。分两次短等，让它先排完，
            // 避免把这部分工作和下批控件挤在一起。
            await waitForLayout()
            try await Task.sleep(for: .milliseconds(1))
            guard session?.active != false else { return }
            if navigation?.picked == nil { prepareEditors() }
          }
          await waitForLayout()
          try await Task.sleep(for: .milliseconds(prepareEditors != nil ? 1 : 16))
          while navigation?.picked != nil {
            guard session?.active != false else { return }
            try await Task.sleep(for: .milliseconds(16))
          }
        } catch { return }
        guard !Task.isCancelled, session?.active != false else { return }
        progress.value = ready + 1 >= batches ? .max : ready + 1
      }
  }
}

// 只改进度，不把新的环境值逐层传给已经建好的控件。
@Observable final class SettingsBuildProgress {
  var value = 0
}

extension EnvironmentValues {
  @Entry var settingsBatch: SettingsBuildProgress?
}
