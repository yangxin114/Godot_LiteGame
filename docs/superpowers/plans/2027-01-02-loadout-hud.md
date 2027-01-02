# 天隙 · 六页行装与战斗 HUD

按制作人确认的 V2 方案，在 640 × 360 逻辑画布上沿用现有战斗、养成、费用与存档规则。

1. Crossing.Loadout、CrossingInput 和 Arsenal.Page 共用选中项与返回逻辑。检查空槽、带印物品、兵器快捷入口和关闭时的输入。
2. Bag、Rewards 和 Arsenal 改成网格和兵器架。核对筛选后实际物品、跨页移动、合成材料、锻造和磨砺消耗。
3. Academy、Arts、Combos 和 Stats 把装配、节点、触发条件和修行预分配分区。验证未解锁分支、负收益、取消、确认。
4. Visual 和 Extras 处理导航、战斗状态与冷却。核对练功房、首领、战斗和装备遮罩。
5. 运行 Godot48.cmd test 和 crossing-preview ledger-audit，检查中英文点击区、字体、悬停、截图和工作区差异。
