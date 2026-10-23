# P1 敌人线 · 设计文档

日期：2026-10-23
上游：docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md（总路线图 P1）
状态：已批准（用户授权按推荐方案执行）

## 1. 目标

让"场上出现会追击、会攻击、会死的敌人"，并具备波次生成能力。完成后 Lvl1 中可用波次生成器放出敌人，玩家可与之完整交战（近战/远程/精英三种行为差异）。

## 2. 范围与非目标

**范围**：EnemyAIComponent（参数化状态机）、EnemyConfig schema 扩展（Behavior + Abilities）、EnemyEntity 技能装配与死亡流程、投射物阵营过滤、WaveSpawner 波次生成器、3 小怪 + 1 精英数据配置与占位 SpriteFrames、EnemyAITest 回归测试。

**非目标**：Boss（P5）、寻路/A*（竞技场关卡用 MoveAndSlide 滑墙即可）、群体避让队形、掉落物（无掉落系统）、伤害数字与 HUD（P4）、技能 OnHit/OnTakeDamage/Periodic 触发源（确有需要时再立项）。

## 3. 行为模型：参数化状态机

不做行为树。固定五状态，参数全部来自数据：

```
Idle(待机/巡逻) ──发现敌人(距离≤AggroRange)──▶ Chase(追击)
Chase ──距离≤AttackRange──▶ Attack(攻击)      Chase ──距离>DeaggroRange──▶ Idle
Attack ──攻击结算完成──▶ Chase(或按 PreferredRange 走位)
任意状态 ──HP归零──▶ Dead(由实体死亡流程接管)
```

EnemyAIComponent（LogicComponent，挂 EnemyEntity）：

- 决策在 `PhysicsUpdate(TimeService.PhysicsDelta)` 中执行，每物理帧一次（无感知节流需求，留到性能出问题再说）。
- 目标获取：`EntityService.Nearest(hostileFaction, self.Pos, 1, AggroRange)`，复用现有实现，**不使用空壳的 SkillTargetingComponent**。
- 移动：只调 `MovementComponent2D` 现有接口（`MoveTowards` / `Stop`），AI 不算速度。
- 攻击：AI 只做"距离门槛 + 冷却"判定，实际施放走 `SkillSystem.RequestCast`，目标解析/伤害/效果全部复用 SkillExecutor 链路。
- 多技能规则：AI 主攻技能 = `Abilities[0]`（按 AttackCooldown 施放）；Abilities 中**目标为 Self 的 Instant 技能**视为自体增益，由 AI 以固定 8s 独立冷却自动施放（不需要距离判定）。除此之外不施放其他技能。
- 走位（远程怪）：距离 < PreferredRange - 40 → 后撤；距离 > PreferredRange + 40 → 追击；带 40px 滞回带防抖。
- 受击硬直：本阶段不做 Hurt 状态（玩家已有击退效果，敌人受击表现交给 P7 闪白）。

### 行为参数（EnemyConfig.Behavior）

| 参数 | 类型 | 说明 |
|---|---|---|
| AggroRange | float | 发现敌人距离（默认 300） |
| DeaggroRange | float | 脱战距离（默认 AggroRange × 1.5） |
| AttackRange | float | 发起攻击距离（默认 40，近战） |
| AttackCooldown | float | AI 层攻击间隔秒（默认 1.5） |
| PreferredRange | float | 远程保持距离，0 = 无走位（近战） |
| PatrolRadius | float | 待机巡逻半径，0 = 站桩（默认 0） |

## 4. 数据 Schema 扩展

### EnemyConfig（Scripts/Customization/EnemyConfig.cs）

新增两个可空字段（保持旧数据兼容——缺省时 EnemyAIComponent 走默认参数、无技能则不攻击）：

```csharp
public EnemyBehaviorData Behavior;      // 上述六参数
public List<string> Abilities;          // 技能 id 列表（第一项 = AI 主攻技能）
```

`EnemyBehaviorData` 为普通数据类（非 Resource），由 WorkshopLoader 从 JSON 解析。

### JSON（plugins/workshop/enemies/*.json）

```json
{
  "Id": "enemy_knight", "Name": "尸鬼武士",
  "CollisionRadius": 16, "SpriteFramesPath": "res://UI/EnemyKnightSpriteFrames.tres",
  "Stats": { "max_health": 40, "move_speed": 80, "physical_damage": 8, "armor": 2 },
  "Behavior": { "AggroRange": 320, "AttackRange": 42, "AttackCooldown": 1.2, "PreferredRange": 0 },
  "Abilities": ["EnemyMeleeStrike"]
}
```

WorkshopLoader.ParseEnemyFile 扩展解析 Behavior/Abilities；坏字段告警跳过（沿用现有容错风格）。

## 5. 实体与工厂改造

### EnemyEntity（Scripts/Characters/Enemies/EnemyEntity.cs）

- `OnSetup()` 追加装配：`EnemyAIComponent`、`ProjectileSpawnerComponent`（**PoolSize 调小为 8**，避免每敌人预建 50 节点；池耗尽现场新建的兜底已存在）。
- 新增 `InitializeSkillSystem()`（镜像 Player.cs 的实现）：new SkillSystem → AddChild → Initialize → 按 `Abilities` 列表 `SkillRegistry.AttachAbilities` / LearnSkill；无 Abilities 时跳过（纯站桩怪仍可用）。
- 死亡流程改造：订阅自身 DeathEvent → 播 `dead` 动画（PlayAndLock）→ 禁用 AI 组件与碰撞（set CollisionLayer/Mask = 0）→ 动画时长（缺动画则 0.8s 兜底）后 QueueFree。死亡期间不可再被选中/命中。ExitTree 的 EntityService 注销链路保持不变。

### EnemyFactory

- `CreateEnemy` 显式设置 `Faction = FactionType.Enemy`（当前默认 Neutral 的问题一并修复）。
- 注入 Behavior/Abilities 到实体。

## 6. 技能与投射物

### 新增技能数据（Data/Skills/*.tres，全部走现有五维配置）

| 技能 Id | 形态/投放/目标 | 效果 | 使用者 |
|---|---|---|---|
| EnemyMeleeStrike | Standard / Instant / Nearest | Damage(物理) | 近战小怪 |
| EnemyBolt | Standard / Projectile(enemy_bolt) / Direction | Damage(灵术) | 远程小怪 |
| EnemyEliteStrike | Standard / Instant / Nearest | Damage + Knockback | 精英 |
| EnemyEliteFrenzy | Standard / Instant / Self | Buff(attack_speed +30%, 3s) | 精英（AI 冷却 8s 施放一次） |

### 投射物阵营过滤（关键修复）

现状缺陷：`ProjectileComponent.CanHitTarget` 只排除发射者，碰撞 mask 写死玩家层 → 敌人投射物会误伤友军、打不到玩家。修复方案：

1. **逻辑过滤**：`CanHitTarget` 增加 `FactionRelations.HostileTo(owner.Faction, target.Faction)` 判定（owner 从 Payload/spawner 宿主实体取）。
2. **物理 mask**：投射物 spawn 时按发射方阵营设置 Area2D collision_mask——玩家方 → 敌人层+环境层；敌方 → 玩家层+环境层。层级约定沿用现状：玩家=bit0(1)、投射物=bit1(2)、敌人=bit2(4)、环境=bit3(8)，写入规则文档。
3. 新投射物 `enemy_bolt`：PrefabPath = Prefabs/Projectiles/EnemyBolt.tscn（Fireball.tscn 复制、色调改冷青——占位），注册进 ProjectileRegistry（零基础伤害，载荷驱动，速度 300，寿命 2.5s）。

## 7. 波次生成器 WaveSpawner

场景节点（Node2D，挂 Lvl1），配套 `WaveData`（Resource，Data/Levels/Lvl1Waves.tres）：

```
WaveData:
  Waves: List<WaveEntry>
WaveEntry:
  EnemyId: string          // WorkshopLoader.GetEnemy(id)
  Count: int
  SpawnInterval: float     // 同波内逐个放出的间隔（默认 0.5s）
  WaveDelay: float         // 上一波清空后到本波的延迟（默认 2s）
```

- 出生点：WaveSpawner 的 Marker2D 子节点集合，轮转分配 + RandomService 抖动。
- 生成：`EnemyFactory.CreateEnemy(cfg)` → AddChild → 设置位置；计入存活表（自身字典 + 订阅 DeathEvent 移除，不依赖 EntityService 计数——Neutral 实体会污染）。
- 事件：`OnWaveStarted(int)` / `OnWaveCleared(int)` / `OnAllWavesCleared()`（EventBus 或 C# event，P2 关卡线消费）。
- 计时全部走 TimeService 服务时钟（规则红线：禁自驱时间）。
- API：`Start()` / `Reset()`（清存活表与定时队列，配合 GameRoot.Reset）。

## 8. 占位美术（临时，不进美术圣经流程）

按 DefaultPlayer2SpriteFrames.tres 的 AtlasTexture 切帧模式，为三套敌人各建一个 SpriteFrames .tres（128×128 横条动作图，动画名契约 idle/walk/hurt/dead/attack1）：

| 敌人 | 素材源 | 行为定位 |
|---|---|---|
| 尸鬼武士（近战） | Asserts/Enemy/Knight_1 | 追身近战 |
| 鸦天狗（远程） | Asserts/Enemy/Karasu_tengu | 保持距离放 enemy_bolt |
| 山武法师（精英） | Asserts/Enemy/Yamabushi_tengu | 强化近战 + 自体增益 |

数值初稿（P8 统一调参）：近战 HP40/攻8/冷却1.2s；远程 HP25/术6/保持250px/冷却2s；精英 HP150/攻12/增益8s一次。

## 9. 测试计划

新增 `Scenes/EnemyAITest.tscn` + `Scripts/Test/EnemyAITest.cs`（沿用 Check/Frames/PhysicsFrames/EntityService 清零收尾模式），小节：

- A1 生成装配：WaveSpawner 放出骑士 → 实体注册、Faction=Enemy、技能装配成功
- A2 追击：玩家进入 AggroRange → 敌我距离持续缩小
- A3 近战攻击：进入 AttackRange → 玩家 HP 下降（订阅 DamageEvents 断言）
- A4 远程行为：鸦天狗保持在 PreferredRange 带内并施放 enemy_bolt
- A5 阵营过滤：敌弹从另一敌人身上掠过不命中；玩家火球命中敌人
- A6 死亡流程：击杀 → dead 动画 → 实体移除 → WaveSpawner 存活数递减
- A7 波次推进：两波 → OnWaveCleared×2 + OnAllWavesCleared
- A8 局边界：清场 → GameRoot.Reset → 第二轮 A1 同样通过

既有 6 个测试场景保持全绿（EnemyFactory 的 Faction 修复与 ProjectileComponent 改动不得破坏 CombatLoopTest）。

## 10. 验收标准

1. EnemyAITest A1-A8 全绿；既有测试全绿。
2. 编辑器运行 Lvl1（临时挂 WaveSpawner+波次数据）：三种敌人出现并可被火球击杀，远程怪会放弹且不误伤友军，玩家会被打死。
3. 敌人行为参数全部来自 JSON/tres，代码中无具体敌人硬编码。
4. 投射物碰撞层级约定已写入 .lingma/rules/godot_dev.md。

## 11. 风险

| 风险 | 对策 |
|---|---|
| 敌人同帧全员追击导致围死玩家 | 数值层控制（P8）；本阶段仅保证机制正确 |
| 投射物 mask 动态改动破坏既有玩家火球 | A5 与 CombatLoopTest 双回归覆盖 |
| 每敌人私有投射物池内存放大 | PoolSize=8 + 池耗尽兜底；若仍超标，P7 前再做共享池 |
| MoveAndSlide 滑墙卡角 | 竞技场地图无复杂障碍；出问题在 P2 关卡线处理 |
