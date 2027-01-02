using System;
using System.Linq;
using Customization;

public partial class Crossing
{
    void CheckStats(){
        chosenTide=0;Begin();ClearEnemies();a.level=8;Page(3);
        Allocate("iron");Allocate("vow");
        if(TrainingPoints!=6||Stat("armor")!=0||Stat("armor",true)<=0)throw new Exception("preview isolation");
        CommitPaths();Save();RestoreProfile();Begin(true);
        if(TrainingPoints!=4||Stat("armor")<=0||a.paths["vow"]!=1)throw new Exception("path save");
        Equip(0,Fixed(0,"rare",("stat_ward",.1f),("stat_rift",.12f),("stat_barrier",6)));
        a.hurt=6;a.immune=0;a.barrierHp=0;
        Sustain(1);
        float hp=a.hp,shield=a.barrierHp;
        if(shield!=Rules.BarrierRate||IncomingGuard(Danger.Arrow)<.099f||IncomingGuard(Danger.Gate)<.119f)throw new Exception("ward types");
        float expected=10*Threat.Damage*(1-IncomingGuard(Danger.Arrow));
        Hurt(10,Danger.Arrow);Sustain(1);
        if(Math.Abs(hp-a.hp+shield-expected)>.01f||a.barrierHp!=0)throw new Exception("shield order and delay");
        a.hurt=10;Sustain(20);Equip(0,Fixed(0,"rough"));
        if(a.barrierHp!=Stat("barrier"))throw new Exception("shield swap");
        Equip(2,Fixed(4,"rare",("stat_siphon",.022f),("stat_elite",.1f),("stat_execute",.1f)));
        a.hp=50;Drain(1000);Drain(1000);
        if(a.hp!=50+Rules.DrainLimit)throw new Exception("drain cap");
        ClearEnemies();Spawn(6,a.p);var m=a.mobs[0];m.wind=1;m.hp=m.max*.2f;
        float factor=TargetFactor(m);
        Equip(0,Fixed(0,"fine",("stat_breach",.3f)));
        if(factor<=1-Rules.HeavyReduction||TargetFactor(m)<=factor)throw new Exception("finisher and breach");
        for(int i=0;i<300;i++){
            var roll=config.RollGear(i,config.Items[0]);
            if(roll.Affixes.Distinct().Count()!=roll.Affixes.Length)throw new Exception("duplicate affix");
        }
        a.drained=0;hp=a.hp;m.hp=m.max=500;
        Arc(a.p,1,150,10);
        if(a.hp!=hp)throw new Exception("passive arc drain");
        Arc(a.p,1,150,10,true);
        if(a.hp<=hp)throw new Exception("direct arc drain");
        a.arm.Trait=5;
        if(Stat("elite")<=.1f)throw new Exception("weapon trait pool");
        a.ranks[Primary.Id]=Rules.SkillMax+1;a.spent=4;
        a.paths["iron"]=Rules.PathCap+2;
        RestoreGrowth();
        if(a.spent!=3||Rank(Primary)!=Rules.SkillMax||a.paths["iron"]!=Rules.PathCap)throw new Exception("growth migration");
        var bad=CrossingBalance.Load();bad.ReductionCap=1;
        try{bad.Validate();throw new Exception("invalid reduction accepted");}catch(InvalidOperationException){}
        CheckDamageTypes(m);
        CheckCombatLimits(m);
        Godot.GD.Print("STATS PASS");
    }
    void CheckVenom(Mob m){
        ClearPoison(m);
        if(ThreatType(Danger.Blast)!=Element.Poison||ThreatType(Danger.Arrow)!=Element.Ember)throw new Exception("poison guard");
        for(int i=0;i<Rules.PoisonLimit;i++)ApplyPoison(m,10);
        var first=m.venom[0];ApplyPoison(m,1);
        if(m.venom.Count!=Rules.PoisonLimit||m.venom[0]!=first)throw new Exception("weak poison");
        ApplyPoison(m,20);
        if(m.venom.Contains(first))throw new Exception("replace poison");
        ClearPoison(m);ApplyPoison(m,40);
        float start=m.hp,total=m.venom[0].Remaining;
        m.bleedTime=Rules.PoisonInterval; m.bleedSource="weapon";
        TickPoison(m,Rules.PoisonInterval/Rules.BloodSpeed);
        if(m.venom[0].ticks!=Rules.PoisonTicks-1)throw new Exception("toxic blood");
        m.bleedTime=0;TickPoison(m,Rules.PoisonInterval*(Rules.PoisonTicks-1));
        if(m.venom.Count!=0||Math.Abs(start-m.hp-total)>.003f)throw new Exception("poison total");
        ApplyPoison(m,20);TickPoison(m,Rules.PoisonInterval);start=m.hp;total=m.venom[0].Remaining;
        var fan=new Shot{element=Element.Ember,automatic=true};
        FanHit(fan,m,false);if(m.venom.Count!=1)throw new Exception("unmarked fire");
        fan.detonate=true;FanHit(fan,m,false);FanHit(fan,m,false);
        if(m.venom.Count!=0||Math.Abs(start-m.hp-total*Rules.PoisonMain)>.003f)throw new Exception("poison burst");
        ClearPoison(m);m.cinder=0;Godot.GD.Print("VENOM PASS");
    }
    void CheckDamageTypes(Mob m){
        foreach(var key in Customization.CrossingBalance.TypeKeys){
            var cast=new Customization.CrossingCatalog.Cast{Form="projectile",Damage=key};
            var kind=SpellType(cast);
            if(TypeKey(kind)!=key||AttributeType(key+"_power")!=kind||AttributeType(key+"_resist")!=kind)
                throw new Exception("Damage registry mismatch "+key);
        }
        var previous=EquippedRoll(0);
        Equip(0,Fixed(0,"rare",("stat_ember_power",.1f),("stat_riftbite_power",.12f),("stat_shock_power",.15f)));
        m.hp=m.max=10000;m.wind=m.stagger=m.slow=0;
        a.rolls=1;a.roll=Rules.RollTime;
        void Strike(Element element,float scale){
            float hp=m.hp,expected=10*HitPower*TargetFactor(m)*scale;
            Hit(m,10,element:element);
            if(Math.Abs(hp-m.hp-expected)>.002f)throw new Exception("typed hit "+element);
        }
        Strike(Element.Plain,1);Strike(Element.Frost,1);Strike(Element.Poison,1);Strike(Element.Soul,1);
        Strike(Element.Ember,1.1f);Strike(Element.Rift,1.12f*(1+Rules.CinderBoost));
        if(m.cinder>0||Math.Abs(a.roll-Rules.RollTime+Rules.CinderRefund)>.001f)throw new Exception("cinder cost");
        Strike(Element.Ember,1.1f);Strike(Element.Rift,1.12f);
        // 15% from the rolled affix plus 3% innate lightning on 引电铜环.
        const float shockScale=1.18f;
        m.slow=1;Strike(Element.Shock,shockScale*(1+Rules.DischargeBoost));Strike(Element.Shock,shockScale);
        m.slow=0;a.time+=Rules.CinderTime+Rules.ReactDelay;
        Strike(Element.Rift,1.12f);Strike(Element.Shock,shockScale);
        foreach(var type in new[]{Element.Frost,Element.Shock,Element.Ember,Element.Rift,Element.Poison}){
            Equip(0,Fixed(0,"rough"));
            var dangers=Enum.GetValues<Danger>();
            var baseline=dangers.Select(d=>IncomingGuard(d)).ToArray();
            Equip(0,Fixed(0,"fine",("stat_"+TypeKey(type)+"_resist",.1f)));
            foreach(var d in dangers){
                float expected=1-(1-baseline[(int)d])*(ThreatType(d)==type?.9f:1);
                if(Math.Abs(IncomingGuard(d)-Math.Min(expected,Rules.ReductionCap))>.001f)throw new Exception("resist "+type+" "+d);
            }
        }
        CheckVenom(m);
        Equip(0,previous);Godot.GD.Print("TYPED DAMAGE MARK COOLDOWN RESISTS PASS");
    }
    void CheckCombatLimits(Mob m){
        var original=EquippedRoll(0);
        // Deliberately impossible roll to stress every cap independently of loot tables.
        Equip(0,Fixed(0,"rare",config.Affixes.Where(x=>Rules.ById.ContainsKey(x.Stat)).Select(x=>(x.Id,10000f)).ToArray()));
        foreach(var d in Rules.Stats){
            float value=Stat(d.Id);
            if(!float.IsFinite(value)||value<0||value>d.Cap+.0001f||string.IsNullOrEmpty(Explanation(d.Id)))throw new Exception("stat bounds "+d.Id);
        }
        foreach(var danger in Enum.GetValues<Danger>().Where(d=>d!=Danger.Unknown)){
            a.hurt=10;a.immune=0;a.barrierHp=0;a.hp=a.max;
            float guard=IncomingGuard(danger);
            if(!float.IsFinite(guard)||guard<0||guard>Rules.ReductionCap||Stat(GuardKey(danger))<=0)throw new Exception("guard cap "+danger);
            Hurt(10,danger);
            if(Math.Abs(a.max-a.hp-10*Threat.Damage*(1-guard))>.011f)throw new Exception("actual guard "+danger);
        }
        a.hp=a.max/2;a.drained=0;a.regen=0;a.mp=0;a.charge=0;
        m.hp=m.max=100000;m.nextSeed=0;m.sprouts=0;
        float baseFactor=TargetFactor(m);
        telemetry.Via("fire",()=>{if(Math.Abs(TargetFactor(m)-baseFactor*(1+Stat("fire_edge")))>.0001f)throw new Exception("trail multiplier");});
        float start=a.hp;
        Hit(m,10,true,true);
        if(a.hp!=start||a.mp!=0||a.charge!=0||m.sprouts!=0)throw new Exception("automatic trigger leak");
        Hit(m,10,true);float charge=a.charge,mp=a.mp;
        for(int i=0;i<12;i++)Hit(m,10,true);
        if(a.charge!=charge||a.mp!=mp||m.sprouts!=1||charge<=0||mp<=0)throw new Exception("multi-hit budget");
        Drain(10000);Sustain(.25f);Drain(10000);
        if(Math.Abs(a.hp-start-1.25f*Rules.DrainLimit)>.001f)throw new Exception("drain refill");
        float before=a.restored,missing=a.max-a.hp;
        Heal(10000);Heal(10000);
        if(a.hp!=a.max||Math.Abs(a.restored-before-missing)>.001f)throw new Exception("overheal counted");
        a.hp=0;Heal(10);Drain(1000);
        if(a.hp!=0)throw new Exception("posthumous heal");
        a.hp=a.max;Equip(0,original);
        Godot.GD.Print("CAPS NINE GUARDS TRIGGERS RECOVERY PASS");
    }
}
