<p align="center">
  <b>English</b> | <a href="README.md">简体中文</a>
</p>

<p align="center">
  <img src="docs/images/icon.png" width="128" alt="Kitty Tools icon">
</p>

<h1 align="center">Kitty Tools</h1>

<p align="center">
  Clipboard, screenshots, translation and search in one menu bar app — fully native, lightweight and free, with your data kept on your own computer. Written separately for macOS and Windows.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/macOS-15%2B-000?logo=apple" alt="macOS 15+">
  <img src="https://img.shields.io/badge/Windows-10%202004%2B-0078D4" alt="Windows 10 2004+">
  <img src="https://img.shields.io/badge/Apple%20Silicon%20%2F%20Intel-arm64%20%2F%20x86__64-555" alt="Apple silicon / Intel">
  <img src="https://img.shields.io/badge/Swift-6.2-F05138?logo=swift&logoColor=white" alt="Swift 6.2">
  <img src="https://img.shields.io/badge/third--party%20dependencies-0-E8577A" alt="Zero third-party dependencies">
  <a href="https://yyadnbug.github.io/kitty-tools/en/download/"><img src="https://img.shields.io/github/v/release/YyAdnBug/kitty-tools?display_name=release&label=download" alt="Download the latest version"></a>
</p>

<p align="center">
  <a href="https://yyadnbug.github.io/kitty-tools/en/"><b>Website</b></a> ·
  <a href="https://yyadnbug.github.io/kitty-tools/en/download/">Download & Install</a> ·
  <a href="https://yyadnbug.github.io/kitty-tools/en/changelog/">Release Notes</a> ·
  <a href="https://yyadnbug.github.io/kitty-tools/en/faq/">FAQ</a>
</p>

<p align="center">
  <img src="docs/images/en/home.png" width="290" alt="Home panel: every feature laid out as a tile">
  <img src="docs/images/en/welcome.png" width="395" alt="Welcome screen: check the features and plugins you want">
</p>

The macOS version is written in Swift 6 with SwiftUI and AppKit. It lives in the menu bar: click the menu bar icon to open Home, where every feature sits in its own tile (you can hide and reorder tiles and add Launcher commands; just start typing to search in the Launcher), or call any of them up with a global shortcut or from the Launcher. Panels don’t take focus from the app you’re using, so what you pick can be pasted straight back into it. There are six features—Clipboard, Snippets, Launcher, Translate, Screenshot and Recording (all on in new installs)—while Notes, Reminders, Transcribe, Status Screen, Launchpad, Dock Preview, Finder Menu, the Notch, Menu Bar Tidy, Keep Awake, Bluetooth Sleep, Smooth Scrolling, App Shortcuts, Key Remapping and Trackpad Gestures are plugins: add them in Settings › Plugins when you want them, and until then they don’t appear or run. First-run setup lets you pick both. The interface is available in English and Simplified Chinese and follows the system language by default. Text recognition, language detection and sensitive-content detection all happen on your Mac, and keys are stored in the system keychain. Notices grow out of the notch at the top of the screen (other apps and scripts can push their own), settings and data are backed up every day, and everything can sync between Macs (through a folder on a synced drive or a WebDAV server). Light and dark appearance are supported and you can choose the accent color; from macOS 26 the app icon is a layered icon that follows the system icon style (Dark, Tinted, Clear). New versions install from inside the app in one click, switching to a mirror in China when GitHub is blocked.

> A personal project, updated regularly. The macOS version runs on macOS 15 or later, with separate packages for Apple silicon and Intel (Intel from 0.10.0); the Windows version runs on Windows 10 (version 2004 or later) and Windows 11 (x64 / ARM64).

## Branches

`main` holds only this introduction and its screenshots. The code is split by platform into two branches:

| Branch | Contents | Releases |
|---|---|---|
| [`macos`](https://github.com/YyAdnBug/kitty-tools/tree/macos) | macOS version (Swift 6 + SwiftUI / AppKit), zero third-party dependencies | tags `macos-v*`, the newest marked latest |
| [`windows`](https://github.com/YyAdnBug/kitty-tools/tree/windows) | Windows version (C# + .NET + WinUI 3, Native AOT), Microsoft packages only | tags `windows-v*`, not marked latest |

Both versions keep their features, look and defaults as close as they can. Snippets and favorites, the Word List, web searches, translation services, Status Screen statuses, notes and reminders can sync between Mac and Windows.

## Windows version

It lives in the notification area, comes up with global shortcuts and follows the look of Windows 11 (acrylic, Segoe), with an English or Simplified Chinese interface (Settings › General › Language). Its features match the Mac version, and so do its default shortcuts:

- **Clipboard History**: collections, pinned items, pasting several items, Paste Queue, Transform and dragging out, as a list or a row of cards along the bottom of the screen
- **Launcher**: apps, settings pages, system commands, calculator and conversions, time zones and dates, file search (using Everything when it’s installed, with external drives and other folders if you add them), folder listing, browser bookmarks, open windows, kill / port, and daily and weekly reminders from one line
- **Translate**: several services at once (including the free Bilibili Index), 30 languages, streaming, Translate Selection / Type to Translate / Translate on Copy / Translate Screenshot, sentence explanations, history and Word List
- **Screenshot**: annotation, Blur (blur, pixelate or Black Out), text recognition, Select Text in Image, pinning, Scrolling Capture, Timed Screenshot, Screenshot History and the Clothesline along the top of the screen; it can pick out elements like buttons and sidebars inside windows, select across two screens, and upload to your own storage with the link copied
- **Screen and audio recording**: pause, record as GIF, trim the start and end, and add a round camera bubble to screen recordings
- **Plugins**: Snippets (expanded by keyword, working even with Clipboard turned off), Notes, Reminders, Status Screen (including the Clear style, which blocks only the keyboard), Window Layout, Window Switcher, Explorer Menu, Keep Awake, Smooth Scrolling, Bluetooth Sleep and App Shortcuts

By default, notices appear in a black capsule at the top of the screen, which also holds recording timers, countdowns for reminders due within the hour, Now Playing, and files you drag to it for later. Home tiles can be hidden and reordered, Launcher commands can go on Home, and the middle and side mouse buttons can be shortcuts. Sync can connect to a WebDAV server, and exported settings can be imported into the macOS version and vice versa; updates come from GitCode when GitHub can’t be reached, and Early Access on the About page gets beta builds first.

In [Releases](https://github.com/YyAdnBug/kitty-tools/releases), find a version starting with `windows-v`, download `KittyTools-x.y.z-windows-x64-setup.exe` (the arm64 one for ARM PCs) and run it; after that it updates itself. The code, conventions and plans are under `windows/` on the [`windows`](https://github.com/YyAdnBug/kitty-tools/tree/windows/windows) branch, starting with `windows/AGENTS.md`.

## macOS features

Clipboard History, Launcher, Translate, Screenshot, and Screen and Audio Recording are the five features. Each can be turned off entirely in Settings › General › Features: its entry points, shortcuts and background work stop together, and its data and settings are kept.

### 📋 Clipboard History

<p align="center">
  <img src="docs/images/en/clipboard.png" width="720" alt="Clipboard History panel: the selected text expands in place, with a link, an image, a color and code below">
  <br><br>
  <img src="docs/images/en/clipboard-code.png" width="720" alt="Clipboard History: a selected SQL query expands in place with line numbers and syntax colors">
  <br><br>
  <img src="docs/images/en/clipboard-cards.png" width="800" alt="Card layout: text, images, links, code and colors in one row">
</p>

- Records the **text (with formatting, and text mixed with images pastes back with its images), images and files** you copy; copying something again just moves it to the top. Text synced over from other devices by remote-control tools or input methods is recorded too
- **Keyboard first**: ↩ pastes back into the app you were using, ⌥↩ pastes plain text, ⌘1–9 pastes the Nth item, select several to paste them together, and ⌘Z undoes deletions one after another
- **Lens preview**: the selected item expands in place—code and JSON get line numbers and syntax coloring, colors show HEX / RGB / HSL, links show their title and image; ⌘Y (or Space while the search field is empty) for a larger preview
- **Images you can see**: image items show as small pictures (you can see the top of long or phone screenshots) and grow in place when selected; turn this off in Settings if you prefer
- **Search**: text, text inside images (recognized on your Mac, no network), file paths, labels and source apps are all searchable; press Tab to filter by type, kind of content, source app or collection
- **Pin to Top**: choose Pin to Top from ⌘K or the right-click menu, and pinned items stay at the top
- **Collections and labels**: favorites can go into several collections, any item can have a label, and favorites are never cleaned up automatically; turn on “Show favorites and collections next to search” in Settings › Clipboard (off by default) for a row of tabs next to the search field—All, Favorites, each collection and Snippets—and click one or press ⌘← ⌘→ to switch
- **Paste Queue**: select several items and choose ⌘K › Queue for Pasting, then each ⌘V in another app pastes the next one; the Notch and the menu bar icon show where you are, and you can stop at any time (moving on by itself needs Accessibility access; without it, use the Paste Next action)
- **Transform**: ⌘K › Transform changes text to uppercase, lowercase or capitalized words, cleans up whitespace, joins lines, converts between Traditional and Simplified Chinese, encodes or decodes URL and Base64, and pretty-prints or minifies JSON; only the ones that apply are listed, and the result is pasted and saved to history
- **Handy actions**: ⌘O opens a file and ⌘R shows it in Finder, ⌘T translates the selected item, images and text can be pinned to the screen, and items can be dragged straight into other apps; the last item in ⌘K, Clear History…, clears everything at once (favorites and snippets stay)
- **Where the panel appears and how it looks**: at the top of the screen, at the pointer, or wherever you last dragged it; drag the left, right or bottom edge to resize. Choose Cards under Settings › Clipboard › Panel Style to show the panel as a row of cards along the bottom of the screen, with the keyboard, multiple selection, ⌘K and the large preview working as usual
- **Privacy**: skips password managers and content marked private, lets you exclude apps and pause recording—skip just the next copy, or pause for a while such as 15 minutes and resume on its own (the menu bar icon shows a pause badge), and automatically blocks sensitive text such as API keys, bearer tokens and bank card numbers; regular history is kept from 1 day to forever, image storage can be capped, and history can be cleared when you quit or lock the screen

### 🚀 Launcher

<p align="center">
  <img src="docs/images/en/launcher-calc.png" width="720" alt="Launcher: type a unit conversion and the result appears">
  <br><br>
  <img src="docs/images/en/launcher-files.png" width="49%" align="top" alt="Launcher: “open report” lists matching files and folders">
  <img src="docs/images/en/launcher-kill.png" width="49%" align="top" alt="Launcher: “kill” lists background processes with their memory and ports">
  <br><br>
  <img src="docs/images/en/launcher-time.png" width="49%" align="top" alt="Launcher: “3pm London in New York” answers 10:00 AM">
  <img src="docs/images/en/launcher-scripts.png" width="49%" align="top" alt="Launcher: your own scripts, each with an icon and a description">
</p>

- **Find apps**: by English name, Chinese name, full pinyin or initials, ranked by how you use them (pick an app once for what you typed and it comes first next time); iPad apps are found too, and English and Chinese names both work whichever language the interface is in; ⌘D adds favorites, which come first when the field is empty; for a running app, ⌘K offers Quit, Hide and Force Quit
- **File search**: `open name` opens a file and `find name` selects it in Finder; ⌘Y for Quick Look, ⌘K to open it with another app or move it to the Trash; select several with ⇧↑↓ or ⌘-click (also when browsing folders), then press ↩ to open them all or ⌘↩ to show them in Finder; bring the Launcher back within 90 seconds of opening a file and you’re back at the same search and row; when nothing local matches, a Search Files row appears under web search. Only Home is searched by default; add external drives and other folders in Settings › Launcher › Search Scope
- **Drag files out**: press a file or folder’s row and drop it into a chat, Finder or an email; if several are checked, they go together. It’s always a copy, so the originals stay put
- **Open windows**: search by window title or app name and press ↩ to switch to one (needs the Dock Preview plugin and Accessibility access)
- **Browse folders**: type a path starting with `/` or `~` to list what’s in the folder, filtered by what you’ve typed so far; Tab goes into a folder, ⇧Tab goes up a level, ↩ opens. A file’s ⌘K menu can also open it in Terminal, copy the file, or copy its path in terminal form
- **Calculator and conversions**: arithmetic, percentages, powers and functions; units (`10 km to mi`, `30 c to f`), number bases (`255 in hex`) and currency (`100 usd`, fetched online, using the last saved rates when offline); ↩ pastes the result
- **Time zones and dates**: “Tokyo time”, “3pm London in Beijing”, “today + 30 days”, “days until 2027-01-01” or “what day is Dec 25”, in English or Chinese
- **Script Commands**: every script in your scripts folder is a command, with optional arguments (pop-up choices, passwords); results can be copied, pasted, shown in full (live as the script runs, with terminal colors) or listed as rows that open links and files. 8 come built in (Unix timestamps, Base64, URL encoding, JSON formatting, number bases, regex testing, UUIDs, toggling Dark Mode). Copy a script an AI wrote for you and click “New from Clipboard” to use it
- **Commands & Aliases**: change the keyword for any built-in command or script, and turn off the ones you don’t use; apps can have aliases too. Select an app, command, web search, shortcut or status, press ⌘K and choose “Set Shortcut…” to give it a global shortcut of its own
- **System commands**: `lock`, `sleep`, `restart`, `emptytrash`, `mute` and more; `quit` / `hide` / `forcequit` manage running apps, `eject` ejects disks, `kill` ends processes or finds them by port (`kill :3000`), `port` shows which ports are in use and by whom (`port 3000`), and `ip` lists your local and public addresses
- **Shortcuts**: type the name of a shortcut from the Shortcuts app to run it
- **Search menu items**: with the App Shortcuts plugin added, search the frontmost app’s menu items (including ones without a shortcut) and press ↩ to switch back and run one
- **Settings**: search “Bluetooth”, “Displays” or “Privacy & Security” and press ↩ to jump to that page of System Settings; every row of Kitty Tools’ own Settings can be found too, and ↩ opens Settings right at that row
- **Web Search**: keywords like `g swift` and `gh swift` go straight to a site; 13 search engines come preset, including Google, Bing, GitHub and more, and you can add your own searches and Quicklinks
- **Browser bookmarks and history**: Safari, Chrome, Edge, Arc, Brave, Firefox and more—only the ones you have installed, with site icons; type a URL to open it directly
- `cb keyword` jumps to Clipboard History search, `fy text` translates right away, `remind me in 10 min to stretch` creates a reminder, and ⌘K or → opens the actions menu

### 🌐 Translate

<p align="center">
  <img src="docs/images/en/translate.png" width="49%" align="top" alt="Translate panel: a Chinese passage, translated by two services">
  <img src="docs/images/en/translate-word.png" width="49%" align="top" alt="Looking up a word: dictionary senses by part of speech, with examples">
  <br><br>
  <img src="docs/assets/shots/en/translate-image-light.jpg" width="720" alt="Screenshot translation: text inside the selection is replaced by the translation, the rest stays as it was">
</p>

- **Translate Selection**: select text in any app and press the shortcut; the panel appears centered at the top of the screen (or at the pointer if you prefer). When the selection can’t be read directly it copies it with ⌘C and restores your clipboard afterwards
- **Type to Translate, Translate on Copy and Translate Screenshot**: Translate on Copy can translate every copy, or only when you press ⌘C twice quickly; for a screenshot, select text on the screen and it’s recognized on your Mac and translated. New installs put the translation on the image, with paragraphs that don’t fit on a card beside it; choose In the Panel in Settings › Translate if you prefer, or switch between the two in one click. A single word opens in the panel with its dictionary definition
- **Several services at once**: Zhipu GLM (built in, ready to use), Apple Translation, Youdao Dictionary and Bilibili Index (no key needed), Baidu, Youdao, Google, DeepL / DeepLX, Microsoft (works without a key), Volcengine, Tencent, Alibaba Cloud, and large language models using the OpenAI, Azure OpenAI or Anthropic protocols; presets for DeepSeek, Kimi, Qwen, SiliconFlow, OpenRouter, Gemini, Ollama and others work once you add a key. Language model translations stream in as they’re generated. Free services are marked in Settings, and services you collapse translate only when you expand them, so they use no quota; if your only service can’t be reached, the error card switches you to a free one in one click
- **Sentence explanations**: turn on “Explain foreign sentences” for a language model service, and when one foreign sentence is translated into your first language you get three to five key words and the sentence pattern along with the translation—handy for learning a language. Each language model service can also take extra instructions (such as “keep technical terms in English”)
- **Dictionary lookups**: a single word shows a dictionary card from the system dictionary, arranged by part of speech, sense and example, with real-voice pronunciation for English words; language models answer in the same dictionary format
- **Replace the original**: replace the selected text in the original app with the translation, or set a silent shortcut that replaces it in one press
- **History and Word List**: searchable, with favorites; export as CSV or as a TSV you can import straight into Anki
- 30 languages (including Vietnamese, Thai, Indonesian, Arabic, Turkish, Dutch, Polish and Ukrainian); with the target language set to Auto it translates between your first and second languages; very long texts are translated in parts, by paragraph and sentence, so they don’t stop halfway; read aloud (slower or faster if you like) and copy translations automatically
- **No waiting the second time**: translating the same text with the same service and languages again within 5 minutes shows the last complete result right away, without another request; click Translate Again at the top right of a card or press ⌘R to request again

### ✂️ Screenshot

<p align="center">
  <img src="docs/assets/shots/en/screenshot-annotate-light.jpg" width="800" alt="Annotating a screenshot: a box, an arrow, numbers and text; a mosaic hides an email address; the toolbar sits below the selection">
  <br><br>
  <img src="docs/assets/shots/en/screenshot-scroll-light.jpg" width="49%" align="top" alt="Scrolling Capture: the preview grows as you scroll">
  <img src="docs/assets/shots/en/pick-text-light.jpg" width="49%" align="top" alt="Picking text on an image: the lines on a photographed notice are recognized and one is selected">
  <br><br>
  <img src="docs/images/en/shot-history.png" width="720" alt="Screenshot History window: thumbnails sorted by date">
  <br><br>
  <img src="docs/assets/shots/en/clothesline-light.jpg" width="800" alt="The Clothesline: screenshots clipped to a rope under the menu bar">
</p>

- **Selection**: the screen freezes before you select; hovering detects windows, and the selection snaps to window and screen edges. Type an exact size or lock the aspect ratio, or keep the screen at its normal colors instead of dimming it
- **Rounded corners and shadows**: the selection frame and the captured image have rounded, transparent corners (adjust them in Settings › Screenshot › Corner radius, or drag all the way left for square corners); clicking a whole window captures it with the window’s own rounded corners and shadow, and parts covered by other windows come out as the window’s own content
- **Detect elements in windows** (off by default): hovering picks out buttons, text fields, sidebars, file names and links, and the scroll wheel moves in and out of them; the Dock and menu bar can be captured by hovering too. Turn on “Also detect elements in web pages” to outline parts of pages in browsers
- **Magnifier color picker**: press C to copy the `#RRGGBB` under the pointer; the hints and the magnifier shown while selecting can be turned off
- **10 annotation tools**: rectangle and ellipse (outline, filled or opaque), arrow (bend it into an arc, or make it double-headed), line, pen, highlighter, text (adjustable font size), counter, blur and spotlight, switched with the number keys 1–0. Annotations stay editable—move them, drag corners and edges to resize (⇧ keeps proportions, ⌥ resizes from the center), duplicate them—with undo and redo; an eyedropper picks colors from the screenshot; crop too, trimming a scrolling capture or an older screenshot
- **Blur**: a real Gaussian blur that keeps text unreadable even at the light setting, or pixelate instead, or use Black Out for solid black that can’t be recovered from the exported image; “Auto” covers phone numbers, email addresses, bank card numbers and ID numbers in one go
- **Output**: ↩ copies (or copies a PNG file, which gets through clipboards shared between computers), ⌘S saves a PNG, T pins it to the screen for reference (drag to select text right on a pin, ⌘C to copy, or right-click to translate, search or look it up; drag an edge or corner or pinch to resize, scroll with ⌘ held to change opacity), O captures text (QR codes included), and one click sends it to Translate; Share… in the right-click menu sends it by AirDrop, Messages or Mail, and it can save as JPG or at 1x on Retina displays (Settings › Screenshot › Advanced)
- **Select Text in Image**: choose it from the ▾ next to Capture Text, and recognized text is marked right on the screenshot; drag to select the lines you want and press ⌘C or ↩ to copy
- **Upload and Copy Link**: from the right-click menu of the thumbnail, Screenshot History or a pin, send an image to your own S3-compatible storage (AWS S3, Cloudflare R2, Alibaba Cloud OSS, Tencent Cloud COS, Qiniu, MinIO) or WebDAV and get the link as a URL, Markdown or HTML. Set it up in Settings › Screenshot › Upload; keys stay in the keychain, and Upload After Capture is there if you want it (off by default)
- **Toolbar**: change the keys used while capturing by right-clicking any button on the toolbar (23 in all; Settings › Shortcuts has them too); the toolbar sits to the right of the selection by default, or centered if you prefer; hold the grip at its left end to drag it away (for this selection only; the size, the Translate Screenshot card and the recording bar can be dragged away too), and press H to hide the toolbar, style tray and size for a moment, then again to bring them back; for selections spanning the full height of the screen, the toolbar sits beside them
- **Scrolling Capture**: after selecting, press S and scroll inside the selection to stitch it together, or press Space to scroll automatically (at a speed you choose); annotate the result afterwards with the same ten tools; Kitty Tools’ own Settings and All Notes windows can be captured too
- **Timed Screenshot**: counts down 5 or 10 seconds before you select, so you can capture tooltips and pop-ups that disappear at a keypress
- **Screenshot History**: screenshots, scrolling captures, pinned screenshots, screen and audio recordings and GIFs all in one place, sorted by date, searchable and filterable; text inside images is searchable too (read on your Mac while it’s idle, older ones included, with a snippet under matching cards); double-click one to keep editing its annotations on the original, copy it again or pin it back where it was; clear it all from the bottom of the window
- After capturing, a thumbnail waits in the lower-right corner or hangs on the Clothesline at the top of the screen; drag it out as a file or click “Edit Annotations” to keep editing. Cards on the Clothesline swing from their pegs: a click copies, you can Pin a card, dragging one into a folder takes it off, and while hovering press Space for a large preview, ⌫ to take it off or ⌘Z to hang it back; cards stay after you reopen the app. Screenshots can include the pointer, and desktop icons can be hidden in screenshots and recordings; results like recognized text and picked colors pop out of the notch

### 🎬 Screen and Audio Recording

<p align="center">
  <img src="docs/assets/shots/en/record-scene-light.jpg" width="800" alt="Recording: the pink frame marks the area, with a round camera bubble in the corner, a click ring, the ⌘C you pressed and the recording bar below">
</p>

- **Record Screen**: select an area or a whole screen just like a screenshot and press ↩; recording starts after a 3-second countdown by default. Records system audio and the microphone, and can show clicks and keys pressed; a timer runs in the menu bar, and pressing the shortcut again stops and saves. Trim recordings right in the app (Trim… on a video card, the Clothesline or in Screenshot History; the trimmed copy is saved next to the original, which stays untouched) or share them directly
- **Record as GIF**: a GIF switch at the start of the recording bar; with it on there’s no sound and recording stops at 1 minute, then it turns into a GIF automatically and only the GIF is kept
- **Record Audio**: a control bar comes up first so you can choose the source (microphone, system audio or both) before starting, with live levels; saved as m4a
- **Choose the microphone**: Settings › Recording › Microphone is shared by screen and audio recording, and the timer shows which microphone is in use; if the chosen one isn’t connected, the system input is used and you’re told
- **Camera bubble**: click the camera button on the recording bar to show yourself in a round bubble (small, medium or large) that you can drag anywhere; it’s recorded along with the screen and can be turned on or off while recording. Needs camera access the first time
- **Pause and resume**: screen and audio recordings can both be paused; while paused nothing is recorded and the microphone is released, the timer doesn’t count the pause, and stopping joins everything into one file. Pause / Resume Recording can be given a shortcut in Settings › Shortcuts
- The finished video card waits in a corner of the screen: copy it, drag it away, **convert it to GIF** or compress it; frame rate, quality and H.264 / HEVC are in Settings › Recording

### ⚙️ Settings

<p align="center">
  <img src="docs/images/en/settings.png" width="720" alt="Settings window: a searchable sidebar, with language, appearance and accent color on the right">
  <br><br>
  <img src="docs/images/en/plugins.png" width="49%" align="top" alt="Plugins page: added ones at the top, the rest grouped by purpose">
  <img src="docs/images/en/sync.png" width="49%" align="top" alt="Sync settings: a folder, plus a switch for each kind of data">
  <br><br>
  <img src="docs/images/en/shortcuts.png" width="600" alt="Shortcut cheat sheet: features on the left, screenshot keys on the right">
</p>

Appearance (Auto / Light / Dark), 8 accent colors, launch at login, permission status and recording global shortcuts are all in the Settings window, whose sidebar is grouped by feature: each page shows what you use most, groups open on their own page, rarely changed options are under Advanced…, and details are behind the ⓘ that appears when you point at a row. Search in the sidebar takes you straight to a setting (everyday wording, pinyin and initials work too). Feature pages have a main switch in the header, and styles are picked from small pictures. A shortcut can also be a double press of ⌘, ⌥, ⌃ or ⇧, or the middle or side mouse button (optionally with modifiers, in Settings › Shortcuts › Mouse Buttons; needs Accessibility access), and shortcuts can be turned off in specific apps, handing the keys to them. Mouse buttons can also send a shortcut (such as ⌘[ to go back) or do a system action such as Mission Control, Toggle Full Screen or Mute. Home tiles can be hidden, reordered and shown as monochrome icons, clicking the menu bar icon can open Home or show the menu, and the right-click menu lists only the essentials, all in Settings › General › Menu Bar; the menu bar icon can be shown in color or hidden entirely (shortcuts keep working).

- **Features and Plugins**: Settings › General › Features has a switch for each feature; turning one off stops its entry points, shortcuts and background work, and turning it back on brings them back right away. Plugins live on the Plugins page in the sidebar, with the ones you’ve added at the top and the rest grouped by what they’re for; open one you haven’t added to see what it does and what it needs before adding it. First-run setup takes you through both
- **Language**: choose System Language, 简体中文 or English in Settings › General › Language. New installs follow the system; Macs updating from an earlier version stay in Chinese
- **Sync**: choose a folder (iCloud Drive, for example) or connect straight to a WebDAV server (WebDAV from a cloud storage provider, or your own NAS), and settings and shortcuts, snippets and favorites, the Word List, web searches, translation services, Status Screen statuses, Launcher Favorites, notes and reminders sync between Macs, with a switch for each kind; keys don’t sync
- **Backup and export**: a backup is made every day (the latest 7 are kept, and a copy can also go to another folder); settings and data can be exported to a single file and imported again (keys can be included, encrypted)
- **Keyboard Shortcuts**: “Show All Shortcuts…” on each settings page lists them by feature, searchable, opening at the feature you came from
- **Updates and feedback**: the menu bar, the Notch and the About page tell you about new versions with a short summary of what’s new; they download in the background and install when you quit, and you can skip a version; turn on Early Access to get beta builds first, possibly several a day. After an unexpected quit, the next launch asks whether to report it; the About page has View Logs and Export Diagnostics…, which log each step by day and feature, never the content, and save it to the Desktop as a zip. “Report a Problem” exports the diagnostics first, then opens a new GitHub issue with the version and system filled in, and “Copy System Info” copies the version, system and the features you use. Nothing is uploaded automatically

## macOS plugins

These are plugins: add them in Settings › Plugins. A plugin you haven’t added doesn’t appear or run; once added it has entry points, shortcuts and a settings page just like a feature. New installs start with none added; Macs updating from an earlier version keep the ones that were on.

### 🔖 Snippets

<p align="center">
  <img src="docs/images/en/snippets.png" width="720" alt="Snippets: reusable text with notes; the selected one is expanded and contains date placeholders">
</p>

- Keep text you use often as snippets and open them from the clipboard panel, the Launcher (type `sn`) or the global action Snippets (no default shortcut), then pick one to paste. Placeholders such as `{date}`, `{time}`, `{uuid}`, `{clipboard:N}` and `{cursor}` are supported, dates and times can be offset and formatted (`{date+1d}`, `{date-1w:yyyy/MM/dd}`), and `{input:Name}` asks you to fill in a blank before pasting
- **Expand by keyword**: give a snippet a keyword and typing it in any app replaces it with the snippet (`{cursor}` and `{input}` still work, and it works in Notes too). Needs Accessibility access; turn off “Expand snippets by keyword” in Settings › Snippets if you don’t want it
- With Clipboard turned off, snippets and keyword expansion keep working and the panel shows only snippets; snippets are never cleaned up automatically

### 🗒️ Notes

<p align="center">
  <img src="docs/images/en/notes-wall.png" width="720" alt="All Notes: notes in different colors on the wall">
  <br><br>
  <img src="docs/images/en/notes-capture.png" width="600" alt="Quick Note: a small box with three lines">
  <br><br>
  <img src="docs/assets/shots/en/notes-deck-light.jpg" width="360" alt="Notes at the edge of the screen: tabs fanned out next to a preview">
</p>

- **Quick Note** (`⌥N`): a small box pops up over any app; save it as a new note or add it to the end of one you edited recently; ⌘V pastes images. Note Selected Text saves text selected in any app as a note (no default shortcut; it’s in the menu bar and the Launcher)
- **The stack on the screen edge**: a pill sits on the edge of the screen; move the pointer to it and the tabs fan out, click one to write, and you’re back in your app when you’re done; a shortcut can call up the stack too, then ↑↓ to choose and ↩ to open
- **All Notes**: the Note Wall (a masonry of cards) or a list; search, archive and pin, and sort by Recently Modified; select several (⌘A for all) to delete, archive, pin or recolor them at once, undone in one step; deleted notes stay in Recently Deleted for 30 days
- **Floating Notes**: drag a note out and leave it on the desktop; pinned, it stays above other windows and comes back to the same place after a restart
- **Text**: plain text with Markdown styling (headings, lists, quotes, code blocks, links), five task states, text colors, inline images (crop them, choose a width), find within a note, undo and redo, and numbered lists that renumber themselves when you insert or delete a line; pasting from the web or documents keeps links, bold, headings, lists and code (as Markdown), and ⌥⇧⌘V pastes plain text
- Export everything or a single note as Markdown and import it again; works with Clipboard History, the Launcher and Translate Selection; its own database and daily backups

### 🔔 Reminders

<p align="center">
  <img src="docs/images/en/reminders.png" width="720" alt="Reminders settings: a list with the next time each one goes off">
  <br><br>
  <img src="docs/assets/shots/en/reminder-screen.jpg" width="720" alt="Full-screen reminder: the screen dims behind a “rest your eyes” card with a 20-second countdown">
  <br><br>
  <img src="docs/assets/shots/en/island-reminder.png" width="368" alt="The Notch: a reminder with Snooze and Got It buttons">
</p>

- Set a time and the reminder appears on the Notch when it’s due—click “Got It” or “Snooze” (undo within a few seconds if you clicked by mistake); ring once, or repeat every day, every weekday, every week, every month or at an interval
- Each reminder can go full screen, flash the screen border or be read aloud, or switch straight to the Status Screen when it’s due; if you don’t respond it nags again after a while (1–120 minutes), going full screen the third time
- Create one in a sentence from the Launcher: `remind me in 10 min to stretch` (English understands how long and a day and time, such as `tomorrow 9am` or `monday 10:30`; Chinese also understands repeats like every day at 9 or every 45 minutes, and opens the filled-in reminder for you to check); “New Reminder” is in the menu bar and on Home, and can have a shortcut
- Alert sounds can be system sounds, sounds you’ve added or any audio file; reminders sync when sync is on
- **Focus aware**: during any Focus (Do Not Disturb, Sleep, Work or ones you made), a due reminder only shows an icon on the Notch, without popping up or making a sound, and they all come up when the Focus ends (without the Notch plugin they still pop up, just silently). In Settings › Reminders you can have them wait until it ends or ring as usual instead, or choose per Focus with a Focus filter in System Settings; turn on “Ring as usual during a Focus” for an important one. Calls and meetings count as a Focus too (Settings › Reminders › Treat Calls as Focus, on by default), and the hourly chime and event sounds stay quiet

### 💬 Transcribe (macOS 26 and later, Apple silicon)

<p align="center">
  <img src="docs/images/en/transcribe.png" width="720" alt="Transcript window: a meeting recording as timed paragraphs, two of them with translations">
  <br><br>
  <img src="docs/assets/shots/en/island-listening.png" width="371" alt="The Notch: words appear as you speak while holding the key">
</p>

- Turn audio recordings, screen recordings and any audio or video file into text on your Mac—no internet needed, nothing uploaded—saved next to it as a .md file with the same name; transcribe from Finder Menu, recording cards, video cards and Screenshot History, or open a file from the menu bar or drag audio or video into a transcript window
- Timestamped paragraphs: click a time to play from there, and search the transcript; export TXT, Markdown, SRT or VTT; an hour of audio takes about a minute
- An AI service can correct it (changes are marked and can be undone), summarize it, translate it paragraph by paragraph and make bilingual subtitles
- **Live while you record**: see text as you record the screen or audio, with the microphone marked “Me” and system audio “Them”; the transcript is ready next to the recording when you stop, and an AI service can tidy it as you go

- **Hold to Talk** (off by default): turn it on in Settings › Transcribe, then hold the right ⌘ and speak while the text appears on the Notch, and release to paste it into the field with the cursor; it’s saved to clipboard history too. An AI service can fix errors before it’s pasted, and the key can be the right ⌥, ⌃ or ⇧ or a shortcut you record. The microphone is on only while you hold the key

### 🔲 Launchpad (macOS 26 and later)

<p align="center">
  <img src="docs/assets/shots/en/launchpad-light.jpg" width="720" alt="Launchpad: a full-screen grid of app icons">
</p>

- A full-screen grid of app icons over a blurred version of your wallpaper: page through it, and just start typing to search
- Drag to rearrange, drop icons onto each other to make folders, and hold an icon to jiggle and delete apps installed from the App Store
- Opens with a four- or five-finger pinch on the trackpad, following your fingers; a hot corner works too, and Add to Dock… in Settings › Launchpad puts an icon in the Dock that opens it and closes it again
- Hide apps you don’t want to see in Settings › Launchpad › Hidden Apps (they still show up in search), and add a row of frequently used apps at the top, ordered by how often you open them (off by default)
- The first time it opens, pages and folders are arranged the way the system Launchpad had them; it doesn’t appear on macOS 15 (use the system’s own)

### ✋ Status Screen

<p align="center">
  <img src="docs/assets/shots/en/status-screen.jpg" width="720" alt="Status Screen: Be Right Back">
</p>

- One press covers every screen with a notice (“Clean Screen”, “Do Not Touch” and “Be Right Back” come built in) and blocks the keyboard and mouse—for wiping the screen, keeping hands off a Mac that’s running a job, or stepping away from your desk
- Change the notice’s text, icon and style; icons can be any system emoji (animated ones download the first time you use them, about 0.2 MB each). Keep several statuses and pick one with the shortcut before entering
- Hold Esc for 2 seconds (or hold the hint at the bottom of the screen with the mouse) to exit, optionally behind a passcode
- The Clear style keeps the screen visible and blocks only the keyboard (optionally the mouse and trackpad too), with a small capsule at the top that says how to exit; the built-in Clean Keyboard status ends after 5 minutes
- Each status can turn off Show Time, so the notice doesn’t say how long it’s been

### 📐 Window Layout

<p align="center">
  <img src="docs/assets/shots/en/window-layout-light.jpg" width="720" alt="Window Layout: one window fills the left half, two more take the right corners">
</p>

- One shortcut moves the front window to a half, a corner, a third or two-thirds of the screen, maximizes, almost maximizes or centers it, restores it, or moves it to another display
- Comes with a set of shortcuts: `⌃⌥` with the arrow keys for halves, `↩` to maximize, `C` to center, `U` `I` `J` `K` for corners, `D` `F` `G` for thirds, `E` `T` for two-thirds and `⌫` to restore, plus `⌃⌥⌘←` / `→` to change displays; change them all in Settings › Shortcuts
- Works from the menu bar, the Launcher (type “left half” or “maximize”), trackpad gestures and mouse buttons too; with VoiceOver on, the ⌃⌥ shortcuts step aside for it
- Needs Accessibility access

### 🪟 Dock Preview and window switcher

<p align="center">
  <img src="docs/images/en/dock-preview.png" width="560" alt="Dock Preview: thumbnails of one app’s windows">
  <br><br>
  <img src="docs/images/en/window-switcher.png" width="720" alt="Window Switcher: thumbnails of windows from several apps">
</p>

- Hover over an app in the Dock to see thumbnails of all its windows (including minimized, hidden and ones on other desktops); click one to switch to it, or hover and click ✕ to close it
- **Window switcher** (`⌥Tab`): thumbnails of every app’s windows in the middle of the screen, most recently used first. Hold ⌥ and press Tab to move forward, add ⇧ to go back, and release to switch; tap once to return to the previous window. ``⌥` `` shows only the current app’s windows
- In the switcher, W closes, M minimizes, Q quits, H hides, F toggles full screen, 1–9 switch directly and / searches as you type. Appearance & Windows switches to App Icons or a Title List and sets the size, which screen it shows on, grouping by app and apps to leave out; it can also replace the system ⌘Tab (off by default)
- Hovering a minimized window on the right side of the Dock shows a preview of just that window; previews also appear while switching apps with ⌘Tab; how long to wait before showing them is adjustable (0.4 seconds by default); turn off Show When Hovering Icons to use only the switcher
- **Click Icon to Collapse Frontmost App** (off by default): click the frontmost app’s Dock icon to put it away and click again to bring it back; collapse by hiding or minimizing, and with several windows collapse all, only the front one (double-click for all) or none
- Needs Accessibility access; thumbnails need Screen Recording access

### 🗂️ Finder Menu

<p align="center">
  <img src="docs/images/en/finder-menu.png" width="720" alt="Finder Menu settings: a live preview of the menu for an image, and a placement choice for every item">
</p>

- Right-click in Finder: copy paths and names, open with a chosen app, create new files (text, Markdown, document, spreadsheet, presentation, or from the text or image on the clipboard), move or copy to favorite folders and connected USB and external drives, cut and paste, make aliases
- **You choose where items go**: put each item at the top level, inside a Kitty Tools ▸ submenu at the end, or hide it, with only the common ones at the top level by default; Settings › Finder Menu shows a preview of the menu with one row per item, and Show Icons in the Menu can be turned off so our items line up with Finder’s own
- **Cut with ⌘X, move with ⌘V** (off by default, needs Accessibility access): cut and move files in Finder with the keyboard; when nothing is cut, ⌘V pastes as usual
- Compress to zip / 7z / TAR.GZ (TAR.GZ opens on Linux and Windows 11 without extra software; skip things like node_modules, .git and *.log, each common one with its own switch), or TAR.BZ2, TAR.XZ, TAR, DMG and ISO from Other Formats and Options… with a choice of compression level; ZIP and DMG can have a password, and the originals can go to the Trash afterwards. Extract Here (zip, 7z, rar, tar, gz, bz2, xz, cpio, iso, dmg and more, asking for passwords when needed; hold ⌥ for “Extract To…” to choose where; optionally move the archive to the Trash afterwards), with a progress bar on the Notch that can be stopped
- **Copy Text from Image**: right-click images to copy the text in them, or the contents of a QR code; several at once. Images also get Translate Text in Image and Pin to Screen, and a separate Scan QR Code item if you want it (hidden by default)
- **Snap to Grid and Clean Up**: right-click empty space in a folder window or on the desktop to snap icons to the grid and fill them in by name (hold ⌥ to sort by date modified), with Undo on the Notch; the first time, the system asks whether to allow controlling Finder
- Undo “Move To”, “Copy To” and cut and paste from the Notch; when there’s no room next to the file (a read-only disk), put the result in Downloads or choose another place
- Put a “Kitty Tools” button on the Finder toolbar for the same items: in iCloud Drive (including Desktop and Documents synced to iCloud) and cloud storage folders, where the system leaves them out of the context menu, it still works
- Fix garbled file names copied from other computers, copy SHA-256 / MD5 / SHA-1 (compared with a checksum on the clipboard if there is one), toggle hidden files and extensions, delete immediately
- After adding the plugin, follow the prompt to turn on the Finder extension once in System Settings

### 🏝️ Notch

<p align="center">
  <img src="docs/assets/shots/en/island.png" width="49%" align="top" alt="The Notch: a “saved to Desktop” message with Show in Finder and Open buttons">
  <img src="docs/assets/shots/en/island-media.png" width="49%" align="top" alt="The Notch: the song that’s playing, with cover art, progress and controls">
  <br><br>
  <img src="docs/assets/shots/en/island-record.png" width="49%" align="top" alt="The Notch: recording time with Pause and Stop buttons">
  <img src="docs/assets/shots/en/island-event.png" width="49%" align="top" alt="The Notch: a meeting that starts in 8 minutes, with a Join button">
  <br><br>
  <img src="docs/assets/shots/en/island-shelf.png" width="475" alt="The panel behind the notch: quick actions, files on the shelf, a calendar and today’s events">
</p>

Copied, saved, something went wrong—notices grow out of the notch, and hovering over one expands it to show the full text and buttons (“Show in Finder”, “Undo”, “Retry”…). Other apps and scripts can push notices too: turn on Settings › General › Notices from Other Apps (off by default) and open a link such as `kittytools://notify?title=…&body=…` to show one with a title, details and an optional sound; that page has copyable examples for Terminal, Shortcuts and more, the Notch says who sent each one, and Stop Receiving blocks a sender. That part is always there and doesn’t need the plugin. The Notch plugin adds:

- **Show on the main display**: choose Main Display under Settings › Notch › Show On, and external or notch-less screens get a drawn notch in the middle of the menu bar with the same notices, side activities and cards, and Show When Idle keeps it there all the time; with a full-screen app or an auto-hiding menu bar, activities go back to the menu bar
- **File Shelf**: drag files near the notch and let go to drop them in, then open the notch card to open, drag out, share (including AirDrop), remove or clear them (with Undo). Only the file locations are kept, not copies; on displays without a notch, drop on the middle of the menu bar. Turn it off in Settings › Notch › File Shelf
- **Focus**: when a Focus turns on, off or changes, the notch widens for 2 seconds with the Focus’s icon and name on the left (in its own color) and On or Off on the right; while it’s on, its icon stays on the left of the notch, and clicking it opens Focus settings. Focuses you made yourself work too, with no permission needed; optionally play a sound when Sleep turns on, and hold back system notices during a Focus
- **Activities beside the notch**: a timer while recording the screen or audio (click to stop); reminders due within an hour count down, and you can finish them early or snooze them for 5 minutes; compressing, copying, extracting and other tasks longer than 3 seconds shrink to the sides with their progress. On displays without a notch they sit in the menu bar
- **Now Playing** (off by default): artwork and a bouncing level meter beside the notch while music or video plays; open it to drag the progress bar, play/pause, change tracks, set shuffle and repeat and adjust the output volume, all tinted to match the artwork (or your accent color, or white). While Music is playing, click a heart to favorite the song. Swipe left or right with two fingers on the notch to change tracks; while you’re in the app that’s playing, the sides fold away
- **Next Event** (off by default, needs Calendars access): starting 10 minutes before an event, a countdown sits beside the notch; open it for the time and location, and join video meetings in one click; events use their calendar’s color, days with events are marked on the month calendar, and you can choose which calendars to read and play a sound when an event starts—or have it start like a reminder, with a glowing border or full screen and Join and Got It on the card
- **System Notices** (off by default): when you plug in or unplug power, the battery runs low or headphones connect, the notch widens for a few seconds with the battery level; it also pops up when the network drops and comes back. The volume and brightness indicators can move to the notch too; Low Power Mode turning on or off gets a notice, and a low battery shows how long it has left
- **The card that opens from the notch**: a row of quick actions (Take Screenshot, Capture Text, Translate Screenshot, Record Screen, Record Audio, Quick Note) that you can turn off and drag to reorder, plus recent notices and this month’s calendar if you want them. With the pointer on the notch, two fingers down open it too and two fingers up tuck it away; on displays without a notch, use the shortcut
- **More options** (all off by default): an hourly chime and an outline around the Notch; how soon it expands when you hover and the look of the volume and brightness row are adjustable. Notice duration, hiding in full screen and hiding in screenshots and recordings are under Notices in Settings › General and work without the Notch plugin

### 🧹 Menu Bar Tidy

<p align="center">
  <img src="docs/images/en/menubar-tidy.png" width="720" alt="Menu Bar Tidy settings: icons sorted into always shown, hidden and always hidden">
  <br><br>
  <img src="docs/images/en/menubar-panel.png" width="420" alt="Hidden icons in a panel under the menu bar, each with a letter key">
</p>

- Hides other apps’ menu bar icons: its settings page shows three rows of icons (Shown, Hidden and Always Hidden), and dragging an icon to a row moves it; or hold ⌘ and drag right in the menu bar, left of the Kitty icon to hide or right of it to keep visible. New icons can be hidden automatically or ask you first
- Click the arrow next to the Kitty icon, hover, scroll on the menu bar or press a shortcut to show them, and they tuck away again after a while or when you click elsewhere; ⌥-click shows the always-hidden ones too
- Hidden icons can be opened and searched from a panel below the menu bar (a strip or a five-column grid), the Notch and the Launcher (including items in menus you’ve opened)
- Show an app on conditions (when it’s frontmost, the battery is low, charging, offline, in a Focus, in a meeting or with an external display connected), and icons show up by themselves when the microphone or camera starts; group setups into profiles, and use Presentation Mode to keep apps out of sight
- On macOS 27 choose an allow list or flip the switches in System Settings, and system icons such as Wi‑Fi, Battery, Control Center and the clock can be hidden too; on 15–26 it uses dividers. Restore Everything on its settings page undoes it all
- Needs Accessibility access to list other apps’ icons

### ☕ Keep Awake

<p align="center">
  <img src="docs/images/en/keep-awake.png" width="720" alt="Keep Awake settings: start now, keep the display on, or follow a schedule">
</p>

- Keeps your Mac awake indefinitely, for a few hours or until a set time; turn it on from the menu bar, Home, a shortcut or the Launcher (`awake 2h`)
- Keep the display on too, or only prevent system sleep and let the display turn off; or turn it on automatically on a schedule (weekdays 9:00–18:00, for example) or while apps you choose are open
- While you’ve turned it on, it sits beside the notch; click to stop it. It also stops when you lock the screen, when Low Power Mode is on while running on battery, or when the battery drops below a set level (20% by default); turn this off under Auto Stop

### 🖱️ Smooth Scrolling

<p align="center">
  <img src="docs/images/en/smooth-scroll.png" width="720" alt="Smooth Scrolling settings: smoothness, distance, modifier keys and direction">
</p>

- A regular mouse wheel glides like a trackpad, with adjustable glide time and distance per notch, and high-resolution wheels glide even when spinning freely; reverse the mouse on its own (the Magic Mouse too) while the trackpad stays the same
- Hold ⌥ to scroll without smoothing for a moment, or ⇧ to scroll sideways, or set ⌥ or ⌃ to scroll 4× faster or slower; games, virtual machines and remote desktops are left alone automatically, and you can add other apps
- **Scroll wheel at screen edges**: with the pointer pushed against a screen edge, each notch of the wheel changes brightness or volume, and rolling it away from you turns it up; choose for each edge in Settings › Smooth Scrolling › Scroll Wheel at Screen Edges (all off by default)
- Needs Accessibility access

### ⌨️ App Shortcuts

<p align="center">
  <img src="docs/images/en/app-shortcuts.png" width="718" alt="App Shortcuts panel: Finder’s shortcuts grouped by menu">
</p>

- Hold ⌘ on its own for a moment in any app (or ⌥, ⌃ or ⇧, held for 0.6–2 seconds as you choose) to see every shortcut in its menus: grouped by menu in columns that run on, with the shortcuts lined up in one column and the system’s Move & Resize items folded into one row you can expand; a shortcut can open it too
- Once it’s up, keep holding ⌘ and also hold ⇧, ⌥, ⌃ or 🌐 to highlight only the shortcuts that use those keys
- Press another key while holding and it goes to the app as usual; click a row to run it, or click the search field to keep the list open and type to search
- Needs Accessibility access

### 🔀 Key Remapping

<p align="center">
  <img src="docs/images/en/key-remapping.png" width="720" alt="Key Remapping settings: four rules for one keyboard, such as Caps Lock to Esc">
</p>

- Set system-level key mappings for one specific keyboard: F1–F24, Caps Lock, the left and right modifier keys, letters and numbers, arrow keys, the keypad and media keys can all be remapped, including to 🌐 Globe / Fn (say, to give an external keyboard a Fn key), Mission Control, Spotlight, Dictation and Do Not Disturb
- The system does the mapping, so your keystrokes aren’t watched; mappings come back after the keyboard reconnects or your Mac wakes, and removing the plugin undoes the rules it wrote
- Remapping letters, numbers and similar keys needs Input Monitoring access (the system requires it)

### 👆 Trackpad Gestures

<p align="center">
  <img src="docs/images/en/trackpad-gestures.png" width="720" alt="Trackpad Gestures settings: what taps, double-taps and holds with three, four or five fingers do">
</p>

- Tap, double-tap or hold with three, four or five fingers, or tap or double-tap a corner of the trackpad with one finger, to run a feature, a Launcher command, a keyboard shortcut or a system action (mute, system screenshot, toggle full screen, Mission Control); each one can be limited to a single app
- Edge Swipes (off by default): slide one finger along an edge to change brightness or volume, switch apps (the switch happens when you lift your finger), or seek in browsers and video players; the pointer stays put while you slide, with four levels of haptics
- Palms resting on the trackpad while typing aren’t taken as a hold, and with Tap to Click on, corners leave clicks to the system. Edge Swipes, sending shortcuts and three- to five-finger clicks need Accessibility access

### 🌙 Bluetooth Sleep (MacBook)

<p align="center">
  <img src="docs/images/en/bluetooth-snooze.png" width="720" alt="Bluetooth Sleep settings: turn off only when the lid closes, turn back on after waking, and when it last ran">
</p>

- Turns Bluetooth off when you close the lid and your Mac sleeps, so a Bluetooth mouse or keyboard won’t wake it in your bag; on waking, only the Bluetooth it turned off comes back on, and the keyboards, mice and trackpads that were connected reconnect one by one
- Stays on while an external display is connected, or turns off every time if you prefer; the system asks for Bluetooth access when you add it

## Default macOS shortcuts

| Feature | Shortcut |
|---|---|
| Clipboard History | `⌥C` |
| Launcher | `⌥Space` |
| Translate Selection | `⌥D` |
| Type to Translate | `⌥T` |
| Translate Screenshot | `⌥S` |
| Take Screenshot | `⌥A` |
| Capture Previous Area | `⌥X` |
| Capture Text (OCR / QR codes) | `⌥O` |
| Record Screen | `⌥R` |
| Quick Note (Notes) | `⌥N` |
| Switch windows (Dock Preview) | `⌥Tab` |
| Move windows (Window Layout) | `⌃⌥` with the arrow keys, `↩`, `C` and more |

Translate and Replace Selection, Record Audio, Pause / Resume Recording, Screenshot History, Clothesline, Pin Clipboard Content, Snippets, Transcribe, New Note, All Notes, New Reminder, Launchpad, Status Screen, Open Notch, Open Home, Keep Awake, App Shortcuts, the notes stack on the screen edge, Paste Next, Scrolling Capture, Pick Color, Close All Pins, Hide / Show All Pins and the Menu Bar Tidy actions (Show Hidden Icons, Switch Menu Bar Profile, Menu Bar Presentation Mode and more) have no shortcut by default—record one in Settings › Shortcuts when you need it. Every shortcut can be changed there, including to a double press of a modifier key, and the middle and side mouse buttons can run an action or Launcher command too (under Mouse Buttons). Shortcuts don’t work while their feature is off or their plugin isn’t added: new installs turn on Clipboard, Launcher, Translate, Screenshot and Recording with no plugins added, so add the matching plugin first for Quick Note, switching windows and moving windows. macOS 15.0 and 15.1 don’t allow shortcuts with only ⌥; on those versions, use a combination with ⌘ or ⌃ (the Shortcuts page tells you).

While another app is taking a password (macOS has Secure Input on), shortcuts that use only ⌥ with a letter, number or symbol can’t fire—macOS doesn’t allow it. They still work if you add ⌃ (press ⌃⌥C for ⌥C); Add ⌃ While Typing a Password in Settings › Shortcuts is on by default. The menu bar icon shows a small orange lock; hover over it to see which app has Secure Input on and what to press. When a browser or password manager leaves it on, click “Turn It Off” in the menu or on the Notch to get ⌥ shortcuts back right away. You can also give a shortcut ⌃ or ⌘, or make it a double press of a modifier (⌥Space isn’t affected).

## Installing the macOS version

**Install with Homebrew** (Apple silicon or Intel):

```bash
brew install --cask yyadnbug/kitty-tools/kitty-tools
```

Continue with step 3 below. The Homebrew version is also not notarized. To update, use the app or run `brew upgrade --cask kitty-tools`. Already installed it by hand? Add `--adopt` to let Homebrew manage it without reinstalling. The Cask lives in its own repository, [homebrew-kitty-tools](https://github.com/YyAdnBug/homebrew-kitty-tools).

**Install manually**:

1. Download `Kitty.Tools_x.y.z_arm64.dmg` from [Releases](https://github.com/YyAdnBug/kitty-tools/releases/latest) (on a Mac with Intel, `_x86_64.dmg`; the `.zip` files and `macos-update.json` are for in-app updates, so you don’t need to download them), or build it yourself as described below.
2. Drag `Kitty Tools.app` into Applications.
3. The app is signed with an Apple Development certificate but not notarized, so macOS blocks it the first time you open it (the message says it was “Not Opened”, not that it’s “damaged”). Go to System Settings › Privacy & Security and click “Open Anyway”. Or run this in Terminal:
   ```bash
   xattr -dr com.apple.quarantine "/Applications/Kitty Tools.app"
   ```
4. Follow first-run setup to grant permissions (it only asks for what the features you picked need):
   - **Accessibility**: pasting back into the app you were using, Translate Selection, replacing the original text, auto-scrolling in Scrolling Capture, showing keys while recording, Dock Preview, detecting elements while capturing, double-pressing modifier keys, mouse button shortcuts, expanding snippets by keyword, moving through the Paste Queue with ⌘V, showing volume and brightness on the notch, Smooth Scrolling, App Shortcuts, Menu Bar Tidy, Window Layout, switching windows, Hold to Talk
   - **Screen Recording**: Screenshot, Translate Screenshot, Capture Text, Scrolling Capture, Record Screen, recording system audio, Dock Preview thumbnails (you may need to reopen the app after granting it)
   - **Microphone**: recording your voice with Record Screen and Record Audio, and Hold to Talk, asked the first time it’s needed
   - **Camera** (optional): asked only when you add the camera to a screen recording
   - **Files and Folders**: requested only when the Launcher searches files
   - **Full Disk Access** (optional): only needed to search Safari bookmarks and history
   - **Calendars** (optional): asked only when you turn on Next Event for the Notch or a meeting condition in Menu Bar Tidy
   - **Bluetooth** (optional): asked only when you add Bluetooth Sleep
   - **Input Monitoring** (optional): only when Key Remapping remaps letters, numbers and similar keys
   - **Automation** (optional): asked the first time you use Snap to Grid and Clean Up in Finder Menu, which controls Finder
   - **Finder extension** (for Finder Menu): after adding the plugin, click “Turn On…” in Settings › Finder Menu and turn it on once in System Settings

You only need to allow it the first time. After that, when a new version is out, the menu bar shows “Update to x.y.z…” and it updates in one click, with no need to allow it again.

> After a new install (or a major macOS update), the system has to prepare a text recognition model for the app before the first recognition, which takes about a minute. The app prepares it in the background once it starts; if you happen to use it before it’s ready, the Notch says it’s preparing the model and how long it has waited. After that, recognition is instant. To make the first recognition faster, turn off “Unload the text recognition model when idle” in Settings › Screenshot › Advanced so the model stays loaded.

## Building the macOS version from source

The code is on the `macos` branch. You need Xcode 26.3 or later and a Mac with Apple silicon; there are no third-party dependencies.

```bash
git clone -b macos https://github.com/YyAdnBug/kitty-tools.git
cd kitty-tools
xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools build
```

- **Signing**: change `DEVELOPMENT_TEAM` in `macos/Config/Base.xcconfig` to your own Team ID.
- **Built-in Zhipu key (optional)**: create `macos/Config/Secrets.xcconfig` (ignored by `.gitignore`, never committed) containing `ZHIPU_BUILTIN_KEY = your Zhipu API key`. It builds fine without it; you’ll just need to enter a key for Zhipu in Settings.
- **Build a DMG**: `macos/build-dmg.sh` (add `ARCH=x86_64` in front for Intel); the output is in `macos/build/`.

```bash
# Unit tests
xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools test

# UI snapshots: renders each screen offscreen (light and dark) as PNG; some of this README’s screenshots come from here
# (add -testLanguage en -testRegion US for the English interface)
TEST_RUNNER_KITTY_SNAPSHOT_DIR=/tmp/kitty-shots xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
  test -only-testing:KittyToolsTests/SnapshotProbeTests
```

## Project structure

On the `macos` branch:

```
macos/
├── KittyTools/          # App/ Shell/ Storage/ Clipboard/ SnippetExpand/ Launcher/ Launchpad/ Translate/ Screenshot/ StatusScreen/ Notes/ Reminders/ DockPreview/ FinderMenu/ KeepAwake/ SmoothScroll/ AppShortcuts/ KeyRemapping/ TrackpadGestures/ BluetoothSnooze/ Transcribe/ MenuBarTidy/ WindowLayout/ Settings/ Resources/
├── KittyToolsFinder/    # Finder extension: only draws the context menu and hands clicks to the app
├── KittyToolsLaunchpad/ # Launchpad’s Dock icon: clicking it asks the app to open Launchpad
├── KittyToolsNowPlaying/ # XPC service for the Notch’s Now Playing: reads what’s playing and sends playback commands for the app
├── KittyToolsTests/     # Unit tests and UI snapshots (Swift Testing)
├── Config/              # xcconfig build settings, Info.plist
├── build-dmg.sh         # Packaging: archive → checks → DMG + zip for in-app updates
├── brand-icons.swift    # Draws the app icon, menu bar icon and DMG background with Core Graphics
└── status-emoji.swift   # Status Screen’s animated emoji: animated PNGs to the HEICS files in the app
icons/                   # Feature icons shared by both versions (SVG) and the script that builds them
```

The interface text is in `macos/KittyTools/Resources/Localizable.xcstrings` (the development language is Simplified Chinese; the Chinese text is the key). How strings are written and the English glossary are in [`macos/TRANSLATION.md`](https://github.com/YyAdnBug/kitty-tools/blob/macos/macos/TRANSLATION.md). Development conventions (in Chinese) are in [AGENTS.md](https://github.com/YyAdnBug/kitty-tools/blob/macos/AGENTS.md) on the `macos` branch, with module specs in [.claude/skills/](https://github.com/YyAdnBug/kitty-tools/tree/macos/.claude/skills). For the Windows version’s structure and conventions, see [windows/AGENTS.md](https://github.com/YyAdnBug/kitty-tools/blob/windows/windows/AGENTS.md) on the `windows` branch.

## Acknowledgments

- The interaction and measurements of Notes draw on [Noty](https://github.com/aimen08/noty) (MIT); all the code was rewritten
- Status Screen’s animated emoji come from [Microsoft Fluent Emoji Animated](https://github.com/microsoft/fluentui-emoji-animated) (MIT)
- Trackpad gesture recognition is adapted from [Trackpad Edges](https://github.com/Jiao77/trackpad-edges) (MIT)
- Window Layout’s placement math is adapted from [Rectangle](https://github.com/rxhanson/Rectangle) (MIT)

## Friends

- [LinuxDo](https://linux.do): a friendly tech community (in Chinese)
