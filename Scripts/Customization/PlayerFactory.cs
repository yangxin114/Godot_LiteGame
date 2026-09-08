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

        /// <summary>从配置生成玩家节点(尚未入树,由调用方 AddChild);壳加载失败时返回 null,调用方需判空</summary>
        public static Player CreatePlayer(PlayerConfig cfg)
        {
            var scene = ResourceLoader.Load<PackedScene>(ShellScenePath);
            var player = scene?.Instantiate<Player>();
            if (player == null)
            {
                Logger2.Error($"PlayerFactory: failed to load player shell {ShellScenePath}");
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

        /// <summary>把 Config.Stats 映射为 PlayerData:max_health/move_speed 进核心字段;
        /// 核心三键(current_health/max_health/move_speed)均不进 ExtraStats,其余进 ExtraStats</summary>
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

            // 其余属性进 ExtraStats,由 PlayerStatsManager.InitStats 写入容器;
            // 核心三键(current_health/max_health/move_speed)跳过,与 InitStats 的防御性跳过保持一致
            foreach (var kv in cfg.Stats)
            {
                if (kv.Key == StatDefDataLoader.CurrentHealth ||
                    kv.Key == StatDefDataLoader.MaxHealth ||
                    kv.Key == StatDefDataLoader.MoveSpeed)
                    continue;
                data.ExtraStats[kv.Key] = kv.Value;
            }
            return data;
        }

        private static float PickStat(Dictionary<string, float> stats, string defId, float fallback)
        {
            if (stats.TryGetValue(defId, out var v) && v > 0f)
                return v;
            return fallback;
        }
    }
}
