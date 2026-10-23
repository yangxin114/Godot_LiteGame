using Godot;
using System;
using System.Collections.Generic;
using Logs;

namespace Test
{
    /// <summary>
    /// P4 HUD 无头测试。帧预算 --quit-after 900。
    /// 各节自建实体并清理;GameRoot(autoload)已订阅各服务,本测试的 Subscribe/Unsubscribe 仅补齐缺口。
    /// </summary>
    public partial class HudTest : Node2D
    {
        private bool _failed;

        public override async void _Ready()
        {
            try
            {
                await H0_Foundation();
                Logger2.Info("HudTest: PASS");
            }
            catch (Exception ex)
            {
                _failed = true;
                Logger2.Error("HudTest: exception - {0}", ex.Message);
                Logger2.Info("HudTest: FAIL");
            }
            finally
            {
                GetTree().Quit(_failed ? 1 : 0);
            }
        }

        private void Check(string label, bool ok)
        {
            Logger2.Info("HudTest: [{0}] {1}", ok ? "PASS" : "FAIL", label);
            if (!ok) _failed = true;
        }

        /// <summary>H0: 基础检查(mana 默认初始化 + HealEvents 通道)</summary>
        private async System.Threading.Tasks.Task H0_Foundation()
        {
            Logger2.Info("HudTest: -- section H0 基础 --");
            var player = Customization.PlayerFactory.CreatePlayer(new Customization.PlayerConfig
            {
                Id = "HudPlayer0",
                Name = "HudPlayer0",
                Stats = new Dictionary<string, float>
                {
                    [Numerical.StatDefDataLoader.MaxHealth] = 100f,
                    [Numerical.StatDefDataLoader.MoveSpeed] = 200f
                }
            });
            Check("H0 玩家壳加载", player != null);
            if (player == null) return;
            AddChild(player);
            await PhysicsFrames(2);

            var manaDef = Numerical.StatDefDataLoader.Instance.GetStatDefById(Numerical.StatDefDataLoader.CurrentMana);
            var maxManaDef = Numerical.StatDefDataLoader.Instance.GetStatDefById(Numerical.StatDefDataLoader.MaxMana);
            var container = player.GetStatContainer();
            Check("H0 mana 默认 100/100",
                manaDef != null && maxManaDef != null
                && Math.Abs(container.Get(manaDef) - 100f) < 0.001f
                && Math.Abs(container.Get(maxManaDef) - 100f) < 0.001f);

            // HealEvents:治疗发布事件且不改伤害语义
            Combat.HealEvent got = default;
            int heals = 0;
            Action<Combat.HealEvent> onHeal = e => { got = e; heals++; };
            Combat.DamageService.HealEvents.Subscribe(onHeal);
            try
            {
                Combat.DamageService.Instance.ApplyDamage(player,
                    new Combat.DamageInfo(30f, "Physical", null));
                Combat.DamageService.Instance.Heal(player, 20f, null);
                Check("H0 HealEvent 发布一次", heals == 1);
                Check("H0 HealEvent 数值/血量", Math.Abs(got.Amount - 20f) < 0.001f
                    && Math.Abs(got.HealthAfter - 90f) < 0.001f);
            }
            finally
            {
                Combat.DamageService.HealEvents.Unsubscribe(onHeal);
            }

            player.QueueFree();
            await PhysicsFrames(3);
        }

        private async System.Threading.Tasks.Task PhysicsFrames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }
}
