// 设置 › 通用 › 其他 App 发来的提示（issue #78，拍板第 11 项；放在「提示」那一组下面，因为岛上的提示不要刘海岛插件）：
// 总开关、来源名单（允许 / 不允许，右键移除 = 下次发来时再问）、网址怎么写和一条能拷贝的例子。
// 开关和名单是这台 Mac 自己的（Prefs.externalNotices / externalSources，不注册默认值：不导出、不同步，也不归「恢复默认」管）。
// 以后 #59 的 run/<动作> 也进这一页。收到网址以后的事在 Shell/PublicLinks.swift。

import SwiftUI

struct ExternalNoticesPage: View {
  @AppStorage(Prefs.externalNotices) private var isOn = false
  @AppStorage(Prefs.externalSources) private var sourcesData: Data?

  /// 推进行行尾、页头那一句：关 / 开 / 允许了几个
  static func value(isOn: Bool, sourcesData: Data?) -> LocalizedStringResource {
    guard isOn else { return "关" }
    let allowed = PublicLinks.decode(sourcesData).filter(\.allowed).count
    if allowed == 0 { return "开" }
    return "允许了 \(allowed) 个"
  }

  /// 页上那条能拷贝的例子（网址方案跟着 Debug / Release 走）
  static var example: String {
    "open -g \"\(PublicLinks.scheme)://notify?title=Build%20done&body=12%20s&level=success\""
  }

  var body: some View {
    let sources = PublicLinks.decode(sourcesData)
    SubpageForm(subpage: .generalExternal, status: Self.value(isOn: isOn, sourcesData: sourcesData))
    {
      Section {
        SettingRow(
          title: "接收其他 App 发来的提示",
          subtitle: "脚本、AI 工具跑完、出错、等你确认时，能把提示推到屏幕顶上",
          info: "每个 App 第一次发来时先问你；浏览器打开的不接收；专注模式开着时只记下、不弹出。"
        ) {
          Toggle("接收其他 App 发来的提示", isOn: $isOn)
            .toggleStyle(.switch)
        }
        .settingsAnchor(.generalExternalNotices)
      }
      Section {
        if sources.isEmpty {
          Text("还没有程序发来过提示")
            .foregroundStyle(.secondary)
        } else {
          ForEach(sources) { row($0) }
        }
      } header: {
        Text(
          LocalizedStringResource("external.sources", defaultValue: "来源", comment: "发提示的那些 App 的列表")
        )
      } footer: {
        if !sources.isEmpty { SectionFootnote("关掉的不再显示；右键移除，下次发来时再问。") }
      }
      Section {
        LabeledContent {
          Button("拷贝") { Paster.write(string: Self.example, record: true) }
        } label: {
          Text(verbatim: Self.example)
            .font(.system(.callout, design: .monospaced))
            .textSelection(.enabled)
          Text(
            "title 必填；可选 body、level（info / success / warning / error）、duration（2–30 秒）、openUrl（点一下打开的网页）、bundleId（点一下切到的 App）"
          )
        }
      } header: {
        Text("怎么发")
          .settingsAnchor(.generalExternalFormat)
      }
    }
  }

  private func row(_ source: PublicLinks.Source) -> some View {
    Toggle(
      isOn: Binding(
        get: { source.allowed },
        set: { allowed in
          var sources = PublicLinks.decode(sourcesData)
          guard let index = sources.firstIndex(where: { $0.key == source.key }) else { return }
          sources[index].allowed = allowed
          sourcesData = PublicLinks.encode(sources)
        })
    ) {
      HStack(spacing: 8) {
        Group {
          if let path = source.path {
            Image(nsImage: NSWorkspace.shared.icon(forFile: path))
              .resizable()
          } else {
            Image(systemName: "apple.terminal.fill")
              .foregroundStyle(.secondary)
          }
        }
        .frame(width: 20, height: 20)
        .accessibilityHidden(true)
        VStack(alignment: .leading, spacing: 1) {
          if let name = source.name { Text(verbatim: name) } else { Text("命令行") }
          Text("上次：\(source.lastSeen, format: .relative(presentation: .named))")
            .font(.subheadline)
            .foregroundStyle(.secondary)
          // 没有认得出的团队签名的（名字、图标谁都能起）：把它在哪也写出来
          if source.isUnsigned, let path = source.path {
            Text(verbatim: (path as NSString).abbreviatingWithTildeInPath)
              .font(.caption)
              .foregroundStyle(.tertiary)
              .lineLimit(1)
              .truncationMode(.middle)
          }
        }
      }
    }
    .toggleStyle(.switch)
    .contextMenu {
      Button("移除") {
        sourcesData = PublicLinks.encode(
          PublicLinks.decode(sourcesData).filter { $0.key != source.key })
      }
    }
  }
}
