using System;
using System.Collections.Generic;
using Godot;
using Logs;
using Numerical;
using Components;

namespace Entities
{
    /// <summary>
    /// EnemyEntity:最小敌人实体。
    /// 复用 CharacterEntity 组件系统(移动/动画)+ Stat 容器;
    /// 由 EnemyFactory 在入树前注入 StatBases/外观/碰撞半径。
    /// 敌人 AI/状态机归后续"敌人线"。
    /// </summary>
    public partial class EnemyEntity : CharacterEntity, IStatOwner, Skills.ISkillOwner
    {
        // ---- 由工厂在 AddChild 之前注入 ----

        /// <summary>属性基础值 StatDefId -> value(JSON Stats 原样)</summary>
        public Dictionary<string, float> StatBases { get; set; } = new();

        /// <summary>碰撞体半径</summary>
        public float CollisionRadius { get; set; } = 16f;

        /// <summary>外观 SpriteFrames 路径(空则用 ColorHex)</summary>
        public string SpriteFramesPath { get; set; } = "";

        /// <summary>外观占位色</summary>
        public string ColorHex { get; set; } = "";

        // ---- 运行时组件/容器 ----

        private StatContainer _statContainer;
        private MovementComponent2D _movementComponent;

        /// <summary>属性容器访问器(IStatOwner/IDamageable)</summary>
        public override StatContainer GetStatContainer() => _statContainer;

        // ISkillOwner:技能持有者适配
        public Godot.Node2D GetNode2D() => this;

        /// <summary>在 _Ready 中调用、组件初始化前:装配组件</summary>
        protected override void OnSetup()
        {
            base.OnSetup();

            // 速度在 InitStats 末尾由 move_speed 属性联动,此处不设默认值
            _movementComponent = AddComponent<MovementComponent2D>();

            var anim = AddComponent<AnimationComponent2D>();
            anim.SystemType = AnimationSystemType.AnimatedSprite;
            anim.AnimatedSpritePath = "AnimatedSprite2D";
        }

        public override void _Ready()
        {
            // 基类 _Ready:OnSetup → OnInitializeStats(InitStats) → 组件初始化/启动
            base._Ready();

            ApplyAppearance();
            ApplyCollision();
        }

        /// <summary>属性装配:组件 Initialize/Start 之前建立 StatContainer</summary>
        protected override void OnInitializeStats()
        {
            InitStats();
        }

        /// <summary>根据 StatBases 建立 StatContainer(未知属性跳过)</summary>
        private void InitStats()
        {
            _statContainer = new StatContainer { Owner = this };

            // max_health 存在时补 current_health(满血开局)
            if (StatBases.TryGetValue(StatDefDataLoader.MaxHealth, out var maxHealth))
            {
                var maxDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MaxHealth);
                if (maxDef != null) _statContainer.SetBase(maxDef, maxHealth);
                var curDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.CurrentHealth);
                if (curDef != null) _statContainer.SetBase(curDef, maxHealth);
            }

            foreach (var kv in StatBases)
            {
                var def = StatDefDataLoader.Instance.GetStatDefById(kv.Key);
                if (kv.Key == StatDefDataLoader.CurrentHealth)
                {
                    Logger2.Warn($"EnemyEntity: current stat {kv.Key} in config ignored, derived from max_health");
                    continue;
                }
                if (def == null)
                {
                    Logger2.Warn($"EnemyEntity: unknown stat {kv.Key}, skipped");
                    continue;
                }
                _statContainer.EnsureStat(def);
                _statContainer.SetBase(def, kv.Value);
                Logger2.Debug($"EnemyEntity.InitStats: {kv.Key} = {kv.Value}");
            }

            // 速度与移动组件联动
            var speedDef = StatDefDataLoader.Instance.GetStatDefById(StatDefDataLoader.MoveSpeed);
            if (speedDef != null)
                _movementComponent.Speed = _statContainer.Get(speedDef);
        }

        /// <summary>应用外观(SpriteFrames 或占位色),优先播放 idle</summary>
        private void ApplyAppearance()
        {
            var sprite = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
            if (sprite == null) return;

            var frames = TryLoadFrames(SpriteFramesPath);
            if (frames == null)
            {
                if (!string.IsNullOrEmpty(SpriteFramesPath))
                    Logger2.Warn($"EnemyEntity: failed to load SpriteFrames {SpriteFramesPath}, falling back to placeholder color");
                frames = Customization.VisualApplier.CreateColorFrames(ColorHex);
            }
            sprite.SpriteFrames = frames;

            string anim = frames.HasAnimation("idle") ? "idle" : FirstAnimation(frames);
            if (string.IsNullOrEmpty(anim)) return;
            if (!frames.HasAnimation("idle"))
                Logger2.Warn($"EnemyEntity: {Name} SpriteFrames lacks 'idle' animation, playing first animation");
            sprite.Play(anim);
        }

        private static SpriteFrames TryLoadFrames(string path)
        {
            if (string.IsNullOrEmpty(path) || !ResourceLoader.Exists(path)) return null;
            return ResourceLoader.Load<SpriteFrames>(path);
        }

        private static string FirstAnimation(SpriteFrames frames)
        {
            var names = frames.GetAnimationNames();
            return names.Length > 0 ? names[0] : "";
        }

        /// <summary>应用碰撞半径(为每个实例创建独立形状,避免改共享 SubResource)</summary>
        private void ApplyCollision()
        {
            var shapeNode = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
            if (shapeNode == null) return;
            shapeNode.Shape = new CircleShape2D { Radius = CollisionRadius };
        }
    }
}
