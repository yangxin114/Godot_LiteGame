using System;
using System.Collections.Generic;
using System.Linq;
using Content;
using Cast=Customization.CrossingCatalog.Cast;
using V=Godot.Vector2;

public partial class Crossing
{
    IReadOnlyDictionary<string,SkillPlan> plans;
    // Plans are language independent, so they load once per session instead of in LoadCatalog.
    // The plan table is per catalog: synthetic catalogs supply their own, so the cache follows the catalog instance.
    Customization.CrossingCatalog plansFor;
    static string SkillPlansJson;
    SkillPlan Plan(Cast cast){
        if(plansFor!=config){plansFor=config;plans=null;plans=ContentLoader.ValidateSkills(config.Skills.Keys,SkillPlansJson);}
        return plans[cast.Id];
    }
    float Variable(Cast cast,string name)=>name switch{
        "power"=>SkillBase(cast),"area"=>SkillArea(cast),"heal"=>HealValue(cast),
        "step_time"=>StepTime(cast),"haste_value"=>HasteValue(cast),
        "shots"=>Shots(cast),"waves"=>Waves(cast),"targets"=>ArcCount(cast),
        "speed"=>cast.Speed,"spread"=>cast.Spread,"delay"=>cast.Delay,"interval"=>cast.Interval,"range"=>cast.Range,
        "duration"=>cast.Duration,"slow_time"=>cast.Duration+ShapeTime(cast),
        _=>throw new InvalidOperationException("Unknown skill variable "+name)
    };
    float Arg(BlockValue value,Cast cast)=>value==null?0:value.Eval(name=>Variable(cast,name));
    // A missing condition never holds, so optional modifiers stay off unless the plan sets them.
    bool Holds(BlockWhen when,Cast cast,bool second)=>when!=null
        &&(when.Branch is not int branch||School(cast)==branch)&&(when.Awaken is not int awaken||School(cast,true)==awaken)&&(when.Manual is not bool manual||manual!=second);
    // Manual casts swing toward the cursor; point plans also need where the cursor is.
    V? SkillPoint(Cast cast,V? autoTarget){
        if(autoTarget.HasValue)return autoTarget.Value;
        return testing?a.p+a.aim*130:a.p+(GetLocalMousePosition()+cam-a.p).LimitLength(cast.Range);
    }
    // Runs a plan's blocks in order. The game layer owns every action; the plan only says which ones and with what values.
    float SpreadScale(Cast cast)=>cast.Id=="FireFan"&&School(cast)==1?1.3f:1f;
    void RunSkillBlocks(Cast cast,bool second,V direction,V? autoTarget){
        var plan=Plan(cast);
        V? point=plan.Targeting=="point"?SkillPoint(cast,autoTarget):null;
        foreach(var block in plan.Blocks){
            if(block.When!=null&&!Holds(block.When,cast,second))continue;
            float Radius()=>Arg(block.Radius,cast);
            float Power()=>Arg(block.Power,cast);
            switch(block.Block){
                case "fan":
                    int castId=++a.volleyId;
                    for(int i=0;i<Arg(block.Count,cast);i++){
                        Shoot(a.p,direction.Rotated(Arg(block.Spread,cast)*SpreadScale(cast)*(i-(Arg(block.Count,cast)-1)*.5f)),1,Power(),Arg(block.Speed,cast));
                        a.shots[^1].fan=cast.Id=="FireFan";a.shots[^1].gather=a.shots[^1].fan&&School(cast,true)==2;
                        a.shots[^1].element=SpellType(cast);a.shots[^1].detonate=Holds(block.Detonate,cast,second);a.shots[^1].volleyId=castId;a.shots[^1].radius=Radius();a.shots[^1].automatic=second;
                    }
                    break;
                case "chain":{
                    // The lone target is read before the chain lands so the bonus can hit it again afterwards.
                    var lone=block.LoneBonus!=null&&Holds(block.LoneBonusWhen,cast,second)
                        ?a.mobs.Where(m=>m.hp>0&&m.p.DistanceTo(a.p)<Radius()&&(!InVillage||map.Line(a.p,m.p,1))).Take(2).ToArray():Array.Empty<Mob>();
                    Arc(a.p,(int)Arg(block.Count,cast),Radius(),Power(),true,second,SpellType(cast));
                    if(lone.Length==1&&lone[0].hp>0)telemetry.Via("skill",()=>Hit(lone[0],Arg(block.LoneBonus,cast),element:SpellType(cast)));
                    break;}
                case "delayed_zones":
                    int waves=(int)Arg(block.Count,cast);
                    for(int j=0;j<waves;j++){
                        bool focus=block.Final!=null&&Holds(block.FinalWhen,cast,second)&&j==waves-1;
                        a.zones.Add(new Zone{kind=5,element=SpellType(cast),automatic=second,p=point??a.p,t=Arg(block.Delay,cast)+Arg(block.Interval,cast)*j,
                            r=focus?Arg(block.Final.Radius,cast):Radius(),power=focus?Arg(block.Final.Power,cast):Power(),poisonBlade=Holds(block.PoisonBlade,cast,second),followHero=block.Follow==true});
                    }
                    break;
                case "area_damage":telemetry.Via("skill",()=>Area(a.p,Radius(),Power(),true,second,SpellType(cast),Holds(block.PoisonBlade,cast,second)));break;
                case "slow":foreach(var m in a.mobs)if(m.hp>0&&m.p.DistanceTo(a.p)<Radius())m.slow=Math.Max(m.slow,Arg(block.Duration,cast));break;
                case "stagger":
                    foreach(var m in a.mobs)if(m.hp>0&&m.p.DistanceTo(a.p)<Radius()&&(block.LesserOnly!=true||!Heavy(m))&&(block.IdleOnly!=true||m.wind<=0&&m.rush<=0))
                        m.stagger=Math.Max(m.stagger,Arg(block.Duration,cast));
                    break;
                case "consume_mark":foreach(var m in a.mobs)if(m.hp>0&&m.p.DistanceTo(a.p)<Radius()&&block.Mark=="crack")ConsumeFrost(m);break;
                case "flash":Flash(a.p,Radius(),Jade);break;
                case "haste":a.haste=Arg(block.Time,cast);a.speedBonus=Arg(block.Value,cast);break;
                case "heal":Heal(Power());break;
                case "barrier":a.barrierHp=Math.Min(Stat("barrier"),a.barrierHp+Power());break;
                case "refresh_roll":if(a.rolls<2)a.rolls++;break;
                default:throw new InvalidOperationException("Unknown skill block "+block.Block);
            }
        }
    }
}
