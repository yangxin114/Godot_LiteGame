# 数据与实体底座 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 让新增玩家/敌人 = 写一个 JSON 放进 `plugins/workshop` 目录,通过 WorkshopLoader(内置+`user://` 覆盖)读取,由 PlayerFactory/EnemyFactory 生成可用实体,全部数值经通用 `Stats` 字典写入现有 StatContainer。

**Architecture:** 每个实体类型只维护"一个场景壳 + 一个工厂";数据与代码解耦。JSON 经容错解析(坏文件跳过)进入强类型 Config;工厂把 Config 映射到现有 `Player`/新建 `EnemyEntity` 的 PlayerData + StatContainer + AnimatedSprite2D;技能经静态 `SkillRegistry`(显式路径)校验后仅装配挂载。验收 = 控制台自检场景 `ConfigLoaderTest`(无交互自动退出)+ 可视化 Demo `CharacterFactoryDemo`。

**Tech Stack:** C# / Godot 4.7(.NET),System.Text.Json,现有 `Numerical.StatDefDataLoader/StatContainer`、`Entities.CharacterEntity`、`Components.*`、`Logs.Logger2`。

**Spec:** `docs/superpowers/specs/2026-09-08-data-entity-base-design.md`

**约定(贯穿所有任务):**
- 代码只写 C#;中文注释(类、方法、复杂逻辑),日志字符串用英文;优先 `Logger2`。
- 日志格式:`Logger2.Info($"...")` 或 `Logger2.Info("...{0}", arg)`(仅这两种受支持签名)。
- 构建命令:`dotnet build`(工作目录为仓库根)。Godot 命令假定 `godot` 在 PATH;不可用时用编辑器运行场景代替。
- 提交:每次任务完成后 `git add` 精确文件再提交,绝不 `git add -A`(工作区有无关改动 `Test.csproj`/`project.godot`/`Test.csproj.old`,全程不动)。
- 执行者在有 Godot 项目变更(新 .tscn/.cs/.uid)后,先让编辑器重扫一次(见各任务验证步骤)。

---

### Task 0: 修复既有 Skill 系编译错误(基线 Task 0)

**背景**:dev HEAD 存在 13 个既有编译错误(全部集中在 `Scripts/Skills`),与本计划无关但会阻塞所有 `dotnet build` 验证。本任务只做"让代码可编译",不改行为、不重构。执行方式:**编译驱动**,每修一轮跑一次 `dotnet build`,直到 0 错误。

**Files:**
- Modify: `Scripts/Skills/ISkill.cs`
- Modify: `Scripts/Skills/SkillManager.cs`
- (按编译器输出可能追加:`Scripts/Skills/BaseSkill.cs` 等,只做对齐修补)

- [ ] **Step 1: 确认基线错误全集**

Run: `dotnet build 2>&1 | grep -E "error CS" | sort -u`
Expected: 列出全部错误(已知至少含 13 个,分布在 SkillManager.cs:231/243/322/328/334/340/346/352/358/370/376 等)。

- [ ] **Step 2: 补齐 ISkill.cs 事件数据结构字段**

`Scripts/Skills/ISkill.cs` 中 `SkillEventData` 增加:

```csharp
        /// <summary>技能Id(触发事件的技能)</summary>
        public string SkillId { get; set; }
```

`SkillEffectEventData`(已含 EffectId/EffectType 等)增加:

```csharp
        /// <summary>效果作用目标</summary>
        public ISkillTarget Target { get; set; }
```

说明:子类 `SkillInterruptEventData`/`SkillCooldownEventData` 通过继承自动获得 `SkillId`。

- [ ] **Step 3: 对齐 SkillManager 的两个调用**

`Scripts/Skills/SkillManager.cs`:

```csharp
            // 检查技能是否可以释放
            if (!skill.CanCastSkill())
```

(原 `CanCastSkill(skillId)` 改为无参;BaseSkill.CanCastSkill 无参,见 BaseSkill.cs:269。)

```csharp
                // TODO(技能线): BaseSkill.CastSkill 仅接受 ISkillTarget,暂以可选目标释放保持可编译
                bool success = await skill.CastSkill(target as ISkillTarget);
```

(原 `CastSkill(skillId, target, targetPosition)` 改为对齐 BaseSkill.CastSkill(ISkillTarget target = null),见 BaseSkill.cs:212。)

- [ ] **Step 4: 编译并收尾剩余错误**

Run: `dotnet build 2>&1 | grep -E "error CS" | sort -u`
Expected: 若还有输出,逐条读编译器信息做同类别对齐修补(如 BaseSkill 触发事件处若给 data 赋值不存在的成员、或 SkillSystem 调用签名不匹配),仅补字段/对齐调用,**不改行为**。循环直至:`Build succeeded`,0 错误。

- [ ] **Step 5: 回归确认(纯编译)**

Run: `dotnet build`
Expected: Build succeeded,0 错误。(本任务不运行场景。)

- [ ] **Step 6: Commit**

```bash
git add Scripts/Skills
git commit -m "fix: 修复既有 Skill 系编译错误(基线可编译,不改行为)"
```

---

### Task 1: 修正玩家数据资源与数值链路

修复 `Data/DefaultPlayer.tres` 失效属性名,`PlayerData` 增加 `ExtraStats`,`PlayerStatsManager` 迭代写入容器,为 JSON→StatContainer 打通基础。`Player.cs` 零改动。

**Files:**
- Modify: `Data/DefaultPlayer.tres`
- Modify: `Scripts/Characters/Player/PlayerData.cs`
- Modify: `Scripts/Characters/Player/PlayerStatsManager.cs`

- [ ] **Step 1: 修正 `Data/DefaultPlayer.tres` 的过期属性并给默认值**

将文件内容(保留首行 uid 与 ext_resource 部分)改为:

```
[gd_resource type="Resource" script_class="PlayerData" format=3 uid="uid://dijmkilriapu5"]

[ext_resource type="Script" uid="uid://bflxfeo357oyi" path="res://Scripts/Characters/Player/PlayerData.cs" id="1_3waei"]

[resource]
script = ExtResource("1_3waei")
Name = "默认角色"
MoveSpeed = 200.0
MaxHP = 100.0
CurrentHP = 100.0
metadata/_custom_type_script = "uid://bflxfeo357oyi"
```

改动说明:`CurrentHealth/MaxHealth` 是 `PlayerData` 中不存在的属性,此前被 Godot 静默忽略(导致血量 Stat 为默认 0,`IsDead` 误判);现改为代码真实依赖的 `MaxHP/CurrentHP`。

- [ ] **Step 2: `PlayerData.cs` 增加 `ExtraStats` 字典**

在 `Scripts/Characters/Player/PlayerData.cs` 中,保留现有 `Name`/`MoveSpeed`/`CurrentHP`/`MaxHP` 不变,在类内**只新增**下面这段属性(文件已有 `using System.Collections.Generic;`,无需新增 using):

```csharp
        /// <summary>扩展属性集合 StatDefId -> 基础值(来自 JSON Stats 的非核心属性)</summary>
        public Dictionary<string, float> ExtraStats { get; set; } = new();
```

- [ ] **Step 3: `PlayerStatsManager.InitStats` 末尾迭代 ExtraStats**

在 `Scripts/Characters/Player/PlayerStatsManager.cs` 的 `InitStats()` 方法内(`LoadBaseStatsFromPlayerData();` 与 `SetupStatListeners();` 两行之间)插入:

```csharp
                // 写入扩展属性(来自 JSON Stats 的非核心属性)
                if (_player.PlayerData?.ExtraStats is { Count: > 0 })
                {
                    foreach (var kv in _player.PlayerData.ExtraStats)
                    {
                        var def = StatDefDataLoader.Instance.GetStatDefById(kv.Key);
                        if (def == null)
                        {
                            Logger2.Warn($"PlayerStatsManager.InitStats: 未知属性 {kv.Key},已跳过");
                            continue;
                        }
                        _player.GetStatContainer().EnsureStat(def);
                        _player.GetStatContainer().SetBase(def, kv.Value);
                        Logger2.Debug($"PlayerStatsManager.InitStats: ExtraStat {kv.Key} = {kv.Value}");
                    }
                }
```

- [ ] **Step 4: 构建**

Run: `dotnet build`
Expected: Build succeeded,0 个错误。若报 `PlayerData` 无 `MaxHealth` 等错,说明 Step 2 误加了演示属性,删除之。

- [ ] **Step 5: 编辑器内验证现有流程**

在 Godot 编辑器运行 `Scenes/Lvl1.tscn`(或直接跑主场景到 Lvl1),确认:玩家可移动;日志出现 `PlayerStatsManager.InitStats: 从PlayerData加载配置 - Health:100/100`;玩家不会一进场景就进 Dead 状态。

- [ ] **Step 6: Commit**

```bash
git add Data/DefaultPlayer.tres Scripts/Characters/Player/PlayerData.cs Scripts/Characters/Player/PlayerStatsManager.cs
git commit -m "fix: 修正 PlayerData 默认资源并打通 ExtraStats 数值链路"
```

---

### Task 2: 整合玩家场景残留(更名/删除重复)

消除重复 uid 与残留文件:`DefaultPlayer.tscn`(与 Player1.tscn 同 uid)删除;`Player1.tscn` 更名 `Player.tscn`(保留 uid);删除空残留 `Player1.cs`、`Player1.tres`;更新 `Lvl1.tscn` 中对旧路径的引用。

**Files:**
- Rename: `Scenes/Characters/Players/Player1.tscn` → `Scenes/Characters/Players/Player.tscn`
- Delete: `Scenes/Characters/Players/DefaultPlayer.tscn`
- Delete: `Scenes/Characters/Players/Player1.cs`, `Scenes/Characters/Players/Player1.cs.uid`, `Scenes/Characters/Players/Player1.tres`
- Modify: `Scenes/Lvl1.tscn`(第 3 行 ext_resource 的 path)

- [ ] **Step 1: 确认引用面**

Run: `grep -rn "Player1.tscn\|DefaultPlayer.tscn" --include=*.tscn --include=*.cs --include=*.tres .`(忽略 .godot 输出)
Expected: 除 `.godot/` 缓存外,只有 `Scenes/Lvl1.tscn` 引用 `Player1.tscn`;`DefaultPlayer.tscn` 无场景引用。

- [ ] **Step 2: 更名与删除**

```bash
git mv Scenes/Characters/Players/Player1.tscn Scenes/Characters/Players/Player.tscn
git rm Scenes/Characters/Players/DefaultPlayer.tscn
git rm Scenes/Characters/Players/Player1.cs Scenes/Characters/Players/Player1.cs.uid Scenes/Characters/Players/Player1.tres
```

说明:`Player.tscn` 文件内保留原 uid `uid://cmbx00idf3g2c`;同 uid 的重复副本被删除后 uid 唯一。

- [ ] **Step 3: 更新 Lvl1.tscn 的引用路径**

`Scenes/Lvl1.tscn` 第 3 行把 `path="res://Scenes/Characters/Players/Player1.tscn"` 改为 `path="res://Scenes/Characters/Players/Player.tscn"`(uid 与 id 不变)。若 `grep -rn "Player1.tscn" --include=*.tscn .`(排除 .godot)还有其它命中,同样改成新路径或删除对应行。

- [ ] **Step 4: 编辑器重扫 + 验证**

在 Godot 编辑器打开项目,等待文件系统重扫完成。运行 `Scenes/Lvl1.tscn`:
Expected: 无 "duplicate uid" / "Cannot load" 报错;玩家照常出现并可移动。若仍有引用解析告警,重启一次编辑器(让 .godot 缓存重建 uid→path 映射)。

- [ ] **Step 5: Commit**

```bash
git add -A Scenes/Characters/Players Scenes/Lvl1.tscn
git commit -m "chore: 整合玩家场景(Player.tscn 更名,清理同 uid 副本与残留)"
```

---

### Task 3: JSON 解析工具、配置 POCO 与 WorkshopLoader

实现容错 JSON 管线:目录扫描(res:// + user://、players/enemies)、逐文件解析、坏文件跳过、数值/未知属性宽容校验、`Id` 覆盖合并。产出 `PlayerConfig`/`EnemyConfig` 与静态查询 API。

**Files:**
- Create: `Scripts/Customization/PlayerConfig.cs`
- Create: `Scripts/Customization/EnemyConfig.cs`
- Create: `Scripts/Customization/JsonConfigLoader.cs`
- Create: `Scripts/Customization/WorkshopLoader.cs`

- [ ] **Step 1: PlayerConfig**

```csharp
using System.Collections.Generic;

namespace Customization
{
    /// <summary>玩家配置(players/*.json 解析结果)</summary>
    public class PlayerConfig
    {
        /// <summary>唯一键(Id 覆盖/引用依据)</summary>
        public string Id { get; set; } = "";
        /// <summary>显示名</summary>
        public string Name { get; set; } = "";
        /// <summary>外观 SpriteFrames 资源路径(res://)</summary>
        public string SpriteFramesPath { get; set; } = "";
        /// <summary>外观占位色(如 #RRGGBBAA),与 SpriteFramesPath 二选一</summary>
        public string ColorHex { get; set; } = "";
        /// <summary>属性字典 StatDefId -> 基础值</summary>
        public Dictionary<string, float> Stats { get; set; } = new();
        /// <summary>技能 Id 列表(引用内置技能数据)</summary>
        public List<string> Abilities { get; set; } = new();
    }
}
```

- [ ] **Step 2: EnemyConfig**

```csharp
using System.Collections.Generic;

namespace Customization
{
    /// <summary>敌人配置(enemies/*.json 解析结果)</summary>
    public class EnemyConfig
    {
        /// <summary>唯一键</summary>
        public string Id { get; set; } = "";
        /// <summary>显示名</summary>
        public string Name { get; set; } = "";
        /// <summary>碰撞体半径(默认16)</summary>
        public float CollisionRadius { get; set; } = 16f;
        /// <summary>外观 SpriteFrames 资源路径(res://)</summary>
        public string SpriteFramesPath { get; set; } = "";
        /// <summary>外观占位色</summary>
        public string ColorHex { get; set; } = "";
        /// <summary>属性字典 StatDefId -> 基础值</summary>
        public Dictionary<string, float> Stats { get; set; } = new();
    }
}
```

- [ ] **Step 3: JsonConfigLoader(静态工具集)**

```csharp
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Customization
{
    /// <summary>
    /// 通用 JSON 解析工具:目录列举与容错取值。
    /// 所有方法无场景依赖,可 headless 运行。
    /// </summary>
    public static class JsonConfigLoader
    {
        /// <summary>列出目录下所有 .json 文件名(目录不存在返回空表)</summary>
        public static List<string> ListJsonFiles(string dirPath)
        {
            var files = new List<string>();
            using var dir = DirAccess.Open(dirPath);
            if (dir == null) return files;
            dir.ListDirBegin();
            for (var fileName = dir.GetNext(); fileName != ""; fileName = dir.GetNext())
            {
                if (!dir.CurrentIsDir() && fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    files.Add(fileName);
            }
            dir.ListDirEnd();
            files.Sort();
            return files;
        }

        /// <summary>读取文件全部文本;失败返回 null</summary>
        public static string ReadAllText(string path)
        {
            using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            if (file == null) return null;
            return file.GetAsText();
        }

        /// <summary>从 JsonElement 容错取 string(缺省/类型不符返回 false)</summary>
        public static bool TryGetString(JsonElement obj, string prop, out string value)
        {
            value = "";
            if (obj.ValueKind != JsonValueKind.Object) return false;
            if (!obj.TryGetProperty(prop, out var el)) return false;
            if (el.ValueKind != JsonValueKind.String) return false;
            value = el.GetString() ?? "";
            return true;
        }

        /// <summary>从 JsonElement 容错取 float(仅接受 number;非法返回 false)</summary>
        public static bool TryGetFloat(JsonElement obj, string prop, out float value)
        {
            value = 0f;
            if (obj.ValueKind != JsonValueKind.Object) return false;
            if (!obj.TryGetProperty(prop, out var el)) return false;
            if (el.ValueKind != JsonValueKind.Number) return false;
            try
            {
                value = el.GetSingle();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
```

注意:文件顶部需要 `using Godot;`(DirAccess/FileAccess),补上:

```csharp
using Godot;
```

- [ ] **Step 4: WorkshopLoader(解析 + 合并 + 查询)**

```csharp
using System;
using System.Collections.Generic;
using System.Text.Json;
using Logs;
using Numerical;

namespace Customization
{
    /// <summary>
    /// WorkshopLoader:内置/外部 JSON 玩家与敌人配置的加载与合并。
    /// 规则:先读 res://plugins/workshop/<type>,再读 user://plugins/workshop/<type>,
    /// 同名 Id 由外部覆盖内置;坏文件跳过并记日志。
    /// </summary>
    public static class WorkshopLoader
    {
        public const string BuiltinRoot = "res://plugins/workshop";
        public const string UserRoot = "user://plugins/workshop";
        private const string PlayerDir = "players";
        private const string EnemyDir = "enemies";
        private const string DefaultColor = "#CCCCCCFF";

        private static readonly Dictionary<string, PlayerConfig> _players = new();
        private static readonly Dictionary<string, EnemyConfig> _enemies = new();
        private static bool _loaded = false;

        /// <summary>加载统计(供测试/日志断言)</summary>
        public static string LastSummary { get; private set; } = "";

        /// <summary>解析全部目录(幂等,可重复调用刷新)</summary>
        public static void LoadAll()
        {
            _players.Clear();
            _enemies.Clear();
            int loaded = 0, skipped = 0;

            loaded += LoadPlayerDir($"{BuiltinRoot}/{PlayerDir}");
            loaded += LoadPlayerDir($"{UserRoot}/{PlayerDir}");
            loaded += LoadEnemyDir($"{BuiltinRoot}/{EnemyDir}");
            loaded += LoadEnemyDir($"{UserRoot}/{EnemyDir}");

            _loaded = true;
            LastSummary = $"players={_players.Count}, enemies={_enemies.Count}";
            Logger2.Info($"WorkshopLoader.LoadAll: done, {LastSummary}");
        }

        private static int LoadPlayerDir(string dir)
        {
            var files = JsonConfigLoader.ListJsonFiles(dir);
            foreach (var file in files)
            {
                var cfg = ParsePlayerFile($"{dir}/{file}");
                if (cfg == null) continue;
                if (string.IsNullOrEmpty(cfg.Id) || string.IsNullOrEmpty(cfg.Name))
                {
                    Logger2.Error($"WorkshopLoader: 跳过 {file}:Id/Name 缺失");
                    continue;
                }
                if (_players.ContainsKey(cfg.Id))
                    Logger2.Debug($"WorkshopLoader: 外部覆盖内置玩家 {cfg.Id}");
                _players[cfg.Id] = cfg;
            }
            return files.Count;
        }

        private static int LoadEnemyDir(string dir)
        {
            var files = JsonConfigLoader.ListJsonFiles(dir);
            foreach (var file in files)
            {
                var cfg = ParseEnemyFile($"{dir}/{file}");
                if (cfg == null) continue;
                if (string.IsNullOrEmpty(cfg.Id) || string.IsNullOrEmpty(cfg.Name))
                {
                    Logger2.Error($"WorkshopLoader: 跳过 {file}:Id/Name 缺失");
                    continue;
                }
                if (_enemies.ContainsKey(cfg.Id))
                    Logger2.Debug($"WorkshopLoader: 外部覆盖内置敌人 {cfg.Id}");
                _enemies[cfg.Id] = cfg;
            }
            return files.Count;
        }

        private static PlayerConfig ParsePlayerFile(string path)
        {
            var text = JsonConfigLoader.ReadAllText(path);
            if (text == null)
            {
                Logger2.Error($"WorkshopLoader: 无法读取 {path}");
                return null;
            }
            try
            {
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                var cfg = new PlayerConfig
                {
                    Id = GetString(root, "Id", ""),
                    Name = GetString(root, "Name", ""),
                    SpriteFramesPath = GetString(root, "SpriteFramesPath", ""),
                    ColorHex = GetString(root, "ColorHex", DefaultColor)
                };
                ParseStats(root, cfg.Stats);
                ParseAbilities(root, cfg.Abilities);
                return cfg;
            }
            catch (JsonException ex)
            {
                Logger2.Error($"WorkshopLoader: JSON 解析失败,跳过 {path} - {ex.Message}");
                return null;
            }
        }

        private static EnemyConfig ParseEnemyFile(string path)
        {
            var text = JsonConfigLoader.ReadAllText(path);
            if (text == null)
            {
                Logger2.Error($"WorkshopLoader: 无法读取 {path}");
                return null;
            }
            try
            {
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                var cfg = new EnemyConfig
                {
                    Id = GetString(root, "Id", ""),
                    Name = GetString(root, "Name", ""),
                    SpriteFramesPath = GetString(root, "SpriteFramesPath", ""),
                    ColorHex = GetString(root, "ColorHex", DefaultColor)
                };
                if (JsonConfigLoader.TryGetFloat(root, "CollisionRadius", out var radius) && radius > 0)
                    cfg.CollisionRadius = radius;
                ParseStats(root, cfg.Stats);
                return cfg;
            }
            catch (JsonException ex)
            {
                Logger2.Error($"WorkshopLoader: JSON 解析失败,跳过 {path} - {ex.Message}");
                return null;
            }
        }

        private static string GetString(JsonElement obj, string prop, string fallback)
        {
            return JsonConfigLoader.TryGetString(obj, prop, out var v) ? v : fallback;
        }

        /// <summary>解析 Stats 字典:未注册 StatDef/非数字值剔除并告警</summary>
        private static void ParseStats(JsonElement root, Dictionary<string, float> target)
        {
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Stats", out var stats)) return;
            if (stats.ValueKind != JsonValueKind.Object) return;
            foreach (var prop in stats.EnumerateObject())
            {
                var id = prop.Name;
                if (!StatDefDataLoader.Instance.ContainsStatDef(id))
                {
                    Logger2.Warn($"WorkshopLoader: 未注册属性 {id},已剔除");
                    continue;
                }
                if (prop.Value.ValueKind != JsonValueKind.Number)
                {
                    Logger2.Warn($"WorkshopLoader: 属性 {id} 值非数字,已剔除");
                    continue;
                }
                try
                {
                    target[id] = prop.Value.GetSingle();
                }
                catch (Exception)
                {
                    Logger2.Warn($"WorkshopLoader: 属性 {id} 数值非法,已剔除");
                }
            }
        }

        /// <summary>解析 Abilities 字符串数组(缺失容忍)</summary>
        private static void ParseAbilities(JsonElement root, List<string> target)
        {
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Abilities", out var arr)) return;
            if (arr.ValueKind != JsonValueKind.Array) return;
            foreach (var el in arr.EnumerateArray())
            {
                if (el.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(el.GetString()))
                    target.Add(el.GetString()!);
            }
        }

        /// <summary>获取玩家配置;未加载时自动 LoadAll;不存在返回 null</summary>
        public static PlayerConfig GetPlayer(string id)
        {
            if (!_loaded) LoadAll();
            return _players.TryGetValue(id, out var cfg) ? cfg : null;
        }

        /// <summary>获取敌人配置;未加载时自动 LoadAll;不存在返回 null</summary>
        public static EnemyConfig GetEnemy(string id)
        {
            if (!_loaded) LoadAll();
            return _enemies.TryGetValue(id, out var cfg) ? cfg : null;
        }

        /// <summary>全部玩家配置(解析后列表副本)</summary>
        public static List<PlayerConfig> AllPlayers()
        {
            if (!_loaded) LoadAll();
            return new List<PlayerConfig>(_players.Values);
        }

        /// <summary>全部敌人配置(解析后列表副本)</summary>
        public static List<EnemyConfig> AllEnemies()
        {
            if (!_loaded) LoadAll();
            return new List<EnemyConfig>(_enemies.Values);
        }
    }
}
```

- [ ] **Step 5: 构建**

Run: `dotnet build`
Expected: Build succeeded。若报缺 using(如 Godot、Numerical),按错误补 `using Godot;`/`using Numerical;` 到对应文件。

- [ ] **Step 6: Commit**

```bash
git add Scripts/Customization/PlayerConfig.cs Scripts/Customization/EnemyConfig.cs Scripts/Customization/JsonConfigLoader.cs Scripts/Customization/WorkshopLoader.cs
git commit -m "feat: WorkshopLoader 容错 JSON 解析与 Id 覆盖合并"
```

---

### Task 4: SkillRegistry(内置技能注册)与 Abilities 装配

新增静态技能注册表(显式路径,headless 可用,不依赖未运行的 `SkillDataLoader` 实例),供工厂校验 `Abilities` 并把命中的 `SkillData` 以子节点形式挂到实体(仅装配)。

**Files:**
- Create: `Scripts/Customization/SkillRegistry.cs`
- Create: `Scripts/Customization/SkillSlot.cs`

- [ ] **Step 1: SkillRegistry**

```csharp
using System.Collections.Generic;
using Godot;
using Logs;
using Skills;

namespace Customization
{
    /// <summary>
    /// SkillRegistry:内置技能数据的静态注册表。
    /// 通过显式 .tres 路径加载(SkillId 为键),headless 场景同样可用。
    /// 说明:现有 SkillDataLoader 依赖场景树实例与 res://Data/Skills 目录,本期不依赖它。
    /// </summary>
    public static class SkillRegistry
    {
        /// <summary>内置技能数据文件清单(后续新增技能 .tres 时在此追加)</summary>
        public static readonly string[] BuiltinSkillPaths =
        {
            "res://Scenes/SKills/FireBallSkill/FireBallSkillData.tres"
        };

        private static readonly Dictionary<string, SkillData> _cache = new();
        private static bool _initialized;

        private static void EnsureLoaded()
        {
            if (_initialized) return;
            _initialized = true;
            foreach (var path in BuiltinSkillPaths)
            {
                if (!ResourceLoader.Exists(path))
                {
                    Logger2.Warn($"SkillRegistry: 技能资源不存在 {path}");
                    continue;
                }
                var data = ResourceLoader.Load<SkillData>(path);
                if (data == null || string.IsNullOrEmpty(data.SkillId))
                {
                    Logger2.Warn($"SkillRegistry: 技能资源格式不正确 {path}");
                    continue;
                }
                _cache[data.SkillId] = data;
                Logger2.Debug($"SkillRegistry: 注册技能 {data.SkillId}");
            }
        }

        /// <summary>按技能 Id 查找内置技能数据;不存在返回 null(未知 id 由调用方告警)</summary>
        public static SkillData Get(string skillId)
        {
            EnsureLoaded();
            return _cache.TryGetValue(skillId, out var data) ? data : null;
        }

        /// <summary>判断技能 Id 是否存在</summary>
        public static bool Contains(string skillId)
        {
            EnsureLoaded();
            return _cache.ContainsKey(skillId);
        }

        /// <summary>已注册技能数量(供测试)</summary>
        public static int Count()
        {
            EnsureLoaded();
            return _cache.Count;
        }
    }
}
```

- [ ] **Step 2: SkillSlot(挂在实体上的技能装配占位节点)**

```csharp
using Godot;
using Skills;

namespace Customization
{
    /// <summary>
    /// SkillSlot:技能装配占位节点。
    /// 本阶段仅把 SkillData 以 Meta 形式挂在实体上(不释放技能);
    /// 后续"技能装配/战斗线"从 GetMeta 读取并驱动。
    /// </summary>
    public partial class SkillSlot : Node
    {
        /// <summary>装配的技能数据</summary>
        public SkillData Data { get; set; }
    }
}
```

- [ ] **Step 3: 装配助手(供 PlayerFactory 使用,敌人本期无 Abilities)**

在 `Scripts/Customization/SkillRegistry.cs` 中追加静态方法(把 SkillSlot 节点作为子节点加入目标实体):

```csharp
        /// <summary>把能力列表装配到实体:未知 id 剔除并告警,命中的生成 SkillSlot 子节点</summary>
        public static void AttachAbilities(Node target, IEnumerable<string> abilityIds)
        {
            if (target == null) return;
            int attached = 0;
            foreach (var id in abilityIds)
            {
                var data = Get(id);
                if (data == null)
                {
                    Logger2.Warn($"SkillRegistry: 未知技能 {id},已剔除");
                    continue;
                }
                var slot = new SkillSlot { Name = $"Skill_{id}", Data = data };
                target.AddChild(slot);
                attached++;
                Logger2.Info($"SkillRegistry: 装配技能 {id} 到 {target.Name}");
            }
            Logger2.Info($"SkillRegistry: {target.Name} 共装配 {attached} 个技能");
        }
```

(补 `using System.Collections.Generic;` 已存在;无需新 using。)

- [ ] **Step 4: 构建**

Run: `dotnet build`
Expected: Build succeeded。

- [ ] **Step 5: Commit**

```bash
git add Scripts/Customization/SkillRegistry.cs Scripts/Customization/SkillSlot.cs
git commit -m "feat: SkillRegistry 内置技能注册与 Abilities 装配挂载"
```

---

### Task 5: 外观解析与 PlayerFactory

`VisualApplier` 负责把 `SpriteFramesPath` 或占位色应用到实体的 `AnimatedSprite2D`;`PlayerFactory` 把 `PlayerConfig` 注入 `Player.tscn` 壳并返回实例。

**Files:**
- Create: `Scripts/Customization/VisualApplier.cs`
- Create: `Scripts/Customization/PlayerFactory.cs`

- [ ] **Step 1: VisualApplier**

```csharp
using System;
using Godot;
using Logs;

namespace Customization
{
    /// <summary>
    /// VisualApplier:把 SpriteFrames 路径或占位色应用到实体上的 AnimatedSprite2D。
    /// 调用时机:实体已进入场景树(节点与组件就绪)之后。
    /// </summary>
    public static class VisualApplier
    {
        private const string DefaultColor = "#CCCCCCFF";
        private const string FallbackAnimation = "idle";

        /// <summary>应用外观。spriteFramesPath 为空或加载失败时退回占位色(含纯黑判断)。</summary>
        public static void Apply(Node2D entity, string spriteFramesPath, string colorHex)
        {
            var sprite = entity.GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
            if (sprite == null)
            {
                Logger2.Warn($"VisualApplier: {entity.Name} 缺少 AnimatedSprite2D 子节点");
                return;
            }

            var frames = TryLoadFrames(spriteFramesPath);
            if (frames != null)
            {
                sprite.SpriteFrames = frames;
            }
            else
            {
                if (!string.IsNullOrEmpty(spriteFramesPath))
                    Logger2.Warn($"VisualApplier: 加载 SpriteFrames 失败 {spriteFramesPath},退回占位色");
                sprite.SpriteFrames = CreateColorFrames(colorHex);
            }

            // 优先播放 idle;没有 idle 就播第一个动画
            var framesNow = sprite.SpriteFrames;
            string anim = framesNow.HasAnimation(FallbackAnimation) ? FallbackAnimation : FirstAnimation(framesNow);
            if (!string.IsNullOrEmpty(anim))
                sprite.Play(anim);
        }

        private static SpriteFrames TryLoadFrames(string path)
        {
            if (string.IsNullOrEmpty(path) || !ResourceLoader.Exists(path)) return null;
            return ResourceLoader.Load<SpriteFrames>(path);
        }

        private static string FirstAnimation(SpriteFrames frames)
        {
            var names = frames.GetAnimationNames();
            return names.Length > 0 ? names[0] : "";
        }

        /// <summary>生成单帧占位色 SpriteFrames(动画名 idle)</summary>
        public static SpriteFrames CreateColorFrames(string colorHex)
        {
            var color = ColorFromHex(colorHex);
            var image = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
            image.Fill(color);
            var texture = ImageTexture.CreateFromImage(image);

            var frames = new SpriteFrames();
            frames.AddAnimation("idle");
            frames.SetAnimationLoop("idle", true);
            frames.AddFrame("idle", texture);
            frames.SetAnimationSpeed("idle", 5f);
            return frames;
        }

        private static Color ColorFromHex(string hex)
        {
            if (!string.IsNullOrEmpty(hex) && Color.HtmlIsValid(hex))
                return Color.FromHtml(hex);
            return Color.FromHtml(DefaultColor);
        }
    }
}
```

- [ ] **Step 2: PlayerFactory**

```csharp
using System.Collections.Generic;
using Godot;
using Logs;
using Numerical;
using Characters;

namespace Customization
{
    /// <summary>
    /// PlayerFactory:按 PlayerConfig 生成玩家实例(壳 = Player.tscn)。
    /// 流程:构造 PlayerData(核心值 + ExtraStats)→ 赋给壳 → 返回(调用方 AddChild,
    /// 入树后经 Ready 钩子应用外观并装配技能)。
    /// </summary>
    public static class PlayerFactory
    {
        private const string ShellScenePath = "res://Scenes/Characters/Players/Player.tscn";

        /// <summary>从配置生成玩家节点(尚未入树,由调用方 AddChild)</summary>
        public static Player CreatePlayer(PlayerConfig cfg)
        {
            var scene = ResourceLoader.Load<PackedScene>(ShellScenePath);
            var player = scene?.Instantiate<Player>();
            if (player == null)
            {
                Logger2.Error($"PlayerFactory: 无法加载玩家壳 {ShellScenePath}");
                return null;
            }

            player.PlayerData = BuildPlayerData(cfg);
            player.Name = cfg.Id;

            // 入树(_Ready 完成)后应用外观并装配技能
            player.Ready += () =>
            {
                VisualApplier.Apply(player, cfg.SpriteFramesPath, cfg.ColorHex);
                SkillRegistry.AttachAbilities(player, cfg.Abilities);
            };
            return player;
        }

        /// <summary>把 Config.Stats 映射为 PlayerData:max_health/move_speed 为核心值,其余进 ExtraStats</summary>
        private static PlayerData BuildPlayerData(PlayerConfig cfg)
        {
            var data = new PlayerData
            {
                Name = cfg.Name
            };

            float maxHealth = PickStat(cfg.Stats, StatDefDataLoader.MaxHealth, 100f);
            data.MaxHP = maxHealth;
            data.CurrentHP = maxHealth;
            data.MoveSpeed = PickStat(cfg.Stats, StatDefDataLoader.MoveSpeed, 200f);

            // 其余属性进 ExtraStats,由 PlayerStatsManager.InitStats 写入容器
            foreach (var kv in cfg.Stats)
            {
                if (kv.Key == StatDefDataLoader.MaxHealth || kv.Key == StatDefDataLoader.MoveSpeed)
                    continue;
                data.ExtraStats[kv.Key] = kv.Value;
            }
            return data;
        }

        private static float PickStat(Dictionary<string, float> stats, string defId, float fallback)
        {
            return stats.TryGetValue(defId, out var v) ? v : fallback;
        }
    }
}
```

若编译报 `Player` 无 `Ready` 事件(个别 Godot 小版本),改用 Connect 订阅并保持相同语义:

```csharp
            player.Connect(Node.SignalName.Ready, Callable.From(() =>
            {
                VisualApplier.Apply(player, cfg.SpriteFramesPath, cfg.ColorHex);
                SkillRegistry.AttachAbilities(player, cfg.Abilities);
            }));
```

- [ ] **Step 3: 构建**

Run: `dotnet build`
Expected: Build succeeded。报 `Characters` 命名空间冲突时,用完全限定名 `Characters.Player` / `Characters.PlayerData`。

- [ ] **Step 4: Commit**

```bash
git add Scripts/Customization/VisualApplier.cs Scripts/Customization/PlayerFactory.cs
git commit -m "feat: PlayerFactory 注入 Config 到玩家壳 + 外观/技能装配"
```

---

### Task 6: EnemyEntity 与 EnemyFactory

新增最小敌人实体(复用 CharacterEntity 组件栈),生成敌人壳 `Enemy.tscn`,工厂注入 `EnemyConfig`(属性/碰撞半径/外观)。本阶段敌人只呈现 Idle,状态机/AI 属敌人线。

**Files:**
- Create: `Scripts/Characters/Enemies/EnemyEntity.cs`
- Create: `Scripts/Characters/Enemies/EnemyEntity.cs.uid`(内容留空即可,编辑器会自动补)
- Create: `Scenes/Characters/Enemies/Enemy.tscn`
- Create: `Scripts/Customization/EnemyFactory.cs`

- [ ] **Step 1: EnemyEntity**

```csharp
using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Numerical;
using Components;

namespace Entities
{
    /// <summary>
    /// EnemyEntity:最小敌人实体。
    /// 复用 CharacterEntity 组件系统(移动/动画)+ Stat 容器;
    /// 由 EnemyFactory 在入树前注入 StatBases/外观/碰撞半径。
    /// 敌人 AI/状态机归后续"敌人线"。
    /// </summary>
    public partial class EnemyEntity : CharacterEntity, IStatOwner
    {
        // ---- 由工厂在 AddChild 之前注入 ----

        /// <summary>属性基础值 StatDefId -> value(JSON Stats 原样)</summary>
        public Dictionary<string, float> StatBases { get; set; } = new();

        /// <summary>碰撞体半径</summary>
        public float CollisionRadius { get; set; } = 16f;

        /// <summary>外观 SpriteFrames 路径(空则用 ColorHex)</summary>
        public string SpriteFramesPath { get; set; } = "";

        /// <summary>外观占位色</summary>
        public string ColorHex { get; set; } = "";

        // ---- 运行时组件/容器 ----

        private StatContainer _statContainer;
        private MovementComponent2D _movementComponent;

        /// <summary>属性容器访问器(IStatOwner)</summary>
        public StatContainer GetStatContainer() => _statContainer;

        /// <summary>在 _Ready 中调用、组件初始化前:装配组件</summary>
        protected override void OnSetup()
        {
            base.OnSetup();

            _movementComponent = AddComponent<MovementComponent2D>();
            _movementComponent.Speed = 120f;

            var anim = AddComponent<AnimationComponent2D>();
            anim.SystemType = AnimationSystemType.AnimatedSprite;
            anim.AnimatedSpritePath = "AnimatedSprite2D";
        }

        public override void _Ready()
        {
            // 基类 _Ready:OnSetup + 组件初始化/启动
            base._Ready();

            InitStats();
            ApplyAppearance();
            ApplyCollision();
        }

        /// <summary>根据 StatBases 建立 StatContainer(未知属性跳过)</summary>
        private void InitStats()
        {
            _statContainer = new StatContainer { Owner = this };

            // max_health 存在时补 current_health(满血开局)
            if (StatBases.TryGetValue(StatDefDataLoader.MaxHealth, out var maxHealth))
            {
                var maxDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxHealth);
                if (maxDef != null) _statContainer.SetBase(maxDef, maxHealth);
                var curDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
                if (curDef != null) _statContainer.SetBase(curDef, maxHealth);
            }

            foreach (var kv in StatBases)
            {
                var def = StatDefDataLoader.Instance.GetStatDefById(kv.Key);
                if (def == null)
                {
                    Logger2.Warn($"EnemyEntity: 未知属性 {kv.Key},已跳过");
                    continue;
                }
                _statContainer.EnsureStat(def);
                _statContainer.SetBase(def, kv.Value);
                Logger2.Debug($"EnemyEntity.InitStats: {kv.Key} = {kv.Value}");
            }

            // 速度与移动组件联动
            var speedDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MoveSpeed);
            if (speedDef != null)
                _movementComponent.Speed = _statContainer.Get(speedDef);
        }

        /// <summary>应用外观(SpriteFrames 或占位色),优先播放 idle</summary>
        private void ApplyAppearance()
        {
            var sprite = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
            if (sprite == null) return;

            var frames = TryLoadFrames(SpriteFramesPath);
            if (frames == null)
            {
                if (!string.IsNullOrEmpty(SpriteFramesPath))
                    Logger2.Warn($"EnemyEntity: 加载 SpriteFrames 失败 {SpriteFramesPath},退回占位色");
                frames = Customization.VisualApplier.CreateColorFrames(ColorHex);
            }
            sprite.SpriteFrames = frames;

            string anim = frames.HasAnimation("idle") ? "idle" : FirstAnimation(frames);
            if (!string.IsNullOrEmpty(anim)) sprite.Play(anim);
        }

        private static SpriteFrames TryLoadFrames(string path)
        {
            if (string.IsNullOrEmpty(path) || !ResourceLoader.Exists(path)) return null;
            return ResourceLoader.Load<SpriteFrames>(path);
        }

        private static string FirstAnimation(SpriteFrames frames)
        {
            var names = frames.GetAnimationNames();
            return names.Length > 0 ? names[0] : "";
        }

        /// <summary>应用碰撞半径(CollisionShape2D 子节点为 CircleShape2D)</summary>
        private void ApplyCollision()
        {
            var shapeNode = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
            if (shapeNode?.Shape is CircleShape2D circle)
                circle.Radius = CollisionRadius;
        }
    }
}
```

`EnemyEntity.cs.uid` 先创建为空文件(编辑器打开时会自动生成合法 uid 内容)。

- [ ] **Step 2: Enemy.tscn(壳场景)**

```
[gd_scene format=3]

[ext_resource type="Script" path="res://Scripts/Characters/Enemies/EnemyEntity.cs" id="1_e5n7g"]

[sub_resource type="PlaceholderTexture2D" id="PlaceholderTexture2D_hp7j2"]
size = Vector2(32, 32)

[sub_resource type="SpriteFrames" id="SpriteFrames_j8k4m"]
animations = [{
"frames": [{
"duration": 1.0,
"texture": SubResource("PlaceholderTexture2D_hp7j2")
}],
"loop": true,
"name": &"idle",
"speed": 5.0
}]

[sub_resource type="CircleShape2D" id="CircleShape2D_f2n1q"]
radius = 16.0

[node name="Enemy" type="CharacterBody2D"]
collision_layer = 4
script = ExtResource("1_e5n7g")

[node name="AnimatedSprite2D" type="AnimatedSprite2D" parent="."]
sprite_frames = SubResource("SpriteFrames_j8k4m")

[node name="CollisionShape2D" type="CollisionShape2D" parent="."]
shape = SubResource("CircleShape2D_f2n1q")
```

说明:场景省略 uid 属性,由编辑器首次打开时自动生成并补写;EnemyEntity 在 `_Ready` 中会用真实帧替换占位 SpriteFrames。

- [ ] **Step 3: EnemyFactory**

```csharp
using Godot;
using Logs;
using Entities;

namespace Customization
{
    /// <summary>
    /// EnemyFactory:按 EnemyConfig 生成敌人实例(壳 = Enemy.tscn)。
    /// 注入 StatBases/碰撞半径/外观后返回,由调用方 AddChild。
    /// </summary>
    public static class EnemyFactory
    {
        private const string ShellScenePath = "res://Scenes/Characters/Enemies/Enemy.tscn";

        /// <summary>从配置生成敌人节点(尚未入树,由调用方 AddChild)</summary>
        public static EnemyEntity CreateEnemy(EnemyConfig cfg)
        {
            var scene = ResourceLoader.Load<PackedScene>(ShellScenePath);
            var enemy = scene?.Instantiate<EnemyEntity>();
            if (enemy == null)
            {
                Logger2.Error($"EnemyFactory: 无法加载敌人壳 {ShellScenePath}");
                return null;
            }

            enemy.Name = cfg.Id;
            enemy.StatBases = cfg.Stats;
            enemy.CollisionRadius = cfg.CollisionRadius;
            enemy.SpriteFramesPath = cfg.SpriteFramesPath;
            enemy.ColorHex = cfg.ColorHex;
            return enemy;
        }
    }
}
```

- [ ] **Step 4: 构建**

Run: `dotnet build`
Expected: Build succeeded。

- [ ] **Step 5: 编辑器重扫一次(生成 .uid 与补写场景 uid)**

在 Godot 编辑器打开项目让资源系统扫描新增文件,随后确认 `Scenes/Characters/Enemies/` 下 EnemyEntity.cs.uid 与 Enemy.tscn 均已被编辑器写入 uid(无报错即可)。

- [ ] **Step 6: Commit**

```bash
git add Scripts/Characters/Enemies Scenes/Characters/Enemies Scripts/Customization/EnemyFactory.cs
git commit -m "feat: EnemyEntity + Enemy.tscn 壳 + EnemyFactory 注入"
```

---

### Task 7: 内置示例 JSON 与 workshop README 更新

把示例配置对齐新 schema(`Stats` 字典),新增敌人示例,更新 README(Id 覆盖规则、目录、Stats/StatDef 规范)。

**Files:**
- Modify: `plugins/workshop/example_firewizard.json`
- Modify: `plugins/workshop/example_lightning.json`
- Create: `plugins/workshop/enemies/example_karasu_tengu.json`
- Modify: `plugins/workshop/README.md`

- [ ] **Step 1: 玩家示例 fire_wizard(引用现成 SpriteFrames,含攻击/防御/元素属性)**

写 `plugins/workshop/example_firewizard.json`:

```json
{
  "Id": "fire_wizard",
  "Name": "火焰法师",
  "SpriteFramesPath": "res://UI/DefaultPlayer2SpriteFrames.tres",
  "Stats": {
    "max_health": 120,
    "move_speed": 220,
    "magical_damage": 15,
    "armor": 5,
    "critical_chance": 0.05
  },
  "Abilities": ["FireBallSkill"]
}
```

- [ ] **Step 2: 玩家示例 lightning_mage(占位色,演示 ColorHex 分支)**

写 `plugins/workshop/example_lightning.json`:

```json
{
  "Id": "lightning_mage",
  "Name": "雷电法师",
  "ColorHex": "#A88BFFFF",
  "Stats": {
    "max_health": 90,
    "move_speed": 240,
    "lightning_damage": 12,
    "critical_chance": 0.08
  },
  "Abilities": []
}
```

- [ ] **Step 3: 敌人示例 karasu_tengu**

写 `plugins/workshop/enemies/example_karasu_tengu.json`:

```json
{
  "Id": "karasu_tengu",
  "Name": "鸦天狗",
  "CollisionRadius": 24,
  "ColorHex": "#556B2FFF",
  "Stats": {
    "max_health": 80,
    "move_speed": 150,
    "physical_damage": 8,
    "armor": 2
  }
}
```

- [ ] **Step 4: 更新 plugins/workshop/README.md**

整体替换为:

```markdown
# 创意工坊配置目录(res://plugins/workshop)

此目录存放玩家与敌人的内置 JSON 配置(第三方可通过 `user://plugins/workshop` 同名 `Id` 覆盖)。

## 目录与加载

- `players/*.json` — 玩家配置
- `enemies/*.json` — 敌人配置

加载顺序:先 `res://plugins/workshop/<type>`,再 `user://plugins/workshop/<type>`;同名 `Id` 由外部(user://)覆盖内置。坏文件跳过并记日志,不影响其它文件。

## 通用字段

- `Id`(string,必填)— 唯一键,覆盖与引用依据,建议 snake_case。
- `Name`(string,必填)— 显示名,可重复。
- `SpriteFramesPath` / `ColorHex` — 外观二选一(引用现成 SpriteFrames 资源或色块占位)。

## Stats(数值)

`Stats` 是 `{StatDefId: 数值}` 字典,key 必须是已注册 StatDef(见 `Scripts/Numerical/StatDefDataLoader.cs`,内含 max_health/move_speed/physical_damage/magical_damage/armor/magic_resistance/元素伤害与抗性/暴击等约 40 项)。新数值属性 = 在 StatDefDataLoader 登记一行 + 在此加一行。未知 key 会被剔除并告警。

## 玩家专属

- `Abilities`(string[],可选)— 技能 Id 列表,引用内置技能数据(如 `FireBallSkill`)。未知技能 id 被剔除并告警。

## 敌人专属

- `CollisionRadius`(number,可选,默认 16)— 碰撞体半径。

## 示例

见 `example_firewizard.json`、`example_lightning.json`、`enemies/example_karasu_tengu.json`。
```

- [ ] **Step 5: Commit**

```bash
git add plugins/workshop/example_firewizard.json plugins/workshop/example_lightning.json plugins/workshop/enemies/example_karasu_tengu.json plugins/workshop/README.md
git commit -m "docs: workshop 示例 JSON 对齐 Stats schema,更新 README 规则"
```

---

### Task 8: 控制台自检场景 ConfigLoaderTest

无交互自检:写入临时 fixture(user://)验证 坏文件跳过 / 未注册属性剔除 / 未知技能剔除 / 外部覆盖内置;打印 PASS/FAIL 后自动退出。

**Files:**
- Create: `Scripts/Test/ConfigLoaderTest.cs`
- Create: `Scenes/ConfigLoaderTest.tscn`

- [ ] **Step 1: 测试脚本**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Logs;
using Customization;
using Numerical;

namespace Test
{
    /// <summary>
    /// ConfigLoaderTest:WorkshopLoader 控制台自检。
    /// 运行方式:编辑器运行本场景(F6)或 `godot --headless res://Scenes/ConfigLoaderTest.tscn --quit-after 120`。
    /// 全部断言通过打印 PASS 并退出;任一失败打印 FAIL。
    /// </summary>
    public partial class ConfigLoaderTest : Node2D
    {
        private bool _failed = false;

        public override void _Ready()
        {
            SetupFixture();
            WorkshopLoader.LoadAll();

            Check("内置玩家 >= 2", WorkshopLoader.AllPlayers().Count >= 2);
            Check("内置敌人 >= 1", WorkshopLoader.AllEnemies().Count >= 1);
            Check("覆盖玩家存在(fire_wizard)", WorkshopLoader.GetPlayer("fire_wizard") != null);

            // 外部覆盖内置:fire_wizard 的 max_health 应为覆盖值 999
            var overwritten = WorkshopLoader.GetPlayer("fire_wizard");
            Check("外部覆盖内置玩家生效", overwritten != null && overwritten.Stats.TryGetValue("max_health", out var hp) && Math.Abs(hp - 999f) < 0.001f);

            // 未注册属性被剔除:bad_stat 玩家 Stats 不含 unknown_key
            var badStat = WorkshopLoader.GetPlayer("bad_stat");
            Check("未知属性被剔除", badStat != null && !badStat.Stats.ContainsKey("unknown_key"));

            // 坏文件(缺 Name)被跳过:loader 中不应出现 bad_no_name
            Check("坏文件被跳过", WorkshopLoader.GetPlayer("bad_no_name") == null);

            // 技能注册表可用 + 未知技能剔除逻辑在装配层:先验证注册表命中内置技能
            Check("技能注册表含 FireBallSkill", SkillRegistry.Contains("FireBallSkill"));

            Logger2.Info($"ConfigLoaderTest: Summary = {WorkshopLoader.LastSummary}");
            Logger2.Info(_failed ? "ConfigLoaderTest: FAIL" : "ConfigLoaderTest: PASS");
            GetTree().Quit();
        }

        /// <summary>写入 user:// fixture,模拟第三方目录与坏文件</summary>
        private void SetupFixture()
        {
            var root = $"{WorkshopLoader.UserRoot}/players";
            Directory.CreateDirectory(ProjectSettings.GlobalizePath($"{root}/"));
            WriteFixture(root, "override_fire_wizard.json",
                "{\"Id\":\"fire_wizard\",\"Name\":\"覆盖火法\",\"Stats\":{\"max_health\":999}}");
            WriteFixture(root, "bad_no_name.json",
                "{\"Id\":\"bad_no_name\"}");
            WriteFixture(root, "bad_stat.json",
                "{\"Id\":\"bad_stat\",\"Name\":\"坏属性\",\"Stats\":{\"unknown_key\":5,\"max_health\":50}}");
            WriteFixture(root, "bad_syntax.json",
                "{ not valid json ");
        }

        private static void WriteFixture(string dir, string fileName, string content)
        {
            var full = $"{dir}/{fileName}";
            using var f = FileAccess.Open(full, FileAccess.ModeFlags.Write);
            if (f != null) f.StoreString(content);
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"ConfigLoaderTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }
    }
}
```

注意:文件里 `SetupFixture` 用了 `Directory.CreateDirectory` + `ProjectSettings.GlobalizePath`,确保对 `user://` 可写目录有效。若编译报缺 `using System.IO`,顶部保留 `using System.IO;`(已含)。

- [ ] **Step 2: 测试场景**

```
[gd_scene format=3]

[ext_resource type="Script" path="res://Scripts/Test/ConfigLoaderTest.cs" id="1_e9k2a"]

[node name="ConfigLoaderTest" type="Node2D"]
script = ExtResource("1_e9k2a")
```

- [ ] **Step 3: 运行并观察输出**

Run(命令行):`dotnet build` 后 `godot --headless --path . res://Scenes/ConfigLoaderTest.tscn --quit-after 240`
Expected(控制台尾部):
```
ConfigLoaderTest: [PASS] ...
...
ConfigLoaderTest: Summary = players=..., enemies=1
ConfigLoaderTest: PASS
```
若输出 FAIL,按失败项定位:覆盖不生效看 `user://` 是否真的先于读取创建(测试脚本在 `LoadAll` 前写文件,顺序正确);坏文件未跳过检查 JSON 语法;未知属性剔除看 key 是否被 `StatDefDataLoader.ContainsStatDef` 误杀(注册表应含所有标准 id)。
编辑器兜底:运行场景后查看输出面板同样断言。

- [ ] **Step 4: Commit**

```bash
git add Scripts/Test/ConfigLoaderTest.cs Scenes/ConfigLoaderTest.tscn
git commit -m "test: WorkshopLoader/SkillRegistry 控制台自检场景"
```

---

### Task 9: 可视化 Demo(CharacterFactoryDemo)

读取全部内置玩家/敌人,用两工厂生成实例铺在屏幕上;日志打印每个实例的核心与扩展属性;第一个玩家可 WASD 控制。

**Files:**
- Create: `Scripts/Customization/CharacterFactoryDemo.cs`
- Create: `Scenes/CharacterFactoryDemo.tscn`

- [ ] **Step 1: Demo 脚本**

```csharp
using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Numerical;
using Characters;

namespace Customization
{
    /// <summary>
    /// CharacterFactoryDemo:数据与实体底座的可视化验收。
    /// 生成全部内置玩家(第一排,可 WASD 控制第一个)与敌人(第二排),
    /// 并打印每个实例的属性基础值,验证 Stats 写入 StatContainer。
    /// </summary>
    public partial class CharacterFactoryDemo : Node2D
    {
        private Player _controllablePlayer;

        public override void _Ready()
        {
            WorkshopLoader.LoadAll();
            SpawnPlayers();
            SpawnEnemies();
            Logger2.Info("CharacterFactoryDemo: 就绪,可用 WASD 控制第一位玩家");
        }

        private void SpawnPlayers()
        {
            float x = -500f;
            foreach (var cfg in WorkshopLoader.AllPlayers())
            {
                var player = PlayerFactory.CreatePlayer(cfg);
                if (player == null) continue;
                AddChild(player);
                player.Position = new Vector2(x, 200f);
                if (_controllablePlayer == null) _controllablePlayer = player;
                x += 260f;
                LogStats(player.GetStatContainer(), player.Name);
            }
        }

        private void SpawnEnemies()
        {
            float x = -500f;
            foreach (var cfg in WorkshopLoader.AllEnemies())
            {
                var enemy = EnemyFactory.CreateEnemy(cfg);
                if (enemy == null) continue;
                AddChild(enemy);
                enemy.Position = new Vector2(x, 500f);
                x += 260f;
                LogStats(enemy.GetStatContainer(), enemy.Name);
            }
        }

        /// <summary>打印核心与扩展属性基础值(演示 Stats 写入生效)</summary>
        private void LogStats(StatContainer container, string label)
        {
            if (container == null) return;
            float hp = 0f, speed = 0f, atk = 0f, armor = 0f;
            hp = TryGet(container, StatDefDataLoader.MaxHealth);
            speed = TryGet(container, StatDefDataLoader.MoveSpeed);
            atk = TryGet(container, StatDefDataLoader.PhysicalDamage);
            armor = TryGet(container, StatDefDataLoader.Armor);
            Logger2.Info($"CharacterFactoryDemo: [{label}] max_health={hp}, move_speed={speed}, physical_damage={atk}, armor={armor}");
        }

        private static float TryGet(StatContainer container, string defId)
        {
            var def = StatDefDataLoader.Instance.GetStatDefById(defId);
            return def == null ? 0f : container.Get(def);
        }
    }
}
```

注意:物理攻击 `physical_damage` 可能未在示例玩家 Stats 中提供,此时容器 `Get` 返回注册表默认值 0,不影响断言意图(演示读取路径)。若希望日志更有区分度,可在示例 JSON 里给玩家补 `physical_damage`。

- [ ] **Step 2: Demo 场景**

```
[gd_scene format=3]

[ext_resource type="Script" path="res://Scripts/Customization/CharacterFactoryDemo.cs" id="1_d8k2n"]

[node name="CharacterFactoryDemo" type="Node2D"]
script = ExtResource("1_d8k2n")
```

- [ ] **Step 3: 编辑器运行验证**

在 Godot 编辑器运行 `Scenes/CharacterFactoryDemo.tscn`(F6):
Expected:
- 画面两排:玩家一排、敌人一排,占位色或 SpriteFrames 生效,无红色报错。
- 输出面板出现 `WorkshopLoader.LoadAll: done, players=2, enemies=1` 与每个实例的 `CharacterFactoryDemo: [xxx] ...` 日志。
- 用 WASD 能控制第一位玩家移动并播放 walk 动画。

- [ ] **Step 4: 全量回归**

```bash
dotnet build
git status --short   # 只应看到本计划涉及文件与既有的 Test.csproj/project.godot/Test.csproj.old 无关改动
```
并确认主流程可运行:编辑器跑一次主场景 → 开始游戏进 Lvl1,玩家正常(血量 100、可移动、不误判死亡)。

- [ ] **Step 5: Commit**

```bash
git add Scripts/Customization/CharacterFactoryDemo.cs Scenes/CharacterFactoryDemo.tscn
git commit -m "feat: CharacterFactoryDemo 可视化验收场景"
```

---

## 收尾核对(对照 spec)

- §2 做成 1-5:Task 3/4/5/6/7/8/9 覆盖内置+user://、坏文件跳过、玩家与最小敌人产出、Abilities 装配、Stats+StatDef 规范、Demo。
- §3 schema 字段与校验:Task 3 解析器 + Task 7 示例 + Task 8 断言覆盖(未注册属性/坏文件/外部覆盖);外观与未知技能剔除在 Task 5/6/8。
- §4 运行时架构与注入流程:Task 1(PlayerData/PlayerStatsManager 链路)、Task 5(PlayerFactory)、Task 6(EnemyEntity/Factory);SkillRegistry 替代原"改 SkillDataLoader"方案,原因已记录在 Task 4 Step 1 注释。
- §4/§5 实体壳与清理:Task 2(Player.tscn 更名/删 DefaultPlayer.tscn/Player1.cs/Player1.tres)与 Task 6(Enemy.tscn);`Data/DefaultPlayer.tres` 修正保留在 Task 1。
- §6/§7/§8 Demo、错误处理、测试:Task 8(自检)+ Task 9(Demo)。§3"敌人本期只 Idle"在 Task 6 落实(敌人 AI/状态机留待敌人线,已记录)。
- 敌人本期无 Abilities/Behavior 字段:Task 3/6 未定义该类字段,符合 spec。
