# 技能体系优化设计文档(Skill System Optimization)

日期:2026-09-08
状态:已评审(头脑风暴确认,含"目标×投放×效果"三层组合升级)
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

**目标**:以灵活性与可扩展性为准,把技能体系重构为「目标 × 投放 × 效果」三层组合 + 实体侧能力服务,并打通真实执行(火球术可打怪 + 一个 buff 例子),覆盖 top-down 2D 常见技能类型。

**已确认的关键决策**:
- 首要目标 = **骨架重构 + 打通执行**,分阶段(先骨架、后执行)。
- 新增技能方式 = **数据 + 模块组合**(绝大多数新技能配数据+挑模块,零代码;全新机制才写一个新模块)。
- 技能模型 = **目标(Targeting)× 投放(Delivery)× 效果(Effects)** 三层正交组合。
- 执行验收样板 = **火球术全链路 + 一个 buff 例子**。
- 技能数据本期 = **内置 `.tres`**(修 schema + 统一注册表);JSON mod 化后续再议。

### 做成(本阶段验收标准)
1. 技能核心分层落地:`SkillDefinition`(不可变模板)/ `SkillInstance`(每持有者运行时)/ `ISkillDelivery`(投放模块)/ `ISkillEffect`(效果模块)/ `SkillCastContext` / 服务层。
2. **模块目录(分类法)落地**:目标/投放/效果三类枚举齐全(见 §4),内容作者据此组合;本阶段**实现子集**:投放 `Projectile`/`Instant`/`Aura`,效果 `Damage`/`Buff`(其余标记为"后续批次")。
3. 火球术全链路:配置 → 施放 → 发射投射物 → 命中 → 目标 `current_health` 减少 → 资源扣减 → 冷却阻断;buff 例子:挂 `Modifier`、期间影响数值、到期移除。
4. 统一注册表:`SkillRegistry` 升级为技能库,`SkillDataLoader` 退役。
5. `SkillData` schema 修复(`Targeting`/`Delivery`/`Effects` 结构 + `DamageType` 等),`FireBallSkillData.tres` 对齐。
6. 控制台自检(headless)+ 编辑器可视验证;`dotnet build` 0 错误,主流程不破坏。

### 不做(砍掉或延后)
- 技能 JSON mod 化(第三方自定义技能)——后续。
- 表现层完整实现(音效/特效播放)——本期只留事件口。
- 冷却缩减/急速(CDR)等进阶数值——沿用 StatDef,后续按需接。
- 目录里标注"后续批次"的模块(Beam/Summon/PersistentZone/Movement/MeleeArc 等)——先占接口与目录,实现分批。

## 3. 核心分层与类型

技能不再是实体/节点,拆三层 + 服务层:

**1) `SkillDefinition`(模板,不可变数据)**
改造自现有 `SkillData`(保留类名减少资源 churn):id/名称/描述/图标、施法时间/冷却/施法范围、资源成本、**目标配置(Targeting)**、**投放配置(Delivery)**、**效果列表(Effects)**。数据一经加载只读。

**2) `SkillInstance`(每持有者一份运行时)**
引用 `SkillDefinition` + owner + 当前等级 + 当前状态(Ready/Casting/Cooldown)+ 冷却到期时间。`UpgradeSkill()` 只改实例 `Level`;"按等级算实际值"以实例 Level 为输入(definition 只存基础值),杜绝共享 `.tres` 被污染。

**3) 两类行为模块(纯 C# 对象,无场景节点)**
```csharp
public interface ISkillDelivery {
    void Deliver(SkillCastContext ctx);   // 决定"何时何地"作用于哪些目标,并调用 Effects
}
public interface ISkillEffect {
    void Apply(SkillEffectContext ctx);   // 对单个目标"做什么"
}
```

**4) `SkillCastContext` / `SkillEffectContext`**
`SkillCastContext`:owner、definition、level、目标集合、目标点、算好的数值快照(伤害/消耗)。`SkillEffectContext`:目标个体 + 数值快照 + 来源技能。

**5) 服务层(实体侧能力,与技能解耦)**
`DamageService` / `TargetingService` / `ProjectileService` / `CooldownService` / 资源提供(`ISkillOwner` + StatContainer)。技能施放时调用;内部复用已有组件算法(见 §6)。

**关键原则**:数据(Definition)与运行时(Instance)分离;技能(纯逻辑)与表现/物理(实体与组件)分离;目标、投放、效果三个维度正交、可任意组合、各自可独立测试。

## 4. 模块目录(分类法)——覆盖 top-down 2D 常见技能

技能 = **Targeting × Delivery × Effects**,组合的笛卡尔积覆盖绝大多数 top-down 技能。

### 4.1 目标 Targeting(决定"作用对象")

| 类型 | 含义 | 关键参数 |
|---|---|---|
| `Self` | 自身 | — |
| `Direction` | 朝向方向(常配扇形) | 扇形角、距离 |
| `TargetPoint` | 指向点/地面(鼠标) | 落点半径 |
| `Nearest` | 最近 N 个敌人 | 数量、最大距离 |
| `AroundSelf` | 自身周围 | 半径、数量 |
| 通用 | 阵营过滤 | allies/enemies/neutrals |

### 4.2 投放 Delivery(决定"怎么送达")

| 类型 | 对应常见技能 | 关键参数 | 本阶段 |
|---|---|---|---|
| `Instant` | 闪电链、标记、点杀 | 连锁数/链距 | ✅ |
| `Projectile` | 火球、弹幕 | ProjectileId、数量、扩散角、速度、穿透、反弹 | ✅ |
| `Aura` | 光环、护体 | 半径、跟随 | ✅ |
| `GroundAoE` | 火墙、陨石、新星 | 半径、延迟 | 后续 |
| `MeleeArc` | 挥砍、环形斩 | 扇形角、半径 | 后续 |
| `PersistentZone` | 陷阱、毒圈 | 区域半径、时长、tick 间隔 | 后续 |
| `Beam` | 引导激光 | 长度、时长、tick 间隔 | 后续 |
| `Movement` | 冲刺、闪现、冲撞 | 距离/速度、是否冲撞 | 后续 |
| `Summon` | 召唤物 | 实体 id、数量、存续 | 后续 |

### 4.3 效果 Effects(决定"做什么")

| 类型 | 含义 | 关键参数 | 本阶段 |
|---|---|---|---|
| `Damage` | 直接伤害 | 数值来源(Stat/固定)、伤害类型、是否暴击/元素 | ✅ |
| `Buff` | 属性增益 | StatDefId、加值/百分比、时长、层数 | ✅ |
| `Heal` | 治疗 | 数值来源、目标 | 后续 |
| `Debuff` | 减益 | 同 Buff,数值为负 | 后续 |
| `DoT` | 持续伤害 | 每 tick 伤害、时长、间隔 | 后续 |
| `HoT` | 持续治疗 | 每 tick 治疗、时长、间隔 | 后续 |
| `CrowdControl` | 眩晕/减速 | CC 类型、强度、时长 | 后续 |
| `ApplyStatus` | 自定义状态 | 状态 id | 后续 |

### 4.4 组合示例(同一套模块,零新代码)

- 火球 = `Direction` × `Projectile` × [`Damage`]
- 冰霜新星 = `AroundSelf` × `GroundAoE` × [`Damage`, `CrowdControl`]
- 闪电链 = `Nearest` × `Instant`(连锁) × [`Damage`]
- 光环 = `Self` × `Aura` × [`Buff`]
- 冲刺斩 = `Direction` × `Movement`(+MeleeArc) × [`Damage`]
- 毒陷阱 = `TargetPoint` × `PersistentZone` × [`DoT`]

### 4.5 数据形态

`SkillDefinition` 内:
```
Targeting: { Type: "Direction", Params: { ArcAngle: 45, Distance: 600 } }
Delivery:  { Type: "Projectile", Params: { ProjectileId: "fireball", Count: 1, Speed: 420 } }
Effects: [ { Type: "Damage", Params: { DamageStat: "magical_damage", DamageType: "Fire", Percent: 1.0 } } ]
```

**可扩展性**:新机制 = 写一个 `ISkillDelivery`/`ISkillEffect` 实现 + 在 `DeliveryRegistry`/`EffectRegistry` 注册 `Type → 工厂`,内容作者配一段配置即可;不改技能核心、不改已有技能。

## 5. 注册表与 schema 修复

- **统一注册表**:`Customization/SkillRegistry` 升级为"技能库":内置 `.tres` 路径清单 → 加载 `SkillDefinition` → 按 `SkillId` 索引;暴露 `Get(id)`/`All()`/`Contains(id)`。`SkillDataLoader` 与 `SkillSystem.EnsureDataLoader` **删除**。
- **模块注册表**:新增 `DeliveryRegistry`/`EffectRegistry`(静态,`Type(string) → 工厂`),内容作者可见的模块目录与之一致。
- **SkillData schema 修复**:新增 `Targeting`/`Delivery`/`Effects` 结构、`DamageType` 枚举、`RequireTarget`、`ProjectileId`;删除旧 `StatusEffects/Damage/HealAmount`;合并 `EffectType`/`StatusEffectType` 为一套。
- **SkillSlot 沿用**:`AttachAbilities` 挂的 `SkillSlot`(存 SkillData)作为"已装配技能"来源,据此建 `SkillInstance`。

## 6. 与实体/组件的对接

- **`ISkillOwner`(精简重定义)**:`{ Node2D GetNode2D(); StatContainer GetStatContainer(); }`;玩家/敌人已实现 `IStatOwner`,补 `GetNode2D` 即可。旧 `GetNode2DOwner`/`ISkillTarget` 空壳**删除**,目标用 `Node2D` 表达。
- **`TargetingService`**:无状态,按 `Targeting` 配置解析目标(模式/范围/阵营/数量),输入 owner 位置+朝向+候选(按 `Faction` 筛选场景实体)。复用 `SkillTargetingComponent` 规则。
- **`DamageService`**:从 owner/target 的 StatContainer 组装 `SkillDamageInfo`,调 `DamageCalculationComponent` 算法 → `FinalDamage` 写回目标 `current_health`;命中事件供 HUD/受击表现监听。
- **`ProjectileService`**:复用 `ProjectileSpawnerComponent` 对象池,抽成技能可调用的发射接口;投射物命中套用 `Effects`。
- **`BuffEffect`**:目标 `StatContainer.AddModifier(ModifierInstance)`,到期自动移除。
- **表现**:模块只发事件,owner 上 `SkillAudioComponent`/`SkillVFXComponent` 监听(本期只留事件口)。

## 7. 迁移策略(旧类处置)

| 处置 | 文件 |
|---|---|
| 重写/改造 | `BaseSkill` → 拆为 `SkillDefinition`+`SkillInstance`+投放/效果模块(不再继承实体);`SkillManager` → 重建为 `SkillInstance` 容器(纯 C#);`SkillSystem` → 精简 facade;`SkillData` → 补 `Targeting/Delivery/Effects` schema(保留类名) |
| 退役删除 | `SkillDataLoader`、`SkillCooldownManager`、`SkillContext`、`SkillEffectProcessor`、旧 `ISkillOwner`/`ISkillTarget`(重定义) |
| 保留 | `Customization/SkillRegistry`(升级)、`SkillSlot`、`Components/DamageCalculation`、`Components/SkillTargeting`、`Components/ProjectileSpawner`、`Projectiles/*`、`Numerical/*` |

- **分阶段**:Phase A(骨架:类型拆分 + 注册表 + schema 修复,编译绿、旧类清理)→ Phase B(执行:服务 + 投放/效果模块 + 火球/buff 样板 + 测试)。
- **兼容**:旧 `ISkill`/`BaseSkill` 经确认无玩法调用者,可安全重写;`FireBallSkillData.tres` 按新 schema 更新。

## 8. 验收与测试

- **验收样板**:火球术全链路 + buff 例子(见 §2),证明"目标×投放×效果"组合可用。
- **控制台自检(仿 ConfigLoaderTest)**:造伪 owner(`StatContainer`),注册火球+buff,`Cast`,断言:资源被扣、目标 `current_health` 降低、冷却阻断、buff 生效与到期移除;纯逻辑、headless 可跑。
- **编辑器可视验证**:demo 场景让火球打到 `EnemyEntity`,敌人血量可见变化。
- **回归**:`dotnet build` 0 错误;Lvl1/主流程不破坏。

## 9. 风险与边界

- "数据 + 模块组合"覆盖**可参数化的同类差异**;全新投放/效果类型仍需写一个新模块实现——一次代码后即成为可配置能力。此边界已与用户确认。
- `DamageCalculationComponent`/`SkillTargetingComponent`/`ProjectileSpawnerComponent` 现为 `LogicComponent`;本期以"抽服务/复用算法"接入,不整体迁移,避免范围失控。
- `SkillDefinition`(原 SkillData)字段一旦发布需向后兼容:只增不改语义。本期属 schema 定型期,`FireBallSkillData.tres` 允许调整。
- 旧类删除按"确认无调用者"为准;若实现中发现遗漏引用,先对齐再删。

## 10. 后续(不在本期)

- 目录中"后续批次"的投放/效果模块(Beam/Summon/PersistentZone/Movement/MeleeArc/GroundAoE 与 Heal/Debuff/DoT/HoT/CC)按需分批实现。
- 技能 JSON mod 化(与 players/enemies 管线统一)。
- 表现层(音效/特效)按模块事件接线。
- 冷却缩减/急速等进阶数值。
