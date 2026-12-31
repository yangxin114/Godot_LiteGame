using System;
using System.Linq;
using Godot;
using V=Godot.Vector2;

public partial class Crossing
{
    void CheckRewards(){
        // Mowing grants resources only: no build pieces from ordinary kills.
        Begin();ClearEnemies();a.arsenal.Clear();a.drops.Clear();
        for(int i=0;i<50;i++){Spawn(2,a.p+V.Right*40);Hit(a.mobs[^1],1000,true);}
        if(a.kills<50||a.drops.Any(d=>d.gear!=null)||a.arsenal.Count!=0)throw new Exception("kill drops");
        // Completing an objective drops one piece of gear.
        int gear=a.drops.Count(d=>d.gear!=null);Power(2);
        if(a.drops.Count(d=>d.gear!=null)!=gear+1)throw new Exception("objective drop");
        // Killing an elite drops one weapon.
        ClearEnemies();Spawn(6,a.p+V.Right*60);Hit(a.mobs[0],1e6f,true);
        if(a.drops.Count(d=>d.gear?.Weapon>=0)!=1)throw new Exception("elite weapon");
        // Fodder hp ignores recent damage; skill enemies stay at the configured value.
        Begin();ClearEnemies();
        float baseHp=config.Actors[2].Stats["hp"]*Threat.Health,skillHp=config.Actors[4].Stats["hp"]*Threat.Health;
        Spawn(2,a.p+V.Right*60);
        if(Math.Abs(a.mobs[^1].hp-baseHp)>.01f)throw new Exception("fodder base");
        Spawn(6,a.p+V.Right*200);var tank=a.mobs[^1];tank.hp=1e6f;
        for(int i=0;i<20;i++)Hit(tank,50,true);
        Spawn(2,a.p+V.Right*60);
        if(Math.Abs(a.mobs[^1].hp-baseHp)>.01f)throw new Exception("fodder scale "+a.mobs[^1].hp);
        Spawn(4,a.p+V.Right*60);
        if(Math.Abs(a.mobs[^1].hp-skillHp)>.01f)throw new Exception("skill fixed");
        // Environment kills pay extra and report multi-kills.
        Begin();ClearEnemies();a.zones.Clear();int coin=a.coin;float charge=a.charge;
        for(int i=0;i<3;i++)Spawn(2,a.p+V.Right*(20+i*8));
        a.zones.Add(new(){kind=2,relayGate=true,p=a.p+V.Right*36,r=52,t=0});Projectiles(.016f);
        if(!Proven||a.kills!=3||a.coin<coin+12||a.charge<charge+3)throw new Exception("gate reward");
        // Supply crates are not operation rewards, so they exclude elite-solving stats.
        var armor=config.Items.First(x=>x.Slot==0);
        for(int seed=0;seed<60;seed++){
            var roll=config.RollGear(seed,armor,false);
            if(roll.Affixes.Any(id=>config.AffixById[id].Stat is "breach" or "elite"))throw new Exception("crate stat");
        }
        GD.Print("REWARD SPLIT PASS");
    }
}
