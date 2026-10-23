---
trigger: always_on
---

# 项目上下文与 AI 代码生成 / 审查 指南（简明）

目的：为 AI（包括自动代码生成、回答编码问题与代码审查）提供本项目的上下文约束与编码指导，确保产出与现有代码库风格、性能与可维护性一致。

## 项目上下文（必读）
- 引擎：Godot 4（.NET / C#）。API 以 **4.7 为准**：`Test.csproj` 使用 Godot.NET.Sdk/4.7.2，本地引擎 Godot_v4.7.2-stable_mono_win64；不得使用 4.8+/5.x 专属 API，也不再要求 4.6 兼容。
- 目录约定（实际目录，PascalCase；不进行全仓重命名）：
  - res://Scripts/ — C# 源码（.cs），子目录按领域：Core（纯 C# 服务）、Entities、Skills、Numerical、Components、Characters、Audio、Logs、Test 等
  - res://Scenes/ — 场景文件（.tscn）与场景专用脚本
  - res://Asserts/ — 美术资源（图片、SpriteFrames、贴图等）
  - res://UI/ — UI 场景/控件
  - res://Data/ — 数据定义
  - res://plugins/ — 内置/外部插件数据（如 workshop 配置）
- 主场景与输入映射：保持 Project Settings 中 Main Scene 与 Input Map 不变，除非用户明确要求修改。jump/run/dash 为空绑定占位(project.godot),真实按键绑定在 P4 按键绑定范围处理。
- 会话必须使用中文回复
- 可参考游戏内容：肉鸽游戏，流放之路，土豆兄弟，吸血鬼幸存者等类游戏。
- 游戏类型：俯视角，2D游戏

## 模块索引（新会话先读这里，按图索骥，避免全仓探索）
- 生命周期入口：`Scripts/AutoLoadStart.cs` → 创建 `Scripts/Core/GameRoot.cs`（服务托管/局重置/时间泵）
- Core（纯 C# 服务，GameRoot 是唯一允许引用引擎的类）：
  - `Core/TimeService.cs` — 双时间域 Now/PhysicsDelta；`Core/RandomService.cs` — 玩法随机；`Core/EventBus.cs` — `EventBus<T>`（readonly struct）
- Growth（成长服务，P3 起）：`Growth/GrowthService.cs` — 杀敌/XP/等级唯一来源；`Growth/GrowthData.cs` — 成长档案（Data/Growth/PlayerGrowth.tres）
- Combat（战斗服务，B-1 起）：`Combat/DamageService.cs`（伤害/治疗/死亡唯一入口）、`Combat/StatusService.cs`（状态效果唯一入口）、`Combat/DamageCalculator.cs`、`Combat/DamageInfo.cs`、`Combat/FactionRelations.cs`、`Combat/CombatEvents.cs`、`Combat/IDamageable.cs`
- Entities：`Entities/EntityService.cs`（实体索引，局重置前置 Count==0）、`Entities/CharacterEntity.cs`（实体基类：属性/组件/技能装配、OnDeath 默认 Destroy）；`Characters/Enemies/EnemyEntity.cs`（敌人，碰撞层 4/bit2）、`Characters/Player/Player.cs`（玩家，碰撞层 2/bit1）
- 玩家状态机：`Characters/StateMachine/`（State/StateMachine 基类）+ `Characters/Player/PlayerStates/`（Idle/Move/Attack/Hurt/Dead）+ `PlayerStateManager.cs`
- Skills：
  - 施放入口：`Skills/SkillSystem.cs`（RequestCast；装备技能概念 EquippedSkillId/SetEquipped）→ `Skills/SkillExecutor.cs`（实例→就绪→冷却→目标→资源→触发→投放→效果→冷却启动）
  - 定义/实例：`Skills/SkillManager.cs`、`SkillInstance.cs`、`SkillData.cs`、`SkillRegistries.cs`、`SkillModules.cs`（工厂 Bootstrap）、`SkillCastRequest.cs`、`SkillContexts.cs`、`SkillEnums.cs`
  - 服务：`Skills/CooldownService.cs`、`SkillTriggerService.cs`（被动）、`TriggerEvaluator.cs`
  - 可插拔件：`Skills/Forms/StandardCastForm.cs`；`Skills/Delivery/InstantDelivery.cs`、`ProjectileDelivery.cs`；`Skills/Effects/DamageEffect.cs`、`HealEffect.cs`、`BuffEffect.cs`
- Numerical：`Numerical/StatContainer.cs`（Modifier 缓存，改定义后须 InvalidateModifiers）、`StatDef.cs`、`ModifierDef.cs`、`ModifierInstance.cs`、`StatInstance.cs`、`StatCalculator.cs`、`StatContext.cs`、`StatOwner.cs`、`StatDefDataLoader.cs`（内置属性定义）
- Components：`Components/ProjectileSpawnerComponent.cs`（对象池发射，ActiveProjectileCount）、`MovementComponent2D.cs`、`InputHandlerComponent.cs`、`AnimationComponent2D.cs`、`SkillTargetingComponent.cs`、`SkillAudioComponent.cs`、`SkillVFXComponent.cs`、`IComponent.cs`
- Projectiles：`Projectiles/ProjectileComponent.cs`（Area2D 运动/命中）、`ProjectileData.cs`、`ProjectilePayload.cs`、`ProjectileRegistry.cs`（内置注册表）
- Scenes 切换：`Scripts/Scenes/SceneManager.cs`、`SceneTransition.cs`、`SceneUtils.cs`；UI：`Scripts/UI/StartMenu.cs`（开始→`Scenes/Lvl1.tscn`）、`GameLoad.cs`、`GameSettings.cs`
  - `UI/HudLayer.cs` — 战斗 HUD（血/蓝/经验/技能栏/浮动数字/Boss 条）；`UI/FloatingDamageLabel.cs` — 浮动数字
- Customization：`Customization/PlayerFactory.cs`、`EnemyFactory.cs`、`PlayerConfig.cs`、`EnemyConfig.cs`、`JsonConfigLoader.cs`、`WorkshopLoader.cs`、`SkillRegistry.cs`、`VisualApplier.cs`
- Audio/Logs：`Audio/AudioManager.cs`；`Logs/Logger2.cs`（统一日志，内容英文）
- 测试：`Scripts/Test/*.cs` + `Scenes/*Test.tscn`（headless 自检）
- 资源：`Data/DefaultPlayer.tres`、`Scenes/SKills/FireBallSkill/FireBallSkillData.tres`（技能数据）、`Prefabs/Projectiles/Fireball.tscn`、`Asserts/`（玩家/敌人/地图素材）
- 场景流：`Scenes/StartMenu.tscn`（主场景）→ 开始按钮 → `Scenes/Lvl1.tscn`；`Scenes/GameLoad.tscn` 为直入 Lvl1 的调试入口

## 运行时服务与数值约定（项目基建，必读）
- 时间权威：玩法计时统一读 `Core.TimeService.Instance.Now`（缩放后游戏秒）；逐帧推进由 `Core.GameRoot._Process` 泵入，禁止玩法代码自行驱动时间。随机统一走 `Core.RandomService.Instance`，禁止直接 new System.Random 或 GD.Rand 做玩法随机。
- 服务分层：Core 中除 GameRoot 外均为纯 C# 服务（TimeService/RandomService/EventBus），由 GameRoot 持有实例并执行局重置；GameRoot 是 Core 中唯一允许引用引擎的类。EntityService/CooldownService 同为实例化服务，Reset 只清数据、不替换引用。
- 局重置前置条件：`GameRoot.Reset()` 要求所有实体已释放（EntityService.Count==0），否则抛 InvalidOperationException 且不部分清空。顺序：事件订阅 → 冷却 → 实体索引 → 时间 → 随机。
- 事件：`EventBus<T>`（T 为 readonly struct）。持有者清理时必须 Unsubscribe，或依赖局重置 ResetAll；分发为同步快照语义，异常向上抛并中止剩余分发。
- 定义只读：StatDef/ModifierDef/SkillDef 等运行时共享定义一律只读，不得就地修改排序/上下文字段；工具侧确需修改后必须调用 `StatContainer.InvalidateModifiers(def)` 使缓存失效。
- GameRoot 目前由 AutoLoadStart 创建。迁到独立 autoload 属可选后续迁移，不是依赖 SDK 升级才能正确运行的必需动作。

## 时间域约定（B-1 起）
- 双时间域：`TimeService.Now` 是服务时钟（缩放后游戏秒），用于冷却/到期/Modifier/状态/投射物寿命等玩法计时；`TimeService.PhysicsDelta` 是当前物理帧战斗步进（已乘 TimeScale，暂停/顿帧为 0），位移与空间步进统一消费它。
- 实体 `_PhysicsProcess` 与投射物位移只消费 `TimeService.PhysicsDelta`，不得用 Godot 传入的 delta 直接做玩法位移；`_Process` 只做表现类更新。
- 禁止玩法代码自行推进时间：全部由 GameRoot 泵入（_Process 泵 Tick，_PhysicsProcess 泵 TickPhysics）。

## 战斗服务清单（B-1 起）
- 伤害/治疗/死亡唯一入口：`Combat.DamageService.Instance`（ApplyDamage/Heal/IsDead；DeathEvent 恰一次，死亡后伤害 no-op）。
- 状态效果唯一入口：`Combat.StatusService.Instance`（Apply/Update/ClearAll/Reset；由 GameRoot 每帧泵）。
- 技能施放唯一入口：`SkillSystem.RequestCast(SkillCastRequest)`（经 SkillExecutor：实例→就绪→冷却→目标→资源→触发→投放→效果→冷却启动；失败路径不消耗资源）。
- 被动触发唯一入口：`Skills.SkillTriggerService`（DeathEvent → 解析 Killer → 逐被动 Roll → 命中经 Executor 应用效果）。

## 能力接口约定
- `ISkillOwner`：技能持有者（GetNode2D/GetStatContainer），施放来源与被动触发目标。
- `IDamageable`：伤害目标（EntityId/GetStatContainer/OnDeath），CharacterEntity 基类已实现（默认 OnDeath=Destroy）。
- `IStatOwner`：属性容器提供者；Modifier 的 Source 需同时可作 IStatOwner 时才参与 UniquePerSource 判定。

## 事件总线订阅约定
- 战斗事件（DamageService.DamageEvents/DeathEvents）订阅者清理时必须 Unsubscribe；`EventBus.ResetAll` 只在局边界由 GameRoot.Reset 调用。
- 局边界重订阅契约：GameRoot.Reset 先 Unsubscribe → ResetAll → 各服务 Reset → 最后重新 Subscribe（SkillTriggerService 依此契约在 Reset 后恢复监听）。测试在 Reset 后必须重新订阅自己的事件计数。

## 投射物负载约定
- 伤害由技能载荷结算：`ProjectilePayload{SkillId, Damage, DamageTypeId, Instance, Owner}`；命中优先 `SkillExecutor.ApplyEffectsTo(Instance, Owner, target, pos)`（Effects 为空时回退 ActualDamage+DamageTypeId），无实例兜底载荷伤害，无载荷才用 Data.BaseDamage。
- 内置注册表投射物（如 fireball）BaseDamage/ExplosionDamage=0，伤害全由技能载荷驱动；火球无空气阻力（DragCoefficient=0，防止高速下被拖停）。
- 物理碰撞前提：Area2D BodyEntered 要求目标 PhysicsBody2D 有带形状的 CollisionShape2D 子节点；代码构造的敌人必须 AddChild 前手动挂 `CollisionShape2D` 节点，EnemyEntity.ApplyCollision 才会写入形状。

## 碰撞层约定（P1 敌人线起）
- bit0(1)=环境/墙；bit1(2)=玩家；bit2(4)=敌人；bit3(8)=投射物。代码侧统一用 `Core/PhysicsLayers.cs` 常量（场景 .tscn 数字待 P8 统一）。
- 关卡墙体的 collision_mask=2（仅玩家）：敌人不与墙物理碰撞，由 AI（MoveToPosition）自主寻路绕障；Boss/大体型敌人需求出现时（P5）需复核此约定。
- 投射物命中掩码按发射方阵营动态决定（玩家方→敌人+环境；敌方→玩家+环境），逻辑过滤经 FactionRelations.HostileTo。
- 敌人行为/技能全部数据驱动：EnemyConfig.Behavior + Abilities（plugins/workshop/enemies/*.json）。
- 波次生成走 WaveSpawner（WaveData .tres）；计时必须走 TimeService 服务时钟。
- 敌人死亡流程：OnDeath 播 dead 动画 → 服务时钟延迟销毁，期间 AI 禁用、碰撞关闭。

## 关卡流约定（P2 关卡线起）
- 关卡推进走 LevelManager（手动单例,AutoLoadStart 常驻根节点）：Idle/Running/LevelCleared/Victory/Defeat 状态机。
- 关卡序列数据驱动：Data/Levels/Progression.tres（LevelPaths 有序 + StartLevelIndex），代码零关卡硬编码。
- 关卡内容只经事件钩子挂接：WaveSpawner.AllWavesCleared → ExitDoor.Unlock → 玩家进入 → 推进/胜利。
- 结算界面走 SceneManager.LoadAdditive 挂根 CanvasLayer,由 LevelManager 负责显示/卸载,UI 不持有流程逻辑。
- 生产侧禁止调用 GameRoot.Reset（仅测试用）；场景切换依赖实体 _ExitTree 自注销,LevelManager 切关前先 DetachLevelHooks。
- 玩家死亡即整局失败（Defeat）：WaveSpawner.Stop 止刷,结算后 RestartLevel 重载当前关。
- 重试本关不清零击杀/用时统计（整局视角），StartRun 才开新局统计。

## 成长线约定（P3 成长线起）
- 杀敌计数/经验/等级唯一来源：`Growth/GrowthService.cs`（纯 C# 单例，订阅 DeathEvent；LevelManager.KillCount 只读它）。
- 成长档案：`Data/Growth/PlayerGrowth.tres`（GrowthData：XpTable 逐级消耗、StatGrowth 每级 Flat、StartingSkills/UnlockableSkills 显式技能清单——不扫全库，避免误学敌人技能）。
- 玩家成长应用在 Player 侧：LevelUp 事件 → ApplyGrowth（基础值增量，max_health 同步补 current_health）+ LearnUnlockedSkills + RegisterSkillProjectiles；初始化路径（1→当前等级）覆盖关卡重载补齐，幂等。
- 攻击技能 = SkillSystem.EquippedSkillId（学习首个主动技能自动装备；SetEquipped 显式切换；被动不可装备）。AttackState 只施放装备技能。
- 局边界：GameRoot.Reset 对 GrowthService 走 Unsubscribe → Reset → Subscribe（同 SkillTriggerService 契约）；LevelManager.StartRun 调 GrowthService.Reset 开新局。

## HUD 约定（P4 HUD 线起）
- 战斗 HUD：`UI/HudLayer.cs`（CanvasLayer=32，全代码构建）；LevelManager.StartRun/RestartLevel 创建、跨关卡持久、BackToMenu 释放；AttachLevelHooks 时按场景查找 Player 并 BindPlayer（重绑先退订旧 stat 订阅）。
- 数据绑定事件优先：StatContainer.ValueChanged（血/蓝）、GrowthService.XpChanged/LevelUp（经验/技能栏重建）、DamageService.DamageEvents+HealEvents（浮动数字）、DeathEvents（Boss 条自动解除）；冷却用 HudLayer._Process 轮询 CooldownService。
- 治疗事件走独立 HealEvents 通道（DamageService.Heal 发布）；不得把治疗混入 DamageEvents（避免语义混淆与误触发）。
- Player mana 默认 100（PlayerStatsManager.InitStats 兜底，显式配置优先）。
- 技能快捷键：输入动作 skill_1..skill_6（数字键 1-6）→ InputHandlerComponent.SkillSlotPressed → Player 按已学技能序切换 SkillSystem.SetEquipped。
- Boss 血条：HudLayer.TrackEnemy(entityId, name)；死亡自动隐藏。P5 Boss 登场时调用。

## 初始化时序约定
- 实体 `_Ready` 顺序：OnSetup（装配组件）→ OnInitializeStats（建立 StatContainer/技能系统）→ 组件 Initialize/Start。组件 Initialize 中读属性必须已在 OnInitializeStats 就绪。
- EnemyEntity 当前生命由 max_health 派生（满血开局），配置中的 current_health 被忽略并告警；未知属性跳过并告警。
- 玩家技能装配：从成长档案 StartingSkills/UnlockableSkills 学习（P3 起纯数据驱动，无火球硬编码）；攻击技能取 SkillSystem.EquippedSkillId。

## 代码风格与约定
- 语言：使用 C#，不使用 GDScript。
- 命名：PascalCase 用于类型/文件/场景/资源名；camelCase 用于私有字段；沿用现有约定，不进行全仓重命名。
- 类型注解：尽量添加 .NET 类型注解（如 int, float, string, bool, List<T> 等）。
- 注释：注释必须使用中文。所有类都需要有注释。函数顶端写简短描述与参数说明；复杂逻辑需内联注释。
- 优先使用项目 res://Scripts/ 目录下已有的工具类与方法，避免重复造轮子。
- 日志：统一使用 Logger2，日志内容用英文。禁止逐帧日志（_process/_physics_process 内不得记 Info/Debug），高频事件走计数或降级采样。
- 测试：headless 自检场景放 res://Scenes/*Test.tscn + res://Scripts/Test/，运行 `godot --headless --path <工作区> res://Scenes/XTest.tscn --quit-after 240`，以明确 PASS/FAIL 与退出码为准；不得使用 --import 模式（会重写 csproj SDK 版本）。
  - `--quit-after` 帧预算按测试而定（见各测试文件头注释）；物理帧等待型测试（CombatLoopTest/EnemyAITest）需 6000，GrowthTest 需 600，LevelFlowTest 需 9000，HudTest 需 900。

## 设计与实现原则
- 最小侵入：修改应局限于指定文件，避免不必要的大规模重构；重大改动先提出方案并征求确认。
- 向后兼容：在可能的情况下保持现有行为（功能/输入/输出）不变，除非用户要求破坏性更改。
- 性能与内存：避免在 _process(delta) 中做昂贵操作；使用对象池与预加载（preload）管理资源。
- 资源管理：使用 res:// 路径引用资源，避免绝对路径；大量纹理/音频需注明压缩建议。

## 回答与审查行为
- 不确定时先提问：当需求不明确或影响边界不清，先列出可选方案并询问用户偏好。
- 安全与许可：不引入受限/不兼容许可的第三方库，注明任何新依赖与安装步骤。

## 提交与审查清单（每次变更）
- [ ] 保持或更新主场景运行行为
- [ ] 类型注解与注释齐全
- [ ] 无明显性能问题（长循环/每帧分配）
- [ ] 使用 res:// 路径引用资源
- [ ] 涉及 C# 的变更 `dotnet build` 0 错误
