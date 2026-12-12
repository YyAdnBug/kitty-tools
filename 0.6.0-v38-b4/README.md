# 0.6.0 PLAN-v38 块 4：截图、晾衣绳（PLAN-v42）

`shot-clothesline-layer`：晾衣绳那一层分层窗口（绳子两段、中间断开，粉色夹子，正在摆的那张卡画在这一层里，透明处是棋盘格）；`shot-clothesline-card`：静止那张卡的小窗（右上「✓」结果角标）。
拿设置窗的截图当图挂上去的（只有我们自己的界面）。核验时这一段抓出了「晾衣绳一收起就崩」，修在 windows `962a3d68`。
`shot-toolbar`（合成的冻结帧）、`shot-card`、`shot-history-*` 是 Release AOT 版。
