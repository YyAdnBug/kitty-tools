// 系统菜单里会变样子的那几个图标此刻该画什么（面板、搜索结果、刘海岛那一排、设置页三排共用，MenuBarSymbol 读它）：
// 声音跟着输出设备（连上 AirPods，系统就把喇叭换成 AirPods）、电池跟着电量和充没充电、专注模式跟着开着的那一种。
// 2026-12-31 用户截图：菜单栏上是耳机，设置里那一格还是喇叭。输入法那一格早就跟着变（MenuBarItems.InputSourceIcon）。
// 第一次画到时开始听（输出设备、电源各一条系统通知，不轮询），之后一直听。
// 没跟的：Wi‑Fi 的强弱和关着、天气、VPN 连没连、计时器走的字——系统此刻画成什么读不到，猜错了比固定的一个更糟。

import CoreAudio
import Observation

@MainActor @Observable final class MenuBarLiveIcons {
  static let shared = MenuBarLiveIcons()

  /// 这几个名字就是 MenuBarItems.Extra 给它们的固定符号
  nonisolated static let sound = "speaker.wave.2.fill"
  nonisolated static let battery = "battery.100percent"
  nonisolated static let focus = "moon.fill"

  private var headphones = OutputVolume.headphones()
  private var power = MenuBarLiveIcons.batterySymbol(SystemNotices.readPower())
  @ObservationIgnored private var output: AudioPropertyListener?
  @ObservationIgnored private var powerSource: PowerWatch?

  private init() {
    output = AudioPropertyListener(
      AudioObjectID(kAudioObjectSystemObject), OutputVolume.defaultDeviceAddress
    ) { [weak self] in
      self?.readOutput()
      // 刚连上那一下输出流可能还没报全（会当成不是耳机，之后没有别的通知来纠正）：过一秒再读一次
      Task {
        try? await Task.sleep(for: .seconds(1))
        self?.readOutput()
      }
    }
    powerSource = PowerWatch { [weak self] in
      let now = Self.batterySymbol(SystemNotices.readPower())
      if let self, now != power { power = now }
    }
  }

  private func readOutput() {
    let now = OutputVolume.headphones()
    if now != headphones { headphones = now }
  }

  /// 会变的换成此刻的样子，别的原样
  func symbol(_ name: String) -> String {
    switch name {
    case Self.sound: headphones ?? name
    case Self.battery: power
    // 专注模式只在 Kitty 本来就在读它时知道是哪一种（SystemFocus.wanted），不为这一格去读
    case Self.focus:
      SystemFocus.shared.current.map { SystemFocus.symbol($0.symbol, id: $0.id) } ?? name
    default: name
    }
  }

  /// 接着电源的带闪电（系统的符号里带闪电的只有满格那一个），没接的照电量分五档；没有电池、读不到是满格
  nonisolated static func batterySymbol(_ power: (plugged: Bool, percent: Int)?) -> String {
    guard let power else { return battery }
    return power.plugged
      ? "battery.100percent.bolt" : IslandBattery.symbol(Double(power.percent) / 100)
  }
}
