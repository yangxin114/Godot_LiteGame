using System;
using Godot;
using Core;
using Entities;

namespace Scenes
{
    /// <summary>关卡出口:清波后 Unlock,玩家阵营实体进入触发 PlayerEntered(仅一次)</summary>
    public partial class ExitDoor : Area2D
    {
        /// <summary>玩家进入已解锁的出口(由 LevelManager 挂接)</summary>
        public event Action PlayerEntered;

        public bool IsUnlocked { get; private set; }

        private Sprite2D _sprite;
        private bool _entered;

        public override void _Ready()
        {
            Monitoring = false;
            CollisionLayer = PhysicsLayers.Environment; // bit0 环境
            CollisionMask = PhysicsLayers.Player;  // bit1 玩家
            _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
            if (_sprite != null)
                _sprite.Modulate = new Color(0.35f, 0.35f, 0.4f, 0.5f);
            BodyEntered += OnBodyEntered;
        }

        /// <summary>解锁出口(清波后由 LevelManager 调用)</summary>
        public void Unlock()
        {
            if (IsUnlocked) return;
            IsUnlocked = true;
            Monitoring = true;
            if (_sprite != null)
                _sprite.Modulate = new Color(0.4f, 1f, 0.6f, 0.9f);
        }

        private void OnBodyEntered(Node2D body)
        {
            if (!IsUnlocked || _entered) return;
            if (body is CharacterEntity ce && ce.Faction == FactionType.Player)
            {
                _entered = true;
                PlayerEntered?.Invoke();
            }
        }
    }
}
