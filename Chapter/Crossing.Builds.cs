using Godot;
using System;
using System.Linq;
using Roll=Customization.CrossingCatalog.GearRoll;
using Link=Customization.CrossingCatalog.Resonance;
using V=Godot.Vector2;

public partial class Crossing
{
    bool Proven=>Demo||a.proven||a.waves>0||a.boss;
    bool Linked(Link r)=>Proven&&Has(r.First)&&Has(r.Second);
    bool Completes(Link r,int id)=>!Linked(r) && (id==r.First&&Has(r.Second)||id==r.Second&&Has(r.First));
    string LinkName(Link r)=>Word(r.Name,r.English);
    string LinkHint(Link r)=>Word(r.Description,r.Hint).Replace("{hits}",r.Hits.ToString());
    string LinkPreview(int id){
        var r=config.Links.FirstOrDefault(l=>Completes(l,id)) ??
              config.Links.FirstOrDefault(l=>l.First==id||l.Second==id);
        if(r==null || Linked(r))return "";
        if(Active>=0 && !string.IsNullOrEmpty(config.Perks[r.Second].Skill) && Active!=r.Second)return "";
        if(!Proven)return Word("守过首潮或击败精英后联动","Survive a wave or beat an elite to link");
        string need=Completes(r,id)?Word("激活 ","Unlock "):"+ "+Perks[r.First==id?r.Second:r.First]+" → ";
        return need+LinkName(r)+" · "+LinkHint(r);
    }
    int[] RollChoices(bool redraw){
        var ids=Enumerable.Range(0,config.Perks.Length)
            .Where(i=>(!Has(i)||config.Perks[i].Repeatable) &&
                (i>1||!Has(0)&&!Has(1)) && (Active<0||string.IsNullOrEmpty(config.Perks[i].Skill)) &&
                (i!=7||profile.forge) && (i!=8||profile.library))
            .OrderBy(_=>RandomSource.RangeInt(0,int.MaxValue)).ToList();
        if(redraw)return ids.OrderBy(i=>a.cards.Contains(i)).Take(3).ToArray();
        if(a.level==2)return new[]{0,1,2};
        if(a.level==3){
            var match=ids.Where(id=>config.Links.Any(r=>Completes(r,id)));
            return match.Concat(ids.Where(i=>!string.IsNullOrEmpty(config.Perks[i].Skill)).Take(1))
                .Concat(ids.Where(i=>string.IsNullOrEmpty(config.Perks[i].Skill)).Take(1))
                .Concat(ids).Distinct().Take(3).ToArray();
        }
        return ids.Take(3).ToArray();
    }
    void Redraw(){
        if(!CanRedraw||a.pending!="upgrade")return;
        var options=RollChoices(true);
        if(options.Length!=3||options.All(a.cards.Contains))return;
        a.cards=options;if(LegacyReady("scribe"))a.charges--;else profile.redraw=false;cursor=0;
        UpgradeOffered();Cue(3,1.27f);Save();
    }
    void BuyRedraw(){
        if(profile.active!=null||!profile.forge||profile.redraw||profile.lamps<3)return;
        profile.lamps-=3;profile.redraw=true;Sound(6);Save();
    }

    void ResolveBuild(float dt){
        if(a.thunder){a.thunder=false;Arc(a.p,Rules.ThunderTargets,Rules.ThunderRadius,Rules.ThunderDamage);Pop(3,a.p,120);}
        if(a.dashTime>0 && !a.ignited && Linked(config.Links[0])){
            var fire=a.zones.FirstOrDefault(z=>z.kind==1 && z.p.DistanceTo(a.p)<=z.r);
            if(fire!=null){
                a.ignited=true;a.zones.Remove(fire);
                var r=config.Links[0];
                Pop(2,fire.p,r.Radius*2);Cue(7,.8f,-2);Area(fire.p,r.Radius,r.Damage);
                Flash(fire.p,0,Gold,LinkName(r));
            }
        }
        if(a.sweeps>0 && (a.sweepTimer-=dt)<=0){
            var r=config.Links[2];
            a.sweeps--;a.sweepTimer=r.Period;
            Pop(0,a.p,r.Radius*2,a.sweeps*2);Cue(1,1.3f-Math.Min(2,a.sweeps)*.15f,-5);
            Area(a.p,r.Radius,r.Damage);
        }
    }
    void Arc(V at,int count,float radius,float power,bool direct=false){
        Via("skill",()=>{
            foreach(var m in a.mobs.Where(m=>m.hp>0 && m.p.DistanceTo(at)<radius &&
            (!InVillage||map.Line(at,m.p,1))).OrderBy(m=>m.p.DistanceSquaredTo(at)).Take(count)){
            Flash(at,0,Jade,"",m.p);Hit(m,power,direct);
        }
        });
    }

    string SealName(int id)=>id switch{
        1=>Word("余火","Ember"),2=>Word("双鸣","Twin"),3=>Word("惊蛰","Thunder"),_=>""
    };
    string SealEffect(int id)=>id switch{
        1=>Word($"闪避起点留下 {Rules.EmberSeconds} 秒火带",$"Leave fire on dodge for {Rules.EmberSeconds}s"),
        2=>Word("武器技追加两枚穿透弹","Weapon skill fires 2 extra bolts"),
        3=>Word($"完美闪避电击 {Rules.ThunderTargets} 敌",$"Perfect dodge zaps {Rules.ThunderTargets} foes"),_=>""
    };
    bool Wears(int seal)=>a.gearRolls?.Any(r=>r?.Seal==seal)==true;
    int SealOffer=>1+(int)((uint)a.seed%3);
    void AcceptHunt(){
        if(a.done[5]||a.pending!="5")return;
        a.pending="";a.done[5]=true;a.huntItem=a.stock;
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
        var roll=config.RollGear(a.seed^m.id,item);
        for(int j=0;j<12 && QualityRank(roll)<2;j++)roll=config.RollGear(unchecked(a.seed+7919*(j+1)),item);
        roll.Seal=SealOffer;
        ScatterGear(m.p,a.seed,roll);Cue(3,1.3f);
        Say(Word("印器落地 · ","Sealed gear · ")+GearTitle(roll));
    }
}
