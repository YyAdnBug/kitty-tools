// 跑系统自带的命令行工具：在进程外、不占主线程，等它结束拿退出码（和输出）。应用内更新的 ditto / codesign、
// 启动器系统命令的 pmset / osascript、kill 列进程的 ps / lsof、读浏览器浏览历史（和 Firefox 书签）的 sqlite3 都走这里
// （mac-native §3：进程外 + continuation）。剪贴板后台识字起的子进程（本 App 自己带 --ocr，OCR.recognizeTextInHelper）也走这里。
// 启动器的脚本命令（ScriptRunner）也走这里：多了工作目录、任务取消时停掉子进程、只读输出的前一截（写得比上限的 4 倍还多就停掉，
// 不让 `yes` 这种把临时目录写满）。停掉是先 SIGTERM、1 秒后还在就 SIGKILL（交互模式的 zsh 不理 SIGTERM，评审实测）。
// 全文输出的脚本边跑边看（脚本命令第三轮 A1）：给了 live 就把错误输出并进标准输出（同终端），每 0.25 秒交一次写到现在的。
// 访达右键的压缩、解压、复制要进度条：watch 在跑着的时候每 0.25 秒给一次子进程的进程号和标准错误里新写完的几行
// （同样是看临时文件，不接管道；和 live 不一起用——live 把两路并成一个文件了）。
// 标准输入一般接空设备：等输入的脚本读到的是文件结尾，不会一直挂着；给了 input 时接一根管子、写完就关（访达右键做带密码的 DMG、
// 挂带密码的映像：hdiutil -stdinpass 从这里读密码，不放在命令行上，2026-11-25 格式扩充第 3 批）。
// 一直跑着的那种（lines，2026-11-17：专注模式读系统日志的 log stream）：不等它结束，标准输出按行交出来。

import Foundation
import Synchronization

enum Subprocess {
  struct Result {
    var status: Int32
    var output = ""
    var error = ""
    /// 被信号结束的（超时、取消时的 SIGTERM，或者脚本自己被杀）：status 是信号编号
    var signaled = false
    /// 输出写超了（outputLimit 的 4 倍）被停掉的
    var overflowed = false
  }

  /// 正在跑的那个进程：取消处理在别的线程上调，只能经主线程拿它（主线程隔离的类是 Sendable）
  private final class Running {
    var process: Process?
    var overflowed = false
  }

  /// 停掉：先 SIGTERM，1 秒后还在就 SIGKILL
  private static func stop(_ process: Process) {
    guard process.isRunning else { return }
    signal(process, SIGTERM)
    Task {
      try? await Task.sleep(for: .seconds(1))
      if process.isRunning { signal(process, SIGKILL) }
    }
  }

  /// 连它起的命令一起：Process 起的子进程自成一组（2026-12-31 实测，组号就是它的进程号）。只停它自己的话，脚本里正跑着的
  /// python3 -m http.server 会留下来占着端口。不是自成一组的只停它自己——组里可能有本 App
  private static func signal(_ process: Process, _ number: Int32) {
    let pid = process.processIdentifier
    kill(getpgid(pid) == pid ? -pid : pid, number)
  }

  /// 退出 App 时要停掉的（stopsOnQuit）
  private static var stopping: [ObjectIdentifier: Process] = [:]

  /// 退出 App：还在跑的脚本停掉——没有上限的（timeout 0）不停就没有地方能停它了
  static func stopOnQuit() {
    for process in stopping.values where process.isRunning { signal(process, SIGTERM) }
  }

  /// captures = false 时输出直接丢掉。要的输出写进临时文件、结束后一次读完：管道缓冲只有 64 KB，
  /// 写满了子进程就卡住、等不到它结束（sqlite3 导出的浏览历史约 460 KB，ps 列几百个进程也可能超）。
  /// environment：不给就继承本进程的；timeout：到点还没结束就杀掉（SIGTERM，拿到的是非零状态；杀它的任务在主线程上，
  /// 主线程卡着时会晚到，只当兜底用）；
  /// quality：子进程的优先级（不急的活给 .utility）；directory：工作目录（不给就继承）；
  /// stopsOnCancel：调用它的任务被取消时停掉子进程（SIGTERM；脚本的「停止」、列表打字时撤掉上一次）——别的调用方
  /// 照旧跑完（应用内更新解包、验签那一两秒不能停）；stopsOnQuit：退出 App 时停掉它（脚本）；outputLimit：输出只读前这么多字节；
  /// live：边跑边拿输出（要和 captures、outputLimit 一起给）：错误输出并进标准输出，结果的 error 是空的；
  /// watch：跑着的时候每 0.25 秒叫一次，给子进程的进程号和标准错误里新写完的几行（要 captures、不给 live；半行留到下一次）；
  /// input：起来之后写进它的标准输入、写完就关（几个字节的密码这类，管子的缓冲放得下；不给就是空设备）
  static func run(
    _ tool: String, _ arguments: [String], captures: Bool = false,
    environment: [String: String]? = nil, timeout: Duration? = nil,
    quality: QualityOfService = .default, directory: URL? = nil, stopsOnCancel: Bool = false,
    stopsOnQuit: Bool = false, outputLimit: Int? = nil, live: ((String) -> Void)? = nil,
    watch: ((pid_t, String) -> Void)? = nil, input: Data? = nil
  ) async throws -> Result {
    let running = Running()
    return try await withTaskCancellationHandler {
      try await run(
        tool, arguments, captures: captures, environment: environment, timeout: timeout,
        quality: quality, directory: directory, outputLimit: outputLimit, live: live,
        running: running, stopsOnCancel: stopsOnCancel, stopsOnQuit: stopsOnQuit, watch: watch,
        input: input)
    } onCancel: {
      if stopsOnCancel { Task { @MainActor in running.process.map(stop) } }
    }
  }

  private static func run(
    _ tool: String, _ arguments: [String], captures: Bool, environment: [String: String]?,
    timeout: Duration?, quality: QualityOfService, directory: URL?, outputLimit: Int?,
    live: ((String) -> Void)?, running: Running, stopsOnCancel: Bool, stopsOnQuit: Bool,
    watch: ((pid_t, String) -> Void)?, input: Data?
  ) async throws -> Result {
    let process = Process()
    process.executableURL = URL(filePath: tool)
    process.arguments = arguments
    process.qualityOfService = quality
    let pipe = input.map { _ in Pipe() }
    process.standardInput = pipe ?? FileHandle.nullDevice
    if let environment { process.environment = environment }
    if let directory { process.currentDirectoryURL = directory }
    let watchdog = timeout.map { limit in
      Task {
        // 睡着的时候不走的钟：合上盖子再打开，还在跑的不会一醒就被当成超时停掉（对标排查 scripts-A5）
        try? await Task.sleep(for: limit, clock: .suspending)
        if !Task.isCancelled { stop(process) }
      }
    }
    defer { watchdog?.cancel() }
    // 边跑边看的只有一个文件：两路写进同一个句柄（共用写到哪儿），先后和终端里一样
    let files =
      captures ? (live == nil ? [temporaryFile(), temporaryFile()] : [temporaryFile()]) : []
    defer {
      for file in files { try? FileManager.default.removeItem(at: file) }
    }
    // 输出有上限的（脚本）：每 0.25 秒看一眼临时文件，写到上限的 4 倍就停掉；边跑边看的顺手把写到现在的交出去
    let sizeWatch = (captures ? outputLimit : nil).map { limit in
      Task {
        var shown = 0
        while !Task.isCancelled {
          try? await Task.sleep(for: .milliseconds(250))
          // 进程结束了（这个任务被撤掉）：临时文件可能已经删了，别再交一个空的出去（第 1 批评审）
          guard !Task.isCancelled else { return }
          let sizes = files.map {
            (try? FileManager.default.attributesOfItem(atPath: $0.path)[.size] as? Int) ?? 0
          }
          if sizes.contains(where: { $0 > limit * 4 }) {
            running.overflowed = true
            return stop(process)
          }
          // ponytail: 每次从头读（最多 outputLimit），1 MB 一秒读 4 遍（几毫秒）；真碰上慢了再只读新增的那段。错误输出并进来后
          // 和标准输出共用这 1 MB（写在错误输出里的进度条也算），真把结果挤出去了再分开读
          if let live, let size = sizes.first, size != shown, shown <= limit {
            shown = size
            live(decodedPrefix(of: files[0], limit: limit))
          }
        }
      }
    }
    defer { sizeWatch?.cancel() }
    // 进度：读标准错误新写的那一截，按整行交出去（多字节的字被切在半中间时留到下一次）
    let progressWatch = (captures && live == nil ? watch : nil).map { watch in
      Task {
        var offset: UInt64 = 0
        var partial = Data()
        while !Task.isCancelled {
          try? await Task.sleep(for: .milliseconds(250))
          guard process.isRunning else { continue }
          if let handle = try? FileHandle(forReadingFrom: files[1]) {
            try? handle.seek(toOffset: offset)
            if let data = try? handle.readToEnd() {
              offset += UInt64(data.count)
              partial.append(data)
            }
            try? handle.close()
          }
          var lines = ""
          if let end = partial.lastIndex(of: UInt8(ascii: "\n")) {
            lines = String(decoding: partial[...end], as: UTF8.self)
            partial.removeSubrange(...end)
          }
          watch(process.processIdentifier, lines)
        }
      }
    }
    defer { progressWatch?.cancel() }
    if captures {
      for file in files { FileManager.default.createFile(atPath: file.path, contents: nil) }
      process.standardOutput = try FileHandle(forWritingTo: files[0])
      process.standardError =
        live == nil ? try FileHandle(forWritingTo: files[1]) : process.standardOutput
    } else {
      process.standardOutput = FileHandle.nullDevice
      process.standardError = FileHandle.nullDevice
    }
    let (status, signaled): (Int32, Bool) = try await withCheckedThrowingContinuation {
      continuation in
      process.terminationHandler = {
        continuation.resume(
          returning: ($0.terminationStatus, $0.terminationReason == .uncaughtSignal))
      }
      do {
        try process.run()
        running.process = process
        if stopsOnQuit { stopping[ObjectIdentifier(process)] = process }
        if let input, let pipe {
          // 子进程已经退出、没人读了时，写管子默认会收到 SIGPIPE、把整个 App 带走：这一端关掉 SIGPIPE，写不进去只是个错误
          _ = fcntl(pipe.fileHandleForWriting.fileDescriptor, F_SETNOSIGPIPE, 1)
          try? pipe.fileHandleForWriting.write(contentsOf: input)
          try? pipe.fileHandleForWriting.close()
        }
        // 起之前就取消了：取消处理那时还拿不到进程
        if stopsOnCancel, Task.isCancelled { stop(process) }
      } catch {
        process.terminationHandler = nil
        continuation.resume(throwing: error)
      }
    }
    running.process = nil
    stopping[ObjectIdentifier(process)] = nil
    // 只关自己开的（nullDevice 是共用的，关了别处就写不进去了；边跑边看的两路是同一个，关一次）
    if captures {
      for handle in Set(
        [process.standardOutput, process.standardError].compactMap { $0 as? FileHandle })
      {
        try? handle.close()
      }
    }
    func read(_ index: Int) -> String {
      guard files.indices.contains(index) else { return "" }
      let data: Data?
      if let outputLimit {
        let handle = try? FileHandle(forReadingFrom: files[index])
        data = try? handle?.read(upToCount: outputLimit)
        try? handle?.close()
      } else {
        data = try? Data(contentsOf: files[index])
      }
      return data.map { String(decoding: $0, as: UTF8.self) } ?? ""
    }
    return Result(
      status: status, output: read(0), error: read(1), signaled: signaled,
      overflowed: running.overflowed)
  }

  /// 边跑边看：读前 limit 字节，末尾写到一半的那个字先不要（下一次读到完整的再显示，不闪一个「�」）
  private static func decodedPrefix(of file: URL, limit: Int) -> String {
    let handle = try? FileHandle(forReadingFrom: file)
    defer { try? handle?.close() }
    var data = (try? handle?.read(upToCount: limit)) ?? Data()
    // 从后往前找最后一个字的开头（不是 10xxxxxx 的字节），它要的字节数比剩下的多就是还没写完
    if let lead = data.indices.reversed().prefix(4).first(where: { data[$0] & 0xC0 != 0x80 }) {
      let byte = data[lead]
      let needed = byte >= 0xF0 ? 4 : byte >= 0xE0 ? 3 : byte >= 0xC0 ? 2 : 1
      if data.endIndex - lead < needed { data = data[..<lead] }
    }
    return String(decoding: data, as: UTF8.self)
  }

  private static func temporaryFile() -> URL {
    FileManager.default.temporaryDirectory.appending(path: "kitty-\(UUID().uuidString)")
  }

  /// 一直跑着、按行交出标准输出的子进程（SystemFocus 的 `log stream`）：流结束 = 子进程退出了、输出也读完了
  /// （最后没换行的半行照样交一行，再交退出码）；消费的任务被取消、流被丢掉时停掉子进程（SIGTERM）。stop：当场停掉
  /// （App 退出时用——那时候任务取消来不及走到 onTermination，子进程会留下来归 launchd，评审）。标准错误丢掉。
  /// 管道的读回调和退出回调都在系统的线程上、两者没有先后：这里只切行、yield 出去，状态只在一个 Mutex 里
  /// （mac-native §3，同录制的事件流）
  /// ponytail: 要等管道读到头才算结束——子进程留下后台的孙进程拿着标准输出时，要等孙进程也退出（log stream 没有）；
  /// 真用在那种命令上再加「退出后最多再等几秒」
  nonisolated static func lines(
    _ tool: String, _ arguments: [String], quality: QualityOfService = .utility
  ) -> (lines: AsyncStream<Line>, stop: @Sendable () -> Void) {
    let process = Process()
    process.executableURL = URL(filePath: tool)
    process.arguments = arguments
    process.qualityOfService = quality
    process.standardInput = FileHandle.nullDevice
    process.standardError = FileHandle.nullDevice
    let lines = AsyncStream<Line> { continuation in
      let pipe = Pipe()
      process.standardOutput = pipe
      // 还没换行的半行、管道读到头没有、退出码。退出的通知可能比管道里最后那几十 KB 先到（2026-11-20 全量单测负载高时
      // 少收过最后几行）：两样都齐了才收尾，后到的那个回调收
      let state = Mutex((pending: Data(), drained: false, status: Int32?.none))
      @Sendable func end(_ tail: Data, _ status: Int32) {
        if !tail.isEmpty { continuation.yield(.output(String(decoding: tail, as: UTF8.self))) }
        continuation.yield(.exited(status))
        continuation.finish()
      }
      pipe.fileHandleForReading.readabilityHandler = { handle in
        let data = handle.availableData
        if data.isEmpty { handle.readabilityHandler = nil }
        let (complete, ending) = state.withLock { state -> ([Data], (Data, Int32)?) in
          state.pending.append(data)
          var lines: [Data] = []
          while let newline = state.pending.firstIndex(of: 0x0A) {
            lines.append(state.pending[state.pending.startIndex..<newline])
            state.pending.removeSubrange(state.pending.startIndex...newline)
          }
          guard data.isEmpty else { return (lines, nil) }
          state.drained = true
          return (lines, state.status.map { (state.pending, $0) })
        }
        for line in complete { continuation.yield(.output(String(decoding: line, as: UTF8.self))) }
        if let (tail, status) = ending { end(tail, status) }
      }
      process.terminationHandler = { finished in
        let status = finished.terminationStatus
        let tail = state.withLock { state -> Data? in
          state.status = status
          return state.drained ? state.pending : nil
        }
        if let tail { end(tail, status) }
      }
      continuation.onTermination = { _ in
        if process.isRunning { process.terminate() }
      }
      do {
        try process.run()
      } catch {
        continuation.yield(.exited(-1))
        continuation.finish()
      }
    }
    return (lines, { if process.isRunning { process.terminate() } })
  }

  /// lines 交出来的：一行标准输出，或者子进程退出了（退出码；起不来是 -1）
  nonisolated enum Line: Sendable, Equatable {
    case output(String)
    case exited(Int32)
  }
}
