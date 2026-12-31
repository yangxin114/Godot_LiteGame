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
        a.hitsTaken++;phaseHits[Phase()]++;a.lastDanger=source;a.lastDamage=n;a.lastRaw=incoming;a.lastShield=absorb;
        Impact(a.p, true, true); a.hp = Math.Max(0,a.hp-n); a.hurt = 0; a.immune = .34f; if(n>0)Flash(a.p, 12, Red, $"-{n:0.#}"); Sound(1);
    }
    void Charge(float n){if(a.burst>0)return;float total=a.charge+n*(1+Stat("charge_gain"));a.overflow+=Math.Max(0,total-100);a.charge=Math.Min(100,total);}
    void Hit(Mob m, float n, bool direct = false,bool automatic=false)
    {
        if (m.hp <= 0) return;
        bool crit = direct && RandomSource.NextDouble() < CritChance;
        if(via!="env")n=m.Combat.Damage(n,HitPower*TargetFactor(m),crit,Stat("crit_power"));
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
        if(via!="env"&&via!="fire")Meter(Math.Min(n,m.hp));
        float applied=Math.Min(n,m.hp);
        if(via is "env" or "fire")a.terrainTotal+=applied;
        else if(via=="skill")a.spellTotal+=applied;
        else a.weaponTotal+=applied;
        m.hp -= n; m.flash = .09f;
        if (direct || m.hp <= 0) Impact(m.p, crit || m.hp <= 0 || n >= 25, direct, crit || n>=25 || m.k>=6&&m.hp<=0);
        if ((!training||a.boss) && direct && m.k < 6) m.kick = a.p.DirectionTo(m.p) * (crit ? 185 : 96);
        Flash(m.p, 4, crit ? Gold : Paper, ((int)n).ToString());
        if (direct&&!automatic)
        {
            if (a.regen <= 0) { a.regen = Rules.StrikeDelay; Charge(crit ? Rules.CriticalCharge : Rules.StrikeCharge); a.mp = Math.Min(100, a.mp + Rules.StrikeMana); }
            if (a.lightning <= 0 && Has(3))
            {
                a.lightning = 2;
                foreach (var target in a.mobs.Where(x => x != m && x.hp > 0 && x.p.DistanceTo(m.p) < 125).Take(2 + (int)EquippedValue("extra_chain")))
                {
                    Flash(m.p, 0, Jade, "", target.p); Hit(target, PowerOf(3));
                }
            }
            if (a.hero == 1 && !Ranged && ++a.combo >= 3) { a.combo = 0; Shoot(a.p, a.aim, 3, 14, 295); }
            if (a.hero == 0 && (a.burst > 0 || a.combo > 0)) { a.combo = 0; if(m.hp>0) { Hit(m, 8); Flash(m.p, 18, Jade); return; } }
        }
        if (m.hp > 0 || training || m.rehearsal) return;
        sourceKills[via=="skill"?1:via is "env" or "fire"?2:0]++;
        if (m.k != 7 && (m.k == 6 || a.kills == 0 || RandomSource.NextDouble() < .18f)) Drop(m.p); a.kills++; kills.Publish(new Slain(m.id,m.p)); if (m.k == 6) Charge(12); else if (a.killCharge++ < 5) Charge(1); Flash(m.p, 15, Gold);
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
            if(m.k==6){a.coin+=15;Say(Word("重甲破碎 · 兵器落地","Armor broken · weapon dropped"));}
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
        a.shots.Add(new() { p = p, v = dir * speed, kind = k, dmg = damage, life = k == 1 ? .85f : 1.6f });
    }
    void Area(V p, float r, float n, bool direct = false,bool automatic=false)
    {
        Flash(p, r, Gold);
        foreach (var m in a.mobs) if (m.p.DistanceTo(p) < r + (m.k == 7 ? 25 : 6)) Hit(m, n, direct,automatic);
    }
    void Attack(bool heavy)
    {
        bool gun = Ranged;
        if (heavy) { if (a.special > 0){Denied(Word("武器技冷却中","Weapon cooling down"));return;} a.special = EquippedWeapon.SpecialCooldown; }
        else
        {
            if (a.attack > 0) return;
            a.attack=AttackInterval();
        }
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
            bool pierce = heavy || EquippedWeapon.Pierce || a.hero == 1 && (a.burst > 0 || a.combo >= 3);
            if (pierce) a.combo = 0;
            int count=heavy?EquippedWeapon.SpecialShots:EquippedWeapon.Shots;
            for(int j=0;j<count;j++){
                float angle=(j-(count-1)*.5f)*EquippedWeapon.Arc;
                Shoot(a.p,a.aim.Rotated(angle),pierce?3:0,WeaponPower*(heavy?EquippedWeapon.SpecialDamage:EquippedWeapon.Damage),EquippedWeapon.Speed);
                var shot=a.shots[^1];shot.breaker=heavy;
                shot.volleyId=volleyId;shot.weaponId=EquippedWeapon.Id;shot.technique=EquippedWeapon.Technique;
                if(heavy&&shot.weaponId=="blade"&&a.beat==0&&a.cadence>0){shot.dmg*=1+shot.technique;a.cadence=0;}shot.slow=heavy?EquippedWeapon.Slow:0;
                shot.life=heavy?EquippedWeapon.SpecialLife:EquippedWeapon.Life;
            }
            if(heavy && Wears(2)){
                foreach(float side in new[]{-Rules.TwinAngle,Rules.TwinAngle})Shoot(a.p,a.aim.Rotated(side),3,WeaponPower*EquippedWeapon.SpecialDamage*Rules.TwinDamage,EquippedWeapon.Speed);
            }
        }
        else
        {
            float r = Reach+(finisher?11:0);

            foreach (var m in a.mobs)
            {
                V d = m.p - a.p;
                if (d.Length() < r + (m.k == 7 ? 24 : 0) && (EquippedWeapon.Mode=="sweep" || d.Length()<20 || d.Normalized().Dot(a.aim)>(EquippedWeapon.Mode=="thrust"?.91f:finisher?-.45f:.35f)))
                {
                    float tip=EquippedWeapon.Mode=="thrust"&&d.Length()>=Reach*.7f?1+EquippedWeapon.Technique:1;
                    Hit(m, WeaponPower*EquippedWeapon.Damage*tip*(finisher?Rules.Finisher:1f), true);
                    if(finisher&&EquippedWeapon.Id=="blade"||tip>1)ResolveCombo(m,EquippedWeapon.Id);
                    if((!training||a.boss) && finisher && m.k<6) m.kick=a.p.DirectionTo(m.p)*205;
                    if ((!training||a.boss) && m.k < 6) m.p += a.aim * 6;
                }
            }
        }
        AutoCast();
    }
    string AutoHint(Customization.CrossingCatalog.Cast c)=>a.autoMode==2?Word("副技已暂停","Auto paused"):c.Form=="heal"
        ?Word("攻击时生命不高于 ","On attack at HP ≤ ")+Percent(Rules.AutoHealAt)+Word(" 自动治疗"," · auto heal")
        :a.autoMode==1?Word("积极施放 · 不预留灵力","Aggressive · no MP reserve"):Word("攻击或施放主技时自动触发 · 预留主技灵力","Auto on attack or main cast · saves MP for main");
    void AutoCast(){
        var cast=Secondary;
        if(a.autoMode==2||cast==null||a.e>0||a.hp<=0||a.mp<SkillCost(cast)+(a.autoMode==1?0:SkillCost(Primary)))return;
        if(cast.Form=="heal"){
            if((!training||a.boss)&&a.hp>a.max*Rules.AutoHealAt)return;
            Skill(true,a.p);return;
        }
        float reach=cast.Form switch{
            "arc" or "area" or "frost"=>SkillArea(cast),
            "rain"=>cast.Range,"projectile"=>Math.Min(Rules.AutoRange,cast.Speed*.85f),_=>Rules.AutoRange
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
        float cost=SkillCost(cast), cooldown=SkillCooldown(cast);
        if(cast.Form=="arc"&&!a.mobs.Any(m=>m.hp>0&&m.p.DistanceTo(a.p)<SkillArea(cast)&&(!InVillage||map.Line(a.p,m.p,1)))){
            Denied(Word("未找到雷击目标","No lightning target"));return;
        }
        if((!training||a.boss) && cast.Form=="heal" && a.hp>=a.max){Denied(L("生命已满"));return;}
        if (a.mp < cost) { Denied(L("灵力不足 · 普攻回灵")); return; }
        if(!autoTarget.HasValue){
            if(!testing)AimNow();
            actionTime=.24f;swing=a.aim;
        }
        V direction=autoTarget.HasValue&&autoTarget.Value!=a.p?a.p.DirectionTo(autoTarget.Value):a.aim;
        Pop(3,a.p,66);a.mp-=cost;CastCue(cast.Id);Awaken(cast);
        timers.StartCooldown(second?"E":"Q",cooldown);
        if(second) a.e=cooldown; else a.q=cooldown;
        bool pact=School(cast,true)==2;
        switch(cast.Form)
        {
            case "speed": if(pact&&a.rolls<2)a.rolls++;a.haste=StepTime(cast); a.speedBonus=HasteValue(cast); break;
            case "heal": Heal(HealValue(cast));if(pact)a.barrierHp=Math.Min(Stat("barrier"),a.barrierHp+HealValue(cast)*.35f);break;
            case "arc":
                var solo=pact?a.mobs.Where(m=>m.hp>0&&a.p.DistanceTo(m.p)<SkillArea(cast)&&(!InVillage||map.Line(a.p,m.p,1))).Take(2).ToArray():Array.Empty<Mob>();
                Arc(a.p,ArcCount(cast),SkillArea(cast),SkillBase(cast),true,second);
                if(solo.Length==1&&solo[0].hp>0)Via("skill",()=>Hit(solo[0],SkillBase(cast)*.5f));
                break;
            case "frost":
                foreach(var m in a.mobs)if(m.hp>0&&m.p.DistanceTo(a.p)<SkillArea(cast)){
                    m.slow=Math.Max(m.slow,cast.Duration+ShapeTime(cast));
                    if(pact&&m.k<6&&m.wind<=0&&m.rush<=0)m.stagger=Math.Max(m.stagger,.8f);
                    if(!second)ConsumeFrost(m);
                }
                Flash(a.p,SkillArea(cast),Jade);Via("skill",()=>Area(a.p,SkillArea(cast),SkillBase(cast),true,second));break;
            case "rain":
                V target=a.p+a.aim*130;
                if(autoTarget.HasValue)target=autoTarget.Value;
                else if(!testing)target=a.p+(GetLocalMousePosition()+cam-a.p).LimitLength(cast.Range);
                for(int j=0;j<Waves(cast);j++){
                    bool focus=pact&&j==Waves(cast)-1;
                    a.zones.Add(new Zone{kind=5,automatic=second,p=target,t=cast.Delay+cast.Interval*j,r=SkillArea(cast)*(focus?.65f:1),power=SkillBase(cast)*(focus?2:1)});
                }
                break;
            case "area": if(pact)a.zones.Add(new Zone{kind=5,p=a.p,t=.5f,r=SkillArea(cast),power=SkillBase(cast)*.65f,followHero=true});Via("skill",()=>Area(a.p,SkillArea(cast),SkillBase(cast),true,second)); break;
            case "projectile":
                int castId=++a.volleyId;
                for(int i=0;i<Shots(cast);i++)
                {
                    Shoot(a.p,direction.Rotated(cast.Spread*(i-(Shots(cast)-1)*.5f)),1,SkillBase(cast),cast.Speed);
                    a.shots[^1].volleyId=castId;a.shots[^1].radius=SkillArea(cast);a.shots[^1].automatic=second;
                }
                break;
        }
        PrimeCombo(cast.Id);
        if(!second)AutoCast();
    }
    void PlayerTick(float dt)
    {
        float step = dt * (a.burst > 0 ? 1.5f : 1);
        if ((a.chargeWindow -= dt) <= 0) { a.chargeWindow = 1; a.killCharge = 0; }
        a.time += dt; a.hurt += dt; Sustain(dt); a.mp = Math.Min(100, a.mp + dt * Stat("mana_regen"));
        a.attack -= dt; a.special -= dt; timers.Advance(step); a.q=timers.Remaining("Q"); a.e=timers.Remaining("E"); a.immune -= dt; a.haste -= dt; a.burst -= dt; a.dashTime -= dt;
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
        if (a.dashTime > 0 && a.mobs.Any(m => a.p.DistanceTo(m.p) < 23) && a.hero == 0) a.combo = 1;
        FlushIntent(dt);ResolveBuild(dt);
        if (!consumedLeft && !OnSkills && a.dashTime <= 0 && Input.IsMouseButtonPressed(MouseButton.Left) && !testing) Attack(false);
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
    void SpellBlast(Shot s){
        Via("skill",()=>{
            Flash(s.p,s.radius,Gold);
            foreach(var m in a.mobs){
                if(m.hp<=0||m.p.DistanceTo(s.p)>=s.radius+(m.k==7?25:6))continue;
                bool repeat=s.volleyId>0&&m.lastBlast==s.volleyId;
                m.lastBlast=s.volleyId;
                Hit(m,s.dmg*(repeat?Rules.RepeatBlast:1),true,s.automatic||repeat);
            }
        });
    }
    void Recall(Shot s){
        Pop(2,s.p,105);SpellBlast(s);
        var r=config.Links[1];
        if(Has(1)){Arc(s.p,Focused?1:r.Hits+(Wide?2:0),r.Radius,r.Damage*(Linked(r)?1:.55f)*(Focused?1.6f:1));Cue(5,1.42f,-3);}
        s.life=.95f;s.back=true;s.v=s.p.DirectionTo(a.p)*240;
    }
    void Projectiles(float dt)
    {
        for (int i = a.shots.Count - 1; i >= 0; i--)
        {
            var s = a.shots[i];
            V start=s.p,end=start+s.v*dt;
            V Closest(V target)=>start==end?end:Geometry2D.GetClosestPointToSegment(target,start,end);
            if(InVillage && !map.Line(s.p,end,2)){
                V stop=map.Travel(s.p,end,2,out _);
                if(s.kind!=2) BreakAt(stop,10);
                Pop(1,stop,18);
                if(s.kind==1 && Has(1) && !s.back){
                    s.p=stop;Recall(s);continue;
                }
                a.shots.RemoveAt(i); continue;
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
                    if(m.p.DistanceTo(impact)>(m.k==7?35:14))continue;
                    if(s.kind==1&&(!Has(1)||s.back))s.p=impact;
                    if (s.kind == 1)
                    {
                        if(Has(1) && !s.back){
                            if(s.struck.Add(m.id))Via("skill",()=>Hit(m,s.dmg,true,s.automatic));
                            continue;
                        }
                        Pop(2, s.p, s.radius*2); SpellBlast(s);
                        if (Has(0)) a.zones.Add(new() { kind = 1, p = s.p, r = 45, t = PowerOf(0) + EquippedValue("fire_seconds") });
                    }
                    else
                    {
                        if (s.kind == 3 && !s.struck.Add(m.id)) continue;
                        if(s.breaker && m.k is 3 or 6 or 7 && m.wind>0) {
                            if(m.k==7)FinishVow(0);
                            m.wind=0; a.interrupts++;m.stagger=Math.Max(m.stagger,Rules.StaggerSeconds+Stat("earth_edge"));
                            if(s.weaponId=="hammer")m.stagger+=s.technique;
                            m.fracture=a.time+Rules.MarkSeconds; m.follow=0;
                            Charge(8); Pop(3,m.p,95); Sound(7);
                            Flash(m.p+V.Up*21,0,Jade,L("破势"));
                        }
                        if(s.slow>0)m.slow=Math.Max(m.slow,s.slow);
                        if(s.volleyId!=m.lastVolley){m.lastVolley=s.volleyId;m.volleyHits=0;}
                        m.volleyHits++;
                        float power=s.dmg;
                        if(s.weaponId=="scatter"&&m.volleyHits>2)power*=s.technique;
                        if(s.weaponId=="rifle"&&s.breaker&&m.fracture>a.time)power*=1+s.technique;
                        if(s.weaponId=="bow"&&s.struck.Count>1)power*=1+Math.Min(3,s.struck.Count-1)*s.technique;
                        Hit(m,power,s.weaponId!="scatter"||m.volleyHits==1);
                        if(s.volleyId>a.comboVolley&&(s.weaponId switch{
                            "rifle" or "hammer"=>s.breaker, "scatter"=>m.volleyHits==2, "bow"=>s.struck.Count>=2||s.breaker, _=>false
                        }))ResolveCombo(m,s.weaponId);
                        if(a.hero==1&&Ranged&&s.volleyId!=0&&m.volleyHits==1)a.combo++;
                        if (s.kind == 3) continue;
                    }
                    s.life = 0; break;
                }
                if (s.kind == 1 && Has(1) && !s.back && s.life <= 0)
                {
                    Recall(s);
                }
            }
            if (s.life <= 0) a.shots.RemoveAt(i);
        }
        // Damage feedback must not suppress burning or multiply it across overlapping pools.
        foreach(var m in a.mobs)m.burnCd=Math.Max(0,m.burnCd-dt);
        for (int i = a.zones.Count - 1; i >= 0; i--)
        {
            var z = a.zones[i]; z.t -= dt;
            if (z.kind == 1)
            {
                int burned=0;
                Via("fire",()=>{
                    foreach(var m in a.mobs){
                        if(m.hp<=0 || m.burnCd>0 || m.p.DistanceTo(z.p)>=z.r)continue;
                        m.burnCd=.095f;
                        Hit(m,4);if(m.hp<=0&&!m.rehearsal)burned++;
                    }
                });
                PayEnvironment(burned);
            }
            else if(z.kind==5 && z.t<=0){
                if(z.followHero)z.p=a.p;
                Pop(2,z.p,z.r*2);Via("skill",()=>Area(z.p,z.r,z.power,!z.followHero&&!z.comboBlast,z.automatic));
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
                if(!a.boss&&z.relayGate&&(a.mobs.Count(m=>m.hp>0&&Inside(m.p))>=Rules.BonusKills||a.mobs.Any(m=>m.hp>0&&m.k==6&&m.wind>0&&Inside(m.p))))WinChallenge(z.p);
                Via("env",()=>{
                    foreach (var m in a.mobs) if (m.hp>0 && m.k != 7 && Inside(m.p)) { Hit(m, 100); if(m.hp<=0&&!m.rehearsal)crushed++; }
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
                float distance = Math.Min(m.rush, dt * (k == 3 ? 300 : 390));
                V start = m.p;
                m.p = (start + m.dir * distance).Clamp(a.boss ? new V(40, 88) : V.One * 20, a.boss ? new V(600, 285) : SizeMap - V.One * 20);
                if(InVillage){
                    m.p=map.Travel(start,m.p,8,out bool stopped);
                    if(stopped){m.rush=0;if(!m.contacted&&k==6){m.stagger=Math.Max(m.stagger,Rules.StaggerSeconds);Flash(m.p,24,Jade,Word("撞墙 · 破势","Wall stagger"));}}
                }
                if (!m.contacted && start != m.p && Geometry2D.GetClosestPointToSegment(a.p, start, m.p).DistanceTo(a.p) < (k == 7 ? 29 : 16))
                {
                    Hurt(enemy.Stats["damage"],Danger.Rush); m.contacted = true;
                }
                m.rush -= distance;
                if (m.rush <= 0 || start == m.p) { m.rush = 0; Pop(1, m.p, 36); m.follow = .14f; }
                continue;
            }
            if (m.k < 6 && m.kick.LengthSquared() > 1)
            {
                m.p = (m.p + m.kick * dt).Clamp(V.One * 12, (a.boss ? Center * 2 : SizeMap) - V.One * 12);
                m.kick = m.kick.MoveToward(V.Zero, dt * 1100);
            }
            m.slow -= dt; m.cd -= dt*Threat.Rate; m.flash -= dt;
            if (m.guard && m.p.DistanceTo(a.loc[2]) > 130) { m.p += m.p.DirectionTo(a.loc[2]) * dt * 60; continue; }
            if (m.guard && dist > 180) continue;
            if (k == 7)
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
                        for (int j = 0; j < 4 && a.mobs.Count < 13; j++) Spawn(Depth>=4 && j%2==0?4:2, new(120 + j * 118, 75));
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
                    if (k == 4) Shoot(m.p, m.dir, 2, enemy.Stats["damage"], 165);
                    else if (k == 5) { if (dist < 52) Hurt(enemy.Stats["damage"],Danger.Blast); Flash(m.p, 52, Red); m.hp = 0; }
                    else if (k is 3 or 6 or 7)
                    {
                        m.rush = k == 3 ? 82 : 165; m.contacted = false; m.kick = V.Zero;
                    }
                    else if (dist < 34) Hurt(enemy.Stats["damage"]);
                }
                continue;
            }
            if (k == 7) continue;
            float reach = enemy.Reach;
            bool obstructed=InVillage && !map.Line(m.p,a.p,7);
            if (!obstructed && dist < reach && m.cd <= 0)
            {
                if(k is 3 or 6 && a.mobs.Count(x=>x!=m&&x.hp>0&&x.k is 3 or 6&&(x.wind>0||x.rush>0))>=(Depth>=2?2:1)){
                    m.cd=.24f;continue;
                }
                m.wind=enemy.Wind;m.dir=k==4?ArcherAim(m,a.p):d.Normalized();m.cd=enemy.Interval;
                if(k is 3 or 6)SignalAttack(m.p,k==3?1.23f:.78f);
            }
            else if(k==4 && !obstructed && dist<92 && !a.boss){
                m.p=map.Travel(m.p,m.p-d.Normalized()*dt*enemy.Stats["speed"]*.68f,8,out _);
            }
            else if (obstructed || dist > reach * .78f)
            {
                V move = (obstructed?Pursuit(m.p):d.Normalized()) * Threat.Pace * enemy.Stats["speed"] * (m.slow > 0 ? .5f : 1);
                if(k==3 && !obstructed && dist>105 && dist<220 && a.mobs.Any(x=>x.k==6 && x.hp>0 && x.p.DistanceTo(m.p)<104))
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
