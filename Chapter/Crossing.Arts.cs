using System;
using System.Collections.Generic;
using Cast=Customization.CrossingCatalog.Cast;

public partial class Crossing
{
    int School(Cast c,bool awakened=false)=>Rank(c)<(awakened?Rules.AwakenRank:Rules.BranchRank)?0:
        (awakened?a.awakenings:a.branches).GetValueOrDefault(c.Id);
    bool PendingArt(Cast c)=>c!=null&&((Rank(c)>=Rules.BranchRank&&School(c)==0)||(Proven&&Rank(c)>=Rules.AwakenRank&&School(c,true)==0));
    bool PendingArts=>PendingArt(Primary)||PendingArt(Secondary);
    void BindArt(Cast c,bool awakened,int choice){
        if(awakened&&!Proven)return;
        if(Rank(c)<(awakened?Rules.AwakenRank:Rules.BranchRank)||choice is <1 or >2||School(c,awakened)==choice)return;
        if(School(c,awakened)!=0&&!Demo){
            if(a.coin<Rules.RespecCost){feedback=L("旧币不足");return;}
            a.coin-=Rules.RespecCost;
        }
        (awakened?a.awakenings:a.branches)[c.Id]=choice;
        Changed(L(c.Data.SkillName)+" · "+ArtName(c,awakened,choice));
    }
    int Shots(Cast c)=>c.Data.ProjectileCount+(School(c)==1?Rules.ShapeShots:0);
    int Waves(Cast c)=>c.Waves+(School(c)==1?Rules.ShapeWaves:0);
    int ArcCount(Cast c)=>c.Targets+(School(c)==1?Rules.ShapeTargets:0);
    float ShapeTime(Cast c)=>School(c)==1?Rules.ShapeDuration:0;
    float StepTime(Cast c)=>c.Data.Effects[0].Duration+ShapeTime(c);
    void Awaken(Cast c){
        if(School(c,true)==1)Charge(Rules.AwakenCharge);
        if(School(c,true)==2&&a.rolls<2)a.roll=Math.Max(0,a.roll-Rules.AwakenRoll);
    }
    string ArtName(Cast c,bool awakened,int choice){
        if(awakened)return choice==1?Word("引潮 · 源质 +","Essence +")+Rules.AwakenCharge:
            Word("回风 · 闪避 −","Dash −")+Rules.AwakenRoll+"s";
        if(choice==2)return Word("澄心 · 灵耗 −","MP −")+Percent(Rules.FlowCost)+" CD −"+Percent(Rules.FlowCooldown);
        return c.Form switch{
            "projectile"=>Word("分焰 · 弹数 +","Bolts +")+Rules.ShapeShots,
            "rain"=>Word("星瀑 · 轮次 +","Waves +")+Rules.ShapeWaves,
            "arc"=>Word("引雷 · 目标 +","Targets +")+Rules.ShapeTargets,
            "speed"=>Word("长风 · 持续 +","Duration +")+Rules.ShapeDuration+"s",
            "frost"=>Word("凝霜 · 减速 +","Slow time +")+Rules.ShapeDuration+"s",
            "heal"=>Word("续灯 · 治疗 +","Healing +")+Percent(Rules.ShapePower),
            _=>Word("环刃 · 范围 +","Radius +")+Percent(Rules.ShapeArea)
        };
    }
    void ArtRow(Cast c,bool awake,int y,bool learned){
        int rank=awake?Rules.AwakenRank:Rules.BranchRank,current=School(c,awake);
        bool unlocked=learned&&Rank(c)>=rank&&(!awake||Proven);
        string price=current==0||Demo?Word("首选免费","Free"):Word("改选 ","Switch ")+Rules.RespecCost;
        string title="Lv."+rank+(awake?Word("  灵契 · 每次施法","  Pact · on cast"):Word("  术式","  Form"))+
            (unlocked?"    "+price:Word("    未解锁","    Locked"));
        if(awake&&!Proven)title=Word("灵契 · 守过首潮或击败精英后开放","Pact · survive a wave or defeat an elite");
        T(title,258,y,10,unlocked?Gold:Grey);
        for(int i=1;i<=2;i++){
            int x=258+(i-1)*169,id=i;
            bool on=current==i;
            var label=ArtName(c,awake,i);
            var tint=on?Jade:unlocked?Gold:Grey;
            PanelStrip(x,y+5,164,25,tint);
            string text=(on?"◆ ":"")+label;
            T(text,x+6,y+21,Fit(text,10,156),tint);
            if(unlocked&&!on&&cursor==buttons.Count)Rect(x,y+5,164,25,new Godot.Color(Gold,.18f));
            if(unlocked&&!on)buttons.Add((new Godot.Rect2(x,y+5,164,25),label,()=>BindArt(c,awake,id)));
        }
    }
}