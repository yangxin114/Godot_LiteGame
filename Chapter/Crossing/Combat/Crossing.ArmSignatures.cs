using System;
using System.Linq;
using V=Godot.Vector2;

public partial class Crossing
{
    int signatureProcs,signatureHits;
    float signatureDamage,signatureRefund;
    void CountSignature(){
        if(training)signatureProcs++;
    }
    void ExtraHit(Shot shot,Mob victim,float scale,bool rift=false){
        if(victim.hp<=0)return;
        float hp=victim.hp;
        if(rift){
            float amount=shot.dmg*scale*(shot.launch?.Rift??TypeScale(Element.Rift))*
                (shot.launch?.Power??HitPower)*TargetFactor(victim,0,shot.launch);
            Hit(victim,amount,element:Element.Rift,snapshot:true);
        }else Hit(victim,shot.dmg*scale,launch:shot.launch);
        if(training){signatureHits++;signatureDamage+=hp-Math.Max(0,victim.hp);}
    }
    void ResetArmStreak(){
        a.armEpoch++;
        a.streakCount=0;
        a.punishUntil=0;
    }
    void FinishProjectile(Shot shot){
        if(shot.signature=="rifle.0"&&!shot.breaker&&!shot.firstImpact&&shot.armEpoch==a.armEpoch)a.streakCount=0;
        if(shot.signature=="scatter.1"&&!a.shots.Any(t=>t!=shot&&t.volleyId==shot.volleyId))a.scatterHits.Remove(shot.volleyId);
    }
    // Extra rays share one exclusion list. They never enter the ordinary volley/trigger pipeline.
    void SplitRays(Shot shot,V origin,float range,float degrees,float weight){
        CountSignature();
        var dir=shot.v.Normalized();
        var used=shot.struck.ToHashSet();
        foreach(int side in new[]{-1,1}){
            var ray=dir.Rotated(side*degrees*MathF.PI/180);
            var end=origin+ray*range;
            if(InVillage)end=map.Travel(origin,end,2,out _);
            if(end.DistanceSquaredTo(origin)<.01f)continue;
            var victim=a.mobs.Where(m=>m.hp>0&&!used.Contains(m.id)&&
                Math.Abs(dir.Cross(m.p-origin))>(Boss(m)?35:14)&&
                Godot.Geometry2D.GetClosestPointToSegment(m.p,origin,end).DistanceTo(m.p)<=(Boss(m)?35:14))
                .OrderBy(m=>m.p.DistanceSquaredTo(origin)).ThenBy(m=>m.id).FirstOrDefault();
            Flash(origin,0,Jade,"",victim?.p??end);
            if(victim==null)continue;
            used.Add(victim.id);
            ExtraHit(shot,victim,weight);
        }
    }
    float SignatureBonus(Shot s,Mob m,bool interrupted,bool marked){
        bool current=s.armEpoch==a.armEpoch;
        switch(s.signature){
            case "ring.1" when s.breaker&&m.volleyHits is 2 or 3:return .15f;
            case "bow.1" when !s.breaker&&s.struck.Count==1:return .18f;
            case "rifle.0" when current&&!s.breaker&&!s.firstImpact:
                a.streakCount=a.streakTarget==m.id&&a.time-a.lastRound<=2?a.streakCount+1:1;
                a.streakTarget=m.id;a.lastRound=a.time;
                if(a.streakCount==3){a.streakCount=0;return .3f;}
                break;
            case "rifle.1" when current&&s.breaker&&marked:
                float refund=Math.Min(Math.Max(0,a.special),EquippedWeapon.SpecialCooldown*.2f);
                a.special-=refund;
                CountSignature();
                if(training)signatureRefund+=refund;
                s.signature=null;
                break;
            case "hammer.1" when current&&interrupted:
                a.punishTarget=m.id;a.punishUntil=a.time+4;s.signature=null;
                break;
        }
        return 0;
    }
    void AfterSignature(Shot s,Mob m,bool interrupted,V impact){
        void Splash(float radius,float weight,bool exclude){
            CountSignature();Flash(impact,radius,Gold);
            foreach(var target in a.mobs)
                if((!exclude||target!=m)&&target.hp>0&&target.p.DistanceTo(impact)<=radius)ExtraHit(s,target,weight);
        }
        switch(s.signature){
            case "hammer.0" when s.breaker&&!s.firstImpact:Splash(46,.35f,true);break;
            case "cannon.0" when !s.breaker&&!s.firstImpact:Splash(42,.30f,true);break;
            case "cannon.1" when interrupted:
                CountSignature();ExtraHit(s,m,.45f,true);
                s.signature=null;
                break;
            case "scatter.1":
                if(!a.scatterHits.TryGetValue(s.volleyId,out var seen))a.scatterHits[s.volleyId]=seen=new();
                if(seen.Add(m.id)&&seen.Count==3)Splash(36,.60f,false);
                break;
            case "bow.0" when !s.breaker&&s.struck.Count==2:
                SplitRays(s,impact,Math.Max(0,s.life)*s.v.Length(),25,.4f);
                break;
        }
        s.firstImpact=true;
    }
}
