# Boss设计

状态：现行，含提案
适用范围：第一章首领百骸的生命、招式、阶段、破势、注视影响与结算
对应配置：`Data/Crossing/actors.json`
对应代码：`Chapter/Crossing/Combat/Crossing.Tactics.cs`
最后核对：2026-12-31

本文记录守关者百骸（`hundred_bones`）在首领场中的现行规则。生命、速度、伤害、前摇、攻击距离与间隔见 `actors.json`；招式的预警时长、伤害与安全区见 `balance.json`；阶段切换与招式轮转在 `Chapter/Crossing/Combat/CrossingCombat.cs` 的 `Enemies` 中。首领场的布局见[地图与地点](地图与地点.md)。

## 1 设计目的

- 百骸是第一章唯一的守关者，玩家需要在一场战斗里依次学会避闸、躲齐射、走入安全带三种应对。
- 每一招都有地面预警与音效，并且经可达性检查，保证玩家靠步行可以躲开。
- 三个阶段逐个加入招式，不靠动态加血延长战斗；残血阶段的截江给玩家明确的安全带与反击窗口。
- 注视（`gaze`）在带来收益的同时改变首领战，让照骨镜的选择在首领场有后果。

## 2 当前规则

### 2.1 生命与属性

百骸的基础生命、速度、伤害、前摇、攻击距离与间隔见 `actors.json` 的 `hundred_bones`。实际生命乘以难度倍率 `Threat.Health`，行动速度乘以 `Threat.Pace`，冷却乘以 `Threat.Rate`，造成伤害乘以 `Threat.Damage`。经验奖励为 0。

### 2.2 招式

| 招式 | 代码 | 触发 | 预警与判定 | 伤害类型 | 反制 |
|---|---|---|---|---|---|
| 落闸 | `Zone` `kind = 2` | 阶段轮转的偶数回合 | 玩家所在车道（`X / 214` 取整，三选一）出现红色竖向闸道，预警 `1.3` 秒，半宽 102；判定时 `X` 在闸道内即受击 | 落闸（`Danger.Gate`） | 走出闸道；阶段 1 以上或难度 3 以上追加第二道闸，预警 `2.5` 秒，侧向偏一或两条车道 |
| 双闸 | 同上 | 阶段 1 以上或难度 3 以上 | 第二道闸与第一道闸同时存在，保留一条安全车道 | 落闸 | 站到未被标记的车道 |
| 冲锋 | `wind`、`rush` | 阶段轮转的第 4 回合 | 蓄力 `Wind` 秒后向玩家方向直冲 165 距离 | 冲锋（`Danger.Rush`） | 闪避；武器技命中蓄力中的百骸造成破势并完成赤瞳试炼 |
| 召唤 | `turn == 1`，阶段 0 | 阶段 0 的第 3 回合起 | 在首领场上方生成 4 只行尸，场上上限 13 | — | 范围攻击清理；落闸压中召唤物可一并击杀 |
| 裂地 | `Zone` `kind = 4` | 独立计时：阶段 0 每 `2.85` 秒，之后每 `2.4` 秒 | 以玩家为中心的红圈，半径 `43 + 难度 × 2`，预警 `0.85` 秒，伴随低音 | 裂地（`Danger.Rupture`） | 金圈收拢前离开 |
| 骨雨 | `volley`、`Shot` `kind = 2` | 阶段 1 以上的第 2 回合 | 蓄势 `1.1` 秒并画出扇形弹道，随后发射 5 发（阶段 2 为 7 发，间隔 `0.45` 弧度）骨箭 | 骨雨（`Danger.Bone`） | 后撤，从箭隙中穿过 |
| 骨鸣 | `Zone` `kind = 7` | 骨雨发射后立即在玩家脚下生成 | 红圈半径 43（阶段 2 为 53），预警 `BoneEchoDelay` 秒 | 骨鸣（`Danger.Echo`） | 离开圆圈；玩家在圈外时百骸破势 `0.72` 秒（近战且在攻击距离外为 `1.25` 秒） |
| 截江 | `Zone` `kind = 6` | 进入阶段 2 时立即；之后每 4 回合 | 全屏上下红色，青色安全带中心取玩家 `Y` 小于 185 时的 229 或 139，半宽 `CrossSafeHalf`；预警时长为 `CrossWarning` 与按玩家距离推算的反应时间中的较大者 | 截江（`Danger.Crosscut`） | 步入安全带，不要闪避；在安全带内时百骸破势 `1.1` 秒，并完成石心试炼 |

所有预警区域在加入前都经过 `WalkableWarning` 检查：依次尝试原地等待与八个方向的步行路线，确认存在一条在所有已存在预警下都安全的路线；不满足时把预警时间延长 `0.16` 秒再试，最多 9 次。

### 2.3 阶段

| 阶段 | 显示 | 进入条件 | 变化 |
|---|---|---|---|
| 0 | 壹 | 入场 | 落闸、召唤、冲锋、裂地；攻击间隔取 `actors.json` 的 `Interval` |
| 1 | 贰 | 生命低于 `60%` | 清除场上预警；落闸变为双闸；加入骨雨与骨鸣；攻击间隔缩短为原来的 `2.65 / 3.5` |
| 2 | 叁 · 绝潮 | 生命不高于 `BossFinalAt` | 清除场上预警并立即截江；攻击间隔改为 `BossLastTempo`；骨雨增至 7 发；每 4 回合必有截江 |

转阶段时保留玩家的弹体、火带与延迟术法。

### 2.4 破势与骨甲

| 规则 | 数值来源 | 说明 |
|---|---|---|
| 骨甲 | `BoneGuard` | 百骸未破势且身上无裂纹时，受到的伤害乘 `1 − BoneGuard × (1 − 破甲)` |
| 蓄力减伤 | `FirstGuard` | 阶段 0 蓄力期间额外减伤，破甲可抵消 |
| 裂纹增伤 | `FractureBonus` | 阶段 1 以上百骸带裂纹时，伤害乘 `1 + FractureBonus × 破甲` |
| 破势增伤 | `StaggerBonus` | 百骸破势期间受到的伤害乘 `1 + StaggerBonus` |
| 破势时长 | `StaggerSeconds` | 武器技打断蓄力时，持续 `StaggerSeconds` 加截击增伤；重锤再加 `Technique` 秒 |
| 首领压力 | `BossPressure` | 首领场中除落闸外的所有伤害乘以此值 |
| 返刃回盾 | `CounterWard` | 完美闪避后攻击触发返刃；若已联动刃阵且为近战，每次返刃命中回复灯盾 |

镇邪（`elite`）与裂甲增伤（`metal_edge`）对百骸生效。骨甲、裂纹与破势状态显示在首领血条上方的提示文字中。

### 2.5 注视带来的追踪落闸

玩家在照骨镜接受任意注视后，本局 `mirror` 为真。落闸回合结束时若玩家当前注视为赤瞳（`gaze == 0`），百骸在 `2.55` 秒后于玩家所在位置追加一道追踪落闸（`kind = 3`，半径 38，预警 `1.3` 秒），并把下一次攻击延后 `1.5` 秒。`Data/Crossing/README.md` 与术语表写作"装备任一注视都会触发追踪落闸"，与代码中只判断赤瞳的条件不一致，以代码为准。

### 2.6 难度对首领的影响

| 难度 | 影响 |
|---|---|
| 初潮 | 单闸、5 发骨雨、无额外召唤 |
| 暗涌 | 伤害、生命、节奏按 `Tides[1]` 提升 |
| 狂澜 | 落闸变为双闸 |
| 沉渊 | 双闸部分回合偏移两条车道 |
| 归寂 | 召唤物中隔只替换为弓骸 |

### 2.7 入场、击杀与结算

- 入场：在总闸确认后清空荒村的敌人、预警、弹体与地面掉落，恢复 `GateHeal` 点生命，玩家出现在场地下方，百骸出现在上方。入场后无法返回荒村。
- 击杀：百骸生命归零立即结束远征并判定胜利。百骸没有经验与掉落。
- 结算：通关灯芯按难度 `Tides[Depth].Lamps` 发放，并解锁下一难度；首次通关解锁旧世猎人；记录"荒村过客"，无注视通关另记"白刃过闸"。结算页显示击杀、最高连斩、完美闪避、受击与用时。
- 练功房中可进行"百骸 · 全程演练"，使用相同招式逻辑，不产生远征资源。

战斗目标时长：旧稿写为 60 到 100 秒，代码中未找到目标时长配置；`CHAPTER1_PLAYTEST.md` 记录自动战斗三组种子均通关，尚无真人样本。

## 3 配置与代码对照

| 规则 | 配置文件与字段 | 代码位置 | 相关测试 |
|---|---|---|---|
| 生命与属性 | `actors.json`：`hundred_bones` | `Chapter/Crossing/Combat/CrossingEncounter.cs`（`Spawn`） | `Scripts/Test/CrossingTests.cs` |
| 阶段切换 | `balance.json`：`BossFinalAt`、`BossLastTempo` | `Chapter/Crossing/Combat/CrossingCombat.cs`（`Enemies`） | `Scripts/Test/CrossingBuildTests.cs`、`CrossingStrategyTests.cs` |
| 落闸与双闸 | 无配置 | `Chapter/Crossing/Combat/Crossing.Tactics.cs`（`GateSequence`） | 代码中未找到专项测试 |
| 截江 | `balance.json`：`CrossWarning`、`CrossDamage`、`CrossSafeHalf` | `Chapter/Crossing/Combat/Crossing.Tactics.cs`（`StartCross`、`DrawCross`） | `Scripts/Test/CrossingGrowthTests.cs` |
| 骨雨与骨鸣 | `balance.json`：`BoneEchoDelay`、`BoneEchoPower` | `Chapter/Crossing/Combat/Crossing.Tactics.cs`（`StartVolley`、`VolleyTick`） | `Scripts/Test/CrossingGrowthTests.cs` |
| 裂地 | 无配置 | `Chapter/Crossing/Combat/CrossingCombat.cs`（`Enemies`） | 代码中未找到专项测试 |
| 骨甲与破势 | `balance.json`：`BoneGuard`、`StaggerBonus`、`FractureBonus`、`StaggerSeconds`、`CounterWard` | `Chapter/Crossing/Combat/Crossing.Stats.cs`（`TargetFactor`）、`Crossing.Details.cs`（`Riposte`、`DetailTests`） | `Scripts/Test/CrossingStatTests.cs` |
| 首领压力 | `balance.json`：`BossPressure` | `Chapter/Crossing/Combat/CrossingCombat.cs`（`Hurt`） | `Scripts/Test/CrossingStatTests.cs` |
| 可达预警 | `balance.json`：`ReactionDelay` | `Chapter/Crossing/Combat/Crossing.Tactics.cs`（`WalkableWarning`、`ScheduleWarning`） | 代码中未找到专项测试 |
| 注视与追踪闸 | `balance.json`：`GazeSteps`、`GazeCap` | `Chapter/Crossing/Progression/Crossing.Records.cs`（`SetRunGaze`）、`Chapter/Crossing/Combat/CrossingCombat.cs` | `Scripts/Test/CrossingGrowthTests.cs` |
| 难度 | `Chapter/Crossing/Combat/Crossing.Difficulty.cs` 的 `Tides` | `Crossing.Difficulty.cs`（`GateChoices`） | `Scripts/Test/CrossingTests.cs`（`CheckTides`） |
| 入场与结算 | `balance.json`：`GateHeal` | `Chapter/Crossing/Combat/CrossingEncounter.cs`（`EnterBoss`）、`Chapter/Crossing/Combat/Crossing.Difficulty.cs`（`Victory`）、`Chapter/Crossing/Progression/Crossing.Recap.cs` | `Scripts/Test/CrossingReviewTests.cs` |
| 试炼 | 无配置 | `Chapter/Crossing/Progression/Crossing.Records.cs`（`FinishVow`、`SettleVow`） | `Scripts/Test/CrossingGrowthTests.cs` |
| 演练 | 无配置 | `Chapter/Crossing/Progression/Crossing.Practice.cs`（`ToggleDuel`、`RestartDuel`） | `Scripts/Test/CrossingBuildTests.cs`（`CheckTrialDuel`） |

## 4 验收条件

- [ ] 首领血条下降到 `60%` 时提示"百骸 · 破壳"，场上旧预警消失，之后出现骨雨与骨鸣。
- [ ] 生命不高于 `BossFinalAt` 时立即出现截江，青色安全带可用步行到达。
- [ ] 落闸预警内的玩家在判定时受到落闸伤害；闸道外的玩家不受伤害。
- [ ] 武器技命中蓄力中的百骸出现"破势"，血条提示显示破势增伤百分比。
- [ ] 骨鸣圈外的玩家不受伤害，百骸进入破势；圈内玩家受伤且百骸不破势。
- [ ] 赤瞳注视下每次落闸后出现追踪闸；听潮与石心注视下不出现。
- [ ] 击败百骸后进入结算页，灯芯按难度增加，首次通关后营地解锁旧世猎人。
- [ ] `crossing-test` 输出 `CROSSING PASS`。

## 5 补充提案

以下依据[异变与敌人分类](../01_世界观/世界观_异变与敌人分类.md)第 5 节与[东方区域志](../01_世界观/世界观_东方区域志.md)，均为提案。

- 【提案】百骸的形象：收费站外侧总闸的闸机、闸机守护程序与守闸人尸骸的融合体，沾有守门残留。它仍在执行"无电芯不得落闸"，但已经卡死：收下电芯，却不再落闸。落闸与双闸是它反复尝试合拢的闸门，截江是闸下江水被闸门截断的水线，骨雨是闸机锈蚀的栏杆碎片。
- 【提案】骨鸣的叙事：守闸人残留的敲闸声。玩家听到的回响锁定在骨雨落下时的位置，离开原地即表示"潮水已过闸"，百骸因此露出破绽。
- 【提案】三阶段对应三种残留逻辑的失效：壹是闸机程序，贰是守护程序，叁是尸骸最后一次手动合闸。每阶段转换的提示音可对应这三种来源。
- 【提案】司乘者·空厢（第二章首领）：按现行系统可复用闸道与截江的条带预警。一阶段用横贯站台的轨道条带代替落闸，二阶段让"车厢"沿轨道驶过并放出巡逻机，对应召唤。破势条件可设为玩家站在车厢间隙中。
- 【提案】观测体·返照（第三章首领）：复用回望体规则，只重播玩家已经做过的攻击。可用 `Shot` 的 `back` 机制延迟回放玩家弹体，侧镜作为可击碎的召唤物，打碎后延长破势。
- 【提案】追踪落闸的触发条件应与文档统一：若希望任意注视都触发，需把 `Enemies` 中的条件从赤瞳改为 `a.mirror`；若保持赤瞳专属，应修改 README 与术语表的描述。
- 【提案】为首领战增加目标时长配置（例如 `BossTargetSeconds`）并在测试中打印自动战斗的击杀时间，便于按 `CHAPTER1_PLAYTEST.md` 的计划调参。
