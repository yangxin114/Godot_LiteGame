using Godot;
using System;
using System.Linq;

public partial class Crossing
{
    // Damage, movement, attack frequency, monster health, victory lamps.
    readonly record struct Tide(string Zh,string En,float Damage,float Pace,float Rate,float Health,int Lamps);
    static readonly Tide[] Tides={
        new("初潮","Low tide",1,1,1,1,3),
        new("暗涌","Undertow",1.18f,1.09f,1.12f,1.08f,5),
        new("狂澜","Surge",1.38f,1.16f,1.22f,1.16f,8),
        new("沉渊","Abyss",1.60f,1.23f,1.32f,1.25f,12),
        new("归寂","Eclipse",1.85f,1.30f,1.42f,1.35f,18)
    };
    int chosenTide;
    bool unlockedTide;
    int HighestTide=>Math.Clamp(Math.Max(profile.wins>0?1:0,profile.unlockedTide),0,Tides.Length-1);
    int Depth=>training?0:Math.Clamp(a.depth,0,Tides.Length-1);
    Tide Threat=>Tides[Depth];
    string TideName(int i)=>$"{i+1} · "+Word(Tides[i].Zh,Tides[i].En);
    void GateChoices(){
        bool resume=profile.active!=null;
        int i=Math.Clamp(profile.active?.depth??chosenTide,0,Tides.Length-1);
        var t=Tides[i];
        string info=Word("敌伤 ","DMG ")+$"{t.Damage:0%}   "+Word("生命 ","HP ")+$"{t.Health:0%}   "+Word("通关灯芯 +","Wicks +")+t.Lamps;
        T(info,373,150,Fit(info,11,255),Paper,true);
        string rule=i switch {
            0=>Word("接通两路电源，守住两波怪潮","Power two sites and survive two waves"),
            1=>Word("追击加速 · 怪潮增援","Faster pursuit · reinforcements"),
            2=>Word("怪潮增援 · 重甲提前入场","Reinforcements · early armored foes"),
            3=>Word("重甲增援 · 百骸双闸","Armored reinforcements · twin gates"),
            _=>Word("双闸 · 百骸召唤射手","Twin gates · ranged summons")
        };
        T(rule,373,167,Fit(rule,10,250),Jade,true);
        string id=profile.active?.legacy??profile.legacy;
        var study=Rules.Legacy.FirstOrDefault(x=>x.Id==id);
        int gaze=profile.active?.gaze??profile.selectedGaze;
        string prep=Style(profile.active?.weapon??weapon)+" · "+(study==null?Word("无传承","No legacy"):LegacyLabel(study))+" · "+GazeName(gaze)+(gaze>=0?" "+(profile.active?.gazeRank??BoundRank(gaze)):"");

        bool locked=!resume && i>HighestTide;
        void Start(){if(!locked)ThroughGate();}
        Btn(locked&&!resume?ButtonKind.Locked:ButtonKind.Primary,(resume?L("继续"):locked?Word("锁定","Locked"):Word("出发","Depart"))+"  "+TideName(i),288,196,168,Start);
        if(!resume){
            void Cycle(int step){chosenTide=(i+Tides.Length+step)%Tides.Length;Sound(6);}
            Btn(ButtonKind.Page,"◀",245,196,39,()=>Cycle(-1));Btn(ButtonKind.Page,"▶",460,196,39,()=>Cycle(1));
        }
        string hint=locked?Word("通关解锁 · ","Clear ")+TideName(i-1):prep;
        T(hint,373,185,Fit(hint,10,265),locked?Gold:Grey,true);
        Btn(ButtonKind.Return,L("离开"),248,235,248,()=>talk=-1);
    }
    void Victory(){
        int previous=HighestTide;
        a.earned+=Threat.Lamps;
        profile.wins++;
        profile.unlockedTide=Math.Max(previous,Math.Min(Depth+1,Tides.Length-1));
        unlockedTide=HighestTide>previous;
        chosenTide=Depth;
    }
}
