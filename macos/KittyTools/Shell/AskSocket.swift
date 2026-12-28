// 外部提问（issue #113，PLAN §10「外部的提问」）的通道，App 这一头：数据目录里的一个 Unix 套接字，总开关开着时才听
// （PublicLinks.defaultsChanged 起停）。连上来的先核签名：只收本团队签的、包里那个命令行小工具的 id，别的当场断开——谁都连得上
// 这个文件，挡人靠签名，不靠文件权限（权限照样收紧到只有本人）。一条连接一问一答：收一行 AskWire，回一行，关掉。
// 小工具断开（它被结束了、那边不等了）就收掉那一问；App 退出时连接跟着断，小工具按「没有选择」算。
//
// 全在主线程（同 OCRPreparationMarkerWatcher 的写法：读事件投在主队列）：一问只有几 KB，核一次签名 1–16 ms。
// 起小工具的是谁（来源）在这里认：小工具一直等着，沿它的父进程往上最近的那个 App 就是。
// 和 C 接口打交道的（套接字、sysctl、proc_pidpath）只在这个文件和 LocalPeer（mac-native §3）。

import Darwin
import Foundation
import OSLog

final class AskSocket {
  /// 同时最多连着几个（正显示的、排着的，加上刚连上还没说话的）
  private static let peerLimit = 8
  /// 连上以后多久不说话就断开
  private static let patience = Duration.seconds(5)

  private let path: String
  /// 按审计令牌核对连上来的是不是自家的小工具
  private let trusts: (Data) -> Bool
  /// 收到一问（已经查过 AskWire.problem）：内容、小工具的审计令牌、回话用的那一头
  private let receive: (AskWire, Data, AskPeer) -> Void
  private var listener: (fd: Int32, source: any DispatchSourceRead)?
  private var peers: [ObjectIdentifier: AskPeer] = [:]
  /// 建不成（路径太长、名字被别的东西占着）：关掉开关之前不再试——偏好每变一次都会叫 start
  private var hasFailed = false

  init(
    path: String, trusts: @escaping (Data) -> Bool,
    receive: @escaping (AskWire, Data, AskPeer) -> Void
  ) {
    self.path = path
    self.trusts = trusts
    self.receive = receive
  }

  isolated deinit { stop() }

  func start() {
    guard listener == nil, !hasFailed else { return }
    guard let address = LocalPeer.address(path) else {
      Log.links.warning("数据目录的路径太长，别的程序不能带按钮问")
      hasFailed = true
      return
    }
    // 上次没收尾留下的（崩溃、被强行结束）。只删套接字：别的东西占着就建不成、记一行
    var info = stat()
    if lstat(path, &info) == 0, info.st_mode & S_IFMT == S_IFSOCK { unlink(path) }
    let fd = socket(AF_UNIX, SOCK_STREAM, 0)
    guard fd >= 0, LocalPeer.with(address, { bind(fd, $0, $1) }) == 0, chmod(path, 0o600) == 0,
      listen(fd, 8) == 0, fcntl(fd, F_SETFL, O_NONBLOCK) == 0, fcntl(fd, F_SETFD, FD_CLOEXEC) == 0
    else {
      Log.links.error("提问的套接字没建成（\(errno)）")
      if fd >= 0 { close(fd) }
      hasFailed = true
      return
    }
    let source = DispatchSource.makeReadSource(fileDescriptor: fd, queue: .main)
    source.setEventHandler { [weak self] in MainActor.assumeIsolated { self?.accept() } }
    source.setCancelHandler { close(fd) }
    source.resume()
    listener = (fd, source)
  }

  /// 不听了：连着的都断开，套接字文件删掉（App 退出时不走这里：新开的那一份可能已经建好了自己的）
  func stop() {
    hasFailed = false
    guard let listener else { return }
    self.listener = nil
    listener.source.cancel()
    unlink(path)
    for peer in peers.values { peer.hangUp() }
  }

  private func accept() {
    while let listener {
      let fd = Darwin.accept(listener.fd, nil, nil)
      guard fd >= 0 else {
        if errno == EINTR || errno == ECONNABORTED { continue }
        // 描述符用完了这类：接着听的话这个事件会一直来，把主线程占满
        if errno != EAGAIN {
          Log.links.error("提问的套接字接不了新的（\(errno)），先不听了")
          stop()
        }
        return
      }
      guard peers.count < Self.peerLimit, let token = LocalPeer.token(of: fd), trusts(token) else {
        Log.links.warning("连上提问套接字的不是自家的小工具，或者连得太多，断开了")
        close(fd)
        continue
      }
      let peer = AskPeer(fd)
      let id = ObjectIdentifier(peer)
      peers[id] = peer
      peer.onClose = { [weak self] in self?.peers[id] = nil }
      peer.onMessage = { [weak self, weak peer] message in
        guard let self, let peer else { return }
        guard let wire = AskWire(message: message) else {
          Log.links.warning("提问拆不开，没理")
          peer.reply(.none(.unavailable))
          return
        }
        self.receive(wire, token, peer)
      }
      Task { [weak peer] in
        try? await Task.sleep(for: Self.patience)
        if peer?.hasSpoken == false { peer?.hangUp() }
      }
    }
  }

  // MARK: 是谁起的小工具

  /// 沿父进程往上最近的那个 App；找不到（父进程已经退出、定时任务、远程登录、tmux 里）、或者是 Kitty 自己起的脚本，算「命令行」
  nonisolated static func sender(above pid: pid_t) -> PublicLinks.Sender {
    let cli = PublicLinks.Sender(key: PublicLinks.cliKey, name: nil, app: nil, bundleID: nil)
    guard let app = app(above: pid, process: process), let sender = PublicLinks.sender(pid: app),
      sender.bundleID != Bundle.main.bundleIdentifier
    else { return cli }
    return sender
  }

  /// 往上找（纯函数，process 给出一个进程的父进程和可执行文件）：最近的一个 App 进程
  nonisolated static func app(
    above pid: pid_t, process: (pid_t) -> (parent: pid_t, path: String)?
  ) -> pid_t? {
    var current = process(pid)?.parent
    // 进程树没有环，封个顶防着读的时候进程号被重用
    for _ in 0..<64 {
      guard let id = current, id > 1, let found = process(id) else { return nil }
      if isApp(found.path) { return id }
      current = found.parent
    }
    return nil
  }

  /// 可执行文件是不是某个 .app 的主程序（纯函数）：直接在它的 Contents/MacOS 里。App 包里带的命令行工具（Xcode 里的 git）不算、
  /// 接着往上找；框架里的运行时（Python.framework 里的 Python.app）也不算——跑脚本的是谁要看是谁起的它
  nonisolated static func isApp(_ path: String) -> Bool {
    let parts = path.split(separator: "/")
    return parts.count >= 4 && parts[parts.count - 2] == "MacOS"
      && parts[parts.count - 3] == "Contents"
      && parts[parts.count - 4].lowercased().hasSuffix(".app")
      && !parts.contains { $0.hasSuffix(".framework") }
  }

  /// 一个进程的父进程和可执行文件；没有这个进程是 nil，读不到路径的（别的用户的）路径是空的
  nonisolated private static func process(_ pid: pid_t) -> (parent: pid_t, path: String)? {
    var info = kinfo_proc()
    var size = MemoryLayout<kinfo_proc>.stride
    var mib: [Int32] = [CTL_KERN, KERN_PROC, KERN_PROC_PID, pid]
    guard sysctl(&mib, u_int(mib.count), &info, &size, nil, 0) == 0, size > 0 else { return nil }
    var path = [UInt8](repeating: 0, count: Int(MAXPATHLEN) * 4)
    let length = proc_pidpath(pid, &path, UInt32(path.count))
    return (info.kp_eproc.e_ppid, String(decoding: path.prefix(Int(max(length, 0))), as: UTF8.self))
  }
}

/// 连上来的一个小工具：收一行，回一行，关掉
final class AskPeer {
  /// 收到完整的一行（不带换行）；只有第一行，后面再来的丢掉
  var onMessage: ((Data) -> Void)?
  /// 那一头断开了（不是这边关的）
  var onGone: (() -> Void)?
  /// 关掉了（不管哪边关的），只有一次
  var onClose: (() -> Void)?
  private(set) var hasSpoken = false
  private var link: (fd: Int32, source: any DispatchSourceRead)?
  private var buffer = Data()

  init(_ fd: Int32) {
    var on: Int32 = 1
    setsockopt(fd, SOL_SOCKET, SO_NOSIGPIPE, &on, socklen_t(MemoryLayout<Int32>.size))
    _ = fcntl(fd, F_SETFL, O_NONBLOCK)
    _ = fcntl(fd, F_SETFD, FD_CLOEXEC)
    let source = DispatchSource.makeReadSource(fileDescriptor: fd, queue: .main)
    link = (fd, source)
    source.setEventHandler { [weak self] in MainActor.assumeIsolated { self?.read() } }
    source.setCancelHandler { close(fd) }
    source.resume()
  }

  isolated deinit { link?.source.cancel() }

  /// 那一头这会儿还连着没有：断开的事件可能还在主队列里排着，点下去的那一刻当场再问一次
  var isAlive: Bool {
    guard let link else { return false }
    var byte: UInt8 = 0
    let count = recv(link.fd, &byte, 1, MSG_PEEK | MSG_DONTWAIT)
    return count > 0 || (count < 0 && (errno == EAGAIN || errno == EINTR))
  }

  /// 回一行、关掉；整行都交出去了才是 true。关掉以后再调是 false：只交一次
  @discardableResult func reply(_ answer: AskWire.Answer) -> Bool {
    guard let link else { return false }
    let line = Array((answer.line + "\n").utf8)
    let sent = send(link.fd, line, line.count, 0) == line.count
    hangUp()
    return sent
  }

  func hangUp() {
    guard let link else { return }
    self.link = nil
    link.source.cancel()
    onMessage = nil
    onGone = nil
    onClose?()
    onClose = nil
  }

  private func read() {
    guard let link else { return }
    var bytes = [UInt8](repeating: 0, count: 4096)
    let count = recv(link.fd, &bytes, bytes.count, 0)
    guard count > 0 else {
      if count < 0, errno == EAGAIN || errno == EINTR { return }
      let gone = onGone
      hangUp()
      gone?()
      return
    }
    guard !hasSpoken else { return }
    buffer.append(contentsOf: bytes.prefix(count))
    if let end = buffer.firstIndex(of: UInt8(ascii: "\n")) {
      hasSpoken = true
      let message = Data(buffer[..<end])
      buffer = Data()
      onMessage?(message)
    } else if buffer.count >= AskWire.maxMessage {
      hangUp()
    }
  }
}
