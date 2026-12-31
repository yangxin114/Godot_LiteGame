using Godot;
using System;
using System.Linq;
using V=Godot.Vector2;

public partial class Crossing
{
    void CheckReview()
    {
        if(!testing || PathSlot==Slot)throw new Exception("test isolation");
        var previous=defaults.Take(11).ToArray();
        previous[4]=Key.B;previous[8]=Key.I;
        var migrated=NormalizeKeys(previous);
        if(!migrated.Take(11).SequenceEqual(previous) || migrated.Distinct().Count()!=defaults.Length)
            throw new Exception("legacy bindings");
        chosenTide=0;Begin();ClearEnemies();
        a.special=.08f;
        RequestAction(Intent.Heavy);
        if(a.shots.Count>0)throw new Exception("cast before cooldown");
        PlayerTick(.04f);PlayerTick(.04f);PlayerTick(.04f);
        if(a.shots.Count(s=>s.breaker)!=1 || queued!=Intent.None)throw new Exception("buffered heavy");
        a.special=.09f;RequestAction(Intent.Heavy);OpenGear();
        if(queued!=Intent.None)throw new Exception("buffer leaked to menu");
        screen=gearReturn;
        a.perks[11]=1;a.mp=100;Skill(true);
        if(a.e!=0 || a.mp!=100)throw new Exception("full health spent mana");
        a.hp=57;Skill(true);
        if(a.e<=0 || a.hp<=57)throw new Exception("heal rejected");
        foreach(var perk in config.Perks)
            if(string.IsNullOrEmpty(ChoiceDetail(perk.Index)))throw new Exception("empty choice");
        Begin();ClearEnemies();
        ScatterGear(a.p,77);a.drops[0].age=1;
        CycleLoot();
        if(lootPin==null || !CollectGear() || HasRoute)throw new Exception("loot tracking");
        a.boss=true;a.p=new V(120,160);a.perks[1]=1;
        for(int i=1;i<=2;i++){
            Spawn(2,a.p+V.Right*(40*i));a.mobs[^1].hp=1000;
        }
        Shoot(a.p,V.Right,1,5,200);
        for(int j=0;j<13;j++)Projectiles(.04f);
        if(a.mobs.Any(m=>m.Combat.Hits!=1))throw new Exception("outbound pierce");
        for(int j=0;j<10;j++)Projectiles(.04f);
        if(!a.shots.Any(s=>s.back))throw new Exception("recall");
        a.hp=8;Hurt(20,Danger.Gate);
        if(a.lastDanger!=Danger.Gate || a.lastDamage!=20 || a.hp!=0)throw new Exception("death attribution");
        End(false);int lamps=profile.lamps, deaths=profile.deaths;
        RetryRun(Depth);
        if(a.hp!=a.max || profile.lamps!=lamps || a.hitsTaken!=0)throw new Exception("retry");
        End(false,true);
        if(profile.deaths!=deaths)throw new Exception("retirement counted as death");
        GD.Print("BUFFER HEAL LOOT RECALL RECAP RETRY PASS");

        Begin();a.coin=123;Save();a.coin=124;Save();
        System.IO.File.WriteAllText(SavePath,"{");
        RestoreProfile();
        if(profile.active?.coin!=123 || !damagedPrimary)throw new Exception("backup recovery");
        Begin(true);
        if(a.coin!=123 || !System.IO.File.Exists(SavePath+".damaged") || ReadProfile(SavePath)?.active?.coin!=123)
            throw new Exception("repair");
        GD.Print("SAVE RECOVERY PASS");
    }
}
