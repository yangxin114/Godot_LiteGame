# 技能体系优化设计文档(Skill System Optimization)

日期:2026-09-08
状态:已评审(头脑风暴七节均已确认)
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

**目标**:以灵活性与可扩展性为准,把技能体系重构为"数据 + 行为模块组合 + 实体侧能力服务",并打通真实执行(火球术可打怪 + 一个 buff 例子)。

**已确认的关键决策**:
- 首要目标 = **骨架重构 + 打通执行**,分阶段(先骨架、后执行)。
- 新增技能方式 = **数据 + 行为模块组合**(绝大多数新技能配数据+挑模块,零代码;全新机制才写一个新行为模块)。
- 执行验收样板 = **火球术全链路 + 一个 buff 例子**。
- 技能数据本期 = **内置 `.tres`**(修 schema + 统一注册表);JSON mod 化后续再议。

### 做成(本阶段验收标准)
1. 技能核心分层落地:`SkillDefinition`(不可变模板)/ `SkillInstance`(每持有者运行时)/ `ISkillBehavior`(可组合行为模块)/ `SkillCastContext` / 服务层(Damage/Targeting/Projectile/Cooldown/Resource)。
2. 火球术全链路:配置 → 施放 → 发射投射物 → 命中 → 目标 `current_health` 减少 → 资源扣减 → 冷却阻断;buff 例子:挂 `Modifier`、期间影响数值、到期移除。
3. 统一注册表:`SkillRegistry` 升级为技能库,`SkillDataLoader` 退役。
4. `SkillData` schema 修复(`DamageType`/`RequireTarget`/`ProjectileId`/目标配置/`Behaviors` 清单),`FireBallSkillData.tres` 对齐。
5. 控制台自检(headless)+ 编辑器可视验证;`dotnet build` 0 错误,主流程不破坏。

### 不做(砍掉或延后)
- 技能 JSON mod 化(第三方自定义技能)——后续。
- 表现层完整实现(音效/特效播放)——本期只留事件口,组件监听。
- 冷却缩减/急速(CDR)等进阶数值——沿用 StatDef,后续按需接。
- 更多行为模块(Heal/AoE/召唤/控制)——预留接口,本阶段只做 Projectile/Damage/Buff。

## 3. 核心分层与类型

技能不再是实体/节点,拆三层 + 服务层:

**1) `SkillDefinition`(模板,不可变数据)**
改造自现有 `SkillData`(保留类名以减少资源 churn):id/名称/描述/图标、施法时间/冷却/施法范围、资源成本、`Behaviors` 行为配置清单、目标选择配置。数据一经加载只读。

**2) `SkillInstance`(每持有者一份运行时)**
引用 `SkillDefinition` + owner + 当前等级 + 当前状态(Ready/Casting/Cooldown)+ 冷却到期时间 + 已实例化的行为模块列表。`UpgradeSkill()` 只改实例 `Level`;"按等级算实际值"的方法以实例 Level 为输入(definition 只存基础值),杜绝共享 `.tres` 被污染。

**3) `ISkillBehavior`(行为模块,纯 C# 对象)**
```csharp
public interface ISkillBehavior {
    void Execute(SkillCastContext ctx);   // 施放时执行一次
}
```
可选附加 `IChannelBehavior`(OnCastStart/OnCastEnd)、`IPeriodicBehavior`(OnTick)等生命周期接口,按需实现。模块无场景节点、可独立测试。

**4) `SkillCastContext`(施放上下文)**
打包 owner、目标集合、目标点、definition、level、算好的数值快照(伤害/消耗等),传给各行为模块;模块间可经 Context 传递中间结果。

**5) 服务层(实体侧能力,与技能解耦)**
`DamageService` / `TargetingService` / `ProjectileService` / `CooldownService` / 资源提供(`ISkillOwner` + StatContainer)。技能施放时调用;内部复用已有组件算法(见 §6)。

**关键原则**:数据(Definition)与运行时(Instance)分离;技能(纯逻辑)与表现/物理(实体与组件)分离;行为可组合、可独立测试。

## 4. 行为模块与数据组合

`SkillDefinition.Behaviors` 为有序 `BehaviorConfig` 清单:

```
Behaviors: [
  { Type: "projectile", Params: { ProjectileId: "fireball", Count: 1, Speed: 420, OnHit: [ {Type:"damage", ...} ] } },
  { Type: "damage",    Params: { DamageStat: "magical_damage", DamageType: "Fire", Percent: 1.0 } },
  ...
]
```

`BehaviorConfig = { Type(string 模块 id) + Params(参数字典/子资源) }`,施放时依序执行。

**本阶段实现的行为模块**:
- `ProjectileBehavior` — 发射投射物(参数:投射物 id、数量、扩散、速度;命中套用 `OnHit` 行为)。复用 `ProjectileService` 对象池。
- `DamageBehavior` — 直接伤害结算(参数:数值来源 Stat/固定值、伤害类型、是否吃暴击/元素)。复用 `DamageService`。
- `BuffBehavior` — 持续属性修饰(参数:StatDefId、加值/百分比、时长、层数)。复用 StatContainer `Modifier`。

**可扩展性**:新机制 = 写一个 `ISkillBehavior` 实现 + 在 `BehaviorRegistry` 注册 `Type → 工厂`,内容作者配一行 `BehaviorConfig`,不改技能核心。

## 5. 注册表与 schema 修复

- **统一注册表**:`Customization/SkillRegistry` 升级为"技能库":内置 `.tres` 路径清单 → 加载 `SkillDefinition` → 按 `SkillId` 索引;暴露 `Get(id)`/`All()`/`Contains(id)`。`SkillDataLoader` 与 `SkillSystem.EnsureDataLoader` 懒加载逻辑**删除**。
- **SkillData schema 修复**:补 `DamageType`(枚举)、`RequireTarget`、`ProjectileId`、目标选择配置(mode/range/count/阵营);用 `Behaviors` 清单替换旧 `StatusEffects/Damage/HealAmount`;合并 `EffectType`/`StatusEffectType` 为一套。
- **SkillSlot 沿用**:`AttachAbilities` 挂在实体上的 `SkillSlot`(存 SkillData)作为"已装配技能"来源,技能系统据此建 `SkillInstance`。

## 6. 与实体/组件的对接

- **`ISkillOwner`(精简重定义)**:改为 `{ Node2D GetNode2D(); StatContainer GetStatContainer(); }`,玩家/敌人已实现 `IStatOwner`,补一个 `GetNode2D` 即可满足。旧 `GetNode2DOwner` 与 `ISkillTarget` 两个空壳**删除**,目标直接用 `Node2D` 表达。
- **`TargetingService`**:无状态,读 `SkillDefinition` 目标配置(mode/范围/阵营/数量),输入 owner 位置+朝向+候选(按 `Faction` 筛选场景实体)。复用 `SkillTargetingComponent` 规则,不要求技能挂组件。
- **`DamageService`**:从 owner/target 的 StatContainer 组装 `SkillDamageInfo`,调 `DamageCalculationComponent` 算法 → `FinalDamage` 写回目标 `current_health`;命中事件供 HUD/受击表现监听。
- **`ProjectileService`**:复用 `ProjectileSpawnerComponent` 对象池,抽成技能可调用的发射接口;投射物命中套用 `OnHit` 行为。
- **`BuffBehavior`**:目标 `StatContainer.AddModifier(ModifierInstance)`(利用 StatModifier/过期机制),到期自动移除。
- **表现**:行为模块只发事件,owner 上 `SkillAudioComponent`/`SkillVFXComponent` 监听(本期只留事件口,不展开)。

## 7. 迁移策略(旧类处置)

| 处置 | 文件 |
|---|---|
| 重写/改造 | `BaseSkill` → 拆为 `SkillDefinition`+`SkillInstance`+行为模块(不再继承实体);`SkillManager` → 重建为 `SkillInstance` 容器(纯 C#);`SkillSystem` → 精简 facade;`SkillData` → 补 schema、加 `Behaviors`(保留类名) |
| 退役删除 | `SkillDataLoader`、`SkillCooldownManager`、`SkillContext`、`SkillEffectProcessor`、旧 `ISkillOwner`/`ISkillTarget`(重定义) |
| 保留 | `Customization/SkillRegistry`(升级)、`SkillSlot`、`Components/DamageCalculation`、`Components/SkillTargeting`、`Components/ProjectileSpawner`、`Projectiles/*`、`Numerical/*` |

- **分阶段**:Phase A(骨架:类型拆分 + 注册表 + schema 修复,编译绿、旧类清理)→ Phase B(执行:服务 + 行为模块 + 火球/buff 样板 + 测试)。
- **兼容**:旧 `ISkill`/`BaseSkill` 经确认无玩法调用者,可安全重写;`FireBallSkillData.tres` 按新 schema 更新。

## 8. 验收与测试

- **验收样板**:火球术全链路 + buff 例子(见 §2),证明行为模块可组合。
- **控制台自检(仿 ConfigLoaderTest)**:造伪 owner(`StatContainer`),注册火球+buff,`Cast`,断言:资源被扣、目标 `current_health` 降低、冷却阻断、buff 生效与到期移除;纯逻辑、headless 可跑。
- **编辑器可视验证**:demo 场景让火球打到 `EnemyEntity`,敌人血量可见变化。
- **回归**:`dotnet build` 0 错误;Lvl1/主流程不破坏。

## 9. 风险与边界

- "数据 + 行为模块组合"覆盖**可参数化的同类差异**;全新机制(新弹道类型、新结算规则)仍需写一个新行为模块——一次代码后即成为可配置能力。此边界已与用户确认。
- `DamageCalculationComponent`/`SkillTargetingComponent`/`ProjectileSpawnerComponent` 现为 `LogicComponent`(依赖实体);本期以"抽服务/复用算法"的方式接入,不整体迁移它们,避免范围失控。
- `SkillDefinition`(原 SkillData)字段一旦发布需向后兼容:只增不改语义。本期仍属 schema 定型期,`FireBallSkillData.tres` 允许被调整。
- 旧类删除按"确认无调用者"为准;若实现中发现遗漏引用,先对齐再删,不强行破坏编译。

## 10. 后续(不在本期)

- 技能 JSON mod 化(与 players/enemies 管线统一)。
- 表现层(音效/特效)按行为事件接线。
- 更多行为模块(Heal/AoE/Summon/Control)与冷却缩减/急速数值。
