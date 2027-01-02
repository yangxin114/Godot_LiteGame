using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using V=Godot.Vector2;
using C=Godot.Color;

public partial class Crossing
{
    // A training session runs on a throwaway Run; profile and the active expedition are never touched.
    const float DummyDurability=300, DummyRebuild=.8f;
    const int DummyKind=2;
    static readonly V[] DummyPosts={new(200,208),new(320,196),new(440,208)};
    static readonly Rect2 ExitDoor=new(526,64,98,122), RoomFloor=new(64,150,536,142);
    class Dummy { public Mob m; public V home; public float rebuild; }
    readonly List<Dummy> dummies=new();
    float trainTime; int breaks;
    Run savedRun;
    bool AtExit=>a.p.DistanceTo(new V(575,158))<=44;
    bool training=>screen=="train";

    void EnterTraining()
    {
        buttons.Clear(); talk=-1; savedRun=a; DetachActors();
        var build=profile.active;
        a=new Run { hero=build?.hero??hero, weapon=build?.weapon??weapon, level=build?.level??1, p=new(320,292), aim=V.Up,
            loc=Enumerable.Repeat(new V(-9999,-9999),10).ToArray(),
            perks=build?.perks!=null?(int[])build.perks.Clone():new int[config.Perks.Length],
            gear=build?.gear!=null?(int[])build.gear.Clone():new[]{-1,-1,-1,-1,-1} };
        if(build!=null)a.shopSold=(int[])build.shopSold.Clone();
        SetRunGaze(build?.gaze??profile.selectedGaze);
        // Keep the expedition's rolled stats, including legacy saves with no rolls.
        if(build?.gearRolls!=null) a.gearRolls=build.gearRolls.Select(r=>r?.Copy()).ToArray();
        if(build?.bag!=null)a.bag=build.bag.Select(r=>r.Copy()).ToList();
        if(build!=null){
            a.mainArt=build.mainArt;a.swapArts=build.swapArts;a.autoMode=build.autoMode;a.specialty=build.specialty;
            a.coatedBow=build.coatedBow;a.branches=new(build.branches);a.awakenings=new(build.awakenings);
            a.paths=new(build.paths);a.ranks=new(build.ranks);
            if(build.arm!=null){
                var original=build.arm;
                a.arm=original.Copy();
            }
        }
        EnsureArm();
        a.coin=999;
        // Give each slot a workshop sample, even before the first run.
        foreach(var item in config.Items.GroupBy(x=>x.Slot).Select(g=>g.First())){
            var sample=config.RollGear(51+item.Index,item);
            for(int seed=1;seed<=64&&sample.Affixes.Length<2;seed++)
                sample=config.RollGear(seed*701+item.Index,item);
            a.bag.Add(sample);
        }
        foreach(var w in config.Weapons) a.arsenal.Add(NewArm(w.Index,1,1+w.Index%3));
        a.rapid=build?.rapid??false; a.wide=build?.wide??false;
        a.max=build?.max>0?build.max:config.Actors[a.hero].Stats["hp"]; a.hp=a.max; a.charge=100;
        if(a.perks.Length<config.Perks.Length) Array.Resize(ref a.perks,config.Perks.Length);
        a.wind=build?.wind??false;
        sampleIndex=-1;beforeSample=null;preset=-1;drill=false;lesson=Lesson.Free;lessonLive=false;
        if(Active<0) NextPracticeSkill();
        practiceBase=(int[])a.perks.Clone();basePracticeHp=a.max-GearSum("max_hp");
        dummies.Clear();
        foreach(V post in DummyPosts)
        {
            Spawn(DummyKind,post); var m=a.mobs[^1]; m.hp=m.max=DummyDurability;
            dummies.Add(new(){m=m,home=post});
        }
        AttachActors();
        trainTime=breaks=0; cam=V.Zero; facing=V.Up; walking=false; near=-1;
        ClearStage(); fx.Clear();
        screen="train"; PhaseCue(1.26f); facing=V.Up; fade=.5f;
        Say(L("木桩不会还手 · 击破后重铸 · 练功不产出奖励"));
    }
    void LeaveTraining()
    {
        if(!training) return;
        buttons.Clear(); notice=0; DetachActors(); dummies.Clear(); a=savedRun; savedRun=null;beforeSample=null;
        screen="camp"; PhaseCue(1.13f,true); near=-1; fx.Clear(); ClearStage(); fade=.5f; look=walker.DirectionTo(spots[10]);
    }
    void TrainingTick(float dt)
    {
        if(a.boss){DuelTick(dt);return;}
        if(dummies.Any(d=>d.m.Combat.Hits>0))trainTime+=dt;
        Details(dt); PlayerTick(dt);PracticeStrike(dt);Teach(dt);
        a.p=a.p.Clamp(RoomFloor.Position,RoomFloor.End);
        foreach(var d in dummies)
        {
            var m=d.m; m.flash-=dt;
            m.p=d.home;
            if(m.hp>0) continue;
            if(d.rebuild<=0) { d.rebuild=DummyRebuild; breaks++; Sound(5); }
            if((d.rebuild-=dt)<=0) { m.hp=m.max; m.flash=.09f; Pop(3,m.p,48); Sound(6); }
        }
        Projectiles(dt);GradeLesson();
    }
    void DrawDummy(Dummy d)
    {
        var m=d.m; V p=m.p-cam; bool broken=m.hp<=0;
        DrawLine(p+new V(-10,17),p+new V(10,17),new("16131d99"),6);
        V unit=people.GetSize()/new V(4,3);
        float height=broken?34:44;
        DrawTextureRectRegion(people,new(p.X-22,p.Y+22-height,44,height),new(new V(2,2)*unit,unit),
            broken?new C(.4f,.4f,.4f,.55f):m.flash>0?new C(4,4,4):Colors.White);
        if(broken) { T(L("重铸中"),p.X,p.Y-38,11,Grey,true); return; }
        Bar(p.X-20,p.Y-32,40,m.hp/m.max,Red);
        T((int)Math.Ceiling(m.hp)+"/"+(int)m.max,p.X,p.Y-38,11,Paper,true);
    }
    void TrainingRoom()
    {
        if(a.boss){DuelView();return;}
        DrawTextureRect(hills,new(-80,-44,800,450),false,new C(.68f,.74f,.82f));
        Rect(0,0,640,360,new("0a17233c"));

        foreach(var z in a.zones){
            if(z.kind==1)DrawCircle(z.p-cam,z.r,new("ff8d3466"));
            if(z.kind==5)Orbit(z.p-cam,z.r,Gold,1-z.t);
        }
        DrawLesson();
        bool over=ExitDoor.HasPoint(GetLocalMousePosition());
        Wash(532,157,86,27);
        T(Word("返回营地","Exit"),575,175,12,over||AtExit?Gold:Jade,true);
        foreach(var d in dummies) DrawDummy(d);
        V player=a.p-cam;
        if(a.hp>0) { DrawHero(player); if(opt.bars) Bar(player.X-16,player.Y-28,32,a.hp/a.max,Jade); }
        Sparks();
        foreach(var s in a.shots) DrawShot(s);
        floatLabels.Clear();
        foreach(var f in fx)
        {
            V at=f.p-cam;
            if(f.end!=V.Zero) DrawLine(at,f.end-cam,f.color,2);
            if(f.radius>14)
            {
                float fade=Math.Clamp((float)(f.until-clock)/.23f,0,1);
                DrawCircle(at,f.radius*(1-.65f*fade*fade),new C(f.color,fade),false,1+fade);
            }
            FloatingLabel(f,at);
        }
        Atmosphere();
        Wash(-9,-1,210,64); Orbit(new(30,32),19,Gold,a.charge/100);
        Sprite(a.hero,new(30,32),42);
        T($"Lv.{a.level}  "+L(config.Actors[a.hero].Name),54,21,Column(11,85),Paper);
        T($"{Math.Max(0,(int)a.hp)}/{a.max}",141,21,Column(11,51),Gold);
        Bar(54,26,121,a.hp/a.max,Red); Bar(54,34,121,a.mp/100,Jade); Bar(54,42,121,a.burst>0?a.burst/8:a.charge/100,Gold);
        for(int i=1;i<5;i++) Rect(54+i*24,26,1,21,new("10191d88"));
        float total=0,max=0; int hits=0,crits=0;
        foreach(var d in dummies) { var c=d.m.Combat; total+=c.Dealt; max=Math.Max(max,c.MaxHit); hits+=c.Hits; crits+=c.Crits; }
        Wash(455,2,191,50);
        T(L("伤害 {0:0}    命中 {1}    暴击 {2}",total,hits,crits),468,21,Column(11,166),Paper);
        T(L("单击最高 {0:0}    每秒伤害 {1:0}",max,total/Math.Max(1,trainTime)),468,38,Column(11,166),Gold);
        Wash(190,5,271,40);
        T(L("练功房    击破 {0}    用时 {1:0} 秒",breaks,trainTime),325,21,Column(13,250),Gold,true);
        string detail=a.arm==null||SignatureText(a.arm)==""?L("Esc / 点击营门 返回营地    木桩耐久 {0}",DummyDurability):
            Word($"专属 {signatureProcs} 次 · 追加 {signatureHits} 击 / {signatureDamage:0} 伤 · 返还 {signatureRefund:0.0}s",
                $"Procs {signatureProcs} · Extra {signatureHits} hits / {signatureDamage:0} · Refund {signatureRefund:0.0}s");
        T(detail,325,38,Fit(detail,11,250),Grey,true);
        if(screen=="train"){
            PracticeControls();
            string prompt=AtExit?L("离开"):Word("切换副术","Cycle secondary");
            Btn(ButtonKind.Primary,KeyName(8)+" · "+prompt,26,316,144,()=>{if(AtExit) LeaveTraining();else NextPracticeSkill();});
            Btn(ButtonKind.Secondary,Word("行装   ","Gear   ")+KeyName(12),476,316,136,OpenGear);
        }
        Hotbar();
        if(!OnSkills && clock<notice) T(message,320,301,11,Jade,true);
    }
}
