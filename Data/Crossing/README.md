# 《天隙》第一章配置和扩展

## 第一章伤害类型（第一阶段）

skills.json 的 Form 只定义施放方式。伤害技能必填 Damage，可用 physical（物理）、ember（火焰）、frost（冰霜）、shock（闪电）、riftbite（隙蚀）、poison（毒素）、soul（灵魂）。heal 与 speed 不填。弹体、星陨和跟随区域在施放时保存类型，改变类型不会改变技能本身的控场与弹道。

非物理类型在 balance.json 成对配置 _power 和 _resist。保留旧词缀键和存档编号。毒素和灵魂目前只注册基础伤害、抗性与面板，无正式掉落、状态或敌招。下方旧五行表对应目标条件及招式减伤，与伤害类型分开。

Godot .NET 4.8，F5 进入 Chapter/Crossing.tscn。改好 JSON 后重新启动场景。PNG 和 .tres 先等编辑器导入完成。导出时将 Data/Crossing/*.json 包含在非资源文件过滤器里，并包含动态加载的图片、技能资源和翻译。

## 常用改法

| 文件 | 改动范围 |
| --- | --- |
| [actors.json](actors.json) | 角色名称、说明、图集路径、生命、速度、敌人伤害、攻击距离、前摇秒数、攻击间隔和经验。两个主角的 Abilities 第一项为 Q 技能。敌人 Role 为 fodder 时生命随玩家近 5 秒输出浮动（见 balance.json 的 FodderSeconds / FodderMin / FodderMax），其余为固定生命的操作考验。 |
| [weapons.json](weapons.json) | 武器基础伤害、攻击间隔、弹速、右键伤害和冷却、图标。短剑第三击按基础伤害的 1.5 倍计算。 |
| [items.json](items.json) | 装备槽、名称、说明、数值、生效方式、工坊或前置强化要求。 |
| [gear.json](gear.json) | 装备品质权重、词缀数量与取值区间，以及词缀池的属性、范围和限定槽位。 |
| [loot.json](loot.json) | 击杀和破坏杂物触发掉落后的相对权重、名称 ID、图标、恢复量、金币和源质。满血或满灵力时无收益的恢复品折成 coin。 |
| [skills.json](skills.json) | 通过原项目 SkillId 查技能，设置第一章施放方式、图标及伤害、范围、弹速。 |
| [perks.json](perks.json) | 升级三选一的名称、说明、数值、图标、是否可重复及 E 技能关联。 |
| [sites.json](sites.json) | 地点名称、世界坐标和物件图标。旧存档保留已保存的位置。 |

**Id 用作内容引用，存档从格式 1 起同时写入 Id 与 Index，读取时以 Id 为准。** 可调整文件中对象的顺序。已发布的 Id 请保持稳定；下架内容时保留 Id 或在迁移代码里给出替代。`Index` 仍需从 0 起连续，前 8 个角色、前 6 件装备与兵器、前 19 个强化是旧存档（格式 0）的冻结编号表，见 `Core/CrossingMigration.cs` 的 `LegacySlots`，不要在这些范围内插号。新增掉落品使用唯一 Id。若数值写入了 Description，调整数值后也要更新说明与译文。

### 增加一件装备

复制 items.json 中 boots 的记录，设置新的 Id、Name、Description 和 Index，保留 Effect 为 move_bonus，Value 改为 0.15 即加速 15%。可选 NeedsForge 和 Requires 分别控制是否解锁工坊以及需要持有的强化 Id。配置加载后符合条件的装备自动进入补给池。Slot 为 0 防具、1 足具、2 饰品。同一效果目前取第一个匹配槽的数值。

| Effect | Value 含义 |
| --- | --- |
| rapid_guard / first_guard | 连续受击或脱战后首击的伤害倍率 |
| move_bonus | 移速加成，小数 |
| dash_speed | 冲刺速度，世界单位每秒 |
| extra_chain | 额外跳跃次数，整数 |
| fire_seconds | 额外燃烧秒数 |

### 品质与词缀

items.json 中的装备是基础件，补给箱（补给站点）开启时按远征种子稳定生成一件带品质的实例，装备落地，已开箱的站点不能重复领取。靠近按交互键或左键拾取，B 打开本局背包，I 查看行装，可卸下和替换。换装保持生命比例，装备和未捡取的实例随局存档，进总闸时清除原区域地面掉落。普通击杀只给旧币、源质和经验；每完成一处供电点掉落一件装备，补给箱开出的装备不含破甲、镇邪词缀。训练使用独立副本。品质由 [gear.json](gear.json) 的 Weight 加权抽取，决定词缀条数（Affixes）和取值落点（Lo–Hi 为词缀 Min–Max 区间内的位置）。词缀从池中不重复抽取；Slots 为空表示任意槽位，否则只出现在指定槽。相同种子与相同基础件必然得到相同结果。

| Stat | 含义（数值越高越好） |
| --- | --- |
| damage | 伤害倍率，同时作用于普攻、武器技、被动与技能 |
| crit | 暴击率 |
| skill_power | 仅技能伤害 |
| cooldown | 技能冷却缩短 |
| mana_cost | 技能灵力消耗降低 |
| area | 技能范围半径 |
| max_hp | 生命上限，穿戴时立即增加，替换时收回 |
| heal | 技能治疗效果 |

存档中每个槽位保存基础件 Id、Index 与词缀 Id、数值。旧存档只有 Index，按冻结编号表解读并视为无词缀基础件。Id 仍在但内容已下架的装备在读取时丢弃；下标越界又没有 Id 视为损坏，优先使用 `.bak` 里的远征，没有备份时只放弃远征并保留营地档案。悬停技能图标可看到类型、基础→实际伤害、倍率、冷却与灵耗的基础→实际值、联动条件与激活状态；行装页列出各槽品质、词缀与合计加成。

### 技能与成长

- 冷却、消耗、投射物数量、治疗量、加速比例和持续时间以原有 [技能注册表](../../Scripts/Customization/SkillRegistry.cs) 对应的 SkillData 资源为准。调整这些 .tres 会影响同样引用它们的其他场景。
- 第一章的弹速、伤害和半径覆盖通用基础值。Form 可用 projectile、area、speed、heal。后两种使用 Effects[0]。例如只改旋风斩冷却，请编辑 [WhirlSlash.tres](../Skills/WhirlSlash.tres) 的 Cooldown。只改本章旋风斩的半径，请改 skills.json 中 WhirlSlash 的 Radius。
- 已注册的技能可加入 skills.json，再用 perks.json 的 Skill 指向该 Id。新技能在 skills.json 里填写 `Resource`（.tres 路径）即可，不必再改 SkillRegistry；同一技能 Id 只允许来自一个资源。现有被动强化的 Value 按对应被动逻辑解释，纯开关或主动技能的 Value 可为零。新被动逻辑、新施放方式和新敌人行为需要代码。
- 可玩角色、敌人和首领的数量由 actors.json 决定：新增角色需有 Kind 为 hero 的条目、天赋规则、图集与出发兵器 Weapon，营地 `Residents` 下同名的 Marker2D 是可选站位，没有标记时自动排在木桩东侧，对话里的 ‹ › 可翻看全部角色。首领由 balance.json 的 Boss 指定，Role 为 boss 的敌人共用首领行为。首批强化、敌人 AI 与关卡事件仍按原有编号执行。修改这些种类或存档布局时应同步迁移数据并补测试。

## 一角色一张图

编辑 [角色目录](../../Asserts/Crossing) 中对应 PNG。玩家 256 × 384，敌人 256 × 320，透明底，每格 64 × 64，无间距，固定 4 列。以 [拾荒者](../../Asserts/Crossing/scavenger.png) 为例：

| 行 | 从左到右 |
| --- | --- |
| 1 | 横移两帧、朝上、朝下 |
| 2 | 横向攻击四帧 |
| 3 | 朝上攻击两帧、朝下攻击两帧 |
| 4 | 死亡四帧，最后一帧留作尸体 |
| 5 | 第一格 HUD 头像，其余预留 |
| 6 | 仅玩家。双足站定、吸气、抬肩、眨眼。切勿使用第一行代替待机 |

左右镜像。运行时统一套用墨色调色板。props.png 为独立场景物件。Chapter 下的旧角色混合图集仅留档，修改它们不会覆盖当前角色。特殊技能和强化图标仍共用 Chapter/marks.png，按 8 列、从 0 开始计数。

## 翻译

中文是源文本。界面调用 L，动态文本用 {0}、{1} 等占位符。配置 Name、Description 和技能资源中的显示文本也要有对应译文。复制 [英文 PO](../Localization/crossing.en.po)，修改文件名、Language 头和 msgstr，保留 msgid、占位符及格式。加入 Godot 项目设置的国际化翻译列表，设置页自动枚举已注册语言。缺失译文回退中文。切换语言写入 user://crossing_settings.json，不改变远征存档。

译文同步工具（`Scripts/Content/ContentTools.cs`）：

```text
godot --headless --path . res://Chapter/Crossing.tscn -- crossing-l10n
godot --headless --path . res://Chapter/Crossing.tscn -- crossing-l10n --write
```

不带参数只核对并以 1 退出表示有问题，带 `--write` 把缺失的源文本追加到译文文件末尾，译文留空。核对范围：代码里的 `L` 与 `Tr` 字面量、场景文件里的界面文字、`actors`/`perks`/`items` 的 Name 与 Description、`sites`/`weapons`/`gear` 的 Name，以及技能资源的 SkillName 与 Description。带 English、Hint 字段的配置和 `Word(zh, en)` 不经过译文文件，不在核对范围内。新增或修改中文后运行一次 `--write`，再补 msgstr；`crossing-test` 会在有源文本缺少条目时失败。

## 运行路径和验证

[入口](../../Chapter/Crossing/Core/Crossing.cs)负责场景生命周期。[运行时适配](../../Chapter/Crossing/Core/Crossing.Runtime.cs)连接 CharacterEntity 与存档。[配置加载](../../Chapter/Crossing/Data/CrossingCatalog.cs)复用 JsonConfigLoader 和 SkillRegistry。`Chapter/Crossing/` 下是同一个 `partial class Crossing` 的分部文件：Core 放入口、运行时、状态类型、存档、输入、地图与导航，Combat 放遭遇、伤害、技能积木、规则与数值，Progression 放构筑、装备、天赋、铸炼、训练与营地，Data 放数值表与目录加载，Interface 放视图、引导与排版。Chapter 下的 Visual、Extras、Details 仍保留第一章专用展示及事件。

使用 Godot .NET 控制台运行：

```text
dotnet build Test.csproj
godot --headless --path . -- crossing-test
godot --path . -- crossing-preview
```

将 godot 替换为本机引擎可执行文件。测试使用独立存档，部分断言以默认数值为基线。预览输出到本地 .gpt-test 目录。

两条无需跑完整回归的检查，均以 0 退出表示通过：

- `godot --headless --path . res://Chapter/Crossing.tscn -- crossing-content`：一次性核对目录、规则执行器、译文、资源引用，输出 `CONTENT` 计数行；随后用两档合成目录（100 英雄/500 装备/500 技能/500 强化，以及 200/1000/1000/1000）做逐条引用检查与容量压测，输出 `SCALE` 行（目录构建、升级抽选、属性读取、装备聚合、500 件背包的存读档耗时），规模翻倍时抽选与属性的耗时增长接近线性否则失败。合成目录只存在于内存，不写入文件。
- `godot --headless --path . res://Chapter/Crossing.tscn -- crossing-sim`：六套试配在固定种子下的演练，输出每局 `SIM` 行（木桩 2/8/30 秒伤害、是否通关、受击数、不闪避对照）与每套的 `SIMSUMMARY`（平均 DPS、波动范围、通关数、平均受击），供调平参考。调整数值后前后各跑一次对比。

## 第一章地图编辑

用 Godot 打开 [CrossingMap.tscn](../../Chapter/Crossing/Core/CrossingMap.tscn)，从场景树选择对应 TileMapLayer 直接绘制。画布 48×36，每格 32 像素。共用 [CrossingTiles.tres](../../Chapter/CrossingTiles.tres)。地图生成脚本用于重建初始布局，运行会覆盖手工调整，普通编辑无需运行。

- Ground 和 Road 是底色、道路和标线，不阻挡。Walls 是墙体和边界，Props 是固定障碍，Clutter 是可打碎的杂物。后三层使用 TileSet 物理层 0 的碰撞多边形，保持同格仅一层实体。64 像素的物件图可跨格显示，碰撞以脚下占地为准。
- Clutter 受击后移除，记录到本局 broken，重载同局保持已破坏状态。另有按种子散布的可击碎小杂物，可穿行。任务交互位置由 sites.json 决定，预留随机偏移与角色通道。
- Tab 读当前道路和障碍绘制区域图。第一章普通区域使用瓦片，首领场与训练房沿用各自独立布局。
- 修改后运行 crossing-test，检查出生、关键路线、碰撞、投射物、碎物、房间隔离。更改初始路线后需同步调整模拟行走用例。另用 Godot --headless --path . res://Scripts/Test/CrossingGearTestRunner.tscn 检查装备。
- 升级弹窗需要松开确认键或鼠标，停止连点 0.3 秒后再选。快捷键标签同步自定义按键。

### 第一章连续地表

编辑 CrossingMap.tscn 中的五个 TileMapLayer。TerrainInk 是编辑器与运行时共用的显示层。瓦片发生变化后自动更新 48×36 的地形和物件标记纹理。保留节点顺序，Props 位于 TerrainInk 之后。需要看底层原始格时可暂时隐藏 TerrainInk，完成后重新开启。

TerrainInk.png 是四象限 AI 材质原件，左上苔地、右上沥青、左下林岩、右下石墙。Ground 来源 1 为广场，Road 图集 (20,17) 与 (23,9) 分别代表横纵标线。Walls 第 17 行为林岩，(22,6) 为闸门，其他为石墙。Clutter 统一显示可击破的小岩堆。新增语义须同步 TerrainInk.gd。碰撞仍由 TileSet 物理多边形定义。预览 snap25、26、27 分别检查总闸、古庙和全图，整图不含随机小杂物和界面。

## 第一章局内养成

战斗按 I 暂停查看角色、技能和兵器。每次升级得 1 技能点。每学一项副技或升一级消耗 1 点，每项最高 4 级，切换已学副技保持冷却。等级按 SkillId 保存在当前 Run。霜环、奔雷、星陨分别对应 frost、arc、rain。新增技能需同步技能资源、SkillRegistry、技能和强化配置、翻译与行为。

每击杀一名铁甲尸将（含守印者）在荒村掉落一把兵器，F 或左键拾取。用闸门或火带击杀敌人额外获得旧币与源质，每次击杀续接 RouteWindow 秒，累计每满 BonusKills 再加一笔旧币。兵器保存在 Run.arm 与 Run.arsenal 中，和防具共用 GearRoll 的品质字段。首潮结束额外发两把备用兵器。九级锻造消耗见 ForgeCosts，换装时可花 TransferCost 互换锻级与淬火。两把备用武器合成消耗 15 旧币，保留主材类型和较高锻造等级，可指定主材或副材词缀，副材无词缀时保留主材。两件同阶升一品，异阶取高，珍奇封顶。练功房使用副本，提供各类练习兵器。结束远征重置兵器和技能成长。

检查入口为 crossing-test，专项断言见 Scripts/Test/CrossingArmoryTests.cs。

## 远征修行与攻防

战斗中按 I 打开角色页，选择修行。每级默认另得 2 点，六条路线各限 6 次。加号只改变预览，确认后本局生效。练功房独立试配。旧存档按等级和已投点数计算余额。下调上限后，续局会截断超限的修行、技能和锻造等级，退还超出的技能点。如果当前修行分配超过新总预算，会重置修行分配，保留全部可用点数。

|调整目标|配置入口|说明|
|---|---|---|
|属性与路线|balance.json 的 Stats、Paths|Base 为初值，Cap 为上限，Flat 表示按数值显示。百分数以小数存储。新增路线使用唯一 Id、双语名称和 Bonus 字典，面板自动分页|
|武器与锻造|weapons.json 与 balance.json|Mode 复用已有攻击行为。ForgeCosts 的长度决定上限。Traits 按数组顺序从 1 编号，0 表示无词缀。实际词缀等于 (TraitBase + 品质序号 × TraitStep) × Scale|
|技能成长|skills.json 与 balance.json|SkillMax 控制等级，RankPower、RankHaste 和 RankCooldown 均按超过一级的级数线性累计。弹道夹角 Spread 以弧度计，弹数沿用技能资源|
|装备与联动|gear.json、resonances.json|词缀引用属性 Id，Slots 限制槽位。First 和 Second 指强化索引，回雷的 Hits 为目标数，刃阵的 Hits 和 Period 为次数和间隔秒数。刻印参数见 Ember、Twin、Thunder 开头的字段|

普通属性为基础、修行、装备与其他来源相加后取上限。兵刃与术法先分别计算来源倍率，再乘通用伤害与目标修正。镇邪和斩决同区相加，破势独立相乘。破甲仅抵消重甲蓄力时的部分减伤。直接命中可会心，汲生按实际扣血计算，有每秒额度。被动连锁不触发汲生。

近战和冲锋减伤为铁衣 ÷ (ArmorScale + 铁衣)。飞射和骨雨用护心，落闸、裂地与自爆用镇隙。各类条件减伤乘算剩余伤害，再用 ReductionCap 限制总减伤，最后由灯盾吸收，余量扣生命。灯盾在无伤 BarrierDelay 秒后每秒恢复 BarrierRate。

保留既有索引和 Id，武器、强化及兵器词缀按末尾追加。新增结算机制须在 CrossingBalance.Validate 注册属性，并在对应战斗逻辑消费它。新技能形态或联动触发条件仍需 C# 实现。改表后重启，运行 crossing-test 检查默认平衡基线和存档。属性专项见 Scripts/Test/CrossingStatTests.cs。

## 灯炉、兵器淬火与术法分支

战斗按 I 进入行装，按 B 打开行囊。已穿戴的衣甲、足具和饰物可直接点击重铸。行囊中金色为选中，青色为已穿戴，短横条展示词缀在自身 Min 与 Max 之间的位置。练功房使用独立副本，附送三个部位的样品与旧币。以下默认值见 balance.json。

- 兵器升锻时同时选择一条 TemperPaths 路线，所有层数采用同一路线。每层有 ForgeGain，第四级起每级新增半份路线 Bonus，满锻仍可花 TemperCost 改铸。合成沿用主材路线，主材未淬火时才继承副材路线。路线用稳定 Id 保存。
- 磨砺花 PolishCost，增加该词缀范围的 PolishStep 比例，封顶不扣费。换纹花 EtchCost，新值处于可取范围的 EtchRoll 位置。仅允许适配部位且当前未持有的词缀，空白装备可刻入首条。不会改变品质、其他词缀或刻印。生命上限变化保留当前生命比例。
- 拆解需再次确认，仅限行囊中无印防具及饰物。返还 SalvageBase 加上品质序号乘 SalvageStep。兵器仍走合成。
- BranchRank 默认 2 级，每个技能可选择专属强化或澄心。Shape 系列参数控制弹数、轮次、目标、范围、治疗或持续时间，FlowCost 和 FlowCooldown 分别降低灵耗和冷却。AwakenRank 默认 4 级，在成功施法时增加 AwakenCharge 源质或回退 AwakenRoll 秒正在恢复的闪避。源质爆发期间遵守原有充能限制。
- 两行首次选择独立免费，改选花 RespecCost，练功房改选免费。分支以技能 Id 写入 Run.branches 和 Run.awakenings。金色菱形表示存在待选分支。降低 SkillMax 到门槛以下会使对应分支不可用。
- 检查入口为 crossing-test，专项断言见 Scripts/Test/CrossingFoundryTests.cs。预览 49 至 58 涵盖行装、行囊、灯炉、锻造、术法及战斗提示。

## 词缀等级与材料选择

- 行装和行囊内悬停 170 毫秒查看详情。浮窗只读取装备，不加入按钮队列。暖橙、青绿、蓝、紫分别表示攻伐、守御、术法、身法。金色等级和满格标记表示磨砺已到顶。
- 等级由实际数值推算。最低值为 Lv.1，满级为从最低值磨到上限所需次数加一。当前等级等于满级减剩余可磨次数，计算沿用 Polished 的数值舍入。掉落可自带较高等级，等级不表示玩家付费次数。调整 PolishStep 会同步改变等级展示，保留原有存档数值。
- 换纹在分类页中直接选择目标，每页 15 项，仅显示适用槽位且未持有的词缀。首次选择、翻页和切换分类不扣费，确认时才消耗旧币。磨砺和换纹后保留当前词缀位置。
- 兵器合成只列出备用兵器。进入时优先用选中的备用兵器做主材。选择主材或副材槽后点击列表替换，互换可预览反向合成。预览同时显示相对主材的属性变化。Esc 取消，确认消耗两件材料。相同成品、材料不足或旧币不足不会扣费。
- crossing-test 覆盖等级、重铸选择、合成交换与取消。crossing-preview 的 65 至 74 帧用于检查装备卡片、分类、词缀与合成预览。

## 单主技操作与行路手册

默认 Q 为唯一手动术法键。历史绑定第 5 号槽保留为空，主技和其他快捷键仍沿用原编号。内部冷却标识 Q 和 E 与物理按键独立。行囊和兵器栏支持点击或回车穿戴，E 不再有默认操作。

玩家发动普攻、武器技或成功施放主技后检查自动副技。副技需已习得、冷却就绪且扣费后能再放一次主技。攻击型副技要求范围内有可见目标，优先最近目标，不改变武器朝向。范围由技能自身或 balance.json 的 AutoRange 决定。治疗在生命比例不高于 AutoHealAt 时触发，练功房允许满血试招。自动副技保留等级、分支、费用和冷却。

营地及暂停页可打开行路手册。提示随当前场景显示，显示满六秒后在用户设置中记为已读，不写入远征进度。可在设置关闭提示，或通过手册重新显示。Scripts/Test/CrossingGuideTests.cs 覆盖旧键位迁移、目标判定、灵力预留、治疗与引导状态。预览 75 至 82 检查中英文布局。

## 荒村扩展与跨局进度

守灯人管理归墟传承，观测者管理照骨镜，老铁匠修工坊和制作重抽符，说书人修藏架，兵器师负责出发武器，教习负责练功房。功业录自动记录八项里程碑。旧档根据累计胜场补记通关，缺少历史明细的成就从新事件开始记录。

|五行|攻击目标|减免招式|
|---|---|---|
|金|铁甲与百骸|落闸、骨雨|
|木|生命低于一半的敌人|普通近战|
|水|减速、破势|截江|
|火|炮灰、自爆者|箭矢、自爆|
|土|蓄力与冲锋|冲锋、裂地、骨鸣|

五行攻按目标条件与镇邪、斩决加算。五行抗乘算剩余伤害，仍受总减伤上限约束。随机装备最多一条五行，至少一条通用词缀的限制仅适用于有词缀的装备。五行攻出现在足具和饰物，五行抗出现在衣甲和足具。普通补给不出金锋、木锋。换纹允许主动专精，金锋和木锋需要守过一潮或击败精英。

- balance.json 的 GazeSteps 按赤瞳、听潮、石心顺序配置每层收益与代价，石心收益按护盾点数，其余按百分数。GazeCap 限制每条路线层数。照骨镜每局一次，立即保存，败退保留，可在局间免费切换或封存。装备任一注视都会触发百骸的追踪落闸。
- ShopPrices 依次为药汤、灵茶、源晶、行囊、风符、燕羽、玄甲符、灵墨。商店按远征种子洗牌，一页四种，总共限购两件，换货费由 ShopRefresh 控制。商品索引对应存档购买位，不得随意重排。
- ScoutPack 控制探索批量，WavePack 与 WaveLimit 分别控制两潮基础批量和在场上限。骨雨后骨鸣锁定释放瞬间的玩家位置，BoneEchoDelay 为预警秒数，BoneEchoPower 为基础伤害。站在圈外可让百骸破势 0.72 秒，圈内免伤不触发破势。
- 全屏震动只改变战斗世界的绘制偏移。地图和演员使用相同的整数偏移，交互坐标与 HUD 不变。轻震和强震共享 0.24 秒触发间隔。
- 专项测试见 Scripts/Test/CrossingGrowthTests.cs，场景预览 95 至 105 覆盖商摊、照骨镜、成就、五行、合成、骨鸣、营地与设置。

# 配置字段参考

本节逐文件列出字段、类型、含义与取值限制，依据为各 JSON 的当前内容、`Chapter/Crossing/Data/CrossingCatalog.cs` 与 `Chapter/Crossing/Data/CrossingBalance.cs` 的加载与校验代码，以及上文已有说明。含义无法从代码或说明核实的字段标为"待确认"。名称对照见[术语表](../../Game_Design/00_总纲/术语表.md)。

通用约定：除 `gear.json`、`balance.json` 和 `dialogue.json` 外，各文件都是对象数组。带 `Index` 的文件按 `Index` 排序后加载，`Index` 必须从 0 起连续；`Id` 在文件内唯一且不能为空。`Icon` 类字段是 `Chapter/marks.png` 的图标序号。

## actors.json

条数不限，`Kind` 决定身份：`hero` 为可选角色，`enemy` 为敌人，由 `Role` 分类。存档按 Id 记录引用，编号可以重排。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Index | 整数 | 运行时的位置 | 从 0 起连续 |
| Id | 字符串 | 内容引用名 | 非空，文件内唯一；存档与营地站位标记按它引用 |
| Name | 字符串 | 显示名称 | 非空 |
| Kind | 字符串 | 身份 | `hero` 或 `enemy`，必填 |
| Description | 字符串 | 角色一句话说明，营地对话直接显示 | 角色条目使用 |
| Sheet | 字符串 | 角色或敌人的图集路径 | 非空，`res://` 路径；角色图集 256×384，敌人 256×320 |
| Weapon | 字符串 | 角色的出发兵器 Id | 角色必填，必须是 `weapons.json` 中的 Id，与 Index 无关 |
| Role | 字符串 | 敌人的角色类别 | 敌人必填：`fodder`、`skill`、`elite`、`boss` 之一；本章首领由 `balance.json` 的 Boss 指定 |
| Stats.hp | 数值 | 生命 | 大于 0 |
| Stats.speed | 数值 | 移动速度，世界单位每秒 | 大于 0 |
| Stats.damage | 数值 | 攻击伤害 | 敌人不小于 0 |
| XpReward | 整数 | 击杀时给予的经验 | 敌人条目使用 |
| Wind | 数值 | 攻击前摇秒数 | 敌人必须大于 0 |
| Reach | 数值 | 攻击距离 | 敌人条目使用 |
| Interval | 数值 | 攻击间隔秒数 | 敌人必须大于 0 |
| Abilities | 字符串数组 | 角色可用的术法 Id | 角色必填且不能为空；第一项为主技，必须是 `skills.json` 中的 Id |
| Talent | 字符串 | 角色天赋规则 Id | 角色必填，必须是 `Data/Content/rules/talents.json` 中的规则 Id；天赋规则只能使用执行器支持的效果（mark、unmark、volley、projectile、damage_target、mana），否则加载即报错 |

## weapons.json

`Index` 从 0 起连续，数量不少于 6，新增兵器按末尾追加。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Index | 整数 | 存档中的兵器位置 | 从 0 起连续，数量不少于 6 |
| Id | 字符串 | 兵器引用名，合成技与试炼构筑引用它 | 非空，唯一 |
| Name | 字符串 | 显示名称，当前格式为"兵器名 / 招式名" | 非空 |
| Description / English | 字符串 | 中文与英文说明 | 显示用 |
| Icon / SpecialIcon | 整数 | 普攻与武器技的图标序号 | 0 至 31 |
| Glyph | 整数 | 兵器在兵器栏中的图标序号 | 0 至 7 |
| Pattern | 字符串 | 武器技巧、接招和进化动作模板 | blade、rifle、pike、scatter、hammer、bow |
| Evolutions | 字符串数组 | 两个不同的进化分支 | ember、gale、rift、shock、frost、venom |
| Imprint | 字符串 | 作副材时提供的特性 | echo、charge、pierce、blast、chill、toxin |
| Damage | 数值 | 普攻基础伤害 | 大于 0 |
| Interval | 数值 | 普攻间隔秒数 | 大于 0 |
| SpecialDamage | 数值 | 武器技伤害 | 大于 0 |
| SpecialCooldown | 数值 | 武器技冷却秒数 | 大于 0 |
| Speed | 数值 | 弹体速度，世界单位每秒 | 大于 0 |
| Technique | 数值 | 每把兵器专属的招式系数，按 `Pattern` 解释：短剑为三连后剑气增伤，步枪为重弹命中裂纹增伤，长枪为枪尖命中增伤，散射铳为同敌第三丸起的倍率，重锤为额外破势秒数，弩为每贯穿一敌增伤 | 不小于 0 |
| Mode | 字符串 | 普攻行为 | `gun`、`thrust`、`sweep`、`slash` 之一 |
| Reach | 数值 | 近战作用距离 | 非 `gun` 必须大于 0 |
| Shots / SpecialShots | 整数 | 普攻与武器技的弹数 | 1 至 32 |
| Arc | 数值 | 多弹道之间的夹角，弧度 | 不小于 0 |
| Pierce | 布尔 | 弹体是否贯穿敌人 | 是或否 |
| Slow | 数值 | 武器技命中后的减速秒数 | 不小于 0 |
| Life / SpecialLife | 数值 | 普攻与武器技弹体的存活秒数 | 大于 0 |

## skills.json

每条对应 `SkillRegistry` 中一个已注册的技能。冷却、灵力消耗、投射物数量、治疗量、加速比例和持续时间以该技能的 `SkillData` 资源为准，本文件只覆盖本章的形态、图标、伤害、范围和弹速。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Id | 字符串 | 技能资源 Id | 非空，唯一，必须在 `SkillRegistry` 中注册 |
| Icon | 整数 | 术法图标序号 | 0 至 31 |
| Form | 字符串 | 施放方式 | `projectile`、`area`、`speed`、`heal`、`frost`、`arc`、`rain` 之一 |
| Damage | 字符串 | 伤害类型 | `physical`、`ember`、`frost`、`shock`、`riftbite`、`poison`、`soul` 之一；`heal` 与 `speed` 不填 |
| Spread | 数值 | 弹体之间的夹角，弧度 | `projectile` 使用，不小于 0 |
| Power | 数值 | 基础威力 | 伤害技能使用 |
| Radius | 数值 | 作用范围半径 | `projectile`、`area`、`arc`、`frost`、`rain` 必须大于 0 |
| Speed | 数值 | 弹速，世界单位每秒 | `projectile` 必须大于 0 |
| Cue | 整数 | 施放音效编号 | 0 至 11 |
| Targets | 整数 | 雷击的目标数 | `arc` 必须大于 0 |
| Duration | 数值 | 减速持续秒数 | `frost` 必须大于 0 |
| Waves | 整数 | 落下的轮数 | `rain` 取 1 至 20 |
| Delay | 数值 | 第一轮落下前的延迟秒数 | `rain` 使用，不小于 0 |
| Interval | 数值 | 轮次之间的间隔秒数 | `rain` 必须大于 0 |
| Range | 数值 | 瞄准落点的最远距离 | `rain` 必须大于 0 |

## perks.json

`Index` 0 至 15 为原有强化，`Index` 16 起必须是关联术法的主动强化。数量不少于 16。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Index | 整数 | 存档中的强化位置 | 从 0 起连续，数量不少于 16 |
| Id | 字符串 | 强化引用名，基础件的 `Requires`、试炼构筑的 `Talent` 引用它 | 非空，唯一 |
| Name | 字符串 | 显示名称 | 非空 |
| Description | 字符串 | 说明文本 | 数值改动后同步更新 |
| Icon | 整数 | 图标序号 | 0 至 31 |
| Value | 数值 | 强化数值，按各项强化自身的逻辑解释 | 纯开关或主动术法为 0 |
| Skill | 字符串 | 关联的术法 Id | `Index` 16 起必填，必须是 `skills.json` 中的 Id |
| Repeatable | 布尔 | 是否可以重复获得 | 是或否 |

## items.json

至少 6 条，新增装备在末尾追加连续 `Index`。至少要有一件既不需要工坊也没有前置强化的装备。

基础效果除了原有的单条 `Effect`/`Value`，也可以写成 `Effects` 数组，一件装备可带多种效果，两种写法同时读取。效果名必须在 `CrossingCatalog.EffectStack` 登记，叠加方式也在此定义：`move_bonus`、`extra_chain`、`fire_seconds` 相加，`dash_speed` 取最高的一件，`rapid_guard`、`first_guard` 只取第一件。新增效果名需在此登记并在战斗逻辑中消费，否则加载时报出装备 Id。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Index | 整数 | 存档中的基础件位置 | 0 至 5 连续 |
| Id | 字符串 | 装备引用名 | 非空，唯一 |
| Icon | 整数 | 图标序号 | 0 至 31 |
| Name | 字符串 | 显示名称 | 非空 |
| Description | 字符串 | 说明文本 | 显示用 |
| Slot | 整数 | 穿戴位置 | 0 防具、1 足具、2 饰物 |
| Value | 数值 | 效果数值，按 `Effect` 解释 | 不小于 0 |
| Effect | 字符串 | 生效方式 | `rapid_guard`、`first_guard`、`move_bonus`、`dash_speed`、`extra_chain`、`fire_seconds` 之一，含义见上文"增加一件装备" |
| NeedsForge | 布尔 | 是否需要营地修好工坊后才进入补给池 | 可省略，默认否 |
| Requires | 字符串 | 需要持有的强化 Id | 可省略；填写时必须是 `perks.json` 中的 Id |

## gear.json

顶层对象，含 `Qualities` 与 `Affixes` 两个数组。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Qualities[].Id | 字符串 | 品质引用名 | 非空，唯一 |
| Qualities[].Name | 字符串 | 品质显示名 | 非空 |
| Qualities[].Weight | 整数 | 品质的抽取权重 | 不小于 0，总和大于 0 |
| Qualities[].Affixes | 整数 | 该品质的词缀条数 | 不小于 0；每个槽位的可用词缀数必须不少于最高档的条数 |
| Qualities[].Lo / Hi | 数值 | 词缀数值在 Min 到 Max 之间的落点范围 | 0 至 1，Lo 不大于 Hi |
| Affixes[].Id | 字符串 | 词缀引用名 | 非空，唯一 |
| Affixes[].Name | 字符串 | 词缀显示名 | 非空 |
| Affixes[].Stat | 字符串 | 词缀修改的属性 Id | 必须是 `balance.json` 的 `Stats` 中的 Id，或 `max_hp` |
| Affixes[].Min / Max | 数值 | 词缀数值范围 | 不小于 0，Min 不大于 Max |
| Affixes[].Slots | 整数数组 | 只出现在哪些槽位 | 可省略或为空，表示任意槽位；取值 0 至 2 |

## loot.json

数组。必须包含 Id 为 `coin` 的一条，击杀与破坏杂物的权重总和都要大于 0。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Id | 字符串 | 掉落引用名 | 非空，唯一；`coin` 必须存在 |
| Icon | 整数 | 地面掉落的图标序号 | 0 至 31 |
| Weight | 整数 | 击杀后掉落的相对权重 | 不小于 0 |
| PropWeight | 整数 | 破坏杂物后掉落的相对权重 | 不小于 0 |
| Heal | 整数 | 拾取时恢复的生命 | 不小于 0；满血时整件折为旧币 |
| Mana | 整数 | 拾取时恢复的灵力 | 不小于 0；满灵力时整件折为旧币 |
| Coins | 整数 | 拾取时获得的旧币 | 不小于 0 |
| Charge | 整数 | 拾取时获得的源质 | 不小于 0 |

## resonances.json

必须恰好 3 条，`Index` 0 至 2，`Id` 依次为 `kindle`、`fork`、`riposte`。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Index | 整数 | 存档中的联动位置 | 0 至 2 连续 |
| Id | 字符串 | 联动引用名 | 固定为 `kindle` 踏焰、`fork` 回雷、`riposte` 刃阵 |
| Name / English | 字符串 | 中文与英文名称 | 非空 |
| First / Second | 整数 | 两项前置强化的 `Index` | 0 至强化总数减 1，两者不能相同 |
| Damage | 数值 | 联动效果的基础伤害 | 大于 0 |
| Radius | 数值 | 联动效果的作用半径 | 大于 0 |
| Hits | 整数 | 次数或目标数：回雷为目标数，刃阵为环斩次数 | 可省略，默认 1，不小于 1 |
| Period | 数值 | 刃阵两次环斩的间隔秒数 | 刃阵必须大于 0 |
| Description | 字符串 | 中文说明，可用 `{hits}` 占位 | 显示用 |
| Hint | 字符串 | 英文提示，可用 `{hits}` 占位 | 显示用 |

## sites.json

必须恰好 10 条，`Index` 0 至 9。交互与规则按 `Kind` 识别职能，`Index` 只决定存档位置与地图绘制顺序；三处供电点必须是 `bridge`、`lane`、`shrine` 各一，其余 `gate`、`crate`、`hunt`、`herb`、`shop`、`mirror`、`forge` 各一。供电点与总闸保留配置坐标，其余地点每局随机偏移。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Index | 整数 | 存档位置与地图顺序 | 0 至 9 连续 |
| Kind | 字符串 | 地点职能 | 见上，必填 |
| Id | 字符串 | 地点引用名 | 非空，唯一 |
| Name | 字符串 | 地点显示名 | 非空 |
| X / Y | 数值 | 地点的世界坐标 | X 取 64 至 1472，Y 取 145 至 1049；远征开始时 `Index` 4 至 9 的位置按种子随机偏移 |
| Icon | 整数 | 地点物件图标序号 | 8 至 15 |

## dialogue.json

二维字符串数组，当前 6 组。每组内中文与英文交替排列，偶数位为中文，奇数位为对应英文。营地中反复与同一人交谈时按组轮换显示。

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| 数组下标 | 整数 | 营地人物序号：0 系绳人，1 铁匠，2 藏架人，3 商人，4 守镜人，5 剑师 | 0 至 5 |
| 元素 | 字符串 | 对白的一行，中文与英文成对出现 | 每组行数为偶数 |

## balance.json

顶层对象，按系统分组。难度 `Tides` 不在本文件，见 `Chapter/Crossing/Combat/Crossing.Difficulty.cs`。

| 键 | 所属系统 | 含义 |
| --- | --- | --- |
| TemperCost | 兵器制造 | 兵器单独改铸淬火或进化分支的费用 |
| TemperPaths | 兵器制造 | 淬火路线数组，每项含 `Id`、`Name`、`English` 与每层附加的 `Bonus`（键为属性 Id） |
| ForgeCosts | 兵器制造 | 升锻每级的旧币费用，必须提供九级费用 |
| TransferCost | 兵器制造 | 与备用兵器互换锻级和淬火所需旧币 |
| ForgeGain | 兵器制造 | 每级锻造提升的兵器威力比例 |
| QualityGain | 兵器制造 | 每提高一档品质提升的兵器威力比例 |
| FusionCost | 兵器制造 | 兵器合成一次的旧币费用 |
| Traits | 兵器制造 | 兵器词缀池，每项含属性 Id `Stat` 与倍数 `Scale` |
| TraitBase / TraitStep | 兵器制造 | 兵器词缀数值等于（TraitBase + 品质序号 × TraitStep）× Scale |
| PolishCost | 兵器制造 | 磨砺一次的旧币费用 |
| PolishStep | 兵器制造 | 每次磨砺推进词缀取值范围的比例，0 到 1 |
| EtchCost | 兵器制造 | 换纹一次的旧币费用 |
| EtchRoll | 兵器制造 | 换纹后新值落在可取范围中的位置，0 到 1 |
| SalvageBase / SalvageStep | 兵器制造 | 拆解返还的旧币等于 SalvageBase 加品质序号乘 SalvageStep |
| SkillMax | 术法分支与专精 | 术法可以升到的最高等级 |
| RankPower / RankHaste / RankCooldown | 术法分支与专精 | 每超过一级线性累计的威力比例、加速效果与冷却缩短 |
| BranchRank | 术法分支与专精 | 解锁分支所需的术法等级 |
| AwakenRank | 术法分支与专精 | 解锁专精所需的术法等级，必须高于 BranchRank |
| RespecCost | 术法分支与专精 | 改选分支或专精的旧币费用，练功房免费 |
| FlowCost / FlowCooldown | 术法分支与专精 | 分支选项中降低灵耗与缩短冷却的比例，0 到 1 |
| AwakenCharge | 术法分支与专精 | 专精在成功施法时增加的源质 |
| AwakenRoll | 术法分支与专精 | 专精改为回退时，返还的闪避充能秒数 |
| StudyCap | 术法分支与专精 | 一局内术法共享技能点的上限 |
| ShapeShots | 术法形态 | 分焰分支增加的弹数 |
| ShapeWaves | 术法形态 | 星瀑分支增加的轮次 |
| ShapeTargets | 术法形态 | 引雷分支增加的目标数 |
| ShapeDuration | 术法形态 | 长风与凝霜分支增加的持续秒数 |
| ShapePower | 术法形态 | 续灯分支提高的治疗量比例 |
| ShapeArea | 术法形态 | 环刃分支扩大的范围比例 |
| RepeatBlast | 术法形态 | 弹体类术法在同次施法中重叠命中时的伤害倍率，0 到 1 |
| AutoHealAt | 自动副技 | 治疗类副技触发时的生命比例上限，0 到 1 |
| AutoRange | 自动副技 | 副技自动施放时使用的默认范围半径 |
| PointsPerLevel | 修行 | 每次发放修行点时的点数 |
| PathLevels | 修行 | 分批发放修行点的等级列表，各项互不相同，取 2 至 8 |
| PathCap | 修行 | 每条修行路线的投入次数上限 |
| Paths | 修行 | 修行路线数组，每项含 `Id`、`Name`、`English` 与每次投入的 `Bonus` |
| ArmorScale | 防御与护盾 | 近战与冲锋减伤公式的常数：铁衣 ÷（ArmorScale + 铁衣） |
| ReductionCap | 防御与护盾 | 各类条件减伤相乘后的总减伤上限，0 到 1 之间 |
| BarrierDelay | 防御与护盾 | 无伤多少秒后灯盾开始恢复 |
| BarrierRate | 防御与护盾 | 灯盾每秒恢复的速度 |
| RollTime | 防御与护盾 | 闪避的充能时间，秒 |
| DrainLimit | 防御与护盾 | 汲生每秒可回复的生命额度 |
| ExecuteAt | 防御与护盾 | 斩决生效的敌人生命比例阈值，0 到 1 |
| ScoutPack | 炮灰与刷怪 | 探索期每批增援的数量 |
| WavePack | 炮灰与刷怪 | 两波怪潮各自的基础批量，长度为 2 |
| WaveLimit | 炮灰与刷怪 | 两波怪潮各自的在场上限，长度为 2 |
| WaveHeal | 炮灰与刷怪 | 每波怪潮结束后恢复的生命 |
| FodderSeconds / FodderMin / FodderMax | 炮灰与刷怪 | 上文描述为炮灰生命随玩家近期输出浮动的统计窗口与上下限。当前代码只在 `CrossingBalance.Validate` 中校验，战斗逻辑未读取，现行炮灰生命固定。实际是否启用：待确认 |
| EnvironmentCoin | 环境击杀奖励 | 每次借闸门或火带击杀获得的旧币 |
| EnvironmentCharge | 环境击杀奖励 | 每次借势击杀获得的源质 |
| RouteWindow | 环境击杀奖励 | 借势连杀的续接秒数 |
| BonusKills | 环境击杀奖励 | 每累计多少次借势击杀追加一笔旧币 |
| EnvironmentBonus | 环境击杀奖励 | 每满 BonusKills 追加的旧币 |
| BossFinalAt | 首领百骸 | 百骸进入末段时的生命比例，大于 0 且小于 0.5 |
| BossLastTempo | 首领百骸 | 末段的出招间隔秒数 |
| BossPressure | 首领百骸 | 首领场内除落闸以外的敌方伤害倍率 |
| CrossWarning | 首领百骸 | 截江预警的秒数 |
| CrossSafeHalf | 首领百骸 | 截江安全横道的半宽，30 至 65 |
| CrossDamage | 首领百骸 | 截江的伤害 |
| BoneEchoDelay / BoneEchoPower | 首领百骸 | 骨鸣的预警秒数与基础伤害 |
| BoneGuard | 首领百骸 | 百骸骨甲的减伤比例，破甲按比例抵消 |
| FirstGuard | 首领百骸 | 百骸第一阶段蓄力期间的减伤比例，破甲按比例抵消 |
| FractureBonus | 首领百骸 | 裂纹期间破甲带来的额外增伤系数 |
| GateHeal | 首领百骸 | 进入首领场时恢复的生命 |
| ReactionDelay | 首领百骸 | 生成新预警时假定的玩家反应秒数，用于检验预警能否步行避开，0 到 1 |
| ShopPrices | 难度与商店 | 商摊八种商品的价格，顺序为药汤、灵茶、源晶、行囊、风符、燕羽、玄甲符、灵墨，长度为 8，不得重排 |
| ShopRefresh | 难度与商店 | 商摊换货的旧币费用 |
| GazeSteps | 照骨镜注视 | 三条注视路线每层的 `Power` 收益与 `Cost` 代价，顺序为赤瞳、听潮、石心；石心按护盾点数，其余按百分数 |
| GazeCap | 照骨镜注视 | 每条注视路线的层数上限，1 至 5 |
| Combos | 强化与联动 | 每把兵器一项合成技，字段见下方说明 |
| ComboCost | 强化与联动 | 合成技强化版额外消耗的灵力，0 到 100 |
| ScatterRefund | 强化与联动 | 坠星命中后缩短的闪避充能秒数，必须小于 RollTime |
| EmberSeconds / EmberRadius | 强化与联动 | 余火印在闪避起点留下火带的秒数与半径 |
| TwinAngle / TwinDamage | 强化与联动 | 双鸣印追加两枚穿透弹的夹角与伤害比例 |
| ThunderTargets / ThunderRadius / ThunderDamage | 强化与联动 | 惊蛰印与引雷符的雷击目标数、半径与伤害 |
| SealGuard | 强化与联动 | 折锋、烬衣、定岳三枚印的减伤比例，0 到 1 |
| RootHeal | 强化与联动 | 复苏印在受伤后避战回血的生命 |
| TideDash | 强化与联动 | 回潮印在完美闪避或避开截江后缩短的闪避充能秒数 |
| CounterWard | 强化与联动 | 近战携带刃阵联动时，完美闪避后返刃命中回复的灯盾点数 |
| PoisonTicks / PoisonInterval | 毒素与流血 | 每层毒素的跳数与间隔秒数 |
| PoisonLimit | 毒素与流血 | 同一敌人身上的毒素层数上限，1 至 10 |
| BloodSpeed | 毒素与流血 | 流血时毒发速度的倍率，1 至 5 |
| BowPoison / BladePoison | 毒素与流血 | 弩与旋风斩附加的毒伤比例 |
| BleedTicks | 毒素与流血 | 流血的跳数，间隔与毒素相同 |
| PoisonMain / PoisonSplash | 毒素与流血 | 毒爆对本体与邻近敌人的伤害比例 |
| PoisonRadius | 毒素与流血 | 毒爆的作用半径 |
| BlastTargets | 毒素与流血 | 毒爆影响的邻近敌人数量上限 |
| Legacy | 传承 | 三项传承数组，每项含 `Id`（固定为 `salvage`、`scribe`、`scout`）、`Name`、`English`、`Cost`（灯芯费用）与 `Value` |
| Stats | 属性与分组 | 全部属性的数组，每项含 `Id`、`Name`、`English`、`Base` 初值、`Cap` 上限、`Flat`（是否按数值显示）、`Hint` 中文说明与 `Info` 英文说明 |
| StatGroups | 属性与分组 | 属性面板的分组数组，每项含 `Name`、`English` 与组内属性 `Keys`；所有分组合起来必须恰好覆盖全部属性 |
| Trials | 其他 | 练功房的六套试炼构筑，字段见下方说明 |
| LevelDamage | 其他 | 每升一级增加的全局伤害比例 |
| StaggerSeconds | 其他 | 打断蓄力或冲锋造成的破势持续秒数 |
| StaggerBonus | 其他 | 对破势目标的增伤比例 |
| HeavyReduction | 其他 | 铁甲尸将蓄力期间的减伤比例，破甲可抵消，0 到 1 |
| Finisher | 其他 | 近战第三击的伤害倍率 |
| MarkSeconds | 其他 | 裂纹与三击标记的持续秒数 |
| ReactionWindow | 其他 | 打断后接手动霜环时延长的破势秒数 |
| BloomGain | 其他 | 踏焰命中三击标记时的额外伤害倍率 |
| ThawDelay | 其他 | 迟缓与破势并存时延长破势的判定间隔秒数 |
| SeedInterval / SeedMana | 其他 | 追伤回灵要求同敌手动三击的最小间隔秒数，以及达成的回灵量 |
| StrikeDelay / StrikeCharge / CriticalCharge / StrikeMana | 其他 | 手动直击获得源质的最小间隔秒数、普通命中与会心命中的源质，以及同时回复的灵力 |
| CinderTime | 其他 | 烬印的持续秒数 |
| CinderBoost | 其他 | 引爆烬印的增伤比例，0 到 1 |
| CinderRefund | 其他 | 引爆烬印后缩短的闪避充能秒数 |
| DischargeBoost | 其他 | 雷击命中迟缓目标的增伤比例，0 到 1 |
| ReactDelay | 其他 | 同一目标两次元素反应之间的最短间隔秒数 |
| HuntWindow | 其他 | 击杀持灯者后解锁专精的窗口秒数 |
| RelayRetry | 其他 | 供电点挑战失败后再次尝试的间隔秒数 |

`Combos` 每项的字段：

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Weapon | 字符串 | 触发该合成技的兵器 Id | 必须与 `weapons.json` 的兵器一一对应 |
| Name / English | 字符串 | 合成技名称 | 非空 |
| First / Second | 字符串 | 两个组成术法的 Id | 须为 `skills.json` 中的 Id |
| StatA / StatB | 字符串 | 强化版所需的词缀属性，满足其一即可 | 属性 Id |
| Window | 数值 | 施放第一个术后触发第二个术的窗口秒数 | 大于 0 |
| Cooldown | 数值 | 触发后的冷却秒数 | 大于 0 |
| Radius | 数值 | 效果半径 | 除回春外必须大于 0 |
| Value | 数值 | 按合成技解释：焰轮为火带秒数，回雷为目标数（整数），寒锋为减速秒数，坠星为爆炸延迟秒数，镇岳为补盾点数，回春为回复生命 | 大于 0 |
| Power | 数值 | 基础伤害 | 除焰轮外必须大于 0 |

`Trials` 每项的字段：

| 字段 | 类型 | 含义 | 取值或限制 |
| --- | --- | --- | --- |
| Name / Label | 字符串 | 试炼构筑的名称与短标签 | 非空 |
| Weapon | 字符串 | 使用的兵器 Id | 须在 `weapons.json` 中 |
| Talent | 字符串 | 预设携带的强化 Id | 须在 `perks.json` 中 |
| Main / Auto | 字符串 | 主技与副技的术法 Id | 两者不能相同 |
| Focus | 整数 | 预设的专精序号：0 扩散，1 聚势，2 破甲凝霜，3 三击踏焰 | 0 至 3 |
| Hero | 整数 | 使用的角色：0 拾荒者，1 旧世猎人 | 0 或 1 |
| MainMax | 布尔 | 为真时主技满级并获得专精，为假时由副技满级并获得专精 | 是或否 |
| Path1 / Path2 | 字符串 | 预设投入的两条修行路线 Id | 须在 `Paths` 中，两者不能相同 |
