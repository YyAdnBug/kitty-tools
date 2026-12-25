// 文字稿存在哪（插件「转文字」，拍板 T7）：录音 / 视频旁边一个同名 .md（访达里看得见、别的 App 能打开、启动器能搜到；
// 再点「转文字」直接打开上次的）。那个文件夹写不进（只读的盘、没下载完的云盘、没权限）就存进数据目录的 transcripts/，
// 文件名带原路径的哈希、不和同名文件撞。读写在主线程外（mac-native §3 @concurrent 第 5 类：文件可能在卡住的网络盘上），
// 只收发 URL 和字符串。路径怎么算是纯函数，配单测 TranscriptTests。

import CryptoKit
import Foundation

nonisolated enum TranscriptFiles {
  /// 录音旁边的那份：同一个文件夹、同名、扩展名换成 .md
  static func sidecar(for media: URL) -> URL {
    media.deletingPathExtension().appendingPathExtension("md")
  }

  /// 写不进旁边时存的地方：<数据目录>/transcripts/<文件名>-<原路径哈希前 8 位>.md
  static func fallback(for media: URL, in directory: URL) -> URL {
    let digest = SHA256.hash(data: Data(media.standardizedFileURL.path.utf8))
    let tag = digest.prefix(4).map { String(format: "%02x", $0) }.joined()
    return directory.appending(path: "transcripts", directoryHint: .isDirectory)
      .appending(path: "\(media.deletingPathExtension().lastPathComponent)-\(tag).md")
  }

  /// 已经转过的那份（旁边的、数据目录里的，都有时取改得更晚的——旁边那份动不了时新的存在数据目录里，一样晚取旁边的）：
  /// 读得出来、是 Kitty 为这个文件写的才算
  @concurrent static func existing(for media: URL, dataDirectory: URL) async -> (URL, Transcript)? {
    let found = [sidecar(for: media), fallback(for: media, in: dataDirectory)].compactMap { url in
      ours(at: url, for: media).map { (url, $0) }
    }
    guard found.count > 1 else { return found.first }
    let dates = [await modified(found[0].0), await modified(found[1].0)].map { $0 ?? .distantPast }
    return dates[1] > dates[0] ? found[1] : found[0]
  }

  /// 这个位置上是不是 Kitty 为这个文件写的文字稿（标记里的文件名对得上；没记文件名的老格式也算）
  private static func ours(at url: URL, for media: URL) -> Transcript? {
    guard let text = try? String(contentsOf: url, encoding: .utf8),
      let transcript = Transcript(markdown: text),
      transcript.media.isEmpty || transcript.media == media.lastPathComponent
    else { return nil }
    return transcript
  }

  /// 写到旁边，写不进就写到数据目录；返回实际写到的地方。replacing：上次写的那份（重新转、加了总结时原地覆盖）；
  /// 用户把第一行的标记删了、另存成别的编码了，就认不出是自己的，同样不覆盖。avoiding：这一处不碰（setAside 没移走的）。
  /// 录音 / 视频已经不在了（移到废纸篓、删了）不写：不在空了的地方留一份没有主人的 .md
  @concurrent static func write(
    _ markdown: String, for media: URL, dataDirectory: URL, replacing: URL? = nil,
    avoiding: URL? = nil
  )
    async throws -> URL
  {
    guard FileManager.default.fileExists(atPath: media.path) else {
      throw CocoaError(.fileNoSuchFile)
    }
    let data = Data(markdown.utf8)
    var targets = [sidecar(for: media), fallback(for: media, in: dataDirectory)]
    if let replacing, let i = targets.firstIndex(of: replacing) { targets.swapAt(0, i) }
    var lastError: Error?
    for url in targets {
      // 那里已经有别的文件（用户自己的同名笔记，或者 a.mp4 的文字稿占着 a.m4a 的位置）：不覆盖，换下一个地方
      if url == avoiding
        || (FileManager.default.fileExists(atPath: url.path) && ours(at: url, for: media) == nil)
      {
        continue
      }
      do {
        try FileManager.default.createDirectory(
          at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try data.write(to: url, options: .atomic)
        return url
      } catch {
        lastError = error
      }
    }
    throw lastError ?? CocoaError(.fileWriteUnknown)
  }

  /// 文件的修改时间（不在了是 nil）
  @concurrent static func modified(_ url: URL) async -> Date? {
    (try? FileManager.default.attributesOfItem(atPath: url.path))?[.modificationDate] as? Date
  }

  /// 那份 .md 在上次读写之后又被别处存过（纯函数，配单测）。差不到两秒的不算：有的盘（exFAT、网络盘）记的时刻是取整的
  static func editedElsewhere(modified: Date?, known: Date?) -> Bool {
    guard let modified else { return false }  // 不在了
    guard let known else { return true }
    return abs(modified.timeIntervalSince(known)) >= 2
  }

  /// 大模型跑着的几分钟里（或者重新转之前）那份又在别处存过：不盖它，移到废纸篓。返回移走没有——
  /// 移不走（网络盘没有废纸篓）是 false，那里不能写；认不出是自己的是 nil：不用移，write 本来就不碰它
  @concurrent static func setAside(_ url: URL, for media: URL) async -> Bool? {
    guard ours(at: url, for: media) != nil else { return nil }
    return (try? FileManager.default.trashItem(at: url, resultingItemURL: nil)) != nil
  }

  /// 重新读那一份（别处改过时）：还是 Kitty 为这个文件写的文字稿才算
  @concurrent static func reload(_ url: URL, for media: URL) async -> Transcript? {
    ours(at: url, for: media)
  }

  /// 录音 / 录屏移到废纸篓时：旁边那份是 Kitty 为它写的文字稿就一起移走（用户自己的同名笔记不动）
  @concurrent static func trashSidecar(for media: URL) async {
    let url = sidecar(for: media)
    guard ours(at: url, for: media) != nil else { return }
    try? FileManager.default.trashItem(at: url, resultingItemURL: nil)
  }

  /// 导出（文字、字幕）：用户在存储面板里选的地方
  @concurrent static func export(_ text: String, to url: URL) async throws {
    try Data(text.utf8).write(to: url, options: .atomic)
  }
}
