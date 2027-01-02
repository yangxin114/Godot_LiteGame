using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Customization;
using StatDef=Customization.CrossingBalance.Stat;

public partial class Crossing
{
    CrossingBalance Rules=>config.Balance;
    readonly Dictionary<string,int> draft=new();
    int statPage,pathPage;
    int PathBudget=>(a.stagedPaths?Rules.PathLevels.Count(level=>level<=a.level):a.level-1)*Rules.PointsPerLevel;
    int TrainingPoints=>Math.Max(0,(Demo?Rules.Paths.Length*Rules.PathCap:PathBudget)-a.paths.Values.Sum());
    float Cultivation(string key,bool preview=false){
        float total=0;
        foreach(var p in Rules.Paths){
            int n=a.paths.GetValueOrDefault(p.Id)+(preview?draft.GetValueOrDefault(p.Id):0);
            if(n!=0)total+=p.Bonus.GetValueOrDefault(key)*n;
        }
        return total;
    }
    float RuleFlat(string key){float flat=0,increased=0;engine?.Modifiers(key,out flat,out increased);return flat;}
    float Other(string key, CrossingCatalog.GearRoll arm=null)=>RuleFlat(key)+ShopBonus(key)+GazeBonus(key)+WeaponBonus(arm??(a.arm?.Weapon==a.weapon?a.arm:null),key)+(key switch{
        "crit"=>PowerOf(9)*a.perks[9],
        "speed"=>(a.rapid?.18f:0)+(a.burst>0?.4f:0)+a.perks[13]*PowerOf(13),
        "mana_regen"=>PowerOf(14)*a.perks[14],
        "move"=>EquippedValue("move_bonus")+(a.haste>0?a.speedBonus:0)+(a.burst>0?.2f:0),
        _=>0
    });
    float Stat(string key,bool preview=false,CrossingCatalog.GearRoll arm=null){
        var s=Rules.ById[key];
        float flat=0,increased=0;engine?.Modifiers(key,out flat,out increased);
        return Math.Min(s.Cap,(s.Base+GearSum(key)+Cultivation(key,preview)+Other(key,arm))*(1+increased))*StatRate(key);
    }
    float StatRate(string key)=>key=="mana_regen"&&a.gaze==1?1-GazeRate(1):1;
    float StatAfter(string key,float addition){
        float rate=StatRate(key);
        return Math.Min(Rules.ById[key].Cap*rate,Stat(key)+addition*rate);
    }
    float IncomingGuard(Danger source,bool preview=false){
        float armor=Stat("armor",preview);
        float reduction=source switch{
            Danger.Arrow or Danger.Bone=>Stat("ward",preview),
            Danger.Crosscut or Danger.Rupture or Danger.Echo or Danger.Gate or Danger.Blast=>Stat("rift",preview),
            _=>armor/(Rules.ArmorScale+armor)
        };
        string ward=GuardKey(source);
        float remaining=(1-reduction)*(1-Stat(ward,preview));
        var e=ThreatType(source);
        if(e!=Element.Plain)remaining*=1-Stat(TypeKey(e)+"_resist",preview);
        if((Wears(4)&&a.parryUntil>a.time)||(Wears(7)&&ward=="fire_ward")||
            (Wears(8)&&a.standing>=.6f&&ward=="earth_ward"))remaining*=1-Rules.SealGuard;
        if(a.hurt<1)remaining*=EquippedValue("rapid_guard",1);
        if(a.hurt>=5)remaining*=EquippedValue("first_guard",1);
        if(a.shield&&a.hurt>6)remaining*=.75f;
        return Math.Clamp(1-remaining,0,Rules.ReductionCap);
    }
    static string GuardKey(Danger source)=>source switch{
            Danger.Gate or Danger.Bone=>"metal_ward", Danger.Crosscut=>"water_ward",
            Danger.Arrow or Danger.Blast=>"fire_ward", Danger.Rupture or Danger.Echo or Danger.Rush=>"earth_ward",
            _=>"wood_ward"
        };
    float TargetFactor(Mob m,float conditionBonus=0,LaunchStats launch=null){
        float f=1+conditionBonus;
        if(a.gaze==0&&m.hp<m.max*.5f)f+=GazePower(0,a.gazeRank)/100f;
        if(Heavy(m))f+=Stat("metal_edge")*(m.fracture>a.time?2:1);
        if(m.hp<m.max*.5f)f+=Stat("wood_edge");
        if(m.slow>0||m.stagger>0)f+=Stat("water_edge");

        if(m.wind>0||m.rush>0)f+=Stat("earth_edge");
        if(Heavy(m) || a.lantern!=0&&a.lantern==m.id)f+=launch?.Elite??Stat("elite");
        if(m.hp<=m.max*Rules.ExecuteAt)f+=launch?.Execute??Stat("execute");
        if(m.stagger>0)f*=1+Rules.StaggerBonus;
        if(Boss(m)&&a.boss&&m.stagger<=0&&m.fracture<=a.time)f*=1-Rules.BoneGuard*(1-(launch?.Breach??Stat("breach")));
        if(Boss(m)&&m.wind>0&&a.guardPhase==0)f*=1-Rules.FirstGuard*(1-(launch?.Breach??Stat("breach")));
        if(Boss(m)&&a.guardPhase>0&&m.fracture>a.time)f*=1+Rules.FractureBonus*(launch?.Breach??Stat("breach"));
        if(Elite(m)&&m.wind>0)f*=1-Rules.HeavyReduction*(1-(launch?.Breach??Stat("breach")));
        return telemetry.Source=="fire"?f*TrailPower:f;
    }
    float TrailPower=>1+Stat("fire_edge");
    float DodgeTime=>Rules.RollTime*(1+GazeRate(2))*(1-Stat("dash_cd"));
    void TideRefund(){
        if(Wears(6)&&a.rolls<2)a.roll=Math.Max(0,a.roll-Rules.TideDash);
    }
    void Sustain(float dt){
        if(a.rootAt>0&&a.time>=a.rootAt){
            a.rootAt=0;
            if(Wears(5)&&a.hp>0&&a.hp<a.max){
                Heal(Rules.RootHeal);Flash(a.p,16,Jade,SealName(5));
            }
        }
        // Refill continuously so two hits across a clock boundary cannot collect two full allowances.
        a.drained=Math.Max(0,a.drained-dt*Rules.DrainLimit);
        float cap=Stat("barrier");
        a.barrierHp=Math.Min(cap,a.barrierHp+(a.hurt>=Rules.BarrierDelay?dt*Rules.BarrierRate:0));
    }
    void Drain(float dealt){
        if(training&&!a.boss||a.hp<=0||a.hp>=a.max||dealt<=0||!float.IsFinite(dealt))return;
        float heal=Math.Min(a.max-a.hp,Math.Min(dealt*Stat("siphon"),Rules.DrainLimit-a.drained));
        if(heal<=0)return;
        Heal(heal);a.drained+=heal;
    }
    void RestoreGrowth(){
        a.paths??=new();a.ranks??=new();
        foreach(var id in a.paths.Keys.ToArray()){
            if(!Rules.Paths.Any(p=>p.Id==id))a.paths.Remove(id);
            else a.paths[id]=Math.Clamp(a.paths[id],0,Rules.PathCap);
        }
        if(a.paths.Values.Sum()>PathBudget){
            int left=PathBudget;
            foreach(var id in a.paths.Keys.ToArray()){a.paths[id]=Math.Min(left,a.paths[id]);left-=a.paths[id];}
        }
        foreach(var id in a.ranks.Keys.ToArray()){
            int rank=a.ranks[id];
            if(rank>Rules.SkillMax)a.spent=Math.Max(0,a.spent-(rank-Rules.SkillMax));
            if(!config.Skills.ContainsKey(id))a.ranks.Remove(id);
            else a.ranks[id]=Math.Clamp(rank,1,Rules.SkillMax);
        }
        foreach(var r in a.arsenal.Append(a.arm))r.Forge=Math.Clamp(r.Forge,0,Rules.ForgeCosts.Length);
        a.barrierHp=Math.Clamp(a.barrierHp,0,Stat("barrier"));
    }
    void Allocate(string id){
        if(TrainingPoints<=draft.Values.Sum()||draft.GetValueOrDefault(id)+a.paths.GetValueOrDefault(id)>=Rules.PathCap)return;
        draft[id]=draft.GetValueOrDefault(id)+1;
    }
    void CommitPaths(){
        if(draft.Count==0||draft.Values.Sum()>TrainingPoints)return;
        foreach(var pair in draft)a.paths[pair.Key]=a.paths.GetValueOrDefault(pair.Key)+pair.Value;
        draft.Clear();Changed(Word("修行已生效","Applied"));
    }
    string StatValue(StatDef d,float f)=>d.Flat?$"{f:0.##}":$"{f:0.##%}";
    string StatLabel(StatDef d)=>Word(d.Name,d.English);
    string PathLabel(StatDef d)=>opt.locale=="en"?d.Id switch{
        "weapon"=>"Hit","crit_power"=>"Crit dmg","crit"=>"Crit","skill_power"=>"Spell","mana_regen"=>"MP/s",
        "speed"=>"AS","dash_cd"=>"Dash","move"=>"MS","ward"=>"Ward","barrier"=>"Shield","rift"=>"Rift",_=>d.English}:d.Id=="speed"?"攻速":d.Name;
    void StatsView(){
        Ledger(3);
        LedgerPanel(36,70,224,206,Gold);
        LedgerPanel(265,69,341,226,Jade);
        Stand(a.hero,new(55,85),30,Colors.White);
        T(Word("修行","Paths")+"   "+(TrainingPoints-draft.Values.Sum())+Word(" 点可用"," free"),76,89,12,Gold);
        for(int i=0;i<Rules.StatGroups.Length;i++){
            var group=Rules.StatGroups[i];int ix=i,x=271+i*41;
            string label=Word(group.Name=="招式减伤"?"减伤":group.Name,group.English);
            if(i==statPage||buttons.Count==cursor)Rect(x,70,40,24,new Color(Gold,i==statPage?.18f:.08f));
            if(i==statPage)Rect(x+4,93,32,1,Jade);
            T(label,x+20,86,Fit(label,11,39),i==statPage?Gold:Paper,true);
            buttons.Add((new Rect2(x,70,40,25),label,()=>statPage=ix));
        }
        if(Rules.Paths.Length>6)Btn(ButtonKind.Page,"▶",209,69,43,()=>pathPage=(pathPage+1)%((Rules.Paths.Length+5)/6));
        int j=0;
        foreach(var p in Rules.Paths.Skip(pathPage*6).Take(6)){
            int y=102+j++*29;
            int pending=draft.GetValueOrDefault(p.Id),n=a.paths.GetValueOrDefault(p.Id)+pending;
            var text=Word(p.Name,p.English)+$"   {n}/{Rules.PathCap}";
            Explain(new Rect2(45,y-2,164,29),p.Bonus.Keys.ToArray());
            T(text,47,y+10,Fit(text,12,89),pending>0?Jade:Paper);
            int stepWidth=40/Rules.PathCap;
            for(int rank=0;rank<Rules.PathCap;rank++)
                Rect(139+rank*stepWidth,y+5,Math.Max(1,stepWidth-1),4,
                    rank<n-pending?Gold:rank<n?Jade:new Color(Grey,.24f));
            string bonus=string.Join(" ",p.Bonus.Select(b=>PathLabel(Rules.ById[b.Key])+"+"+StatValue(Rules.ById[b.Key],b.Value)));
            T(bonus,47,y+24,Fit(bonus,10,155),Grey);
            Btn(ButtonKind.Step,"−",202,y,25,()=>{
                if(pending==1)draft.Remove(p.Id);
                else if(pending>1)draft[p.Id]=pending-1;
            },pending>0);
            Btn(ButtonKind.Step,"+",229,y,25,()=>Allocate(p.Id),n<Rules.PathCap&&TrainingPoints>draft.Values.Sum());
        }
        T(Word("属性","Stat"),277,106,10,Grey);
        string[] headers={Word("基础","Base"),Word("修行","Path"),Word("装备","Gear"),Word("其他","Other"),Word("生效","Total")};
        for(int h=0;h<5;h++)T(headers[h],358+h*49,106,10,Grey);
        StatDef focus=null; j=0;
        foreach(var d in Rules.StatGroups[statPage].Keys.Select(k=>Rules.ById[k])){
            int y=107+j++*17;
            bool over=new Rect2(272,y,330,17).HasPoint(InspectPointer);
            if(over)focus=d;
            float result=Stat(d.Id,true);
            Rect(272,y,330,16,new Color(Jade,over?.18f:j%2==0?.06f:.02f));
            float before=Stat(d.Id);
            if(result!=before){
                Rect(552,y,49,16,new Color(Gold,.18f));
                T(result>before?"↑":"↓",548,y+13,10,result>before?Jade:Red,true);
            }
            if(over)Rect(272,y,2,16,Gold);
            T(StatLabel(d),278,y+14,Fit(StatLabel(d),11,76),TypeInk(AttributeType(d.Id)));
            float[] values={d.Base,Cultivation(d.Id,true),GearSum(d.Id),Other(d.Id),result};
            if(StatRate(d.Id)!=1)values[3]-=result/StatRate(d.Id)-result;
            for(int i=0;i<5;i++){
                string value=values[i]==0?"—":StatValue(d,values[i]);
                T(value,358+i*49,y+14,Fit(value,11,47),i==4?Gold:i==1?Jade:Paper);
            }
        }
        string note=focus==null?Word("悬停查看效果 · 其他含武器、强化和临时状态","Hover for details · Other includes weapons, perks and buffs"):
            Explanation(focus.Id);
        if(focus!=null&&AttributeType(focus.Id)!=Element.Plain){
            var e=AttributeType(focus.Id);
            Copy(StatLabel(focus)+"   "+StatValue(focus,Stat(focus.Id,true))+Word("   上限 ","   Cap ")+StatValue(focus,focus.Cap),276,256,320,TextRole.Value);
            Copy(Word(focus.Hint,focus.Info),276,273,322,TextRole.Label);
            string extra=e==Element.Poison&&focus.Id=="poison_power"?PoisonSummary():
                e==Element.Soul?Word("本章暂未开放来源","No sources available yet"):
                focus.Id.EndsWith("_resist")?string.Join("   ",Enum.GetValues<Danger>().Where(d=>ThreatType(d)==e).Select(d=>Hazard(d)+" "+Percent(IncomingGuard(d,true)))):
                e is Element.Ember or Element.Rift?Word($"烬裂 +{Percent(Rules.CinderBoost)} · 闪避冷却−{Rules.CinderRefund}s · 间隔{Rules.ReactDelay}s",$"Rupture +{Percent(Rules.CinderBoost)} · dodge −{Rules.CinderRefund}s · lock {Rules.ReactDelay}s"):
                Word($"导电 +{Percent(Rules.DischargeBoost)} · 每个目标间隔{Rules.ReactDelay}s",$"Surge +{Percent(Rules.DischargeBoost)} · {Rules.ReactDelay}s per foe");
            Copy(extra,276,290,320,TextRole.Note);
        }else if(hoveredStats!=null){
            for(int i=0;i<hoveredStats.Length;i++){
                string line=Explanation(hoveredStats[i]);
                T(line,276,256+i*16,Fit(line,11,325),Jade);
            }
            hoveredStats=null;
        }else{
            T(note,276,256,Fit(note,11,325),Jade);
            string defense=Word("当前减伤    近战 ","Reduction    melee ")+Percent(IncomingGuard(Danger.Strike,true))+Word("   箭矢 ","   arrows ")+Percent(IncomingGuard(Danger.Arrow,true))+Word("   落闸 ","   gate ")+Percent(IncomingGuard(Danger.Gate,true));
            T(defense,276,272,Fit(defense,11,325),Gold);
            string shield=Word("灯盾 ","Shield ")+$"{a.barrierHp:0.#}/{Stat("barrier",true):0.#}  "+Word("无伤 ","Safe ")+Rules.BarrierDelay+"s  +"+Rules.BarrierRate+"/s";
            T(shield,276,289,Column(11,320),Paper);
            T(Word("减伤上限 ","Reduction cap ")+Percent(Rules.ReductionCap)+"   "+Word("汲生 ","Drain ")+Rules.DrainLimit+"/s",276,314,Column(11,228),Grey);
        }
        T(draft.Count==0&&feedback!=""?feedback:draft.Count==0?Word("点＋预览属性变化","Press + to preview"):Word($"预加 {draft.Values.Sum()} 点 · 亮格为变化",$"{draft.Values.Sum()} pending · Changes lit"),47,289,Column(11,212),Grey);
        Btn(ButtonKind.Quiet,Word("重置预览","Clear"),47,296,95,()=>draft.Clear());
        Btn(ButtonKind.Primary,Word("确认加点","Apply"),143,296,109,CommitPaths,draft.Count>0);
        Btn(ButtonKind.Return,Word("返回","Back"),511,296,87,()=>Page(0));
    }
}
