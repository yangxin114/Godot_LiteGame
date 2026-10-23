using System;
using Godot;
using Components;
using Core;
using Logs;
using Skills;
using Combat;
using Customization;

namespace Entities
{
    /// <summary>
    /// EnemyAIComponent:数据驱动的敌人行为组件(Idle/Chase 两态 + 动作)。
    /// 参数来自 EnemyEntity.Behavior;移动经 MovementComponent2D;攻击经 SkillSystem.RequestCast。
    /// 主攻技能 = Abilities[0];Self 目标 Instant 技能视为自体增益,按技能数据 Def.Cooldown 自动施放(无冷却时回退 8s)。
    /// </summary>
    public class EnemyAIComponent : LogicComponent
    {
        private const float KiteHysteresis = 40f;

        private enum AiState { Idle, Chase }

        private AiState _state = AiState.Idle;
        private CharacterEntity _target;
        private EnemyEntity _enemy;
        private EnemyBehaviorData _behavior;
        private MovementComponent2D _movement;
        private AnimationComponent2D _animation;
        private string _primarySkillId;
        private string _selfBuffSkillId;
        private float _attackCooldownRemaining;
        private float _selfBuffCooldownRemaining;
        /// <summary>自体增益施法间隔(ResolveSkillIds 从技能 Def.Cooldown 捕获;技能无冷却时回退 8s)</summary>
        private float _selfBuffCooldown = 8f;
        /// <summary>攻击动画保持剩余时长(attack1 存在时才有意义;秒)</summary>
        private float _attackAnimRemaining;
        private float _patrolRetargetAt;
        private Vector2? _home;

        public override void Initialize(CharacterEntity entity)
        {
            base.Initialize(entity);
            _enemy = entity as EnemyEntity;
            if (_enemy == null)
            {
                Logger2.Error("EnemyAIComponent: entity is not EnemyEntity, disabled");
                IsEnabled = false;
                return;
            }
            _behavior = _enemy.Behavior ?? new EnemyBehaviorData();
        }

        public override void Start()
        {
            _movement = Entity.GetComponent<MovementComponent2D>();
            _animation = Entity.GetComponent<AnimationComponent2D>();
            ResolveSkillIds();
        }

        public override void PhysicsUpdate(float delta)
        {
            if (!IsEnabled || _enemy == null) return;

            _attackCooldownRemaining = Math.Max(0f, _attackCooldownRemaining - delta);
            _selfBuffCooldownRemaining = Math.Max(0f, _selfBuffCooldownRemaining - delta);
            _attackAnimRemaining = Math.Max(0f, _attackAnimRemaining - delta);

            UpdateTarget();

            bool attacked = false;
            switch (_state)
            {
                case AiState.Idle:
                    attacked = UpdateIdle();
                    break;
                case AiState.Chase:
                    attacked = UpdateChase();
                    break;
            }
            UpdateLocomotionAnimation(attacked);
        }

        private void ResolveSkillIds()
        {
            var abilities = _enemy.Abilities;
            if (abilities == null || abilities.Count == 0) return;
            _primarySkillId = abilities[0];
            for (int i = 1; i < abilities.Count; i++)
            {
                var inst = _enemy.SkillSystem?.GetSkill(abilities[i]);
                if (inst?.Def == null) continue;
                if (inst.Def.TargetingType == "Self" && inst.Def.DeliveryType == "Instant")
                {
                    // 首个匹配即胜出,后续 Self+Instant 技能不再覆盖
                    _selfBuffSkillId = abilities[i];
                    // 冷却取自技能数据,改 .tres 即生效;Cooldown <= 0 时保留默认回退值
                    if (inst.Def.Cooldown > 0f) _selfBuffCooldown = inst.Def.Cooldown;
                    break;
                }
            }
        }

        /// <summary>目标获取/失效(脱战距离外/已死亡视为失效;死亡按 DamageService 死亡集合判定)</summary>
        private void UpdateTarget()
        {
            if (_target != null)
            {
                bool invalid = !GodotObject.IsInstanceValid(_target) || _target.IsQueuedForDeletion()
                    || _target.GlobalPosition.DistanceTo(Entity.GlobalPosition) > _behavior.EffectiveDeaggroRange
                    || (_target is IDamageable dead && DamageService.Instance.IsDead(dead));
                if (invalid) _target = null;
            }
            if (_target == null)
            {
                var found = EntityService.Instance.Nearest(FactionType.Player, Entity.GlobalPosition, 1, _behavior.AggroRange);
                if (found.Count > 0) _target = found[0];
            }
        }

        private bool UpdateIdle()
        {
            if (_target != null)
            {
                _state = AiState.Chase;
                return false;
            }
            if (_behavior.PatrolRadius > 0f && _movement != null)
            {
                // 仅按时间门控:到达后原地驻留,直到重选目标时刻再取新目的地
                if (TimeService.Instance.Now < _patrolRetargetAt) return false;
                _home ??= Entity.GlobalPosition;
                var offset = new Vector2(
                    RandomService.Instance.Range(-_behavior.PatrolRadius, _behavior.PatrolRadius),
                    RandomService.Instance.Range(-_behavior.PatrolRadius, _behavior.PatrolRadius));
                _movement.MoveToPosition(_home.Value + offset, 8f);
                _patrolRetargetAt = (float)TimeService.Instance.Now + 2f + (float)RandomService.Instance.NextDouble() * 2f;
            }
            else
            {
                _movement?.Stop();
            }
            return false;
        }

        /// <summary>Chase:走位 + 攻击;返回是否施放了主攻技能</summary>
        private bool UpdateChase()
        {
            if (_target == null)
            {
                _state = AiState.Idle;
                _movement?.Stop();
                return false;
            }

            var toTarget = _target.GlobalPosition - Entity.GlobalPosition;
            float dist = toTarget.Length();
            var dir = dist > 0.001f ? toTarget / dist : Vector2.Right;

            TryCastSelfBuff();
            bool attacked = TryAttack(dist, dir);

            if (_movement != null)
            {
                if (_behavior.PreferredRange > 0f)
                {
                    if (dist < _behavior.PreferredRange - KiteHysteresis)
                        _movement.Move(-dir); // 后撤保持距离
                    else if (dist > _behavior.PreferredRange + KiteHysteresis)
                        _movement.MoveTowards(_target.GlobalPosition);
                    else
                        _movement.Stop();
                }
                else
                {
                    if (dist > _behavior.AttackRange * 0.8f)
                        _movement.MoveTowards(_target.GlobalPosition);
                    else
                        _movement.Stop();
                }
            }
            return attacked;
        }

        private bool TryAttack(float dist, Vector2 dir)
        {
            if (_primarySkillId == null || _attackCooldownRemaining > 0f) return false;
            if (dist > _behavior.AttackRange) return false;

            var request = new SkillCastRequest(_primarySkillId, direction: dir,
                targetPosition: _target.GlobalPosition, targetNode: _target);
            if (_enemy.SkillSystem?.RequestCast(request) != CastResult.Success) return false;

            _attackCooldownRemaining = _behavior.AttackCooldown;
            return true;
        }

        private void TryCastSelfBuff()
        {
            if (_selfBuffSkillId == null || _selfBuffCooldownRemaining > 0f) return;
            if (_enemy.SkillSystem?.RequestCast(new SkillCastRequest(_selfBuffSkillId)) != CastResult.Success) return;
            _selfBuffCooldownRemaining = _selfBuffCooldown;
        }

        private void UpdateLocomotionAnimation(bool attacked)
        {
            if (_animation == null) return;
            if (attacked && _animation.HasAnimation("attack1"))
            {
                // 施放成功:按动画时长进入攻击保持,期间压制走/待机
                _attackAnimRemaining = _animation.GetAnimationLength("attack1");
                _animation.Play("attack1", true);
                return;
            }
            if (_attackAnimRemaining > 0f)
            {
                // 攻击动画保持中:forcePlay:false,同动画重复调用不会重启
                _animation.Play("attack1");
                return;
            }
            bool moving = _movement != null && _movement.IsMoving;
            if (moving && _animation.HasAnimation("walk")) _animation.Play("walk");
            else if (!moving && _animation.HasAnimation("idle")) _animation.Play("idle");
        }
    }
}
