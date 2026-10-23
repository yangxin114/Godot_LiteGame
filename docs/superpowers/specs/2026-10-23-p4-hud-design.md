# P4 HUD 与战斗 UI 设计

日期：2026-10-23
状态：已批准（用户已授权按建议执行）
上游：docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md §5 P4 行

## 1. 目标与范围

为战斗过程提供实时信息层：血条/灵力条、经验条+等级、技能栏（冷却遮罩+装备高亮+快捷键）、浮动伤害数字、Boss 血条组件、技能快捷键绑定。

**范围内**：上述全部 UI 的代码实现与数据绑定、mana 初始化补齐、skill_1..skill_5 输入动作、HudTest 无头测试。
**范围外**：美术图标资源（无图标资产，技能栏用文字占位，P8 统一替换）、Boss 本体与登场演出（P5）、主题资源化（沿用现有两种 UI 风格中更简的代码构建风格）、存档（P6）。

## 2. 现状锚点（探查结论）

- UI 先例：`Scripts/UI/SettlementScreen.cs`（CanvasLayer + 全代码构建，AddThemeFontSizeOverride 样式）与 `Scripts/UI/StartMenu.cs`（.tscn 授权样式）。HUD 取 **代码构建** 路线（动态绑定多、需无头可测）。
- 血量事件：`StatContainer.ValueChanged`（`Action<StatDef,float,float>`）；`PlayerStatsManager.cs:224/:241` 已留 "更新UI血条" TODO 挂点。
- mana：stat id 存在（current_mana/max_mana），`SkillExecutor.cs:60-73` 施法已消耗，但 **Player 从未初始化 mana** → P4 补齐。
- XP：`GrowthService.Level/Xp/XpIntoLevelThreshold` + `XpChanged(int,int)/LevelUp(int)` 事件。
- 冷却：`CooldownService.Remaining(owner, skillId)`（:39）+ `SkillInstance.ActualCooldown`，无变更事件 → 轮询。
- 伤害事件：`DamageService.DamageEvents`（`DamageEvent{TargetEntityId, SourceEntityId, Amount, DamageTypeId, HealthAfter}`）；实体位置经 `EntityService.FindById(id).GlobalPosition`。
- 输入：project.godot 仅 move_*/attack；技能施放只有装备技能一条路（`EquippedSkillId`）。
- 字体：仅 `Fonts/DotGothic16-Regular.ttf`；基础分辨率 1920×1080，canvas_items 拉伸。

## 3. 架构

```
HudLayer (CanvasLayer, Layer=32, 全代码构建)
├─ PlayerStatusPanel (左上)  血条 + 灵力条 + 等级Label + 经验条
├─ SkillBar (左下)          已学技能槽×N（键位数字+技能名+冷却遮罩+装备高亮框）
├─ BossHealthBar (顶中)     隐藏；TrackEnemy(entityId) 后显示
└─ FloatingTextLayer        浮动伤害/治疗数字
```

- **挂载**：`LevelManager.StartRun` 时 `new HudLayer()` AddChild 到 LevelManager 节点；结算/清场时 Free。HudLayer 不进 .tscn，纯代码。
- **绑定**：事件优先（ValueChanged / XpChanged / LevelUp / DamageEvents / DeathEvents），冷却用 `_Process` 轮询（每帧读 Remaining，开销可忽略）。
- **实体查找**：HUD 只持 EntityId 字符串，经 EntityService.FindById 解引用；找不到即静默跳过（实体已死/已释放）。

## 4. 组件契约

### 4.1 HudLayer（`Scripts/UI/HudLayer.cs`）

- `void BindPlayer(Characters.Player player)`：订阅 player StatContainer.ValueChanged（血/蓝）、GrowthService.XpChanged/LevelUp；记 playerId。
- `_ExitTree`：全部退订（Player._ExitTree 先后顺序无关——退订用 -= 幂等）。
- `_Process(double)`：刷新冷却遮罩 + 装备高亮；Boss 血条轮询目标血量。
- `void TrackEnemy(string entityId, string displayName)` / `void UntrackEnemy()`：Boss 血条开关（P5 Boss 登场时调用；P4 用精英/测试实体验证）。
- 浮动文字：订阅 `DamageService.DamageEvents`，在 FloatingTextLayer 生成 `FloatingDamageLabel`。

### 4.2 玩家状态面板（HudLayer 内部方法构建）

- 血条：`ProgressBar`（代码 StyleBoxFlat：前景红、背景暗）+ `Label "72/100"`；监听 current_health/max_health 的 ValueChanged。
- 灵力条：同构（前景蓝）；**依赖 4.5 mana 初始化**。
- 等级 Label：`"Lv 3"`；经验条 `ProgressBar`（前景黄）：`Xp / ThresholdFor(Level+1)` 分数；XpChanged 时刷新，LevelUp 时同步刷新等级与满条过渡。

### 4.3 技能栏（HudLayer 内部）

- 槽位 = `SkillSystem.GetAllSkills()` 顺序（学习顺序，稳定），上限 6 槽，超过截断并 Warn。
- 每槽：`Panel`（装备中→亮边框 StyleBoxFlat）+ `Label`（"1 旋风斩"：键位数字+技能名）+ 冷却遮罩 `ColorRect`（半透明黑，锚定满槽、高度 = 槽高 × Remaining/ActualCooldown，自下而上收缩）。
- 槽位重建时机：LevelUp 事件（新技能解锁）与 BindPlayer；不逐帧重建。
- 快捷键：`skill_1`..`skill_6`（数字键 1-6）→ `SkillSystem.SetEquipped(第 N 个已学技能)`。

### 4.4 浮动伤害数字（`Scripts/UI/FloatingDamageLabel.cs`）

- 属性：文本、颜色（DamageTypeId 映射：Fire→橙、Physical→白、True→红、其他→白；治疗→绿）、生存时长 0.8s、上浮 40px（Tween，`Tween.SetSpeedScale` 不可用则手动 _Process）。
- **治疗事件通道（新增）**：`DamageService.Heal` 当前不发布事件。新增 `EventBus<HealEvent> HealEvents`（payload `{TargetEntityId, SourceEntityId, Amount, HealthAfter}`），`Heal` 内发布。不复用 DamageEvents——避免语义混淆及未来 on-hit 触发器误吃治疗事件。GameRoot.ResetInternal 的 EventBus.ResetAll 已覆盖所有 EventBus 通道（核实 ResetAll 是否按通道枚举——若显式列举需追加 HealEvents）。
- 生成位置：事件发生时把 `victim.GlobalPosition` 经 `GetViewport().GetCanvasTransform()` 转屏幕坐标，**生成后不再跟随**（简化：0.8s 内实体移动误差可接受）。
- 上限：同屏 32 个，超出丢弃最旧（Free）。
- 数值格式：整数（四舍五入），治疗显示 `+N`。

### 4.5 mana 初始化（`Scripts/Characters/Player/PlayerStatsManager.cs`）

- 初始化统计阶段：若 PlayerConfig.Stats 未提供 max_mana，则 max_mana=100、current_mana=100（与 SkillExecutor 消耗路径默认预期一致）。
- mana 变化走 SetBase（与 SkillExecutor 同一写入方式）。

### 4.6 Boss 血条（HudLayer 内部）

- 顶中宽条（0.5 屏宽）+ 名称 Label + 分数文本；`TrackEnemy` 后显示，监听该实体 current_health/max_health（每帧轮询或订阅其 StatContainer.ValueChanged——取订阅，退订于 Untrack/死亡）。
- 目标死亡（DeathEvents 匹配 VictimEntityId）自动隐藏并清理订阅。

### 4.7 输入接线（`Scripts/Components/InputHandlerComponent.cs` + project.godot）

- project.godot `[input]` 新增 `skill_1`..`skill_6`（键盘 1-6，`InputEventKey`，物理键码 KEY_1..KEY_6）。
- InputHandlerComponent 新增 `event Action<int> SkillSlotPressed`，`_Process`/输入轮询处 `Input.IsActionJustPressed("skill_N")` → 发射槽位号。
- Player 订阅 → `SkillSystem.SetEquipped(GetAllSkills()[slot].Def.SkillId)`（越界静默忽略）。

## 5. 数据流

```
DamageService.ApplyDamage ──DamageEvents──▶ FloatingTextLayer(数字) & BossHealthBar(经订阅)
StatContainer.ValueChanged ────────────────▶ 血条/蓝条文本与分数
GrowthService.XpChanged/LevelUp ───────────▶ 经验条/等级Label/技能栏重建
SkillExecutor 施法 ──mana SetBase──────────▶ 蓝条（经 ValueChanged）
CooldownService.Start ──(轮询)─────────────▶ 冷却遮罩高度
Input skill_N ──SkillSlotPressed──────────▶ SetEquipped ──▶ 装备高亮
```

## 6. 测试计划（HudTest.tscn，无头，帧预算 900）

- H0 静态：skill_1..skill_6 动作存在；Player 默认 mana=100。
- H1 血条：ApplyDamage 后分数与文本正确；Heal 恢复正确。
- H2 蓝条：施放火球（ManaCost）后蓝量下降、文本同步。
- H3 经验：GainXp 后经验条分数、等级 Label 更新；升级触发技能栏槽位增加。
- H4 技能栏：初始 1 槽；升到 2 级后 2 槽；SetEquipped 后高亮槽位变化；施放后冷却遮罩 fraction ∈ (0,1]、待机时 ≈0。
- H5 浮动数字：ApplyDamage 事件生成 1 个 label，文本=伤害整数、颜色映射正确；Heal 经 HealEvents 生成 `+N` 绿字；同屏上限 32 生效（发 40 个事件断言 ≤32 存活）。
- H6 Boss 条：TrackEnemy 后可见且分数正确；目标死亡后隐藏。
- H7 快捷键：`Input.ActionPress("skill_2")` + 推进输入帧 → EquippedSkillId 切换为第二技能。
- 回归：既有 6 场景全绿。

## 7. 风险

- 无头模式下 Tween/`_Process` 帧驱动行为差异 → 浮动数字用 Tween 但断言只看生成瞬间状态（文本/颜色/位置），不断言动画完成。
- Canvas 变换在无头下仍有效（viewport 存在），但坐标精度不做强断言（容差 ±50px）。
- ValueChanged 订阅多个 StatDef → 订阅时按 def 过滤，避免无关刷新。
- LevelFlowTest/CombatLoopTest 不挂 HUD（LevelManager 挂 HUD 的路径需在 StartRun 内，测试直连 LevelManager 时也走该路径——回归验证覆盖）。

## 8. 验收

1. 编辑器内战斗：血/蓝/经验/技能栏实时准确，伤害数字与 DamageService 数值一致；
2. 1-6 键切换装备技能即刻生效（下一次攻击用新技能）；
3. 精英敌人可被 TrackEnemy 上 Boss 条并在死亡后消失；
4. HudTest 全绿 + 既有 6 场景回归全绿；
5. 生产代码无 GameRoot.Reset 调用、无新增碰撞层魔数、中文注释/英文日志合规。
