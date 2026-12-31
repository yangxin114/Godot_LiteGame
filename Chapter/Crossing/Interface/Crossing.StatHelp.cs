using Godot;
using System;
using System.Linq;
using Roll=Customization.CrossingCatalog.GearRoll;

public partial class Crossing
{
    string[] hoveredStats;
    void Explain(Rect2 bounds,params string[] keys){
        if(keys.Length>0&&bounds.HasPoint(InspectPointer))hoveredStats=keys;
    }
    void ExplainArm(Rect2 bounds,Roll arm){
        if(arm==null||!bounds.HasPoint(InspectPointer))return;
        var path=Rules.TemperPaths.FirstOrDefault(p=>p.Id==arm.Temper);
        var keys=arm.Trait>0&&arm.Trait<=Rules.Traits.Length?new[]{Rules.Traits[arm.Trait-1].Stat}:new[]{"weapon"};
        Explain(bounds,path==null?keys:keys.Concat(path.Bonus.Keys).Distinct().ToArray());
    }
    string Explanation(string key){
        if(key=="max_hp")return Word("生命上限 · 换装保留当前生命比例","Max HP · swapping keeps the same HP ratio");
        var d=Rules.ById[key];
        if(key.EndsWith("_ward")){
            var totals=Enum.GetValues<Danger>().Where(danger=>danger!=Danger.Unknown&&GuardKey(danger)==key)
                .Select(danger=>Hazard(danger)+Percent(IncomingGuard(danger,screen=="gear"&&sheet==3)));
            return StatLabel(d)+Word(" · 综合减伤 "," · Total ")+string.Join("  ",totals)+Word("  总上限 ","  Limit ")+Percent(Rules.ReductionCap);
        }
        string detail=key switch{
            "heal"=>Word("强化治疗术和逐月弩回春，不影响汲生与补给","Boosts healing spells and Renewal, not drain or supplies"),
            "shock_power"=>Word($"雷击命中迟缓目标增伤{Percent(Rules.DischargeBoost)}，每敌间隔{Rules.ReactDelay}s",$"Shock slowed targets for +{Percent(Rules.DischargeBoost)} every {Rules.ReactDelay}s per foe"),
            "poison_power"=>PoisonSummary(),
            "bleed"=>Word($"物理直击附加 {Rules.BleedTicks*Rules.PoisonInterval}s 流血 · 毒发 ×{Rules.BloodSpeed}，总量不变",$"Physical hits bleed for {Rules.BleedTicks*Rules.PoisonInterval}s · poison ticks ×{Rules.BloodSpeed}"),
            "ember_power"=>Word($"火球、扇、火带与踏焰留烬印{Rules.CinderTime}s，接隙蚀引爆",$"Fireballs, fan, trails and Firestep mark for {Rules.CinderTime}s. Follow with Rift"),
            "riftbite_power"=>Word($"星陨、坠星或武器技打裂纹，耗印增伤{Percent(Rules.CinderBoost)}，闪避冷却−{Rules.CinderRefund}s",$"Starfall, Aftershock or special on fracture: mark +{Percent(Rules.CinderBoost)}, dodge −{Rules.CinderRefund}s"),
            "fire_edge"=>Word("火带和踏焰独立增幅，火球直击不加成","Multiplies trails and Firestep, not direct fireballs"),
            "charge_gain"=>Word($"手动直击每{Rules.StrikeDelay}s获{Rules.StrikeCharge}源质，会心改为{Rules.CriticalCharge}。爆发中暂停",$"Manual hit every {Rules.StrikeDelay}s: +{Rules.StrikeCharge}, crit +{Rules.CriticalCharge}. Off during burst"),
            "execute"=>Word("目标生命不高于 ","Target HP ≤ ")+Percent(Rules.ExecuteAt)+Word(" 时增伤",""),
            "armor"=>Word("近战与冲锋减伤 ","Melee and rush reduction ")+Percent(Stat(key,true)/(Rules.ArmorScale+Stat(key,true))),
            "barrier"=>Word($"无伤 {Rules.BarrierDelay}s 后每秒回 {Rules.BarrierRate} 点，先抵伤",$"Absorbs first, +{Rules.BarrierRate}/s after {Rules.BarrierDelay}s safe"),
            "siphon"=>Word("手动直击按扣血回复，额度每秒恢复 ","Manual drain budget refills ")+Rules.DrainLimit+Word(" 点","/s"),
            "metal_edge"=>Word($"尸将与百骸增伤，打断后裂纹期间翻倍，最长{Rules.MarkSeconds}s",$"Double vs fractured armored foes & boss for up to {Rules.MarkSeconds}s"),
            "water_edge"=>Word($"迟缓或破势增伤。两者并存每{Rules.ThawDelay}s延长破势，10%延长0.1s",$"Slow or stagger bonus. Both add 0.1s per 10% every {Rules.ThawDelay}s"),
            "earth_edge"=>Word("蓄力或冲锋时增伤。打断时每10%延长破势0.1s","Bonus vs windup or rush. Interrupt adds 0.1s per 10%"),
            "wood_edge"=>Word($"敌半血下增伤。同敌手动三击间隔≥{Rules.SeedInterval}s，回灵{Rules.SeedMana}或踏焰标记",$"Below half HP bonus. 3 manual hits ≥{Rules.SeedInterval}s apart give {Rules.SeedMana} MP or mark"),
            "rift"=>Word("抵御落闸、截江、裂地、骨鸣与自爆","Gate, crosscut, echo, rupture and blast resistance"),
            _=>Word(d.Hint,d.Info)
        };
        return StatLabel(d)+"  ·  "+detail+Word("   上限 ","   Cap ")+StatValue(d,d.Cap);
    }
    void DrawStatHelp(){
        if(hoveredStats==null||settings||quitAsk||screen!="gear"&&a.pending!="upgrade")return;
        // No button or mouse capture. Use the margin furthest from the pointer.
        int count=Math.Min(4,hoveredStats.Length),height=10+count*16;
        int y=InspectPointer.Y<180?351-height:screen=="gear"?68:9;
        if(screen=="gear"&&sheet==2&&InspectPointer.Y<155)y=167;
        Rect(83,y,474,height,new Color("071216f2"));Rect(83,y,2,height,Jade);
        for(int i=0;i<count;i++){
            var text=Explanation(hoveredStats[i]);T(text,95,y+16+i*16,Fit(text,11,450),Paper);
        }
    }
}
