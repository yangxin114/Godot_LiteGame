# 创意工坊配置目录(res://plugins/workshop)

此目录存放玩家与敌人的内置 JSON 配置(第三方可通过 `user://plugins/workshop` 同名 `Id` 覆盖)。

## 目录与加载

- `players/*.json` — 玩家配置
- `enemies/*.json` — 敌人配置

加载顺序:先 `res://plugins/workshop/<type>`,再 `user://plugins/workshop/<type>`;同名 `Id` 由外部(user://)覆盖内置。坏文件跳过并记日志,不影响其它文件。

## 通用字段

- `Id`(string,必填)— 唯一键,覆盖与引用依据,建议 snake_case。
- `Name`(string,必填)— 显示名,可重复。
- `SpriteFramesPath` / `ColorHex` — 外观字段,均可省略(引用现成 SpriteFrames 资源,或色块占位;两者都缺则用默认灰块并告警)。

## Stats(数值)

`Stats` 是 `{StatDefId: 数值}` 字典,key 必须是已注册 StatDef(见 `Scripts/Numerical/StatDefDataLoader.cs`,内含 max_health/move_speed/physical_damage/magical_damage/armor/magic_resistance/元素伤害与抗性/暴击等数十项)。新数值属性 = 在 StatDefDataLoader 登记一行 + 在此加一行。未知 key 会被剔除并告警。`current_*`(当前值)属于实例状态,规则上禁止写进模板(系统从对应 max 派生;仅有少量防御性忽略)。

## 玩家专属

- `Abilities`(string[],可选)— 技能 Id 列表,引用内置技能数据(如 `FireBallSkill`)。未知技能 id 在生成实体装配时被剔除并告警。

## 敌人专属

- `CollisionRadius`(number,可选,默认 16)— 碰撞体半径。

## 示例

见 `players/example_firewizard.json`、`players/example_lightning.json`、`enemies/example_karasu_tengu.json`。
