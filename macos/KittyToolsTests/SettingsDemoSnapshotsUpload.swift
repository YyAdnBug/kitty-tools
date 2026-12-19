// 截图上传（2026-12-19，ShotUpload）的截图自检：设置 › 截图 › 上传子页（没设、S3、WebDAV、开着自动上传）、主页面那一行
// 「上传 ›」、「设置…」的两张表单、页头舞台的几步（传到哪 / 截完自动上传 / 链接拷贝成）。浅 / 深各一张，英文加
// -testLanguage en -testRegion US；十几秒，图以 settings-upload- 开头：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/shotUpload()'。配置全在临时偏好域里，表单的「已存密钥」直接给，
// 不碰钥匙串和 Dev 版的偏好。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func shotUpload() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer { suites.forEach(TestDefaults.remove) }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = TestDefaults.name("kitty-snapshot-upload")
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      defaults.set(true, forKey: Feature.screenshot.prefsKey)
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }
    let s3 = try JSONEncoder().encode(
      ShotUpload.S3(
        endpoint: "https://abc123.r2.cloudflarestorage.com", region: "auto", bucket: "shots",
        accessKeyID: "AKIDEXAMPLE", prefix: "screenshots", publicURL: "https://img.example.com"))
    let dav = try JSONEncoder().encode(
      ShotUpload.DAV(address: "https://dav.example.com/dav/", user: "me", folder: "Kitty Tools"))
    let empty = try prefs([:])
    let onS3 = try prefs([Prefs.shotUploadS3: s3])
    let onDAV = try prefs([
      Prefs.shotUploadService: ShotUpload.Service.webdav.rawValue, Prefs.shotUploadWebDAV: dav,
      Prefs.shotUploadFormat: ShotUpload.LinkFormat.markdown.rawValue,
    ])
    // 地址里带了用户名密码（表单不收、橙字说）
    let credentials = try prefs([
      Prefs.shotUploadService: ShotUpload.Service.webdav.rawValue,
      Prefs.shotUploadWebDAV: try JSONEncoder().encode(
        ShotUpload.DAV(address: "https://me:pw@dav.example.com/dav/", user: "me")),
    ])
    let auto = try prefs([
      Prefs.shotUploadS3: s3, Prefs.shotUploadAuto: true,
      Prefs.shotUploadFormat: ShotUpload.LinkFormat.html.rawValue,
    ])

    func stage(_ scene: ScreenshotPreview, _ step: Int, _ defaults: UserDefaults) -> AnyView {
      AnyView(
        PreviewStage(still: .placement, staged: (.screenshot(scene), step), notch: false)
          .defaultAppStorage(defaults))
    }
    let stages: [AnyView] = [
      stage(.upload, 0, empty), stage(.upload, 0, onS3), stage(.upload, 1, onS3),
      stage(.upload, 2, onS3), stage(.upload, 2, onDAV), stage(.uploadAuto, 0, onS3),
      stage(.uploadAuto, 0, auto), stage(.uploadAuto, 1, auto), stage(.uploadAuto, 2, auto),
      stage(.uploadFormat, 1, onS3), stage(.uploadFormat, 1, onDAV), stage(.uploadFormat, 1, auto),
    ]

    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        VStack(spacing: 10) { ForEach(stages.indices, id: \.self) { stages[$0] } }.padding(20),
        size: NSSize(width: 600, height: CGFloat(stages.count) * 130 + 30), dark: dark,
        to: "\(out)/settings-upload-stages\(suffix).png")
      for (name, defaults) in [("empty", empty), ("s3", onS3), ("webdav", onDAV), ("auto", auto)] {
        navigation.path = [SettingsSubpage.screenshotUpload.route]
        try snapshot(
          ScreenshotTab(shots: nil).defaultAppStorage(defaults).environment(navigation),
          size: NSSize(width: 590, height: 560), dark: dark,
          to: "\(out)/settings-upload-page-\(name)\(suffix).png")
      }
      // 主页面上的「上传 ›」那一行（第三组，和框选与截取、截图历史一起）
      navigation.path = []
      try snapshot(
        ScreenshotTab(shots: nil).defaultAppStorage(auto).environment(navigation),
        size: NSSize(width: 590, height: 900), dark: dark,
        to: "\(out)/settings-upload-main\(suffix).png")
      for (name, form) in [
        ("s3", AnyView(ShotUploadForm(service: .s3, defaults: onS3, hasSecret: true))),
        ("s3-empty", AnyView(ShotUploadForm(service: .s3, defaults: empty, hasSecret: false))),
        ("webdav", AnyView(ShotUploadForm(service: .webdav, defaults: onDAV, hasSecret: true))),
        (
          "webdav-credentials",
          AnyView(ShotUploadForm(service: .webdav, defaults: credentials, hasSecret: false))
        ),
      ] {
        try snapshot(
          form.appAccent(), size: NSSize(width: 460, height: 520), dark: dark,
          to: "\(out)/settings-upload-form-\(name)\(suffix).png")
      }
    }
  }
}
