// 设置 › 翻译 › 某个自建 AI 服务 里「附加请求参数」那一组（2026-12-28，规则在 Translate/Providers/ExtraBody）：一句说明 + ⓘ、
// 整行宽的多行等宽框、框下的红字。边写边查：写对了当场存；写错的不存（沿用上一次写对的），停手 0.6 秒或离开输入框才出红字——
// 写到一半的 JSON 总是错的，每个字都跳红字没法写。
// 用 SourceTextView 不用 TextField：TextField 里按回车是全选，写不了多行。

import SwiftUI

struct ExtraBodySection: View {
  /// 存着的那一段（写对了的）
  @Binding var stored: String?
  @State private var draft: String
  @State private var problem: ExtraBody.Problem?

  /// draft：截图自检摆出写错了的样子，平时不给
  init(stored: Binding<String?>, draft: String? = nil) {
    _stored = stored
    _draft = State(initialValue: draft ?? stored.wrappedValue ?? "")
    _problem = State(initialValue: draft.flatMap(Self.problem))
  }

  var body: some View {
    Section {
      VStack(alignment: .leading, spacing: 6) {
        HStack(alignment: .top, spacing: 8) {
          Text("一个 JSON 对象，逐项加进请求里；和程序自己带的参数同名时用你写的")
            .font(.subheadline).foregroundStyle(.secondary)
          Spacer(minLength: 8)
          InfoButton(
            "比如调温度、限制输出长度、开关思考，字段名照服务商的文档写。写了思考相关的参数，就不再自动关思考；写了 max_tokens，就不用程序的上限。model、messages、stream、system 由程序填，不能写。只加进请求的内容，不改请求头。",
            about: "附加请求参数")
        }
        SourceTextView(
          text: $draft, submitsOnEnter: false, fontSize: 12, isMonospaced: true,
          isDialogField: true, focusRequest: 0,
          onFocusChange: { if !$0 { problem = Self.problem(draft) } }
        )
        .frame(height: 84)
        .background(alignment: .topLeading) {
          if draft.isEmpty {
            Text(verbatim: #"{"temperature": 0.3}"#)
              .font(.system(size: 12).monospaced()).foregroundStyle(.tertiary)
              .padding(EdgeInsets(top: 6, leading: 7, bottom: 0, trailing: 0))
              .accessibilityHidden(true)
          }
        }
        .background(
          Color(nsColor: .textBackgroundColor),
          in: .rect(cornerRadius: Style.Radius.control, style: .continuous)
        )
        .overlay {
          RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
            .strokeBorder(Color(nsColor: .separatorColor))
        }
        .accessibilityLabel("附加请求参数")
        if let problem {
          Text(
            stored == nil
              ? "\(problem.message)改好之前不带附加参数。" : "\(problem.message)改好之前沿用上一次写对的。"
          )
          .font(.caption).foregroundStyle(Color(nsColor: .systemRed))
          .fixedSize(horizontal: false, vertical: true)
        }
      }
      .revealsInfo()
    } header: {
      Text("附加请求参数")
    } footer: {
      SectionFootnote(
        "翻译浮窗、划词翻译并替换、截图翻译和「测试连接」都带上，只留在这台 Mac、不跟着同步。内容明文存在设置和导出的文件里，别把密钥写在这里。")
    }
    .onChange(of: draft) {
      guard Self.problem(draft) == nil else { return }
      problem = nil
      let written = ExtraBody.cleaned(draft)
      if written != stored { stored = written }
    }
    // 别处换掉了（导入设置）：框里跟上；正写着、写错了没存的时候 stored 不变，不会来
    .onChange(of: stored) {
      if ExtraBody.cleaned(draft) != stored { draft = stored ?? "" }
    }
    .task(id: draft) {
      guard Self.problem(draft) != nil else { return }
      try? await Task.sleep(for: .seconds(0.6))
      if !Task.isCancelled { problem = Self.problem(draft) }
    }
  }

  private static func problem(_ text: String) -> ExtraBody.Problem? {
    do throws(ExtraBody.Problem) {
      _ = try ExtraBody.read(text)
      return nil
    } catch {
      return error
    }
  }
}
