using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;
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

        private static readonly Dictionary<string, PlayerConfig> _players = new();
        private static readonly Dictionary<string, EnemyConfig> _enemies = new();
        private static bool _loaded = false;

        /// <summary>加载统计(供测试/日志断言)</summary>
        public static string LastSummary { get; private set; } = "";

        /// <summary>解析全部目录(幂等,可重复调用刷新);userRoot 为外部读取根,空值只读内置目录。</summary>
        public static void LoadAll(string userRoot)
        {
            _players.Clear();
            _enemies.Clear();

            bool hasUserRoot = !string.IsNullOrEmpty(userRoot);
            var (playerBuiltin, playerSkipped1) = LoadPlayerDir($"{BuiltinRoot}/{PlayerDir}", isUser: false);
            var (playerUser, playerSkipped2) = hasUserRoot ? LoadPlayerDir($"{userRoot}/{PlayerDir}", isUser: true) : (0, 0);
            var (enemyBuiltin, enemySkipped1) = LoadEnemyDir($"{BuiltinRoot}/{EnemyDir}", isUser: false);
            var (enemyUser, enemySkipped2) = hasUserRoot ? LoadEnemyDir($"{userRoot}/{EnemyDir}", isUser: true) : (0, 0);

            _loaded = true;
            var skipped = playerSkipped1 + playerSkipped2 + enemySkipped1 + enemySkipped2;
            LastSummary = $"players={_players.Count} (builtin {playerBuiltin}, user {playerUser}), " +
                          $"enemies={_enemies.Count} (builtin {enemyBuiltin}, user {enemyUser}), skipped={skipped}";
            Logger2.Info($"WorkshopLoader.LoadAll: done, {LastSummary}");
        }

        /// <summary>解析全部目录(外部根为默认 UserRoot)</summary>
        public static void LoadAll()
        {
            LoadAll(UserRoot);
        }

        /// <summary>加载单个玩家目录;isUser 为 true 时允许覆盖内置配置。</summary>
        private static (int loaded, int skipped) LoadPlayerDir(string dir, bool isUser)
        {
            if (!DirAccess.DirExistsAbsolute(dir))
            {
                Logger2.Debug($"WorkshopLoader: directory not found {dir}");
                return (0, 0);
            }

            int loaded = 0, skipped = 0;
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in JsonConfigLoader.ListJsonFiles(dir))
            {
                var cfg = ParsePlayerFile($"{dir}/{file}");
                if (cfg == null)
                {
                    skipped++;
                    continue;
                }
                if (string.IsNullOrEmpty(cfg.Id) || string.IsNullOrEmpty(cfg.Name))
                {
                    Logger2.Error($"WorkshopLoader: skipped {file}: missing Id/Name");
                    skipped++;
                    continue;
                }
                if (!seenIds.Add(cfg.Id))
                {
                    Logger2.Error($"WorkshopLoader: duplicate player id {cfg.Id} in {dir}, skipped");
                    skipped++;
                    continue;
                }
                if (isUser && _players.ContainsKey(cfg.Id))
                    Logger2.Debug($"WorkshopLoader: user config overrides builtin player {cfg.Id}");
                if (string.IsNullOrEmpty(cfg.SpriteFramesPath) && string.IsNullOrEmpty(cfg.ColorHex))
                    Logger2.Warn($"WorkshopLoader: {file} has no appearance, using default placeholder color");
                _players[cfg.Id] = cfg;
                loaded++;
            }
            return (loaded, skipped);
        }

        /// <summary>加载单个敌人目录;isUser 为 true 时允许覆盖内置配置。</summary>
        private static (int loaded, int skipped) LoadEnemyDir(string dir, bool isUser)
        {
            if (!DirAccess.DirExistsAbsolute(dir))
            {
                Logger2.Debug($"WorkshopLoader: directory not found {dir}");
                return (0, 0);
            }

            int loaded = 0, skipped = 0;
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in JsonConfigLoader.ListJsonFiles(dir))
            {
                var cfg = ParseEnemyFile($"{dir}/{file}");
                if (cfg == null)
                {
                    skipped++;
                    continue;
                }
                if (string.IsNullOrEmpty(cfg.Id) || string.IsNullOrEmpty(cfg.Name))
                {
                    Logger2.Error($"WorkshopLoader: skipped {file}: missing Id/Name");
                    skipped++;
                    continue;
                }
                if (!seenIds.Add(cfg.Id))
                {
                    Logger2.Error($"WorkshopLoader: duplicate enemy id {cfg.Id} in {dir}, skipped");
                    skipped++;
                    continue;
                }
                if (isUser && _enemies.ContainsKey(cfg.Id))
                    Logger2.Debug($"WorkshopLoader: user config overrides builtin enemy {cfg.Id}");
                if (string.IsNullOrEmpty(cfg.SpriteFramesPath) && string.IsNullOrEmpty(cfg.ColorHex))
                    Logger2.Warn($"WorkshopLoader: {file} has no appearance, using default placeholder color");
                _enemies[cfg.Id] = cfg;
                loaded++;
            }
            return (loaded, skipped);
        }

        private static PlayerConfig ParsePlayerFile(string path)
        {
            var text = JsonConfigLoader.ReadAllText(path);
            if (text == null)
            {
                Logger2.Error($"WorkshopLoader: cannot read {path}");
                return null;
            }
            try
            {
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                var cfg = new PlayerConfig
                {
                    Id = GetString(root, "Id", "").Trim(),
                    Name = GetString(root, "Name", "").Trim(),
                    SpriteFramesPath = GetString(root, "SpriteFramesPath", ""),
                    ColorHex = GetString(root, "ColorHex", "")
                };
                ParseStats(root, cfg.Stats);
                ParseAbilities(root, cfg.Abilities);
                return cfg;
            }
            catch (JsonException ex)
            {
                Logger2.Error($"WorkshopLoader: JSON parse failed, skipping {path} - {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                Logger2.Error($"WorkshopLoader: failed to parse {path} - {ex.Message}");
                return null;
            }
        }

        private static EnemyConfig ParseEnemyFile(string path)
        {
            var text = JsonConfigLoader.ReadAllText(path);
            if (text == null)
            {
                Logger2.Error($"WorkshopLoader: cannot read {path}");
                return null;
            }
            try
            {
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                var cfg = new EnemyConfig
                {
                    Id = GetString(root, "Id", "").Trim(),
                    Name = GetString(root, "Name", "").Trim(),
                    SpriteFramesPath = GetString(root, "SpriteFramesPath", ""),
                    ColorHex = GetString(root, "ColorHex", "")
                };
                if (JsonConfigLoader.TryGetFloat(root, "CollisionRadius", out var radius) && radius > 0)
                    cfg.CollisionRadius = radius;
                if (JsonConfigLoader.TryGetFloat(root, "XpReward", out var xp) && xp > 0)
                    cfg.XpReward = (int)xp;
                ParseStats(root, cfg.Stats);
                ParseBehavior(root, cfg);
                ParseAbilities(root, cfg.Abilities);
                return cfg;
            }
            catch (JsonException ex)
            {
                Logger2.Error($"WorkshopLoader: JSON parse failed, skipping {path} - {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                Logger2.Error($"WorkshopLoader: failed to parse {path} - {ex.Message}");
                return null;
            }
        }

        /// <summary>解析 Behavior 段为 EnemyBehaviorData(缺失/非对象 = 保持 null 走默认参数)</summary>
        private static void ParseBehavior(JsonElement root, EnemyConfig cfg)
        {
            if (!root.TryGetProperty("Behavior", out var behavior) || behavior.ValueKind != JsonValueKind.Object)
                return;
            var b = new EnemyBehaviorData();
            if (JsonConfigLoader.TryGetFloat(behavior, "AggroRange", out var aggro) && aggro > 0) b.AggroRange = aggro;
            if (JsonConfigLoader.TryGetFloat(behavior, "DeaggroRange", out var deaggro) && deaggro > 0) b.DeaggroRange = deaggro;
            if (JsonConfigLoader.TryGetFloat(behavior, "AttackRange", out var atk) && atk > 0) b.AttackRange = atk;
            if (JsonConfigLoader.TryGetFloat(behavior, "AttackCooldown", out var cd) && cd > 0) b.AttackCooldown = cd;
            if (JsonConfigLoader.TryGetFloat(behavior, "PreferredRange", out var pref) && pref >= 0) b.PreferredRange = pref;
            if (JsonConfigLoader.TryGetFloat(behavior, "PatrolRadius", out var patrol) && patrol >= 0) b.PatrolRadius = patrol;
            cfg.Behavior = b;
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
                    Logger2.Warn($"WorkshopLoader: unregistered stat {id}, dropped");
                    continue;
                }
                if (prop.Value.ValueKind != JsonValueKind.Number)
                {
                    Logger2.Warn($"WorkshopLoader: stat {id} value is not a number, dropped");
                    continue;
                }
                try
                {
                    target[id] = prop.Value.GetSingle();
                }
                catch (Exception)
                {
                    Logger2.Warn($"WorkshopLoader: stat {id} value invalid, dropped");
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
                else
                    Logger2.Warn($"WorkshopLoader: ability entry is not a string, dropped");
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
