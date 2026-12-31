using Godot;
using System;
using System.Linq;

public partial class Crossing
{
    bool retired;
    string Hazard(Danger d)=>d switch{
        Danger.Bone=>Word("骨雨","Bone rain"),Danger.Gate=>Word("落闸","Gate"),
        Danger.Rush=>Word("冲锋","Rush"),Danger.Echo=>Word("骨鸣","Echo"),
        Danger.Rupture=>Word("裂地","Rupture"),Danger.Crosscut=>Word("截江","Crosscut"),
        Danger.Blast=>Word("自爆","Blast"),Danger.Arrow=>Word("箭","Arrow"),
        _=>Word("近战","Melee")
    };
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
        string breakdown=Word($"兵刃等 {a.weaponTotal:0}   术法 {a.spellTotal:0}   借势 {a.terrainTotal:0}   治疗 {a.restored:0}   盾 {a.shielded:0}   溢源 {a.overflow:0}",$"Arms+ {a.weaponTotal:0}  Arts {a.spellTotal:0}  Terrain {a.terrainTotal:0}  Heal {a.restored:0}  Ward {a.shielded:0}  Lost {a.overflow:0}");
        T(breakdown,320,298,Fit(breakdown,11,390),Paper,true);
        if(a.vow>=0)T(GazeName(a.vow)+" · "+VowTask(a.vow)+(a.vowDone?Word(" · 已进阶"," · Rank unlocked"):Word(" · 未完成"," · Incomplete")),320,315,Column(11,386),Gold,true);
        T(title,320,95,19,Gold,true);
        T(info,320,121,Fit(info,13,388),won||retired?Paper:new Color("ffa18c"),true);
        Rect(135,133,370,1,new Color(Jade,.3f));
        string[] names={Word("击杀","Kills"),Word("最高连斩","Best chain"),Word("完美闪避","Dodges"),Word("受击","Hits taken")};
        int[] values={a.kills,a.bestChain,a.dodges,a.hitsTaken};
        for(int j=0;j<4;j++){
            T(names[j],181+92*j,151,Column(11,90),Grey,true);
            T(values[j].ToString(),181+92*j,175,Column(18,90),Jade,true);
        }
        string summary=TideName(Depth)+$"    Lv.{a.level}    {(int)a.time/60:00}:{(int)a.time%60:00}    "+Word("灯芯 +","Wicks +")+a.earned;
        T(summary,320,200,Column(13,365),Gold,true);
        if(!won&&!retired){
            string Loss(Danger d,float hp)=>Hazard(d)+(hp>0?$" −{hp:0.##}":Word(" 挡下"," blocked"));
            string trail=(a.hitsTaken>=3&&a.earlierDanger!=Danger.Unknown?Loss(a.earlierDanger,a.earlierLoss)+"  →  ":"")+
                (a.hitsTaken>=2&&a.priorDanger!=Danger.Unknown?Loss(a.priorDanger,a.priorLoss)+"  →  ":"")+Loss(a.lastDanger,a.lastDamage);
            T(trail,320,220,Fit(trail,11,362),Grey,true);
        }
        else if(!unlockedTide)T(Word("借势击杀 ","Terrain kills ")+a.terrainKills+Word("   打断 ","   Interrupts ")+a.interrupts+Word("   营地灯芯 ","   Wicks ")+profile.lamps,320,223,10,Grey,true);
        if(unlockedTide)T(Word("新难度已解锁  ","Unlocked  ")+TideName(HighestTide),320,223,11,Jade,true);
        string recap=won||retired
            ?Word($"连招 {a.reactions} 次 · 借势 {a.terrainKills} 敌",$"Reactions {a.reactions} · Terrain kills {a.terrainKills}")
            :Word($"末击 {a.lastRaw:0.#}  减免 {Math.Max(0,a.lastRaw-a.lastShield-a.lastDamage):0.#}  盾吸收 {a.lastShield:0.#}  失血 {a.lastDamage:0.#}",$"Raw {a.lastRaw:0.#}  Blocked {Math.Max(0,a.lastRaw-a.lastShield-a.lastDamage):0.#}  Ward {a.lastShield:0.#}  HP {a.lastDamage:0.#}");
        T(recap,320,240,Fit(recap,11,370),Jade,true);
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
