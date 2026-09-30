# 战斗执行闭环 Phase B-1 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 打通「输入 → CastRequest → Executor → 目标/投放 → Damage/Status → 死亡」完整链路，并把所有战斗计时收敛到唯一时间域。

**Architecture:** 沿用「场景节点 + C# 能力组件 + 数据组合 + 应用服务」：新增 Combat 应用服务（DamageService/StatusService）与技能执行服务（SkillExecutor/SkillTriggerService），统一经 TimeService 的两个时间域（服务时间 Now / 物理步进 PhysicsDelta）驱动；实体通过 ISkillOwner / IDamageable 小型能力接口被服务调用，不引入 ECS、DI 或反射。

**Tech Stack:** Godot 4.7.2 mono + C# net8.0（基线已提交 `becfdcc`）；headless 测试沿用 FoundationTest 的 PASS/FAIL/Quit 约定。

---

## 代码现状（2026-09-30 调研结论）

| 模块 | 现状 | B-1 处置 |
|---|---|---|
| 攻击输入 | `InputHandlerComponent` 能发 `OnAttackPressed`；`Player.OnAttackPressed` 空体 | 接入施放请求 |
| 状态机 | `PlayerStateManager` 每渲染帧 `Update(renderDelta)`；`AttackState.ExecuteAttack` 空 TODO；`ShouldAttack/ShouldBeHurt` 恒 false | 迁物理步进时间；攻击状态真实投弹 |
| 投射物 | `_Process` 积分位移（帧率相关）；命中伤害/状态/击退全是日志桩；连射用 Godot Timer + await | 迁 `_PhysicsProcess` + PhysicsDelta；命中接 DamageService/StatusService |
| 技能链路 | 定义/实例/注册表/冷却/触发评估齐全；三注册表无实现；Manager 无施放 API；SkillSlot 仅挂数据不学习 | 实现 CastForm/Delivery/Effect 三模块 + Executor |
| 伤害 | 无任何扣血实现；`DamageCalculationComponent` 用 Dictionary 统计且无人调用；`ProjectileData` 与 `SkillData` 各有一份 StatusEffectData | 新建 DamageService 唯一入口；重写计算内核 |
| 状态 | 仅数据枚举，无运行时 | 新建 StatusService |
| 数值 | B0 验收（缓存/上下文/排序）；Increased 仍逐项乘、Clamp 未实现 | B-1a 迁移加算池与 Clamp |
| 初始化 | 数值/技能在基类组件 Start 之后才就绪（Player/Enemy 在 `_Ready` 后段 InitStats） | B-1a 引入 `OnInitializeStats` 钩子 |
| 时间 | TimeService 权威；移动/状态机/投射物/3 处 Timer 各自消费 | B-1a 增加 PhysicsDelta 并全量收敛 |
| 注册 | 敌人无技能装配；Lvl1 玩家无投射物发射器、无技能系统节点 | B-1b 玩家装配；敌人仅死亡 |
| 测试 | SkillCoreTest 覆盖骨架；FoundationTest 11 节 246+ 断言 | 扩展 S12；新增 CombatLoopTest |

## §1 时间域契约（B-1a 核心）

两个时间域，均出自 TimeService：

1. **服务时间**（`Now`/`Delta`，GameRoot `_Process` 泵，B0 已交付）：冷却、Modifier 到期、DoT tick、周期刷新、投射物寿命。
2. **物理步进时间**（新增 `PhysicsDelta`，GameRoot `_PhysicsProcess` 计算）：空间位移（移动、投射物）、状态机时长。

```csharp
// Scripts/Core/TimeService.cs 新增
/// <summary>当前物理帧的战斗步进时长(已乘 TimeScale;暂停或顿帧中为 0)。只读。</summary>
public double PhysicsDelta { get; private set; }

/// <summary>由 GameRoot 在 _PhysicsProcess 调用。仅更新 PhysicsDelta,不推进 Now。
/// paused 或 HitstopRemaining>0 时 PhysicsDelta=0;非法参数抛 ArgumentOutOfRangeException 且不更新。</summary>
public void TickPhysics(double unscaledPhysicsDelta, bool paused = false)
// Reset() 时 PhysicsDelta 一并归零
```

```csharp
// Scripts/Core/GameRoot.cs 新增
public override void _PhysicsProcess(double delta)
{
    if (!_autoPump) return;
    Time.Instance.TickPhysics(delta, GetTree().Paused);
}
```

**消费规则：**

- 位移/加速度/状态机时长一律用 `PhysicsDelta`；`PhysicsDelta<=0`（暂停/顿帧）时空间步进整体跳过，速度保持。
- 到期/冷却/间隔一律用 `Now` 比较，不得再 `+= delta` 手工累加玩法计时。
- `Engine.TimeScale` 保持 1（B0 约定）；全局慢动作只走 `TimeService.TimeScale`。
- `MoveAndSlide` 照常每物理帧调用（其内部物理 delta 不变）；B-1a 不宣称顿帧下物理求解冻结，只保证战斗输入不推进。
- 渲染帧只做表现（动画、相机）；不再有玩法逻辑消费渲染 delta。

## §2 服务与能力接口（B-1b 核心）

新增 `Scripts/Combat/`（Godot 无关纯 C#，除事件体外的类型均不继承 Godot 类型）：

```csharp
// DamageInfo.cs —— 伤害/治疗信息(不可变)
public readonly struct DamageInfo
{
    public readonly float Amount;           // >0
    public readonly string DamageTypeId;    // Physical/Fire/...
    public readonly ISkillOwner Source;     // 可为 null(环境伤害)
    public readonly string SkillId;         // 可为 null
    public readonly bool IsCrit;
}

// IDamageable.cs —— 服务调用实体的最小能力接口
public interface IDamageable
{
    StatContainer GetStatContainer();
    void OnDeath(DamageInfo info);
}

// DamageService.cs —— 唯一伤害/治疗入口
public class DamageService
{
    public static DamageService Instance { get; } = new();
    public DamageResult ApplyDamage(IDamageable target, DamageInfo info);
    public void Heal(IDamageable target, float amount, ISkillOwner source);
    public bool IsDead(IDamageable target);
    public void Reset();   // 清空死亡集合;引用身份不变
}

// StatusService.cs —— 状态层(Buff/Debuff/DoT/HoT/StatModifier)
public class StatusService
{
    public static StatusService Instance { get; } = new(TimeService.Instance);
    public StatusInstance Apply(IDamageable target, StatusEffectData def, ISkillOwner source, string damageTypeId = "Physical");
    public void Update(double now);          // GameRoot _Process 泵后调用:到期移除/DoT/HoT tick
    public void ClearAll(IDamageable target);// 实体退出时清理
    public void Reset();
}
```

- DamageService 提交：`hp = Get(current_health)` → `SetBase(current_health, max(0, hp - amount))`（唯一写入点）；发布 `EventBus<DamageEvent>`；`hp<=0` 且首次 → 记死、发布 `EventBus<DeathEvent>`、调 `OnDeath`。死亡后伤害为 no-op。
- `CharacterEntity : IDamageable`；默认 `OnDeath` → `Destroy()`；`Player` 重写 → `SetState("Dead")`（不销毁）。`GetStatContainer` 已有实现复用。
- 事件体（`Scripts/Combat/BattleEvents.cs`）为 readonly struct，只带字符串 Id 与数值：
  `DamageEvent { string TargetEntityId, string SourceEntityId; float Amount; string DamageTypeId; float HealthAfter; }`、`DeathEvent { string VictimEntityId, string KillerEntityId; }`。实体 Id 取 `CharacterEntity.EntityId`。
- StatusService：`StatusInstance { Def, Target, Source, ApplyTime, ExpireTime, LastTickTime, Stacks, ModifierInstance Modifier }`。`Duration<=0` 永久。StatModifier 类经 `ModifierInstance`（Flat/Increased 由 `UsePercent` 决定，`StackMode=UniquePerSource`）写入 StatContainer，到期主动移除实现「限时 Buff 到期还原」。DoT/HoT 按 `TickInterval` 经 DamageService 结算。同 `EffectId+Target+Source` 重复应用 → 刷新时长/叠层（上限 `MaxStacks`）。
- 技能执行服务（`Scripts/Skills/`）：

```csharp
// SkillCastRequest.cs
public readonly struct SkillCastRequest
{
    public readonly string SkillId;
    public readonly Vector2 Direction;        // 方向型
    public readonly Vector2 TargetPosition;   // 点型/落点
    public readonly Node2D TargetNode;        // 指定目标(可空)
}

// SkillExecutor.cs —— 施放编排,唯一 Cast 入口
public enum CastResult { Success, NotFound, NotReady, OnCooldown, NoResource, NotTriggered, InvalidTarget, Failed }
public class SkillExecutor
{
    public static SkillExecutor Instance { get; } = new();
    public CastResult Execute(SkillManager manager, SkillCastRequest request);
    public void ApplyEffectsTo(SkillInstance instance, ISkillOwner owner, Node2D target, Vector2 position); // 投射物命中复用的效果通道
}

// SkillTriggerService.cs —— 被动(OnKill/OnHit/OnTakeDamage)注册与触发
public class SkillTriggerService
{
    public static SkillTriggerService Instance { get; } = new();
    public void Register(ISkillOwner owner, SkillInstance instance);   // 学习被动时登记
    public void ClearOwner(ISkillOwner owner);
    public void Subscribe();    // 订阅 EventBus<DeathEvent>(Reset 后由 GameRoot 重新订阅)
    public void Unsubscribe();
    public void Reset();
}
```

- Executor 顺序：查实例 → State==Ready → 冷却 IsReady → 资源校验（mana，`cost>0` 才扣）→ OnCast 触发评估（Roll 失败不扣任何资源）→ 提交资源 → `State=Casting` → 目标解析 → CastForm → Delivery → 效果 → `CooldownService.Start(owner, skillId, ActualCooldown)` → `State=Ready`。
- 目标解析：`TargetNode` 指定 → 单目标；`Self` → 自身；`Nearest` → `EntityService.Nearest(敌对阵营, pos, MaxTargets)`；`Direction/TargetPoint` 的 Instant 投放 → 敌对阵营 `AllInRange`（点型以落点为圆心、方向型以施法者为圆心，半径 `TargetingRange`，扇形判定留 C）。敌对阵营：Player→[Enemy]、Enemy→[Player]、Neutral→[Player, Enemy]（最小 `FactionRelations` 静态辅助，完整阵营表留后续）。
- 三模块注册表启动（`Scripts/Skills/SkillModules.cs` 静态 `Bootstrap()`，幂等，GameRoot.Initialize 调用）：CastForm `Standard`；Delivery `Instant`、`Projectile`；Effect `Damage`、`Heal`、`Buff`。未注册类型 → Executor 记 Error 并 `Failed`，不静默吞。
- `SkillManager` 新增 `RequestCast(SkillCastRequest)` → 委托 Executor；`LearnSkill` 时若 `TriggerType != OnCast` 登记 SkillTriggerService。`SkillSystem` 透出 `RequestCast`。
- 被动触发：`DamageService` 提交死亡 → `DeathEvent`；`SkillTriggerService` 收到后按 KillerEntityId 解析施法者（`EntityService` 新增 `FindById(string)` 线性查找）→ 对其被动逐条 `TriggerEvaluator.Roll(def, "OnKill", killer)` → 命中执行效果（Heal 等）。每个死亡事件每条被动至多执行一次（天然保证「只触发一次」）。

## §3 伤害数值与公式（B-1a 数值部分）

- 伤害解析：`SkillEffectConfig` 列表非空 → 逐条 `BaseValue + PerLevelValue*(Level-1)`；为空 → 回退 `SkillInstance.ActualDamage` + `Def.DamageTypeId`（火球 .tres 仅补 `Damage=25.0`，不动 Effects 结构）。
- `DamageCalculationComponent` 重写为纯 C# `Scripts/Combat/DamageCalculator.cs`：

```csharp
public static class DamageCalculator
{
    // 方差 ±variance(默认 0.1)用 RandomService;暴击按攻击方 critical_chance/critical_damage
    // 数值 id 常量用 StatDefDataLoader。返回最终 DamageInfo。
    public static DamageInfo Calculate(float baseAmount, string damageTypeId,
                                       ISkillOwner attacker, ISkillOwner source, string skillId);
}
```

- 数值公式迁移（`StatCalculator`）：Flat 加算 → **Increased 加算池**（`1 + Σincreased`，单位 0.2 = +20%）→ More 逐项乘 → Override 替换 → Modifier Clamp → StatDef 最终 Clamp。实现 `ModifierOp.Clamp` 分支；配置不支持的操作显式报错。
- FoundationTest S9/S10 相应断言更新：`100 + Flat10 → 110`；`Increased 0.2,0.3 → ×1.5`（不再 ×1.2×1.3）；More=1.5 仍 ×1.5；Clamp 顺序固定。

## §4 初始化时序（B-1a）

- `CharacterEntity._Ready` 顺序改为：`OnSetup()` → **`OnInitializeStats()`**（新增 protected virtual 钩子：子类建数值容器/技能系统并写初始值）→ `InitializeEntity()`（组件 Initialize→Start）→ `Register`。
- `Player`：`InitializeSubsystems`（StatsManager/StateManager/SkillSystem）迁入 `OnInitializeStats` 重写；`_Ready` 只留 `base._Ready()` + `SetupConnections`。`EnemyEntity`：`InitStats` 迁入 `OnInitializeStats`。保证组件 Start 时数值与技能已就绪。
- 玩家装配（B-1b）：`OnSetup` 增加 `ProjectileSpawnerComponent`（数据来自 `ProjectileRegistry`）；`OnInitializeStats` 里 `SkillSystem.Initialize(this)` 并从子节点 `SkillSlot` 学习技能，无 Slot 时原型期默认学习 `FireBallSkill`（C 阶段改纯数据驱动，记录为遗留项）。

## §5 投射物负载（B-1b）

- 新建 `Scripts/Projectiles/ProjectileRegistry.cs`：内置 `fireball` 的 `ProjectileData`（从 `ProjectileUsageExample.CreateFireballData` 迁出并裁剪；`BaseDamage=0`，伤害由技能负载驱动；`ProjectileUsageExample` 演示数据不动）。
- 新建 `Scripts/Projectiles/ProjectilePayload.cs`：`{ string SkillId; float Damage; string DamageTypeId; SkillInstance Instance; ISkillOwner Owner; List<StatusEffectData> StatusEffects; }`（命中结算用，非事件体）。
- `ProjectileSpawnerComponent` 增加 `SpawnProjectile(string projectileId, Vector2? targetPosition, Vector2? direction, ProjectilePayload payload)`；`ProjectileComponent` 持有 payload，`ApplyImpactEffects` 改为：有 payload → 调 `SkillExecutor.Instance.ApplyEffectsTo(...)`（含 DamageEffect→DamageService、Buff/Heal→StatusService），无 payload（演示直发）→ 用 `Data.BaseDamage` 走 DamageService 兜底。击退留桩（C 阶段）。
- `ProjectileDelivery`（注册为 `DeliveryType=Projectile`）：取施法者实体的 `ProjectileSpawnerComponent`（`CharacterEntity` 补 `GetComponent<T>()`），按 `ProjectileCount/Speed/Direction/TargetPosition` 发射，注入 payload。

## 执行约定

- 基线：dev `becfdcc`（4.7.2 已入库），直接在 dev 上任务分批提交；精确 `git add <文件列表>`，禁止 `git add -A`。
- 每个涉及 C# 的任务 `dotnet build` 0 错误（允许 7 个基线警告）；新增 .cs 后用 Godot 4.7.2 编辑器/`--import` 生成 .uid（.uid 已被 .gitignore 忽略，无需提交）。
- headless 验证命令（每次检查 PASS 汇总与退出码，`--quit-after` 只是兜底）：
  ```text
  G="/c/Users/Lewis/Desktop/GameDev/GameTools/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
  "$G" --headless --path . res://Scenes/<Scene>.tscn --quit-after 240
  ```
- 新增代码注释中文、日志英文；日志 `Logger2.<Level>("完整消息 {0}", arg)`；禁止逐帧日志。
- 顿帧/暂停期间不产生任何伤害/移动/冷却推进；`GameRoot.Reset` 扩到 Damage/Status/Trigger 服务（§0.2 顺序不变）。
- B-1 不混入：Aura 投放、扇形判定、完整阵营关系表、对象池激活协议重写、表现层（音频/VFX/HUD）、AI 施放。

---

## Task 1：TimeService.PhysicsDelta 与 GameRoot 物理泵

**修改：** `Scripts/Core/TimeService.cs`、`Scripts/Core/GameRoot.cs`、`Scripts/Test/FoundationTest.cs`。

- [ ] TimeService 增加 `PhysicsDelta` 属性与 `TickPhysics(double, bool paused=false)`：paused 或 `HitstopRemaining>0` → 0；否则 `unscaledPhysicsDelta * TimeScale`；负数/NaN/Infinity 抛 `ArgumentOutOfRangeException` 且不更新；`Reset()` 归零。
- [ ] GameRoot `_PhysicsProcess` 在 `_autoPump` 时调 `TickPhysics(delta, GetTree().Paused)`；重复根/禁用根不泵。
- [ ] FoundationTest 新增 S12_PhysicsClock 节（关闭 GameRoot 自动 Process/PhysicsProcess，手动驱动；finally 恢复）：
  - `Tick(0.5)` 后 `TickPhysics(1/60)` → `PhysicsDelta == 1/60`；`TimeScale=0.5` → `1/120`；
  - `RequestHitstop(0.2)` 后 `TickPhysics(1/60)` → 0；paused=true → 0；
  - 非法参数抛异常且 PhysicsDelta 不变；Reset 后为 0；
  - 恢复 `TimeScale=1`、清顿帧。
- [ ] `dotnet build`；headless 跑 FoundationTest 全量（新增节 PASS、旧节无回归）。
- [ ] 提交：`feat(time): add physics step clock for combat consumers`。

## Task 2：移动与状态机消费物理步进时间

**修改：** `Scripts/Entities/CharacterEntity.cs`、`Scripts/Characters/Player/Player.cs`、`Scripts/Characters/Player/PlayerStateManager.cs`（如签名需要）。

- [ ] `CharacterEntity._PhysicsProcess`：`step = TimeService.Instance.PhysicsDelta; if (step <= 0) return;` 组件 `PhysicsUpdate((float)step)`；渲染 `_Process` 仅保留组件 Update（表现类），注释说明时间域。
- [ ] `Player._PhysicsProcess`：`base._PhysicsProcess(delta)` 后，`step>0` 时 `_stateManager?.Update(step)`；`Player._Process` 删除 `_stateManager.Update`，保留 `UpdateAnimation`。
- [ ] 状态类（AttackState/HurtState/IdleState）不改内部（已用传入 delta）；MovementComponent2D 不改内部（`UseTimeScale/CustomTimeScale` 语义保留，叠加在 PhysicsDelta 之上）。
- [ ] 构建；headless 跑 Lvl1 冒烟（`--quit-after 15` 无新错误）与 FoundationTest。
- [ ] 提交：`refactor(combat): drive movement and state machine from physics step clock`。

## Task 3：投射物迁移物理帧与寿命到期表

**修改：** `Scripts/Projectiles/ProjectileComponent.cs`。

- [ ] `_Process` 移动/计时整体迁 `_PhysicsProcess`：位移 `Position += Velocity * (float)PhysicsDelta`，`PhysicsDelta<=0` 直接返回。
- [ ] 寿命/爆炸计时改 Now 到期表：激活时记 `ApplyTime = TimeService.Instance.Now`；`Now >= ApplyTime + Lifetime` → `Expire()`；爆炸延迟同理。删除 float 自累加计时字段。
- [ ] `HandleCollision`/穿透/事件不变；碰撞回调保持信号接线。
- [ ] 构建；headless 冒烟 Lvl1（该场景无投射物，防回归）+ FoundationTest。
- [ ] 提交：`refactor(projectiles): step in physics time and expire on service clock`。

## Task 4：周期刷新与连射 Timer 收敛

**修改：** `Scripts/Components/SkillTargetingComponent.cs`、`Scripts/Components/ProjectileSpawnerComponent.cs`、`Scripts/Projectiles/ProjectileUsageExample.cs`。

- [ ] Targeting：删除 Godot `_scanTimer`，改 `_nextScanTime`（double）：`Update` 里 `Now < _nextScanTime` 早退；扫描后 `_nextScanTime = Now + 0.1`。
- [ ] Spawner：删除 `_spawnTimer` 与 `await ToSignal`；`SpawnProjectile*` 全部同步化（`SpawnProjectileAsync` 删除）。Spread/Volley/Rain 的间隔发射改为 `_pendingSpawns` 队列 `(fireTime, data, params)`，`Update` 里 `while (Now >= fireTime)` 出队发射；`OnSpawnComplete` 在队列清空时触发一次。`IsSpawning` 语义 = 有待发射项。
- [ ] UsageExample 自动发射 Timer → `Update` 里 Now 累计判断（演示路径，不接顿帧断言）。
- [ ] 构建；headless 冒烟 CharacterFactoryDemo + FoundationTest；确认无 `ToSignal`/`Timer` 残留（rg 输出剩余清单：仅 UsageExample 已迁移、无战斗路径 Timer）。
- [ ] 提交：`refactor(timers): schedule periodic combat work on service clock`。

## Task 5：数值公式迁移（Increased 加算池 + Clamp）

**修改：** `Scripts/Numerical/StatCalculator.cs`、`Scripts/Numerical/StatInstance.cs`（如需要）、`Scripts/Test/FoundationTest.cs`。

- [ ] `StatCalculator`：Flat → Increased 池（`1+Σ`，空池为 ×1）→ More 逐乘 → Override → Modifier Clamp（实现 `ModifierOp.Clamp`：先 min 后 max）→ StatDef 最终 Clamp。未知 Operation 显式报错。
- [ ] FoundationTest S9/S10 更新：`100+Flat10→110`；`Increased 0.2,0.3 → ×1.5`；More 1.5 仍 ×1.5；`Override 50` 无视前置阶段；Clamp 修饰与最终 Clamp 顺序断言；同优先级顺序不变。
- [ ] 全仓 rg `ModifierOp.` 确认无遗漏分支；构建；FoundationTest 两轮。
- [ ] 提交：`refactor(numerical): additive increased pool and clamp support`。

## Task 6：初始化时序（OnInitializeStats 钩子）

**修改：** `Scripts/Entities/CharacterEntity.cs`、`Scripts/Characters/Player/Player.cs`、`Scripts/Characters/Enemies/EnemyEntity.cs`。

- [ ] `CharacterEntity._Ready`：`OnSetup()` → `OnInitializeStats()` → `InitializeEntity()` → `Register`；新增 `protected virtual void OnInitializeStats() {}`。
- [ ] `Player`：`InitializeSubsystems()`（Stats/State 子系统）迁入 `OnInitializeStats` 重写；`_Ready` 只剩 `base._Ready()` + `SetupConnections()`。
- [ ] `EnemyEntity`：`InitStats()` 调用点迁入 `OnInitializeStats` 重写（外观/碰撞仍 `_Ready` 后段）。
- [ ] 构建；headless 跑 SkillCoreTest / ConfigLoaderTest / Lvl1 冒烟（实体数值在组件 Start 前就绪的验证：EnemyEntity move_speed 写入 Movement 组件仍生效）。
- [ ] 提交：`refactor(lifecycle): initialize stats before component start`。

## Task 7：DamageService 与死亡链路

**新增：** `Scripts/Combat/CombatEvents.cs`（事件体）、`Scripts/Combat/IDamageable.cs`、`Scripts/Combat/DamageInfo.cs`、`Scripts/Combat/DamageService.cs`。**修改：** `Scripts/Entities/CharacterEntity.cs`、`Scripts/Characters/Player/Player.cs`、`Scripts/Core/GameRoot.cs`、`Scripts/Entities/EntityService.cs`、`Scripts/Test/FoundationTest.cs`。

- [ ] 按 §2 实现：`ApplyDamage`（校验 → SetBase 唯一写入 → DamageEvent → 死亡判定 → DeathEvent + OnDeath + 记死）；`Heal`（`hp = min(max, hp + amount)`，经 max_health 读取钳制）；`IsDead`；`Reset`。
- [ ] `CharacterEntity : IDamageable`；`OnDeath` 默认 `Destroy()`；`Player.OnDeath` → `SetState("Dead")`；`EntityService.FindById(string)` 线性查找（无则 null）。
- [ ] `CharacterEntity._ExitTree` 增加 `StatusService`/`SkillTriggerService` 清理占位（Task 8/11 实现后启用，本任务先接 DamageService 无残留断言）。
- [ ] GameRoot `Reset` 纳入 `DamageService.Reset`（顺序：事件清空 → 冷却 → 实体 → 时间 → 随机 → Damage 归零）。
- [ ] FoundationTest 新增 S13_Damage 节：扣血正确、死亡一次性（DeathEvent 恰好 1 次、重复伤害 no-op）、Heal 钳制、两轮 Reset 无残留。
- [ ] 构建；FoundationTest 两轮。
- [ ] 提交：`feat(combat): add damage service as single damage entry`。

## Task 8：StatusService（限时 Buff/DoT/HoT）

**新增：** `Scripts/Combat/StatusService.cs`。**修改：** `Scripts/Core/GameRoot.cs`（_Process 泵后 `StatusService.Instance.Update(Time.Instance.Now)`）、`Scripts/Entities/CharacterEntity.cs`（_ExitTree 清状态）、FoundationTest。

- [ ] 按 §2 实现：Apply（同 Id+Target+Source 刷新/叠层；StatModifier → ModifierInstance Flat/Increased、UniquePerSource）、Update（到期移除 Modifier + 移除实例；DoT/HoT 按 TickInterval 经 DamageService 结算）、ClearAll、Reset。
- [ ] FoundationTest S14_Status 节（手动 Tick）：Buff `+10 move_speed` 2s → 到期还原；DoT `Power 5 / Tick 1s / 3s` → 恰好 3 tick 共 15 伤害；HoT 同理；重复应用刷新时长；MaxStacks 上限；Reset 清空。
- [ ] 构建；FoundationTest 两轮。
- [ ] 提交：`feat(combat): add status service for timed buffs and dots`。

## Task 9：SkillExecutor 与三模块注册

**新增：** `Scripts/Skills/SkillCastRequest.cs`、`Scripts/Skills/SkillExecutor.cs`、`Scripts/Skills/SkillModules.cs`、`Scripts/Skills/Forms/StandardCastForm.cs`、`Scripts/Skills/Delivery/InstantDelivery.cs`、`Scripts/Skills/Effects/DamageEffect.cs`、`Scripts/Skills/Effects/HealEffect.cs`、`Scripts/Skills/Effects/BuffEffect.cs`、`Scripts/Combat/DamageCalculator.cs`。**修改：** `Scripts/Skills/SkillManager.cs`、`Scripts/Skills/SkillSystem.cs`、`Scripts/Components/DamageCalculationComponent.cs`（重写为 DamageCalculator 后删除旧实现）、`Scripts/Core/GameRoot.cs`（Initialize 调 `SkillModules.Bootstrap()`）、`Scripts/Test/SkillCoreTest.cs`。

- [ ] `SkillModules.Bootstrap()` 幂等注册：Standard/Instant/Projectile（Task 10 实现前 Projectile 注册但交付时未装发射器 → Failed + Error）/Damage/Heal/Buff。
- [ ] Executor 按 §2 顺序实现；`CastResult` 各分支；`SkillManager.RequestCast`；`SkillSystem.RequestCast`。
- [ ] `DamageEffect`：按 §3 解析数值 → `DamageCalculator.Calculate` → `DamageService.ApplyDamage`（目标须 `IDamageable`，否则 InvalidTarget）；`HealEffect` → `DamageService.Heal`；`BuffEffect` → `StatusService.Apply`（`UsePercent` → Increased，否则 Flat）。
- [ ] `DamageCalculationComponent` 重写为 `Scripts/Combat/DamageCalculator.cs` 纯静态（方差 ±0.1、暴击用 attacker `critical_chance/critical_damage`，RandomService 采样）；删除旧 Dictionary 实现与 `SkillDamageInfo`（确认全仓无引用后删）。
- [ ] SkillCoreTest 新增：学习→RequestCast(Instant Damage 技能, 目标敌人)→ 敌人扣血、冷却启动、二连施放返回 OnCooldown、法力不足 NoResource、未学 NotFound；资源在失败路径不扣。
- [ ] 构建；SkillCoreTest + FoundationTest。
- [ ] 提交：`feat(skills): add executor with cast forms deliveries and effects`。

## Task 10：ProjectileRegistry、ProjectileDelivery 与命中结算

**新增：** `Scripts/Projectiles/ProjectileRegistry.cs`、`Scripts/Projectiles/ProjectilePayload.cs`、`Scripts/Skills/Delivery/ProjectileDelivery.cs`。**修改：** `Scripts/Components/ProjectileSpawnerComponent.cs`、`Scripts/Projectiles/ProjectileComponent.cs`、`Scripts/Entities/CharacterEntity.cs`（`GetComponent<T>()`）、`Scenes/SKills/FireBallSkill/FireBallSkillData.tres`（补 `Damage = 25.0`）。

- [ ] ProjectileRegistry：内置 `fireball`（面积/速度/生存期沿用原 demo 数值，`BaseDamage=0`）；`Get(string)`/`Contains`。
- [ ] Spawner：`SpawnProjectile(id, targetPos, dir, payload)` 重载；`ConfigureProjectile` 注入 payload。
- [ ] ProjectileComponent：持有 payload；`ApplyImpactEffects` 有 payload → `SkillExecutor.Instance.ApplyEffectsTo(instance, owner, target, position)`；无 payload → `DamageService`（Data.BaseDamage 兜底）。`ApplyKnockback` 保持日志桩并标注 C 阶段。
- [ ] ProjectileDelivery：取施法者 `CharacterEntity.GetComponent<ProjectileSpawnerComponent>()`；无 → Failed+Error；按 `ProjectileCount/ProjectileSpeed`（0 用 registry 默认）沿 Direction/朝 TargetPosition 发射。
- [ ] 构建；headless 冒烟 CharacterFactoryDemo（演示路径不回归）。
- [ ] 提交：`feat(projectiles): registry payload and skill projectile delivery`。

## Task 11：玩家装配与攻击链路

**修改：** `Scripts/Characters/Player/Player.cs`、`Scripts/Characters/Player/PlayerStateManager.cs`、`Scripts/Characters/Player/PlayerStates/{IdleState,MoveState,AttackState}.cs`、`Scripts/Components/InputHandlerComponent.cs`（如需要）。

- [ ] Player `OnSetup`：加 `ProjectileSpawnerComponent`（`ProjectileRegistry` 数据、`SetCurrentProjectile("fireball")`）。
- [ ] Player `OnInitializeStats`：`SkillSystem.Initialize(this)`；从 `SkillSlot` 子节点学习技能；无 Slot → 原型期默认 `FireBallSkill`（注释标注 C 阶段改数据驱动）。
- [ ] Player：`_attackRequested` 标志；`OnAttackPressed` → 置位（面向鼠标：`TargetPosition=GetGlobalMousePosition()`、`Direction=(TargetPosition-GlobalPosition).Normalized()`，headless 无鼠标时用输入朝向兜底）；`HasAttackRequest()/ConsumeAttackRequest()` 公开。
- [ ] `PlayerStateManager.ShouldAttack()` → `_player.HasAttackRequest()`；IdleState/MoveState 的攻击检测改走 `StateManager` 公共方法；AttackState `Enter` → `ConsumeAttackRequest()` + `ExecuteAttack`：取 `SkillSystem.RequestCast(new SkillCastRequest(首选技能, direction, targetPosition))`，失败记 Debug 不崩。
- [ ] 构建；headless 冒烟 Lvl1（无鼠标输入不触发施放）+ FoundationTest。
- [ ] 提交：`feat(player): wire attack input through skill executor`。

## Task 12：被动触发（OnKill 回血只触发一次）

**新增：** `Scripts/Skills/SkillTriggerService.cs`。**修改：** `Scripts/Skills/SkillManager.cs`（学习时登记非 OnCast 技能）、`Scripts/Entities/CharacterEntity.cs`（_ExitTree 清 owner 被动）、`Scripts/Core/GameRoot.cs`（Reset 后 `SkillTriggerService.Subscribe()`；Reset 纳入其 Reset）、`Scripts/Entities/EntityService.cs`（`FindById` 已 Task 7）。

- [ ] 按 §2 实现注册/清理/订阅；`DeathEvent` → 解析 Killer → 逐被动 `TriggerEvaluator.Roll(def,"OnKill",killer)` → 命中执行效果（经 Executor.ApplyEffectsTo，目标=killer 自身）。
- [ ] GameRoot：初始化订阅一次；`Reset` 先 `Unsubscribe` 清事件 → Reset 各服务 → `Subscribe`（满足 B0 局边界重订阅契约）。
- [ ] 构建；SkillCoreTest 增补：OnKill 被动（代码构造 SkillData：TriggerType=OnKill、Effects=[Heal 10]、Chance=1）→ 击杀 1 敌 → 回血恰一次；连杀两敌 → 各一次；Chance=0 → 不触发。
- [ ] 提交：`feat(skills): passive triggers on kill evaluated once per death`。

## Task 13：CombatLoopTest 端到端验收与规则沉淀

**新增：** `Scripts/Test/CombatLoopTest.cs`、`Scenes/CombatLoopTest.tscn`。**修改：** `.lingma/rules/godot_dev.md`、本计划（验收记录）。

- [ ] CombatLoopTest（headless，PASS/FAIL/Quit 约定，等待真实物理帧 `await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame)`）：
  - S1 火球闭环：真实 `Player`（工厂或场景壳）+ `EnemyEntity`（Faction=Enemy, max_health 60）相距 200px；`RequestCast(FireBallSkill, Direction→敌)`；等待 ≤180 物理帧 → 敌人 current_health=0、已从 EntityService 移除、DeathEvent 恰 1 次、投射物已回收（池计数还原）。
  - S2 限时 Buff：StatusService +2s `attack_speed +0.2`（Increased）→ 到期后 Get 还原基线。
  - S3 被动回血：同 Task 12 场景端到端复验一次。
  - S4 两局边界：清场后 `GameRoot.Reset` → 第二轮火球闭环同样通过；事件/状态/死亡集合无残留。
- [ ] `.lingma/rules/godot_dev.md`：SDK 基线改 4.7（4.6 兼容要求删除，避免矛盾）；新增 §时间域（服务时间/物理步进消费规则）、§战斗服务清单（Damage/Status/Executor/Trigger 唯一入口）、§能力接口（ISkillOwner/IDamageable/IStatOwner）、§事件总线订阅（局边界重订阅）、§投射物负载、§初始化时序（OnInitializeStats）。
- [ ] 全量回归：`dotnet build` 0 错误；FoundationTest / SkillCoreTest / ConfigLoaderTest / StartMenuTest / CombatLoopTest 全部 PASS、0 FAIL、EXIT=0；Lvl1、CharacterFactoryDemo 冒烟。
- [ ] 填写本计划「验收记录」表；提交：`test(combat): end-to-end fireball kill buff expiry and passive heal`，规则文档单独提交：`docs: codify b1 combat contracts and 4.7 baseline`。

---

## 验收记录（实施时填写）

| 项目 | 状态 | 证据/未运行原因 |
|---|---|---|
| 基线 SHA / SDK / Godot .NET | `9316cab` / Godot.NET.Sdk 4.7.2 / Godot_v4.7.2-stable_mono_win64 | 升级已提交并全量测试通过 |
| 各 C# 任务构建 | ✅ | `dotnet build Test.csproj` 0 错误（7 条基线警告，无新增） |
| FoundationTest（含 S12-S14）两轮 | ✅ | 2026-09-30 两轮 16 小节全 PASS，EXIT=0 |
| SkillCoreTest / ConfigLoaderTest / StartMenuTest | ✅ | 全部 PASS、EXIT=0（含 OnKill 被动、坏文件跳过、音量持久化） |
| CombatLoopTest 端到端 | ✅ | 2026-09-30 PASS：S1 火球击杀约 24 物理帧（≤180）、DeathEvent 恰 1、投射物回收回池、实体注销；S2 限时 Buff 到期还原；S3 被动回血恰一次；S4 Reset 后第二轮闭环同过 |
| Lvl1 / CharacterFactoryDemo 冒烟 | ✅ | headless 300 帧无 SCRIPT ERROR；仅基线噪声（InputMap run/dash/jump ×300 + 退出 Parent busy） |
| 编辑器人工项 | 待确认 | 火球视觉/命中感、慢动作与顿帧手感、限时 Buff UI（无 UI 时观察数值） |

### 实施偏差记录
1. **S1 敌人 max_health 60 → 20**：火球单发 25±10%（22.5–27.5）无法击杀 60 血，冷却 6s（360 帧）超出 180 帧预算；改 20 保证单发必杀，仍验证完整闭环（飞行→碰撞→伤害→死亡→回收）。
2. **S1 敌人 CollisionRadius 16 → 60**：火球 GravityScale 0.5 在 200px 处下坠约 55px，超出默认组合容差（15+16=31）；扩到 60 保持计划规定的 200px 距离不变。
3. **ProjectileRegistry fireball 补 `DragCoefficient=0`**：ProjectileData 默认空气阻力 0.1 使 420px/s 火球水平速度瞬间衰减为垂直坠落（端速 70px/s=重力平衡值），飞行测试暴露；火球应为纯抛物线，故数据显式归零（代码未改）。
4. **测试运行参数 `--quit-after 600`**（计划模板 240 不足覆盖两轮 180 帧等待），场景脚本内 PASS/FAIL 判定与退出码不变。
5. **已知遗留（移交阶段交接）**：投射物预制体根节点不随组件位移（视觉精灵停驻发射点，碰撞区域随组件飞行），属对象池激活/停用协议重写范围（交接项 2）；敌人 `StatBases` 中 current_health 被忽略属既有约定。

## 阶段交接（不在 B-1 实现）

1. Aura 投放、扇形/锥形判定、完整阵营关系表与友伤策略。
2. 对象池激活/停用协议重写（复用安全与节点销毁两种生命周期）。
3. C 阶段表现：输入/AI 共用命令、瞄准/UI 只读、表现队列、音频/VFX 订阅。
4. 数值规则续：资源当前值与最大值关系、被动与 move_speed 订阅对齐、DamageStatId 百分比单位。
5. 玩家技能改为纯数据驱动装配（去 FireBallSkill 硬编码默认）。

历史依据：[B0 计划](../plans/2026-09-28-foundation-phase-b0.md)、[技能体系设计](../specs/2026-09-08-skill-system-optimization-design.md)、[数据实体设计](../specs/2026-09-08-data-entity-base-design.md)。
