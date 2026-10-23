using Godot;
using System;
using StateMachine;
using Characters;
using Logs;
using Components;
using Skills;

namespace StateMachine.PlayerStates
{
    /// <summary>
    /// 攻击状态（Attack）。
    /// 播放攻击动画，处理攻击逻辑，持续一段时间后返回合适状态。
    /// </summary>
    public class AttackState : State
    {
        private Player _player;
        private double _elapsed = 0.0;
        private const double ATTACK_DURATION = 0.4; // 攻击持续时间（秒）
        private bool _hasAttacked = false;

        public AttackState(Node owner) : base(owner) 
        {
            _player = owner as Player;
        }

        public override void Enter()
        {
            Logger2.Debug("AttackState.Enter: 进入攻击状态");
            
            _elapsed = 0.0;
            _hasAttacked = false;
            
            // 播放攻击动画
            if (_player?.AnimationComponent != null)
            {
                _player.AnimationComponent.Play("attack1", true); // 强制播放
            }
            
            // 执行攻击逻辑
            ExecuteAttack();
        }
        
        /// <summary>
        /// 执行攻击逻辑:消费攻击请求并施放首选技能(失败仅记 Debug 不崩)
        /// </summary>
        private void ExecuteAttack()
        {
            if (_player == null) return;
            
            _hasAttacked = true;

            if (!_player.ConsumeAttackRequest(out var direction, out var targetPosition))
            {
                Logger2.Debug("AttackState: 无攻击请求,跳过施放");
                return;
            }

            var skills = _player.SkillSystem?.GetAllSkills();
            if (skills == null || skills.Length == 0)
            {
                Logger2.Debug("AttackState: 未学习任何技能");
                return;
            }

            // 首选技能 = 装配列表第一项(原型期 FireBallSkill)
            Logger2.Info("AttackState: requesting cast skill={0} dir={1}", skills[0].SkillId, direction);
            var result = _player.SkillSystem.RequestCast(
                new SkillCastRequest(skills[0].SkillId, direction, targetPosition));
            Logger2.Info("AttackState: cast result={0} skill={1}", result, skills[0].SkillId);
            if (result != CastResult.Success)
            {
                Logger2.Debug("AttackState: 技能施放失败 {0} - {1}", skills[0].SkillId, result);
            }
        }

        public override void Exit()
        {
            Logger2.Debug("AttackState.Exit: 退出攻击状态");
            _hasAttacked = false;
        }

        public override void Update(double delta)
        {
            if (_player == null) return;
            
            _elapsed += delta;
            
            // 攻击结束后检查是否应该转换到其他状态
            if (_elapsed >= ATTACK_DURATION)
            {
                // 检查是否有移动输入
                if (_player.InputComponent?.IsMoving == true)
                {
                    GetStateMachine()?.ChangeState("Move");
                }
                else
                {
                    GetStateMachine()?.ChangeState("Idle");
                }
            }
        }

        /// <summary>
        /// 获取状态机引用
        /// </summary>
        private StateMachine GetStateMachine()
        {
            return _player?.StateManager?.StateMachine;
        }
    }
}