# 天隙 · 垂直切片 Beta 总路线图

> 历史实现说明：下文的死亡重试本关及相应测试记录旧版行为。后续设计采用[归魂回营、整局重开与局外解锁](../../../Game_Design/04_元系统/营地与局外成长.md)。退出续玩仅适用于尚未结束的远征。

日期：2026-10-23
状态：已批准（用户授权按推荐方案执行）
性质：总纲文档。每个子项目另有独立 spec + 实施计划，本文档不包含实现细节。

## 1. Beta 定义（已与用户确认）

> 开始菜单 → 3 个线性关卡（清波次推图，末关 Boss 战）→ 死亡/胜利结算 → 重开循环。
> 成长 = 等级 + 属性成长 + 技能解锁（4-6 个技能）。
> 敌人 = 3 种小怪 + 1 种精英 + 1 个两阶段 Boss。
> 存档 = 关卡节点自动存档（进度 + 等级经验），死亡从当前关卡重开，退出后可继续。
> 发布形态 = 编辑器内完整可玩即达标（不做导出配置）。
> 美术 = 临时素材（现有 Asserts 资产 + 已有帧序列），代码按生产标准。

**不在范围内**：装备/背包、开放地图、任务系统、NPC 对话、多人、本地化、正式美术量产、导出打包。

## 2. 现状基线（2026-10-23）

已落地：数据驱动实体底座（JSON→工厂）、五维技能体系骨架（Standard/Projectile/Instant × Damage/Heal/Buff）、战斗闭环（DamageService/StatusService/SkillExecutor/被动 OnKill）、物理步时钟、开始菜单+设置持久化、6 个 headless 回归测试场景全绿。
未落地：场上零敌人、单技能（火球）、单地图、无成长/存档/HUD/结算/音频。

## 3. 子项目分解与顺序（策略 A：玩法风险优先）

| # | 子项目 | 核心交付 | 验收标准（概要） | 依赖 |
|---|---|---|---|---|
| P1 | 敌人线 | 敌人 AI 组件、EnemyConfig 行为/技能 schema 扩展、敌人技能装配、投射物阵营过滤、波次生成器、3 小怪 + 1 精英数据与占位动画 | headless 测试：敌人会追击/攻击/远程施法，波次可清空，敌我投射物互不误伤 | 无 |
| P2 | 关卡线 | 关卡管理器（LevelManager）、波次关卡流程（进入→清波→出口解锁→下一关）、死亡/胜利/结算界面、重开循环、3 关骨架 | 编辑器内可从菜单通关 3 关或死亡重开，全流程无手动干预 | P1 |
| P3 | 成长线 | 经验/等级服务、属性成长表、技能解锁规则、4-6 个新技能数据（近战范围/位移/自体增益等） | 升级改变属性并可感知；新技能按等级解锁并可施放；回归测试覆盖 | 无（P2 装配） |
| P4 | HUD 与战斗 UI | 血条/灵力条、技能栏+冷却遮罩、经验条、浮动伤害数字、Boss 血条、按键绑定 | 战斗中信息实时准确；伤害数字与结算一致 | P1-P3 |
| P5 | Boss 战 | 两阶段 Boss 实体与专属技能组、阶段转换演出（狂暴/换技能组）、Boss 登场演出 | Boss 战可打且有阶段差异；死亡/击杀流程正确 | P1+P3 |
| P6 | 存档线 | SaveService（user://saves/）、关卡节点快照（关卡进度+等级经验+技能解锁）、继续游戏入口 | 通关/死亡/退出/继续四种路径状态一致；坏档容错 | P2+P3 |
| P7 | 表现层打磨 | 受击闪白、震屏、顿帧、死亡消散、技能 VFX 接线（SkillVFXComponent）、占位音效（AudioManager 接线） | 战斗打击感成立；音效/特效按事件触发无遗漏 | P1-P5 |
| P8 | 内容装配与验收 | 3 关卡实际波次与数值装配、难度曲线调参、全流程回归、beta 验收清单 | 一名新玩家不经指导可完成 20-40 分钟一周目；验收清单全过 | 全部 |

每个子项目走完整循环：spec（设计文档）→ plan（实施计划）→ 分步实施（TDD，headless 测试先行）→ 自查 + 交叉 review → 提交。完成后更新本表状态。

## 4. 全局约定

- 沿用 `.lingma/rules/godot_dev.md` 全部架构红线：纯 C#、服务单入口、时间权威 TimeService、无 ECS/DI/反射、headless 自检测试（PASS/FAIL + 退出码）。
- 数值/内容一律数据资源（.tres / Workshop JSON），代码只承载规则。
- 每个子项目完成时：既有 6+ 测试场景全绿，新增测试全绿，working tree 干净并提交。
- 每完成 2 个子项目做一次整体 review（架构漂移、冗余、契约一致性）。
- 遗留噪音（记入 P2/P7 处理）：InputMap 缺 `jump` 动作报错；SceneManager `_ExitTree` 时 remove_child 时序警告。

## 5. 风险与对策

| 风险 | 对策 |
|---|---|
| 敌人 AI 是最大未知数 | P1 置于首位；行为模型刻意保持小（参数化状态机而非行为树），Boss 需求出现再扩展 |
| 投射物碰撞层写死玩家层 | P1 内一并修复（阵营过滤），否则敌人远程无法工作 |
| 表现层占位素材质量不足影响手感判断 | 打击感以代码反馈（闪白/震屏/顿帧）为主，素材替换不改变契约 |
| 战线长导致架构漂移 | 双子项目一次整体 review；规则文档同步更新 |
| 数值调参耗时不可控 | 集中在 P8，前面阶段仅保证"能打能赢" |

## 6. 进度记录

| 子项目 | 状态 | 备注 |
|---|---|---|
| P1 敌人线 | 已完成 | spec: 2026-10-23-p1-enemy-line-design.md；3 小怪 + 1 精英、阵营过滤、波次生成、Lvl1 接线，EnemyAITest 全绿 |
| P2 关卡线 | 已完成 | spec: 2026-10-23-p2-level-line-design.md；LevelManager/ExitDoor/结算/3 关骨架,LevelFlowTest 全绿 |
| P3 成长线 | 已完成 | spec: 2026-10-23-p3-growth-line-design.md；GrowthService/成长档案/技能解锁/装备技能/4 新技能，GrowthTest 全绿 |
| P4 HUD 线 | 已完成 | spec: 2026-10-23-p4-hud-design.md；HudLayer/技能栏/浮动数字/Boss 条/快捷键，HudTest 全绿 |
| P5-P8 | 未开始 | |

## 7. 遗留技术债（按子项目累积）

- BuildCollisionMask 对 Neutral 施法者与 FactionRelations 不一致（掩码 env+玩家 vs 敌对表 [玩家,敌人]），待统一；
- 碰撞层魔数散落代码与场景，待提取 PhysicsLayers 常量类——部分已修正（P3）：PhysicsLayers 常量已落地代码侧（Scripts/Core/PhysicsLayers.cs），场景 .tscn 数字待 P8 统一；
- Skills 命名空间与 Projectiles 各有一个同名 StatusEffectData（.tres 无法按名加载），待拆分去重；
- ProjectileSpawnerComponent 无惰性建池，敌人需在 Initialize 前完成投射物注册，待改为惰性创建；
- Player 的 "fireball" 硬编码注册应迁移到通用 RegisterSkillProjectiles 流程——已修正（P3）：Player 装配改成长档案驱动（StartingSkills/UnlockableSkills），无火球硬编码。
- 结算界面用时格式超 59:59 会回绕(分钟数应取 TotalMinutes)；
- SettlementScreen 按钮无防重复点击(过渡期禁用),依赖 LevelManager 重入守卫兜底；
- StartMenu 双击开始依赖 StartRun 重入守卫,按钮本体未禁用。
- CombatLoopTest/EnemyAITest 的物理帧等待与 --quit-after 进程帧预算存在耦合(依赖墙钟节奏),待改为测试内显式超时判定。

P3 终审新增（2026-10-23）：
- GrowthTest 各节 finally 的 Unsubscribe 会移除 GameRoot(autoload)的 GrowthService 订阅（非"幂等补充"，注释已误导）——后续含击杀的新测试节需先手动 Subscribe；
- LevelManager.StartRun 在场景切换完成前调 GrowthService.Reset，过渡窗口内敌人死亡会误计入新局（时序边界，待 P4/P5 复核）；
- SkillSystem.IsPassiveSkill 与 SkillManager 的 TriggerType!="OnCast" 判定重复散落两处（含 "OnCast" 魔法字符串），待统一到 SkillData 派生属性；
- Player.LearnUnlockedSkills 直接比 def.RequiredLevel，未复用 SkillData.CanLearn（当前数据等价）。

P1+P2 跨阶段审查新增（2026-10-23）：
- AttackState 直接取 skills[0] 作为攻击技能，缺"已装备/激活技能"概念（P3 随技能解锁一并解决）——已解决（P3）：AttackState 改施放 SkillSystem.EquippedSkillId；
- 墙体 collision_mask=2 仅玩家：敌人不与墙物理碰撞，Boss/大体型敌人（P5）需复核；
- LevelManager.KillCount 与未来 XP 来源应统一为单一杀敌计数服务（P3 GrowthService 吸收，LevelManager 改读它）——已解决（P3）：KillCount 统一为 GrowthService 唯一来源，LevelManager 只读转发；
- 规则文档模块索引 EnemyEntity 碰撞层行已过期（已修正：bit2/值4）。
