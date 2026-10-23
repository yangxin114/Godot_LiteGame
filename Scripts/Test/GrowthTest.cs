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
                // L3/L4/L5 由后续任务追加
                L1_XpAndLevels();
                L2_KillSource();
                L4_EquipApi();
                L6_ResetAndConsolidation();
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
            Check("L0 旋风斩已注册", Customization.SkillRegistry.Contains("WhirlSlash")
                && Customization.SkillRegistry.Get("WhirlSlash").RequiredLevel == 2);
            Check("L0 疾风步已注册", Customization.SkillRegistry.Contains("SwiftStep")
                && Customization.SkillRegistry.Get("SwiftStep").RequiredLevel == 3);
            Check("L0 烈焰扇已注册", Customization.SkillRegistry.Contains("FireFan")
                && Customization.SkillRegistry.Get("FireFan").DeliveryType == "Projectile"
                && Customization.SkillRegistry.Get("FireFan").ProjectileCount == 3);
            Check("L0 生机涌动已注册", Customization.SkillRegistry.Contains("VitalSurge")
                && Customization.SkillRegistry.Get("VitalSurge").RequiredLevel == 5);
        }

        /// <summary>L1: 经验累积/逐级事件/封顶(直灌 GainXp 路径)</summary>
        private void L1_XpAndLevels()
        {
            Logger2.Info("GrowthTest: -- section L1 经验与升级 --");
            GrowthService.Instance.Reset();
            int levelUps = 0;
            int lastLevel = 0;
            Action<int> onLevelUp = lv => { levelUps++; lastLevel = lv; };
            GrowthService.Instance.LevelUp += onLevelUp;
            try
            {
                Check("L1 初始 1 级 0 经验", GrowthService.Instance.Level == 1 && GrowthService.Instance.Xp == 0);
                Check("L1 1→2 级阈值 10", GrowthService.Instance.XpIntoLevelThreshold == 10);

                GrowthService.Instance.GainXp(9);
                Check("L1 差 1 点不升级", GrowthService.Instance.Level == 1 && GrowthService.Instance.Xp == 9 && levelUps == 0);

                GrowthService.Instance.GainXp(1);
                Check("L1 升到 2 级", GrowthService.Instance.Level == 2 && levelUps == 1 && lastLevel == 2);
                Check("L1 本级经验清零", GrowthService.Instance.Xp == 0);

                // 连跳:2 级需 14,3 级需 20;一次灌 14+20+5 → 连升 2 级且逐级发事件
                levelUps = 0;
                GrowthService.Instance.GainXp(39);
                Check("L1 连跳到 4 级", GrowthService.Instance.Level == 4 && levelUps == 2);
                Check("L1 连跳后本级剩 5", GrowthService.Instance.Xp == 5);

                // 封顶:直灌到满级,再灌不再升级
                GrowthService.Instance.GainXp(100000);
                Check("L1 封顶 8 级", GrowthService.Instance.Level == 8);
                levelUps = 0;
                GrowthService.Instance.GainXp(100000);
                Check("L1 满级后不再升级", GrowthService.Instance.Level == 8 && levelUps == 0);
            }
            finally
            {
                GrowthService.Instance.LevelUp -= onLevelUp;
            }
        }

        /// <summary>L2: 击杀敌人(DeathEvent 路径)产出杀敌数与经验</summary>
        private void L2_KillSource()
        {
            Logger2.Info("GrowthTest: -- section L2 击杀来源 --");
            GrowthService.Instance.Reset();
            GrowthService.Instance.Subscribe(); // headless 场景无 GameRoot,手动订阅(幂等)
            try
            {
                var victim = new Entities.EnemyEntity { Name = "GrowthVictim", Faction = Entities.FactionType.Enemy };
                victim.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 10f;
                victim.XpReward = 8;
                AddChild(victim);
                int kills = GrowthService.Instance.KillCount;
                int xp = GrowthService.Instance.Xp;
                Combat.DamageService.Instance.ApplyDamage(victim,
                    new Combat.DamageInfo(9999f, "True", null));
                Check("L2 击杀后 KillCount +1", GrowthService.Instance.KillCount == kills + 1);
                Check("L2 击杀获得 8 XP", GrowthService.Instance.Xp == xp + 8 && GrowthService.Instance.Level == 1);

                // XpReward=0 的敌人:计数增加但无经验
                var dull = new Entities.EnemyEntity { Name = "DullVictim", Faction = Entities.FactionType.Enemy };
                dull.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 10f;
                AddChild(dull);
                xp = GrowthService.Instance.Xp;
                Combat.DamageService.Instance.ApplyDamage(dull,
                    new Combat.DamageInfo(9999f, "True", null));
                Check("L2 零经验敌不产 XP", GrowthService.Instance.Xp == xp && GrowthService.Instance.KillCount == 2);
            }
            finally
            {
                GrowthService.Instance.Unsubscribe();
            }
        }

        /// <summary>L4 前置: 装备技能 API(学习自动装备/显式切换/被动拒绝)</summary>
        private void L4_EquipApi()
        {
            Logger2.Info("GrowthTest: -- section L4 装备 API --");
            var owner = new Entities.EnemyEntity { Name = "EquipOwner", Faction = Entities.FactionType.Player };
            AddChild(owner);
            var system = new Skills.SkillSystem();
            AddChild(system);
            system.Initialize(owner);

            Check("L4 初始无装备", string.IsNullOrEmpty(system.EquippedSkillId));
            var fireball = Customization.SkillRegistry.Get("FireBallSkill");
            Check("L4 学习火球", system.LearnSkill(fireball));
            Check("L4 学习后自动装备火球", system.EquippedSkillId == "FireBallSkill");

            // 第二主动技能学习后不抢装备
            var whirl = new Skills.SkillData
            {
                SkillId = "TestWhirlEquip",
                CastFormType = "Standard",
                TriggerType = "OnCast",
                DeliveryType = "Instant"
            };
            Check("L4 学习第二技能", system.LearnSkill(whirl));
            Check("L4 装备不被抢占", system.EquippedSkillId == "FireBallSkill");

            Check("L4 显式切换装备", system.SetEquipped("TestWhirlEquip") && system.EquippedSkillId == "TestWhirlEquip");
            Check("L4 未学习技能拒绝装备", !system.SetEquipped("NotLearnedSkill"));
            Check("L4 装备保持不变", system.EquippedSkillId == "TestWhirlEquip");

            // 被动技能不可装备
            var passive = new Skills.SkillData
            {
                SkillId = "TestPassiveEquip",
                TriggerType = "OnKill",
                TriggerChance = 1f
            };
            system.LearnSkill(passive);
            Check("L4 被动技能拒绝装备", !system.SetEquipped("TestPassiveEquip"));
        }

        /// <summary>L6: Reset 清零;LevelManager.KillCount 与 GrowthService 一致</summary>
        private void L6_ResetAndConsolidation()
        {
            Logger2.Info("GrowthTest: -- section L6 计数合并 --");
            GrowthService.Instance.Reset();
            Check("L6 重置回 1 级", GrowthService.Instance.Level == 1 && GrowthService.Instance.Xp == 0);
            GrowthService.Instance.Subscribe();
            try
            {
                var victim = new Entities.EnemyEntity { Name = "ConsolidateVictim", Faction = Entities.FactionType.Enemy };
                victim.StatBases[Numerical.StatDefDataLoader.MaxHealth] = 10f;
                victim.XpReward = 5;
                AddChild(victim);
                Combat.DamageService.Instance.ApplyDamage(victim,
                    new Combat.DamageInfo(9999f, "True", null));
                Check("L6 LevelManager 读同一计数",
                    Scenes.LevelManager.Instance != null
                        ? Scenes.LevelManager.Instance.KillCount == GrowthService.Instance.KillCount
                        : GrowthService.Instance.KillCount == 1);
            }
            finally
            {
                GrowthService.Instance.Unsubscribe();
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"GrowthTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }
    }
}
