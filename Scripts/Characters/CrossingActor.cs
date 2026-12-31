using Godot;
using Entities;
using Components;
using Skills;
namespace Characters;

public partial class CrossingActor : CharacterEntity, ISkillOwner
{
    public Node2D GetNode2D() => this;
    protected override void OnSetup()
    {
        CollisionLayer=CollisionMask=0;
        if(Type==EntityType.Player) AddComponent<CrossingInputComponent>();
        AddComponent<CrossingCombatComponent>();
    }
}
