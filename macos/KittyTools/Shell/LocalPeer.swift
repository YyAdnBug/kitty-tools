// 本机套接字的另一头是谁（issue #113，外部的提问）：地址、对面进程的审计令牌、按审计令牌核签名。App 和包里的命令行小工具
// （kittytools）编的是同一个文件（同 AskWire.swift），两头互相核对用的是同一段代码。
// 和 C 接口打交道的（套接字、Security）只在这里、AskSocket 和小工具里（mac-native §3）。

import Darwin
import Foundation
import Security

nonisolated enum LocalPeer {
  /// 套接字文件的地址；路径放不下（sun_path 只有 104 字节，含结尾的 0）是 nil
  static func address(_ path: String) -> sockaddr_un? {
    var address = sockaddr_un()
    address.sun_family = sa_family_t(AF_UNIX)
    let fits = withUnsafeMutableBytes(of: &address.sun_path) { buffer in
      path.withCString { strlcpy(buffer.baseAddress!, $0, buffer.count) < buffer.count }
    }
    return fits ? address : nil
  }

  /// 拿着地址调一次 bind / connect
  static func with(
    _ address: sockaddr_un, _ body: (UnsafePointer<sockaddr>, socklen_t) -> Int32
  ) -> Int32 {
    withUnsafePointer(to: address) {
      $0.withMemoryRebound(to: sockaddr.self, capacity: 1) {
        body($0, socklen_t(MemoryLayout<sockaddr_un>.size))
      }
    }
  }

  /// 对面那个进程的审计令牌：连上的那一刻由内核记下的，冒充不了、进程号被重用也认得出
  static func token(of socket: Int32) -> Data? {
    var token = audit_token_t()
    var size = socklen_t(MemoryLayout<audit_token_t>.size)
    guard getsockopt(socket, SOL_LOCAL, LOCAL_PEERTOKEN, &token, &size) == 0,
      size == MemoryLayout<audit_token_t>.size
    else { return nil }
    return withUnsafeBytes(of: token) { Data($0) }
  }

  /// 这个审计令牌对应的进程是本团队签名、id 是 identifier 的（同 Updater.requirement 的写法）
  static func signed(auditToken: Data, as identifier: String) -> Bool {
    var code: SecCode?
    guard
      SecCodeCopyGuestWithAttributes(
        nil, [kSecGuestAttributeAudit: auditToken] as CFDictionary, [], &code) == errSecSuccess,
      let code
    else { return false }
    var requirement: SecRequirement?
    let text =
      "identifier \"\(identifier)\" and anchor apple generic and certificate leaf[subject.OU] = \"HTX9F4KG39\""
    guard SecRequirementCreateWithString(text as CFString, [], &requirement) == errSecSuccess,
      let requirement
    else { return false }
    return SecCodeCheckValidity(code, [], requirement) == errSecSuccess
  }
}
