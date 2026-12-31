using Godot;
using System;
using System.Linq;

public partial class Crossing
{
    enum Danger { Unknown, Strike, Rush, Arrow, Blast, Gate, Rupture, Bone, Crosscut, Echo }
    bool retired;
    string DeathTip(){
        string source=a.lastDanger switch {
            Danger.Rush=>Word("冲锋 · 横向闪避，右键可打断蓄力","Rush · dodge sideways or interrupt with RMB"),
            Danger.Bone=>Word("骨雨 · 后撤，穿过箭隙","Bone rain · retreat into a gap"),
            Danger.Arrow=>Word("骨箭 · 横移躲开，优先处理弓骸","Arrow · strafe and target archers first"),
            Danger.Blast=>Word("自爆 · 离开腐胀尸的红圈","Blast · leave the red circle"),
            Danger.Crosscut=>Word("截江 · 红线合拢前进入青色通道","Crosscut · reach the jade lane before impact"),
            Danger.Gate=>Word("落闸 · 提前走出红色闸道","Gate · leave the marked lane"),
            Danger.Echo=>Word("骨鸣 · 骨雨后离开脚下红圈，趁百骸破势反击","Echo · leave the circle after the volley, then counter"),
            Danger.Rupture=>Word("裂地 · 金圈收拢前离开红圈","Rupture · leave before the gold ring closes"),
            _=>Word("近战 · 拉开距离，保留一次闪避","Melee · keep a dash in reserve")
        };
        return Word("致命伤 ","Fatal hit ")+a.lastDamage.ToString("0.##")+"  ·  "+source;
    }
    void RetryRun(int depth){
        hero=a.hero;weapon=a.starter<0?a.weapon:a.starter;
        chosenTide=Math.Clamp(depth,0,HighestTide);
        buttons.Clear();consumedLeft=true;
        Begin();
    }
    void Results(){
        bool won=screen=="win";
        string title=won?L("过闸 · 寨灯重燃"):retired?Word("收兵 · 返回归墟","Expedition retired"):L("归魂 · 灯下重逢");
        string info=won?(profile.wins==1?Word("旧世猎人已加入营地","The Hunter joined camp"):Word("荒村的灯又亮了","The village lights burn again")):
            retired?Word("已获得的灯芯已带回营地","Earned wicks retained"):DeathTip();
        T(title,320,95,19,Gold,true);
        T(info,320,121,Fit(info,12,388),won||retired?Paper:new Color("ffa18c"),true);
        Rect(135,133,370,1,new Color(Jade,.3f));
        string[] names={Word("击杀","Kills"),Word("最高连斩","Best chain"),Word("完美闪避","Dodges"),Word("受击","Hits taken")};
        int[] values={a.kills,a.bestChain,a.dodges,a.hitsTaken};
        for(int j=0;j<4;j++){
            T(names[j],181+92*j,151,10,Grey,true);
            T(values[j].ToString(),181+92*j,173,16,Jade,true);
        }
        string summary=TideName(Depth)+$"    Lv.{a.level}    {(int)a.time/60:00}:{(int)a.time%60:00}    "+Word("灯芯 +","Wicks +")+a.earned;
        T(summary,320,200,12,Gold,true);
        if(!unlockedTide)T(Word("借势击杀 ","Terrain kills ")+a.terrainKills+Word("   打断 ","   Interrupts ")+a.interrupts+Word("   营地灯芯 ","   Wicks ")+profile.lamps,320,223,10,Grey,true);
        if(unlockedTide)T(Word("新难度已解锁  ","Unlocked  ")+TideName(HighestTide),320,223,11,Jade,true);
        Btn(ButtonKind.Return,L("返回归墟营地"),134,248,171,()=>{DetachActors();screen="camp";});
        Btn(ButtonKind.Primary,unlockedTide?Word("挑战下一难度","Next difficulty"):Word("同难度再战","Retry difficulty"),
            314,248,191,()=>RetryRun(unlockedTide?HighestTide:Depth));
    }

    Prize BestUnclaimed()=>a.drops.Where(d=>d.gear!=null)
        .OrderByDescending(d=>d.gear.Seal>0).ThenByDescending(d=>QualityRank(d.gear))
        .ThenBy(d=>d.p.DistanceSquaredTo(a.p)).FirstOrDefault();
    void ReturnForLoot(){
        var target=BestUnclaimed();
        if(target==null)return;
        lootPin=null;MarkLoot(target);a.pending="";queued=Intent.None;
        Say(Word("已标记 · ","Tracking · ")+GearTitle(target.gear));
    }
    void EntranceNotice(){
        int left=a.drops.Count(d=>d.gear!=null);
        string note=left>0?Word("地面尚有 ","Unclaimed gear: ")+left+Word(" 件装备，过闸后将消失"," · lost on entry"):
            Word($"入场恢复 {Rules.GateHeal} 点生命 · 无法返回荒村",$"Entry heals {Rules.GateHeal} HP · no return to the village");
        if(a.hunter>0&&left>0)note=Word($"尚有 {left} 件装备和守印者 · 入场后无法返回",$"{left} drops and a live keeper · no return");
        else if(a.hunter>0)note=Word("守印者仍在荒村 · 入场将放弃印器","Keeper still alive · entry forfeits the seal");
        T(note,320,left>0?265:232,Fit(note,11,370),left>0||a.hunter>0?Gold:Grey,true);
        if(a.bag.Any(r=>a.gear[config.Items[r.Item].Slot]<0))
            T(Word("背包里有可填补空槽的装备","Equipment available for empty slots")+"  ["+KeyName(11)+"]",320,left>0?282:252,11,Jade,true);
    }
}
