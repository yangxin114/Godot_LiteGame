using System;
using System.Linq;

public partial class Crossing
{
    string ChoiceDetail(int id){
        var perk=config.Perks[id];
        if(!string.IsNullOrEmpty(perk.Skill)){
            var cast=config.Skills[perk.Skill];
            var data=cast.Data;
            string result=cast.Form switch {
                "heal"=>"+"+$"{HealValue(cast):0.#} HP",
                "speed"=>Word("移速 ","Speed ")+$"+{HasteValue(cast):0%} · {StepTime(cast)}s",
                _=>Word("伤害 ","DMG ")+$"{SkillBase(cast)*HitPower:0.#}"+(cast.Form=="rain"?$" × {Waves(cast)}":Shots(cast)>1?$" × {Shots(cast)}":"")
            };
            return $"[{SlotKey(3)}]  {result}    {SkillCost(cast):0.#} MP  /  {SkillCooldown(cast):0.#}s";
        }
        float hit=PowerOf(id)*HitPower;
        return id switch {
            0=>Word("火球留下火带 ","Fireball trail ")+$"{PowerOf(0)+EquippedValue("fire_seconds"):0.#}s",
            1=>Word("火球穿透敌群，折返时爆炸","Pierces on outbound · explodes on return"),
            2=>Word("生命上限 ","Max HP ")+$"{a.max:0.#} → {a.max+PowerOf(2):0.#}"+Word("   回复 ","   Heal ")+$"{Math.Min(30,a.max+PowerOf(2)-a.hp):0.#}",
            3=>$"{hit:0.#} "+Word("雷伤 · 最多 ","DMG · up to ")+(2+EquippedValue("extra_chain"))+Word(" 目标 / 2 秒"," targets / 2s"),
            4=>$"{hit:0.#} "+Word("伤害 / 秒 · 近身范围","DMG / s · nearby"),
            5=>Word("全伤倍率 ","Damage ")+$"×{HitPower:0.##} → ×{HitPower+PowerOf(5)*(1+Stat("damage")):0.##}",
            7=>$"{hit:0.#} "+Word("伤害 / 秒 · 瞄准最近敌人","DMG / s · nearest foe"),
            8=>Word("近身敌人减速 50% · 持续 ","Slow nearby foes by 50% · ")+$"{PowerOf(8):0.#}s",
            9=>Word("暴击率 ","Crit ")+$"{CritChance:0.#%} → {Math.Min(Rules.ById["crit"].Cap,CritChance+PowerOf(id)):0.#%}",
            13=>Word("普攻间隔 ","Attack ")+$"{AttackInterval():0.00}s → {AttackInterval(1):0.00}s",
            14=>Word("每秒回灵 ","MP / s ")+$"{Stat("mana_regen")} → {StatAfter("mana_regen",PowerOf(id))}",
            15=>$"{hit:0.#} "+Word("范围伤害 / 4 秒","AoE damage / 4s"),
            _=>Desc[id]
        };
    }
    float AttackInterval(int extra=0)=>EquippedWeapon.Interval/
        (1+Math.Min(Rules.ById["speed"].Cap,Stat("speed")+extra*PowerOf(13)));
}
