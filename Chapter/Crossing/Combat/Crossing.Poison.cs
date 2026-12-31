using System;
using System.Collections.Generic;
using System.Linq;
using Cast=Customization.CrossingCatalog.Cast;

public partial class Crossing
{

    string PoisonSummary()=>Word($"每层 {Rules.PoisonTicks*Rules.PoisonInterval:0.#} 秒 · 最多 {Rules.PoisonLimit} 层 · 流血时毒发 ×{Rules.BloodSpeed}",
        $"{Rules.PoisonTicks*Rules.PoisonInterval:0.#}s · {Rules.PoisonLimit} stacks · bleed ×{Rules.BloodSpeed} rate");
    static bool PoisonArt(Cast c)=>c.Id is "WhirlSlash" or "FireFan";
    static void ClearPoison(Mob m){
        m.venom?.Clear();
        m.bleedTime=m.bleedTick=m.bleedPower=0;
    }
    void ApplyPoison(Mob m,float baseDamage){
        if(m.hp<=0||baseDamage<=0)return;
        var layers=m.venom??=new List<Venom>(Rules.PoisonLimit);
        var layer=new Venom{ticks=Rules.PoisonTicks,source=telemetry.Source,
            damage=baseDamage*HitPower*TypeScale(Element.Poison)*TargetFactor(m)/Rules.PoisonTicks};
        if(layers.Count>=Rules.PoisonLimit){
            var weakest=layers.MinBy(x=>x.Remaining);
            if(weakest.Remaining>=layer.Remaining)return;
            layers.Remove(weakest);
        }
        layers.Add(layer);
        if(layers.Count==1)Flash(m.p,8,TypeInk(Element.Poison),Word("中毒","Poison"));
    }
    void ApplyBleed(Mob m,float raw){
        float power=raw*Stat("bleed")*HitPower*TargetFactor(m)/Rules.BleedTicks;
        if(power<=0||power<m.bleedPower&&m.bleedTime>0)return;
        if(m.bleedTime<=0)m.bleedTick=0;
        m.bleedTime=Rules.PoisonInterval*Rules.BleedTicks;
        m.bleedPower=power;m.bleedSource=telemetry.Source;
    }
    void TickPoison(Mob m,float dt){
        const float epsilon=.00001f;
        float bleed=Math.Min(dt,m.bleedTime);
        if(bleed>0){
            m.bleedTime-=bleed;m.bleedTick+=bleed;
            while(m.hp>0&&m.bleedTick+epsilon>=Rules.PoisonInterval){
                m.bleedTick-=Rules.PoisonInterval;
                telemetry.Via(m.bleedSource,()=>Hit(m,m.bleedPower,snapshot:true));
            }
        }
        if(m.venom==null||m.venom.Count==0||m.hp<=0)return;
        float skill=0,weapon=0;
        for(int i=m.venom.Count-1;i>=0;i--){
            var layer=m.venom[i];
            layer.clock+=dt+bleed*(Rules.BloodSpeed-1);
            while(layer.ticks>0&&layer.clock+epsilon>=Rules.PoisonInterval){
                layer.clock-=Rules.PoisonInterval;layer.ticks--;
                if(layer.source=="skill")skill+=layer.damage;else weapon+=layer.damage;
            }
            if(layer.ticks==0)m.venom.RemoveAt(i);
        }
        if(skill>0)telemetry.Via("skill",()=>Hit(m,skill,element:Element.Poison,snapshot:true));
        if(weapon>0)telemetry.Via("weapon",()=>Hit(m,weapon,element:Element.Poison,snapshot:true));
    }
    void FanHit(Shot s,Mob m,bool repeat){
        float left=0;
        if(s.detonate&&s.element==Element.Ember&&m.hp>0&&m.venom?.Count>0){
            left=m.venom.Sum(x=>x.Remaining);
            m.venom.Clear();
        }
        Hit(m,s.dmg*(repeat?Rules.RepeatBlast:1),true,s.automatic||repeat,s.element);
        if(left<=0)return;
        Flash(m.p,Rules.PoisonRadius,TypeInk(Element.Poison),Word("毒爆","Venom burst"));
        Cue(3,1.22f,-5);
        Hit(m,left*Rules.PoisonMain,element:Element.Poison,snapshot:true);
        float reach=Rules.PoisonRadius*Rules.PoisonRadius;
        foreach(var target in a.mobs.Where(t=>t!=m&&t.hp>0&&t.p.DistanceSquaredTo(m.p)<=reach)
            .OrderBy(t=>t.p.DistanceSquaredTo(m.p)).Take(Rules.BlastTargets))
            Hit(target,left*Rules.PoisonSplash,element:Element.Poison,snapshot:true);
    }
}
