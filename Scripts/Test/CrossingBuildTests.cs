using Godot;
using System;
using System.Linq;
using V=Godot.Vector2;
public partial class Crossing
{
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
        LeaveTraining();GD.Print("PRACTICE BURN PASS");
        GD.Print("BUILD LINKS KEEPER SEAL REDRAW VOLLEY PASS");
    }
}
