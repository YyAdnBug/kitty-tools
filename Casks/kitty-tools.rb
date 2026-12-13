cask "kitty-tools" do
  arch arm: "arm64", intel: "x86_64"

  version "0.10.6"
  sha256 arm:   "ce9fc2e723311d52380b231a1da0a67bd24dd99ba16735281be6d1bc84f0cfed",
         intel: "a508185d05240347f81cab1eb6dbff35de5d41042ea88d17003e5cfb4126a302"

  url "https://github.com/YyAdnBug/kitty-tools/releases/download/macos-v#{version}/Kitty.Tools_#{version}_#{arch}.dmg"
  name "Kitty Tools"
  desc "Menu bar toolkit for clipboard history, translation and screenshots"
  homepage "https://yyadnbug.github.io/kitty-tools/"

  livecheck do
    url :url
    regex(/^macos-v(\d+(?:\.\d+)+)$/i)
    strategy :github_releases
  end

  auto_updates true
  depends_on macos: :sequoia

  app "Kitty Tools.app"

  uninstall quit: "com.yy.kitty-tools.native"

  zap trash: [
    "~/Library/Caches/com.yy.kitty-tools.native",
    "~/Library/Preferences/com.yy.kitty-tools.native.plist",
    "~/Library/Saved Application State/com.yy.kitty-tools.native.savedState",
  ]
end
