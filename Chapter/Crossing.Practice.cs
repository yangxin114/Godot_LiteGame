using System;
using System.Linq;
using Godot;
using V=Godot.Vector2;
using C=Godot.Color;

public partial class Crossing
{
    int preset=-1;
    int[] practiceBase;
    bool drill;
    float strikeIn,basePracticeHp;
    int attempts,success;
    void ResetPractice(){
        queued=Intent.None;
        a.haste=a.burst=a.q=a.e=a.attack=a.special=a.roll=a.dashTime=a.counter=a.combo=0;
        a.time=a.lightning=a.regen=a.trail=a.auto=a.cadence=a.sweepTimer=0;
        a.ignited=a.perfect=a.thunder=false;
        a.sweeps=a.beat=a.dodges=0;
        a.rolls=2;a.charge=a.mp=100;a.hp=a.max;
        a.zones.Clear();a.shots.Clear();fx.Clear();blasts.Clear();
        actionTime=weaponTime=shake=0;
        timers.ResetPracticeTimers();
        foreach(var d in dummies){
            var m=d.m;m.hp=m.max;m.flash=m.burnCd=d.rebuild=0;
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
        drill=preset==2;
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
        string name=preset<0?Word("入场强化","Original"):LinkName(config.Links[preset]);
        Btn(ButtonKind.Option,Word("流派 · ","Build · ")+name,96,57,149,CyclePreset);
        Btn(ButtonKind.Option,Word("闪避练习 ","Dodge ")+(drill?$"{success}/{attempts}":Word("关","Off")),250,57,148,()=>{
            drill=!drill;attempts=success=0;strikeIn=2.5f;
        });
        Btn(ButtonKind.Quiet,Word("重置试招","Reset"),403,57,138,ResetPractice);
        string hint=drill?Word("金环收拢时闪避 · 不扣血","Dodge as the ring closes · no damage"):
            preset<0?Word("切换流派试招 · 不影响远征","Try builds without changing your run"):LinkHint(config.Links[preset]);
        T(hint,320,101,11,Jade,true);
        if(drill && strikeIn<=.8f){
            V p=a.p-cam;
            DrawArc(p,15,0,Mathf.Tau,42,Red,2);
            DrawArc(p,15+strikeIn*40,0,Mathf.Tau,48,Gold,2);
            float y=Math.Clamp(p.Y-50,117,241);
            T(strikeIn<=.105f?SlotKey(4):$"{strikeIn:0.0}",p.X,y,12,Gold,true);
        }
    }
}
