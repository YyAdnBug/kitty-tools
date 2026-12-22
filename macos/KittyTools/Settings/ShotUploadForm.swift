// 设置 › 截图 › 上传「设置…」的表单（2026-12-19 拍板 U1，ShotUpload）：填 S3 兼容存储或 WebDAV 的连接信息。骨架同同步的
// 「连接服务器…」（TransferForm：页头、输入框、「测试连接」和一行说明 / 结果，底栏「取消」「存储」）。
// Secret / 密码只进钥匙串：已经存过时框里留空 = 不改——WebDAV 换了服务器（主机、端口，https 降成 http）或用户名时不算，
// 要重新填（存着的密码不发给新主机；S3 的 Secret 只用来签名、不出网，换接入地址照样能用）。
// 「测试连接」往前缀 / 文件夹里写一个小文件再删掉（ShotUpload.test），网络在主线程外，表单收起就取消在跑的请求。
// 别的字段存进偏好（这台电脑自己的，不导出）：存之前规范化（地址去掉查询串），地址里带用户名密码的不收（偏好里不留明文密码）。

import SwiftUI

struct ShotUploadForm: View {
  let service: ShotUpload.Service
  /// 配置读写哪个偏好域（截图自检用临时的）
  var defaults: UserDefaults = .standard
  /// 截图自检直接给「钥匙串里有没有」，不碰钥匙串；nil = 打开时读一次
  private let knownSecret: Bool?
  /// 钥匙串里已经存了 Secret / 密码
  @State private var hasSecret: Bool
  /// 存着的 WebDAV 配置（密码属于它：换了服务器或用户名就不沿用）
  private let savedDAV: ShotUpload.DAV
  @State private var s3: ShotUpload.S3
  @State private var dav: ShotUpload.DAV
  @State private var secret = ""
  @State private var working = false
  @State private var task: Task<Void, Never>?
  @State private var outcome: SyncServerForm.Outcome?
  @Environment(\.dismiss) private var dismiss

  init(service: ShotUpload.Service, defaults: UserDefaults = .standard, hasSecret: Bool? = nil) {
    self.service = service
    self.defaults = defaults
    knownSecret = hasSecret
    _hasSecret = State(initialValue: hasSecret ?? false)
    savedDAV = ShotUpload.dav(defaults)
    _s3 = State(initialValue: ShotUpload.s3(defaults))
    _dav = State(initialValue: savedDAV)
  }

  var body: some View {
    TransferForm(
      symbol: service == .s3 ? "cloud.fill" : "server.rack", title: title, detail: detail,
      action: "存储", canAct: canSave && !working, act: save
    ) {
      Grid(alignment: .leadingFirstTextBaseline, horizontalSpacing: 10, verticalSpacing: 10) {
        switch service {
        case .s3: s3Rows
        case .webdav: davRows
        }
      }
      .labelsHidden()
      .textFieldStyle(.roundedBorder)
      .disabled(working)
      .onChange(of: [s3.endpoint, s3.region, s3.bucket, s3.accessKeyID, s3.prefix, s3.publicURL]) {
        outcome = nil
      }
      .onChange(of: [dav.address, dav.folder, dav.user, dav.publicURL, secret]) { outcome = nil }
      .onChange(of: s3.pathStyle) { outcome = nil }
      if service == .s3 {
        Toggle("用路径风格（主机/存储桶，MinIO 多半要勾）", isOn: $s3.pathStyle)
          .toggleStyle(.checkbox)
          .disabled(working)
      }
      HStack(spacing: 8) {
        Button("测试连接", action: test)
          .disabled(target == nil || working)
        if working { ProgressView().controlSize(.small) }
        Spacer(minLength: 0)
      }
      VStack(alignment: .leading, spacing: 4) {
        switch outcome {
        case .fine(let text):
          Label(text, systemImage: "checkmark.circle.fill")
            .foregroundStyle(Color(nsColor: .secondaryLabelColor))
        case .problem(let text):
          Text(text).foregroundStyle(Color(nsColor: .systemOrange))
        case nil:
          Text(note).foregroundStyle(.secondary)
        }
        if let addressProblem {
          Text(addressProblem).foregroundStyle(Color(nsColor: .systemOrange))
        }
        if insecure {
          Text("这个地址没加密（http），密钥签名和截图在网上都是明文的")
            .foregroundStyle(Color(nsColor: .systemOrange))
        }
      }
      .font(.subheadline)
      .fixedSize(horizontal: false, vertical: true)
    }
    // 钥匙串里有没有只在打开时读一次（body 重算不再读）
    .onAppear {
      if knownSecret == nil { hasSecret = Keychain.get(secretKey) != nil }
    }
    .onDisappear { task?.cancel() }
  }

  private var title: LocalizedStringResource {
    switch service {
    case .s3: "S3 兼容存储"
    case .webdav: "WebDAV"
    }
  }

  private var detail: LocalizedStringResource {
    switch service {
    case .s3: "AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、七牛、MinIO 都行。"
    case .webdav: "单独的一套账号和文件夹，和同步用的分开。"
    }
  }

  private var note: LocalizedStringResource {
    switch service {
    case .s3:
      "Secret 存在这台 Mac 的钥匙串里，不跟着导出和同步。填了公开访问地址（自定义域名、CDN，对着存储桶的根），链接就用它拼。"
    case .webdav:
      "密码存在这台 Mac 的钥匙串里。文件夹没有的话上传时新建；公开访问地址对着这个文件夹，不填时链接是 WebDAV 的地址，多半要登录才看得到。"
    }
  }

  /// 公开访问地址的占位：网址插进去（写在字面量里会被当成链接画成蓝字）
  private static var publicPrompt: Text { Text("可不填，如 \("https://img.example.com")") }

  /// Secret / 密码框的占位：存着的能接着用时说留空不改；WebDAV 换了服务器或用户名时说要重填
  private var secretPrompt: Text? {
    if secretReusable { return Text("已存，不改就留空") }
    return hasSecret ? Text("换了服务器或用户名，重新填") : nil
  }

  /// 钥匙串里存着的那个能不能接着用：WebDAV 要还是同一个服务器上的同一个账号（不把密码发给新主机）；S3 的 Secret 只签名、
  /// 不出网，换了接入地址照样用
  private var secretReusable: Bool {
    hasSecret && (service == .s3 || dav.sameAccount(as: savedDAV))
  }

  /// 地址填得不对：带用户名密码的不收（偏好里会留明文），公开访问地址不是 http(s)
  private var addressProblem: LocalizedStringResource? {
    let addresses = service == .s3 ? [s3.endpoint, s3.publicURL] : [dav.address, dav.publicURL]
    if addresses.contains(where: ShotUpload.hasCredentials) {
      return "地址里别带用户名和密码，填到下面的框里"
    }
    let publicURL = (service == .s3 ? s3.publicURL : dav.publicURL)
      .trimmingCharacters(in: .whitespacesAndNewlines)
    if !publicURL.isEmpty, ShotUpload.base(publicURL) == nil {
      return "公开访问地址要是 http 或 https 开头的网址"
    }
    return nil
  }

  @ViewBuilder private var s3Rows: some View {
    GridRow {
      Text("接入地址").gridColumnAlignment(.trailing)
      TextField(
        "接入地址", text: $s3.endpoint,
        prompt: Text(verbatim: "https://s3.us-east-1.amazonaws.com"))
    }
    GridRow {
      Text("区域")
      TextField("区域", text: $s3.region, prompt: Text("us-east-1，R2 填 auto"))
    }
    GridRow {
      Text("存储桶")
      TextField("存储桶", text: $s3.bucket)
    }
    GridRow {
      Text(verbatim: "Access Key ID")
      TextField(String("Access Key ID"), text: $s3.accessKeyID)
    }
    GridRow {
      Text(verbatim: "Secret")
      SecureField(String("Secret"), text: $secret, prompt: secretPrompt)
    }
    GridRow {
      Text("路径前缀")
      TextField("路径前缀", text: $s3.prefix, prompt: Text(verbatim: "screenshots"))
    }
    GridRow {
      Text("公开访问地址")
      TextField(
        "公开访问地址", text: $s3.publicURL, prompt: Self.publicPrompt)
    }
  }

  @ViewBuilder private var davRows: some View {
    GridRow {
      Text("服务器地址").gridColumnAlignment(.trailing)
      TextField(
        "服务器地址", text: $dav.address, prompt: Text(verbatim: "https://dav.example.com/dav/"))
    }
    GridRow {
      Text("文件夹")
      TextField("文件夹", text: $dav.folder, prompt: Text(verbatim: "Kitty Tools"))
    }
    GridRow {
      Text("用户名")
      TextField("用户名", text: $dav.user)
    }
    GridRow {
      Text("密码")
      SecureField("密码", text: $secret, prompt: secretPrompt)
    }
    GridRow {
      Text("公开访问地址")
      TextField(
        "公开访问地址", text: $dav.publicURL, prompt: Self.publicPrompt)
    }
  }

  private var secretKey: String {
    service == .s3 ? ShotUpload.s3SecretKey : ShotUpload.davPasswordKey
  }

  /// 填全了、地址没问题、有密钥（框里填了，或者钥匙串里那个能接着用）才能存
  private var canSave: Bool {
    let complete =
      switch service {
      case .s3: s3.isComplete
      case .webdav: dav.isComplete
      }
    return complete && addressProblem == nil && (!secret.isEmpty || secretReusable)
  }

  /// 照框里的样子拼成的一份（测试连接用，规范化过）：Secret 框空着时用钥匙串里那个（点「测试连接」时才读）
  private var target: ShotUpload.Target? {
    guard canSave else { return nil }
    switch service {
    case .s3: return .s3(s3.normalized, secret: secret)
    case .webdav: return .webdav(dav.normalized, password: secret)
    }
  }

  private var insecure: Bool {
    let address = service == .s3 ? s3.endpoint : dav.address
    return address.trimmingCharacters(in: .whitespaces).lowercased().hasPrefix("http://")
  }

  private func test() {
    guard var target else { return }
    if secret.isEmpty, let stored = Keychain.get(secretKey) {
      switch target {
      case .s3(let config, _): target = .s3(config, secret: stored)
      case .webdav(let config, _): target = .webdav(config, password: stored)
      }
    }
    working = true
    outcome = nil
    task = Task { [target] in
      do throws(ShotUpload.Failure) {
        _ = try await ShotUpload.test(target)
        outcome = .fine(String(localized: "连上了，能写进去"))
      } catch .cancelled {
      } catch {
        outcome = .problem(error.message)
      }
      working = false
    }
  }

  private func save() {
    switch service {
    case .s3: ShotUpload.store(s3.normalized, defaults)
    case .webdav: ShotUpload.store(dav.normalized, defaults)
    }
    if !secret.isEmpty { Keychain.set(secret, for: secretKey) }
    dismiss()
  }
}
