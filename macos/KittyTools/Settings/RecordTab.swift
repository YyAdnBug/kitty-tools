// 设置 › 录制（2026-10-03 用户要求从「截图」页拆出来，对标 CleanShot 的设置也是单独一页）：保存到（SaveDirectoryRow，
// 和截图页「快速保存到」同一个偏好）；录屏（录屏第 2 批，拍板 C4-a）：帧率 30 / 60、清晰度 原始 / 标准、编码 H.264 / HEVC
// （第二轮体检 R1：文件嫌大时调这两样）、开始前倒数、显示光标、显示按键时 全部按键 / 只显示快捷键（R2）；
// 录音（录音第 6 批，拍板 A2-a）：来源 麦克风 / 系统声音 / 两者（手测反馈第 3 批起录音控制条待录时也能切，两边读写同一个偏好）、
// 按快捷键后立即开始录音（手测反馈第 3 批，默认关：先出控制条，点 ● 或再按一次才开始）。
// 录屏用哪个麦克风（第四轮体检 X18）：跟随系统输入（默认）或某一个接着的设备，选的那个不在了开录时说一声、跟随系统；
// 第七轮体检 N8 起录音也用它（只录麦克风、「两者」），挪到「保存到」下面（偏好键不改名）。2026-12-10 起录屏、录音两节在上、
// 紧挨着快捷键（页头预览演的倒数、光标在录屏那一节，手测反馈：原来要滚下去），「保存到」「麦克风」在两节下面。
// 按键不写进页里（N11）：一句话 +「查看全部快捷键…」；菜单栏、快捷键页、速查表里录屏录音仍和截图同在「截图与录制」一节。
// 2026-11-18 设置改版 S4：帧率、编码、显示按键时、按快捷键后立即开始录音收进「高级…」（文件嫌大、录音怎么开始，一年改一次）；
// 显示按键时 2026-12-10 挪回页上、显示光标下面（页头预览画着按键胶囊，在表单里换看不见）。
// 「设置的演示」第 4 批（2026-12-17，RecordDemos.swift）：停在清晰度、保存到、麦克风、按键上时页头舞台换成那一行的画面；
// 「高级…」的帧率、编码、立即开始录音在行尾 ⓘ 里演。

import AVFoundation
import SwiftUI

struct RecordTab: View {
  /// 截图自检直接画「高级…」表单（sheet 画不进屏外截图）
  var drawsAdvanced = false
  @AppStorage(Prefs.screenRecordFrameRate) private var frameRate = 30
  @AppStorage(Prefs.screenRecordCountdown) private var countdown = 3
  @AppStorage(Prefs.screenRecordShowsCursor) private var showsCursor = true
  @AppStorage(Prefs.screenRecordSharpness) private var sharpness = ScreenRecorder.Sharpness.original
  @AppStorage(Prefs.screenRecordCodec) private var codec = ScreenRecorder.Codec.h264
  @AppStorage(Prefs.screenRecordKeysShortcutsOnly) private var shortcutsOnly = false
  @AppStorage(Prefs.audioRecordSource) private var audioSource = AudioRecorder.Source.microphone
  @AppStorage(Prefs.audioRecordStartsImmediately) private var startsImmediately = false
  @AppStorage(Prefs.screenRecordMicrophoneDevice) private var microphoneDevice: String?
  /// 接着的麦克风：打开这一页时读一次，插拔时（系统的接上 / 拔掉通知，2026-11-23 美化与提速 P6）再读。onAppear 里读：
  /// @State 的初值每次建视图都会算一遍
  @State private var microphones: [(id: String, name: String)] = []
  @State private var previewFocus = PreviewFocus()

  var body: some View {
    // 实时预览钉在页头下面（2026-12-09 设置焕新 A2）：照倒数、光标、按键的设置画录制框和录制条
    VStack(spacing: 0) {
      PreviewStage(still: .recording).pinned().gatedPreview(by: .record)
      form
    }
    .environment(previewFocus)
    .advancedSheet(.record, inline: drawsAdvanced) { advanced }
  }

  private var form: some View {
    // 关着时（Feature）变灰；存到哪个文件夹截图也在用，照常能改
    Form {
      Section {
        // 改这一族的快捷键：跳到快捷键页那一节（产品体检 B5）；关着时快捷键页没有这一节
        HotKeysLink(feature: .record).gated(by: .record)
      }
      Group {
        Section {
          SettingRow(
            title: "清晰度", subtitle: Self.sharpnessCaption(sharpness),
            info: "标准清晰度在高分屏上宽高各减半。录好的也可以在角落的缩略图上点「压缩」另存一份小的。"
          ) {
            Picker("清晰度", selection: $sharpness) {
              Text("原始").tag(ScreenRecorder.Sharpness.original)
              Text("标准").tag(ScreenRecorder.Sharpness.standard)
            }
            .accentSegmented()
          }
          .previews(.record(.sharpness))
          .settingsAnchor(.recordSharpness)
          Picker("开始前倒数", selection: $countdown) {
            Text("不倒数").tag(0)
            Text("3 秒").tag(3)
            Text("5 秒").tag(5)
          }
          .previews(.recording)
          .settingsAnchor(.recordCountdown)
          Toggle("显示光标", isOn: $showsCursor)
            .previews(.recording)
            .settingsAnchor(.recordCursor)
          // 页头预览底下那颗按键胶囊画的就是它（2026-12-10 从「高级…」挪出来：表单盖着预览，换了看不见）
          SettingRow(title: "显示按键时", info: "只显示快捷键：带 ⌘ ⌃ ⌥ 的组合键、Esc 和 F 键才进画面，打字不显示。") {
            Picker("显示按键时", selection: $shortcutsOnly) {
              Text("全部按键").tag(false)
              Text("只显示快捷键").tag(true)
            }
            .accentSegmented()
          }
          .previews(.recording)
          .settingsAnchor(.recordKeysShown)
        } header: {
          Text(ScreenRecorder.Medium.screen.nounResource)
        }
        Section {
          ThumbnailRow(
            title: "来源", caption: Self.sourceCaption(audioSource),
            info: "录系统声音时菜单栏会出现屏幕录制指示；录着时锁屏会停止。",
            options: [AudioRecorder.Source.microphone, .system, .both], name: Self.sourceName,
            selection: $audioSource
          ) { AudioSourceThumbnail(source: $0) }
          .settingsAnchor(.recordAudioSource)
        } header: {
          Text(ScreenRecorder.Medium.audio.nounResource)
        }
      }
      .gated(by: .record)
      Section {
        SaveDirectoryRow(
          title: "保存到", subtitle: "和截图的「快速保存到」是同一个",
          info: "文件名是「录屏 日期 时间.mp4」「录音 日期 时间.m4a」。"
        )
        .previews(.record(.saveFolder))
        .settingsAnchor(.recordSaveFolder)
        // 录屏、录音共用一个麦克风（第七轮体检 N8；原来只管录屏，在「录屏」那一节）：放在两节下面，和「保存到」一样两边都管
        SettingRow(
          title: "麦克风", subtitle: "录屏和录音共用",
          info: "选的那个没接着时，这次用系统默认的输入，刘海上会说一声。录音时控制条上写着用的是哪一个。"
        ) {
          Picker("麦克风", selection: $microphoneDevice) {
            Text("跟随系统输入").tag(String?.none)
            ForEach(microphones, id: \.id) { Text(verbatim: $0.name).tag(String?.some($0.id)) }
            // 选过的那个现在没接着：照样列出来（不然选单是空的、像被清掉了）
            if let microphoneDevice, !microphones.contains(where: { $0.id == microphoneDevice }) {
              Text("选过的麦克风（没接着）").tag(String?.some(microphoneDevice))
            }
          }
        }
        .previews(.record(.microphone))
        .settingsAnchor(.recordMicrophone)
        .gated(by: .record)
      }
      Section {
        SettingRow(
          title: "录屏和录音的按键", subtitle: "↩ 开始，再按一次快捷键停止",
          info: "框选和截图一样，双击选区也开始，Esc 取消。"
        ) {
          ShortcutsButton()
        }
        .previews(.record(.keys))
        .settingsAnchor(.recordKeys)
      }
      .gated(by: .record)
      Section {
      } footer: {
        AdvancedButton(page: .record)
      }
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
    .onAppear { microphones = ScreenRecorder.microphones() }
    .task { await reloadMicrophones(on: AVCaptureDevice.wasConnectedNotification) }
    .task { await reloadMicrophones(on: AVCaptureDevice.wasDisconnectedNotification) }
  }

  /// 插上 / 拔掉设备时重读选单（异步序列在主线程上接：通知不一定在主线程上发）
  private func reloadMicrophones(on name: Notification.Name) async {
    for await _ in NotificationCenter.default.notifications(named: name) {
      microphones = ScreenRecorder.microphones()
    }
  }

  /// 「高级…」表单：帧率、编码；录音的立即开始（显示按键时 2026-12-10 挪到页上，预览画着它）
  @ViewBuilder private var advanced: some View {
    Section {
      SettingRow(title: "帧率", info: "60 fps 更顺，文件大约大一半；大屏上可能录不满 60。") {
        Picker("帧率", selection: $frameRate) {
          Text("30 fps").tag(30)
          Text("60 fps").tag(60)
        }
        .accentSegmented()
      } demo: {
        // ⓘ 里并排比顺不顺、文件多大（「设置的演示」第 4 批，D7）
        FrameRateDemo(fps: frameRate)
      }
      .settingsAnchor(.recordFrameRate)
      SettingRow(
        title: "编码", subtitle: Self.codecCaption(codec),
        info: "HEVC 同样的画面小三分之一左右，部分 App 和旧设备可能放不了。"
      ) {
        Picker("编码", selection: $codec) {
          Text("H.264").tag(ScreenRecorder.Codec.h264)
          Text("HEVC").tag(ScreenRecorder.Codec.hevc)
        }
        .accentSegmented()
      } demo: {
        CodecDemo(hevc: codec == .hevc)
      }
      .settingsAnchor(.recordCodec)
    } header: {
      Text(ScreenRecorder.Medium.screen.nounResource)
    }
    .gated(by: .record)
    Section {
      SettingRow(
        title: "按快捷键后立即开始录音", subtitle: "关着时先出录音控制条",
        info: "按快捷键（或点菜单栏、启动器里的「录音」）先在屏幕底部打开录音控制条，点 ● 或再按一次才开始录。"
      ) {
        Toggle("按快捷键后立即开始录音", isOn: $startsImmediately)
          .toggleStyle(.accentSwitch)
      } demo: {
        StartsImmediatelyDemo(on: startsImmediately)
      }
      .settingsAnchor(.recordStartsImmediately)
    } header: {
      Text(ScreenRecorder.Medium.audio.nounResource)
    }
    .gated(by: .record)
  }
}

/// 几行随选项换的那句说明、录音来源的名字（2026-12-09 设置焕新 A5：控件在右边，区别写在左边那句里）
extension RecordTab {
  static func sharpnessCaption(_ sharpness: ScreenRecorder.Sharpness) -> LocalizedStringResource {
    switch sharpness {
    case .original: return "和屏幕一样清楚，文件大一些"
    case .standard: return "标准：文件小一半，小字糊一些"
    }
  }

  static func codecCaption(_ codec: ScreenRecorder.Codec) -> LocalizedStringResource {
    switch codec {
    case .h264: return "哪里都能放"
    case .hevc: return "同样的画面小三分之一左右"
    }
  }

  static func sourceCaption(_ source: AudioRecorder.Source) -> LocalizedStringResource {
    switch source {
    case .microphone: return "只录麦克风"
    case .system: return "录电脑里放出来的声音"
    case .both: return "麦克风和电脑里的声音一起录"
    }
  }

  static func sourceName(_ source: AudioRecorder.Source) -> String {
    switch source {
    case .microphone: return String(localized: "麦克风")
    case .system: return String(localized: "系统声音")
    case .both: return String(localized: "两者")
    }
  }
}
