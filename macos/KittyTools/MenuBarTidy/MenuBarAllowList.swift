// 菜单栏收纳在 macOS 27 上的收起办法（PLAN §10「菜单栏收纳」D2 默认的那条）：系统给考试模式用的菜单栏白名单——私有框架
// MenuBarClientCore 的 MBAssessmentModeAssertion，用户 2026-12-10 拍板同意用（mac-native §3 登记）。开着时菜单栏上只剩放行的
// App 的图标，系统自己重排；撤掉、或者本进程退出（1.5 s 内，27.0.1 实测）全部回来——Kitty 崩了也不会把图标一直藏着。
// - 按名字取类和方法（dlopen + NSClassFromString + class_getMethodImplementation），取不到就 isAvailable = false：插件不出现。
// - 两个参数都要 NSArray（框架按下标取，给 NSSet 会抛异常——Hidden Bar 踩过）；系统图标的编号 0..<64 全放行：哪个编号是哪个图标
//   没量过，也不打算替用户藏系统自己的图标（时钟、控制中心本来就藏不掉）。
// - 27.0.1 实测：Apple Development 签的调用方能开（不用 Developer ID），约 0.05 s 生效；放行的 App 不在「应用程序」文件夹里照样被藏；
//   「正在播放」怎么放行都被藏。别家实测开着时专注模式、麦克风 / 摄像头的胶囊也藏，点时钟没反应（PLAN 同一节）。
// - 换一份名单：调用方先开新的、开成了再撤旧的（不闪，Ice PR #995 的做法），这里只管开和撤。
// - 完成回调在框架自己的队列上：只把成没成投回主线程，拿着的对象不进回调。整个类型 nonisolated：Feature.isAvailable 要读它；
//   开和撤只在主线程调（MenuBarTidy）。
// - **完成回调那个 block 参数一定要写 @escaping**（2026-12-11 0.11.0 测试包闪退）：函数类型里的函数参数默认是不逃逸的，Swift 就按
//   「不逃逸」传 block 进去、调完核对它没被留下；框架要等自己的 XPC 会话连上才回话，会把 block 留着——运行时当场终止进程
//   （「closure argument passed as @noescape to Objective-C has escaped」）。存下来的状态是收着的话，每次启动都按它再开一次、再崩。
//   单测 MenuBarAllowListTests 拿一个留着回调、过后才调的假实现走同一个调用。

import Foundation
import ObjectiveC

nonisolated enum MenuBarAllowList {
  private static let frameworkPath =
    "/System/Library/PrivateFrameworks/MenuBarClientCore.framework/MenuBarClientCore"
  private static let initSelector = NSSelectorFromString(
    "initWithAllowedSystemItems:allowedBundleIdentifiers:")
  private static let activateSelector = NSSelectorFromString(
    "activateWithConfiguration:completionHandler:")
  private static let invalidateSelector = NSSelectorFromString("invalidate")
  /// 系统图标的编号全放行（Hidden Bar 实测 27.0 上 0–63 够了，认不得的编号框架自己忽略）
  private static var systemItems: NSArray { (0..<64).map { NSNumber(value: $0) } as NSArray }

  private typealias Init =
    @convention(c) (UnsafeMutableRawPointer, Selector, NSArray, NSArray) -> UnsafeMutableRawPointer?
  private typealias Activate =
    @convention(c) (
      AnyObject, Selector, AnyObject, @escaping @convention(block) @Sendable (NSError?) -> Void
    ) -> Void
  private typealias Invalidate = @convention(c) (AnyObject, Selector) -> Void

  private static let classes: (configuration: NSObject.Type, assertion: NSObject.Type)? = {
    guard #available(macOS 27, *), dlopen(frameworkPath, RTLD_NOW | RTLD_LOCAL) != nil,
      let configuration = NSClassFromString("MBAssessmentModeConfiguration") as? NSObject.Type,
      let assertion = NSClassFromString("MBAssessmentModeAssertion") as? NSObject.Type,
      class_getInstanceMethod(configuration, initSelector) != nil,
      class_getInstanceMethod(assertion, activateSelector) != nil,
      class_getInstanceMethod(assertion, invalidateSelector) != nil
    else { return nil }
    return (configuration, assertion)
  }()

  /// 这台系统上有这套接口（27 起、名字都还在）
  static var isAvailable: Bool { classes != nil }

  /// 开一份白名单：只放行这些 App（和全部系统图标编号）。马上交回拿着的对象（撤的时候交回来；放掉它不会撤）；
  /// done 在主线程报成没成：nil = 成了，否则是系统报的错（Log.reason，「域 编号」，日志里认得出 27.4 的 VisibilityRestrictionError）——
  /// 没成的那个对象调用方扔掉就行
  static func activate(
    allowing bundles: [String], done: @escaping @MainActor @Sendable (String?) -> Void
  )
    -> NSObject?
  {
    guard let classes,
      let allocated = (classes.configuration as AnyObject).perform(NSSelectorFromString("alloc"))
    else { return nil }
    // alloc 交出来的是 +1、init 会把它吃掉再交回 +1：用裸指针传，免得 Swift 多放一次
    let initialize = unsafeBitCast(
      class_getMethodImplementation(classes.configuration, initSelector), to: Init.self)
    guard
      let raw = initialize(allocated.toOpaque(), initSelector, systemItems, bundles as NSArray)
    else { return nil }
    let configuration = Unmanaged<AnyObject>.fromOpaque(raw).takeRetainedValue()
    let assertion = classes.assertion.init()
    send(
      assertion, implementation: class_getMethodImplementation(classes.assertion, activateSelector),
      configuration: configuration
    ) { error in
      let failure = error.map(Log.reason)
      Task { @MainActor in done(failure) }
    }
    return assertion
  }

  /// 照 Activate 的样子调 activateWithConfiguration:completionHandler:（implementation 是那个方法的实现；单测传自己的）
  static func send(
    _ assertion: AnyObject, implementation: IMP?, configuration: AnyObject,
    completion: @escaping @Sendable (NSError?) -> Void
  ) {
    let activate = unsafeBitCast(implementation, to: Activate.self)
    activate(assertion, activateSelector, configuration, completion)
  }

  /// 撤掉一份（撤了的再撤一次没事）
  static func invalidate(_ assertion: NSObject) {
    guard let classes else { return }
    let invalidate = unsafeBitCast(
      class_getMethodImplementation(classes.assertion, invalidateSelector), to: Invalidate.self)
    invalidate(assertion, invalidateSelector)
  }
}
