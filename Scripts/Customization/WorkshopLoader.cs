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

            LoadPlayerDir($"{BuiltinRoot}/{PlayerDir}");
            LoadPlayerDir($"{UserRoot}/{PlayerDir}");
            LoadEnemyDir($"{BuiltinRoot}/{EnemyDir}");
            LoadEnemyDir($"{UserRoot}/{EnemyDir}");

            _loaded = true;
            LastSummary = $"players={_players.Count}, enemies={_enemies.Count}";
            Logger2.Info($"WorkshopLoader.LoadAll: done, {LastSummary}");
        }

        private static void LoadPlayerDir(string dir)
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
        }

        private static void LoadEnemyDir(string dir)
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
