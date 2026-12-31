# 《天隙》第一章 · 荒村过闸

Godot 4.8 .NET，默认入口 Chapter/Crossing.tscn。F5 运行，方向键或 WASD 选项，F 出发或继续，M 静音。Esc 可查看装备、存档返回或放弃。仅用游戏窗口正常退出或暂停保存，强制终止可能回到上一记录。

WASD 移动，鼠标瞄准，长按左键攻击，右键武器技，Q 火球，升级获得第二技能后用 E。空格闪避，R 满槽爆发，F 操作，Tab 开关地图并暂停战斗，方向键选择地点，F 标记或取消。营地、升级、换装、交易、结算均可用 F 或左键确认，也保留右键点击选项。走近设施后，左键点设施、名称或提示条，与按交互键相同。左键点空地或敌人仍攻击。可在设置切换语言。战斗中右键仍是武器技。悬停下方技能图标可查看详情，遮罩代表冷却或充能进度。

断桥按 F 拆栅合闸、车道躲开红区、古庙击败尸将。选两处按 F 供电，度过两波怪潮。可绕路找药棚和商摊。照骨镜会让百骸追踪落闸。总闸处按 F 确认进入。首次过关解锁猎人，灯芯可开启工坊和藏架。

营地点击试剑桩进入练功房：使用当前角色与远征中的装备、技能、冷却和移动，打三个固定耐久 300 的木桩，击破后重铸。右上方统计总伤害、命中、暴击、单击最高和每秒伤害。木桩不还手，不刷怪，不获得经验、旧币或灯芯，不写入存档。Esc 或点击营门回到营地原位，进行中的远征不受影响。

本章使用 GameRoot、CharacterEntity 及组件、SkillRegistry、CooldownService 和章节战斗规则，存档 user://crossing1。参阅 [配置和扩展](../Data/Crossing/README.md)。旧原型的场景、测试和数据已移入仓库根 `Deprecated/`；脚本按职责分在 `Chapter/Crossing/` 的 Core、Combat、Progression、Data、Interface 目录。自动测试参数为 --headless --path . -- crossing-test；预览参数为 -- crossing-preview。测试使用独立存档。脚本试玩使用自动瞄准与闪避，仅覆盖部分路线。

## 资产记录

ChatGPT Image 生成 atlas.png（4×4 图集，透明）、ground.png（闸口地面）、village.png（荒村全景）。原图保留在本机生成目录，前两张做最近邻缩放。Godot 绘制界面、文字、预警与战斗反馈，中文采用系统字体。角色运行时使用 Asserts/Crossing 下按角色合并的图集。walk、strike、vertical、death 和 atlas 仅作原图备份。左右镜像，纵向步态用前后视图交替镜像。死亡四帧，尸体最后 1.5 秒淡出，总计 7 秒，最多 90 具，切场清除。vfx 图集按刀光、命中、爆炸、源质四行播放。Sound 生成 40 秒循环配乐和音效母带。fx0 至 fx7 从四个有效瞬态剪辑，并按用途调整音量和音高。

### 图像生成记录

One square game sprite atlas PNG transparent background. STRICT 4 columns x 4 rows 16 DISTINCT isolated sprites centered equally spaced on identical square cells, no outlines between cells, no text. Each sprite fits 76% cell with clear gap. Professional chunky 24x24 low resolution pixel art, hard pixel clusters black outline, top down 3/4 RPG, dark Chinese fantasy overgrown apocalypse. charcoal jade bone gold and vermilion. Row 1: white haired swordsman bright ivory cloak long red scarf sword, hooded gun hunter teal cloak rifle, blue grey walking corpse, red rabid leaping ghoul. Row 2: purple undead archer, bloated green round zombie glowing belly, hulking armored horned black Chinese warrior, giant horrifying skull fused with red striped tollgate robot and claws. Row 3: broken Chinese tiled roof shrine, abandoned rusty car, crooked pine tree, cracked rock pile grass. Row 4: glowing orange lantern on wood stand, gold chest, ancient turquoise glowing bronze mirror pedestal, ruin red striped toll barrier checkpoint booth. No shadows, no ground.

Create one square seamless tileable ground texture for top down pixel RPG. Whole image is ONLY flat ground. Moody very dark desaturated deep petrol green gray ruined Chinese village flagstone path reclaimed by moss and earth. Almost flat very low contrast so characters stand out. chunky authentic pixel art clusters like 128x128 native resolution. scattered cracks, tiny muted stones, worn broken irregular rectangular paving slabs half buried in moss. No perspective no objects no buildings no plants taller than grass no light source no shadows no border. Seamless repeat all edges.

Generate a seamless playable LEVEL MAP background for a dark Chinese pixel art roguelike, EXACT 4:3 landscape ratio. Directly top-down orthographic game screen, no perspective, no sky. An abandoned misty Chinese highway toll village at night. Match a retro dark slate jade and charcoal pixel fantasy game palette, subdued low contrast, beautiful chunky pixel clusters and ornate small details. Entire traversable flat muted dark moss stone flagstone ground, intersection of overgrown cracked asphalt highways with faded broken yellow lines running through center horizontally and vertically, a broken ring road connecting the four quadrants. Old broken concrete ruins, piles of scattered traditional roof tiles, a few collapsed red wooden shrines, rusty guardrails, tufts of grass and amber paper lanterns near edges. Small clusters of dark pine trees and silhouettes of traditional Chinese roofs only at outer rim. Keep middle widely OPEN and flat, playable with clear paths and no walls. No people, no creatures, no text, no UI, no symbols. Full bleed.

## 设置与战利品

营地或 Esc 暂停菜单可以设置或保存退出。音量逐次循环调节，分辨率选项切到窗口模式。选中键位后按新键，重复键位互换，Esc 取消。设置保存在 user://crossing_settings.json。敌人和场景杂物有机会掉落旧币、生命、灵力或宝箱，靠近自动拾取。icons.png 为 ChatGPT Image 原创技能及掉落图集。
