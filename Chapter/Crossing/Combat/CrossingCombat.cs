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
    void Hurt(float n,Danger source=Danger.Strike)
    {
        if (a.immune > 0 || a.hp <= 0) return;
        if (a.dashTime > .08f)
        {
            if (!a.perfect) { a.perfect = true; a.dodges++;if(Wears(4))a.parryUntil=a.time+4;TideRefund(); if(Linked(config.Links[2])){a.sweeps=config.Links[2].Hits;a.sweepTimer=0;} if(Wears(3))a.thunder=true; Charge(8); a.counter=1.6f; a.attack=0; Pop(3,a.p,90); Sound(6); Flash(a.p, 26, Jade, L("完美闪避")); }
            return;
        }
        if (a.dashTime > 0) return;
        if(training&&lessonLive){lessonHit=true;return;}
        float incoming=n*(1+GazeRate(0))*Threat.Damage*(a.boss&&source!=Danger.Gate?Rules.BossPressure:1);
        n=MathF.Round(incoming*(1-IncomingGuard(source)),2);
        float absorb=Math.Min(n,Math.Min(a.barrierHp,Stat("barrier")));
        a.parryUntil=0;
        if(Wears(5))a.rootAt=a.time+4;
        a.shielded+=absorb;a.barrierHp-=absorb;
        n-=absorb;
        if(absorb>0)Flash(a.p+V.Up*15,26,Jade,Word("灯盾 ","Ward ")+$"−{absorb:0.#}");
        a.earlierDanger=a.priorDanger;a.earlierLoss=a.priorLoss;
        a.priorDanger=a.lastDanger;a.priorLoss=a.lastDamage;
        a.hitsTaken++;telemetry.Hit(a);a.lastDanger=source;a.lastDamage=n;a.lastRaw=incoming;a.lastShield=absorb;
        Impact(a.p, true, true); a.hp = Math.Max(0,a.hp-n); a.hurt = 0; a.immune = .34f; if(n>0)Flash(a.p, 12, Red, $"-{n:0.#}"); Sound(1);
    }
    void Charge(float n){if(a.burst>0)return;float total=a.charge+n*(1+Stat("charge_gain"));a.overflow+=Math.Max(0,total-100);a.charge=Math.Min(100,total);}
    void Hit(Mob m, float n, bool direct = false,bool automatic=false,Element element=Element.Plain,bool snapshot=false,float bonus=0,LaunchStats launch=null)
    {
        if (m.hp <= 0) return;
        bool crit = direct && RandomSource.NextDouble() < (launch?.Crit??CritChance);
        if(direct&&element==Element.Plain&&telemetry.Source!="env")ApplyBleed(m,n);
        if(snapshot)n=m.Combat.Damage(n,1,false,1);
        else if(telemetry.Source!="env"&&element!=Element.Plain)n*=(element==Element.Rift&&launch!=null?launch.Rift:TypeScale(element))*ReactHit(m,element);
        if(!snapshot&&telemetry.Source!="env")n=m.Combat.Damage(n,(launch?.Power??HitPower)*TargetFactor(m,bonus,launch),crit,launch?.CritPower??Stat("crit_power"));
        if(direct&&!automatic&&m.hp>n&&(Reaction(3)||Stat("wood_edge")>0)&&a.time>=m.nextSeed){
            m.nextSeed=a.time+Rules.SeedInterval;
            if(++m.sprouts>=3){
                m.sprouts=0;
                if(Reaction(3)){
                    m.bloomUntil=a.time+Rules.MarkSeconds;
                    Flash(m.p,14,Gold,Word("生纹 · 踏焰","Bloom · dash"));
                }else{
                    a.mp=Math.Min(100,a.mp+Rules.SeedMana);
                    Flash(m.p,12,Jade,Word("三击回灵","Triple hit")+" +"+Rules.SeedMana.ToString("0.##"));
                }
            }
        }
        if(direct&&!automatic)Drain(Math.Min(n,m.hp));
        if(telemetry.Source!="env"&&telemetry.Source!="fire")telemetry.Meter(Math.Min(n,m.hp),a.time);
        float applied=Math.Min(n,m.hp);
        if(training&&bonus>0){
            CountSignature();signatureHits++;
            float total=TargetFactor(m,bonus,launch);
            if(total>0)signatureDamage+=applied-Math.Min(m.hp,n*TargetFactor(m,0,launch)/total);
        }
        if(telemetry.Source is "env" or "fire")a.terrainTotal+=applied;
        else if(telemetry.Source=="skill")a.spellTotal+=applied;
        else a.weaponTotal+=applied;
        m.hp -= n; m.flash = .09f;
        if (direct || m.hp <= 0) Impact(m.p, crit || m.hp <= 0 || n >= 25, direct, crit || n>=25 || Heavy(m)&&m.hp<=0, element);
        if ((!training||a.boss) && direct && !Heavy(m)) m.kick = a.p.DirectionTo(m.p) * (crit ? 185 : 96);
        Flash(m.p, 4, crit ? Gold : TypeInk(element), ((int)n).ToString()+(crit?"!":""));
        if (direct&&!automatic)
        {
            if (a.regen <= 0) { a.regen = Rules.StrikeDelay; Charge(crit ? Rules.CriticalCharge : Rules.StrikeCharge); a.mp = Math.Min(100, a.mp + Rules.StrikeMana); }
            if (a.lightning <= 0 && Has(3))
            {
                a.lightning = 2;
                foreach (var target in a.mobs.Where(x => x != m && x.hp > 0 && x.p.DistanceTo(m.p) < 125).Take(2 + (int)EquippedValue("extra_chain")))
                {
                    Flash(m.p, 0, Jade, "", target.p); Hit(target, PowerOf(3),element:Element.Shock);
                }
            }
            if (EmitHit(m, element)) return;
        }
        if (m.hp > 0 || training || m.rehearsal) return;
        telemetry.Kill();
        if (!Boss(m) && (Elite(m) || a.kills == 0 || RandomSource.NextDouble() < .18f)) Drop(m.p); a.kills++; kills.Publish(new Slain(m.id,m.p)); if (Elite(m)) Charge(12); else if (a.killCharge++ < 5) Charge(1); Flash(m.p, 15, Gold);
        if (!a.boss)
        {
            if (!a.first) { KillReward(m.p,100); a.first = true; }
            else {
                // Keep ordinary kills rewarding after the chapter's initial XP pool runs out.
                int gain=Math.Min(Math.Max(1,a.pool),config.Actors[m.k].XpReward);
                KillReward(m.p,gain);
                a.pool=Math.Max(0,a.pool-gain);
            }
            // Build pieces are operation rewards: elites drop weapons, objectives drop gear. Ordinary kills only pay resources.
            if(config.Actors[m.k].Role=="elite"){
                WinChallenge(m.p);
                ArmDrop(m.p,unchecked(a.seed+m.id*6719));
            }
            if(m.id==a.hunter){SealDrop(m);a.coin+=15;return;}
            if(Elite(m)){a.coin+=15;Say(Word("重甲破碎 · 兵器落地","Armor broken · weapon dropped"));}
        }
    }
    void PayEnvironment(int slain){
        if(slain<=0||training||a.boss)return;
        if(a.time>a.terrainTime)a.terrainChain=0;
        int before=a.terrainChain;
        a.terrainKills+=slain;a.terrainChain+=slain;a.terrainTime=a.time+Rules.RouteWindow;
        int combos=a.terrainChain/Rules.BonusKills-before/Rules.BonusKills;
        int coins=slain*Rules.EnvironmentCoin+combos*Rules.EnvironmentBonus;
        a.coin+=coins;Charge(slain*Rules.EnvironmentCharge);
        if(combos>0){
            Cue(3,1.4f,-4);
            Say(Word($"借势 ×{a.terrainChain} · 连杀额外旧币 +",$"Terrain ×{a.terrainChain} · bonus +")+(combos*Rules.EnvironmentBonus));
        }
    }
    void Shoot(V p, V dir, int k, float damage, float speed = 235)
    {
        a.shots.Add(new() { p = p, v = dir * speed, kind = k, dmg = damage, life = k == 1 ? .85f : 1.6f, castId=currentCast });
    }
    void Area(V p, float r, float n, bool direct = false,bool automatic=false,Element element=Element.Plain,bool poisonBlade=false)
    {
        Flash(p, r, Gold);
        foreach (var m in a.mobs) if (m.p.DistanceTo(p) < r + (Boss(m) ? 25 : 6)) {
            Hit(m,n,direct,automatic,element);
            if(poisonBlade)ApplyPoison(m,n*Rules.BladePoison);
        }
    }
    void Attack(bool heavy)
    {
        string mod=a.arm?.Weapon==a.weapon?a.arm.Signature:"";
        bool gun = Ranged;
        if (heavy) { if (a.special > 0){Denied(Word("武器技冷却中","Weapon cooling down"));return;} a.special = EquippedWeapon.SpecialCooldown; }
        else
        {
            if (a.attack > 0) return;
            a.attack=AttackInterval();
        }
        BeginCast();
        bool finisher=false;
        if(!gun && !heavy) {
            a.cadence=.86f;
            a.beat=(a.beat+1)%3;
            finisher=a.beat==0;
        }
        weaponTime=.18f;weaponDir=a.aim;isThird=finisher;isShot=gun||heavy;
        swing = a.aim; actionTime = finisher?.29f:.24f;
        if(a.counter>0) Riposte();
        if(finisher) {
            Pop(0,a.p+swing*9,138,swing.Angle()+Mathf.Pi,.27f);
            BreakAt(a.p,57);
        }
        Pop(gun ? 1 : 0, a.p + swing * (gun ? 22 : 20), gun ? 33 : a.wide ? 116 : 90, swing.Angle(), .24f);
        if(heavy)Cue(1,.74f);else if(gun)Cue(1,1.55f,-3);else Sound(0);
        if (!gun && !heavy) BreakAt(a.p + a.aim * 28, 26);
        if (gun || heavy)
        {
            int volleyId=++a.volleyId;
            var launch=new LaunchStats(CritChance,Stat("crit_power"),HitPower,Stat("elite"),Stat("execute"),Stat("breach"),TypeScale(Element.Rift));
            var arm = a.arm?.Weapon == a.weapon ? a.arm : null;
            EmitCast(heavy, heavy || EquippedWeapon.Pierce);
            bool pierce = heavy || EquippedWeapon.Pierce || volleyPierce;
            int count=heavy?EquippedWeapon.SpecialShots:EquippedWeapon.Shots;
            if(mod=="scatter.0"||mod=="ring.1"&&heavy)CountSignature();
            for(int j=0;j<count;j++){
                float angle=(j-(count-1)*.5f)*EquippedWeapon.Arc*(mod=="scatter.0"?.65f:mod=="ring.1"?.5f:1);
                Shoot(a.p,a.aim.Rotated(angle),pierce?3:0,(1+EquippedValue("shot_bonus"))*WeaponPower*(heavy?EquippedWeapon.SpecialDamage:EquippedWeapon.Damage),EquippedWeapon.Speed);
                var shot=a.shots[^1];shot.breaker=heavy;shot.coated=EquippedWeapon.Pattern=="bow"&&a.coatedBow;
                shot.launch=launch;shot.signature=mod;shot.armEpoch=a.armEpoch;shot.volleyId=volleyId;shot.weaponId=EquippedWeapon.Id;shot.technique=EquippedWeapon.Technique;
                if (arm != null)
                {
                    shot.forgeStage = arm.Forge / 3;
                    if (shot.forgeStage > 0) shot.evolution = EvolutionOf(arm);
                    if (heavy) shot.imprint = arm.Imprint;
                }
                if(heavy&&EquippedWeapon.Pattern=="blade"&&a.beat==0&&a.cadence>0){shot.dmg*=1+shot.technique;a.cadence=0;}shot.slow=heavy?EquippedWeapon.Slow:0;
                shot.life=heavy?EquippedWeapon.SpecialLife:EquippedWeapon.Life;
                if(heavy&&mod=="blade.0"&&j==0)SplitRays(shot,shot.p,shot.life*shot.v.Length()*.7f,18,.3f);
            }
            if(heavy && Wears(2)){
                foreach(float side in new[]{-Rules.TwinAngle,Rules.TwinAngle})Shoot(a.p,a.aim.Rotated(side),3,WeaponPower*EquippedWeapon.SpecialDamage*Rules.TwinDamage,EquippedWeapon.Speed);
            }
        }
        else
        {
            float r = (Reach+(finisher?11:0))*(mod=="pike.0"?1.15f:mod=="ring.0"&&finisher?1.3f:1);
            bool InSwing(Mob target){
                var offset=target.p-a.p;
                return target.hp>0&&offset.Length()<r+(Boss(target)?24:0)&&(EquippedWeapon.Mode=="sweep"||offset.Length()<20||
                    offset.Normalized().Dot(a.aim)>(EquippedWeapon.Mode=="thrust"?.91f:finisher?-.45f:.35f));
            }
            if(mod=="pike.0"||mod=="ring.0"&&finisher)CountSignature();
            var targets=a.mobs.Where(InSwing).ToList();
            if(mod=="pike.1")targets=targets.OrderBy(t=>(t.p-a.p).Dot(a.aim)).ThenBy(t=>t.id).ToList();
            bool punish=mod=="hammer.1"&&a.time<a.punishUntil;
            a.punishUntil=0;
            bool evolved = false;

            foreach (var m in targets)
            {
                V d = m.p - a.p;
                if(m.hp>0)
                {
                    float tip=EquippedWeapon.Mode=="thrust"&&d.Length()>=Reach*.7f?1+EquippedWeapon.Technique:1;
                    float bonus=mod=="blade.1"&&finisher&&targets.Count==1?.3f:
                        mod=="pike.1"&&targets[0]!=m?.25f:punish&&a.punishTarget==m.id?.45f:0;
                    Hit(m, (1+EquippedValue("melee_bonus"))*WeaponPower*EquippedWeapon.Damage*tip*(finisher?Rules.Finisher:1f), true,bonus:bonus);
                    if(!heavy)ReleaseEmber(m.p);
                    if ((finisher && EquippedWeapon.Pattern == "blade") || tip > 1)
                    {
                        ResolveCombo(m, EquippedWeapon.Id);
                        if (!evolved && a.arm?.Weapon == a.weapon && a.arm.Forge >= 3)
                        {
                            ApplyEvolution(m, EvolutionOf(a.arm), a.arm.Forge / 3, WeaponPower * EquippedWeapon.Damage);
                            evolved = true;
                        }
                    }
                    if((!training||a.boss) && finisher && !Heavy(m)) m.kick=a.p.DirectionTo(m.p)*205;
                    if ((!training||a.boss) && !Heavy(m)) m.p += a.aim * 6;
                }
            }
        }
        a.requestAuto=true;
    }
    // A pre-dual-slot save may keep its existing automatic cast until switched to manual or replaced.
    bool CanAuto(Customization.CrossingCatalog.Cast c)=>c!=null&&(c.Form is "arc" or "area" or "heal"||c==Secondary&&a.autoMode is 0 or 1);
    string AutoHint(Customization.CrossingCatalog.Cast c)=>!CanAuto(c)||a.autoMode==2?Word("手动施放 · ","Manual · ")+KeyName(5):c.Form=="heal"
        ?Word("攻击时生命不高于 ","On attack at HP ≤ ")+Percent(Rules.AutoHealAt)+Word(" 自动治疗"," · auto heal")
        :a.autoMode==1?Word("积极施放 · 不预留灵力","Aggressive · no MP reserve"):Word("攻击或施放主技时自动触发 · 预留主技灵力","Auto on attack or main cast · saves MP for main");
    void AutoCast(){
        var cast=Secondary;
        if(!CanAuto(cast)||queued==Intent.Secondary||a.autoMode==2||cast==null||a.e>0||a.hp<=0||a.mp<SkillCost(cast)+(a.autoMode==1?0:SkillCost(Primary)))return;
        var plan=Plan(cast);
        if(plan.Requires.Contains("hp_missing")){
            if(a.hp>a.max*Rules.AutoHealAt)return;
            Skill(true,a.p);return;
        }
        float reach=plan.Reach switch{
            "area"=>SkillArea(cast),
            "range"=>cast.Range,"projectile"=>Math.Min(Rules.AutoRange,cast.Speed*.85f),_=>Rules.AutoRange
        };
        Mob nearest=null;
        foreach(var m in a.mobs){
            float d=m.p.DistanceTo(a.p);
            if(m.hp<=0||d>=reach||InVillage&&!map.Line(a.p,m.p,1))continue;
            nearest=m;reach=d;
        }
        if(nearest!=null)Skill(true,nearest.p);
    }
    void Skill(bool second,V? autoTarget=null)
    {
        var cast=second?Secondary:Primary;
        if(cast==null){Denied(L("未习得"));return;}
        if((second?a.e:a.q)>0){Denied(Word("冷却中","Cooling down"));return;}
        var data=cast.Data;
        var plan=Plan(cast);
        float cost=SkillCost(cast), cooldown=SkillCooldown(cast);
        if(plan.Requires.Contains("enemy_in_range")&&!a.mobs.Any(m=>m.hp>0&&m.p.DistanceTo(a.p)<SkillArea(cast)&&(!InVillage||map.Line(a.p,m.p,1)))){
            Denied(Word("未找到雷击目标","No lightning target"));return;
        }
        if(plan.Requires.Contains("hp_missing")&&(!training||a.boss) && a.hp>=a.max){Denied(L("生命已满"));return;}
        if (a.mp < cost) { Denied(L("灵力不足 · 普攻回灵")); return; }
        if(!autoTarget.HasValue){
            if(!testing)AimNow();
            actionTime=.24f;swing=a.aim;
        }
        V direction=autoTarget.HasValue&&autoTarget.Value!=a.p?a.p.DirectionTo(autoTarget.Value):a.aim;
        Pop(3,a.p,66);a.mp-=cost;CastCue(cast.Id);Awaken(cast);BeginCast();
        timers.StartCooldown(second?"E":"Q",cooldown);
        if(second) a.e=cooldown; else a.q=cooldown;
        RunSkillBlocks(cast,autoTarget.HasValue,direction,autoTarget);
        if(!autoTarget.HasValue||a.comboUntil<=a.time)PrimeCombo(cast.Id);
        if(!second)a.requestAuto=true;else if(!autoTarget.HasValue)a.requestAuto=false;
    }
    void PlayerTick(float dt)
    {
        float step = dt * (a.burst > 0 ? 1.5f : 1);
        if ((a.chargeWindow -= dt) <= 0) { a.chargeWindow = 1; a.killCharge = 0; }
        a.time += dt; a.hurt += dt; Sustain(dt); a.mp = Math.Min(100, a.mp + dt * Stat("mana_regen"));
        a.attack -= dt; a.special -= dt; timers.Advance(step);
        if(a.artLocks.Count>0)foreach(var id in a.artLocks.Keys.ToArray()){a.artLocks[id]-=step;if(a.artLocks[id]<=0)a.artLocks.Remove(id);}
        a.q=timers.Remaining("Q"); a.e=timers.Remaining("E"); a.immune -= dt; a.haste -= dt; a.burst -= dt; a.dashTime -= dt;
        a.lightning -= dt; a.regen -= dt; a.trail -= dt;
        if (a.rolls < 2 && (a.roll -= dt) <= 0) { a.rolls++; a.roll = DodgeTime; }
        V dir = Movement();
        walking = dir.LengthSquared() > .01f;
        a.standing=walking||a.dashTime>0?0:a.standing+dt;
        if (walking) facing = dir;
        V aim = GetLocalMousePosition() + cam - a.p;
        if (aim.Length() > 1) a.aim = aim.Normalized(); if (!walking) facing = a.aim;
        V previous=a.p;
        a.p += a.dashTime > 0 ? a.dash * dt * EquippedValue("dash_speed",380) : dir * dt * config.Actors[a.hero].Stats["speed"] * (1+Stat("move"));
        a.p = a.p.Clamp(a.boss ? new(25, 65) : new(64, 145), a.boss ? new(615, 315) : SizeMap - new V(64, 103));
        if(InVillage) a.p=map.Travel(previous,a.p,9,out _);
        EmitDashClose();
        EmitDashThrough();
        FlushIntent(dt);ResolveBuild(dt);
        if (!consumedLeft && !OnSkills && a.dashTime <= 0 && Input.IsMouseButtonPressed(MouseButton.Left) && !testing) Attack(false);
        if(a.requestAuto){a.requestAuto=false;AutoCast();}
        if (a.wind && a.haste > 0 && a.trail <= 0 && a.zones.Any(z => z.kind == 1 && z.p.DistanceTo(a.p) < z.r))
        {
            a.trail = .32f; a.zones.Add(new() { kind = 1, t = 2, r = 24, p = a.p });
        }
        if ((a.auto -= dt) <= 0)
        {
            a.auto = 1;
            if (Has(4)) Area(a.p, 55, PowerOf(4));
            if (Has(15) && ((int)a.time) % 4 == 0) Area(a.p, 108, PowerOf(15));
            if (Has(8)) foreach (var m in a.mobs) if (a.p.DistanceTo(m.p) < 120) m.slow = Math.Max(m.slow,PowerOf(8));
            if (Has(7) && a.mobs.Count > 0) Shoot(a.p, a.p.DirectionTo(a.mobs.MinBy(m => m.p.DistanceTo(a.p)).p), 0, PowerOf(7));
        }
    }
    void ReleaseEmber(V point){
        if(a.emberUntil<=a.time)return;
        a.emberUntil=0;
        Flash(point,42,Gold);
        telemetry.Via("skill",()=>Area(point,42,a.emberPower,false,false,Element.Ember));
    }
    void SpellBlast(Shot s){
        telemetry.Via("skill",()=>{
            Flash(s.p,s.radius,Gold);
            foreach(var m in a.mobs){
                if(m.hp<=0||m.p.DistanceTo(s.p)>=s.radius+(Boss(m)?25:6))continue;
                bool repeat=s.volleyId>0&&m.lastBlast==s.volleyId;
                m.lastBlast=s.volleyId;
                if(s.gather){
                    bool ready=s.firstTarget>=0&&s.firstTarget!=m.id;
                    foreach(var sibling in a.shots.Where(x=>x.fan&&x.volleyId==s.volleyId)){
                        sibling.firstTarget=m.id;
                        if(ready)sibling.gather=false;
                    }
                    if(ready){a.emberUntil=a.time+4;a.emberPower=s.dmg*.5f;Flash(a.p,22,Gold,Word("聚焰","Ember"));}
                }
                FanHit(s,m,repeat);
            }
        });
    }
    void Recall(Shot s){
        Pop(2,s.p,105);SpellBlast(s);
        var r=config.Links[1];
        if((!s.fan&&Has(1))){Arc(s.p,Focused?1:r.Hits+(Wide?2:0),r.Radius,r.Damage*(Linked(r)?1:.55f)*(Focused?1.6f:1));Cue(5,1.42f,-3);}
        s.life=.95f;s.back=true;s.v=s.p.DirectionTo(a.p)*240;
        Emit(ShotEvent("on_projectile_return",s));
    }
    void Projectiles(float dt)
    {
        foreach(var mob in a.mobs)if(mob.hp>0&&(mob.bleedTime>0||mob.venom?.Count>0))TickPoison(mob,dt);
        for (int i = a.shots.Count - 1; i >= 0; i--)
        {
            var s = a.shots[i];
            V start=s.p,end=start+s.v*dt;
            V Closest(V target)=>start==end?end:Geometry2D.GetClosestPointToSegment(target,start,end);
            if(InVillage && !map.Line(s.p,end,2)){
                V stop=map.Travel(s.p,end,2,out _);
                if(s.kind!=2) BreakAt(stop,10);
                Pop(1,stop,18);
                if(s.kind==1 && (!s.fan&&Has(1)) && !s.back){
                    s.p=stop;Recall(s);continue;
                }
                FinishProjectile(s);a.shots.RemoveAt(i); continue;
            }
            s.p=end; s.life -= dt; if (s.kind != 2) BreakAt(s.p, 6);
            if (s.kind == 2)
            {
                if (Closest(a.p).DistanceTo(a.p) < 13) { Hurt(s.dmg,s.bone?Danger.Bone:Danger.Arrow); s.life = 0; }
            }
            else
            {
                foreach (var m in a.mobs)
                {
                    if(m.hp<=0)continue;
                    V impact=Closest(m.p);
                    if(m.p.DistanceTo(impact)>(Boss(m)?35:14))continue;
                    if(s.kind==1&&(!(!s.fan&&Has(1))||s.back))s.p=impact;
                    if (s.kind == 1)
                    {
                        if((!s.fan&&Has(1)) && !s.back){
                            if(s.struck.Add(m.id))telemetry.Via("skill",()=>FanHit(s,m,false));
                            continue;
                        }
                        Pop(2, s.p, s.radius*2); SpellBlast(s);
                        if(Has(0)&&!s.trailMade){
                            a.zones.Add(new() { kind = 1, p = s.p, r = 45, t = PowerOf(0) + EquippedValue("fire_seconds") });
                            if(s.fan)foreach(var sibling in a.shots)if(sibling.fan&&sibling.volleyId==s.volleyId)sibling.trailMade=true;
                        }
                    }
                    else
                    {
                        if (s.kind == 3 && !s.struck.Add(m.id)) continue;
                        var pattern = WeaponPattern(s.weaponId);
                        bool interrupted=s.breaker && (m.k==kindRunner||Heavy(m)) && m.wind>0;
                        bool marked=m.fracture>a.time;
                        if(interrupted) {
                            if(Boss(m))FinishVow(0);
                            m.wind=0; a.interrupts++;m.stagger=Math.Max(m.stagger,Rules.StaggerSeconds+Stat("earth_edge"));
                            if(pattern=="hammer")m.stagger+=s.technique;
                            m.fracture=a.time+Rules.MarkSeconds; m.follow=0;
                            Charge(8); Pop(3,m.p,95); Sound(7);
                            Flash(m.p+V.Up*21,0,Jade,L("破势"));
                        }
                        if(s.slow>0)m.slow=Math.Max(m.slow,s.slow);
                        if(s.volleyId!=m.lastVolley){m.lastVolley=s.volleyId;m.volleyHits=0;}
                        m.volleyHits++;
                        float bonus=SignatureBonus(s,m,interrupted,marked);
                        float power=s.dmg;
                        if(pattern=="scatter"&&m.volleyHits>2)power*=s.technique;
                        if(pattern=="rifle"&&s.breaker&&m.fracture>a.time)power*=1+s.technique;
                        if(!s.coated&&pattern=="bow"&&s.struck.Count>1)power*=1+Math.Min(3,s.struck.Count-1)*s.technique;
                        volleyFirst=Ranged&&s.volleyId!=0&&m.volleyHits==1?m:null;hitSource=s.breaker?"weapon_special":"weapon_basic";
                        Hit(m,power,pattern!="scatter"||m.volleyHits==1,element:s.breaker&&m.fracture>a.time?Element.Rift:Element.Plain,bonus:bonus,launch:s.launch);
                        if(!s.breaker&&s.weaponId!=null)ReleaseEmber(m.p);
                        if(s.coated)ApplyPoison(m,power*Rules.BowPoison);
                        bool signature = pattern switch
                        {
                            "rifle" or "hammer" => s.breaker,
                            "scatter" => m.volleyHits == 2,
                            "bow" => s.struck.Count >= 2 || s.breaker,
                            _ => false
                        };
                        if (signature && s.volleyId > a.comboVolley) ResolveCombo(m, s.weaponId);
                        ResolveShotEffects(s, m, signature);
                        AfterSignature(s,m,interrupted,impact);
                        if (s.kind == 3) continue;
                    }
                    s.life = 0; break;
                }
                if (s.kind == 1 && (!s.fan&&Has(1)) && !s.back && s.life <= 0)
                {
                    Recall(s);
                }
            }
            if (s.life <= 0){FinishProjectile(s);a.shots.RemoveAt(i);}
        }
        // Damage feedback must not suppress burning or multiply it across overlapping pools.
        foreach(var m in a.mobs)m.burnCd=Math.Max(0,m.burnCd-dt);
        for (int i = a.zones.Count - 1; i >= 0; i--)
        {
            var z = a.zones[i]; z.t -= dt;
            if (z.kind == 1)
            {
                int burned=0;
                telemetry.Via("fire",()=>{
                    foreach(var m in a.mobs){
                        if(m.hp<=0 || m.burnCd>0 || m.p.DistanceTo(z.p)>=z.r)continue;
                        m.burnCd=.095f;
                        Hit(m,4,element:Element.Ember);if(m.hp<=0&&!m.rehearsal)burned++;
                    }
                });
                PayEnvironment(burned);
            }
            else if(z.kind==5 && z.t<=0){
                if(z.followHero)z.p=a.p;
                Pop(2,z.p,z.r*2);telemetry.Via("skill",()=>Area(z.p,z.r,z.power,!z.followHero&&!z.comboBlast,z.automatic,z.element,z.poisonBlade));
            }
            else if(z.kind==6 && z.t<=0){
                Sound(7);
                if(Math.Abs(a.p.Y-z.p.Y)>z.r)Hurt(z.power,Danger.Crosscut);
                else if(a.dashTime<=0){if(a.boss&&a.mobs.Count>0)a.mobs[0].stagger=Math.Max(a.mobs[0].stagger,1.1f);FinishVow(2);TideRefund();if(a.gaze==2){a.barrierHp=Math.Min(Stat("barrier"),a.barrierHp+2*a.gazeRank);Flash(a.p,24,Jade,Word("石心 · 护盾","Stone ward"));}}
            }
            else if(z.kind==7&&z.t<=0){
                Sound(7);Pop(2,z.p,z.r*2);
                if(z.p.DistanceTo(a.p)<=z.r)Hurt(z.power,Danger.Echo);
                else if(a.boss&&a.mobs.Count>0&&a.mobs[0].hp>0){
                    var boss=a.mobs[0];boss.stagger=Math.Max(boss.stagger,!Ranged&&boss.p.DistanceTo(a.p)>Reach?1.25f:.72f);
                    FinishVow(1);
                    if(a.gaze==1){a.mp=Math.Min(100,a.mp+5*a.gazeRank);Flash(a.p,24,Jade,Word("听潮 · 回灵","Undertow"));}
                    Flash(boss.p+V.Up*26,0,Jade,Word("露隙","Opening"));Charge(6);
                }
            }
            else if(z.kind==4 && z.t<=0){
                Pop(2,z.p,z.r*2);Sound(7);Flash(z.p,z.r,Red);
                if(z.p.DistanceTo(a.p)<=z.r)Hurt(20,Danger.Rupture);
            }
            else if (z.t <= 0)
            {
                Sound(7);
                bool Inside(V p) => Math.Abs(p.X - z.p.X) < z.r && (a.boss || Math.Abs(p.Y - z.p.Y) < 105);
                if (Inside(a.p)) Hurt(20,Danger.Gate);
                int crushed=0;
                if(a.boss&&(z.kind==2&&a.guardPhase==0||z.kind==3&&a.gaze==0)&&a.mobs.Count>0&&Inside(a.mobs[0].p)&&!Inside(a.p)){
                    var target=a.mobs[0];target.wind=0;target.stagger=Math.Max(target.stagger,Rules.StaggerSeconds);
                    Flash(target.p,56,Jade,Word("闸碎骨甲","Gate break"));
                }
                if(!a.boss&&z.relayGate&&(a.mobs.Count(m=>m.hp>0&&Inside(m.p))>=Rules.BonusKills||a.mobs.Any(m=>m.hp>0&&Elite(m)&&m.wind>0&&Inside(m.p))))WinChallenge(z.p);
                telemetry.Via("env",()=>{
                    foreach (var m in a.mobs) if (m.hp>0 && !Boss(m) && Inside(m.p)) { Hit(m, 100); if(m.hp<=0&&!m.rehearsal)crushed++; }
                });
                PayEnvironment(crushed);
                if(z.relayGate)OfferRetry(1);
            }
            if (z.t <= 0) a.zones.RemoveAt(i);
        }
    }
    void ClearBossThreats(){
        // Preserve player projectiles, fire and delayed spells across phase changes.
        a.track=0;
        a.shots.RemoveAll(s=>s.kind==2);
        a.zones.RemoveAll(z=>z.kind is 2 or 3 or 4 or 7);
    }
    void Enemies(float dt)
    {
        for (int i = a.mobs.Count - 1; i >= 0; i--)
        {
            var m = a.mobs[i];
            if (m.hp <= 0) continue;
            V d = a.p - m.p; float dist = d.Length(); int k = m.k;
            if(m.rehearsal&&a.time>=m.expires){m.hp=0;continue;}
            var enemy=config.Actors[k];
            m.follow -= dt;
            if(m.slow>0&&m.stagger>0&&m.thaw<=a.time&&Stat("water_edge")>0){m.stagger+=Stat("water_edge");m.thaw=a.time+Rules.ThawDelay;}
            if(m.stagger>0) { m.stagger-=dt; m.flash-=dt; continue; }
            if (m.rush > 0)
            {
                float distance = Math.Min(m.rush, dt * (k == kindRunner ? 300 : 390));
                V start = m.p;
                m.p = (start + m.dir * distance).Clamp(a.boss ? new V(40, 88) : V.One * 20, a.boss ? new V(600, 285) : SizeMap - V.One * 20);
                if(InVillage){
                    m.p=map.Travel(start,m.p,8,out bool stopped);
                    if(stopped){m.rush=0;if(!m.contacted&&Elite(m)){m.stagger=Math.Max(m.stagger,Rules.StaggerSeconds);Flash(m.p,24,Jade,Word("撞墙 · 破势","Wall stagger"));}}
                }
                if (!m.contacted && start != m.p && Geometry2D.GetClosestPointToSegment(a.p, start, m.p).DistanceTo(a.p) < (Boss(m) ? 29 : 16))
                {
                    Hurt(enemy.Stats["damage"],Danger.Rush); m.contacted = true;
                }
                m.rush -= distance;
                if (m.rush <= 0 || start == m.p) { m.rush = 0; Pop(1, m.p, 36); m.follow = .14f; }
                continue;
            }
            if (!Heavy(m) && m.kick.LengthSquared() > 1)
            {
                m.p = (m.p + m.kick * dt).Clamp(V.One * 12, (a.boss ? Center * 2 : SizeMap) - V.One * 12);
                m.kick = m.kick.MoveToward(V.Zero, dt * 1100);
            }
            m.slow -= dt; m.cd -= dt*Threat.Rate; m.flash -= dt;
            if (m.guard && m.p.DistanceTo(a.loc[Site("shrine")]) > 130) { m.p += m.p.DirectionTo(a.loc[Site("shrine")]) * dt * 60; continue; }
            if (m.guard && dist > 180) continue;
            if (Boss(m))
            {
                if(m.volley>0){VolleyTick(m,dt);continue;}
                if(a.guardPhase==1&&m.hp<=m.max*Rules.BossFinalAt&&m.wind<=0){
                    a.guardPhase=2;a.bossTurn=1;ClearBossThreats();
                    PhaseCue(.84f);StartCross(m);continue;
                }
                if(a.zones.Any(z=>z.kind==6))continue;
                if((a.rupture-=dt*Threat.Rate)<=0){
                    a.rupture=a.guardPhase==0?2.85f:2.4f;
                    if(ScheduleWarning(new Zone{kind=4,p=a.p,r=43+Depth*2,t=.85f}))Cue(5,.55f,-5);
                }
                if (m.hp < m.max * .60f && a.guardPhase == 0)
                {
                    a.guardPhase = 1; a.bossTurn=1; a.rupture=3; ClearBossThreats(); m.cd = 1.5f; m.wind = 0; Say(L("百骸 · 破壳")); PhaseCue(.68f);
                }
                if (m.cd <= 0 && !(a.guardPhase>=1 && a.bossTurn%4==1 && a.zones.Any(z=>z.kind is 2 or 3 or 4 or 7)))
                {
                    int turn = a.bossTurn++ % 4;
                    m.cd=a.guardPhase==2?Rules.BossLastTempo:enemy.Interval*(a.guardPhase==1?2.65f/3.5f:1);
                    if(a.guardPhase==2&&turn==0){ClearBossThreats();StartCross(m);continue;}
                    if (turn % 2 == 0)
                    {
                        int lane = Math.Clamp((int)(a.p.X / 214), 0, 2);
                        GateSequence(lane,a.guardPhase>=1||Depth>=3);
                        if (a.mirror&&a.gaze<=0) { a.track = 2.55f; m.cd += 1.5f; }
                    }
                    else if(turn==1 && a.guardPhase>=1){
                        StartVolley(m);continue;
                    }
                    else if (turn == 1&&a.bossTurn>2)
                    {
                        for (int j = 0; j < 4 && a.mobs.Count < 13; j++) Spawn(Depth>=4 && j%2==0?kindArcher:kindHusk, new(120 + j * 118, 75));
                    }
                    else { m.dir = d.Normalized(); m.wind = enemy.Wind; }
                }
                if (a.track > 0 && (a.track -= dt) <= 0) ScheduleWarning(new Zone{kind=3,p=a.p,t=1.3f,r=38});
                if (m.wind <= 0 && dist > enemy.Reach) m.p += d.Normalized() * dt * Threat.Pace * enemy.Stats["speed"];
            }
            if (m.wind > 0)
            {
                m.wind -= dt; if (m.wind <= 0) m.follow = .16f;
                if (m.wind <= 0)
                {
                    if (k == kindArcher) Shoot(m.p, m.dir, 2, enemy.Stats["damage"], 165);
                    else if (k == kindBloater) { if (dist < 52) Hurt(enemy.Stats["damage"],Danger.Blast); Flash(m.p, 52, TypeInk(Element.Poison)); m.hp = 0; }
                    else if (k == kindRunner || Heavy(m))
                    {
                        m.rush = k == kindRunner ? 82 : 165; m.contacted = false; m.kick = V.Zero;
                    }
                    else if (dist < 34) Hurt(enemy.Stats["damage"]);
                }
                continue;
            }
            if (Boss(m)) continue;
            float reach = enemy.Reach;
            bool obstructed=InVillage && !map.Line(m.p,a.p,7);
            if (!obstructed && dist < reach && m.cd <= 0)
            {
                if((k==kindRunner||Elite(m)) && a.mobs.Count(x=>x!=m&&x.hp>0&&(x.k==kindRunner||Elite(x))&&(x.wind>0||x.rush>0))>=(Depth>=2?2:1)){
                    m.cd=.24f;continue;
                }
                m.wind=enemy.Wind;m.dir=k==kindArcher?ArcherAim(m,a.p):d.Normalized();m.cd=enemy.Interval;
                if(k==kindRunner||Elite(m))SignalAttack(m.p,k==kindRunner?1.23f:.78f);
            }
            else if(k==kindArcher && !obstructed && dist<92 && !a.boss){
                m.p=map.Travel(m.p,m.p-d.Normalized()*dt*enemy.Stats["speed"]*.68f,8,out _);
            }
            else if (obstructed || dist > reach * .78f)
            {
                V move = (obstructed?Pursuit(m.p):d.Normalized()) * Threat.Pace * enemy.Stats["speed"] * (m.slow > 0 ? .5f : 1);
                if(k==kindRunner && !obstructed && dist>105 && dist<220 && a.mobs.Any(x=>Elite(x) && x.hp>0 && x.p.DistanceTo(m.p)<104))
                    move=move.Rotated(m.id%2==0?.58f:-.58f);
                V origin=m.p;
                for (int j = 0; j < a.mobs.Count; j++)
                {
                    V sep = origin - a.mobs[j].p;
                    if (i != j && sep.LengthSquared() < 290) move += sep.Normalized() * 36;
                }
                m.p += move * dt;
            }
        }
    }
}
