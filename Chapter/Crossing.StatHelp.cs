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
        string detail=key switch{
            "execute"=>Word("目标生命不高于 ","Target HP ≤ ")+Percent(Rules.ExecuteAt)+Word(" 时增伤",""),
            "armor"=>Word("近战与冲锋减伤 ","Melee and rush reduction ")+Percent(Stat(key,true)/(Rules.ArmorScale+Stat(key,true))),
            "barrier"=>Word($"无伤 {Rules.BarrierDelay}s 后每秒回 {Rules.BarrierRate} 点，先抵伤",$"Absorbs first, +{Rules.BarrierRate}/s after {Rules.BarrierDelay}s safe"),
            "siphon"=>Word("直接伤害吸血，每秒最多 ","Direct damage heals up to ")+Rules.DrainLimit+Word(" 点","/s"),
            "breach"=>Word("仅穿透铁甲尸将蓄力时的减伤","Bypasses part of the armored windup guard"),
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
        Rect(83,y,474,height,new Color("071216f2"));Rect(83,y,2,height,Jade);
        for(int i=0;i<count;i++){
            var text=Explanation(hoveredStats[i]);T(text,320,y+16+i*16,Fit(text,11,450),Paper,true);
        }
    }
}
