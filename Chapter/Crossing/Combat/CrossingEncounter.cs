using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using V = Godot.Vector2;
using C = Godot.Color;

public partial class Crossing
{
    void StartWave()
    {
        a.wave = (a.waves == 0 ? 35 : 45) + 3;
        a.spawn = 3; PhaseCue(a.waves==0?.84f:.75f); Say(a.waves==0?Word($"引敌入闸或火带 · {Rules.RouteWindow} 秒内连斩 {Rules.BonusKills} 敌，额外旧币 +{Rules.EnvironmentBonus}",$"Gate or fire · chain {Rules.BonusKills} kills within {Rules.RouteWindow}s for +{Rules.EnvironmentBonus} coins"):L("隙潮将至 · 继续移动，无需清场"));
    }
    void Power(int i)
    {
        if(pin==i) pin=-1;
        a.done[i] = true; a.cleared++; a.coin += 12;CheckMilestones();
        if (KindOf(i) == "shrine") { a.shield = true; a.wind = Has(0) && Has(6); }
        if (a.cleared <= 2) { a.earned++; Earn(100); }
        else { Heal(25); Say(L("备用电源接通 · 恢复生命")); }
        ScatterGear(a.loc[i],a.seed+i);
        if (a.wave <= 0 && a.rest <= 0 && a.waves < Math.Min(2, a.cleared)) StartWave();
        Save();
    }
    void Interact()
    {
        int i = near;
        if (!a.boss && Relay>=0) { Discharge(i); return; }
        if (i < 0 || a.boss || a.done[i]) return;
        if (KindOf(i) == "bridge" && !a.barrier) { a.barrier = true; Pop(1, a.loc[i], 65); Sound(7); }
        if (KindOf(i) == "lane" && a.zones.Any(z => z.kind == 2)) { Say(L("避开落闸后再合闸")); return; }
        if (KindOf(i) == "shrine" && a.mobs.Any(m => m.guard && m.hp > 0)) { Say(L("击败铁甲尸将 · 取得保险丝")); return; }
        if (config.IsRelay(i)) { Power(i); return; }
        if (KindOf(i) == "gate" && a.waves < 2) { Say(L("总闸需要两路供电，并守过两次怪潮")); return; }
        if (KindOf(i) is "crate" or "hunt")
        {
            var pool = config.Items.Where(item=>
                (!item.NeedsForge || profile.forge) &&
                (string.IsNullOrEmpty(item.Requires) || Has(config.PerkById[item.Requires].Index))).ToArray();
            a.stock = KindOf(i)=="crate" ? WorkshopDrop(a.seed+i).Item : pool[(int)(((uint)a.seed + (uint)i) % pool.Length)].Index;
            if(KindOf(i)=="hunt"){queued=Intent.None;a.pending=i.ToString();return;}
            ScatterGear(a.loc[i],a.seed+i,SupplyRoll(i));a.done[i]=true;Save();return;
        }
        queued=Intent.None;notice=0; a.pending = i.ToString();
    }
    void EnterBoss()
    {
        a.hunter=0;a.lantern=0; near=-1; a.drops.Clear(); a.boss = true; a.pending = ""; ClearEnemies(); a.zones.Clear(); a.shots.Clear(); fx.Clear(); ClearStage();
        Heal(Rules.GateHeal); a.p = new(320, 275); Spawn(config.Boss.Index, new(320, 110)); Camera(); PhaseCue(.61f); Save();
    }

    void Spawn(int k, V pos, bool guard = false)
    {
        float hp = config.Actors[k].Stats["hp"]*Threat.Health;
        a.mobs.Add(new() { id = ++a.serial, k = k, p = pos, hp = hp, max = hp, cd = 1, guard = guard });
        a.mobs[^1].Attach(this,false);
    }
    void Populate(float dt)
    {
        a.rest -= dt;
        if (a.wave > 0)
        {
            float old = a.wave; a.wave = Math.Max(0, a.wave - dt);
            Hunt(old);
            if ((a.waves == 1 || Depth>=2) && old > 24 && a.wave <= 24) Spawn(kindGuard, Edge());
            if (a.wave == 0)
            {
                PhaseCue(1.05f,true); a.lantern=0; a.waves++; Heal(Rules.WaveHeal); a.rest = 8; a.coin += 15; Earn(100);
                if (a.waves == 2) { Earn(a.pool); a.pool = 0; }
                if (a.waves == 1)
                {
                    var rewards = new Core.RandomService();
                    rewards.Seed(a.seed);
                    int first = rewards.RangeInt(0, config.Weapons.Length);
                    int second = rewards.RangeInt(0, config.Weapons.Length - 1);
                    if (second >= first) second++;
                    OpeningRewards(first,second);
                    Say(a.cleared >= 2
                        ? Word("兵器栏 +2 · 可免费开锋 · 8 秒后第二潮", "2 weapons · Free honing · Next wave in 8s")
                        : Word("兵器栏 +2 · 可免费开锋 · 寻找第二路电源", "2 weapons · Free honing · Find next relay"));
                }
                else Say(L("总闸开启 · 迎战百骸"));
                Save();
            }
        }
        else if (a.rest <= 0 && a.waves < Math.Min(2, a.cleared)) StartWave();
        a.spawn -= dt;
        if (a.spawn > 0 || a.waves == 2 || a.rest > 0) return;
        bool wave = a.wave > 0;
        a.spawn = (wave ? 2 : 4)/(1+.055f*Depth);
        int count = wave ? Rules.WavePack[a.waves] + Math.Min(Depth,2) : Rules.ScoutPack;
        for (int i = 0; i < count && a.mobs.Count < (wave ? Rules.WaveLimit[a.waves] : 30); i++)
        {
            int k = i % 4 == 3 ? RandomSource.RangeInt(kindRunner, a.waves > 0 ? kindGuard : kindBloater) : kindHusk;
            var point=Edge();
            if(point.DistanceTo(a.p)>185)Spawn(k,point);
        }
        int lane=Site("lane");
        if (!a.done[lane] && a.p.DistanceTo(a.loc[lane]) < 110) Gate(a.loc[lane], false);
    }
    V Edge()
    {
        for (int i = 0; i < 24; i++)
        {
            V p = a.p + V.Right.Rotated((float)RandomSource.NextDouble() * 6.28f) * 375;
            if (p.X > 8 && p.Y > 8 && p.X < 1528 && p.Y < 1144 && !new Rect2(cam - V.One * 15, new V(670, 390)).HasPoint(p) && !map.Blocked(p, 16)) return p;
        }
        return map.NearestFree(SizeMap * .5f, 16);
    }
    void Gate(V p, bool follow) => a.zones.Add(new() { kind = follow ? 3 : 2, p = p, t = 1.3f, r = follow ? 38 : 52 });
}
