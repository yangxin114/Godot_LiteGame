# 技能体系优化设计文档(Skill System Optimization)

日期:2026-09-08
状态:已评审(含"施放形态×触发×目标×投放×效果"五维组合升级)
目标分支:dev

## 1. 背景与现状诊断

Godot_LiteGame 的 `Scripts/Skills/*` 是一套"能编译的空转壳":施放/状态/效果流程齐全,但没有可执行内核、没有可扩展入口,且背负多笔结构债。上一阶段已新增 `Customization/SkillRegistry`(静态内置技能表)与 `SkillSlot`(装配锚点),与既有的场景树单例 `SkillDataLoader` 职责重叠。

现状问题清单(按严重度):

1. **继承错误**:`BaseSkill.cs:22` 继承 `CharacterEntity`(CharacterBody2D)。技能是"数据+施放逻辑",却被做成带碰撞体的物理节点,靠 Godot `Timer` 节点跑冷却/施法;每个技能实例=一个物理节点。
2. **无执行钩子**:没有虚方法让具体技能定义"做什么"。`ActivateSkillEffects`(BaseSkill.cs:692)只映射状态效果;`FireBallSkill.tscn` 仅挂 `BaseSkill`、零行为;`SkillManager.LearnSkill`(SkillManager.cs:132)写死 `new BaseSkill()`,无法创建具体技能。
3. **两套实现各自为政**:`Scripts/Skills` 是"流程骨架+全是桩",真实能力躺在 `Components/`:`DamageCalculationComponent.CalculateSkillDamage`、`SkillTargetingComponent`、`ProjectileSpawnerComponent`(对象池)三者零对接;效果处理器(`DamageEffectHandler` 等)全是 `// 这里应该调用实际的伤害系统` 的桩。
4. **资源系统是假的**:`GetCurrentResourceAmount`(BaseSkill.cs:608)硬编码 100f,`ConsumeResource` 直接 return true,未接 StatContainer(`current_mana/max_mana` 已在 StatDefDataLoader)。
5. **接口臃肿(违反接口隔离)**:`ISkill` 30+ 成员(施放/状态/资源/管理/效果/10 事件)。
6. **冷却逻辑重复**:`BaseSkill._cooldownTimer` 与 `SkillCooldownManager` 并存且几乎未接线。
7. **注册表重复**:`SkillDataLoader`(场景树单例,扫不存在的 `res://Data/Skills`)与静态 `SkillRegistry` 并存。
8. **类型错位**:`SkillManager/SkillSystem.SkillOwner` 是 `ISkill`,而 `BaseSkill.SkillOwner` 是 `ISkillOwner`;`CastSkill(ISkill, Vector2?)` vs `CastSkill(ISkillTarget)`,只能 `as` 强转并丢位置参数。
9. **共享资源被就地改写**:`SkillData.Level++`(BaseSkill.cs:446)污染共享 `.tres`。
10. **数据漂移**:`FireBallSkillData.tres` 写了 `RequireTarget/BaseDamage/DamageType`,`SkillData` 无此字段被静默丢弃;`EffectType`(ISkill)与 `StatusEffectType`(SkillData)两套枚举靠手工映射。
11. **死代码**:`SkillContext` 无人用;旧 `ISkillOwner/ISkillTarget` 只有 `GetNode2DOwner/GetNode2DTarget`,实体未实现。

## 2. 目标与范围

**目标**:以灵活性与可扩展性为准,把技能体系重构为「施放形态 × 触发 × 目标 × 投放 × 效果」五维正交组合 + 实体侧能力服务,并打通真实执行,覆盖 top-down 2D 常见技能类型。

**已确认的关键决策**:
- 首要目标 = **骨架重构 + 打通执行**,分阶段(先骨架、后执行)。
- 新增技能方式 = **数据 + 模块组合**(绝大多数新技能配数据+挑模块,零代码;全新机制才写一个新模块)。
- 技能模型 = **施放形态(CastForm)× 触发(Trigger)× 目标(Targeting)× 投放(Delivery)× 效果(Effects)**。
- **覆盖维度**:① 新投放/效果机制 ② 施放形态 ③ 触发/条件 ⑤ 手感与表现(击退/僵直 + 表现事件契约);④ 视野/地形/掩体**不纳入**本期(仅加轻量目标过滤器)。
- Trigger 条件 = **纯声明式**(枚举条件 + And/Or 组合),不引入脚本钩子。
- 执行验收样板 = **火球术全链路 + 一个 buff 例子**(另加一个演示"被动触发"的例子)。
- 技能数据本期 = **内置 `.tres`**(修 schema + 统一注册表);JSON mod 化后续再议。

### 做成(本阶段验收标准)
1. 技能核心分层落地:`SkillDefinition` / `SkillInstance` / `ICastFormBehavior` / `ISkillDelivery` / `ISkillEffect` / 触发器解析 / `SkillCastContext` / 服务层。
2. **目录(分类法)落地**:五维枚举齐全(见 §4);内容作者据此组合。本阶段**实现子集**:CastForm `Standard`;Trigger `OnCast`(默认)+`OnHit/OnKill/Periodic`+`Chance`+简单 Condition;Delivery `Projectile`/`Instant`/`Aura`;Effects `Damage`/`Buff`/`CrowdControl(Knockback)`;表现事件契约(Shake/Hitstop/SFX/VFX)。
3. 火球术全链路 + buff 例子 + 一个"被动触发"例子(如 击杀触发回血/增益)。
4. 统一注册表:`SkillRegistry` 升级为技能库,`SkillDataLoader` 退役。
5. `SkillData` schema 修复(五维结构),`FireBallSkillData.tres` 对齐。
6. 控制台自检(headless)+ 编辑器可视验证;`dotnet build` 0 错误,主流程不破坏。

### 不做(砍掉或延后)
- 技能 JSON mod 化——后续。
- 表现层播放实现(震屏/停顿/音效/特效的实际播放)——本期只定义事件契约并发射,消费者(相机/音频/输入)后续接。
- 冷却缩减/急速等进阶数值——沿用 StatDef,后续按需接。
- 目录中"后续批次"的模块(Beam/Summon/Charge/Toggle/Combo 等)——先占目录,实现分批。
- 视野(LoS)/墙体掩体/地形查询——不纳入本期。

## 3. 核心分层与类型

技能不再是实体/节点,拆三层 + 服务层:

**1) `SkillDefinition`(模板,不可变数据)**
改造自现有 `SkillData`(保留类名):id/名称/描述/图标、资源成本、**施放形态(CastForm)**、**触发(Trigger)**、**目标(Targeting)**、**投放(Delivery)**、**效果列表(Effects)**、时间/范围。数据一经加载只读。

**2) `SkillInstance`(每持有者一份运行时)**
引用 `SkillDefinition` + owner + 当前等级 + 当前状态(Ready/Casting/Cooldown/Toggled)+ 冷却到期时间 + 充能/蓄力/连段等运行时。`UpgradeSkill()` 只改实例 `Level`;"按等级算实际值"以实例 Level 为输入,杜绝共享 `.tres` 被污染。

**3) 行为模块(纯 C# 对象,无场景节点)**
```csharp
public interface ICastFormBehavior {      // 施放形态:控制"如何施放/持续"
    void OnCast(SkillCastContext ctx);
    void OnTick(SkillCastContext ctx, float delta);   // 充能/蓄力/开关需要
    void OnRelease(SkillCastContext ctx);             // 蓄力/连段需要
}
public interface ISkillDelivery {          // 投放:决定"何时何地"作用于哪些目标
    void Deliver(SkillCastContext ctx);
}
public interface ISkillEffect {            // 效果:对单个目标"做什么"
    void Apply(SkillEffectContext ctx);
}
```

**4) 上下文与触发器**
`SkillCastContext`:owner、definition、level、目标集合、目标点、数值快照、触发来源。`SkillEffectContext`:目标个体 + 数值快照 + 来源技能。触发器为**声明式配置**,由 `TriggerEvaluator` 解析(命中/击杀/受击/周期 + Chance + 声明式 Condition)。

**5) 服务层(实体侧能力,与技能解耦)**
`DamageService` / `TargetingService` / `ProjectileService` / `CooldownService` / 资源提供(`ISkillOwner` + StatContainer)。技能施放时调用;内部复用已有组件算法(见 §6)。

**关键原则**:数据(Definition)与运行时(Instance)分离;技能(纯逻辑)与表现/物理(实体与组件)分离;五个维度正交、可任意组合、各自可独立测试。

## 4. 模块目录(分类法)——覆盖 top-down 2D 常见技能

技能 = **施放形态 × 触发 × 目标 × 投放 × 效果**。

### 4.1 施放形态 CastForm(决定"如何施放/持续")

| 类型 | 含义 | 关键参数 | 本阶段 |
|---|---|---|---|
| `Standard` | 单次施放(默认) | — | ✅ |
| `Charge` | 蓄力分层,松手释放 | 层数、每层耗时、是否可移动 | 后续 |
| `Charges` | 充能次数 | 最大层数、充能间隔 | 后续 |
| `Passive` | 被动,常驻,由 Trigger 驱动 | 生效条件 | 后续 |
| `Toggle` | 开关型 | 开启/持续消耗 | 后续 |
| `Combo` | 连段序列 | 段序列(每段复用 Delivery/Effects) | 后续 |

### 4.2 触发 Trigger(决定"何时触发")

- 触发源:`OnCast`(默认)/`OnHit`/`OnKill`/`OnTakeDamage`/`Periodic`(间隔)
- 修饰:`Chance`(0-1)、`Condition`(声明式)、`TargetScope`(触发对象)
- 挂载层级:技能级默认 + 效果级覆盖
- **条件表达式(纯声明式)**:`Condition = { Type: "HealthBelow"|"HealthAbove"|"HasTag"|"HasStatus"|"DistanceWithin", Params: {...} }`,支持 `And`/`Or` 嵌套组合。
- 本阶段实现:`OnCast`(默认)+ `OnHit`/`OnKill`/`Periodic` + `Chance` + 简单 Condition 子集;复杂 And/Or 嵌套后续。

### 4.3 目标 Targeting(决定"作用对象")

| 类型 | 含义 | 关键参数 |
|---|---|---|
| `Self` | 自身 | — |
| `Direction` | 朝向方向(常配扇形) | 扇形角、距离 |
| `TargetPoint` | 指向点/地面(鼠标) | 落点半径 |
| `Nearest` | 最近 N 个敌人 | 数量、最大距离 |
| `AroundSelf` | 自身周围 | 半径、数量 |
| 通用 | 阵营过滤、轻量 Filters | allies/enemies/neutrals;血量最低/最远/标记/自定义谓词 |

(视野 LoS / 地形掩体不在本期,见 §2。)

### 4.4 投放 Delivery(决定"怎么送达")

| 类型 | 对应常见技能 | 关键参数 | 本阶段 |
|---|---|---|---|
| `Instant` | 点杀、连锁 | 连锁数/链距 | ✅ |
| `Projectile` | 火球、弹幕 | ProjectileId、数量、扩散角、速度、穿透、反弹 | ✅ |
| `Aura` | 光环、护体 | 半径、跟随 | ✅ |
| `Homing` | 追踪弹 | 转向速率、追踪目标 | 后续 |
| `Orbit` | 环绕弹 | 环绕半径/角速度 | 后续 |
| `Split` | 分裂弹 | 分裂数量/时机 | 后续 |
| `Ricochet` | 反弹 | 反弹次数、墙壁/目标 | 后续 |
| `Lob` | 抛物线投掷(手雷) | 投掷速度/弧线 | 后续 |
| `GroundAoE` | 火墙、陨石、新星 | 半径、延迟 | 后续 |
| `MeleeArc` | 挥砍、环形斩 | 扇形角、半径 | 后续 |
| `PersistentZone` | 陷阱、毒圈 | 区域半径、时长、tick 间隔 | 后续 |
| `Beam` | 引导激光 | 长度、时长、tick 间隔 | 后续 |
| `Movement` | 冲刺、闪现、冲撞 | 距离/速度、是否冲撞 | 后续 |
| `Summon` | 召唤物 | 实体 id、数量、存续 | 后续 |

### 4.5 效果 Effects(决定"做什么")

| 类型 | 含义 | 关键参数 | 本阶段 |
|---|---|---|---|
| `Damage` | 直接伤害 | 数值来源(Stat/固定)、伤害类型、是否暴击/元素 | ✅ |
| `Buff` | 属性增益 | StatDefId、加值/百分比、时长、层数 | ✅ |
| `CrowdControl` | 控制(含击退/僵直/眩晕/减速) | CC 类型、强度、时长 | ✅(Knockback 子型) |
| `Heal` | 治疗 | 数值来源、目标 | 后续 |
| `Debuff` | 减益 | 同 Buff,数值为负 | 后续 |
| `DoT` | 持续伤害 | 每 tick 伤害、时长、间隔 | 后续 |
| `HoT` | 持续治疗 | 每 tick 治疗、时长、间隔 | 后续 |
| `Execute` | 斩杀阈值 | 阈值、额外伤害 | 后续 |
| `PercentHealthDamage` | 按生命百分比伤害 | 百分比 | 后续 |
| `Shield` | 护盾/吸收 | 吸收量/比例、时长 | 后续 |
| `ElementalReaction` | 元素反应 | 反应类型、乘区 | 后续 |
| `ApplyStatus` | 自定义状态 | 状态 id | 后续 |

### 4.6 表现事件契约(维度 5)

模块/服务只发射**表现事件**,不直接操作相机/音频/输入:
- `ShakeEvent`(震屏)、`HitstopEvent`(顿帧)、`SfxEvent`(音效)、`VfxEvent`(特效)。
- 消费者(相机层、音频层、输入层)订阅事件总线并自行播放;本阶段定义事件类型 + 在命中/施放处发射,播放实现后续接。

### 4.7 组合示例(同一套模块,零新代码)

- 火球 = `Standard` × `OnCast` × `Direction` × `Projectile` × [`Damage`]
- 冰霜新星 = `Standard` × `OnCast` × `AroundSelf` × `GroundAoE` × [`Damage`,`CrowdControl(Stun)`]
- 闪电链 = `Standard` × `OnCast` × `Nearest` × `Instant(连锁)` × [`Damage`]
- 护体光环 = `Standard` × `OnCast` × `Self` × `Aura` × [`Buff`]
- 冲刺斩 = `Standard` × `OnCast` × `Direction` × `Movement`+`MeleeArc` × [`Damage`,`CrowdControl(Knockback)`]
- 毒陷阱 = `Standard` × `OnCast` × `TargetPoint` × `PersistentZone` × [`DoT`]
- 击杀回血(被动)= `Passive` × `OnKill(Chance/HealthBelow)` × `Self` × `Instant` × [`Heal`]
- 蓄力重炮 = `Charge` × `OnCast` × `Direction` × `Projectile` × [`Damage`]

### 4.8 数据形态

`SkillDefinition` 内:
```
CastForm:  { Type: "Standard" }
Trigger:   { On: "OnCast", Chance: 1.0, Condition: { Type: "HealthBelow", Params: { Value: 0.3 } } }
Targeting: { Type: "Direction", Params: { ArcAngle: 45, Distance: 600 } }
Delivery:  { Type: "Projectile", Params: { ProjectileId: "fireball", Count: 1, Speed: 420 } }
Effects: [ { Type: "Damage", Params: { DamageStat: "magical_damage", DamageType: "Fire", Percent: 1.0 } } ]
```

**可扩展性**:新机制 = 写一个 `ICastFormBehavior`/`ISkillDelivery`/`ISkillEffect` 实现 + 在对应 `Registry` 注册 `Type → 工厂`,内容作者配一段配置即可;不改技能核心、不改已有技能。

## 5. 注册表与 schema 修复

- **统一技能库**:`Customization/SkillRegistry` 升级为技能库:内置 `.tres` 路径清单 → 加载 `SkillDefinition` → 按 `SkillId` 索引;`Get(id)`/`All()`/`Contains(id)`。`SkillDataLoader` 与 `SkillSystem.EnsureDataLoader` **删除**。
- **模块注册表**:`CastFormRegistry`/`DeliveryRegistry`/`EffectRegistry`(静态,`Type(string) → 工厂`);Trigger 为声明式配置,由 `TriggerEvaluator` 解析,无注册表。
- **SkillData schema 修复**:新增五维结构 + `DamageType` 枚举 + `RequireTarget` + `ProjectileId`;删除旧 `StatusEffects/Damage/HealAmount`;合并 `EffectType`/`StatusEffectType`。
- **SkillSlot 沿用**:`AttachAbilities` 挂的 `SkillSlot`(存 SkillData)作为"已装配技能"来源,据此建 `SkillInstance`。

## 6. 与实体/组件的对接

- **`ISkillOwner`(精简重定义)**:`{ Node2D GetNode2D(); StatContainer GetStatContainer(); }`;玩家/敌人已实现 `IStatOwner`,补 `GetNode2D` 即可。旧 `GetNode2DOwner`/`ISkillTarget` 空壳**删除**,目标用 `Node2D` 表达。
- **`TargetingService`**:无状态,按 `Targeting` 配置解析目标(模式/范围/阵营/数量/Filters)。复用 `SkillTargetingComponent` 规则。
- **`DamageService`**:从 owner/target 的 StatContainer 组装 `SkillDamageInfo`,调 `DamageCalculationComponent` 算法 → `FinalDamage` 写回目标 `current_health`;命中事件供 HUD/受击表现监听。
- **`ProjectileService`**:复用 `ProjectileSpawnerComponent` 对象池,抽成技能可调用的发射接口;投射物命中套用 `Effects` 与触发评估。
- **`BuffEffect`/`CrowdControl(Knockback)`**:Buff → `StatContainer.AddModifier`;击退 → owner 的 `MovementComponent2D.Knockback`。
- **表现**:模块发射表现事件(§4.6),相机/音频/输入订阅;本期只定义契约并发射。

## 7. 迁移策略(旧类处置)

| 处置 | 文件 |
|---|---|
| 重写/改造 | `BaseSkill` → 拆为 `SkillDefinition`+`SkillInstance`+CastForm/Delivery/Effect 模块(不再继承实体);`SkillManager` → 重建为 `SkillInstance` 容器(纯 C#);`SkillSystem` → 精简 facade;`SkillData` → 补五维 schema(保留类名) |
| 退役删除 | `SkillDataLoader`、`SkillCooldownManager`、`SkillContext`、`SkillEffectProcessor`、旧 `ISkillOwner`/`ISkillTarget`(重定义) |
| 保留 | `Customization/SkillRegistry`(升级)、`SkillSlot`、`Components/DamageCalculation`、`Components/SkillTargeting`、`Components/ProjectileSpawner`、`Projectiles/*`、`Numerical/*` |

- **分阶段**:Phase A(骨架:类型拆分 + 注册表 + schema 修复,编译绿、旧类清理)→ Phase B(执行:服务 + CastForm/Trigger/Delivery/Effect 模块 + 火球/buff/被动样板 + 测试)。
- **兼容**:旧 `ISkill`/`BaseSkill` 经确认无玩法调用者,可安全重写;`FireBallSkillData.tres` 按新 schema 更新。

## 8. 验收与测试

- **验收样板**:火球术全链路 + buff 例子 + 被动触发例子(击杀触发),证明五维组合可用。
- **控制台自检(仿 ConfigLoaderTest)**:造伪 owner(`StatContainer`),注册火球/buff/被动,`Cast`,断言:资源被扣、目标 `current_health` 降低、冷却阻断、buff 生效与到期移除、被动在 OnKill 触发、Knockback 施加;纯逻辑、headless 可跑。
- **编辑器可视验证**:demo 场景让火球打到 `EnemyEntity`,敌人血量可见变化。
- **回归**:`dotnet build` 0 错误;Lvl1/主流程不破坏。

## 9. 风险与边界

- "数据 + 模块组合"覆盖**可参数化的同类差异**;全新投放/效果/施放形态仍需写一个新模块实现——一次代码后即成为可配置能力。
- `DamageCalculationComponent`/`SkillTargetingComponent`/`ProjectileSpawnerComponent` 现为 `LogicComponent`;本期以"抽服务/复用算法"接入,不整体迁移。
- `SkillDefinition`(原 SkillData)字段一旦发布需向后兼容:只增不改语义。本期属 schema 定型期,`FireBallSkillData.tres` 允许调整。
- 纯声明式条件存在表达上限(复杂 if-else 表达不了);超出时按约定"新增一个效果/投放模块"而非引入脚本。此边界已与用户确认。
- 旧类删除按"确认无调用者"为准;若实现中发现遗漏引用,先对齐再删。

## 10. 后续(不在本期)

- 目录中"后续批次"模块(Charge/Charges/Passive/Toggle/Combo 施放形态;Homing/Orbit/Split/Ricochet/Lob/GroundAoE/MeleeArc/PersistentZone/Beam/Movement/Summon 投放;Heal/Debuff/DoT/HoT/Execute/PercentHealthDamage/Shield/ElementalReaction/ApplyStatus 效果)按需分批实现。
- 表现层(震屏/顿帧/音效/特效)按事件契约接线。
- 技能 JSON mod 化(与 players/enemies 管线统一)。
- 冷却缩减/急速等进阶数值;视野(LoS)/地形掩体目标规则。
