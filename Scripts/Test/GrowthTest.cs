using System;
using Godot;
using Logs;
using Growth;
using Core;

namespace Test
{
    /// <summary>
    /// GrowthTest:成长线 headless 自检。
    /// 覆盖:L0 档案/常量静态;L1 经验与升级;L2 击杀来源(DeathEvent);
    /// L3 属性成长;L4 技能解锁与装备;L5 AttackState 装备施放;L6 计数合并与重置。
    /// 运行方式:godot --headless res://Scenes/GrowthTest.tscn --quit-after 600。
    /// </summary>
    public partial class GrowthTest : Node2D
    {
        private bool _failed;

        public override async void _Ready()
        {
            try
            {
                L0_StaticChecks();
                // L1/L2/L6 由后续任务追加;L4 装备 API 与 L3/L5 玩家链路同
            }
            catch (Exception ex)
            {
                _failed = true;
                Logger2.Error($"GrowthTest: exception - {ex.Message}");
            }
            finally
            {
                Logger2.Info(_failed ? "GrowthTest: FAIL" : "GrowthTest: PASS");
                GetTree().Quit(_failed ? 1 : 0);
            }
        }

        /// <summary>L0: 档案加载/阈值单调/常量正确</summary>
        private void L0_StaticChecks()
        {
            Logger2.Info("GrowthTest: -- section L0 静态检查 --");
            var profile = GrowthService.Instance.Profile;
            Check("L0 成长档案加载", profile != null);
            if (profile == null) return;
            Check("L0 MaxLevel=8", profile.MaxLevel == 8);
            Check("L0 阈值表 7 条", profile.XpTable.Count == 7);
            bool monotonic = true;
            for (int i = 1; i < profile.XpTable.Count; i++)
                if (profile.XpTable[i] <= profile.XpTable[i - 1]) monotonic = false;
            Check("L0 阈值表单调递增", monotonic);
            Check("L0 1→2 级阈值 10", profile.ThresholdFor(2) == 10);
            Check("L0 8 级封顶阈值 MaxValue", profile.ThresholdFor(9) == int.MaxValue);
            Check("L0 属性成长 3 条", profile.StatGrowth.Count == 3);
            Check("L0 起始技能含火球", profile.StartingSkills.Contains("FireBallSkill"));
            Check("L0 解锁候选 4 个", profile.UnlockableSkills.Count == 4);
            Check("L0 物理层常量",
                PhysicsLayers.Environment == 1u && PhysicsLayers.Player == 2u
                && PhysicsLayers.Enemy == 4u && PhysicsLayers.Projectile == 8u);
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"GrowthTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }
    }
}
