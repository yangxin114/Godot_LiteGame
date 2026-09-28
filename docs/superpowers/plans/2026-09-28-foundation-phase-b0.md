# 架构地基 Phase B-0 Implementation Plan（代码审阅修订版）

日期：2026-09-28。状态：计划已修订，实施未开始；所有复选框表示未来实施工作。

**目标：** 为 Godot + C# topdown 2D 通用框架建立可重置、可验证的基础，供后续技能执行、状态效果和表现接入复用。沿用场景节点、能力组件和数据组合，不引入 ECS、DI 容器或反射注册。

**代码依据：** 当前 HEAD `8c702b5` 与工作区。代码现状、设计契约、执行步骤和阶段验收统一维护在本文件中。历史技能设计仍作为方向依据，但其中已被 Phase A 替换的类不再视为当前问题。

**技术基线：** C# / net8.0；已提交 `Test.csproj` 使用 Godot.NET.Sdk 4.6.0，用户当前未提交版本是 4.7.2。B0 默认兼容已提交基线，不将“本机配置为 4.7.2”视为版本升级已提交或验证完成。

**实施方式：** 按依赖顺序逐项执行。可使用执行计划工作流；技能不可用不构成必须安装或停止的条件。本计划不要求自动创建子代理。本轮仅修订文档，不执行下列代码任务。

---

## 代码现状与框架目标

| 模块 | 代码证据 | 判断 |
|---|---|---|
| 数据装配 | `Customization/WorkshopLoader.cs`、`PlayerFactory.cs`、`EnemyFactory.cs` | JSON 覆盖、数据校验、场景壳与外观分离已经可复用；应继续沿用 |
| 实体与能力 | `Entities/CharacterEntity.cs`、`Components/IComponent.cs`、`LogicComponent.cs` | Godot 节点持有普通 C# 组件，已有 Initialize/Start/Update/PhysicsUpdate/Cleanup；生命周期尚有缺陷 |
| 数值 | `Numerical/StatContainer.cs`、`StatCalculator.cs`、`ModifierDef.cs` | 基础值、分阶段 Modifier、上下文标签已存在；缓存、刷新和公式契约需要补齐 |
| 技能组合骨架 | `Skills/SkillData.cs`、`SkillInstance.cs`、`SkillRegistries.cs` | Phase A 已把定义与运行时拆开；不能继续把旧设计中的 BaseSkill 等历史问题写成当前现状 |
| 技能持有 | `Skills/SkillManager.cs`、`SkillSystem.cs`、`Customization/SkillSlot.cs` | Manager 实际继承 Node，Slot 与执行尚未打通；“纯 C#”不等于“无 Godot 依赖” |
| 目标与投射物 | `Components/SkillTargetingComponent.cs`、`ProjectileSpawnerComponent.cs`、`Projectiles/ProjectileComponent.cs` | 有查询、投放、池化基础，但部分目标指标和伤害/状态应用仍是桩 |
| 基础设施 | `AutoLoadStart.cs`、`Scenes/SceneManager.cs`、`Audio/AudioManager.cs`、`Logs/*` | 可直接复用；应补服务边界、退出清理与音频复用正确性 |

当前适合渐进改造为“场景节点 + C# 能力组件 + 数据组合 + 应用服务”的单世界框架。不需要先引入 ECS、DI 容器或将所有 Godot 类型包装一遍。

### 当前问题与任务映射

| 发现与证据 | 实际影响 | 处理位置 |
|---|---|---|
| `CharacterEntity.Destroy()` 先置 IsDestroyed；`_ExitTree()` 随后用该标记早退 | Destroy 路径跳过组件 Cleanup；冷却清理不能替代组件清理 | B0 Task 3/4 |
| EntityService 是静态容器；注销按当前 Faction 查桶；GetOwner 未验证 owner 存活 | 改阵营后可能残留旧桶；主人离场可能遗留引用 | B0 Task 3 |
| Cooldown 用 Godot ticks；Modifier 用 Unix 秒再转 float | 暂停语义不一致；float 大时间戳丢失短时长精度 | B0 Task 1/4/5 |
| CharacterEntity、Player 状态机、Projectile 使用各自 delta；移动调用 MoveAndSlide | 仅换冷却时钟不能宣称完成全局慢动作/顿帧；物理不能直接复用渲染 Delta | B0 定义覆盖边界，B-1 首项统一战斗调度 |
| Random 散落于伤害、触发、目标评分/洗牌、投放散射/误差、ProjectileData 和示例 | 只替换原计划两处不足以复现一次战斗随机调用序列 | B0 Task 5 |
| StatContainer.Get 仅判断 Dirty，未把 ctx 纳入缓存；StatContext.Tags 可变 | 火焰条件计算可能污染下一次普通/冰冷查询 | B0 Task 6 |
| Modifiers 是 public List；Def 的 Phase/Priority 等可直接修改 | 排序缓存可能无感失效；要先收敛写入口再缓存 | B0 Task 6 |
| RefreshDuration 分支嵌在另外两个互斥枚举分支里 | 刷新逻辑不可达，实际会追加实例 | B0 Task 6 |
| Increased 当前逐项相乘；ModifierOp.Clamp 没有对应分支 | 与历史 spec 的 Increased 加算池不符；不能在“纯性能优化”里偷偷改公式 | B0 保留旧数学并记录；B-1 数值规则任务迁移 |
| StatCalculator 每次重算执行五次复制/排序；干净 Get 本来就不重算 | “每帧必分配”不准确；需要分别测稳定读取和脏值重算 | B0 Task 6/9 |
| Logger2 只有 format + params 签名；StatContainer 把 category 当第一个参数 | 日志正文被丢掉，降级 Debug 还不足以修复；参数构造仍会分配 | B0 Task 7 |
| AutoLoadStart 默认日志等级 Debug | Info 改 Debug 并不自动减少当前控制台输出 | B0 Task 7 |
| TweenFade 无条件 QueueFree；SFX 每播放一次 Connect；未找到 active 项仍入池 | BGM 被销毁，重复回调可能重复入池 | B0 Task 8 |
| ConfigLoaderTest 只加载/校验配置，没有创建实体或 Modifier；Quit 默认成功码 | 不能证明数值回归；进程退出码也不能单独证明 PASS | B0 Task 9 |
| 当前 Test.csproj 为未提交 4.7.2，HEAD 为 4.6.0；计划自身未跟踪 | worktree 不会自动带走计划或 SDK 升级，必须显式记录执行基线 | 执行约定、Task 0/10 |

注册表包含应用级可变缓存；其局重置边界见 §0.1。

### 通用与灵活的具体含义

目标不是无限抽象，而是用相同执行链服务玩家、敌人和召唤物，并让常见内容变化只修改数据。

```text
JSON / .tres 定义 → 校验、注册表、工厂 → 实体及每持有者运行时
玩家输入 / AI 决策 → 施放请求 → SkillExecutor
                           → 资源与冷却 → 选目标 → 投放 → 效果
                                                     → Damage/Status 服务
                                                     → 提交状态后发布结果
                                                       → 音频 / VFX / UI
```

- 引擎层负责节点、碰撞、动画与资源；服务层负责技能、伤害、状态的规则编排；组件负责实体能力。服务通过小型能力接口调用实体，避免要求所有目标都继承 Player。
- 原型期保留 `CharacterEntity : CharacterBody2D`；投射物、地面区域、掉落物不必为复用一个服务而强行继承角色。
- InputHandler 采集输入；未来 AI 产生同一种 CastRequest。技能模块不读取鼠标、键盘，不自行查场景路径。
- 默认单世界和主线程；静态 Instance 是过渡访问门面。未来多世界/回放时再引入显式 WorldContext，B0 不宣称支持并行世界或确定性联机。
- 可复现随机只保证相同种子、相同运行时及调用序列；还需要稳定实体顺序、输入、时间步和物理条件才能讨论整局回放。
- EntityService 返回候选集合，FactionRelations 判断敌我，Targeting 解释技能规则；碰撞 Layer/Mask 不应直接充当阵营关系。
- 数值定义与状态实例分离；资源当前值、伤害提交、死亡只允许一个权威入口。数据不能被某个角色升级或运行时散射逻辑就地修改。
- 表现订阅者只能消费结果；命中顿帧会影响模拟时间，应由战斗编排请求 TimeService，不能依靠音效或 VFX 订阅者决定。

---

## §0 架构和范围决策

### 0.1 分层与生命周期

| 层/对象 | 职责 | 生命周期 |
|---|---|---|
| 数据定义与目录 | StatDef、ModifierDef、SkillData、JSON 配置、模块工厂 | 应用级缓存；运行期按只读使用，重载是独立动作 |
| 基础纯 C# 服务 | TimeService、RandomService、EventBus | 默认世界；可独立构造 Time/Random 做逻辑测试 |
| 游戏应用服务 | EntityService、CooldownService；后续 Damage/Status/Executor | 当前游戏局；可 Reset；EntityService 仍依赖 Godot 实体 |
| 引擎适配与实体 | GameRoot、CharacterEntity、组件、场景工厂 | GameRoot 常驻；实体随场景/局退出 |
| 表现 | 音频、动画、VFX、相机、UI | 消费结果，不决定伤害/资源/死亡 |

- `Scripts/Core/` 中 TimeService/RandomService/EventBus 不得引用 Godot；GameRoot 是明确的 Godot 适配例外。现有 Numerical Resource、ISkillOwner、EntityService 并不因此变成无引擎依赖。
- Time/Random/Entity/Cooldown 使用 `public static ... Instance { get; } = new();` 作为稳定的默认实例。GameRoot 持有这些实例，不替换引用，不声称已经实现依赖注入或多世界。
- 目录包含可变缓存，但不包含局内实体/冷却状态。StatDefDataLoader、SkillRegistry、WorkshopLoader 和模块注册表维持现状，不随每局 Reset 重载。
- `Initialize()` 幂等；重复 GameRoot 不能覆盖有效实例或多推进一次时钟。
- 新增代码注释中文，日志英文；日志使用 `Logger2.<Level>("完整消息 {0}", arg)` 或插值，不存在 category+message 重载。

### 0.2 Reset 是局边界操作

`GameRoot.Reset()` 只在旧局实体和异步任务已经退出后调用；不是“重置仍在运行的关卡”。明确顺序：

1. 停止旧局产生新请求；释放旧局实体并等待退出，组件解除订阅/释放子节点，清除 owner 冷却。
2. 检查 EntityService.Count == 0，否则 Reset 抛 InvalidOperationException，且不修改任何服务。
3. 清空事件订阅 → 冷却 → 实体索引 → 时间 → 随机状态。
4. 再创建新局实体并重新订阅；应用级表现监听若使用该总线，也必须在新局开始时重新订阅。

- Reset 不销毁节点、不修改共享定义、不重建音频/场景管理器、不清存档。
- Time 归零前必须先释放持有旧 ApplyTime 的 StatContainer。跨局保留的玩家需要未来会话层显式迁移，B0 不支持静默保留。
- EntityService.Reset/CooldownService.Reset 仍是低层清容器 API，测试可单独使用；GameRoot.Reset 提供更严格的生命周期保护。
- `_ExitTree()` 清空 GameRoot.I，仅当前主 GameRoot 执行服务收尾；退出收尾可用私有无前置检查的清理路径，不能因退出顺序导致整个引擎退出抛异常。

### 0.3 时间契约与 B0 边界

B0 只迁移**冷却与 Modifier 到期**，为未来 DoT 提供权威时钟。角色移动、状态机、投射物和 Timer 暂不整体迁移，因此 B0 不宣称已交付全游戏慢动作或顿帧。

- `Now`、`UnscaledNow`、`Delta`、`HitstopRemaining`、Tick 入参使用 double；`TimeScale` 使用 float，默认 1，其 setter 拒绝负数/NaN/Infinity。累计量只读，服务内部更新；拒绝会导致累计值溢出的 Tick，不让时钟进入非有限状态。
- `Tick(double unscaledDelta, bool paused = false)` 只由 GameRoot 自动调用；测试可手动调用。无负数/NaN/Infinity；非法参数抛 ArgumentOutOfRangeException，且不部分更新状态。
- `UnscaledNow` 表示宿主传入的未缩放累计模拟秒，不是 UTC，也不保证等于真实墙钟时间。
- Tick 先累加 UnscaledNow；paused 时 Delta=0，Now 和剩余顿帧不变。
- 未暂停时，`blocked = Min(HitstopRemaining, unscaledDelta)`，扣除 blocked；`Delta = (unscaledDelta - blocked) * TimeScale`，Now 加 Delta。顿帧使用未缩放秒；TimeScale=0 时 Now 不动，顿帧仍消耗，显式 paused 时顿帧冻结。
- `RequestHitstop(seconds)` 使用 Max(existing, seconds)，不相加；非法负数/非有限值拒绝，0 无效果。越过顿帧结束点时仅剩余部分推进游戏时间，结果不依赖粗细 Tick 分割。
- B0 GameRoot 在 `_Process` 泵入时间，ProcessMode=Always、ProcessPriority=-1000，在普通 `_Process` 消费者之前执行；把 SceneTree.Paused 传入 Tick。B0 不在 `_PhysicsProcess` 再 Tick，也不向物理消费者转发渲染 Delta。
- B0 约定 Engine.TimeScale 保持 1；检查异常值并只报一次配置错误，停止自动泵时钟，不能将已缩放 delta 再乘 TimeScale。恢复为 1 后允许继续。测试与诊断应能发现该配置错误。
- B-1 在接战斗执行前先定义唯一物理模拟时钟、移动/Timer/投射物消费方式；MoveAndSlide 自行使用引擎物理 delta，不能只传 `TimeService.Delta=0` 就声称物体停止。

### 0.4 随机与事件

- RandomService 封装 System.Random；相同种子和相同调用序列可复现，不保证跨 .NET 版本或物理模拟整局确定性。
- `Seed(int)` 同时保存重置种子并重建随机发生器；`Reset()` 重放最近一次显式 Seed 的起点。无显式种子则重新建立默认随机发生器，不断言两次序列必定不同。
- `Range(float minInclusive, float maxExclusive)` 使用上界不包含的契约；相等返回该值且不消耗随机；有限上下界且 min<=max，否则抛异常。浮点舍入可能命中上界，实现应钳制到小于上界的可表示值。`RangeInt` 同样上界不含、相等直接返回。`Roll` 的 <=0 / >=1 不消耗随机；NaN 抛异常。
- 所有当前玩法随机都迁移：触发、伤害、目标评分/洗牌、投射物散射与误差；纯表现随机未来使用独立流，避免播放特效改变暴击结果。
- `EventBus<T> where T : struct` 是主线程同步通道，不是帧末队列。不接入现有游戏事件。
- 同一 handler 重复订阅幂等，空 handler 抛 ArgumentNullException；顺序按订阅先后。Publish 使用当前委托快照，本次分发期间增删订阅只影响后续 Publish。异常向上抛并中止本次剩余分发；同步嵌套 Publish 允许，调用者不得制造无限递归。
- 增加 `Clear()` 与非泛型 `EventBus.ResetAll()`。泛型通道首次使用时显式登记清理委托，不扫描程序集、不用反射；ResetAll 仅在分发之外的局边界调用。
- 事件体用 readonly struct，避免持有可变列表或长生命周期节点引用。未来战斗结果与表现事件分开；表现订阅者只读。Hitstop 是模拟控制，由战斗编排请求时间服务。

---

## 执行约定

- 本次文档修订留在当前工作区。未来代码实施先检查 git status、dev HEAD 和现有 worktree；优先复用合适 checkout，否则使用受管理 worktree 工具，基于明确 dev 提交创建 `feature/foundation-b0`。记录实际 base SHA，不覆盖同名分支。
- 当前计划文件尚未跟踪。实施前将本计划作为明确文档变更带入实施 checkout，不复制整个脏工作区。
- 不修改/复制/提交用户未提交的 `Test.csproj`、`project.godot`、`Test.csproj.old`、`.qoder/`。不改变 Main Scene/Input Map；GameRoot 通过 AutoLoadStart 创建。
- PowerShell 命令显式指定工作目录；搜索用 rg。不要照抄原计划 Bash 的 cd/grep 命令。
- 每个涉及 C# 的任务完成后 `dotnet build` 0 错误；先记录基线构建结果。SDK/依赖缺失属于环境阻塞，不能以升级项目版本掩盖。
- 任务按文档、核心、托管、实体、冷却、消费者、数值、日志、音频、测试、规则文档分批提交；精确 `git add <文件列表>`，禁止 git add -A。只在实际执行实施计划时提交，本轮修订不代为提交。
- 新增 .cs/.tscn 后用匹配的 Godot .NET 编辑器导入，生成并检查脚本 .uid；被删除脚本的已跟踪 .uid 一并删除。当前 .gitignore 忽略 `*.uid`，新测试场景使用脚本 res:// 路径，不依赖未跟踪 UID；如需调整 UID 跟踪策略应另立明确变更。不要手工捏造 UID。
- headless 成功需要明确 PASS、无 FAIL/未捕获异常、正常退出；`--quit-after` 只是超时兜底，超时退出不能计为通过。找不到 Godot 时如实标“未运行”，列出待 F6 场景。
- 不把目录搬迁、状态机重写、网格查询、ECS 或完整伤害系统混入 B0。

## Task 0：基线与契约核对

**文件：** 仅更新本执行计划；设计依据和契约已合并，不另建 spec 或审阅文档。

- [ ] 记录提交、分支、SDK、引擎路径/版本、基线构建结果和既有警告。读取适用仓库规则。
- [ ] 对照实施基线核对 §0 的服务生命周期、时间数学、随机端点、事件分发及重置语义；差异直接更新本计划。
- [ ] 复核前文的问题与任务映射；保持当前事实与历史设计区分，避免重新实施 Phase A 已完成的内容。
- [ ] 确认本计划的数值公式兼容策略、单世界约束、B-1/C 交接与验收样板。
- [ ] 仅暂存本计划并提交：`docs: clarify foundation contracts and framework boundaries`。

## Task 1：TimeService / RandomService / EventBus

**新增：** `Scripts/Core/TimeService.cs`、`RandomService.cs`、`EventBus.cs`。

- [ ] 按 §0.3 实现 TimeService。所有时间累积与到期比较使用 double，Reset 后 Now/UnscaledNow/Delta/HitstopRemaining=0、TimeScale=1。
- [ ] 按 §0.4 实现 RandomService：Seed、NextDouble、Range、RangeInt、Roll、Reset；不依赖 Godot。
- [ ] 实现泛型事件通道及非泛型清理目录；ResetAll 不释放通道类型登记，只释放所有订阅者引用。反复 Reset 幂等。
- [ ] 同步添加 Task 9 中核心部分的断言代码草稿或最小自检，避免直到最后才发现时钟数学矛盾。
- [ ] 构建并提交：`feat(core): add testable time random and event services`。

**必须覆盖的数学示例：** Now=0 → Tick(0.5)=0.5 → TimeScale=0.5、Tick(1)=1.0 → Hitstop(0.3)、Tick(0.2)=1.0 → Tick(0.2)=1.05。原计划的 1.1 会把顿帧结束前的时间也算入游戏时间，已修正。

## Task 2：GameRoot 装配与 AutoLoadStart 接入

**新增：** `Scripts/Core/GameRoot.cs`。**修改：** `Scripts/AutoLoadStart.cs`。

- [ ] `GameRoot : Node`、静态 `I`；只读 `Time`、`Random` 属性指向稳定默认实例。
- [ ] 显式 `Initialize()` 幂等并由 `_Ready()` 调用；重复根记录错误、禁用自身处理并退出，不覆盖 I、不重置主实例。
- [ ] 按 §0.3 设置 ProcessMode/ProcessPriority 和自动 Tick；按 SceneTree.Paused 明确处理游戏时间与未缩放时间。
- [ ] `_ExitTree()` 只在 I==this 时清空指针与本根负责的服务状态；重复根退出不得影响主根。
- [ ] 先实现 Time/Random/EventBus 的 Reset；Task 3/4 再接 Entity/Cooldown，最终满足 §0.2。
- [ ] AutoLoadStart.InitLog 后同步 AddChild(GameRoot)，保留 AudioManager/SceneManager 的现有延迟创建。只在没有有效根时创建，主场景 Ready 前必须可访问。
- [ ] 测试主场景 Ready 时服务存在、Initialize 重入、重复根不重复 Tick、退出后 I 清空。
- [ ] 构建并提交：`feat(core): host runtime services through GameRoot`。

## Task 3：EntityService 实例化与实体销毁清理

**修改：** `Scripts/Entities/EntityService.cs`、`CharacterEntity.cs`、`Scripts/Test/SkillCoreTest.cs`、`Scripts/Core/GameRoot.cs`。

- [ ] 将 EntityService 容器/API 改为实例成员，保留稳定 Instance；Reset 清空所有索引。GameRoot 增加只读 Entities 属性并纳入 Reset。
- [ ] 全仓 rg 迁移 EntityService 调用，不依赖旧行号。注册拒绝无效/已销毁/排队释放实体，查询同样过滤。
- [ ] 保存注册时阵营用于注销，避免按当前 Faction 移除错误桶；提供 `UpdateFaction(entity, newFaction)` 统一更新属性与索引。运行时禁止直接改 Faction，初始化入树前设置仍允许。
- [ ] SetOwner(null summon) 无操作；owner=null 表示解除归属。主人注销时清除其关联；GetOwner 过滤已释放/待释放及已 Destroy 的主人，不返回悬挂节点。
- [ ] `Nearest` 对 count<=0、负半径/负 maxRange 返回空；保留线性索引和 GlobalPosition 语义，网格留待测量后。
- [ ] 修复 CharacterEntity.Destroy→_ExitTree 清理缺陷：销毁标记与“清理已完成”标记分离，退出总是执行注销；已初始化组件 Cleanup 恰好一次，队列/缓存最终清空。单个 Cleanup 抛错不阻止其他组件收尾。
- [ ] 明确实体移出树即结束其生命周期；B0 不支持角色对象移出后直接重新入树复活，未来池化需要独立激活/停用协议。
- [ ] 用计数测试组件验证普通 QueueFree、Destroy 后 QueueFree、重复 Destroy 三条路径；等待真实退出再检查，不能只手工 Unregister 冒充生命周期测试。
- [ ] 构建并提交：`refactor(entities): scope registry and fix destruction cleanup`。

## Task 4：CooldownService 实例化与局重置闭环

**修改：** `Scripts/Skills/CooldownService.cs`、`Scripts/Entities/CharacterEntity.cs`、`Scripts/Test/SkillCoreTest.cs`、`Scripts/Core/GameRoot.cs`。

- [ ] 实例字典保留 `(ISkillOwner, string)` key；时间读 Core.TimeService.Instance.Now；可提供接收 TimeService 的构造函数方便隔离逻辑测试，默认 Instance 使用默认时钟。
- [ ] 保留 Start/Remaining/IsReady/Clear；到期时删除条目。null owner、空 skillId、非正 duration 无操作；NaN/Infinity duration 抛 ArgumentOutOfRangeException。重复 Start 替换该技能到期点，不累计；非正 Start 不取消旧冷却，取消仍由 Clear 完成。
- [ ] Clear(owner) 幂等，不影响别的 owner；Reset 清空所有冷却。
- [ ] CharacterEntity 退出时在任何清理早退前对 ISkillOwner Clear；不只在 Destroy 方法中清理。
- [ ] GameRoot 增加只读 Cooldowns；完成 §0.2 顺序与实体非空保护。Reset 后服务引用身份不变。
- [ ] 更新 SkillCoreTest 调用，保持其既有技能/实体断言。
- [ ] 构建并提交：`refactor(skill): use game time and clear owner cooldowns`。

## Task 5：迁移时间与全部玩法随机调用

**修改：** `Scripts/Numerical/ModifierInstance.cs`、`StatContainer.cs`、`Scripts/Skills/TriggerEvaluator.cs`、`Scripts/Components/DamageCalculationComponent.cs`、`SkillTargetingComponent.cs`、`ProjectileSpawnerComponent.cs`、`Scripts/Projectiles/ProjectileData.cs`、`ProjectileUsageExample.cs`。

- [ ] ModifierInstance.ApplyTime 从 float 改 double；AddModifier 记录 Now，不做 float 强转。Duration<=0 仍为永久；恰好达到到期时刻即过期。统一移除 DateTime/UnixEpoch 玩法计时。
- [ ] TriggerEvaluator 用 `!RandomService.Instance.Roll(...)` 判定失败，保留事件名和 Condition 判断；0 概率明确永不触发。
- [ ] DamageCalculation 保持浮动区间、暴击概率单位和倍率公式，替换私有 Random，不顺便改数值平衡。
- [ ] 替换目标随机评分、Fisher–Yates 洗牌、投射物散射、随机发射与瞄准误差以及示例里的随机；保留现有几何分布。
- [ ] 目标优先级仍先算每个目标的分数再排序；不得把随机抽样放进排序比较器。
- [ ] ProjectileData.GetRandomSpread 暂保留 API 但委托服务，不修改共享 Resource；下一阶段考虑由投放服务采样。
- [ ] rg 扫描 `new Random`、`GD.Rand`、DateTime、GetTicks、Timer，输出剩余项清单：日志时间/表现计时允许，战斗随机不得遗漏。非迁移的 Timer/delta 明确交给 B-1。
- [ ] 同一 seed 重跑组合调用序列，验证触发、伤害、目标/散射结果一致；不以“不同 seed 必然产生不同结果”作为逻辑保证。
- [ ] 构建并提交：`refactor(runtime): centralize modifier time and gameplay randomness`。

## Task 6：数值缓存正确性与排序分配

**修改：** `Scripts/Numerical/StatInstance.cs`、`StatContainer.cs`、`StatCalculator.cs`；必要时更新 `ModifierInstance.cs` 的契约注释。

这一步首先修缓存正确性，再优化分配。当前稳定 Get 本来就不会每帧 Sort，原计划的“每帧分配”描述不准确。

- [ ] Modifiers 改为内部可写列表 + 缓存的公开只读视图，保持 Count/枚举读取；增删一律走 StatContainer。全仓核查直接写列表调用。
- [ ] 排序缓存按 Phase、Priority 降序、添加顺序排列。同优先级明确采用添加顺序，避免不稳定 Sort；这是被记录的小范围行为澄清，不能声称同优先级旧顺序有保证。
- [ ] 增删/过期使排序缓存失效；SetBase 只使结果失效，不重排。新增 `InvalidateModifiers(StatDef)` 显式处理工具侧修改排序/上下文字段；玩法禁止就地改共享 ModifierDef，修改应替换实例或走受控入口。
- [ ] 重建时缓存是否存在 UseContext Modifier。无上下文 Modifier 继续用 FinalValue/Dirty；有条件 Modifier 的非空 ctx 查询每次计算到局部结果，不缓存 ctx 对象身份，不能污染基础 FinalValue。
- [ ] Get 的无条件路径更新基础 FinalValue 并发 ValueChanged；带 ctx 路径先确保基础缓存有效，再返回条件计算值，条件结果本身不发 ValueChanged。同一个 ctx 的 Tags 被修改后下一次读取应立即生效。
- [ ] Calculator 分离“返回计算值”与“更新基础缓存”；复用排序结果，跳过无效/过期项。查询回调可能重入，过期清理先完成列表变更和失效标记，再通知 ModifierRemoved，不能在遍历中让回调破坏索引。
- [ ] 修复 RefreshDuration：相同 Def+Source（含 null）只保留一个有效实例，重置 ApplyTime，不新增、不再发 ModifierAdded；不存在则添加。UniquePerSource/UniqueGlobal 保持现有去重语义；已过期旧实例先清掉再判断。
- [ ] B0 保留 Flat/Increased/More/Override 原数学，增加特征测试。Increased 仍逐项乘，不在本任务改加法池；ModifierOp.Clamp 未实现，配置应明确报不支持，不可静默视为已支持。StatDef 的最终 Clamp 继续保留。
- [ ] 测试基础100 + Flat10 → 110；Increased 0.2、0.3 依旧是 ×1.2×1.3；More=1.5 表示 ×1.5；Override 与最终 Clamp 的顺序固定。B-1 单独迁移 Increased 加算池并检查数据单位。
- [ ] 性能验收：预热、关闭日志/无外部订阅分配，稳定 Get；反复 SetBase+Get 且 Modifier 集不变；带 ctx Get，三条路径均不再复制/排序列表。用 GC.GetAllocatedBytesForCurrentThread 测托管分配，测量区间内无日志、无新建 ctx；不得把 Godot 原生分配或订阅者分配也宣称为零。
- [ ] 构建并提交：`fix(numerical): make modifier caching context safe and reusable`。

## Task 7：日志正确性与噪音

**修改：** `Scripts/Components/InputHandlerComponent.cs`、`Scripts/Numerical/StatContainer.cs`、`Scripts/Entities/CharacterEntity.cs`、`Scripts/AutoLoadStart.cs`。

- [ ] 删除输入 Update/移动/动作处理路径上的逐帧调试输出，保留一次性初始化/配置及必要错误；不改事件行为。
- [ ] 修复 StatContainer 的错误 Logger2 调用，写成 `Logger2.Debug("StatContainer: ModifierAdded {0}", id)` 等完整 format；非法 Modifier 仍 Warn。
- [ ] 高频 Getter/Recalculate 不直接做日志格式化，移除冗余 ValueChanged 日志；性能诊断由测试或外部观察者承担。日志降级本身不能消除 params 数组/装箱分配。
- [ ] CharacterEntity 的 GD.PrintErr 统一 Logger2.Error，原中文错误翻译为英文并保留异常上下文/堆栈；补 Logs 引用。
- [ ] AutoLoadStart 日志默认 Info；调试等级通过显式代码配置入口选择，不修改 project.godot。保留 InitLog 的文件和远程上报初始化。原“InitLog 完全不动”约束为这一个等级调整让步。
- [ ] 构建；人工在 Lvl1/CharacterFactoryDemo 移动攻击，确认无逐帧刷屏、错误仍可见。
- [ ] 提交：`chore(logs): correct formatting and reduce runtime noise`。

## Task 8：死代码与 AudioManager 生命周期

**删除候选：** `Scripts/Entities/Entity.cs`、`Scripts/Scenes/SceneConfig.cs` 及已跟踪 .uid。**修改：** `Scripts/Audio/AudioManager.cs`。

- [ ] 全仓搜索类型、脚本路径以及 .uid 内容中的 uid:// 引用，覆盖 .cs/.tscn/.tres/配置。`LogicComponent.Entity` 是成员名，不是旧 Entity 类型。确认没有动态入口后才删除候选。
- [ ] TweenFade 不再 QueueFree BGM；stopAfterFade=true 仅 Stop，false 不停止。每个 BGM 播放器保存自己的活动 Tween，新淡变先取消旧 Tween，防止快速 A→B→A 时旧回调停止新播放。
- [ ] duration<=0 立即设置音量并按参数 Stop；正常时插值。管理器退出取消活动 Tween、清 Instance（仅当前实例）。
- [ ] CreateSfxPlayer 中一次订阅 Finished；PlaySFX 删除每次 Connect。OnSfxFinished 仅回收当前 active 项，未找到直接返回，禁止重复入池。
- [ ] 保持 SFX 优先级抢占、MaxPoolSize 与播放参数语义；不将本任务扩展为完整音频系统重写。
- [ ] 构建；验证交叉淡变后两个 BGM 节点仍有效、StopAll 后可重播、快速切歌最终曲目仍播放、SFX 连续复用不重复回收。headless 可验证节点/池状态，实际听感由编辑器确认。
- [ ] 提交：`fix(audio): preserve BGM players and make SFX recycling idempotent`，附本任务确认的死代码删除。

## Task 9：FoundationTest 与可靠回归

**新增：** `Scripts/Test/FoundationTest.cs`、`Scenes/FoundationTest.tscn`。**修改：** `Scripts/Test/SkillCoreTest.cs`、`ConfigLoaderTest.cs`、`Scripts/Customization/WorkshopLoader.cs`（仅增加测试根目录入口、可靠性、清理和退出码，不扩写配置功能）。

- [x] FoundationTest 使用确定数据和 readonly 测试事件；每个测试小节可定位失败；捕获异常后标失败，finally 清理订阅与实体。失败 Quit(1)，成功 Quit(0)。
- [x] 手动推进时间的小节关闭 GameRoot 自动 Process，finally 恢复；测试结束恢复 SceneTree.Paused、TimeScale 与日志配置。跨帧生命周期/暂停测试另开小节，防止自动 Tick 污染数值断言。
- [x] 不在清理尚未完成时打印最终 PASS；等待 QueueFree 生效，确认退出、冷却和组件计数后才 Reset/Quit。
- [x] FoundationTest 至少同进程完整跑两轮。创建新一轮实体前 Reset；旧实体存在时 Reset 应失败且不部分清空。

**断言矩阵：**

| 类别 | 必须覆盖 |
|---|---|
| 启动 | GameRoot 非空、四项属性与 Instance 同引用；重复 Initialize/重复根无副作用 |
| 时间 | §0.3 数学例、分割 Tick 与合并 Tick 等价、暂停、TimeScale=0、重叠顿帧 Max、非法输入、Reset |
| 暂停集成 | Tree.Paused 时 Now 不变、UnscaledNow 继续；恢复无跳跃追赶；非1引擎缩放诊断明确 |
| 随机 | Seed 重放、Reset 重放、Range 端点、RangeInt、概率0/1不消耗序列、组合消费者重放 |
| 事件 | 无订阅、重复订阅、解绑、跨类型隔离、分发中增删、异常传播、Clear/ResetAll 无残留 |
| 实体 | 重复注册/注销、范围/最近N、count边界、阵营更新、主人退出后归属清理 |
| 生命周期 | QueueFree 与 Destroy 都只清理一次；毁灭后的实体不被查询；冷却随 owner 退出删除 |
| 冷却 | Start10→Tick5剩5→暂停不变→再Tick5到期；覆盖 Start、Clear、不同owner隔离、Reset |
| Modifier | double时间到期边界、永久项、主动移除、RefreshDuration、唯一规则、过期通知一次 |
| 数值缓存 | Fire→Cold→null 查询隔离、同ctx标签修改、无条件 ValueChanged 语义、排序失效、同优先级顺序、公式特征、测量分配 |
| 局边界 | 旧实体退出后 GameRoot.Reset 全部清空，引用身份不变，第二轮不继承订阅/冷却/时间 |

- [x] SkillCoreTest 保留原断言，增加异常/失败退出码与真实清理等待，注释不再要求必须全新进程。
- [x] WorkshopLoader 保留无参 LoadAll()，委托新增 `LoadAll(string userRoot)` 重载；内置目录不变，仅外部读取根可显式传入。ConfigLoaderTest 每轮创建 `user://tests/config-loader/<GUID>/` 并传入该根，原 skipped=2 断言由此隔离历史数据。
- [x] ConfigLoaderTest 捕获异常并输出 FAIL/失败码；fixture 清理只删除本轮创建文件和空目录，finally 恢复默认 WorkshopLoader.LoadAll()，避免测试覆盖缓存带入后续 Demo。默认加载失败也记录为测试失败，不能以 finally 成功退出掩盖；本轮临时目录不得指向真实 workshop 根。
- [x] ConfigLoaderTest 仅证明加载器行为；数值重算覆盖由 FoundationTest 承担，删除原计划中的错误覆盖说明。
- [x] 执行 `dotnet build`；使用实际找到的 Godot .NET 路径分别运行以下场景（每次都检查明确汇总和退出码）：

```text
<Godot.NET executable> --headless --path <worktree> res://Scenes/FoundationTest.tscn --quit-after 240
<Godot.NET executable> --headless --path <worktree> res://Scenes/SkillCoreTest.tscn --quit-after 240
<Godot.NET executable> --headless --path <worktree> res://Scenes/ConfigLoaderTest.tscn --quit-after 240
```

- [x] 记录人工验收：Lvl1/CharacterFactoryDemo 的移动、攻击输入、场景进入退出、音频行为。缺少运行环境的项目标“未运行”，不得勾选。
- [x] 提交：`test(core): verify foundation lifecycle and deterministic contracts`。

## Task 10：规则、版本与阶段交接

**修改：** `.lingma/rules/godot_dev.md` 和本计划（含契约及验收记录）。

- [x] 根据实施分支的实际 SDK 写版本约束：升级未提交时继续要求 4.6 API 兼容；只有升级进入基线并通过验证后才改为 4.7。不得只改第一处版本、保留后文“以4.6为准”形成矛盾。
- [x] 将规则目录示例与实际 `Scripts/`、`Scenes/`、`Asserts/`、`UI/` 对齐；注明 C#，沿用现有 PascalCase 类型/文件和 camelCase 私有字段约定，不进行全仓重命名。
- [x] 补充时间/随机入口、目录与运行时服务分类、定义只读、事件订阅解除、局重置前置条件、禁止逐帧日志。
- [x] 标注 GameRoot 迁到独立 autoload 为可选后续迁移，不是依赖 SDK 升级才能正确运行的必需动作。
- [x] 更新实际构建、headless、人工验证记录；保留未验证事项及原因。
- [x] 提交：`docs: align framework rules and record foundation acceptance`。

---

## 阶段路线与 B-1 / C 交接清单

| 阶段 | 必须交付 | 可观察验收 |
|---|---|---|
| B0 地基 | 服务生命周期、局重置前置条件、时间与随机契约、事件通道、数值缓存正确性、音频修复 | 同进程两轮自检无残留；冷却/Modifier 共享时间；Destroy 确实清理 |
| B-1a 执行前约束 | 战斗物理时钟与调度、数值公式/单位、能力接口、初始化时序 | 不同渲染帧率不重复推进战斗时间；暂停与慢动作下移动/投射物/冷却一致 |
| B-1b 执行闭环 | SkillSlot→Manager→Executor；Damage/Status/Targeting/Projectile 服务 | 火球确实扣血并死亡；限时 Buff 到期还原；被动击杀回血只触发一次 |
| C 接入与表现 | 输入/AI 共用请求、瞄准、相机/SFX/VFX、只读 HUD、表现队列 | 同一技能定义可由玩家和敌人使用；关闭表现不改变战斗结果 |
| 后续按需求 | 阵营关系表、稳定 handle、存档版本、mod schema、更多组合模块 | 召唤归属、友伤策略、加载兼容各有样板 |
| 测量后优化 | 空间网格、无分配查询、池容量策略 | 在固定压力场景记录帧耗时/分配，确认瓶颈再替换线性实现 |

以下交接事项不在 B0 实现：

1. **先统一战斗调度：** 单一物理模拟时钟、移动/投射物/状态/周期触发消费顺序、暂停/顿帧与引擎时间的适配。UI/转场使用明确的独立时间域。不得从 Process 与 PhysicsProcess 各推进一次同一个 Now。
2. **初始化顺序：** 工厂注入配置 → 建数值/技能持有者 → 装配组件 → Initialize 全部 → Start 全部 → 注册可查询实体。解决当前 Enemy/Player 数值在基类组件 Start 后才就绪的问题。
3. **执行链：** SkillSlot 装配到 SkillManager，CastRequest→验证/资源→冷却→目标→投放→效果；瞬发失败不扣资源，成功提交一次。明确 cast/channel 取消、owner 退出和异步任务取消。
4. **唯一伤害入口：** DamageService 接投射物/技能，统一 Components 与 Projectiles 的 DamageType、数值 id/百分比单位；结果写入 current_health 并统一死亡，不依靠读取属性偶然触发死亡。现有两条候选实现尚不是两套可用伤害管线。
5. **数值规则：** Increased 加算池、More 倍率、Override 优先级、Clamp 表达、资源当前值与最大值关系单独设计和迁移；被动变化与 move_speed 订阅对齐。
6. **状态层：** Buff/DoT/HoT/CC 的持续/叠层/刷新/清除；Modifier 只承载数值映射，不能充当完整状态系统。
7. **可扩展目标：** 能力接口、阵营关系服务、稳定实体 handle/归属、友伤策略；线性查询先行，空间网格由规模测试决定。
8. **表现和输入（C）：** 输入与 AI 共用命令，瞄准/UI只读接口；结果事件在游戏状态提交之后发布，表现队列支持失效目标。表现关掉不改变战斗结果。
9. **样板：** 火球扣血死亡、限时 Buff 还原、击杀被动只触发一次；同一技能数据用于玩家与敌人，两局切换无残留。
10. **对象池：** 投射物激活/停用清理命中集合、寿命、目标、事件、异步任务；复用安全与节点销毁是两种不同生命周期。

## 最终验收记录（实施时填写）

| 项目 | 状态 | 证据/未运行原因 |
|---|---|---|
| 基线 SHA / SDK / Godot .NET 版本 | base `8c702b5`（dev@分支点） | 分支 `feature/foundation-b0`；已提交 csproj 为 Godot.NET.Sdk/4.6.0，运行引擎 Godot_v4.7.2-stable_mono_win64（仅 scene-run 模式，未使用 --import） |
| 各 C# 任务构建 | 通过 | `dotnet build` 0 错误；6 个基线警告（Player CS0108、SceneManager CS1998/CS0067、SkillAudioComponent CS0649、ProjectileSpawnerComponent CS0067、AttackState CS0414） |
| FoundationTest 两轮 | 通过 | 同进程两轮、11 小节/轮；246 PASS 0 FAIL，EXIT=0，重复运行稳定 |
| SkillCoreTest | 通过 | 全部断言 PASS，EXIT=0；清理后实体数回到基线并校验 |
| ConfigLoaderTest（隔离 fixture） | 通过 | 每轮 `user://tests/config-loader/<GUID>/` 隔离；PASS，EXIT=0；skipped=2 断言成立；fixture 目录清空；finally 默认 LoadAll 恢复校验通过 |
| Lvl1 / CharacterFactoryDemo | headless 冒烟通过；交互项未运行 | 两场景 `--quit-after 15` EXIT=0 无崩溃；移动/攻击输入/场景进出/音频听感需编辑器人工验证。已知基线噪音（InputMap run/dash/jump 缺失、SceneManager remove_child）不在 B0 范围 |
| 音频复用与快速切歌 | headless 节点/池验证通过；听感未运行 | Task 8 临时反射 harness 验证交叉淡变、StopAll 后可重播、快速切歌、SFX 复用幂等；实际听感需编辑器确认 |
| 稳定读取/重算托管分配 | 通过 | FoundationTest S10：稳定 Get / 上下文 Get / SetBase+Get 三条路径各 10000 次测量 0 字节 |
| 用户升级文件保持原状 | 复核通过 | `Test.csproj`/`project.godot`/`Test.csproj.old` 未提交、未修改；未使用 --import 模式触发 SDK 重写 |

完成 B0 的含义：后续技能执行拥有可靠基础服务和明确边界；并不意味着已经完成通用游戏框架、全局顿帧、战斗回放或完整伤害管线。

## 资料范围与验证边界

已审阅上述本地源码、既有两份设计、现有测试与引擎配置。Godot 调度语义核对了本机 `GodotSharp/4.6.0/lib/net8.0/GodotSharp.xml` 中 Engine.TimeScale、Node.ProcessPriority、Node.ProcessModeEnum.Always、CharacterBody2D.MoveAndSlide 的成员说明：引擎缩放影响传入 delta；较小 ProcessPriority 先执行；Always 在树暂停时仍执行；MoveAndSlide 自行使用物理 delta。

这些是本地 SDK 契约依据，不是 4.7.2 运行验证。本轮只修改文档，没有构建或运行游戏，也没有变更用户的 SDK/项目设置。

历史方向参考：[技能体系设计](../specs/2026-09-08-skill-system-optimization-design.md)、[数据实体设计](../specs/2026-09-08-data-entity-base-design.md)。本计划以当前代码事实和上述执行契约为准。

