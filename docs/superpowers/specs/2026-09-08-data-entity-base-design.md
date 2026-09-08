# 数据与实体底座(Data & Entity Base)设计文档

日期:2026-09-08
状态:已评审(头脑风暴四节均已确认)
目标分支:dev

## 1. 背景与目标

Godot_LiteGame(俯视角 2D 肉鸽「女巫传承」,Godot 4.7 + C#)目前是框架/原型阶段。角色产生路径是"死"的:`Scenes/Lvl1.tscn` 硬编码引用玩家场景与 `Data/DefaultPlayer.tres`;`plugins/workshop/README.md` 承诺的 `WorkshopLoader`/工厂并不存在;`PlayerData` 字段与 `.tres` 属性名不一致(CurrentHealth/MaxHealth vs CurrentHP/MaxHP)。

本阶段的总体方向是**横向补全框架**(各模块独立可用),本设计是其中的第一条线:**数据与实体底座**。

核心承诺:**新增玩家/敌人 = 写一个 JSON 文件放进目录,零代码改动**。玩家与敌人代码各只有一个"壳 + 一个工厂",差异全部进数据。

## 2. 定位与范围

### 做成(本期验收标准)

1. 内置 + 第三方两套 JSON(`res://plugins/workshop/` 与 `user://plugins/workshop/`),按 `Id` 同名覆盖;坏文件跳过并记日志,不拖垮启动。
2. 从 JSON 产出可用的**玩家**(复用 `Player.cs`/组件栈)与**最小敌人实体**(新 `EnemyEntity` 薄壳,先只注册 Idle/Move 状态,够 Demo 跑起来)。
3. JSON 的 `Abilities`(技能 `Id` 列表)做装配:经技能注册表校验,未知 id 告警剔除,命中的 `SkillData` 挂到实体(本轮不释放技能)。
4. 一个可运行 `CharacterFactoryDemo` 场景(项目惯例),加载若干内置角色/敌人 JSON 铺出来验证。

### 不做(砍掉或延后)

- 不做技能 JSON mod(技能仍内置 `.tres` 资源)。
- 不做 SpriteFrames 拆帧合成(外观 = 引用现成 `SpriteFrames` 路径或纯色占位)。
- 不定义敌人 AI/战斗字段(等敌人 AI 线定 schema)。
- 不接 StartMenu 选人流程、不改造 Lvl1 进游戏流程。
- 重复 uid 等无关地基清理另立条目(不动)。

## 3. 数据 Schema(面向第三方,稳定优先)

字段全部小写驼峰;一个文件一个定义。`Id` 为唯一键(覆盖匹配与代码引用都用它),`Name` 仅显示名。

### 玩家 `players/*.json`

| 字段 | 类型 | 必填 | 默认 | 说明 |
|---|---|---|---|---|
| `Id` | string | 是 | — | 唯一键,建议 `snake_case` |
| `Name` | string | 是 | — | 显示名,可重复 |
| `MaxHealth` | number | 否 | 100 | ≥0,负数按 0 |
| `MoveSpeed` | number | 否 | 200 | 像素/秒 |
| `SpriteFramesPath` | string | 否 | — | 外观①:`res://` 指向 `SpriteFrames` 资源 |
| `ColorHex` | string | 否 | `#CCCCCCFF` | 外观②:色块占位 |
| `Abilities` | string[] | 否 | 空 | 技能 `Id` 列表,引用内置 `.tres` 技能 |

### 敌人 `enemies/*.json`

| 字段 | 类型 | 必填 | 默认 | 说明 |
|---|---|---|---|---|
| `Id` | string | 是 | — | 唯一键 |
| `Name` | string | 是 | — | 显示名 |
| `MaxHealth` | number | 否 | 50 | ≥0 |
| `MoveSpeed` | number | 否 | 120 | ≥0 |
| `CollisionRadius` | number | 否 | 16 | 敌人碰撞体半径 |
| `SpriteFramesPath` | string | 否 | — | 同玩家 |
| `ColorHex` | string | 否 | `#CCCCCCFF` | 同玩家 |

敌人本期**没有** `Abilities`/`Behavior` 字段,等敌人 AI 线再加,不预留空字段。

### 校验规则(宽容优先)

- `Id`/`Name` 缺失、重复 `Id` → 跳过该文件,记 Error。
- 数值非法(负数/非数字)→ 落到默认值 + Warn,文件仍生效。
- `Abilities` 中未知技能 `Id` → 从列表剔除该 id + Warn,角色仍生效。
- `SpriteFramesPath` 加载失败 / 外观两字段都缺 → 色块占位 + Warn,不拒文件。

## 4. 运行时架构

### 代码划分(全部新增在 `Scripts/Customization/`)

| 类 | 职责 |
|---|---|
| `PlayerConfig.cs` / `EnemyConfig.cs` | JSON 强类型 POCO(即第 3 节表格),含基本合法性自检 |
| `JsonConfigLoader.cs`(通用底层) | 扫目录 → 逐文件读+解析(JSON + 校验回调)→ 坏文件 try/catch 跳过并记日志;按 `Id` 合并内置/外部 |
| `WorkshopLoader.cs`(单例,仿 `StatDefDataLoader.Instance`) | 封装 players/enemies × res://+user:// 四套目录,暴露 `LoadAll()`、`GetPlayerConfig(id)`、`AllPlayers`、`AllEnemies` 等 |
| `PlayerFactory.cs` / `EnemyFactory.cs` | 把 Config 灌进实体壳,产出可用实体 |
| `PlayerData.cs`(不改类名/字段) | 代码依赖 `{Name, MoveSpeed, MaxHP, CurrentHP}`(`PlayerStatsManager.cs:121-135`),保持不变;由工厂从 Config 构造。修复点落在资源侧:`Data/DefaultPlayer.tres` 当前写的 `CurrentHealth/MaxHealth` 是**过期属性**(被忽略),改为 `MaxHP/CurrentHP` 并补默认值,玩家壳继续引用它作默认数据(保证未注入时现有流程可加载且血量真实) |

### 实体壳(每类实体一套,代码不随角色数量增长)

- **玩家壳** `Player.tscn`:由现有 `Player1.tscn` 更名而来(uid 保留),并删除与之同 uid 的 `DefaultPlayer.tscn` 重复副本。结构 = `Player.cs` + `AnimatedSprite2D` + 胶囊碰撞 + 默认 `PlayerData`。工厂只注入数据。
- **敌人壳** `Enemy.tscn`(新增):`EnemyEntity.cs`(CharacterBody2D)+ `AnimatedSprite2D` + 圆形碰撞(`CollisionRadius` 来自配置)。`EnemyEntity` 复用 `CharacterEntity` 组件系统 + 移动/动画组件 + Stat 容器 + `StateMachine`(本期注册 Idle/Move,Move 由后续 AI 线驱动)。

### 注入流程

```
PlayerFactory.Create(PlayerConfig)
  1. 实例化 Player.tscn
  2. 按 Config 构造 PlayerData 并赋给 Player(映射:JSON MaxHealth → PlayerData.MaxHP,CurrentHP = MaxHP;Player.cs / PlayerStatsManager 无需改动)
  3. 数值 → StatContainer(MaxHealth/MoveSpeed 等,走 StatDef 定义)
  4. SpriteFramesPath → AnimatedSprite2D.SpriteFrames;否则生成色块 SpriteFrames
  5. Abilities → 逐个查 SkillRegistry:未知 id 告警剔除,命中则挂载 SkillData(仅装配,不释放)
```

敌人:换 Enemy.tscn;无 PlayerData/Abilities;多一步把 `CollisionRadius` 写入碰撞体。

### 关键复用(不新造轮子)

- 通用 JSON 底层同时服务未来"技能/掉落"等新目录。
- 数值/外观/技能引用落在现有系统上:`StatDef`/`StatContainer`、`AnimationComponent2D`、`SkillDataLoader`。
- 需给 `SkillDataLoader` 补"按 `SkillId` 遍历内置技能资源"的注册能力(小改动,归属本期),供 Abilities 校验与挂载。

### 一句话概括

> 代码里玩家/敌人各只有"一个壳 + 一个工厂";所有差异(数值/外观/技能组合/碰撞大小)是数据。新增角色 = 加一个 JSON,不碰任何代码。

## 5. 文件变更清单

**新增**
- `Scripts/Customization/PlayerConfig.cs`、`EnemyConfig.cs`
- `Scripts/Customization/JsonConfigLoader.cs`、`WorkshopLoader.cs`
- `Scripts/Customization/PlayerFactory.cs`、`EnemyFactory.cs`
- `Scripts/Characters/Enemies/EnemyEntity.cs`
- `Scenes/Characters/Enemies/Enemy.tscn`
- `Scenes/CharacterFactoryDemo.tscn` + 配套脚本
- `plugins/workshop/enemies/example_karasu_tengu.json`(占位示例)

**修改**
- `Data/DefaultPlayer.tres`(修正属性名:`CurrentHealth/MaxHealth` → `MaxHP/CurrentHP` 并补默认值,见 §4 说明)
- `Scripts/Skills/SkillDataLoader.cs`(按 SkillId 注册/查找)
- `plugins/workshop/README.md`(覆盖规则改按 Id、补敌人目录说明)
- `plugins/workshop/example_firewizard.json` / `example_lightning.json`(schema 对齐)

**删除**
- `Scenes/Characters/Players/Player1.cs`(空 Resource 残留,无引用)
- `Scenes/Characters/Players/Player1.tres`(空资源,无引用)
- `Scenes/Characters/Players/DefaultPlayer.tscn`(与 `Player1.tscn` 同 uid `cmbx00idf3g2c` 的重复副本;删除前确认无其它场景引用)

**更名**
- `Scenes/Characters/Players/Player1.tscn` → `Player.tscn`(内容与 uid 保留;`Lvl1.tscn` 等按 uid 引用会自动跟随,不动 Lvl1 流程)

## 6. Demo 验收场景(`CharacterFactoryDemo`)

- 打开即自动 `WorkshopLoader.LoadAll()`,日志打印摘要(内置/外部各载入几个、跳过几个坏文件)。
- 每个内置玩家生成一排(其中一个可用 WASD 控制,验证移动+动画);每个内置敌人生成一排(Idle 占位,可手动推动验证碰撞)。
- 故意放一个坏 JSON(缺 Id/非法字段)+ 一个带未知技能 id 的角色,验收"跳过不崩、告警清晰"。

## 7. 错误处理清单(面向第三方,逐条验收)

| 情形 | 行为 | 日志级别 |
|---|---|---|
| 目录不存在 | 静默跳过 | Debug |
| 单个文件 JSON 解析失败 | 跳过该文件,其余继续 | Error |
| 缺 `Id`/`Name`、重复 `Id` | 跳过该文件 | Error |
| 数值非法 | 落到默认值,文件仍生效 | Warn |
| `SpriteFramesPath` 无效/加载失败 | 退回色块占位 | Warn |
| 外观两字段都缺 | 默认灰块占位 | Warn |
| 未知技能 `Id` | 从 `Abilities` 剔除,角色仍生效 | Warn |
| 外部覆盖内置 | 正常,记录"已覆盖" | Debug |

## 8. 测试

- Loader 解析、覆盖规则、坏文件跳过:控制台自检脚本(仿 `Scripts/Test/InputComponentTest.cs` 风格,无场景依赖)。
- 场景级验收:走 `CharacterFactoryDemo`。

## 9. 与后续线条的衔接(为后续铺路)

- **敌人 AI 线**:在 `EnemyEntity` 壳上扩展状态/组件,新增 `Behavior` 等字段到敌人 schema,不改工厂与 loader。
- **战斗/技能释放线**:实体上已挂 `SkillData` 引用,接释放逻辑即可。
- **外观表现线**(拆帧合成):本期只留字段位 `SpriteFramesPath`,届时可在工厂注入处扩展解析器,不破坏 schema。
- **新实体类型**:复用 `JsonConfigLoader` + 新增目录 + 新工厂即可。

## 10. 风险与边界

- "简单配置"覆盖**同类差异**(数值/外观/技能组合);全新机制(新敌人行为、新弹道技能)仍需一次代码,一次做成后即成为新的可配置能力。此边界已与用户确认。
- schema 字段一旦发布给第三方应保持向后兼容:只加字段、不改语义、删除需大版本化。本期仍是 schema 定型期,示例 JSON 允许被调整。
