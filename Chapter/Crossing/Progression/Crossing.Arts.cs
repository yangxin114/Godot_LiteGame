using System;
using System.Collections.Generic;
using Cast=Customization.CrossingCatalog.Cast;

public partial class Crossing
{
    int School(Cast c,bool awakened=false)=>Rank(c)<(awakened?Rules.AwakenRank:Rules.BranchRank)?0:
        (awakened?a.awakenings:a.branches).GetValueOrDefault(c.Id);
    bool PendingArt(Cast c)=>c!=null&&((Rank(c)>=Rules.BranchRank&&School(c)==0)||(Rank(c)>=Rules.AwakenRank&&School(c,true)==0));
    bool PendingArts=>PendingArt(Primary)||PendingArt(Secondary);
    void BindArt(Cast c,bool awakened,int choice){

        if(Rank(c)<(awakened?Rules.AwakenRank:Rules.BranchRank)||choice is <1 or >3||choice==3&&(awakened||!PoisonArt(c))||School(c,awakened)==choice)return;
        if(School(c,awakened)!=0&&!Demo){
            if(a.coin<ArtPrice){feedback=L("旧币不足");return;}
            a.coin-=ArtPrice;if(LegacyReady("scribe",true))SpendLegacy();
        }
        (awakened?a.awakenings:a.branches)[c.Id]=choice;
        Changed(L(c.Data.SkillName)+" · "+ArtName(c,awakened,choice));
    }
    int Shots(Cast c)=>c.Data.ProjectileCount+(c.Id!="FireFan"&&School(c)==1?Rules.ShapeShots:0);
    int Waves(Cast c)=>c.Waves+(School(c)==1?Rules.ShapeWaves:0);
    int ArcCount(Cast c)=>c.Targets+(School(c)==1?Rules.ShapeTargets:0);
    float ShapeTime(Cast c)=>School(c)==1?Rules.ShapeDuration:0;
    float StepTime(Cast c)=>c.Data.Effects[0].Duration+ShapeTime(c);
    void Awaken(Cast c){
        if(School(c,true)==1)Charge(Rules.AwakenCharge);
        if(School(c,true)==2&&c.Id!="FireFan"&&c.Form=="projectile"&&a.rolls<2)a.roll=Math.Max(0,a.roll-Rules.AwakenRoll);
    }
    string ArtName(Cast c,bool awakened,int choice){
        if(c.Id=="FireFan"&&awakened&&choice==2)return Word("聚焰 · 命中两敌强化普攻","Ember · hit two");
        if(c.Id=="FireFan"&&!awakened&&choice==1)return Word("扇开 · 角度 +30%","Arc +30%");
        if(awakened)return choice==1?Word("引潮 · 源质 +","Essence +")+Rules.AwakenCharge:
            c.Form switch{
                "arc"=>Word("孤鸣 · 单敌追加半伤","Solo · extra half hit"),
                "rain"=>Word("收星 · 末轮聚焦双伤","Final · tight double hit"),
                "area"=>Word("随刃 · 半秒后追斩","Follow · slash in 0.5s"),
                "frost"=>Word("凝滞 · 定身杂兵","Freeze lesser foes"),
                "heal"=>Word("余辉 · 治疗后回盾","Heal restores ward"),
                "speed"=>Word("疾影 · 恢复一次闪避","Restore a dash"),
                _=>Word("回风 · 闪避 −","Dash −")+Rules.AwakenRoll+"s"
            };
        if(choice==3)return c.Id=="WhirlSlash"?Word("毒刃 · 施毒","Venom edge"):Word("毒爆 · 引爆","Detonate");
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
        bool unlocked=learned&&Rank(c)>=rank;
        string price=current==0||Demo?Word("首选免费","Free"):Word("改选 ","Switch ")+ArtPrice;
        string title="Lv."+rank+(awake?Word("  灵契 · 每次施法","  Pact · on cast"):Word("  术式","  Form"))+
            (unlocked?"    "+price:Word("    未解锁","    Locked"));

        T(title,258,y,Column(12,326),unlocked?Gold:Grey);
        int count=!awake&&PoisonArt(c)?3:2,width=count==3?108:164;
        for(int i=1;i<=count;i++){
            int x=258+(i-1)*(width+5),id=i;
            bool on=current==i;
            var label=ArtName(c,awake,i);
            if(count==3&&i==2)label=Word("澄心 · 省灵减冷","Flow · MP/CD");
            var tint=on?Jade:unlocked?Gold:Grey;
            float center=x+width/2;
            DrawLine(new Godot.Vector2(424,y+2),new Godot.Vector2(center,y+2),tint);
            DrawLine(new Godot.Vector2(center,y+2),new Godot.Vector2(center,y+6),tint);
            PanelStrip(x,y+6,width,24,tint);
            string text=(on?"◆ ":"")+label;
            T(text,x+6,y+21,Fit(text,11,width-8),tint);
            if(unlocked&&!on&&cursor==buttons.Count)Rect(x,y+5,width,25,new Godot.Color(Gold,.18f));
            if(unlocked&&!on)buttons.Add((new Godot.Rect2(x,y+5,width,25),label,()=>BindArt(c,awake,id)));
        }
    }
}
