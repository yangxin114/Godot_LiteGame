using System;
using System.Linq;
using Godot;
using V=Godot.Vector2;
using C=Godot.Color;

public partial class Crossing
{
    Customization.CrossingBalance.Trial[] Trials=>Rules.Trials;
    int sampleIndex=-1;
    Run beforeSample;
    void LoadSample(int index){
        if(!training||a.boss)return;
        ClearEnemies();dummies.Clear();DetachActors();
        if(sampleIndex<0){a.perks=(int[])practiceBase.Clone();a.max=basePracticeHp+GearSum("max_hp");beforeSample=a;}
        sampleIndex=index;
        if(index<0){
            a=beforeSample;beforeSample=null;
        }else{
            var t=Trials[index];
            a=new Run{level=8,hero=t.Hero,weapon=config.Weapons.First(w=>w.Id==t.Weapon).Index,
                loc=Enumerable.Repeat(new V(-9999,-9999),10).ToArray(),perks=new int[config.Perks.Length],
                specialty=t.Focus,coin=999,proven=true};
            a.perks[config.PerkById[t.Talent].Index]=1;
            if(t.Main!=Natural.Id)a.mainArt=t.Main;
            int points=Rules.PathLevels.Length*Rules.PointsPerLevel;
            a.paths[t.Path1]=Math.Min(Rules.PathCap,points/2);
            a.paths[t.Path2]=Math.Min(Rules.PathCap,points-points/2);
            Equip(0,new Customization.CrossingCatalog.GearRoll{Item=1,Quality="rough"});
            a.perks[config.Perks.First(p=>p.Skill==t.Auto).Index]=1;
            if(t.Talent=="vigor"){a.perks[4]=1;a.max+=PowerOf(2);}
            if(t.Talent=="recall")a.perks[3]=1;
            a.ranks[Primary.Id]=t.MainMax?4:3;a.ranks[Secondary.Id]=t.MainMax?3:4;
            a.branches[Primary.Id]=1;a.branches[Secondary.Id]=2;
            a.awakenings[t.MainMax?Primary.Id:Secondary.Id]=2;
            EnsureArm();
            foreach(var w in config.Weapons)a.arsenal.Add(NewArm(w.Index,1,1+w.Index%3));
        }
        practiceBase=(int[])a.perks.Clone();basePracticeHp=a.max-GearSum("max_hp");
        preset=-1;AttachActors();a.boss=true;ToggleDuel();
    }
    bool duelFinished;
    void ToggleDuel(){
        bool starting=!a.boss;
        lesson=Lesson.Free;drill=false;
        ClearEnemies();dummies.Clear();ClearStage();
        a.boss=starting;duelFinished=false;
        if(starting)RestartDuel();
        else{
            foreach(var post in DummyPosts){
                Spawn(DummyKind,post);var postMob=a.mobs[^1];
                postMob.hp=postMob.max=DummyDurability;
                dummies.Add(new(){m=postMob,home=post});
            }
            ResetPractice();
        }
    }
    void RestartDuel(){
        ClearEnemies();ResetPractice();
        a.guardPhase=a.bossTurn=a.interrupts=a.hitsTaken=a.reactions=0;
        a.rupture=2.85f;a.track=a.hurt=a.drained=a.drainWindow=0;
        ResetTalent();a.regen=a.chainTime=a.chargeWindow=0;a.lightning=a.trail=0;a.killCharge=a.chain=a.bestChain=0;
        a.lastDamage=a.earlierLoss=a.priorLoss=0;
        a.weaponTotal=a.spellTotal=a.terrainTotal=a.shielded=a.restored=a.overflow=0;
        a.barrierHp=Stat("barrier");
        a.p=new(320,275);Spawn(config.Boss.Index,new V(320,110));
        duelFinished=false;
    }
    void DuelTick(float dt){
        if(duelFinished)return;
        Details(dt);PlayerTick(dt);
        foreach(var m in a.mobs)m.beforeMove=m.p;
        Enemies(dt);Projectiles(dt);
        foreach(var m in a.mobs){
            var travel=m.p-m.beforeMove;m.moving=travel.LengthSquared()>.04f;
            if(m.moving)m.facing=travel.Normalized();
        }
        a.mobs.RemoveAll(m=>{
            if(Boss(m)||m.hp>0)return false;
            m.Release();return true;
        });
        duelFinished=a.hp<=0||a.mobs[0].hp<=0;
        if(duelFinished){queued=Intent.None;buttons.Clear();cursor=0;}
    }
    void DuelView(){
        World();
        if(!training)return;
        if(duelFinished){
            Rect(0,0,640,360,new C("081217c0"));Box(85,96,470,157,Gold);
            T(a.hp<=0?Word("试炼 · 失守","Drill · defeat"):Word("试炼 · 破关","Drill · clear"),320,125,16,Gold,true);
            string result=Word($"用时 {a.time:0.0}s   打断 {a.interrupts}   受击 {a.hitsTaken}   连招 {a.reactions}",$"{a.time:0.0}s   Interrupts {a.interrupts}   Hits {a.hitsTaken}   Reactions {a.reactions}");
            T(result,320,151,Column(12,418),Jade,true);
            string note=a.hp<=0?DeathTip():Word("仅作演练，不消耗或获得远征资源","Practice only · no expedition rewards");
            T(note,320,175,Fit(note,11,418),Paper,true);
            Btn(ButtonKind.Primary,Word("再试","Retry"),119,194,120,RestartDuel);
            Btn(ButtonKind.Secondary,Word("返回木桩","Dummies"),257,194,125,ToggleDuel);
            Btn(ButtonKind.Return,Word("回营","Camp"),400,194,117,LeaveTraining);
        }else{
            Btn(ButtonKind.Quiet,Word("重练","Retry"),195,36,72,RestartDuel);
            Btn(ButtonKind.Quiet,Word("回木桩","Dummies"),372,36,78,ToggleDuel);
            T(Word("演练 · Esc 回营","Drill · Esc exits"),320,54,10,Jade,true);
        }
    }
    enum Lesson { Free, Cross, Volley }
    Lesson lesson;
    readonly Mob instructor=new(){p=new V(320,110)};
    bool lessonHit,lessonLive;
    float lessonDelay;
    void NextLesson(){
        lesson=(Lesson)(((int)lesson+1)%3);
        drill=false;ResetPractice();
    }
    void Teach(float dt){
        if(lesson==Lesson.Free)return;
        if(!lessonLive){
            if((lessonDelay-=dt)>0)return;
            lessonLive=true;lessonHit=false;
            if(lesson==Lesson.Cross)StartCross(instructor);
            else StartVolley(instructor);
        }else if(instructor.volley>0)VolleyTick(instructor,dt);
    }
    void GradeLesson(){
        if(!lessonLive||instructor.volley>0||a.zones.Any(z=>z.kind is 6 or 7)||a.shots.Any(s=>s.bone))return;
        attempts++;if(!lessonHit)success++;
        lessonLive=false;lessonDelay=1.6f;
        Flash(a.p,20,lessonHit?Red:Jade,lessonHit?Word("再试","Retry"):Word("避开","Clear"));
    }
    void DrawLesson(){
        if(lesson==Lesson.Free)return;
        if(instructor.volley>0){
            for(int i=-2;i<=2;i++)DrawLine(instructor.p,instructor.p+instructor.fan.Rotated(i*.45f)*260,new C(Red,.55f),1);
        }
        foreach(var z in a.zones){
            if(z.kind==6)DrawCross(z);
            if(z.kind!=7)continue;
            DrawCircle(z.p,z.r,new C(Red,.26f));
            DrawArc(z.p,z.r,0,Mathf.Tau,40,Red,2);
            DrawArc(z.p,z.r*Math.Clamp(z.t/Rules.BoneEchoDelay,0,1),0,Mathf.Tau,40,Gold,2);
        }
    }
    int preset=-1;
    int[] practiceBase;
    bool drill;
    float strikeIn,basePracticeHp;
    int attempts,success;
    void ResetPractice(){
        ResetArmStreak();a.scatterHits.Clear();
        signatureProcs=signatureHits=0;signatureDamage=signatureRefund=0;
        ClearCombo();a.cinderReady=a.comboReady=0;a.comboHits=0;
        queued=Intent.None;lessonLive=lessonHit=false;lessonDelay=1;instructor.volley=0;
        a.immune=a.standing=a.rootAt=a.parryUntil=0;
        ResetTalent();a.haste=a.burst=a.q=a.e=a.attack=a.special=a.roll=a.dashTime=a.counter=0;
        a.time=a.lightning=a.regen=a.trail=a.auto=a.cadence=a.sweepTimer=0;
        a.ignited=a.perfect=a.thunder=false;
        a.sweeps=a.beat=a.dodges=0;
        a.rolls=2;a.charge=a.mp=100;a.hp=a.max;
        a.zones.Clear();a.shots.Clear();fx.Clear();blasts.Clear();
        actionTime=weaponTime=shake=0;
        timers.ResetPracticeTimers();
        foreach(var d in dummies){
            var m=d.m;ClearPoison(m);m.sprouts=0;m.cinder=m.shockAt=m.collapseAt=m.nextSeed=m.bloomUntil=m.fracture=m.thaw=m.stagger=m.slow=0;
            m.hp=m.max;m.flash=m.burnCd=d.rebuild=0;
            var c=m.Combat;c.Hits=c.Crits=0;c.Dealt=c.MaxHit=0;
        }
        trainTime=0;breaks=attempts=success=0;strikeIn=2.5f;
        a.p=new V(320,256);a.aim=facing=V.Up;walking=false;
        buttons.Clear();
    }
    void CyclePreset(){
        preset=preset==config.Links.Length-1?-1:preset+1;
        a.perks=(int[])practiceBase.Clone();
        if(preset>=0){
            Array.Clear(a.perks);
            var link=config.Links[preset];
            a.perks[link.First]=a.perks[link.Second]=1;
        }
        a.max=basePracticeHp+(preset<0?0:(a.perks[2]-practiceBase[2])*PowerOf(2));
        a.max+=GearSum("max_hp");
        a.wind=preset<0 && (profile.active?.wind??false);
        lesson=Lesson.Free;drill=preset==2;
        ResetPractice();
        Say(preset<0?Word("已还原入场强化","Original perks restored"):LinkHint(config.Links[preset]));
        Cue(3,1.25f);
    }
    void PracticeStrike(float dt){
        if(!drill)return;
        float old=strikeIn;
        strikeIn-=dt;
        if(old>.8f && strikeIn<=.8f)Cue(5,.68f,-4);
        if(strikeIn>0)return;
        strikeIn=2.5f;attempts++;
        if(a.dashTime>.08f&&!a.perfect){
            Hurt(0);success++;
        }else{
            Flash(a.p+V.Up*18,0,Gold,a.dashTime>0?Word("稍早","Early"):Word("错过","Miss"));
        }
    }
    void PracticeControls(){
        Btn(ButtonKind.Primary,Word("百骸 · 全程演练","Boss duel"),159,109,151,ToggleDuel);
        Btn(ButtonKind.Secondary,sampleIndex<0?Word("六套试配","Trial builds"):Word(Trials[sampleIndex].Name,Trials[sampleIndex].Label)+" →",320,109,160,()=>LoadSample(sampleIndex==Trials.Length-1?-1:sampleIndex+1));
        string name=preset<0?Word("入场强化","Original"):LinkName(config.Links[preset]);
        Btn(ButtonKind.Option,Word("流派 · ","Build · ")+name,96,57,149,CyclePreset);
        Btn(ButtonKind.Option,Word("闪避练习 ","Dodge ")+(drill?$"{success}/{attempts}":Word("关","Off")),250,57,148,()=>{
            lesson=Lesson.Free;drill=!drill;ResetPractice();
        });
        Btn(ButtonKind.Quiet,Word("重置","Reset"),403,57,64,ResetPractice);
        string mode=lesson switch{Lesson.Cross=>Word("截江","Cross"),Lesson.Volley=>Word("骨雨","Volley"),_=>Word("百骸试招","Boss drill")};
        Btn(ButtonKind.Option,mode+(lesson==Lesson.Free?"":$" {success}/{attempts}"),472,57,133,NextLesson);
        string hint=drill?Word("金环收拢时闪避 · 不扣血","Dodge as the ring closes · no damage"):
            preset<0?Word("切换流派试招 · 不影响远征","Try builds without changing your run"):LinkHint(config.Links[preset]);
        if(lesson!=Lesson.Free)hint=lesson==Lesson.Cross?Word("走入青带 · 点击截江换骨雨","Reach jade · click Cross for Volley"):Word("穿过箭隙，再离开骨鸣圈 · 点击骨雨结束","Slip between shots and escape Echo · click Volley to finish");
        T(hint,320,101,Fit(hint,12,445),Jade,true);
        if(drill && strikeIn<=.8f){
            V p=a.p-cam;
            DrawArc(p,15,0,Mathf.Tau,42,Red,2);
            DrawArc(p,15+strikeIn*40,0,Mathf.Tau,48,Gold,2);
            float y=Math.Clamp(p.Y-50,117,241);
            T(strikeIn<=.105f?SlotKey(4):$"{strikeIn:0.0}",p.X,y,12,Gold,true);
        }
    }
}
