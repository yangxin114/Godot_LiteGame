using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Skills;
using Entities;
using Customization;
using Numerical;
using Combat;
using Core;

namespace Test
{
    /// <summary>
    /// SkillCoreTest:技能骨架 headless 自检。
    /// 覆盖:技能库加载、SkillInstance 创建/升级不污染模板、冷却服务、实体服务最近N/范围查询、
    /// 施放执行器(成功/冷却/资源/触发/禁用/回退伤害)。
    /// 运行方式:godot --headless res://Scenes/SkillCoreTest.tscn --quit-after 240。
    /// </summary>
    public partial class SkillCoreTest : Node2D
    {
        private bool _failed;
        private int _baselineCount;

        public override async void _Ready()
        {
            try
            {
                // 记录起点实体数,退出前恢复到该基线即为真实清理完成
                _baselineCount = EntityService.Instance.Count;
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

                // 施放执行器:学习→RequestCast→扣血/冷却/法力;失败路径不扣资源
                SkillModules.Bootstrap(); // 幂等;headless 场景无 GameRoot 时保证三模块已注册
                var caster = new EnemyEntity { Name = "ExecutorCaster", Faction = FactionType.Player };
                caster.StatBases[StatDefDataLoader.CurrentMana] = 100f;
                caster.StatBases[StatDefDataLoader.CriticalChance] = 0f;
                var boltTarget = new EnemyEntity { Name = "BoltTarget", Faction = FactionType.Enemy };
                boltTarget.StatBases[StatDefDataLoader.MaxHealth] = 60f;
                AddChild(caster);
                AddChild(boltTarget);
                boltTarget.Position = new Vector2(1000, 0);

                var dmgCfg = new SkillEffectConfig { Type = "Damage", BaseValue = 25f, DamageTypeId = "Fire" };
                var boltDef = new SkillData
                {
                    SkillId = "TestBolt",
                    ManaCost = 10f,
                    Cooldown = 5f,
                    CastFormType = "Standard",
                    TriggerType = "OnCast",
                    TriggerChance = 1f,
                    DeliveryType = "Instant",
                    Effects = new Godot.Collections.Array<SkillEffectConfig> { dmgCfg }
                };
                var execMgr = new SkillManager();
                AddChild(execMgr);
                execMgr.Initialize(caster);
                Check("Executor 学会 TestBolt", execMgr.LearnSkill(boltDef));

                var hpDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
                var manaDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentMana);
                float Hp() => boltTarget.GetStatContainer().Get(hpDef);
                float Mana() => caster.GetStatContainer().Get(manaDef);

                // 确定性:固定种子预读一次方差,重置后 Calculate 抽到同一值(critical_chance=0 不消耗序列)
                RandomService.Instance.Seed(1234);
                float variance = RandomService.Instance.Range(-0.1f, 0.1f);
                RandomService.Instance.Seed(1234);

                var castResult = execMgr.RequestCast(new SkillCastRequest("TestBolt", targetNode: boltTarget));
                Check("施放返回 Success", castResult == CastResult.Success);
                Check("目标扣血正确", Math.Abs(Hp() - (60f - 25f * (1f + variance))) < 0.01f);
                Check("施放后法力 90", Math.Abs(Mana() - 90f) < 0.001f);
                Check("冷却已启动", !CooldownService.Instance.IsReady(caster, "TestBolt"));

                float hpAfterFirst = Hp();
                var second = execMgr.RequestCast(new SkillCastRequest("TestBolt", targetNode: boltTarget));
                Check("二连施放返回 OnCooldown", second == CastResult.OnCooldown);
                Check("冷却中未重复扣血", Math.Abs(Hp() - hpAfterFirst) < 0.001f);

                // 回退路径:无 Effects → ActualDamage + Def.DamageTypeId
                RandomService.Instance.Seed(5678);
                float variance2 = RandomService.Instance.Range(-0.1f, 0.1f);
                RandomService.Instance.Seed(5678);
                var fallbackDef = new SkillData
                {
                    SkillId = "TestBoltFallback",
                    Damage = 10f,
                    DamageTypeId = "Fire",
                    CastFormType = "Standard",
                    TriggerType = "OnCast",
                    TriggerChance = 1f,
                    DeliveryType = "Instant"
                };
                execMgr.LearnSkill(fallbackDef);
                Check("回退伤害返回 Success",
                    execMgr.RequestCast(new SkillCastRequest("TestBoltFallback", targetNode: boltTarget)) == CastResult.Success);
                Check("回退伤害扣血", Math.Abs(Hp() - (hpAfterFirst - 10f * (1f + variance2))) < 0.01f);

                // 法力不足 → NoResource;资源与目标血均不变
                var costlyDef = new SkillData
                {
                    SkillId = "TestCostly",
                    ManaCost = 500f,
                    CastFormType = "Standard",
                    TriggerType = "OnCast",
                    TriggerChance = 1f,
                    DeliveryType = "Instant",
                    Effects = new Godot.Collections.Array<SkillEffectConfig> { dmgCfg }
                };
                execMgr.LearnSkill(costlyDef);
                float manaBefore = Mana();
                float hpBefore = Hp();
                Check("法力不足返回 NoResource",
                    execMgr.RequestCast(new SkillCastRequest("TestCostly", targetNode: boltTarget)) == CastResult.NoResource);
                Check("失败路径法力不扣", Math.Abs(Mana() - manaBefore) < 0.001f);
                Check("失败路径无伤害", Math.Abs(Hp() - hpBefore) < 0.001f);

                // 触发概率 0 → NotTriggered,不扣资源
                var noTrigDef = new SkillData
                {
                    SkillId = "TestNoTrig",
                    ManaCost = 10f,
                    CastFormType = "Standard",
                    TriggerType = "OnCast",
                    TriggerChance = 0f,
                    DeliveryType = "Instant",
                    Effects = new Godot.Collections.Array<SkillEffectConfig> { dmgCfg }
                };
                execMgr.LearnSkill(noTrigDef);
                Check("触发失败返回 NotTriggered",
                    execMgr.RequestCast(new SkillCastRequest("TestNoTrig", targetNode: boltTarget)) == CastResult.NotTriggered);
                Check("触发失败法力不扣", Math.Abs(Mana() - manaBefore) < 0.001f);

                // 未学习 → NotFound;禁用 → NotReady
                Check("未学技能返回 NotFound", execMgr.RequestCast(new SkillCastRequest("NotLearned")) == CastResult.NotFound);
                execMgr.GetSkill("TestNoTrig").State = SkillState.Disabled;
                Check("禁用技能返回 NotReady",
                    execMgr.RequestCast(new SkillCastRequest("TestNoTrig", targetNode: boltTarget)) == CastResult.NotReady);

                // 被动触发:OnKill 回血(每死亡事件每条被动至多执行一次)
                SkillTriggerService.Instance.Subscribe(); // headless 场景无 GameRoot,手动订阅(幂等)
                var passiveOwner = new EnemyEntity { Name = "PassiveOwner", Faction = FactionType.Player };
                passiveOwner.StatBases[StatDefDataLoader.MaxHealth] = 200f;
                AddChild(passiveOwner);
                var passiveMgr = new SkillManager();
                AddChild(passiveMgr);
                passiveMgr.Initialize(passiveOwner);
                var healCfg = new SkillEffectConfig { Type = "Heal", BaseValue = 10f };
                var onKillDef = new SkillData
                {
                    SkillId = "TestOnKillHeal",
                    TriggerType = "OnKill",
                    TriggerChance = 1f,
                    Effects = new Godot.Collections.Array<SkillEffectConfig> { healCfg }
                };
                Check("学会 OnKill 被动", passiveMgr.LearnSkill(onKillDef));

                float OwnerHp() => passiveOwner.GetStatContainer().Get(hpDef);
                // 先自伤 80:200 → 120,便于观察回血
                DamageService.Instance.ApplyDamage(passiveOwner, new DamageInfo(80f, "True", null));
                Check("被动持有者自伤后 120", Math.Abs(OwnerHp() - 120f) < 0.001f);

                // 击杀一敌 → 回血恰一次;对已死目标再伤害 → 不再触发
                DamageService.Instance.ApplyDamage(boltTarget, new DamageInfo(9999f, "True", passiveOwner));
                Check("击杀回血恰一次", Math.Abs(OwnerHp() - 130f) < 0.001f);
                DamageService.Instance.ApplyDamage(boltTarget, new DamageInfo(9999f, "True", passiveOwner));
                Check("重复伤害已死目标不再触发", Math.Abs(OwnerHp() - 130f) < 0.001f);

                // 连杀两敌 → 各触发一次
                var victim1 = new EnemyEntity { Name = "Victim1", Faction = FactionType.Enemy };
                var victim2 = new EnemyEntity { Name = "Victim2", Faction = FactionType.Enemy };
                victim1.StatBases[StatDefDataLoader.MaxHealth] = 10f;
                victim2.StatBases[StatDefDataLoader.MaxHealth] = 10f;
                AddChild(victim1);
                AddChild(victim2);
                victim1.Position = new Vector2(2000, 0);
                victim2.Position = new Vector2(3000, 0);
                DamageService.Instance.ApplyDamage(victim1, new DamageInfo(9999f, "True", passiveOwner));
                Check("连杀第一敌回血", Math.Abs(OwnerHp() - 140f) < 0.001f);
                DamageService.Instance.ApplyDamage(victim2, new DamageInfo(9999f, "True", passiveOwner));
                Check("连杀第二敌回血", Math.Abs(OwnerHp() - 150f) < 0.001f);

                // Chance=0 → 不触发(先遗忘 Chance=1 被动,隔离验证)
                Check("遗忘 OnKill 被动", passiveMgr.ForgetSkill("TestOnKillHeal"));
                var noChanceDef = new SkillData
                {
                    SkillId = "TestOnKillNoChance",
                    TriggerType = "OnKill",
                    TriggerChance = 0f,
                    Effects = new Godot.Collections.Array<SkillEffectConfig> { healCfg }
                };
                passiveMgr.LearnSkill(noChanceDef);
                var victim3 = new EnemyEntity { Name = "Victim3", Faction = FactionType.Enemy };
                victim3.StatBases[StatDefDataLoader.MaxHealth] = 10f;
                AddChild(victim3);
                victim3.Position = new Vector2(4000, 0);
                DamageService.Instance.ApplyDamage(victim3, new DamageInfo(9999f, "True", passiveOwner));
                Check("Chance=0 不触发回血", Math.Abs(OwnerHp() - 150f) < 0.001f);
            }
            catch (Exception ex)
            {
                _failed = true;
                Logger2.Error($"SkillCoreTest: exception - {ex.Message}");
            }
            finally
            {
                // 清理测试实体并等待 QueueFree 生效,确认索引恢复到起点后才退出
                foreach (Node child in GetChildren())
                {
                    if (child is EnemyEntity || child is SkillManager) child.QueueFree();
                }
                for (int i = 0; i < 3; i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (EntityService.Instance.Count != _baselineCount)
                {
                    _failed = true;
                    Logger2.Error($"SkillCoreTest: entity count {EntityService.Instance.Count} != baseline {_baselineCount} after cleanup");
                }
                Logger2.Info(_failed ? "SkillCoreTest: FAIL" : "SkillCoreTest: PASS");
                GetTree().Quit(_failed ? 1 : 0);
            }
        }

        private void Check(string label, bool condition)
        {
            Logger2.Info($"SkillCoreTest: [{(condition ? "PASS" : "FAIL")}] {label}");
            if (!condition) _failed = true;
        }
    }
}
