using Godot;
using System;
using System.Linq;
using V=Godot.Vector2;
public partial class Crossing
{
    void CheckCombos(){
        for(int i=0;i<Trials.Length;i++){
            LoadSample(i);ToggleDuel();
            var id=EquippedWeapon.Id;var c=ComboFor(id);
            var m=a.mobs[0];m.hp=m.max=100000;
            a.aim=V.Up;m.p=a.p+a.aim*(id=="pike"?Reach*.85f:28);
            var opener=ComboSlot(c.First)?c.First:c.Second;
            bool secondary=Primary.Id!=opener;
            if(secondary){a.autoMode=2;PrimeCombo(opener);if(a.comboUntil>0)throw new Exception("paused opener");a.autoMode=0;}
            if(id=="bow"){Skill(true,m.p);if(a.comboUntil>0)throw new Exception("denied heal primed");a.hp=a.max*.25f;}
            Skill(secondary,m.p);
            if(a.comboUntil<=0)throw new Exception("cast not primed "+id);
            a.beat=2;a.attack=a.special=0;a.rolls=1;a.roll=Rules.RollTime;
            Attack(id is "rifle" or "hammer" or "bow");
            for(int f=0;f<30;f++)Projectiles(.016f);
            if(a.comboHits!=1)throw new Exception("weapon follow-up "+id);
            if(id=="scatter"&&a.roll!=Rules.RollTime-Rules.ScatterRefund)throw new Exception("scatter dodge");
            PrimeCombo(opener);
            if(a.comboUntil!=0)throw new Exception("combo cooldown "+id);
            a.time+=c.Cooldown+.01f;PrimeCombo(opener);a.time+=c.Window+.01f;ResolveCombo(m,id);
            if(a.comboHits!=1)throw new Exception("expired combo");
            var affix=config.Affixes.First(x=>x.Stat==c.StatA);
            Equip(0,Fixed(1,"fine",(affix.Id,affix.Max)));a.barrierHp=0;
            a.conserve=false;a.mp=100;PrimeCombo(opener);ResolveCombo(m,"other");
            if(a.mp!=100||a.comboHits!=1)throw new Exception("wrong weapon");
            ResolveCombo(m,id);ResolveCombo(m,id);
            if(a.mp!=100-Rules.ComboCost||a.comboHits!=2)throw new Exception("boost debit "+id);
            a.mp=0;a.time+=c.Cooldown+.01f;PrimeCombo(opener);ResolveCombo(m,id);
            if(a.mp!=0||a.comboHits!=3)throw new Exception("no MP fallback "+id);
            ToggleDuel();
        }
        LoadSample(-1);
        GD.Print("SIX CAST FOLLOWUPS BOOST COST COOLDOWN PASS");
    }
    void CheckTrialDuel(){
        profile=new Profile();Begin();
        string Snapshot()=>System.Text.Json.JsonSerializer.Serialize(profile,json);
        var baseline=Snapshot();EnterTraining();CheckCombos();
        foreach(int seed in new[]{1001,1002,1003})for(int i=0;i<Trials.Length;i++){
            LoadSample(i);ToggleDuel();
            for(int y=65;y<=315;y+=25){
                a.p=new V(320,y);a.zones.Clear();StartCross(a.mobs[0]);
                if(!WalkableWarning(a.zones.Single()))throw new Exception("cross unreachable "+y);
            }
            a.p=new V(25,65);a.zones.Clear();GateSequence(0,true);
            if(a.zones.Count==0||!WalkableWarning(a.zones[^1]))throw new Exception("corner trap");
            a.p=new V(615,315);a.zones.Clear();GateSequence(2,true);
            if(a.zones.Count==0||!WalkableWarning(a.zones[^1]))throw new Exception("opposite corner trap");
            RestartDuel();
            a.mobs[0].hp=a.mobs[0].max*.5f;DuelTick(.02f);
            if(a.guardPhase!=1)throw new Exception("duel phase II");
            a.mobs[0].hp=1;DuelTick(.02f);
            if(a.guardPhase!=2||!a.zones.Any(z=>z.kind==6))throw new Exception("duel phase III");
            a.mobs[0].hp=0;DuelTick(.02f);
            if(!duelFinished)throw new Exception("duel finish");
            RestartDuel();a.hp=0;DuelTick(.02f);
            if(!duelFinished)throw new Exception("duel defeat");
            // Stationary target at 38px. Same input policy and random seed, no free movement or artificial damage.
            RestartDuel();RandomSource.Seed(seed);
            var target=a.mobs[0];target.k=2;target.hp=target.max=100000;
            float d2=0,d8=0;
            for(int frame=1;frame<=1800;frame++){
                target.p=a.p+V.Up*38;a.aim=V.Up;
                if(a.attack<=0)Attack(false);
                if(a.special<=0)Attack(true);
                if(a.q<=0&&a.mp>=SkillCost(Primary))Skill(false,Primary.Form=="rain"?a.p+(target.p-a.p).LimitLength(Primary.Range):null);
                PlayerTick(1f/60);Projectiles(1f/60);
                if(frame==120)d2=target.max-target.hp;
                if(frame==480)d8=target.max-target.hp;
                fx.Clear();blasts.Clear();
            }
            float d30=target.max-target.hp;
            if(!(d30>d8&&d8>d2&&d2>0))throw new Exception("stalled trial "+i);
            RestartDuel();RandomSource.Seed(seed);
            target=a.mobs[0];
            for(int tick=0;tick<5400&&!duelFinished;tick++){
                var delta=target.p-a.p;
                a.aim=delta.Normalized();
                if(a.dashTime<=0){
                    if(a.special<=0&&(target.wind>0||target.cd>1.4f))Attack(true);
                    if(a.attack<=0)Attack(false);
                    if(a.q<=0&&a.mp>=SkillCost(Primary))Skill(false,Primary.Form=="rain"?a.p+(target.p-a.p).LimitLength(Primary.Range):null);
                    var lane=a.zones.FirstOrDefault(z=>z.kind==6);
                    if(lane!=null&&Math.Abs(lane.p.Y-a.p.Y)>lane.r)a.p=a.p.MoveToward(new V(a.p.X,lane.p.Y),102f/60);
                    else if(a.dashTime<=0&&(!Ranged||EquippedWeapon.Id=="scatter")&&delta.Length()>Math.Max(42,Reach*.8f))a.p=a.p.MoveToward(target.p,102f/60);
                    bool danger=a.zones.Any(z=>z.t<.13f&&(z.kind is 2 or 3?Math.Abs(z.p.X-a.p.X)<z.r:z.kind is 4 or 7&&z.p.DistanceTo(a.p)<z.r));
                    bool incoming=a.shots.Any(s=>s.kind==2&&(s.p+s.v*.1f).DistanceTo(a.p)<15)||target.rush>0&&target.p.DistanceTo(a.p)<50;
                    if((danger||incoming)&&a.rolls>0){a.aim=!Ranged&&delta.Length()>60?delta.Normalized():a.p.X>320?V.Left:V.Right;RequestAction(Intent.Dodge);}
                }
                DuelTick(1f/60);fx.Clear();blasts.Clear();
            }
            bool cleared=target.hp<=0&&a.hp>0;
            GD.Print($"TRIAL {seed} {Trials[i].Label} {d2:0} {d8:0} {d30:0} boss={target.hp:0} hp={a.hp:0} phase={a.guardPhase+1} time={a.time:0.0}");
            RestartDuel();RandomSource.Seed(seed);
            for(int frame=0;frame<5400&&!duelFinished;frame++){
                a.aim=a.p.DirectionTo(a.mobs[0].p);
                if(a.attack<=0)Attack(false);
                DuelTick(1f/60);fx.Clear();blasts.Clear();
            }
            GD.Print($"CONTROL {seed} {Trials[i].Label} active={cleared} stationary={a.mobs[0].hp<=0&&a.hp>0} took={a.hitsTaken}");
            ToggleDuel();
        }
        LoadSample(-1);LeaveTraining();
        if(Snapshot()!=baseline)throw new Exception("duel mutated expedition");
        End(false,true);GD.Print("DUEL ISOLATION ROUTES SIX TRIALS PASS");
    }
    void CheckBuilds(){
        Begin();ClearEnemies();a.boss=true;a.p=Center;
        foreach(var r in config.Links){
            Array.Clear(a.perks);
            a.level=3;a.perks[r.First]=1;
            if(!RollChoices(false).Contains(r.Second))throw new Exception("missing link option");
            a.perks[r.Second]=1;
            ClearEnemies();Spawn(2,a.p+V.Right*32);var enemy=a.mobs[0];enemy.hp=1000;
            if(r.Index==0){
                a.zones.Add(new Zone{kind=1,p=a.p,r=45,t=2});RequestAction(Intent.Dodge);ResolveBuild(.02f);a.dashTime=0;
                if(a.zones.Count!=0)throw new Exception("ignite");
            }
            if(r.Index==1)Recall(new Shot{p=a.p,radius=1});
            if(r.Index==2){
                a.dashTime=.16f;a.perfect=false;Hurt(5);
                for(int j=0;j<3;j++)ResolveBuild(.25f);
                if(enemy.Combat.Hits!=3)throw new Exception("storm");
            }
            if(enemy.hp>=1000)throw new Exception(r.Id);
        }
        Begin();ClearEnemies();near=5;Interact();AcceptHunt();
        var keeper=a.mobs.Single(m=>m.id==a.hunter);
        Hit(keeper,5000);
        Tick(.016f);
        if(ReadProfile(SavePath)?.active?.drops?.Count(d=>d.gear?.Seal>0)!=1)throw new Exception("keeper checkpoint");
        if(a.hunter!=0||a.drops.Count(d=>d.gear?.Seal>0)!=1)throw new Exception("keeper");
        var roll=a.drops.First(d=>d.gear?.Seal>0).gear;
        Equip(config.Items[roll.Item].Slot,roll);
        Save();RestoreProfile();Begin(true);
        if(!Wears(SealOffer))throw new Exception("seal persistence");
        Begin();ClearEnemies();a.done[0]=true;Discharge(0);
        if(a.relayCd[0]!=Rules.RelayRetry)throw new Exception("bridge retry");
        a.p=a.loc[0];Details(Rules.RelayRetry+.1f);
        var practiceMob=a.mobs.Single(m=>m.rehearsal);int priorKills=a.kills;
        Hit(practiceMob,10000,true);
        if(a.kills!=priorKills||a.proven)throw new Exception("rehearsal farm");
        Discharge(0);
        if(a.relayCd[0]<=Rules.RelayRetry)throw new Exception("infinite retry");
        a.done[1]=true;Discharge(1);Projectiles(1.4f);
        if(a.relayCd[1]!=Rules.RelayRetry)throw new Exception("gate retry");
        near=5;Interact();AcceptHunt(true);
        int chosen=DefenseOffer;
        Save();RestoreProfile();Begin(true);
        if(a.sealChoice!=chosen)throw new Exception("lost hunt choice");
        Hit(a.mobs.Single(m=>m.id==a.hunter),9999);
        if(!a.drops.Any(p=>p.gear?.Seal==chosen))throw new Exception("lost ward seal");
        var ward=Fixed(2,"rough");Equip(1,ward);a.hurt=3;
        ward=a.gearRolls[1];
        ward.Seal=4;a.dashTime=.16f;a.perfect=false;a.immune=0;Hurt(10);
        if(IncomingGuard(Danger.Strike)<.1f)throw new Exception("metal seal");
        a.dashTime=0;Hurt(10);
        if(a.parryUntil!=0)throw new Exception("metal consumed");
        ward.Seal=5;a.immune=0;Hurt(12);float loss=a.hp;
        a.time+=4.1f;Sustain(.1f);
        if(a.hp<=loss)throw new Exception("wood seal");
        ward.Seal=6;a.rolls=1;a.roll=2;TideRefund();
        if(a.roll>=2)throw new Exception("water seal");
        ward.Seal=7;
        if(IncomingGuard(Danger.Blast)<=IncomingGuard(Danger.Bone))throw new Exception("fire seal");
        ward.Seal=8;a.standing=1;
        if(IncomingGuard(Danger.Echo)<=IncomingGuard(Danger.Blast))throw new Exception("earth seal");
        GD.Print("WARD SEALS RETRY PASS");
        End(false,true);profile.forge=true;profile.lamps=6;BuyRedraw();BuyRedraw();
        if(profile.lamps!=3||!profile.redraw)throw new Exception("token purchase");
        Begin();a.xp=100;Offer();var previous=a.cards;Redraw();
        if(a.cards.Intersect(previous).Any()||profile.redraw)throw new Exception("redraw");
        EnterBoss();var boss=a.mobs[0];boss.hp=boss.max*.49f;
        for(int j=0;j<150 && boss.volley<=0;j++)Enemies(.02f);
        if(boss.volley<=0||a.zones.Any(z=>z.kind==4))throw new Exception("phase transition");
        VolleyTick(boss,.9f);
        if(a.shots.Count!=0)throw new Exception("early volley");
        VolleyTick(boss,.21f);
        if(a.shots.Count(s=>s.bone)!=5)throw new Exception("volley");
        EnterTraining();CyclePreset();CyclePreset();CyclePreset();
        if(!drill || !Linked(config.Links[2]))throw new Exception("practice preset");
        a.dashTime=.16f;strikeIn=.01f;PracticeStrike(.02f);
        if(success!=1||a.sweeps!=3||a.hp!=a.max)throw new Exception("drill");
        ResetPractice();
        var dummy=dummies[0].m;
        dummy.flash=1;
        for(int i=0;i<2;i++)a.zones.Add(new Zone{kind=1,t=2,r=20,p=dummy.p});
        Projectiles(.016f);
        if(dummy.Combat.Hits!=1)throw new Exception("overlap burn");
        Skill(false);NextPracticeSkill();TrainingTick(.02f);
        if(a.q!=0||a.mp!=100||dummy.Combat.Hits!=0)throw new Exception("practice reset");
        NextLesson();Teach(1.1f);
        var lane=a.zones.Single(z=>z.kind==6);
        a.p=lane.p;Projectiles(Rules.CrossWarning+.01f);GradeLesson();
        if(attempts!=1||success!=1)throw new Exception("cross drill");
        NextLesson();Teach(1.1f);Teach(1.2f);
        if(a.shots.Count(s=>s.bone)!=5||!a.zones.Any(z=>z.kind==7))throw new Exception("volley drill");
        Hurt(999,Danger.Bone);
        if(!lessonHit||a.hp!=a.max)throw new Exception("drill damage leaked");
        NextLesson();
        if(a.shots.Count!=0||a.zones.Count!=0||lesson!=Lesson.Free)throw new Exception("lesson reset");
        LeaveTraining();GD.Print("PRACTICE BURN CROSS VOLLEY PASS");
        GD.Print("BUILD LINKS KEEPER SEAL REDRAW VOLLEY PASS");
    }
}
