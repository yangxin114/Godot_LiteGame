# 归墟夜景 · 素材与验收

主色为炭墨 10161E、青石 39434A、松青 244044、冷灰 748083。玉青 78B4AC 指向门和对话，骨白 E4D6B9 用于可读信息，朱砂 83352B 与灯火 DF8440 只作局部暖色。生成时用此色板引导，不强制原画每个像素只有八色。人物另经 InkSheet 限色。界面保留深色底和浅色焦点两种明度。

下一批先核查横向像素密度、斜俯视角度、足底、深色轮廓和光向。以本目录 night.png 为场景参照，立绘和敌人用各自现有单角图集作轮廓参照。对照 640 × 360 逻辑画面检查 UI 遮挡与可交互物辨识度。

- night.png → Chapter/refuge_night.png。场景逻辑坐标 800 × 450。门中心 (655,165)，交互落点 (655,226)，灯心 (400,100)。替换时需一起检查 Refuge.tscn、Rift.gdshader 和门洞点击区域。
- stand.png → 两名玩家动作表第六行，各四格。保留前五行。动作播放次序 0、1、2、1、0、3，每轮 3.2 秒。
- trim.png → night_book 618 × 280，night_tab 和 night_focus 512 × 76。面板九宫格，按钮分段拉伸。
- 复用原有 NPC、技能图标、墨刷、说明纸、战斗地图、行走攻击等。与本次新生成原画分开记录。
- 验证使用 crossing-test 和 crossing-preview。预览 0 标题、7 设置、16 营地、17 猎人、18 守灯人、19 山门。

## 生成记录

### night

Create a finished full bleed 16:9 landscape gameplay background plate for an exquisitely detailed dark Chinese ink-wash PIXEL ART action roguelike. HIGH oblique top-down fixed camera. A desolate last refuge on an abandoned mountain highway toll plaza 120 years after a celestial catastrophe. Deep midnight after rain, haunting vastness, beautiful lonely tragic atmosphere, underlit, ink-black edges. Charcoal ink #10161e, steel slate #39434a, deep green-blue #244044, cold ash #748083, smoky jade #78b4ac, bone ivory #e4d6b9, dried cinnabar #83352b, tiny fire amber #df8440. Restrict highlights, no neon. Crisp deliberate pixel clusters with small broken ink edges. 
Precise playable layout. Upper 45% a stunning silhouette skyline: distant misty jagged mountains like layered Song ink scrolls in shadow, a cracked pale jade eclipse with one thin vertical tear high in sky, the severed end of an overgrown elevated freeway, abandoned concrete toll booths adapted as shrines. Left upper corner a small dark dilapidated Chinese tiled house with one dim slit window. At x=48%, massive twisted ancient pine growing out of the crumbling concrete barrier, with ONE single large glowing deep orange round paper soul lamp hanging from a branch exactly at x50% y26%, and weathered wooden name tablets suspended below it, a small altar beneath. At x=82%, y=33% a magnificent ritual expedition portal: Traditional Chinese roofed black stone gate with twin tall pillars, the central doorway filled with misty rippling dark deep jade light and a small pale vertical fissure. The gate base on the courtyard at 46% height. Isolate it against mountains. No other gates.
LOWER 54% is the broad flat empty walkable arena from side to side, midnight blue gray rain-wet cracked flagstones with faded yellow toll lane paint, faint vertical broken reflections of lamp and gate, readable subtle paving slabs, lots of negative space for actors. Leftmost edge a tattered book stall; rightmost edge a tiny glowing forge, lower corners frame floor with dark foliage, wrecked car and stacked supplies. Warm light only from the one lantern and forge, never bright. No people, no characters, no typography, no HUD, no borders, no icons, no menu. No sunset. Precise retro game pixel art, no airbrush.

### stand

Produce a transparent RPG game sprite sheet aspect ratio 2:1, STRICT 4 columns by 2 rows equal square cells. Only 8 complete idle sprites, no backgrounds, no shadows, no text. Match character identities from the two reference character atlases. Design ONLY relaxed front-facing IDLE poses. Low resolution pixel art, 32px sprites, chibi big head, black outlines, readable pixels. Charcoal ink #10161e, steel slate #39434a, deep green-blue #244044, cold ash #748083, smoky jade #78b4ac, bone ivory #e4d6b9, dried cinnabar #83352b, tiny fire amber #df8440. Restrict highlights, no neon. Crisp deliberate pixel clusters with small broken ink edges.
Top row: four frames of reference 1 white-haired topknot young adult scavenger, red scarf, light ivory short cloak, brown boots, short sword resting vertically beside right thigh pointing DOWN. Bottom row: four frames of reference 2 deep green hooded hunter with weathered cloak carrying old musket lowered across waist.
Every pose faces DIRECTLY TOWARDS VIEWER, symmetric standing upright with BOTH feet planted FLAT on the same baseline, boots spaced shoulder width side by side, hands relaxed, still cape. Consistent sprite size and feet position in all frames. Four frames in each row are nearly identical: at rest, slight inhale, full inhale shoulders raised by one pixel, exhale and blink. No stepping or running, no lunges, no wind. Keep all feet completely visible. Each sprite centered in own equal cell with 10% transparent margins.

### trim

Create a square game UI asset atlas, transparent background. Reference image is ONLY for palette + material inspiration, do not depict the scene. Handcrafted retro dark Chinese ink-wash pixel art interface for a ruined sanctuary under an eclipse. Charcoal ink #10161e, steel slate #39434a, deep green-blue #244044, cold ash #748083, smoky jade #78b4ac, bone ivory #e4d6b9, dried cinnabar #83352b, tiny fire amber #df8440. Restrict highlights, no neon. Crisp deliberate pixel clusters with small broken ink edges. Exactly THREE separate UI assets stacked vertically with transparent air gaps. All front view perfectly rectangular, almost full image width. NO TEXT AT ALL. 
Top 52%: ONE wide landscape 2:1 rectangular EMPTY dialogue panel. Matte near-black blue-green inkstone center, almost entirely blank with subtle Chinese ink cloud and mountain texture on bottom rim. Very slim hand-worn old bronze outline, intricate but delicate angular bronze jade inlay details at four corners, small cinnabar knotted cord tied along left rim like ancient threadbound journal. Clean straight nine-slice edges. 
Next 22%: ONE horizontal empty 5:1 rectangular button. Flat charcoal lacquer fill with extremely subtle patina and narrow jade cracked border, little crescent motifs at left and right end caps, empty body. 
Final 22%: ONE identical size bright selected state button, aged warm pale bone ivory rice paper fill with narrow distressed bronze border and small vermilion seal at one end and ink stroke on the other. Empty body. 
No additional objects. No fake letters, no words, no characters, NO labels or badges in centers. No glossy modern gradients, fine details at edges only.

