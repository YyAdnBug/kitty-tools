#!/usr/bin/env python3
"""从 mac 源码里抽「会动的」和「能操作的」每一处，按 PLAN-v62 的分块各写一份 points/<块>.txt（只读 git，不用检出）。
用法：python3 windows/reference/mac-0.12.1/points.py [mac 提交]。每行：M（动画）/ I（交互） <文件>:<行> <那一行代码>。"""
import os, re, subprocess, sys
REF = sys.argv[1] if len(sys.argv) > 1 else '41cd47d1'
HERE = os.path.dirname(os.path.abspath(__file__))
MOTION = re.compile(r'\.animation\(|withAnimation|\.transition\(|AnyTransition|phaseAnimator|keyframeAnimator|symbolEffect|contentTransition'
    r'|NSAnimationContext|CASpringAnimation|CABasicAnimation|CAKeyframeAnimation|CATransition|matchedGeometryEffect|TimelineView|Spring\(|\.animator\(\)'
    r'|Motion\.|Curve\.|Beat\.|scrollTransition|visualEffect|CADisplayLink|displayLink')
INTER = re.compile(r'onHover|\.onDrag|onDrop|dropDestination|draggable|DragGesture|MagnifyGesture|LongPress|contextMenu|onKeyPress|keyDown|scrollWheel|magnify\(|rightMouse'
    r'|mouseDown|mouseDragged|mouseUp|mouseMoved|mouseEntered|onTapGesture|clickCount|\.help\(|performKeyEquivalent|onExitCommand|onMoveCommand|keyboardShortcut|cancelOperation'
    r'|NSCursor|pointerStyle|Haptics\.|accessibilityAction|onSubmit|case (?:\.)?(?:escape|return|tab|space|delete)')
S = 'Screenshot/'
BLOCKS = {
    'ocr': [S + r'(Redaction|LiveText|OCRTable|TextProof\w*|TextRow|TranslationCard|Scroll\w+|SelectionView\+PickText)\.', r'Translate/(ScreenshotOverlay|ScreenshotTranslat|Overlay)\w*', r'Clipboard/OCR'],
    'pin': [S + r'(Clothesline\w*|FlyCard|HoverKeyPanel|PinPanel|PinPinch|ShotFileName|ShotHistory\w*|ShotShelf|ShotUpload|SharePicker|ScreenshotOutput)\.'],
    'rec': [S + r'(AudioRecorder|InputOverlay|MicrophoneCapture|Record\w+|ScreenRecorder|Video\w+)\.'],
    'shot': [S],
    'island': [r'Shell/(Island|ActivityLink|Ask|Audio|Chime|DisplayBrightness|Headphones|Lyrics|NextEvent|NotifyLink|NowPlaying|OutputVolume|PublicLinks|SystemNotices|MediaKeys|LocalPeer)'],
    'clip': [r'Clipboard/', r'SnippetExpand/', r'Shell/Paster'],
    'launch': [r'Launcher/', r'AppShortcuts/', r'FinderMenu/'],
    'trans': [r'Translate/'],
    'notes': [r'Notes/', r'Storage/Sync'],
    'calm': [r'Reminders/', r'StatusScreen/', r'KeepAwake/', r'BluetoothSnooze/'],
    'settings': [r'Settings/', r'Shell/(LogWindow|WhatsNew|HotKeyRecorder|Feature|Plugin)', r'App/Updater'],
    'input': [r'SmoothScroll/', r'WindowLayout/', r'DockPreview/', r'Shell/', r'App/'],
}
SKIP = re.compile(r'^(Launchpad|MenuBarTidy|TrackpadGestures|Transcribe|KeyRemapping|Resources|Storage)/|Settings/(Launchpad|MenuBar|Trackpad|Transcribe|KeyRemapping|DockPreviewTab)')
out = {b: [] for b in BLOCKS}
root = subprocess.check_output(['git', '-C', HERE, 'rev-parse', '--show-toplevel'], text=True).strip()
files = subprocess.check_output(['git', '-C', root, 'ls-tree', '-r', '--name-only', REF, '--', 'macos/KittyTools'], text=True).split()
for path in files:
    name = path.removeprefix('macos/KittyTools/')
    block = next((b for b, ps in BLOCKS.items() if any(re.match(p, name) for p in ps)), None)
    if not name.endswith('.swift') or SKIP.search(name): continue
    if not block: print('没归块：', name); continue
    text = subprocess.check_output(['git', '-C', root, 'show', f'{REF}:{path}'], text=True)
    for n, line in enumerate(text.split('\n'), 1):
        code = line.strip()
        if code.startswith('//') or code.startswith('import '): continue
        kind = ('M' if MOTION.search(code) else '') + ('I' if INTER.search(code) else '')
        if kind: out[block].append(f'{kind} {name}:{n} {code[:200]}')
for block, rows in out.items():
    with open(os.path.join(HERE, 'points', block + '.txt'), 'w', encoding='utf-8') as f: f.write('\n'.join(rows) + '\n')
    print(f'{block}: 动画 {sum(r[0] == "M" for r in rows)}，交互 {sum("I" in r.split()[0] for r in rows)}')
