# 0.6.0 PLAN-v38 块 6：设置窗（PLAN-v44）

Windows 2026-12-12 核验时拍的，只抓设置窗自己（测试档、假数据）。`settings-clipboard` / `settings-screenshot` / `settings-reminders` 是 Release AOT 版；`settings-v44-*` 是 Debug 版 `--ui-snapshots` 的 `settings-v44` 那几张。

- settings-clipboard-light：侧栏 + 分组表单、页头总开关、实时预览、缩略图选项（面板样式 / 面板位置）。
- settings-screenshot-dark：截完图放哪三张缩略图、推进行的彩色色块、分段选中是中性色。
- settings-reminders-light：提醒改成插件后（侧栏「插件」亮、‹ 回插件页），列表 + 「+ −」。
- settings-v44-advanced-dark：搜索落到「高级」里的一行时「剪贴板 · 高级」表单自己开。
- settings-v44-reminders-empty-light / dark：提醒全删掉时的探头猫。
- settings-v44-onboarding-newinstall-light：新装（KITTY_SEED_FEATURES=1）的欢迎引导，插件那组默认不勾。
- settings-v44-smoothScroll-light、settings-v44-appShortcuts-dark、settings-v44-snippets-demo-light：三块演示舞台（静止的那一帧）。

高对比度没拍（要切系统设置），英文另放在 0.6.0-v38-en/。
