// 睡眠关蓝牙（插件，2026-11-17；用户转来的请求「对标 Bluesnooze」，PLAN §10「睡眠关蓝牙」）：电脑睡下去时关掉蓝牙，醒来
// 再打开——放在包里时蓝牙鼠标 / 键盘不会把它弄醒，睡着的 Mac 也不会去抢手机连着的耳机。
// 对标（只看行为，不拷代码）：Bluesnooze 原版（每次睡眠都关、醒来一律打开）、它最常用的 fork（醒来只恢复睡前的状态）、
// 原版没合的 PR #62（接着外接显示器时不关，不然合盖模式下蓝牙键鼠叫不醒电脑）、Vorssaint 的「睡眠时的蓝牙」（两个开关：
// 睡眠时关、醒来时重新打开，后者只管它自己关掉的）。我们的取舍：
// - 什么时候关：「只在合上盖子时关」（Prefs.bluetoothSnoozeLidOnly，默认开）；关掉它就每次睡眠都关。都是接着外接显示器时不关。
//   ponytail: 开着盖子先睡着、之后才合上的，那一次没有睡前通知，不关（要每次都关就关掉「只在合上盖子时」）
// - 「醒来时重新打开蓝牙」（Prefs.bluetoothSnoozeReopen，默认开；关掉 = 醒来后蓝牙一直关着，等你自己开）。只打开**我们关掉的**：关掉前在偏好里记一笔（held，先记再关），醒来、插件启动（睡着时闪退 / 重启过）、插件移除时
//   看这一笔；用户本来就关着的蓝牙不碰。关机不管（原版关机也关：下次开机登录界面上蓝牙键盘就打不了字）。
// - 醒来打开后 5 秒还没开就再试一次，再 5 秒还没开，刘海岛说一声（原版 #42 #52：新系统上偶尔醒来不开）。
// - 醒来把睡前连着的设备连回来（2026-12-17 全局优化 C2，Bluesnooze 第二热的需求：有的耳机、键盘不自己连）：关之前记下连着的
//   设备的地址（Prefs.bluetoothSnoozeDevices，先记再关），蓝牙开起来后等 2 秒（键鼠多半自己就回来了），还没连上的用公开的
//   IOBluetoothDevice.openConnection（异步那个，回调对象 ConnectWaiter）一个个连，每个最多等 10 秒，**连不上的不再试第二轮**。
//   做法看的 blueutil（MIT）的 connect，只是调同一个公开接口，一行代码没拷。地址只在偏好里待到连完，日志只记几个。
//   12-18 评审后：**不连音频设备**（设备大类 audio：耳机、音箱交给系统自己切；别的照连，低功耗的键鼠有的大类报 0，按外设才连会漏）——
//   合盖后在手机上用着的耳机，醒来不该被 Mac 主动抢回来（这个插件的初衷之一）。连到一半又合盖：记下的 = 已经连回的 + 还没
//   轮到的（pending）。回调对象在回调到来之前一直有人拿着（ConnectWaiter.alive；等不到回调的话 waiterLimit 后放手）。
// - 开关蓝牙用私有的 IOBluetoothPreferenceGet/SetControllerPowerState（Bluesnooze、blueutil 都用它；2026-11-16 在 27.0.1 上
//   查过还在），同锁屏的写法按名字找（dlopen / dlsym），找不到 = 这台系统上没有这个插件（isSupported）。台式机没有盖子，也没有。
// - 要「蓝牙」授权（macOS 26 起没写用途说明的 App 一调就被系统杀掉，Bluesnooze PR #61）：Info.plist 写了
//   NSBluetoothAlwaysUsageDescription；没授权时一个私有接口都不调，授权框用公开的 CBCentralManager 弹。
// ponytail: 睡前用的是 NSWorkspace 的通知，系统不等我们；实测关不及时再换 IOKit 的 IORegisterForSystemPower（能拖住休眠）

import AppKit
import CoreBluetooth
import IOBluetooth
import IOKit
import Synchronization

@MainActor final class BluetoothSnooze {
  /// 这台 Mac 能不能用：有盖子、私有接口在（启动时算一次；Feature.isAvailable 在别的线程也读）
  nonisolated static let isSupported = Machine.hasLid && Bluetooth.isAvailable

  /// 有没有「蓝牙」授权（只看、不弹框）
  static var isAuthorized: Bool { CBManager.authorization == .allowedAlways }

  /// 睡下去的那一刻该不该关（纯函数，单测锁住）
  nonisolated static func shouldTurnOff(
    lidOnly: Bool, lidClosed: Bool, externalDisplay: Bool, bluetoothOn: Bool
  ) -> Bool {
    bluetoothOn && !externalDisplay && (!lidOnly || lidClosed)
  }

  /// 睡下去的那一刻做什么（纯函数，单测）：什么都不做、只把还没连回的设备记下、记下并关掉
  enum SleepStep { case nothing, remember, turnOff }

  /// held：上次醒来叫它打开、还没看到开起来就又睡了（合盖马上又开、又合）——读到的「关着」不算数，照样再关一次；这一次不用关的
  /// （接着外接屏、盖子开着）那一笔留着，醒来接着等它开起来（对标排查 input-A3）
  nonisolated static func sleepStep(
    held: Bool, lidOnly: Bool, lidClosed: Bool, externalDisplay: Bool, bluetoothOn: Bool
  ) -> SleepStep {
    if shouldTurnOff(
      lidOnly: lidOnly, lidClosed: lidClosed, externalDisplay: externalDisplay,
      bluetoothOn: bluetoothOn || held)
    {
      return .turnOff
    }
    return held ? .remember : .nothing
  }

  /// 岛上说一声（AppDelegate 接刘海岛）
  var announce: (LocalizedStringResource) -> Void = { _ in }
  private var observers: [NSObjectProtocol] = []
  /// 醒来后的核对（5 秒后看开没开），再睡下去时取消
  private var check: Task<Void, Never>?
  /// 醒来正在连回、还没轮到（或正在连）的设备：连到一半又合盖时它们也要记下
  private var pending: [String] = []
  /// 只为弹授权框：系统在建它的时候问，问完之前得留着
  private var central: CBCentralManager?

  /// 插件添加时、启动时（AppDelegate.applyFeatures）
  func start() {
    guard observers.isEmpty else { return }
    let center = NSWorkspace.shared.notificationCenter
    observers = [
      center.addObserver(forName: NSWorkspace.willSleepNotification, object: nil, queue: .main) {
        [weak self] _ in MainActor.assumeIsolated { self?.willSleep() }
      },
      center.addObserver(forName: NSWorkspace.didWakeNotification, object: nil, queue: .main) {
        [weak self] _ in MainActor.assumeIsolated { self?.restore() }
      },
    ]
    restore()  // 上次关了还没打开（睡着时闪退、睡着时没电重启）
  }

  /// 插件移除时：不再听，我们关掉的先打开（开着「醒来时重新打开」时）
  func stop() {
    observers.forEach(NSWorkspace.shared.notificationCenter.removeObserver)
    observers = []
    restore()
  }

  /// 没问过时弹系统的蓝牙授权框（运行中添加插件时、设置页「去授权」）；问过了打开系统设置那一页
  func requestAccess() {
    if CBManager.authorization == .notDetermined {
      central = CBCentralManager(
        delegate: nil, queue: nil, options: [CBCentralManagerOptionShowPowerAlertKey: false])
    } else {
      Permissions.Kind.bluetooth.openSettings()
    }
  }

  private func willSleep() {
    check?.cancel()
    guard Self.isAuthorized, let isOn = Bluetooth.isOn else { return }
    let defaults = UserDefaults.standard
    let step = Self.sleepStep(
      held: defaults.bool(forKey: Prefs.bluetoothSnoozeHeld),
      lidOnly: defaults.bool(forKey: Prefs.bluetoothSnoozeLidOnly), lidClosed: Machine.lidClosed,
      externalDisplay: Machine.hasExternalDisplay, bluetoothOn: isOn)
    guard step != .nothing else { return }
    // 连着的外设也先记下（C2）：醒来逐个连回。醒来连到一半又合上的，还没轮到的也算上
    defaults.set(
      Self.toRemember(connected: Bluetooth.connectedPeripherals(), pending: pending),
      forKey: Prefs.bluetoothSnoozeDevices)
    pending = []
    guard step == .turnOff else { return }
    defaults.set(true, forKey: Prefs.bluetoothSnoozeHeld)  // 先记再关：关了没记上 = 醒来不开
    defaults.set(Date.now.timeIntervalSince1970, forKey: Prefs.bluetoothSnoozeOffAt)
    Log.bluetoothSnooze.info("睡前关蓝牙")
    Bluetooth.setOn(false)
  }

  private func restore() {
    let defaults = UserDefaults.standard
    guard defaults.bool(forKey: Prefs.bluetoothSnoozeHeld), Self.isAuthorized else { return }
    // 关了「醒来时重新打开」：这一笔清掉就完了，蓝牙一直关着等你自己开
    guard defaults.bool(forKey: Prefs.bluetoothSnoozeReopen) else {
      Self.settle()
      return Log.bluetoothSnooze.info("醒来：蓝牙留着关（没开「醒来时重新打开」）")
    }
    // 这一笔（held、记下的设备）看到蓝牙真开起来了才清（settle）：这之前又睡下去，willSleep 照它再关一次、设备也不丢
    let devices = defaults.stringArray(forKey: Prefs.bluetoothSnoozeDevices) ?? []
    pending = devices
    Log.bluetoothSnooze.info("醒来：打开蓝牙")
    defaults.set(Date.now.timeIntervalSince1970, forKey: Prefs.bluetoothSnoozeOnAt)
    check?.cancel()
    // 用户在这之前自己打开了：只把设备连回来
    guard Bluetooth.isOn == false else {
      Self.settle()
      check = Task { [weak self] in await self?.reconnect(devices) }
      return
    }
    Bluetooth.setOn(true)
    check = Task { [weak self] in
      for attempt in 0..<2 {
        // 每半秒看一次开没开，最多 5 秒；开了就连设备
        for _ in 0..<10 {
          try? await Task.sleep(for: .milliseconds(500))
          guard !Task.isCancelled else { return }
          if Bluetooth.isOn == true {
            Self.settle()
            await self?.reconnect(devices)
            return
          }
        }
        if attempt == 0 {
          Bluetooth.setOn(true)
        } else {
          // 说过了就交给用户：留着这一笔的话，用户后来自己关着蓝牙、睡一觉又被打开
          Self.settle()
          self?.pending = []
          self?.announce("蓝牙没能重新打开，请在控制中心里打开")
        }
      }
    }
  }

  /// 我们关掉的那一笔了结了：清掉它和记下的设备
  private static func settle() {
    UserDefaults.standard.removeObject(forKey: Prefs.bluetoothSnoozeHeld)
    UserDefaults.standard.removeObject(forKey: Prefs.bluetoothSnoozeDevices)
  }

  /// 睡前连着、现在还没连上的设备一个个连回去（C2）：先等 2 秒让会自己回来的回来；每个最多等 connectTimeout，连不上的不再试
  private func reconnect(_ saved: [String]) async {
    guard !saved.isEmpty else { return }
    try? await Task.sleep(for: .seconds(2))
    guard !Task.isCancelled else { return }
    // 这两秒里用户自己又关了蓝牙：不连了，也别留给下一次睡眠当成「还没连上的」
    guard Bluetooth.isOn == true else {
      pending = []
      return
    }
    let addresses = Self.toReconnect(
      saved: saved, connected: Set(Bluetooth.connectedPeripherals()))
    // 被取消（又睡下去了）时不碰它：willSleep 已经把还没轮到的记下了
    pending = addresses
    var failed = 0
    for address in addresses {
      guard !Task.isCancelled else { return }
      // 等前一个的时候它自己连上了：跳过
      if let device = IOBluetoothDevice(addressString: address), !device.isConnected(),
        await !Bluetooth.connect(device, timeout: Self.connectTimeout)
      {
        failed += 1
      }
      // 又睡下去了（willSleep 取消了这一轮、已经把 pending 记下）：别动它
      guard !Task.isCancelled else { return }
      if !pending.isEmpty { pending.removeFirst() }
    }
    pending = []
    Log.bluetoothSnooze.info("醒来：连回 \(addresses.count - failed) 个外设，\(failed) 个没连上")
  }

  /// 合盖时记下哪些（纯函数，单测）：此刻连着的，加上醒来还没轮到连回的，去重、照先后
  nonisolated static func toRemember(connected: [String], pending: [String]) -> [String] {
    var seen = Set<String>()
    return (connected + pending).filter { seen.insert($0).inserted }
  }

  /// 每个设备最多等多久（系统自己的寻呼超时约 5 秒，留一倍）
  static let connectTimeout = Duration.seconds(10)
  /// 最多连回几个（连着十几个蓝牙设备的少见：多了一个个等太久）
  nonisolated static let maxReconnects = 8

  /// 要连回去的（纯函数，单测）：睡前记下的、现在还没连着的，按记下的先后、去重，最多 maxReconnects 个
  nonisolated static func toReconnect(saved: [String], connected: Set<String>) -> [String] {
    var seen = Set<String>()
    return Array(
      saved.filter { !connected.contains($0) && seen.insert($0).inserted }.prefix(maxReconnects))
  }
}

/// 私有接口：同 SystemControl 的锁屏，按名字找，找不到就当这台系统用不了（mac-native §3 的 C 接口名单）
nonisolated enum Bluetooth {
  private typealias Getter = @convention(c) () -> Int32
  private typealias Setter = @convention(c) (Int32) -> Void

  /// 每次现找（同锁屏；dlopen 同一个库只是加一次引用计数），不存指针：C 指针不是 Sendable，静态存着过不了并发检查
  private static func symbol(_ name: String) -> UnsafeMutableRawPointer? {
    dlopen("/System/Library/Frameworks/IOBluetooth.framework/IOBluetooth", RTLD_LAZY)
      .flatMap { dlsym($0, name) }
  }

  static var isAvailable: Bool {
    symbol("IOBluetoothPreferenceGetControllerPowerState") != nil
      && symbol("IOBluetoothPreferenceSetControllerPowerState") != nil
  }

  /// 蓝牙开着没有；nil = 接口不在。要先有蓝牙授权才能调（没写用途说明会被系统杀掉）
  @MainActor static var isOn: Bool? {
    symbol("IOBluetoothPreferenceGetControllerPowerState").map {
      unsafeBitCast($0, to: Getter.self)() != 0
    }
  }

  @MainActor static func setOn(_ on: Bool) {
    guard let pointer = symbol("IOBluetoothPreferenceSetControllerPowerState") else { return }
    unsafeBitCast(pointer, to: Setter.self)(on ? 1 : 0)
  }

  /// 此刻连着的、配对过的、醒来要连回的设备的地址（公开的 IOBluetoothDevice；要先有蓝牙授权）。
  /// 耳机、音箱这类音频设备不算：交给系统自己切换
  @MainActor static func connectedPeripherals() -> [String] {
    (IOBluetoothDevice.pairedDevices() as? [IOBluetoothDevice] ?? [])
      .filter { $0.isConnected() && reconnects(major: $0.deviceClassMajor) }
      .compactMap(\.addressString)
  }

  /// 这个大类醒来要不要连回（纯函数，单测；蓝牙规范的大类编号：0x04 音频不连，别的连——0x05 外设是键盘、鼠标、触控板、手柄，
  /// 低功耗的键鼠有的报 0（未分类），只认 0x05 会把它们漏掉）
  static func reconnects(major: BluetoothDeviceClassMajor) -> Bool {
    major != BluetoothDeviceClassMajor(kBluetoothDeviceClassMajorAudio)
  }

  /// 连一个设备（C2）：异步的 openConnection，等它的回调或 timeout，连上了返回 true
  @MainActor static func connect(_ device: IOBluetoothDevice, timeout: Duration) async -> Bool {
    let (stream, continuation) = AsyncStream<IOReturn>.makeStream()
    let waiter = ConnectWaiter(continuation)
    // 回调对象系统不拿着：在回调来之前一直留着（我们这边等超时、被取消了，系统晚些照样会回调它）
    let id = ObjectIdentifier(waiter)
    ConnectWaiter.alive.withLock { $0[id] = waiter }
    guard device.openConnection(waiter) == kIOReturnSuccess else {
      ConnectWaiter.alive.withLock { $0[id] = nil }
      return false
    }
    // 一直等不到回调的兜底：过一阵放手（回调要么早来了、要么不会再来）
    Task {
      try? await Task.sleep(for: ConnectWaiter.waiterLimit)
      ConnectWaiter.alive.withLock { $0[id] = nil }
    }
    let timer = Task {
      try? await Task.sleep(for: timeout)
      continuation.yield(kIOReturnTimeout)
    }
    defer {
      timer.cancel()
      continuation.finish()
    }
    var connected = false
    for await status in stream {
      connected = status == kIOReturnSuccess
      break
    }
    return connected
  }
}

/// openConnection 的回调对象：系统在连接做完时调 connectionComplete(_:status:)，哪条线程没写，按后台算——
/// 类型 nonisolated、不存状态，只把结果 yield 出去（mac-native §3，同录屏的委托）。系统不持有它：在回调到来之前由 alive
/// 拿着（我们这边早就等超时、被取消了，回调晚到也不会落在放掉的对象上），回调到了自己拿掉，waiterLimit 是一直不回调时的兜底
nonisolated final class ConnectWaiter: NSObject, Sendable {
  static let alive = Mutex<[ObjectIdentifier: ConnectWaiter]>([:])
  /// 寻呼超时只有几秒，系统的回调最迟也就这么久；留得很宽
  static let waiterLimit = Duration.seconds(300)

  private let continuation: AsyncStream<IOReturn>.Continuation

  init(_ continuation: AsyncStream<IOReturn>.Continuation) {
    self.continuation = continuation
  }

  @objc func connectionComplete(_ device: IOBluetoothDevice, status: IOReturn) {
    continuation.yield(status)
    Self.alive.withLock { $0[ObjectIdentifier(self)] = nil }
  }
}

/// 这台 Mac 的盖子和显示器：公开的 IOKit / CoreGraphics，不要授权
nonisolated enum Machine {
  /// 有没有盖子（台式机的电源管理里没有这一项）
  static var hasLid: Bool { clamshell != nil }
  static var lidClosed: Bool { clamshell == true }

  private static var clamshell: Bool? {
    let root = IOServiceGetMatchingService(kIOMainPortDefault, IOServiceMatching("IOPMrootDomain"))
    guard root != 0 else { return nil }
    defer { IOObjectRelease(root) }
    let value = IORegistryEntryCreateCFProperty(
      root, "AppleClamshellState" as CFString, kCFAllocatorDefault, 0)
    return value?.takeRetainedValue() as? Bool
  }

  /// 接着外接显示器（含合盖模式下唯一亮着的那块）
  static var hasExternalDisplay: Bool {
    var ids = [CGDirectDisplayID](repeating: 0, count: 16)
    var count: UInt32 = 0
    guard CGGetOnlineDisplayList(16, &ids, &count) == .success else { return false }
    return ids.prefix(Int(count)).contains { CGDisplayIsBuiltin($0) == 0 }
  }
}
