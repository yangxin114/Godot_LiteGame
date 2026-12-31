using Godot;
using System;
using System.Linq;
using Roll=Customization.CrossingCatalog.GearRoll;
using Link=Customization.CrossingCatalog.Resonance;
using V=Godot.Vector2;

public partial class Crossing
{
    void WinChallenge(V at){
        if(training||a.boss||a.proven)return;
        a.proven=true;
        Flash(at,60,Gold,Word("专精解锁 · 技能页切换","Mastery · see skills"));
        var pool=config.Items.Where(item=>(!item.NeedsForge||profile.forge)&&string.IsNullOrEmpty(item.Requires)).ToArray();
        var roll=config.RollGear(a.seed^719,pool[(int)((uint)a.seed%pool.Length)],true,2);
        ScatterGear(at,a.seed^719,roll);
    }
    bool Reaction(int index)=>Proven&&a.specialty==index;
    void ConsumeFrost(Mob m){
        if(!Reaction(2)||m.fracture<=a.time)return;
        m.fracture=0;
        m.stagger=Math.Max(m.stagger,.25f)+Rules.ReactionWindow;
        a.reactions++;
        Flash(m.p,36,Jade,Word("破甲凝霜","Shatter"));
    }
    void ConsumeBloom(V at,float radius,float damage){
        if(!Reaction(3))return;
        foreach(var m in a.mobs){
            if(m.hp<=0||m.bloomUntil<=a.time||m.p.DistanceTo(at)>radius)continue;
            m.bloomUntil=0;a.reactions++;
            Flash(m.p,32,Gold,Word("三击踏焰","Ignition"));
            Hit(m,damage*Rules.BloomGain,element:Element.Ember);
        }
    }
    bool Focused=>Proven&&a.specialty==1;
    bool Wide=>Proven&&a.specialty==0;
    bool Proven=>Demo||a.proven;
    bool Linked(Link r)=>Has(r.First)&&Has(r.Second);
    bool Completes(Link r,int id)=>!Linked(r) && (id==r.First&&Has(r.Second)||id==r.Second&&Has(r.First));
    string LinkName(Link r)=>Word(r.Name,r.English);
    string LinkHint(Link r)=>Word(r.Description,r.Hint).Replace("{hits}",r.Hits.ToString())+(r.Index==2?Word(" · 近战返刃增伤，命中回盾"," · melee counter hits restore ward"):"");
    string LinkPreview(int id){
        var r=config.Links.FirstOrDefault(l=>Completes(l,id)) ??
              config.Links.FirstOrDefault(l=>l.First==id||l.Second==id);
        if(r==null || Linked(r))return "";
        if(Active>=0 && !string.IsNullOrEmpty(config.Perks[r.Second].Skill) && Active!=r.Second)return "";

        string need=Completes(r,id)?Word("激活 ","Unlock "):"+ "+Perks[r.First==id?r.Second:r.First]+" → ";
        string verb=r.Index switch{
            0=>Word("闪避穿火引爆","Dash through fire"),
            1=>Word($"折返电击{r.Hits}敌",$"Zap {r.Hits} on return"),
            _=>Word($"完闪环斩{r.Hits}次 · 近战回盾",$"{r.Hits} sweeps on dodge")
        };
        return need+LinkName(r)+" · "+verb;
    }
    int[] RollChoices(bool redraw){
        var ids=Enumerable.Range(0,config.Perks.Length)
            .Where(i=>(!Has(i)||config.Perks[i].Repeatable) &&
                (i>1||!Has(0)&&!Has(1)) && (Active<0||string.IsNullOrEmpty(config.Perks[i].Skill)) &&
                (i!=7||profile.forge) && (i!=8||profile.library))
            .OrderBy(_=>RandomSource.RangeInt(0,int.MaxValue)).ToList();
        if(redraw)return ids.OrderBy(i=>a.cards.Contains(i)).ThenByDescending(i=>config.Links.Any(r=>Completes(r,i))).Take(3).ToArray();
        if(a.level==2)return new[]{0,1,2};
        if(a.level==3){
            var match=ids.Where(id=>config.Links.Any(r=>Completes(r,id)));
            return match.Concat(ids.Where(i=>!string.IsNullOrEmpty(config.Perks[i].Skill)).Take(1))
                .Concat(ids.Where(i=>string.IsNullOrEmpty(config.Perks[i].Skill)).Take(1))
                .Concat(ids).Distinct().Take(3).ToArray();
        }
        var synergy=ids.Where(id=>config.Links.Any(r=>Completes(r,id))).Take(1);
        var patch=ids.Where(id=>a.hp<a.max*.55f?id==2:id is 14 or 13).Take(1);
        return synergy.Concat(patch).Concat(ids).Distinct().Take(3).ToArray();
    }
    void Redraw(){
        if(!CanRedraw||a.pending!="upgrade")return;
        var options=RollChoices(true);
        if(options.Length!=3||options.All(a.cards.Contains))return;
        a.cards=options;if(LegacyReady("scribe"))SpendLegacy();else profile.redraw=false;cursor=0;
        UpgradeOffered();Cue(3,1.27f);Save();
    }
    void BuyRedraw(){
        if(profile.active!=null||!profile.forge||profile.redraw||profile.lamps<3)return;
        profile.lamps-=3;profile.redraw=true;Sound(6);Save();
    }

    void ResolveBuild(float dt){
        if(a.thunder){a.thunder=false;Arc(a.p,Rules.ThunderTargets,Rules.ThunderRadius,Rules.ThunderDamage);Pop(3,a.p,120);}
        if(a.dashTime<=0)foreach(var z in a.zones)z.fresh=false;
        if(a.dashTime>0 && !a.ignited && Has(0)){
            var fire=a.zones.FirstOrDefault(z=>z.kind==1 && !z.fresh && z.p.DistanceTo(a.p)<=z.r);
            if(fire!=null){
                a.ignited=true;a.zones.Remove(fire);
                var r=config.Links[0];
                float radius=r.Radius*(Wide?1.35f:Focused?.72f:1);
                float damage=r.Damage*(Focused?1.45f:1)*(Linked(r)?1:.65f)*TrailPower;
                Pop(2,fire.p,radius*2);Cue(7,.8f,-2);
                telemetry.Via("skill",()=>{ConsumeBloom(fire.p,radius,damage);Area(fire.p,radius,damage,element:Element.Ember);});
                Flash(fire.p,0,Gold,LinkName(r));
            }
        }
        if(a.sweeps>0 && (a.sweepTimer-=dt)<=0){
            var r=config.Links[2];
            a.sweeps--;a.sweepTimer=r.Period;
            Pop(0,a.p,r.Radius*2,a.sweeps*2);Cue(1,1.3f-Math.Min(2,a.sweeps)*.15f,-5);
            telemetry.Via("skill",()=>Area(a.p,r.Radius*(Wide?1.35f:Focused?.72f:1),r.Damage*(Focused?1.45f:1)));
        }
    }
    void Arc(V at,int count,float radius,float power,bool direct=false,bool automatic=false,Element element=Element.Shock){
        telemetry.Via("skill",()=>{
            foreach(var m in a.mobs.Where(m=>m.hp>0 && m.p.DistanceTo(at)<radius &&
            (!InVillage||map.Line(at,m.p,1))).OrderBy(m=>m.p.DistanceSquaredTo(at)).Take(count)){
            Flash(at,0,Jade,"",m.p);Hit(m,power,direct,automatic,element);
        }
        });
    }

    string SealName(int id)=>id switch{
        1=>Word("余火","Ember"),2=>Word("双鸣","Twin"),3=>Word("惊蛰","Thunder"),
        4=>Word("折锋","Deflect"),5=>Word("复苏","Regrowth"),6=>Word("回潮","Tide"),
        7=>Word("烬衣","Cinder"),8=>Word("定岳","Anchor"),_=>""
    };
    string SealEffect(int id)=>id switch{
        1=>Word($"闪避起点留下 {Rules.EmberSeconds} 秒火带",$"Leave fire on dodge for {Rules.EmberSeconds}s"),
        2=>Word("武器技追加两枚穿透弹","Weapon skill fires 2 extra bolts"),
        3=>Word($"完美闪避电击 {Rules.ThunderTargets} 敌",$"Perfect dodge zaps {Rules.ThunderTargets} foes"),
        4=>Word("完闪后 4 秒内下次受击减伤 ","After perfect dash, next hit in 4s −")+Percent(Rules.SealGuard),
        5=>Word($"受伤后避战 4 秒回血 {Rules.RootHeal}",$"After 4s unharmed heal {Rules.RootHeal}"),
        6=>Word($"完闪或避开截江，闪避冷却 −{Rules.TideDash}s",$"Perfect dash or safe lane −{Rules.TideDash}s dash CD"),
        7=>Word("抵御燃箭和自爆 ","Arrows and blasts −")+Percent(Rules.SealGuard),
        8=>Word("站稳 0.6 秒抵御冲锋、裂地、骨鸣 ","Stand 0.6s: rush, rupture & echo −")+Percent(Rules.SealGuard),_=>""
    };
    bool Wears(int seal)=>a.gearRolls?.Any(r=>r?.Seal==seal)==true;
    int SealOffer=>1+(int)((uint)a.seed%3);
    int DefenseOffer=>4+(int)((uint)(a.seed^0x54ac)%5);
    void AcceptHunt()=>AcceptHunt(false);
    void AcceptHunt(bool defense){
        if(a.done[5]||a.pending!="5")return;
        a.pending="";a.done[5]=true;a.huntItem=a.stock;a.sealChoice=defense?DefenseOffer:SealOffer;
        var site=a.loc[5];
        for(int i=0;i<3;i++){
            V p=map.NearestFree(site+V.Right.Rotated(i*2.095f+a.seed%13)*96,9);
            Spawn(i==0?6:i==1?4:SealOffer==2?5:3,p);
            if(i==0)a.hunter=a.mobs[^1].id;
            Pop(3,p,64);
        }
        Say(Word("击败守印者，夺取印器","Defeat the keeper to claim the seal"));
        PhaseCue(.83f);Save();
    }
    bool saveSealDrop;
    void SealDrop(Mob m){
        a.hunter=0;saveSealDrop=true;
        var item=config.Items[a.huntItem];
        var roll=config.RollGear(a.seed^m.id,item,true,2);
        roll.Seal=a.sealChoice is >=1 and <=8?a.sealChoice:SealOffer;
        ScatterGear(m.p,a.seed,roll);Cue(3,1.3f);
        Say(Word("印器落地 · ","Sealed gear · ")+GearTitle(roll));
    }
}
