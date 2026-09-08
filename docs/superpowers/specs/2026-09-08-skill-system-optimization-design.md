# 技能体系优化设计文档(Skill System Optimization)

日期:2026-09-08
状态:已评审(五维组合 + 表现层/数值/实体服务/状态层/输入/UI 全量纳入)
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

**目标**:以灵活性与可扩展性为准,把技能体系重构为「施放形态 × 触发 × 目标 × 投放 × 效果」五维正交组合 + 实体侧能力服务,打通真实执行与完整表现,覆盖 top-down 2D 常见技能类型,并补齐数值、状态、输入、UI 等专业游戏必需的能力。

**已确认的关键决策**:
- 首要目标 = **骨架重构 + 打通执行 + 表现/数值/状态/输入/UI 接入**,分阶段(骨架→执行→表现与接入)。
- 新增技能方式 = **数据 + 模块组合**;技能模型 = **施放形态 × 触发 × 目标 × 投放 × 效果**。
- **覆盖维度**:① 新投放/效果机制 ② 施放形态 ③ 触发/条件 ⑤ 手感与表现;④ 视野(LoS)/掩体/地形不纳入(仅轻量 Filters)。
- Trigger 条件 = **纯声明式**(无脚本钩子)。
- **表现层完整实现**(音效/特效/震屏/顿帧)纳入本期。
- **CDR/急速等进阶数值**沿用 StatDef 纳入本期,并定义"技能参数←Stat 缩放"接线约定。
- **实体查询服务 / 状态效果实例层 / 输入绑定+目标指示 / UI 读取接口** 纳入本期(UI 只定义接口,面板后续)。
- 技能数据本期 = 内置 `.tres`;JSON mod 化后续。

### 做成(本阶段验收标准)
1. 核心分层:`SkillDefinition` / `SkillInstance` / `ICastFormBehavior` / `ISkillDelivery` / `ISkillEffect` / 触发器解析 / `SkillCastContext` / 服务层。
2. 五维目录落地(§4);本阶段实现子集:CastForm `Standard`;Trigger `OnCast`(默认)+`OnHit/OnKill/Periodic`+`Chance`+简单 Condition;Delivery `Projectile/Instant/Aura`;Effects `Damage/Buff/CrowdControl(Knockback)`。
3. **实体服务 `EntityService`**:实体注册/注销、阵营索引、空间网格查询(最近 N/范围内)、归属(summoner/owner)。
4. **状态效果实例层 `StatusEffectManager`**:统一承载 Buff/Debuff/DoT/HoT/CC(来源/时长/叠层/刷新/净化/免疫/冲突),数值型映射到 `StatContainer.Modifier`。
5. **数值接线约定**:CDR/急速/技能伤害加成/范围/投射物数/持续时间 ← StatDef 映射表(§4.9),接入 owner StatContainer 与 `DamageCalculationComponent`。
6. **表现层完整**:`ShakeEvent/HitstopEvent/SfxEvent/VfxEvent` 契约 + 空间绑定 + 对象池 + `AudioManager` 映射,消费者(相机/输入/音频/VFX 管理器)实现播放。
7. **输入绑定 + 目标指示**:攻击键→技能槽映射;瞄准指示器/施法范围预览(最简)。
8. **UI 读取接口**:技能栏列表/冷却剩余/资源条数值的查询接口(面板后续)。
9. 统一注册表:`SkillRegistry` 升级为技能库,`SkillDataLoader` 退役。
10. `SkillData` schema 修复(五维结构),`FireBallSkillData.tres` 对齐。
11. 验收样板:火球全链路 + buff 例子 + 被动触发例子;控制台自检 + 编辑器可视验证;`dotnet build` 0 错误,主流程不破坏。

### 不做(砍掉或延后)
- 技能 JSON mod 化、名称/描述本地化——后续。
- UI 面板/HUD 的实际渲染(只定义接口)——后续。
- 目录中"后续批次"模块(Beam/Summon/Charge/Toggle/Combo 等)——先占目录。
- 视野(LoS)/墙体掩体/地形查询——不纳入本期。
- 施法手感进阶(cast buffering、取消窗口、动画锁定、时间缩放语义)——留口,后续。
- 存档(技能等级/解锁/充能状态)、测试框架、热重载——后续。

## 3. 核心分层与类型

技能不再是实体/节点,拆三层 + 服务层:

**1) `SkillDefinition`(模板,不可变数据)** — 改造自 `SkillData`(保留类名):id/名称/描述/图标、资源成本、`CastForm`、`Trigger`、`Targeting`、`Delivery`、`Effects`、时间/范围。只读。

**2) `SkillInstance`(每持有者一份运行时)** — 引用 Definition + owner + 等级 + 状态(Ready/Casting/Cooldown/Toggled)+ 冷却到期时间 + 充能/蓄力/连段运行时。升级只改实例 Level,杜绝污染共享 `.tres`。

**3) 行为模块(纯 C# 对象)**
```csharp
public interface ICastFormBehavior { void OnCast(SkillCastContext ctx); void OnTick(SkillCastContext ctx, float delta); void OnRelease(SkillCastContext ctx); }
public interface ISkillDelivery { void Deliver(SkillCastContext ctx); }
public interface ISkillEffect  { void Apply(SkillEffectContext ctx); }
```

**4) 上下文与触发器** — `SkillCastContext`(owner/definition/level/目标/目标点/数值快照/触发来源)、`SkillEffectContext`(目标个体+数值快照+来源)。触发器为声明式配置,由 `TriggerEvaluator` 解析。

**5) 服务层(实体侧能力)**
- `DamageService` / `TargetingService` / `ProjectileService` / `CooldownService` / 资源提供(`ISkillOwner`+StatContainer)
- **`EntityService`**:实体注册/阵营索引/空间查询/归属
- **`StatusEffectManager`**:状态效果实例层
- **`StatScaling`**:技能参数←Stat 缩放
- **表现总线**:`Shake/Hitstop/Sfx/Vfx` 事件 + 消费者

**关键原则**:数据与运行时分离;技能纯逻辑与表现/物理分离;五维正交可组合可测;实体/状态/数值/输入/UI 各自独立服务。

## 4. 模块目录(分类法)——覆盖 top-down 2D 常见技能

技能 = **施放形态 × 触发 × 目标 × 投放 × 效果**。

### 4.1 施放形态 CastForm

| 类型 | 含义 | 关键参数 | 本阶段 |
|---|---|---|---|
| `Standard` | 单次施放(默认) | — | ✅ |
| `Charge` | 蓄力分层 | 层数、每层耗时、可移动 | 后续 |
| `Charges` | 充能次数 | 最大层数、充能间隔 | 后续 |
| `Passive` | 被动(Trigger 驱动) | 生效条件 | 后续 |
| `Toggle` | 开关型 | 开启/持续消耗 | 后续 |
| `Combo` | 连段序列 | 段序列 | 后续 |

### 4.2 触发 Trigger

- 触发源:`OnCast`(默认)/`OnHit`/`OnKill`/`OnTakeDamage`/`Periodic`
- 修饰:`Chance`、`Condition`(声明式)、`TargetScope`;层级:技能级默认 + 效果级覆盖
- 条件(纯声明式):`HealthBelow/HealthAbove/HasTag/HasStatus/DistanceWithin`,支持 `And/Or`
- 本阶段:`OnCast` + `OnHit/OnKill/Periodic` + `Chance` + 简单 Condition

### 4.3 目标 Targeting

| 类型 | 含义 | 关键参数 |
|---|---|---|
| `Self` / `Direction` / `TargetPoint` / `Nearest` / `AroundSelf` | 自身/朝向/落点/最近N/周围 | 扇形角、距离、数量、半径 |
| 通用 | 阵营过滤、轻量 Filters | allies/enemies/neutrals;血量最低/最远/标记/谓词 |

### 4.4 投放 Delivery

| 类型 | 常见技能 | 参数 | 本阶段 |
|---|---|---|---|
| `Instant` | 点杀、连锁 | 连锁数/链距 | ✅ |
| `Projectile` | 火球、弹幕 | ProjectileId、数量、扩散、速度、穿透、反弹 | ✅ |
| `Aura` | 光环 | 半径、跟随 | ✅ |
| `Homing`/`Orbit`/`Split`/`Ricochet`/`Lob` | 追踪/环绕/分裂/反弹/投掷 | 见名 | 后续 |
| `GroundAoE`/`MeleeArc`/`PersistentZone`/`Beam`/`Movement`/`Summon` | 范围/近战/持续区/引导/位移/召唤 | 见名 | 后续 |

### 4.5 效果 Effects

| 类型 | 含义 | 参数 | 本阶段 |
|---|---|---|---|
| `Damage` | 伤害 | 数值来源、类型、暴击/元素 | ✅ |
| `Buff` | 增益 | StatDefId、加值/百分比、时长、层数 | ✅ |
| `CrowdControl` | 控制(击退/僵直/眩晕/减速) | 类型、强度、时长 | ✅(Knockback) |
| `Heal`/`Debuff`/`DoT`/`HoT`/`Execute`/`PercentHealthDamage`/`Shield`/`ElementalReaction`/`ApplyStatus` | 见名 | 见名 | 后续 |

### 4.6 状态效果实例层(StatusEffectManager)

- 统一承载 Buff/Debuff/DoT/HoT/CC 的运行时实例:**来源、剩余时长、叠层、刷新策略(refresh/stack/max)、净化(cleanse)、免疫(immunity)、冲突规则**。
- 数值型状态(如 +攻击)映射为 `StatContainer.Modifier`;控制型状态挂到目标的"控制状态集",供移动/输入组件查询(眩晕→禁移动、减速→速度乘区)。
- 与 `EffectRegistry` 的效果模块分工:效果模块负责"怎么产生",状态层负责"怎么存在与结束"。

### 4.7 表现事件契约(完整实现)

- 事件类型:`ShakeEvent`(全局震屏)、`HitstopEvent`(顿帧)、`SfxEvent`(音效)、`VfxEvent`(特效),支持**空间绑定**(跟随实体/固定位置)。
- 消费者:`CameraFollow`(Shake)、输入/时间层(Hitstop)、`AudioManager`(Sfx)、VFX 管理器(对象池,复用特效粒子)。
- 音效映射:技能事件 → 资源 id(`SkillId` 或行为事件名 → sfx),由配置或约定解析。

### 4.8 组合示例

- 火球 = `Standard`×`OnCast`×`Direction`×`Projectile`×[`Damage`]
- 冰霜新星 = `Standard`×`OnCast`×`AroundSelf`×`GroundAoE`×[`Damage`,`CC(Stun)`]
- 闪电链 = `Standard`×`OnCast`×`Nearest`×`Instant(连锁)`×[`Damage`]
- 护体光环 = `Standard`×`OnCast`×`Self`×`Aura`×[`Buff`]
- 冲刺斩 = `Standard`×`OnCast`×`Direction`×`Movement`+`MeleeArc`×[`Damage`,`CC(Knockback)`]
- 毒陷阱 = `Standard`×`OnCast`×`TargetPoint`×`PersistentZone`×[`DoT`]
- 击杀回血(被动)= `Passive`×`OnKill(Chance/Condition)`×`Self`×`Instant`×[`Heal`]
- 蓄力重炮 = `Charge`×`OnCast`×`Direction`×`Projectile`×[`Damage`]

### 4.9 数值接线约定(StatScaling)

| 技能参数 | StatDef(现有/新增) | 计算规则 |
|---|---|---|
| 冷却 | `cooldown_reduction`(新增) | `cd × (1 − min(cdr, 0.6))` |
| 施法时间 | `cast_speed`(已有) | `cast / (1 + cast_speed_bonus)` |
| 攻速 | `attack_speed`(已有) | 攻击间隔同理 |
| 技能伤害 | `skill_damage`(新增)或复用 `magical/physical_damage` | flat + percent(increased/more)分层 |
| 范围 | `area_of_effect`(已有) | 半径乘区 |
| 投射物数 | `additional_projectiles`(新增,Mechanic 类) | 数量 +N |
| 持续时间 | `skill_duration`(新增) | 时长乘区 |

- 统一三乘区约定:flat(加值)→ percent(increased,加法)→ more(乘法),映射到 `StatContainer` 的最终值。
- `DamageCalculationComponent` 的 `SkillDamageBonus/StatusEffectBonus` 等字段正式接 owner StatContainer。

### 4.10 数据形态

`SkillDefinition`:
```
CastForm: { Type: "Standard" }
Trigger:  { On: "OnCast", Chance: 1.0, Condition: { Type: "HealthBelow", Params: { Value: 0.3 } } }
Targeting:{ Type: "Direction", Params: { ArcAngle: 45, Distance: 600 } }
Delivery: { Type: "Projectile", Params: { ProjectileId: "fireball", Count: 1, Speed: 420 } }
Effects:  [ { Type: "Damage", Params: { DamageStat: "magical_damage", DamageType: "Fire", Percent: 1.0 } } ]
```

## 5. 注册表与 schema 修复

- **统一技能库**:`Customization/SkillRegistry` 升级为技能库(内置 `.tres` 路径清单 → `SkillDefinition` → 按 `SkillId` 索引);`SkillDataLoader` 与 `SkillSystem.EnsureDataLoader` **删除**。
- **模块注册表**:`CastFormRegistry`/`DeliveryRegistry`/`EffectRegistry`(`Type → 工厂`);Trigger 由 `TriggerEvaluator` 解析。
- **实体注册表**:`EntityService` 维护实体索引与阵营/空间分区。
- **SkillData schema**:补五维结构 + `DamageType`/`RequireTarget`/`ProjectileId`;删 `StatusEffects/Damage/HealAmount`;合并 `EffectType`/`StatusEffectType`。
- **SkillSlot 沿用**:作为"已装配技能"来源,据此建 `SkillInstance`。

## 6. 与实体/组件的对接

- **`ISkillOwner`(精简重定义)**:`{ Node2D GetNode2D(); StatContainer GetStatContainer(); }`;玩家/敌人已实现 `IStatOwner`,补 `GetNode2D`。旧 `ISkillOwner/ISkillTarget` 空壳删除,目标用 `Node2D` 表达。
- **`TargetingService`**:基于 `EntityService` 做阵营/空间查询(最近 N/范围内),复用 `SkillTargetingComponent` 规则。
- **`DamageService`**:从 owner/target 的 StatContainer 组装 `SkillDamageInfo` → `DamageCalculationComponent` 算法 → `FinalDamage` 写回目标 `current_health`;发命中事件。
- **`ProjectileService`**:复用 `ProjectileSpawnerComponent` 对象池,抽成技能可调用的发射接口;命中套用 Effects + 触发评估。
- **`StatusEffectManager`**:Buff/Debuff/DoT/HoT/CC 落到状态层;数值型映射 `Modifier`,控制型写入目标控制状态集。
- **输入绑定**:`Player` 攻击键经 `InputHandlerComponent` → 技能槽映射 → 施放对应槽技能;`AimIndicator` 提供瞄准/范围预览。
- **UI 接口**:`ISkillHudProvider` 暴露技能栏列表、冷却剩余、资源条数值。
- **表现**:模块发表现事件,相机/音频/输入/VFX 消费者播放。

## 7. 迁移策略(旧类处置)

| 处置 | 文件 |
|---|---|
| 重写/改造 | `BaseSkill`→`SkillDefinition`+`SkillInstance`+模块(不再继承实体);`SkillManager`→`SkillInstance` 容器(纯 C#);`SkillSystem`→精简 facade;`SkillData`→补五维 schema(保留类名) |
| 退役删除 | `SkillDataLoader`、`SkillCooldownManager`、`SkillContext`、`SkillEffectProcessor`、旧 `ISkillOwner/ISkillTarget` |
| 保留 | `Customization/SkillRegistry`(升级)、`SkillSlot`、`Components/DamageCalculation`、`Components/SkillTargeting`、`Components/ProjectileSpawner`、`Projectiles/*`、`Numerical/*`、`Audio/AudioManager` |

- **分阶段**:Phase A(骨架:类型/注册表/schema/EntityService,编译绿)→ Phase B(执行:服务 + 模块 + StatusEffect + StatScaling + 火球/buff/被动样板)→ Phase C(表现 + 输入/aim + UI 接口 + CDR 数值接线)。
- **兼容**:旧 `ISkill`/`BaseSkill` 无玩法调用者,可安全重写;`FireBallSkillData.tres` 按新 schema 更新。

## 8. 验收与测试

- **样板**:火球全链路 + buff + 被动触发;证明五维组合与状态层/表现可用。
- **控制台自检(仿 ConfigLoaderTest)**:造伪 owner(StatContainer)+ 伪 EntityService 实体,`Cast`,断言:资源扣减、目标掉血、冷却阻断、buff 生效与到期、被动 OnKill 触发、Knockback 施加、CDR 使冷却缩短、表现事件被发射;headless 可跑。
- **编辑器可视验证**:demo 场景火球打 `EnemyEntity` 可见掉血 + 特效/音效/震屏反馈;瞄准指示器可见;技能栏冷却显示(接口接线)。
- **回归**:`dotnet build` 0 错误;Lvl1/主流程不破坏。

## 9. 风险与边界

- "数据+模块组合"覆盖**可参数化的同类差异**;全新模块仍需一次代码。
- `DamageCalculation/Targeting/ProjectileSpawner` 现为 `LogicComponent`;以"抽服务/复用算法"接入,不整体迁移。
- `SkillDefinition` 字段一旦发布需向后兼容;本期属 schema 定型期。
- 纯声明式条件有表达上限;超出时按约定"新增模块"而非引入脚本。
- `EntityService` 空间索引起步用**网格哈希**而非四叉树,满足本阶段规模,后续可替换。
- 旧类删除以"确认无调用者"为准。

## 10. 后续(不在本期)

- 目录"后续批次"模块(Charge/Charges/Passive/Toggle/Combo;Homing/Orbit/Split/Ricochet/Lob/GroundAoE/MeleeArc/PersistentZone/Beam/Movement/Summon;Heal/Debuff/DoT/HoT/Execute/PercentHealthDamage/Shield/ElementalReaction/ApplyStatus)。
- 技能 JSON mod 化、名称/描述本地化。
- UI 面板/HUD 实际渲染(已定义接口)。
- 施法手感进阶(cast buffering/取消窗口/动画锁定/时间缩放语义)。
- 存档(技能等级/解锁/充能状态)、测试框架、热重载、LoS/地形目标规则。
