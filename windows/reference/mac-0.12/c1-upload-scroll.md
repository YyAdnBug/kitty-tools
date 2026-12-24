# C1 截图上传、长截图拼接（mac 0.12.0 → Windows）

**怎么读这份**：mac 一律指提交 `f50c5fbe`（= 0.12.0），代码路径省掉 `macos/KittyTools/Screenshot/`（别的文件夹写全）；Windows 指 `claude/win-v47`（d20f762e），路径写全到工程
（`KittyTools/` = App 工程，`KittyTools.Core/` = 纯逻辑）。「更新日志」指 mac `changelog.json` 0.12.0 那 96 条的序号。
mac 的 pt = Windows 的 DIP；↩ = Enter、⌘C = Ctrl+C；「刘海岛」= 顶部胶囊（`Notice`），「钥匙串」= 凭据管理器（`Storage/Credentials.cs`），「这台 Mac」= 这台电脑。

目录：A 长截图拼接（更新日志 61） ｜ B 截图上传（更新日志 3）

---

# A 长截图拼接（更新日志 61）

提交先后：`e40b78d6` 加行签名兜底（旧管线为主）→ `5853b195` 去掉方向预测、误差均值修正 → `e04df658` 覆盖半像素和无重叠误接 → `8193d4e8` 只用有区分度的像素核对（外部 PR #77）→
`338ee063` 准备一帧和接上画布分开、连续段匹配 → `fe598bec` 核对重复行、补接单色块和半像素滚动。终态 `ScrollStitcher.swift`（1188 行）、`ScrollRowSignatures.swift`（180）、`ScrollOverlap.swift`（385）、
会话 `ScrollCapture.swift` 只动两行（`prepare` / `apply`）。

- 更新日志中文：「长截图在稀疏的表格、重复的消息这类内容上更少对不上：原来的比对接不上时，再按每一行的明暗分布找一遍重叠，只在两帧真有重叠时才接上」。
- 英文：「Scrolling Capture loses its place less often on sparse tables and repeated messages: when the usual matching can't line up two frames, it compares each row's light-and-dark pattern to find the overlap, and only joins frames that really overlap」。
- 界面、提示、按键、设置**一样都没变**。变的只有「哪些帧接得上」。

## A1 一帧怎么认位移（`ScrollStitcher.align`）

a = 上一帧（参照帧），b = 新帧；dy > 0 = 往下滚（b 的第 i 行 = a 的第 i + dy 行）。顺序是死的，前一步认了就不走后面的：

| 步 | 名字（日志里的 step） | 0.11.0 有没有 | 说明 |
|---|---|---|---|
| 0 | — | 有 | 帧空、尺寸不对 → 对不上；一行都没变 → 没动 |
| 1 | `rows` 整行哈希投票 | 有 | 认下来的要不要逐像素核对：**票数接近、靠逐段复核挑出来的要**（`needsPixelCheck = checked != nil`） |
| 2 | `stripes` 每 128 像素一段投票 | 有 | 同上 |
| 3 | `runs` 连续段（单色块表格） | **新** | 认了**直接返回**（不核对像素）；说「对不上」的先记着 |
| 4 | — | 有 | 变了的行 < 10%，或有字的行一半以上原地没动 → 没动 |
| 5 | `canvas` 在画布里找回 | 有 | 和上一帧对不上时，拿新帧去整张长图里找它在哪（滚太快以后往回滚一点就接上）。Windows 原来没有，这次补（见 A9） |
| 6 | — | **新** | 画布里也没有、且第 3 步说「对不上」→ 对不上，**后面的都不走** |
| 7 | `fuzzy` 容差投票 | 有 | 要不要核对：`checked != nil || second * 3 >= votes`（第二名有最高票的三分之一就要） |
| 8 | — | 有 | dy == 0 → 没动 |
| 9 | 逐像素核对 `ScrollOverlap.conflicts` | **新** | 第 1、2、5、7 步认下来又要核对的：整个「在动的那一段」（`hint.band`）里有冲突 → 作废 |
| 10 | `sig` 行签名 | **新** | 都没有（或第 9 步作废了）才走 |
| 11 | `half` 半像素混色 | **新** | `sig` 也没有才走 |
| 12 | — | 有 | 都没有 → 对不上 |

- 「在动的那一段」band：两帧之间**至少两段**（16 像素一段的亮度和）变了的第一行到最后一行（输入框里闪的光标只变一段，不算）。
- 用户看到的「对不上」不变；诊断日志一行里多三种步名：`runs`、`sig`、`half`（`sig`、`half` 的票数三个数都写 0）。

## A2 连续段匹配（`runAlignment`，日志 `runs`）

为什么：Chrome 里那种每条记录文字和底色都一样、只有一个 4 像素宽 10 行高的色块不同的表格。色块里各行都一样，超过 8 次就整块不投票；按整条记录滚动时可能只有色块变了、会被当成「画面没动」，所以排在第 4 步前面。

1. band = 第一行哈希变了的行 … 最后一行哈希变了的行（含）。**band 行数 ≥ max(20, 帧高 / 3)**，不够 → 不适用（nil）。
2. 两帧各在 band 里找「连着一样的行」：一段 > 8 行（`maxRepeat`）、不是纯色行的，取它的起点；同一个哈希的起点超过 8 个的整组扔掉。**两帧各要有 ≥ 3 种**，不够 → 不适用。
3. band 去掉头 8 行、尾 8 行，剩下的行里「在本帧出现不超过 8 次的非纯色行」< 6（`minVotes`）→ 两帧都这样才算「几乎全是重复行」，否则 → 不适用（普通页面照旧走原来的）。
4. 最少重叠 = max(20, band 行数 / 3)。两帧同哈希的起点两两相减投票：i ≠ j、band 行数 − |j − i| ≥ 最少重叠。
5. 一个位移要**≥ 4 块、≥ 3 种不同哈希**，而且 band 里重叠的那一截**每一行的哈希都相等**才算成立。
6. **成立的不止一个 → 对不上**（重复图案，不能靠票多、也不能靠滚动方向挑）；**一个都没有 → 对不上**；正好一个 → 就是它（first / last = 重叠那一截的头尾行，不再核对像素）。
7. 日志：votes = 这个位移的票，second = 别的位移里最多的，voters = 新帧里起点的总数。

## A3 逐像素找冲突（`ScrollOverlap.conflicts`）

一列行号的差别会淹没在整页重复的文字里，所以在**全宽**里找「这个位移解释不了的笔画」。返回 true = 有冲突、这个位移不要。

- 范围：band 在这个位移下的重叠部分，**头尾各缩一行**（平滑会混进表头）；空的 → 没有冲突。
- gap = max(8, 重叠行数 / 5)：两处冲突要隔开这么多行才算（光标闪一下不否决）。
- 每一行从左到右比**比较的列**：
  1. 两边 RGB 差的和 ≤ 24 → 一样；
  2. 两边在自己那一行都**原地没动**（a 的这点 = b 同一位置、b 的这点 = a 同一位置）→ 不算（侧栏）；
  3. 半像素：b 的点和「a 这行与上一行的中点」「a 这行与下一行的中点」，或 a 的点和「b 这行与上一行 / 下一行的中点」，任一个差 ≤ 24 → 不算（中点是整数除 2、向下）；
  4. **这一列原地变过的行没超过 band 行数 / 20** → 不算（框进来的浮动滚动条：滑块只挪几行；每列只算一次、记着）；
  5. 剩下的算一点；**一行里凑满 2 点**才算这一行有冲突，接着看下一行。
- 有了第一处冲突，隔 gap 行以后又有一处 → true。

## A4 行签名（`ScrollRowSignatures.swift`）

- 每行 16 个分区、每分区 8 个采样点，共 128 点。x0 = min(4, max(1, 比较列数 / 16))，span = max(16, 比较列数 − x0)，第 i 点的列 = min(比较列数 − 1, x0 + span × (2i + 1) / 256)（整数除）。
- 一点的亮度 l = R + 2G + B；色度 = (R − B) + (G − B)。分区亮度 / 色度 = 8 点的和 `>> 3`（算术右移）。
- 行梯度 = 相邻两个采样点亮度差绝对值之和 / 127（跨分区连着算、每行从头开始）。
- 三样都再**纵向 [1, 2, 1] `>> 2`** 平滑（首行、末行夹到自己）。
- `maskedDiff`（两行差多少，越小越像）= Σ(在动的分区) min((|亮度差| + |色度差|) / 3, 48) / max(1, 分区数) + min(|梯度差| >> 1, 24)。`fullDiff` = 16 个分区全算。
- `changedPartitions`：亮度差 > 10 或色度差 > 10 的分区数。
- `detectActiveBands(workTop, workBottom)`：一个分区里亮度差或色度差 > 9 的行 ≥ max(4, 行数 × 4 / 100) → 在动；一个都没有 → 当全在动（0xFFFF，16）。
- `detectStaticMargins`：从头 / 从尾数「没动」的行，最多 帧高 × 30 / 100；一行没变的分区 = 0，或 = 1 且 fullDiff ≤ 30（光标）→ 接着数，否则停。
- mac 每一帧都算签名（在主线程外的 `prepare` 里）；结果和「用到才算」一样。

## A5 签名兜底找位移（`ScrollOverlap.matchDisplacement`，日志 `sig`）

1. 工作区：头 = min(高 × 32 / 100, 不动的头几行)，尾 = 高 − min(高 × 32 / 100, 不动的尾几行)；工作区 < 32 行 → 不认。
2. **最少重叠 = max(20, 高 × 25 / 100)**；最大位移 = 工作区行数 − 最少重叠，< 2 → 不认。
3. `score1D(dy, 每几行取一行)`：重叠 = [max(头, 头 − dy), min(尾, 尾 − dy))，不到最少重叠 → 无效。跳过两帧的第 0 行和最后一行。每行的 maskedDiff 加权平均：两帧有一帧这行梯度 ≥ 3 → 权重 4，否则 0.18；
   梯度 ≥ 3 的行不到 3 行（隔 3 行以上取样时不到 2 行）→ 无效。最后 × (1 + |dy| / (工作区行数 × 10))。
4. 粗扫 −最大…+最大每一个位移，隔 max(3, (工作区 − |dy|) / 96) 行取一行、**步长取奇数**（`| 1`）；按（分数，|dy|）从小到大、互相隔 ≥ 8 留 8 个。
5. 每个候选 ±3 逐行精扫，取分数最小的；≤ 20.0、和已留的隔 > 2 才留。没有 → 不认。
6. 留下的每个再连 ±1 一起：先 `conflicts`（band = 工作区）有冲突的扔掉；再 `verify2D(a, b, dy)`，不认就倒过来 `verify2D(b, a, −dy)`（混色可能在任一帧）。每个位移留误差最小的，同时记它逐行的签名分数。
7. 最好的 = 按（误差，签名分数，位移）最小；**误差 > 14 → 不认**；离它 > 2 行的别的位移里误差最小的 ≤ 最好的 + 1.5 → **分不清，不认**（不靠预测、不按位移大小挑）。
8. 认下来：重叠 = [max(0, −dy), min(高, 高 − dy))；first / last = 重叠里 maskedDiff ≤ 12 的头一行 / 末一行（一行都没有 = 整个重叠）。
9. 外面：dy == 0 不认；日志 `sig` 的三个数都是 0。

`verify2D`（返回平均每通道误差，证据不够返回 nil）：

- 重叠（工作区里的）< 16 行 → nil。
- 取列：在动的每个分区里**每 2 个像素取一点**（lo = x0 + span × b / 16，hi = min(比较列数, x0 + span × (b + 1) / 16)）；一个都没有 → 30% / 50% / 70% 三列。
- 取行：两帧有一帧梯度 ≥ 2 的行；没有 → nil；多于 52 行均匀取 52 行（第 k 个 = 行表[(int)(k × 行数 / 52.0)]）。
- 一点的误差：e0 = 三通道差的和；≤ 2 就用它，否则 = min(e0, 和「a 这行与下一行的中点」的差 + 2, 和 a 上一行的差 + 3, 和 a 下一行的差 + 3)（中点 `>> 1`，上下行夹到首末行）；记 min(255, err / 3)。
- **有区分度的点**：任一帧里这点落在笔画 / 色块的边上（和左邻或右邻的三通道和差 > 24，边上夹到自己）。它们里 err < 3 的算吻合。
- 包络：有字的行（跳过 a 的第 0 行和最后一行）里，b 每个在动分区的亮度要落在 a 这一行和上下两行的最小、最大之间，超出的加起来 ≤ 在动分区数 × 6 → 这行过。**数到的 ≥ 3 行、过的 ≥ 三分之二**，否则 nil。
- **有区分度的点 ≥ 8 个、吻合的 ≥ 九成**，否则 nil。只看它们：大片一样的底色（白、#F9F9F9、深色都一样）在哪个位移都相同，算进分母会把错的放过。
- 返回：误差从小到大取前 85%（至少 1 个）的平均。

## A6 半像素核对（`halfPixelMatch`，日志 `half`）

为什么：网页停在半个像素上时整帧是相邻两行的平均；重叠很少（不到四分之一屏）或内容太重复时签名认不出来，但混色是**逐字节**的，可以整段核对。

1. 最少 = max(20, 高 / 6)；head / last = 第一行 / 最后一行哈希变了的行；last − head + 1 ≤ 最少 → 不认。band 高 = last − head + 1。
2. 「独一行」= 有字（`ink`）且在本帧「出现不超过 8 次的非纯色行」表里正好 1 次。
3. 两个方向各试一遍：（上 = a，下 = b，符号 +1）、（上 = b，下 = a，符号 −1）。探针 = 「下」那一帧 [head, last) 里第一个独一行；没有 → 这个方向不试。
4. 重叠长 length 从 max(最少, 探针 − head + 2) 到 band 高 − 1；shift = band 高 − length。每个 length 试两种：混色在「下」（上第 y+shift 行与它下一行的平均 = 下第 y 行）、混色在「上」（下第 y 行与它下一行的平均 = 上第 y+shift 行）。
   - 先拿探针那一行的分段亮度和排除：每段 |两行之和 − 2 × 混色| ≤ 4 × 16，有一段超了就不试。
   - 再逐字节：**比较的列、四个通道都比**，|两行之和 − 2 × 混色| ≤ 1（和为奇数时向上向下取整都行），[head, head + length − 1) 每一行都要过（最后一行可能缺下一行）。
   - 证据：这些行里两帧都是独一行、且两边哈希不同的 ≥ 6 行，首尾相隔 ≥ length / 2。
5. 找到两个**不同**的位移 → 不认；一样的（两种混法都过）没关系。dy = shift × 符号；first = head + max(0, −dy)，last = last − max(0, dy)。

## A7 准备一帧和接上画布分开（`prepare` / `apply`）

- `prepare(image, heading)`：主线程外，算帧 + 找位移（A1 全部），**只读画布**，交回 `Prepared { frame, alignment（没动 / 对不上 / 位移）, attempts }`。
- `apply(prepared)`：主线程，把找到的位移接上画布，一帧接一帧按截的先后来；重取第一帧用 `restart(from: prepared.frame)`。
- 会话：上一帧截完就开截下一帧，和这一帧的 `prepare` 叠着做；`prepare` 回来时长截图已经结束 → 不接（画布不动）。
- 用户看得见的：整屏选区「彻底对不上」那种最慢的一帧（容差 + 签名 + 半像素）不再卡界面。

## A8 不变的

mac 这几个提交没动的：接画布的规矩（页脚宁大勿小、吸顶栏、纯色截断行）、自动滚动、抓帧间隔、面板、键、文案、日志只记数（一次最多 40 帧）、`ScrollBand`（在动的那一块）。

## A9 Windows 原来就和 mac 不一样的（独立复查后都照 mac 改了）

mac 早就这样、不在上面那几个提交里，第一遍写规格时当成「照旧」；代码在 `ScrollStitcher.relocate`、`apply` 和 `ScrollCapture.swift`，逐条对照见 `PLAN-v51.md` §1 后半张表和 §7 的 A11、A12。

- **两个方向都能接**：往哪头接看这一帧落在长图的哪里（超出上沿往上接，超出下沿往下接，都没超出只挪位置）。Windows 原来一轮只往一个方向接（S 往下、Shift + S 往上），反方向的位移照对不上算。
  手动滚时 `heading` 传 0（几个位移一模一样时不挑），自动滚动才传 ±1，自动滚动的方向跟着长图正在长的那头。
- **第 5 步 `canvas` 找回**：每 128 像素一段投票；票数 ≥ 6、≥ 第二名的 2 倍、占重叠里有内容的段一半以上、占新帧全部投票段的四分之一以上才认；找到的位移是 0 算没动。
- **回弹**：往下接过又往回滚时，长图比这一帧多出来的行全是纯色才去掉（末尾和这一帧一样的页脚跟着换），有字的一行都不少；往上的对称。
- **到最长**：接上以后会超过 30000 行或 4000 万像素（宽选区先到它）的那一帧整帧不接，自动滚动停下，等用户选。Windows 原来截断、自己拷贝。

## A10 单测和期望值

`ScrollStitcherRewriteTests.swift`（样张：宽 160 × 高 200、吸顶表头 24 行、右边 8 列不比；页 4000 行）：

- **斑马表 `makePage(blockWidth)`**：底 255；每 16 行一条记录 r = y / 16；y % 16 < 2 → 整行 244；y % 16 == 0 → x 从 4 到 宽 − 8 − 4、x % 3 == 0 的点 210；y % 16 在 4..<12 → 色块：cx = 8 + (r × 37) % (宽 − 8 − blockWidth − 10)，
  底色 40 + (r × 53) % 160，每列一个 SplitMix64 随机数（种子 r × 7919 + 99）% 41 − 20 加上去、夹 0…255，8 行同一列同一个值。
- **旧噪声表 `makeNoisyPage`**：同上，但随机数全页一个种子 99、**每行每列各取一个**，cx = 8 + (r × 37) % (宽 − 8 − 90)。灰底版：把 255 换成 249。
- **一帧 `frame(at: offset)`**：offset 带 .5 时每行是相邻两行的平均（整数除 2）；头 24 行填 60；第 8..<14 行、x 10..<60、(x × 7 + y) % 5 == 0 的点 230。

| 用例 | 期望 |
|---|---|
| `stitchesZebraTableExactly` 0 → 32, 64, 96, 128, 160, 192 | 都接上；长图表头以下比较的列逐字节 = 页面 |
| `stitchesZebraTableAtHalfPixels` 41.5, 83, 124.5, 166, 207.5, 249, 290.5, 332, 373.5 | 都接上、每次长出 > 0；总高和 373 + 200 差 ≤ 3 |
| `rejectsDisjointZebraFrames` 0 → 764.5、0 → 1828.5 | 对不上，高不变 |
| `stitchesZebraTableAcrossHalfRecord` 0 → 113.5 | 接上，位移 113…114 |
| `noisyZebraTableAcrossHalfRecordUsesSignature` 噪声表 0 → 113.5 | `prepare` 之后画布高还是 200；`apply` 接上，位移 113…114，最后一步是 `sig` |
| `shortHalfPixelOverlap` 噪声表 136 行 × {往下, 往上} × {混色在前帧, 后帧} | 长出 136，位移 ±136，最后一步 `half` |
| `halfPixelAtBottomOfTable` 高 880：5688.5 ↔ 5856 | 长出 168，位移 ±168，`half`。样张：80 行以下 line = row % 64，16..<48 有字，x < 32 时 number = row / 64、否则 0，(11x + 3line + 7number) % 23 < 9 → 30 + line % 16，否则 250；混色整数除 2 |
| `rejectsInconsistentHalfPixelOverlap` 噪声表 0 → 136.5，第 (24 + 34) 行、x = 160 − 8 − 1 的 B 异或 128 | 对不上、高不变；换回原样 → 长出 136 |
| `stitchesNarrowZebraTableAtHalfPixels`（色块宽 16，同上九步） | 都接上，总高差 ≤ 3 |
| `narrowSignatureRejectsDisjointFrames` 764.5, 997.5, 1009.5, 1828.5, 2780.5 | `matchDisplacement` = nil |
| `grayNarrowSignatureRejectsDisjointFrames` / `grayNarrowRejectsDisjointFrames` 1733.5, 1735.5 | nil / 对不上、高不变 |
| `narrowSignatureSweepRejectsDisjointFrames` 220.5 起每 40 到 3600 | 全是 nil |
| `rejectsFalseFuzzyLead` 色块宽 16：272.5, 2544.5, 2576.5 | 对不上、高不变 |
| `stitchesSingleChipRows` 单色块表：0 → 259 | 对不上、高不变；接着 80, 0, 37, 69, 37, 0, 80 每步都接上、位移 = 差值；长图 = 第 0 帧 + 第 80 帧的末 80 行，逐字节 |
| `rejectsAmbiguousChipPattern` 周期 3：0 → 11，heading 1 | 对不上、高不变 |
| `rejectsDifferentGlyphsWithIdenticalBrightness` 宽 640：左 24 列的笔画从 8..<14 挪到 0..<6，0 → 9 | 对不上、高不变、位移 0；不挪的 0 → 9（heading 1）长出 9 |
| `checksNarrowColumnAcrossWideTable` 宽 1024、列 32 / 901，0 → 41.5 | 不改那一列：正向 41…42、反向 −42…−41；改了 → 两个方向都 nil |

单色块表 `chipFrame(offset)`：row = y − 24 + offset，第 row / 16 条的颜色号 = 表 [1,2,3,4,5,1,6,7,0,3,2,3,4,1,2,2,4,2,7,0,6,2,4,5,6,3,0,4,7,7,2,6]（周期版 = (row / 16) % 3）；row % 16 < 10 → x 8..<12 的 **B** = 20 + 30 × 颜色号；
否则 x 24..<140、(7x + row % 16) % 13 < 4 → 36。

`ScrollStitcherTests.swift` 这次改过的：`framesPreparedOffMainStitchTheSame`（起点 100，依次 103, 140, 140, 230, 90, 330, 470, 1200：先准备再接 = 直接接，长图逐字节一样；宽度不对的帧 `prepare` 出来没有帧、接上去是对不上）。

---

# B 截图上传（更新日志 3）

提交：`dbb19d76`（做出来）→ `54bf88ba`（独立审查补的：几张一起传、跳转不跟、换了服务器或用户名旧密码不沿用、地址里不许带用户名密码、剪贴板动过就不覆盖、钟差太多给「重试」）。
终态 `ShotUpload.swift`（803 行）、`Settings/ShotUploadForm.swift`（320）、`Settings/ScreenshotTab.swift` 495–577、`Storage/WebDAV.swift`；拍板 `macos/PLAN.md` 5137 起（U1–U3）；手测 `macos/HANDTEST.md` 4161 起 1–16。

- 更新日志中文：「截图能传到自己的 S3 兼容存储（AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、MinIO……）或 WebDAV，并把链接拷进剪贴板：在缩略图、晾衣绳、截图历史、钉图上右键「上传并拷贝链接」；设置 › 截图 › 上传 里填好传到哪，还能打开「截完自动上传」」（整句以 `changelog.json` 第 10 行为准）。

## B1 传到哪、两套配置

| 名字 | 字段 | 说明 |
|---|---|---|
| `Service` | `s3` / `webdav` | 标题「S3 兼容存储」/「WebDAV」；没存过、认不出来 = `s3` |
| `S3` | `endpoint` `region` `bucket` `accessKeyID` `prefix` `publicURL` `pathStyle` | 接入地址只取协议 + 主机 + 端口（`origin`）；存储桶、Access Key ID 去两头空白；区域没填 = `us-east-1`；`isComplete` = 接入地址认得出 + 存储桶非空 + Access Key ID 非空 |
| `DAV` | `address` `user` `folder` `publicURL` | 文件夹网址 = `WebDAV.folder(address, folder)`；`isComplete` = 网址认得出 + 用户名非空 |

- 两套**各存各的**，换「传到哪」不丢另一套。JSON 存在偏好里；**缺的键按默认读**（以后加字段，旧的照样读得出来）；整段读不出来 = 空的。
- 偏好键：`shotUploadService`、`shotUploadS3`、`shotUploadWebDAV`、`shotUploadAuto` 是这台电脑自己的（不注册默认值 → 不导出、不同步：别人给的文件不该能把截图改发到他的服务器、替你打开自动上传）；`shotUploadFormat`（默认 `url`）跟着导出和同步。
- 密钥只进钥匙串：`shotUpload.s3.secret`、`shotUpload.webdav.password`。
- 「传到哪」一句话（`destination`）：S3「存储桶 · 主机」；WebDAV「主机/文件夹」（路径解码、去两头的 /，空的只有主机）；没填全 = 没有。**不看钥匙串**（设置页、截图自检不碰它；表单不填密钥存不了，缺了上传时再说）。
- 要传时拼出来的一份（`target`）：选的那一种填全了 **且** 钥匙串里有非空的密钥，否则没有。

### 路径风格（`usesPathStyle`，同 AWS SDK）
勾了就是；没勾时下面两种也自动按路径风格（虚拟主机拼不成）：接入地址的主机是 IP（带「:」的 IPv6，或整个只有数字和点）；存储桶名带点 **且** 走 https（`my.bucket.s3…` 对不上 `*.s3…` 的通配证书）。

### 存之前收拾（`normalized`）
S3：接入地址只留协议、主机、端口；公开访问地址去掉用户名密码、查询、片段和末尾的 /（认不出来的存空）；区域、存储桶、Access Key ID 去空白；前缀拆段再用 / 接起来。
WebDAV：地址去掉用户名密码、查询、片段（**路径连末尾的 / 留着**；认不出来的原样）；公开访问地址同上；用户名、文件夹去空白。

### 存着的 WebDAV 密码给谁接着用（`sameAccount`）
用户名一样 **且** 是同一个服务器（`WebDAV.sameServer`：主机不分大小写一样；协议一样时端口也一样，没写按 80 / 443；**存的是 http、改成 https 算同一个，反过来不算**）。换了文件夹不影响。S3 的 Secret 只用来签名、不出网，换接入地址照样能用。

## B2 地址（纯函数）

| 函数 | 做什么 |
|---|---|
| `hasCredentials(text)` | 没写协议先补 `https://`；有用户名或密码 = 真 |
| `stripped(text)` | 去两头空白；去掉用户名密码、查询、片段，别的留着；没有主机的原样 |
| `base(text)` | 去空白，空的没有；没写 `://` 补 `https://`；只认 http / https、要有主机；去掉用户名密码、查询、片段；**去掉路径末尾的 /** |
| `origin(text)` | `base` 再去掉路径 |
| `folders(prefix)` | 按 / 拆，每段去空白，去掉空的、`.`、`..` |
| `objectKey(prefix, date, ext, 时区, tag)` | 前缀的几段 + 年 + 两位月 + 两位日 + `时分秒-<tag>.<ext>`，本地时区、公历 |
| `randomTag()` | 6 位 `[a-z0-9]` |
| `encoded(key)` | 每段只留 `A–Z a–z 0–9 - . _ ~`，别的 UTF-8 逐字节 `%XX`（大写），段之间 / |
| `requestURL(S3, key)` | 路径风格 `接入地址/存储桶/对象名`；虚拟主机 `存储桶.主机/对象名`；端口留着、IPv6 的方括号留着；没有接入地址或存储桶 = 没有 |
| `link(S3, key)` | 填了公开访问地址 = 它 + / + 对象名（对着存储桶的根）；没填 = 请求的地址 |
| `link(DAV, key)` | 填了 = 它 + / + 对象名（对着上传的那个文件夹）；没填 = 文件夹网址 + 对象名 |
| `contentType(ext)` | `png` → `image/png`，`jpg` → `image/jpeg`，别的 `text/plain; charset=utf-8` |

「链接拷贝成」：`url` 网址；`markdown` `![](网址)`；`html` `<img src="网址">`。设置里的例子：`https://…/a.png`、`![](https://…/a.png)`、`<img src="https://…/a.png">`。

## B3 SigV4

- 时间 `yyyyMMddTHHmmssZ`（UTC）。
- 规范请求：`方法\n路径（空的写 /）\n查询\n<头名小写:值去两头空白、中间连着的空白并成一个>\n…\n\n签了哪些头（; 接）\n正文的 SHA-256`；头按名字排。
- 要签的串：`AWS4-HMAC-SHA256\n时间\n日期/区域/服务/aws4_request\n规范请求的 SHA-256`。
- 签名：`AWS4 + Secret` → 日期 → 区域 → 服务 → `aws4_request` 一路 HMAC-SHA256，最后签要签的串，小写十六进制。
- 请求头：`host`（带端口；IPv6 带方括号）只参与签名、不放进请求头；`x-amz-content-sha256`、`x-amz-date`、（有内容类型时）`content-type`、`authorization` = `AWS4-HMAC-SHA256 Credential=<AK>/<范围>, SignedHeaders=<…>, Signature=<…>`。服务名 `s3`。路径用**已经转义过的**那份，不再转一遍。

## B4 传

- S3：一次 `PUT`，2xx 算成；别的读回来的前 4096 字节找 `<Code>…</Code>`（1–64 个字）归类。**跳转一律不跟**：签过名的头不交给别的主机，3xx 原样交回、认成「存储桶不在这个接入地址上」。
- WebDAV：目录 = 文件夹 / 年 / 月 / 日，`makeFolders`（`MKCOL`：2xx、405 算有了；409 = 上级没有，往上找再一级一级往下建），再 `PUT`（内容类型、进度）。
- 不缓存、不存 Cookie；30 秒没动静算超时，整个最多 5 分钟；算哈希、签名、网络都不在主线程。
- 测试连接：往前缀 / 文件夹里写 `kitty-tools-test.txt`（内容 `Kitty Tools`），再试着 `DELETE`，删不掉不管（有的钥匙只给写）。
- 不分片、不后台续传，退出就断了（ponytail）。

### 出错的话和按钮

| 种类 | 话 | 按钮 |
|---|---|---|
| 没填全 / 没密钥 / 地址拼不出来 | 上传的设置不全 | 打开设置 |
| 连不上 | WebDAV 那一套「连不上服务器：…」 | 重试 |
| WebDAV | 它自己的话 | 用户名密码不对、没权限、没这个文件夹、回的东西看不懂、已经有了 → 打开设置；别的 → 重试 |
| 编不出来 | 没能编码这张截图 | 重试（`needsSettings` 是假；编码那一步失败的提示没有按钮） |
| `InvalidAccessKeyId` | 没有这个 Access Key ID | 打开设置 |
| `SignatureDoesNotMatch` | Secret 不对，签名对不上 | 打开设置 |
| `AccessDenied` | 这对密钥没有写这个存储桶的权限 | 打开设置 |
| `NoSuchBucket` | 没有这个存储桶 | 打开设置 |
| `AuthorizationHeaderMalformed` `InvalidRegion` `IllegalLocationConstraintException` | 区域不对 | 打开设置 |
| `PermanentRedirect` `TemporaryRedirect`，或没有 Code 的 3xx | 存储桶不在这个接入地址上，看看区域和路径风格 | 打开设置 |
| `RequestTimeTooSkewed` | 这台 Mac 的时间和服务器差太多（Windows：这台电脑） | 重试 |
| `EntityTooLarge` | 文件太大，服务器不收 | 打开设置 |
| 别的 Code | 服务器拒绝了（HTTP N · Code） | 见下 |
| 没有 Code | 服务器出错（HTTP N） | 见下 |

「打开设置」= 不在 `RequestTimeout, RequestTimeTooSkewed, SlowDown, InternalError, ServiceUnavailable, OperationAborted` 里 **且** 状态码 < 500 **且** 不是 408、429；否则「重试」。
日志只写种类和状态码（`HTTP 403 SignatureDoesNotMatch`、`network`、`webdav HTTP 500`……），不写地址、系统给的原因；成了只写字节数。

## B5 一次上传走什么（`run`）

1. 截图这个功能关着：不做。
2. 没有 `target`：手动点的 → 打开 设置 › 截图 › 上传 的「传到哪」那一行；自动的 → **不替用户开窗口**，警告提示「没能自动上传」+「上传的设置不全，到 设置 › 截图 › 上传 里填」+「打开设置」。
3. 记下剪贴板现在的序号；**最后开始的那次接管提示**（`owner`）。提示「正在上传…」+ 主机名 +「取消」。
4. 换成存出去的格式（和存储同一套：PNG 原样；设置选了 JPG / 1 倍就换），编不出来「上传失败」+「没能编码这张截图」（没有按钮）。
5. 进度：百分比变了才推、是 `owner` 才推；细条 + `主机名 · 37%`。
6. 成了：剪贴板序号**没变** → 写进剪贴板（记进剪贴板历史），「链接已拷贝」+ 网址 + 这张图的小图；**变了** → 不动剪贴板，「已上传」+ 网址 +「拷贝链接」（点了才写、再出「链接已拷贝」）。
7. 取消：是 `owner` 就收起进度提示，别的什么也不出。
8. 没成：「上传失败」+ 原因 +「打开设置」或「重试」（重试 = 同一张图从头再来，算手动的）。

几张一起传：各传各的；提示上是最后开始的那张的进度和取消；前面的不再推进度、结果照常出（多半剪贴板已经被后面那张动过，所以是「已上传」+「拷贝链接」）。被接管的那次没有按钮能取消了（ponytail）。

## B6 入口

「上传并拷贝链接」（`Upload and Copy Link`），截图功能开着时才有，**没配好照样在**（点了打开设置）：

| 哪里 | 位置 |
|---|---|
| 角落的缩略图右键 | 拷贝、存储、共享…、**上传**、改标注、钉图、（存过的）在访达中显示、在历史里看 ｜ 关闭。录屏 / 录音 / GIF 卡没有 |
| 晾衣绳卡片右键 | 改标注、拷贝、存储、共享…、**上传**、钉图…… |
| 截图历史 | 右边那一列「共享…」下面（图标 `icloud.and.arrow.up`）；单张右键同样；只有图片，多选没有 |
| 钉图右键 | 「共享…」后面、放大那一组前面 |

- 历史 / 晾衣绳：没画标注时传存着的原 PNG，画了的合成一张再编；钉图现编一份 PNG（不在主线程）。
- 自动上传（`shotUploadAuto`，默认关）：框选、长截图的**拷贝、存储、另存为**成功之后；刚拼好的长截图进标注后在那里拷贝 / 存储 / 另存为也算；从截图历史改旧图的不传；钉图、识字、截图翻译不传。没配好时不传（那时开关是灰的）。

## B7 设置 › 截图 › 上传

- 主页「截图历史 ›」下面一行「上传 ›」；行尾：「还没设置」/「目的地」/「目的地 · 自动上传」；跟截图功能一起变灰。
- 子页一组三行：
  1. **传到哪**：副标题 = 目的地，没有时「还没设置，点「设置…」填」；ⓘ「S3 兼容存储：AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、七牛、MinIO 都行，填接入地址、存储桶和一对密钥。WebDAV 用单独的一套账号和文件夹，和同步的分开。Secret、密码存在这台 Mac 的钥匙串里；这几样都不跟着导出和同步。」；右边选单（两种）+「设置…」。
  2. **截完自动上传**：副标题「先设置传到哪」/ 开着「截完传到 目的地」/ 关着「拷贝、存储完就传，链接进剪贴板」；ⓘ「截图拷贝、存储、另存为之后自动传上去。传完时剪贴板没被别处改过，链接就替换刚拷的图（开着剪贴板历史时图还在历史里）；改过的话不动剪贴板，刘海岛上给「拷贝链接」。钉图、识字、截图翻译不传。」；没有目的地时开关是灰的。
  3. **链接拷贝成**：副标题是例子；ⓘ「网址可以直接打开；Markdown 和 HTML 贴进文档、网页就是一张图。」；三段：网址 / Markdown / HTML。
  - 组脚注：「截图原样传上去、不加密，拿到链接的人都看得到。」
- 设置搜索（`SettingsIndex`）：`screenshot.uploadService` 词「上传,图床,链接,S3,R2,OSS,COS,七牛,MinIO,WebDAV,存储桶,Access Key」；`screenshot.uploadAuto`「自动上传,上传,图床,链接」；`screenshot.uploadFormat`「链接,网址,Markdown,HTML,图片链接,上传」（键 `shotUploadFormat`；前两个不登记键）。表单里的连接信息不进登记表（同同步的「连接服务器…」）。

### 表单（「设置…」）

| | S3 | WebDAV |
|---|---|---|
| 标题 / 说明 | S3 兼容存储 /「AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、七牛、MinIO 都行。」 | WebDAV /「单独的一套账号和文件夹，和同步用的分开。」 |
| 行（占位） | 接入地址（`https://s3.us-east-1.amazonaws.com`）、区域（us-east-1，R2 填 auto）、存储桶、Access Key ID、Secret（密码框）、路径前缀（`screenshots`）、公开访问地址（可不填，如 `https://img.example.com`）；勾选「用路径风格（主机/存储桶，MinIO 多半要勾）」 | 服务器地址（`https://dav.example.com/dav/`）、文件夹（`Kitty Tools`）、用户名、密码（密码框）、公开访问地址（同左） |
| 没结果时的话 | Secret 存在这台 Mac 的钥匙串里，不跟着导出和同步。填了公开访问地址（自定义域名、CDN，对着存储桶的根），链接就用它拼。 | 密码存在这台 Mac 的钥匙串里。文件夹没有的话上传时新建；公开访问地址对着这个文件夹，不填时链接是 WebDAV 的地址，多半要登录才看得到。 |

- 密钥框占位：存着的能接着用「已存，不改就留空」；存着但换了服务器 / 用户名「换了服务器或用户名，重新填」；没存过什么都不写。
- 按钮：「测试连接」（能存时才点得动；在跑时转圈、框都灰着）、「取消」「存储」。
- 结果：✓「连上了，能写进去」；没成橙字写原因；取消什么也不写。**改了任何一框结果就清掉**。
- 地址不对时橙字（一条）：地址里带用户名密码「地址里别带用户名和密码，填到下面的框里」（接入地址 / 服务器地址和公开访问地址都查）；公开访问地址认不出来「公开访问地址要是 http 或 https 开头的网址」。
- 接入地址 / 服务器地址以 `http://` 开头：橙字「这个地址没加密（http），密钥签名和截图在网上都是明文的」（不拦）。
- 能存 = 填全 + 地址没问题 +（密钥框里有字，或存着的能接着用）。
- 有没有存过密钥只在打开时读一次；密钥框空着点「测试连接」用存着的那个；收起表单就取消在跑的请求；存之前先收拾（`normalized`）；密钥框空着点「存储」不动钥匙串。

## B8 单测（`macos/KittyToolsTests/ShotUploadTests.swift`，13 个，全部照搬）

| 测试 | 期望值 |
|---|---|
| `getVanillaVector` | AKIDEXAMPLE / `wJalrXUtnFEMI/K7MDENG+bPxRfiCYEXAMPLEKEY`、us-east-1、service、2015-08-30 12:36:00 UTC；空正文哈希 `e3b0c442…b855`；规范请求 `GET\n/\n\nhost:example.amazonaws.com\nx-amz-date:20150830T123600Z\n\nhost;x-amz-date\n<空哈希>`，哈希 `bb579772317eb040ac9ed261061d46c1f17a8133879d6129b6e1c25292927e63`；签名 `5fa00fa31553b73ebf1942676e86291e8372ff2a2260956d9b8aae1d763fbf31`；1440938160 → `20150830T123600Z` |
| `s3PutObjectVector` | 正文 `Welcome to Amazon S3.` 哈希 `44ce7dd67c959e0d3524ffac1771dfbba87d2b6b4b4e99e42034a8b803f8b072`；`test$file.text` → `test%24file.text`；签了 `date;host;x-amz-content-sha256;x-amz-date;x-amz-storage-class`；规范请求哈希 `9e0e90d9c76de8fa5b200d8c849cd5b8dc7a3be3951ddb7f6a76b4158342019d`；Secret `wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY` 签名 `98ad721746da40c64f1a55b78f14c238d841ea1380cd77a1b5971af0ece108bd` |
| `signedHeaders` | `http://127.0.0.1:9000/shots/a%20b.png`：没有 host 头；签了 `content-type;host;x-amz-content-sha256;x-amz-date`，host 是 `127.0.0.1:9000` |
| `objectKey` | 1797694212 = 2026-12-19 15:30:12 UTC；` /shots//a/../ ` → `shots, a, 2026, 12, 19, 153012-k3x9q2.png`；空前缀 → `2026, 12, 19, 153012-abcdef.jpg`；tag 6 位小写字母数字；`["截图 1", "a+b"]` → `%E6%88%AA%E5%9B%BE%201/a%2Bb` |
| `s3Links` | `s3.us-east-1.amazonaws.com/ignored?x=1` + 桶 ` pics ` → `https://pics.s3.us-east-1.amazonaws.com/shots/2026/a%20b.png`；MinIO 路径风格 `http://minio.local:9000/pics/shots/2026/a%20b.png`；公开地址 `cdn.example.com/img/` → `https://cdn.example.com/img/shots/2026/a%20b.png`；`ftp://x`、桶是空白 → 不全；空配置没有请求地址 |
| `pathStyleFallbacks` | 带点的桶 + https → `https://s3.example.com/my.pics/a.png`；换成 http → `http://my.pics.s3.example.com/a.png`；`http://192.168.1.9:9000/pics/a.png`；`http://[::1]:9000/pics/a.png`、签的 host 是 `[::1]:9000` |
| `normalizedBeforeStoring` | 见 B1「存之前收拾」的例子：`https://s3.example.com`、`https://cdn.example.com/img`、`auto`、`pics`、`AKID`、`shots/2026`；`https://dav.example.com/dav/`、`me`、`图`、空 |
| `davPasswordStaysWithItsServer` | 换文件夹、http→https 接着用；https→http、换主机、换端口、换用户名、两份都空的不接着用 |
| `decodesMissingKeys` | 缺键按默认；存出去再读回来一样 |
| `davLinks` | `https://dav.example.com/remote.php/dav/Kitty%20Tools/2026/12/19/153012-abcdef.png`；公开地址 `https://img.example.com/` → `https://img.example.com/2026/12/19/153012-abcdef.png`；没写协议、用户名是空白 → 不全 |
| `linkFormats` | 三种样子；`png`、`jpg` 的内容类型 |
| `failures` | `errorCode` 认得出 / 认不出；403 SignatureDoesNotMatch、400 InvalidArgument、WebDAV 密码不对 → 打开设置；503 SlowDown、403 RequestTimeTooSkewed、400 RequestTimeout、连不上、WebDAV 忙 → 重试 |
| `destinationAndTarget` | `pics · s3.example.com`、`dav.example.com/dav/图`；没填全、JSON 坏的没有；没密钥拼不出 target；默认 s3、默认 url |

## B9 只在 mac 上的，不跟

钥匙串的字、刘海岛的样子（Windows 用顶部胶囊）；设置里的演示舞台（mac 自己后来整个删了，`52e34bcd`）；`URLSession` 的委托写法。
