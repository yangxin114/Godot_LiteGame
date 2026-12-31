# 《天隙》第一章配置和扩展

Godot .NET 4.7.2，F5 进入 Chapter/Crossing.tscn。改好 JSON 后重新启动场景。PNG 和 .tres 先等编辑器导入完成。导出时将 Data/Crossing/*.json 包含在非资源文件过滤器里，并包含动态加载的图片、技能资源和翻译。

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

**Id 用作内容引用，Index 是旧存档位置。** 可调整文件中对象的顺序。已发布的 Id 和 Index 请保持稳定。新增装备或主动强化时用下一个连续 Index，已有记录不要插号或重排编号。新增掉落品使用唯一 Id。若数值写入了 Description，调整数值后也要更新说明与译文。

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

存档中每个槽位保存基础件 Index 与词缀 Id、数值。旧存档只有 Index，按无词缀基础件处理。悬停技能图标可看到类型、基础→实际伤害、倍率、冷却与灵耗的基础→实际值、联动条件与激活状态；行装页列出各槽品质、词缀与合计加成。

### 技能与成长

- 冷却、消耗、投射物数量、治疗量、加速比例和持续时间以原有 [技能注册表](../../Scripts/Customization/SkillRegistry.cs) 对应的 SkillData 资源为准。调整这些 .tres 会影响同样引用它们的其他场景。
- 第一章的弹速、伤害和半径覆盖通用基础值。Form 可用 projectile、area、speed、heal。后两种使用 Effects[0]。例如只改旋风斩冷却，请编辑 [WhirlSlash.tres](../Skills/WhirlSlash.tres) 的 Cooldown。只改本章旋风斩的半径，请改 skills.json 中 WhirlSlash 的 Radius。
- 已注册的技能可加入 skills.json，再用 perks.json 的 Skill 指向该 Id。新增原项目技能要注册 .tres。现有被动强化的 Value 按对应被动逻辑解释，纯开关或主动技能的 Value 可为零。新被动逻辑、新施放方式和新敌人行为需要代码。
- 本章仍限定两名可选角色、六类敌人、两类武器和十处地点。玩家特性、首批强化、敌人 AI 与关卡事件按原有编号执行。修改这些种类或存档布局时应同步迁移数据并补测试。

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

## 运行路径和验证

[入口](../../Chapter/Crossing.cs)负责场景生命周期。[运行时适配](../../Chapter/Crossing.Runtime.cs)连接 CharacterEntity 与存档。[配置加载](../../Scripts/Customization/CrossingCatalog.cs)复用 JsonConfigLoader 和 SkillRegistry。Scripts/Scenes/Crossing*.cs 分担输入、状态、遭遇和战斗。Scripts/UI/CrossingViews.cs 绘制视图。Chapter 下的 Visual、Extras、Details 仍保留第一章专用展示及事件。

使用 Godot .NET 控制台运行：

```text
dotnet build Test.csproj
godot --headless --path . -- crossing-test
godot --path . -- crossing-preview
```

将 godot 替换为本机引擎可执行文件。测试使用独立存档，部分断言以默认数值为基线。预览输出到本地 .gpt-test 目录。

## 第一章地图编辑

用 Godot 打开 [CrossingMap.tscn](../../Chapter/CrossingMap.tscn)，从场景树选择对应 TileMapLayer 直接绘制。画布 48×36，每格 32 像素。共用 [CrossingTiles.tres](../../Chapter/CrossingTiles.tres)。地图生成脚本用于重建初始布局，运行会覆盖手工调整，普通编辑无需运行。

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

每击杀一名铁甲尸将（含守印者）在荒村掉落一把兵器，F 或左键拾取。用闸门或火带击杀敌人额外获得旧币与源质，每次击杀续接 RouteWindow 秒，累计每满 BonusKills 再加一笔旧币。兵器保存在 Run.arm 与 Run.arsenal 中，和防具共用 GearRoll 的品质字段。强化消耗 20、35、50 旧币。两把备用武器合成消耗 15 旧币，保留主材类型和较高锻造等级，可指定主材或副材词缀，副材无词缀时保留主材。两件同阶升一品，异阶取高，珍奇封顶。练功房使用副本，提供各类练习兵器。结束远征重置兵器和技能成长。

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

- 兵器升锻时同时选择一条 TemperPaths 路线，所有层数采用同一路线。每层既有 ForgeGain 又有路线 Bonus，满锻仍可花 TemperCost 改铸。合成沿用主材路线，主材未淬火时才继承副材路线。路线用稳定 Id 保存。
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
