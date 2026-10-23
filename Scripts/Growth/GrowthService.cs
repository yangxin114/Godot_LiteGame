using System;
using Combat;
using Entities;
using Godot;
using Logs;

namespace Growth
{
    /// <summary>
    /// GrowthService:全局唯一杀敌计数/经验/等级来源(纯 C# 单例)。
    /// 订阅 DamageService.DeathEvents;局边界契约同 SkillTriggerService:
    /// GameRoot.Reset 先 Unsubscribe → Reset → 重新 Subscribe。
    /// </summary>
    public sealed class GrowthService
    {
        /// <summary>默认成长档案路径</summary>
        private const string DefaultProfilePath = "res://Data/Growth/PlayerGrowth.tres";

        public static GrowthService Instance { get; } = new();

        private GrowthData _profile;
        private readonly Action<DeathEvent> _onDeath;
        private bool _subscribed;
        private bool _profileLoadFailed;

        private GrowthService()
        {
            _onDeath = HandleDeath;
        }

        /// <summary>成长档案(懒加载默认档案;测试可整体替换)</summary>
        public GrowthData Profile
        {
            get
            {
                if (_profile == null || !GodotObject.IsInstanceValid(_profile))
                    _profile = LoadDefaultProfile();
                return _profile;
            }
            set => _profile = value;
        }

        /// <summary>杀敌总数(局内累计)</summary>
        public int KillCount { get; private set; }

        /// <summary>当前等级(1 起)</summary>
        public int Level { get; private set; } = 1;

        /// <summary>当前等级内累计经验</summary>
        public int Xp { get; private set; }

        /// <summary>升到下一级所需(封顶为 int.MaxValue)</summary>
        public int XpIntoLevelThreshold => Profile != null ? Profile.ThresholdFor(Level + 1) : int.MaxValue;

        /// <summary>经验变化(等级, 本级内经验)</summary>
        public event Action<int, int> XpChanged;

        /// <summary>升级(新等级;跨多级时逐级各发一次)</summary>
        public event Action<int> LevelUp;

        /// <summary>订阅死亡事件(幂等;GameRoot 初始化与 Reset 后调用)</summary>
        public void Subscribe()
        {
            if (_subscribed) return;
            DamageService.DeathEvents.Subscribe(_onDeath);
            _subscribed = true;
        }

        /// <summary>退订死亡事件(幂等;局边界重置前调用)</summary>
        public void Unsubscribe()
        {
            if (!_subscribed) return;
            DamageService.DeathEvents.Unsubscribe(_onDeath);
            _subscribed = false;
        }

        /// <summary>局边界重置:等级/经验/杀敌清零(Profile 保留)</summary>
        public void Reset()
        {
            KillCount = 0;
            Level = 1;
            Xp = 0;
        }

        /// <summary>直接获得经验(规则/测试入口;溢出阈值连升,封顶截断)</summary>
        public void GainXp(int amount)
        {
            if (amount <= 0 || Profile == null) return;
            Xp += amount;
            while (Level < Profile.MaxLevel && Xp >= Profile.ThresholdFor(Level + 1))
            {
                Xp -= Profile.ThresholdFor(Level + 1);
                Level++;
                LevelUp?.Invoke(Level);
            }
            if (Level >= Profile.MaxLevel) Xp = 0; // 封顶丢弃溢出
            XpChanged?.Invoke(Level, Xp);
        }

        private GrowthData LoadDefaultProfile()
        {
            if (_profileLoadFailed) return null;
            if (!ResourceLoader.Exists(DefaultProfilePath))
            {
                _profileLoadFailed = true;
                Logger2.Error("GrowthService: default profile missing - {0}", DefaultProfilePath);
                return null;
            }
            var data = ResourceLoader.Load<GrowthData>(DefaultProfilePath);
            if (data == null)
            {
                _profileLoadFailed = true;
                Logger2.Error("GrowthService: default profile invalid - {0}", DefaultProfilePath);
            }
            return data;
        }

        private void HandleDeath(DeathEvent e)
        {
            // 击杀计数唯一来源;敌人才产经验(按实体类型判定,非阵营)
            var victim = EntityService.Instance.FindById(e.VictimEntityId);
            if (victim is not EnemyEntity enemy) return;
            KillCount++;
            if (enemy.XpReward > 0)
                GainXp(enemy.XpReward);
        }
    }
}
