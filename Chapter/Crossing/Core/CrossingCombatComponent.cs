using System;
using Godot;
using Skills;
namespace Components;

public sealed class CrossingCombatComponent : LogicComponent
{
    // Local gameplay time advances only in combat. Paused menus and previews cannot consume cooldown.
    Core.TimeService time;
    CooldownService cooldowns;
    ISkillOwner Owner => (ISkillOwner)Entity;
    public override void Start()
    {
        base.Start();
        if(Entity.Type!=Entities.EntityType.Player) return;
        time=new();
        cooldowns = new CooldownService(time);
    }
    public void ResetPracticeTimers()=>cooldowns.Clear(Owner);
    public void Advance(float dt) => time.Tick(dt);
    public float Remaining(string id) => cooldowns.Remaining(Owner,id);
    public void StartCooldown(string id,float seconds) => cooldowns.Start(Owner,id,seconds);
    public float Dealt, MaxHit; public int Hits, Crits;
    public float Damage(float baseDamage,float multiplier,bool critical,float critPower)
    {
        var dealt=baseDamage*multiplier*(critical?critPower:1);
        Dealt+=dealt; Hits++; if(critical)Crits++; MaxHit=Math.Max(MaxHit,dealt);
        return dealt;
    }
    public override void Cleanup() => cooldowns?.Clear(Owner);
}
