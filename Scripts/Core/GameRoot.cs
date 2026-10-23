using System;
using Godot;
using Logs;

namespace Core
{
    /// <summary>
    /// GameRoot:运行时服务托管与局边界重置(Godot 适配层,Core 中唯一允许引用引擎的类)。
    /// 由 AutoLoadStart 日志初始化后同步创建;_Process 泵入 TimeService;Reset 执行局边界清理。
    /// </summary>
    public partial class GameRoot : Node
    {
        /// <summary>当前主 GameRoot(退出时清空)</summary>
        public static GameRoot I { get; private set; }

        /// <summary>时间权威(稳定默认实例引用,Reset 不替换)</summary>
        public TimeService Time => TimeService.Instance;

        /// <summary>随机权威(稳定默认实例引用,Reset 不替换)</summary>
        public RandomService Random => RandomService.Instance;

        /// <summary>实体索引服务(稳定默认实例引用,Reset 不替换)</summary>
        public global::Entities.EntityService Entities => global::Entities.EntityService.Instance;

        /// <summary>冷却服务(稳定默认实例引用,Reset 不替换)</summary>
        public Skills.CooldownService Cooldowns => Skills.CooldownService.Instance;

        private bool _duplicate;
        private bool _engineTimeScaleFault;
        private bool _engineTimeScaleReported;

        /// <summary>Engine.TimeScale 异常导致自动泵暂停时为 true(诊断/测试可见)</summary>
        public bool TimeScaleFault => _engineTimeScaleFault;

        public override void _Ready()
        {
            Initialize();
        }

        /// <summary>
        /// 幂等初始化。已存在有效主根时本根记录错误、禁用自身处理,不覆盖 I、不重置主实例;
        /// I 已失效(释放)则接管为新主根。
        /// </summary>
        public void Initialize()
        {
            if (I != null && GodotObject.IsInstanceValid(I) && I != this)
            {
                Logger2.Error("GameRoot: duplicate root detected, disabling self");
                _duplicate = true;
                SetProcess(false);
                return;
            }
            I = this;
            // 技能模块注册(幂等):施放形态/投放/效果工厂
            Skills.SkillModules.Bootstrap();
            // 被动触发订阅死亡事件(幂等;Reset 后退订重订阅)
            Skills.SkillTriggerService.Instance.Subscribe();
            // 成长服务订阅死亡事件(幂等;Reset 后退订重订阅)
            Growth.GrowthService.Instance.Subscribe();
            ProcessMode = ProcessModeEnum.Always;
            ProcessPriority = -1000;
            SetProcess(true);
        }

        public override void _Process(double delta)
        {
            if (_duplicate) return;
            // B0 约定 Engine.TimeScale 恒为 1;异常时停止自动泵,避免把已缩放 delta 再乘 TimeScale
            if (Math.Abs(Godot.Engine.TimeScale - 1f) > 0.0001f)
            {
                _engineTimeScaleFault = true;
                if (!_engineTimeScaleReported)
                {
                    Logger2.Error("GameRoot: Engine.TimeScale {0} != 1 detected, auto time pump suspended", Godot.Engine.TimeScale);
                    _engineTimeScaleReported = true;
                }
                return;
            }
            _engineTimeScaleFault = false;
            _engineTimeScaleReported = false;
            // ProcessMode=Always 保证树暂停时仍泵入未缩放时间;游戏时间按 SceneTree.Paused 冻结
            Time.Tick(delta, GetTree().Paused);
            // 状态层泵:服务时钟推进后结算到期/DoT/HoT;暂停时 Now 冻结,状态自然停走
            Combat.StatusService.Instance.Update(Time.Now);
        }

        public override void _PhysicsProcess(double delta)
        {
            if (_duplicate) return;
            // 物理步进时间只随物理帧更新,不推进 Now;暂停/顿帧由 TickPhysics 内部置 0
            Time.TickPhysics(delta, GetTree().Paused);
        }

        public override void _ExitTree()
        {
            if (I != this) return; // 重复根退出不影响主根
            ResetInternal(); // 私有清理路径:退出顺序不定,不得因实体前置检查抛异常
            I = null;
        }

        /// <summary>
        /// 局边界重置:旧局实体必须已释放且异步任务已退出。
        /// 实体索引非空时抛 InvalidOperationException 且不修改任何服务。
        /// 顺序:事件订阅 → 冷却 → 实体索引 → 时间 → 随机。
        /// </summary>
        public void Reset()
        {
            if (Entities.Count > 0)
                throw new InvalidOperationException("GameRoot.Reset: all entities must be released before reset");
            ResetInternal();
        }

        private void ResetInternal()
        {
            // 先退订战斗事件,保证 EventBus.ResetAll 清订阅后 _subscribed 复位可重订阅
            Skills.SkillTriggerService.Instance.Unsubscribe();
            Growth.GrowthService.Instance.Unsubscribe();
            EventBus.ResetAll();
            Cooldowns.Reset();
            Entities.Reset();
            Time.Reset();
            Random.Reset();
            Combat.DamageService.Instance.Reset();
            Combat.StatusService.Instance.Reset();
            Skills.SkillTriggerService.Instance.Reset();
            Growth.GrowthService.Instance.Reset();
            // 局边界重订阅契约:重置完成后重新挂接死亡事件
            Skills.SkillTriggerService.Instance.Subscribe();
            Growth.GrowthService.Instance.Subscribe();
            _engineTimeScaleFault = false;
            _engineTimeScaleReported = false;
        }
    }
}
