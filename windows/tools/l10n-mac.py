#!/usr/bin/env python3
# 英文界面的字典表（PLAN-v37 A）：在 Mac 上跑，两种用法。
#
# 1. 从 mac 导入（生成 windows/KittyTools.Core/L10n/L10nTable.Mac.cs，提交进仓库；Windows 上不用重新生成，同 pinyin.txt）：
#      python3 windows/tools/l10n-mac.py [--ref origin/macos]
#    读 <ref>:macos/KittyTools/Resources/Localizable.xcstrings（mac 的 String Catalog，中文原文当键、英文译文；git show 取，不用检出）。
#    - 占位符：mac 的 %@ %lld %d（按出现的先后）和 %1$@ %2$lld（按位置）换成 .NET 的 {0} {1}；%% 换成 %。
#      有参数的键里原来的 { } 写成 {{ }}（string.Format 的转义），没参数的原样（L10n.T 不带参数时不过 Format）。
#    - 单复数：mac 的英文一整句分 one / other 的，写成 {k|一个时|别的}（k 是那个数是第几个参数）；一句里几个数各自分的（substitutions）
#      在那个数的位置写 {k|1 item|{k} items}。L10n.Pick 在格式化之前按参数挑（L10n.cs 文件头）。
#    - 显式键（accent.system、action.screenshot 这种 ASCII 的 id：同一个中文、英文不一样的）照样进表，Windows 用 L10n.Id("action.screenshot", "截图")。
#    - 不翻的（shouldTranslate: false、没有英文的）不进表。
#    - 两个 mac 键换成同一个 .NET 键时（「%@ 条」「%lld 条」都是「{0} 条」）：留带 %lld 的那个（它的英文分了单复数），打印出来。
#
# 2. 看某几个目录里的中文抽到哪儿了（给 B–E 抽字用，不写文件）：
#      python3 windows/tools/l10n-mac.py --scan windows/KittyTools/Settings [更多目录或 .cs 文件…] [--list]
#    逐个 .cs 文件找带汉字的字符串字面量（插值的 {expr} 按先后换成 {0} {1}，和 T 的键同一个写法），数：已经包进 T( / L10n.Id( 的、
#    表里（mac 导入的 + Windows 各区的 L10nTable.*.cs）有英文的、两样都不是的；--list 逐条列出没英文的和英文里提到 mac 专有东西的
#    （⌘、Finder、menu bar 这些：对上了 mac 的键也要在自己区的表里另写 Windows 的英文）。注释里的不算；日志、正则里的会算进去，自己跳过。
#
# 3. 漏网检查（PLAN-v37 §5，和单测 L10nTests.SourceStringsHaveEnglish 同一套规则，这台 Mac 没有 dotnet 时先在这里看）：
#      python3 windows/tools/l10n-mac.py --leaks
#    KittyTools、KittyTools.Core 里带汉字、表里没英文的字面量（Log.Info / Warn / Error 那条语句里的、L10n.Id 的中文默认值不算），
#    减去 L10nTests.cs 里 NotTranslated / WholeFiles 放过的，逐条列出来；白名单里一处都用不上的文件也列。没有输出 = 单测会过。
#
# 照 windows/tools/ 里别的生成脚本：只用系统自带的（python3 标准库 + git），输出稳定（按键排序），重跑一遍没变就没有 diff。
import json
import os
import re
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'windows', 'KittyTools.Core', 'L10n', 'L10nTable.Mac.cs')
CATALOG = 'macos/KittyTools/Resources/Localizable.xcstrings'

SPEC = re.compile(r'%(?:(\d+)\$)?(?:(lld|ld|llu|lu|d|u|@)|#@(\w+)@)|%%')
INTEGER = {'lld', 'ld', 'llu', 'lu', 'd', 'u'}
# 英文里这些词说的是 mac 才有的东西：键对上了也要 Windows 自己的英文（--scan --list 标出来）
MAC_ONLY = re.compile(r'⌘|⌥|⌃|⇧|\bMac\b|macOS|Finder|menu bar|Menu Bar|Dock\b|Notch|System Settings|Spotlight|\bOption\b|\bCommand\b|Launchpad|Retina|Trackpad|trackpad')


def specs(text):
    """mac 格式串里的参数：[(位置, 种类)]，位置从 0 起；%% 不算。"""
    found = []
    sequential = 0
    for match in SPEC.finditer(text):
        if match.group(0) == '%%':
            continue
        if match.group(1):
            index = int(match.group(1)) - 1
        else:
            index = sequential
            sequential += 1
        found.append((index, match.group(2) or 'subst'))
    return found


def convert(text, braces, subst=None):
    """mac 格式串 → .NET 复合格式。braces：要不要把原有的 { } 转义（键有参数时要）。subst：substitutions 的名字 → 已经换好的那一段。"""
    out = []
    sequential = 0
    position = 0
    for match in SPEC.finditer(text):
        literal = text[position:match.start()]
        out.append(literal.replace('{', '{{').replace('}', '}}') if braces else literal)
        position = match.end()
        if match.group(0) == '%%':
            out.append('%')
            continue
        if match.group(1):
            index = int(match.group(1)) - 1
        else:
            index = sequential
            sequential += 1
        if match.group(3):
            out.append(subst[match.group(3)])
        else:
            out.append('{%d}' % index)
    literal = text[position:]
    out.append(literal.replace('{', '{{').replace('}', '}}') if braces else literal)
    return ''.join(out)


def plural(index, one, other):
    if one == other:
        return one
    for form in (one, other):
        if '|' in form:
            raise SystemExit('复数的一种写法里有「|」，L10n.Pick 分不开：' + form)
    return '{%d|%s|%s}' % (index, one, other)


def english(key, en, braces):
    """一条的英文（已经换成 .NET 的写法）；None = 不进表。key：有参数的那一份中文（显式键给它的中文默认值）。"""
    if 'stringUnit' in en and 'substitutions' not in en:
        return convert(en['stringUnit']['value'], braces)
    if 'substitutions' in en:
        subst = {}
        for name, part in en['substitutions'].items():
            index = part['argNum'] - 1
            forms = part['variations']['plural']
            def arg(form):
                return convert(forms[form]['stringUnit']['value'].replace('%arg', '\u0000'), braces).replace('\u0000', '{%d}' % index)
            subst[name] = plural(index, arg('one'), arg('other'))
        return convert(en['stringUnit']['value'], braces, subst)
    forms = en.get('variations', {}).get('plural')
    if forms:
        integers = [index for index, kind in specs(key) if kind in INTEGER]
        if not integers:
            # 「1 个」这种只在英文里分单复数、键里却是 %@ 的：按第一个参数
            integers = [0]
        if len(set(integers)) > 1:
            print('注意：整句分单复数、键里有好几个整数，按第一个挑：' + key, file=sys.stderr)
        return plural(integers[0], convert(forms['one']['stringUnit']['value'], braces), convert(forms['other']['stringUnit']['value'], braces))
    return None


def literal(text):
    """C# 普通字符串字面量（换行、引号、反斜杠、C# 当成换行的 U+0085 / U+2028 / U+2029 都转义）。"""
    out = ['"']
    for ch in text:
        code = ord(ch)
        if ch == '\\':
            out.append('\\\\')
        elif ch == '"':
            out.append('\\"')
        elif ch == '\n':
            out.append('\\n')
        elif ch == '\r':
            out.append('\\r')
        elif ch == '\t':
            out.append('\\t')
        elif code < 0x20 or code in (0x7f, 0x85, 0x2028, 0x2029):
            out.append('\\u%04X' % code)
        else:
            out.append(ch)
    out.append('"')
    return ''.join(out)


def load_catalog(ref):
    raw = subprocess.check_output(['git', '-C', ROOT, 'show', '%s:%s' % (ref, CATALOG)])
    commit = subprocess.check_output(['git', '-C', ROOT, 'rev-parse', '--short', ref]).decode().strip()
    return json.loads(raw), commit


def build(catalog):
    table = {}
    origin = {}
    collisions = []
    for key, entry in catalog['strings'].items():
        if entry.get('shouldTranslate') is False:
            continue
        en = entry.get('localizations', {}).get('en')
        if not en:
            continue
        # 显式键（ASCII 的 id）：参数在 mac 的中文默认值里（目录的 zh-Hans 那一份），id 本身没有
        source = key
        if EXPLICIT.fullmatch(key):
            source = entry.get('localizations', {}).get('zh-Hans', {}).get('stringUnit', {}).get('value', key)
        braces = bool(specs(source))
        dotnet_key = key if EXPLICIT.fullmatch(key) else convert(key, braces)
        value = english(source, en, braces)
        if value is None:
            continue
        if dotnet_key in table and table[dotnet_key] != value:
            # 留带整数参数的那个（英文分了单复数）
            keep_new = any(kind in INTEGER for _, kind in specs(key)) and not any(kind in INTEGER for _, kind in specs(origin[dotnet_key]))
            collisions.append((dotnet_key, origin[dotnet_key], key, keep_new))
            if not keep_new:
                continue
        table[dotnet_key] = value
        origin[dotnet_key] = key
    return table, collisions


def generate(ref):
    catalog, commit = load_catalog(ref)
    table, collisions = build(catalog)
    lines = [
        '// 生成的，别手改：python3 windows/tools/l10n-mac.py（PLAN-v37 A）。',
        '// 从 mac 导入的英文：%s（%s）的 %s，%d 条。' % (ref, commit, CATALOG, len(table)),
        '// 键是 mac 的中文原文（或显式键的 id），%@ %lld 换成了 {0} {1}；复数写成 {k|一个时|别的}（L10n.Pick）。',
        '// Windows 自己的说法写在同目录的 L10nTable.<区>.cs 里，同一个键那边的赢（L10n.Build 后加的盖前面的）。',
        'namespace KittyTools.Core;',
        '',
        'public static partial class L10nTable',
        '{',
        '    public static (string Key, string En)[] Mac() =>',
        '    [',
    ]
    for key in sorted(table):
        lines.append('        (%s, %s),' % (literal(key), literal(table[key])))
    lines += ['    ];', '}', '']
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, 'w', encoding='utf-8', newline='\n') as handle:
        handle.write('\n'.join(lines))
    print('写好 %s：%d 条（mac %s）' % (os.path.relpath(OUT, ROOT), len(table), commit))
    for dotnet_key, kept, dropped, keep_new in collisions:
        if keep_new:
            kept, dropped = dropped, kept
        print('  同一个键：%r 留「%s」、丢「%s」' % (dotnet_key, kept, dropped))


# ---- 扫 C# 源码 ----

HAN = re.compile(r'[\u3400-\u9fff\uf900-\ufaff]')
EXPLICIT = re.compile(r'[a-z][A-Za-z0-9]*(?:\.[A-Za-z0-9]+)+')


def csharp_strings(source):
    """(字面量的内容（插值换成 {0}…）, 前面紧挨着的那段代码, 开头在哪) 列表。跳过注释、字符字面量和三引号的原始字符串（整段：SQL、给 AI 的说明这些）。"""
    found = []
    i = 0
    n = len(source)
    while i < n:
        ch = source[i]
        if source.startswith('//', i):
            i = source.find('\n', i)
            i = n if i < 0 else i
            continue
        if source.startswith('/*', i):
            i = source.find('*/', i + 2)
            i = n if i < 0 else i + 2
            continue
        if ch == "'":
            j = i + 1
            while j < n and source[j] != "'":
                j += 2 if source[j] == '\\' else 1
            i = j + 1
            continue
        prefix = ''
        start = i
        while i < n and source[i] in '$@' and len(prefix) < 3:
            prefix += source[i]
            i += 1
        if '@' not in prefix and source.startswith('"""', i):
            j = i
            while j < n and source[j] == '"':
                j += 1
            end = source.find(source[i:j], j)
            i = n if end < 0 else end + j - i
            continue
        if i < n and source[i] == '"':
            text, i = read_string(source, i + 1, '$' in prefix, '@' in prefix)
            found.append((text, source[max(0, start - 40):start], start))
            continue
        i = start + 1 if prefix == '' else i
    return found


def read_string(source, i, interpolated, verbatim):
    out = []
    holes = 0
    n = len(source)
    while i < n:
        ch = source[i]
        if verbatim and ch == '"':
            if source.startswith('""', i):
                out.append('"')
                i += 2
                continue
            break
        if not verbatim and ch == '"':
            break
        if not verbatim and ch == '\\':
            escape = source[i + 1]
            out.append({'n': '\n', 't': '\t', 'r': '\r', '0': '\0'}.get(escape, escape))
            i += 2
            continue
        if interpolated and ch == '{':
            if source.startswith('{{', i):
                out.append('{{')
                i += 2
                continue
            i = skip_hole(source, i + 1)
            out.append('{%d}' % holes)
            holes += 1
            continue
        if interpolated and source.startswith('}}', i):
            out.append('}}')
            i += 2
            continue
        out.append(ch)
        i += 1
    text = ''.join(out)
    if interpolated and holes == 0:
        text = text.replace('{{', '{').replace('}}', '}')
    return text, i + 1


def skip_hole(source, i):
    depth = 0
    n = len(source)
    while i < n:
        ch = source[i]
        if ch == '"':
            verbatim = source[i - 1] == '@'
            _, i = read_string(source, i + 1, source[i - 1] == '$' or source[i - 2:i] in ('$@', '@$'), verbatim)
            continue
        if ch == "'":
            j = i + 1
            while j < n and source[j] != "'":
                j += 2 if source[j] == '\\' else 1
            i = j + 1
            continue
        if ch in '({[':
            depth += 1
        elif ch in ')]':
            depth -= 1
        elif ch == '}':
            if depth == 0:
                return i + 1
            depth -= 1
        i += 1
    return i


WINDOWS_TABLE = re.compile(r'\(\s*("(?:[^"\\]|\\.)*")\s*,\s*("(?:[^"\\]|\\.)*")\s*\)')


def known_table():
    """mac 导入的 + Windows 各区写的（L10nTable.*.cs 里的 ("键", "英文")）。"""
    table = {}
    folder = os.path.dirname(OUT)
    for name in sorted(os.listdir(folder)) if os.path.isdir(folder) else []:
        if not name.startswith('L10nTable.') or not name.endswith('.cs'):
            continue
        with open(os.path.join(folder, name), encoding='utf-8') as handle:
            text = re.sub(r'(?m)^\s*//.*$', '', handle.read())
            for key, value in WINDOWS_TABLE.findall(text):
                table[json.loads(key)] = json.loads(value)
    return table


def scan(paths, listing):
    table = known_table()
    files = []
    for path in paths:
        if os.path.isdir(path):
            for folder, _, names in os.walk(path):
                files += [os.path.join(folder, name) for name in names if name.endswith('.cs') and not name.startswith('L10nTable.')]
        else:
            files.append(path)
    totals = [0, 0, 0, 0]
    for path in sorted(files):
        with open(path, encoding='utf-8-sig') as handle:
            strings = [(text, before) for text, before, _ in csharp_strings(handle.read()) if HAN.search(text)]
        if not strings:
            continue
        wrapped = sum(1 for _, before in strings if re.search(r'(?:\bT|L10n\.Id\([^()]*,)\s*\(?\s*\$?@?$', before.rstrip()))
        known = [text for text, _ in strings if text in table]
        missing = [text for text, _ in strings if text not in table]
        mac_only = sorted({text for text in known if MAC_ONLY.search(table[text])})
        totals[0] += len(strings)
        totals[1] += wrapped
        totals[2] += len(known)
        totals[3] += len(missing)
        print('%s：%d 处中文，包了 %d，有英文 %d，没英文 %d' % (os.path.relpath(path, ROOT), len(strings), wrapped, len(known), len(missing)))
        if listing:
            for text in sorted(set(missing)):
                print('    没英文：' + text.replace('\n', '\\n'))
            for text in mac_only:
                print('    英文是 mac 的说法：%s → %s' % (text.replace('\n', '\\n'), table[text]))
    print('合计：%d 处中文，包了 %d，有英文 %d，没英文 %d' % tuple(totals))


# ---- 漏网检查（规则同 L10nTests.SourceStringsHaveEnglish，白名单从那个文件里读） ----

PUNCTUATION = re.compile(r'[，。；：！？「」、…（）]')
HAN_SHORT = re.compile(r'[\u3400-\u9fff]')  # 同单测的 HanCount（不含兼容汉字区）
LOG_CALL = re.compile(r'\bLog\.(Info|Warn|Error)\(')
ID_DEFAULT = re.compile(r'L10n\.Id\(\s*"[^"\\]*"\s*,\s*$')


def whitelist():
    """L10nTests.cs 里的 NotTranslated（文件 → [(texts, words)]）和 WholeFiles（文件的集合）：按出现的先后读字符串和 true / false。"""
    with open(os.path.join(ROOT, 'windows', 'KittyTools.Tests', 'L10nTests.cs'), encoding='utf-8-sig') as handle:
        source = handle.read()

    def tokens(name):
        start = source.index('[', source.index(name + ' ='))
        found, i, depth = [], start, 0
        while True:
            ch = source[i]
            if ch == '"':
                text, i = read_string(source, i + 1, False, source[i - 1] == '@')
                found.append(text)
                continue
            if source.startswith('true', i) or source.startswith('false', i):
                found.append(source.startswith('true', i))
            depth += {'[': 1, ']': -1}.get(ch, 0)
            if depth == 0:
                return found
            i += 1

    entries = {}
    items = tokens('NotTranslated')
    k = 0
    while k < len(items):
        path, k = items[k], k + 1
        texts = []
        while not isinstance(items[k], bool):
            texts.append(items[k])
            k += 1
        entries.setdefault(path, []).append((texts, items[k]))
        k += 2
    whole = set(tokens('WholeFiles')[0::2])
    return entries, whole


def excused(texts, words, text):
    if any(entry == text or (len(entry) >= 3 and entry in text) for entry in texts):
        return True
    return words and ('(?' in text or (all(len(HAN_SHORT.findall(piece)) <= 6 for piece in text.split(','))
                                       and not PUNCTUATION.search(text)))


def leaks():
    table = known_table()
    entries, whole = whitelist()
    windows = os.path.join(ROOT, 'windows')
    used = set()
    for folder in ('KittyTools', 'KittyTools.Core'):
        for directory, children, names in os.walk(os.path.join(windows, folder)):
            children[:] = sorted(child for child in children if child not in ('obj', 'bin'))
            for name in sorted(names):
                if not name.endswith('.cs') or name.startswith('L10nTable'):
                    continue
                path = os.path.join(directory, name)
                relative = os.path.relpath(path, windows).replace(os.sep, '/')
                with open(path, encoding='utf-8-sig') as handle:
                    source = handle.read()
                for text, _, start in csharp_strings(source):
                    if not HAN_SHORT.search(text) or text in table or ID_DEFAULT.search(source[max(0, start - 80):start]):
                        continue
                    statement = max(source.rfind(';', 0, start), source.rfind('{\n', 0, start), source.rfind('}\n', 0, start))
                    if LOG_CALL.search(source[statement + 1:start]):
                        continue
                    if relative in whole or any(excused(texts, words, text) for texts, words in entries.get(relative, [])):
                        used.add(relative)
                        continue
                    print('%s:%d：%s' % (relative, source.count('\n', 0, start) + 1, text.replace('\r', '\\r').replace('\n', '\\n')))
    for relative in sorted((set(entries) | whole) - used):
        print('%s：白名单里这个文件的条目已经用不上了，删掉' % relative)


def main(argv):
    if '--scan' in argv:
        paths = [arg for arg in argv[argv.index('--scan') + 1:] if not arg.startswith('--')]
        scan(paths, '--list' in argv)
        return
    if '--leaks' in argv:
        leaks()
        return
    ref = argv[argv.index('--ref') + 1] if '--ref' in argv else 'origin/macos'
    generate(ref)


if __name__ == '__main__':
    main(sys.argv[1:])
