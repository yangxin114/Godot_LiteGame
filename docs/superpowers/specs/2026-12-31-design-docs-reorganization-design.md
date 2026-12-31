# 《天隙》设计文档体系整理与补全 · 设计规格

日期：2026-12-31
状态：已与制作人确认范围
性质：文档整理任务的总纲。本文记录目录结构、文档规范、每份文档的来源和验收方式。

## 1　目标

让 AI 后续制作时，只读 `Game_Design/` 就能找到每个系统的设计目的、当前规则、对应配置与代码、验收条件，不需要再向人确认“这个名字对应哪个字段”“这条规则是不是已定”。

## 2　已确认的决定

| 问题 | 决定 |
|---|---|
| 文档存放位置 | 以 `Game_Design/` 为唯一入口，按设计流程分子目录 |
| 未提交改动 | 不提交，直接在工作区整理。迁移一律用普通移动，不暂存 |
| 文档与代码冲突 | 以当前代码为准重写。旧稿整体移入 `99_归档/`，不删除 |
| 缺失文档 | 先写代码里已有的“当前实现”，再写“补充提案”。提案单独标注，待制作人审定 |

## 3　目录结构

```
Game_Design/
  README.md                 总索引
  00_总纲/
    游戏设计总纲.md
    术语表.md
  01_世界观/
    世界观核心设定.md 与八本分册
    叙事与对白.md
  02_核心玩法/
    核心循环与局结构.md
    操作与战斗规则.md
    属性与伤害结算.md
    伤害类型.md
    技能与局内成长.md
    装备与制造.md
    经济与货币.md
  03_内容/
    角色与武器.md
    敌人与遭遇.md
    Boss设计.md
    地图与地点.md
    后续章节设计.md
  04_元系统/
    营地与局外成长.md
    存档与续局.md
  05_体验与表现/
    界面与信息层级.md
    教学与引导.md
    音频设计.md
    设置与无障碍.md
    美术/
      像素资产规范.md
      文字与交互规范.md
      交付卡.md
  06_制作/
    难度与平衡.md
    试玩与验收.md
    内容清单.md
    制作计划.md
    决策记录.md
  07_研究/
    POE2构筑机制研究.md
  99_归档/
    旧版策划稿/
```

不迁移的部分：

- `Game_Art_Bible/` 中的归墟夜景文档、基准图册、旧水墨方案规范与 Prompt。它们与同目录的图片和生成脚本绑定，移动会断图。总索引将其列为“美术资料，原位查阅”。
- `docs/superpowers/` 下的工程规格与实施计划、`Data/Crossing/README.md`、`Chapter/README.md`。总索引单列一节链接过去。

## 4　文档规范

每份文档开头有固定的信息块：状态、适用范围、对应配置、对应代码、最后核对日期。状态取“现行”“现行，含提案”“提案”三种。

系统类文档指 `02_核心玩法`、`03_内容`（后续章节设计除外）、`04_元系统` 下的全部文档，以及 `05_体验与表现` 下的界面、教学、音频、设置四份。它们统一为四段：设计目的、当前规则、配置与代码对照、验收条件。含提案的文档在末尾增加“补充提案”一段。

数值一律指向配置文件和字段名，不在正文重复抄写。确需举例时注明“以配置为准”。术语以 `00_总纲/术语表.md` 为准，首次出现时写出代码标识。

世界观文档保持原样，只补信息块。

## 5　每份文档的来源

| 目标文档 | 类型 | 主要来源 |
|---|---|---|
| README.md | 新写 | 本文第 3 节 |
| 00 游戏设计总纲 | 重写 | 归档总纲、`Chapter/README.md`、`Chapter/Crossing/Core/Crossing.cs`、`project.godot` |
| 00 术语表 | 新写 | `Data/Crossing/*.json` 的 Id、`balance.json` 的键、世界观核心设定 |
| 01 叙事与对白 | 新写 | `dialogue.json`、`Crossing.Camp.cs`、`Crossing.Refuge.cs`、`Crossing.Records.cs`、主线故事分册 |
| 02 核心循环与局结构 | 新写 | `Crossing.cs`、`Crossing.Difficulty.cs`、`Crossing.Camp.cs`、`Chapter/Crossing/Combat/CrossingEncounter.cs`、`CrossingState.cs`、`sites.json` |
| 02 操作与战斗规则 | 重写 | 归档 02 前两节、战斗资源稿、`Chapter/Crossing/Core/CrossingInput.cs`、`CrossingCombat.cs`、`Crossing.Damage.cs`、`Crossing.Feedback.cs` |
| 02 属性与伤害结算 | 迁移 | `天隙_属性与触发规则数据格式设计_v1.md`，核对 `balance.json` 的 Stats |
| 02 伤害类型 | 迁移 | `天隙_伤害类型与构筑联动设计_v1.md`，补“当前实现”信息块 |
| 02 技能与局内成长 | 重写 | `skills.json`、`perks.json`、`balance.json`、`Crossing.Academy.cs`、`Crossing.Arts.cs`、`Crossing.Training.cs`、`Crossing.Builds.cs`、`Crossing.Choices.cs`、`Crossing.Rewards.cs` |
| 02 装备与制造 | 新写 | `items.json`、`gear.json`、`loot.json`、`balance.json`、`Crossing.Gear.cs`、`Crossing.Foundry.cs`、`Crossing.Bag.cs`、`Crossing.Loadout.cs`、`Crossing.Arsenal.cs`、`Crossing.Inspection.cs` |
| 02 经济与货币 | 新写 | `balance.json` 的 ShopPrices 与各项费用、`loot.json`、`Crossing.Bazaar.cs`、`Crossing.Rewards.cs`、`Crossing.Refuge.cs`、`Crossing.Legacy.cs` |
| 03 角色与武器 | 重写 | `actors.json`、`weapons.json`、`balance.json` 的 Paths 与 Trials、`Crossing.Training.cs` |
| 03 敌人与遭遇 | 重写 | `actors.json`、`balance.json`、`Crossing.Difficulty.cs`、`Crossing.Tactics.cs`、`Chapter/Crossing/Combat/CrossingEncounter.cs`、归档 01 第 3、4 节 |
| 03 Boss设计 | 重写 | `actors.json`、`balance.json` 的 Boss 与 Gaze 系列、`Crossing.Tactics.cs`、`Crossing.Extras.cs`、归档 01 第 5 节 |
| 03 地图与地点 | 新写 | `sites.json`、`Chapter/Crossing/Core/CrossingMap.cs`、`Crossing.Map.cs`、`Crossing.Navigation.cs`、`Chapter/Crossing/Core/CrossingMap.tscn` |
| 03 后续章节设计 | 新写，整份为提案 | 归档总纲第 2、3 节、归档 01 第 2 节、主线故事与东方区域志分册 |
| 04 营地与局外成长 | 重写 | `Crossing.Camp.cs`、`Crossing.Refuge.cs`、`Crossing.Legacy.cs`、`Crossing.Records.cs`、`balance.json` 的 Legacy |
| 04 存档与续局 | 新写 | `Chapter/Crossing/Core/CrossingSave.cs`、`Crossing.Runtime.cs`、`Crossing.cs`、`Crossing.Recap.cs` |
| 05 界面与信息层级 | 新写 | `Chapter/Crossing/Interface/CrossingViews.cs`、`Crossing.Details.cs`、`Crossing.Inspection.cs`、`Crossing.Loadout.cs`、`Crossing.Guide.cs`、`Crossing.Recap.cs`、`Crossing.Typography.cs` |
| 05 教学与引导 | 新写 | `Crossing.Guide.cs`、`Crossing.Practice.cs`、`Scripts/Test/CrossingGuideTests.cs`、`Chapter/README.md` |
| 05 音频设计 | 新写 | `Scripts/Audio/README.md`、`Scripts/Audio/` 下的实现、`Scripts/Test/CrossingSoundTests.cs`、`Chapter/` 下的音频文件、`Crossing.Feedback.cs`、`Crossing.Visual.cs` |
| 05 设置与无障碍 | 新写 | `Crossing.Extras.cs`、`Crossing.Guide.cs`、`Chapter/Crossing/Interface/CrossingViews.cs` |
| 05 美术/像素资产规范 | 迁移 | `Game_Art_Bible/02_Design_Rules/像素资产规范_v05.md` |
| 05 美术/文字与交互规范 | 迁移 | `Game_Art_Bible/02_Design_Rules/文字与交互规范_v06.md` |
| 05 美术/交付卡 | 迁移 | `Game_Art_Bible/QA/交付卡.md` |
| 06 难度与平衡 | 新写 | `Crossing.Difficulty.cs`、`balance.json`、`Crossing.Telemetry.cs`、`Crossing.Practice.cs`、06 试玩与验收 |
| 06 试玩与验收 | 合并迁移 | `第一章_构筑改版试玩与验收.md`、`Data/Crossing/CHAPTER1_PLAYTEST.md` |
| 06 内容清单 | 新写 | `Data/Crossing/*.json` 各表条目、`Asserts/Crossing/`、`Chapter/` 的音频与图片 |
| 06 制作计划 | 新写 | 归档总纲、归档评审提案中尚未实现的事项 |
| 06 决策记录 | 新写 | 本文第 2 节、整理过程中发现的每一处文档与代码差异 |
| 07 POE2构筑机制研究 | 迁移 | `外部游戏研究/POE2_游戏设计与构筑机制研究.md` |
| Data/Crossing/README.md | 补写 | 各 JSON 逐字段的参考表 |

归档清单：`天隙_游戏设计总纲_v1.md`、`01_区域与遭遇.md`、`02_战斗与成长.md`、`天隙_武器技能与遗物讨论.md`、`天隙_战斗资源与源质爆发.md`、`天隙_首局与肉鸽机制讨论.md`、`天隙_角色与幸存者营地.md`、`天隙_第一章全局设计评审与优化提案.md` 及其 `.html`、POE2 研究的 `.html` 副本。

## 6　外部引用修正

迁移后修正以下文件中指向 `Game_Design` 的链接：根 `README.md`、`QODER.md`、`.agents/skills/tianxi-assets/SKILL.md`、`docs/superpowers/specs/2026-10-23-beta-vertical-slice-roadmap.md`、`docs/superpowers/specs/2026-10-23-p2-level-line-design.md`。迁移的三份美术文档内的相对链接一并修正。

## 7　执行顺序

1. 建目录，迁移与归档，写总索引，修正外部引用。
2. 写术语表和游戏设计总纲。其余文档依赖术语表。
3. 重写与补写各系统文档。每份文档动笔前先读来源文件。
4. 补写配置字段参考，写决策记录、内容清单、制作计划。
5. 运行第 8 节的检查。

## 8　验收

- 用脚本检查 `Game_Design/` 下全部文档及第 6 节列出的外部文件，相对链接没有断链。
- 每份文档有第 4 节规定的信息块。系统类文档四段齐全。
- 每份文档中出现的配置字段名，在对应 JSON 中存在。由脚本比对。
- `99_归档/` 之外没有描述旧系统的文档。
- `Game_Design/` 之外没有新增或改动的代码与配置文件。`Data/Crossing/README.md` 的补写除外。

## 9　不做的事

- 不改任何代码和配置数值。
- 不提交、不暂存。
- 不移动第 3 节列出的不迁移部分。
- 不替制作人决定平衡目标和后续章节范围。这类事项记入决策记录的“待拍板”表。
