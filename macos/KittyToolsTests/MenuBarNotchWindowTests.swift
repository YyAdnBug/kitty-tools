import AppKit
import Testing

@testable import KittyTools

struct NotchTests {
  let strip = CGRect(x: 0, y: 0, width: 1728, height: 38)
  let panel = CGRect(x: 0, y: 0, width: 1728, height: 1117)
  let other = CGRect(x: 1728, y: -323, width: 2560, height: 1440)
  let notch = CGRect(x: 769.5, y: 0, width: 189, height: 32)

  @Test func partiallyObscuredIconIsAMoveSourceOnly() throws {
    let source = MenuBarSections.StatusWindow(
      id: 1, pid: 10, frame: CGRect(x: 952, y: 0, width: 22, height: 37), onScreen: false)
    let found = try #require(
      source.inMenuBar(
        strip, displays: [panel, other], divider: false, includingOffscreen: true, notches: [notch])
    )
    #expect(!found.onScreen)
    #expect(
      source.inMenuBar(
        strip, displays: [panel, other], divider: false, includingOffscreen: false, notches: [notch]
      ) == nil)
    #expect(
      source.inMenuBar(
        strip, displays: [panel, other], divider: false, includingOffscreen: true) == nil)
  }

  @Test func unrelatedHiddenWindowsAreRejected() {
    for frame in [
      CGRect(x: 975, y: 0, width: 22, height: 37),
      CGRect(x: 952, y: -323, width: 22, height: 24),
      CGRect(x: 3500, y: -323, width: 22, height: 24),
      CGRect(x: 1730, y: 0, width: 22, height: 37),
    ] {
      let source = MenuBarSections.StatusWindow(id: 1, pid: 10, frame: frame, onScreen: false)
      #expect(
        source.inMenuBar(
          strip, displays: [panel, other], divider: false, includingOffscreen: true,
          notches: [notch]) == nil)
    }
  }

  @Test func visibleAndPushedOutIconsStillWork() {
    for x in [-4200, 1100] {
      let source = MenuBarSections.StatusWindow(
        id: 1, pid: 10, frame: CGRect(x: x, y: 0, width: 22, height: 37))
      let found = source.inMenuBar(
        strip, displays: [panel, other], divider: false, includingOffscreen: true, notches: [notch])
      #expect(found?.onScreen == (x > 0))
    }
  }
}
