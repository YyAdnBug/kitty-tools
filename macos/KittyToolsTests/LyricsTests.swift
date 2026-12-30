// 正在播放的歌词（Shell/Lyrics.swift）：解析、挑哪一条、该不该问、取词的先后、垂在刘海下面的那一句。
// 不联网：取词换成假的；歌词都是编的。

import AppKit
import Testing

@testable import KittyTools

@MainActor struct LyricsTests {
  private let sample = "[00:10.00]甲\n[00:12.50]乙\n[00:15]\n[00:20.00]丙"

  @Test func parsesTimedLines() {
    #expect(
      Lyrics.parse(sample) == [
        .init(at: 10, text: "甲"), .init(at: 12.5, text: "乙"), .init(at: 15, text: ""),
        .init(at: 20, text: "丙"),
      ])
    // 副歌一行几个时间；说明、没有时间的行不要；逐字的时间去掉；Windows 的换行
    #expect(
      Lyrics.parse(
        "[ar:某人]\r\n[01:00.5][00:30.250] 副歌\r\n没有时间\r\n[00:40.00]<00:40.00>一 <00:41.20>二")
        == [
          .init(at: 30.25, text: "副歌"), .init(at: 40, text: "一 二"), .init(at: 60.5, text: "副歌"),
        ])
    // 正的 offset 是提前；减过头的停在 0
    #expect(
      Lyrics.parse("[offset:+500]\n[00:00.20]一\n[00:10.00]二")
        == [.init(at: 0, text: "一"), .init(at: 9.5, text: "二")])
    // 外来的字：太长的截短、句数有上限、控制字符去掉
    #expect(Lyrics.parse("[00:01.00]" + String(repeating: "长", count: 999))[0].text.count == 200)
    #expect(
      Lyrics.parse(String(repeating: "[00:01.00]一\n", count: 2000)).count == Lyrics.maxLines)
    #expect(Lyrics.parse("[00:01.00]一\u{7}二")[0].text == "一二")
    // 两句中间空一小会儿的空行不算间奏
    #expect(Lyrics.parse("[00:01.00]一\n[00:03.00]\n[00:06.00]二").map(\.text) == ["一", "二"])
    // 不像话的长行不卡住（正则按平方涨的那种）
    let spaces = String(repeating: " ", count: 1_000_000)
    let start = ContinuousClock.now
    #expect(Lyrics.parse("[00:01.00]一\n" + spaces + "[00:02.00]二").map(\.text) == ["一"])
    #expect(Lyrics.plain("歌" + spaces + "(") == "歌")
    #expect(ContinuousClock.now - start < .seconds(5))
    #expect(Lyrics.parse("") == [] && Lyrics.parse("没有时间的词\n第二行") == [])
  }

  @Test func followsPosition() {
    let lines = Lyrics.parse(sample)
    #expect(Lyrics.index(in: lines, at: 3) == nil)
    // 提前 0.25 秒换
    #expect(Lyrics.index(in: lines, at: 9.8) == 0)
    #expect(Lyrics.index(in: lines, at: 12) == 0 && Lyrics.index(in: lines, at: 12.3) == 1)
    #expect(Lyrics.index(in: lines, at: 999) == 3)
    // 换句的时刻：照速率算，过去了的不要；暂停、缓冲、没有进度的一次都不用
    let now = Date(timeIntervalSince1970: 1000)
    var playing = song(elapsed: 12, timestamp: now)
    playing.rate = 2
    let times = Lyrics.changes(in: lines, of: playing, after: now).map {
      $0.timeIntervalSince(now)
    }
    #expect(times == [0.125, 1.375, 3.875])
    playing.rate = 0
    #expect(Lyrics.changes(in: lines, of: playing, after: now).isEmpty)
    playing.rate = 1
    playing.isPlaying = false
    #expect(Lyrics.changes(in: lines, of: playing, after: now).isEmpty)
    #expect(Lyrics.changes(in: lines, of: song(elapsed: nil, timestamp: now), after: now).isEmpty)
  }

  /// 歌名会发出去：不该问的一条都不问
  @Test func asksOnlyForSongs() {
    func query(
      _ title: String = "歌", artist: String? = "人", duration: Double? = 240, browser: Bool = false
    ) -> Lyrics.Query? {
      Lyrics.query(
        title: title, artist: artist, album: "", duration: duration, fromBrowser: browser)
    }
    #expect(query() == Lyrics.Query(title: "歌", artist: "人", album: nil, duration: 240))
    #expect(query(browser: true) == nil)
    #expect(query(artist: nil) == nil && query(artist: " ") == nil && query(" ") == nil)
    #expect(query(duration: nil) == nil && query(duration: 12) == nil)
    #expect(query(duration: 3600) == nil)
    // 认不出是哪首的；真有这么叫的歌照问
    for title in ["Track 7", "track07", "Audio Track 3", "Untitled 4", "音轨 12"] {
      #expect(query(title) == nil, "\(title)")
    }
    #expect(query(artist: "Unknown Artist") == nil && query(artist: "未知艺人") == nil)
    for title in ["Untitled", "22", "Track 7 Blues"] { #expect(query(title) != nil, "\(title)") }
    // 「+」不能当成空格发出去
    #expect(
      Lyrics.url("get", [URLQueryItem(name: "artist_name", value: "C+C & Co")])?.absoluteString
        == "https://lrclib.net/api/get?artist_name=C%2BC%20%26%20Co")
    #expect(Lyrics.rest(nil) == 60 && Lyrics.rest("5") == 6 && Lyrics.rest("99999") == 3600)
    #expect(Lyrics.rest("Wed, 21 Oct") == 60 && Lyrics.rest("-1") == 60)
  }

  /// 挑一条：别的版本（时长差得多）、没有时间的、歌名对不上的都不要；剩下的取时长最近的
  @Test func picksTheSameRecording() {
    let query = Lyrics.Query(title: "愛 (Live)", artist: "人", album: nil, duration: 200)
    func record(_ title: String?, _ duration: Double?, _ text: String?) -> Lyrics.Record {
      Lyrics.Record(trackName: title, duration: duration, syncedLyrics: text)
    }
    #expect(
      Lyrics.pick(
        [
          record("爱", 276, "[00:01]别的版本"), record("爱", 200, nil), record("别的歌", 200, "[00:01]别的歌"),
          record("爱", 202, "[00:01]远一点"), record("爱（现场）", 201, "[00:01]最近"),
        ], for: query)?.map(\.text) == ["最近"])
    #expect(Lyrics.pick([record("爱", nil, "[00:01]不知道多长")], for: query) == nil)
    #expect(Lyrics.pick([record(nil, 200, "[00:01]没有歌名")], for: query) == nil)
    #expect(Lyrics.pick([record("爱", 200, "[00:01]\n[00:02]")], for: query) == nil)
    #expect(Lyrics.pick([], for: query) == nil)
    #expect(Lyrics.plain("歌 (feat. 某人)") == "歌" && Lyrics.plain("歌 - Remastered 2011") == "歌")
    #expect(Lyrics.plain("(开头就是括号)") == "(开头就是括号)" && Lyrics.plain("Anti-Hero") == "Anti-Hero")
  }

  /// 一首只问一次（没有的也记着）；连着切歌只问停下来的那首；说忙时照它说的歇着
  @Test func asksOncePerSong() async throws {
    var asked: [String] = []
    var busy = false
    let loader = LyricsLoader(settle: .milliseconds(40)) { query in
      asked.append(query.title)
      if busy { throw Lyrics.Busy(seconds: 0.5) }
      return query.title == "没有" ? [] : [.init(at: 1, text: query.title)]
    }
    var loaded = 0
    loader.onLoad = { loaded += 1 }
    func query(_ title: String) -> Lyrics.Query {
      Lyrics.Query(title: title, artist: "人", album: nil, duration: 200)
    }
    func settle(_ count: Int) async throws {
      for _ in 0..<100 where asked.count < count { try await Task.sleep(for: .milliseconds(20)) }
      try await Task.sleep(for: .milliseconds(20))
    }
    loader.want(query("一"))
    loader.want(query("二"))
    #expect(loader.lines.isEmpty)
    try await settle(1)
    #expect(asked == ["二"] && loader.lines.map(\.text) == ["二"] && loaded == 1)
    loader.want(query("没有"))
    #expect(loader.lines.isEmpty)
    try await settle(2)
    // 听过的回来：当场就有，不再问
    loader.want(query("二"))
    #expect(loader.lines.map(\.text) == ["二"])
    loader.want(query("没有"))
    try await Task.sleep(for: .milliseconds(120))
    #expect(asked == ["二", "没有"] && loaded == 1)
    busy = true
    loader.want(query("三"))
    try await settle(3)
    busy = false
    let start = ContinuousClock.now
    loader.want(query("四"))
    try await settle(4)
    #expect(asked.last == "四" && ContinuousClock.now - start > .milliseconds(300))
    loader.want(nil)
    #expect(loader.lines.isEmpty)
  }

  /// 整条走一遍：Spotify 在放 → 查词 → 选了「一直显示」就垂在刘海下面、卡片上也有；暂停、改成「不显示」都收掉
  @Test func hangsUnderTheNotch() async throws {
    let suite = TestDefaults.name("lyrics")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(true, forKey: Feature.island.prefsKey)
    defaults.set(true, forKey: Prefs.islandNowPlaying)
    let island = Island(showing: nil, geometry: .notch(width: 212, height: 37.5))
    var asked = 0
    let nowPlaying = NowPlaying(
      island: island, defaults: defaults, serviceName: "com.apple.kittytools.missing-\(UUID())",
      lyrics: LyricsLoader(settle: .zero) { _ in
        asked += 1
        // 第二句放得远：全量并行时主线程能被别的测试占上一分钟，照墙上时间早唱过去了
        return [.init(at: 5, text: "第一句"), .init(at: 230, text: "第二句")]
      })
    nowPlaying.apply()
    defer {
      defaults.set(false, forKey: Prefs.islandNowPlaying)
      nowPlaying.apply()
    }
    func wait(_ done: () -> Bool) async throws {
      for _ in 0..<60 where !done() { try await Task.sleep(for: .milliseconds(100)) }
    }
    var playing = song(elapsed: 10, timestamp: .now)
    nowPlaying.noticed(playing.bundleID, playing)
    try await wait { !island.activities.isEmpty }
    // 默认不显示：一次都不问
    #expect(asked == 0 && island.content == nil)
    defaults.set(Lyrics.Place.always.rawValue, forKey: Prefs.islandLyrics)
    nowPlaying.apply()
    try await wait { island.content != nil }
    #expect(asked == 1 && island.content?.title == "第一句" && island.isGlance)
    #expect(island.activities.first?.media?.lyrics.count == 2)
    #expect(island.history.isEmpty)
    playing.isPlaying = false
    nowPlaying.noticed(playing.bundleID, playing)
    #expect(island.content == nil)
    playing.isPlaying = true
    playing.timestamp = .now
    nowPlaying.noticed(playing.bundleID, playing)
    try await wait { island.content != nil }
    #expect(island.content?.title == "第一句")
    // 设置里改成不显示：收掉，卡片上也没有
    defaults.set(Lyrics.Place.off.rawValue, forKey: Prefs.islandLyrics)
    nowPlaying.apply()
    #expect(island.content == nil && island.activities.first?.media?.lyrics == [])
  }

  /// 指针碰到歌词那一条：收起让开，指针还在那一块时后面的不出；换歌垂下的歌名照旧展开成卡片，不让
  @Test func makesWayForThePointer() {
    let media = Island.Activity(
      id: NowPlaying.activityID, kind: .media, title: "歌", symbol: "music.note",
      media: Island.Media(
        snapshot: song(elapsed: 1, timestamp: .now), artwork: nil, tint: nil, appIcon: nil,
        send: { _ in }, seek: { _ in }, open: {}))
    let island = Island(
      showing: nil, geometry: .notch(width: 212, height: 37.5), activities: [media])
    func glance(_ title: String, stay: Double? = 3) {
      island.glance(
        NowPlaying.activityID, title: title, detail: nil, symbol: "music.note", leading: .tone,
        stay: stay)
    }
    let mouse = NSEvent.mouseLocation
    let under = CGRect(x: mouse.x - 50, y: mouse.y - 50, width: 100, height: 100)
    glance("换歌", stay: nil)
    #expect(!island.makeWay(for: under) && island.content?.title == "换歌")
    glance("第一句")
    #expect(island.makeWay(for: under) && island.content == nil)
    glance("第二句")
    #expect(island.content == nil)
    // 换歌的歌名不受它管；歌词收的时候也不碰它
    glance("第一句", stay: nil)
    island.endLyric(NowPlaying.activityID)
    #expect(island.content?.title == "第一句")
    // 指针离开了那一块：下一句照出
    let away = Island(
      showing: nil, geometry: .notch(width: 212, height: 37.5), activities: [media])
    away.glance(
      NowPlaying.activityID, title: "一", detail: nil, symbol: "music.note", leading: .tone, stay: 3)
    #expect(away.makeWay(for: under.offsetBy(dx: 5000, dy: 0)))
    away.glance(
      NowPlaying.activityID, title: "二", detail: nil, symbol: "music.note", leading: .tone, stay: 3)
    #expect(away.content?.title == "二")
  }

  private func song(elapsed: Double?, timestamp: Date) -> NowPlayingSnapshot {
    NowPlayingSnapshot(
      bundleID: "com.spotify.client", parentBundleID: nil, appName: "Spotify", title: "歌",
      artist: "人", album: nil, duration: 240, elapsed: elapsed, timestamp: timestamp, rate: 1,
      isPlaying: true, canPrevious: true, canNext: true, canSeek: true, shuffle: nil,
      repeatMode: nil, artworkID: nil, artwork: nil)
  }
}
