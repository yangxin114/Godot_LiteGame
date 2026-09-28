using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Skills;
using Entities;
using Customization;
using Numerical;

namespace Test
{
    /// <summary>
    /// SkillCoreTest:技能骨架 headless 自检。
    /// 覆盖:技能库加载、SkillInstance 创建/升级不污染模板、冷却服务、实体服务最近N/范围查询。
    /// 运行方式:godot --headless res://Scenes/SkillCoreTest.tscn --quit-after 240(需全新进程且 EntityService 为空)。
    /// </summary>
    public partial class SkillCoreTest : Node2D
    {
        private bool _failed;

        public override void _Ready()
        {
            try
            {
                Check("技能库含 FireBallSkill", SkillRegistry.Contains("FireBallSkill"));
                var def = SkillRegistry.Get("FireBallSkill");
                Check("技能定义已加载", def != null && def.DeliveryType == "Projectile");

                // owner = 技能持有实体(阵营 Player,避免污染 Enemy 查询)
                var owner = new EnemyEntity { Name = "CoreTestOwner", Faction = FactionType.Player };
                AddChild(owner); // _Ready 会建 StatContainer 并注册到 EntityService

                var skill = new SkillInstance(def, owner);
                Check("实例初始等级1", skill.Level == 1);
                Check("实例等级化冷却计算", Math.Abs(skill.ActualCooldown - def.GetActualCooldown(skill.Level)) < 0.001f);
                skill.Upgrade();
                Check("实例升级到2", skill.Level == 2);
                Check("冷却随等级缩短", skill.ActualCooldown < 6f && Math.Abs(skill.ActualCooldown - def.GetActualCooldown(skill.Level)) < 0.001f);
                Check("模板等级未被污染", def.Level == 1);

                // 冷却服务
                CooldownService.Instance.Start(owner, def.SkillId, 30f);
                Check("冷却中不可用", !CooldownService.Instance.IsReady(owner, def.SkillId) && CooldownService.Instance.Remaining(owner, def.SkillId) > 0f);
                CooldownService.Instance.Clear(owner);
                Check("清除后冷却归零", CooldownService.Instance.IsReady(owner, def.SkillId));

                // SkillManager 容器
                var mgr = new SkillManager();
                AddChild(mgr);
                mgr.Initialize(owner);
                mgr.LearnSkill(def);
                Check("Manager 学会技能", mgr.HasSkill(def.SkillId));
                mgr.UpgradeSkill(def.SkillId);
                Check("Manager 升级到2", mgr.GetSkill(def.SkillId)?.Level == 2);
                mgr.ForgetSkill(def.SkillId);
                Check("Manager 遗忘技能", !mgr.HasSkill(def.SkillId));

                // 实体服务
                var near = new EnemyEntity { Name = "Near", Faction = FactionType.Enemy };
                var far = new EnemyEntity { Name = "Far", Faction = FactionType.Enemy };
                AddChild(near);
                AddChild(far);
                near.Position = new Vector2(20, 0);
                far.Position = new Vector2(500, 0);
                Check("实体服务注册数 >= 3", EntityService.Instance.Count >= 3);
                var nearest = EntityService.Instance.Nearest(FactionType.Enemy, Vector2.Zero, 1);
                Check("最近N返回1个", nearest.Count == 1);
                Check("最近的是 near", nearest.Count == 1 && nearest[0] == near);
                var inRange = EntityService.Instance.AllInRange(FactionType.Enemy, Vector2.Zero, 100f);
                Check("范围内含 near 不含 far", inRange.Contains(near) && !inRange.Contains(far));
            }
            catch (Exception ex)
            {
                _failed = true;
                Logger2.Error($"SkillCoreTest: exception - {ex.Message}");
            }
            finally
            {
                // 清理测试实体
                foreach (Node child in GetChildren())
                {
                    if (child is EnemyEntity || child is SkillManager) child.QueueFree();
                }
                Logger2.Info(_failed ? "SkillCoreTest: FAIL" : "SkillCoreTest: PASS");
                GetTree().Quit();
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"SkillCoreTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }
    }
}
