using System;
using System.Linq;
using Roll = Customization.CrossingCatalog.GearRoll;

public partial class Crossing
{
    // Old saves have no selected evolution. The first compatible branch is the default.
    string EvolutionOf(Roll arm)
    {
        var options = config.Weapons[arm.Weapon].Evolutions;
        return options.Contains(arm.Evolution) ? arm.Evolution : options[0];
    }

    string EvolutionName(string id) => id switch
    {
        "ember" => Word("赤烬", "Ember"),
        "gale" => Word("追影", "Windstep"),
        "rift" => Word("裂隙", "Rift"),
        "shock" => Word("惊雷", "Storm"),
        "frost" => Word("寒霜", "Frost"),
        "venom" => Word("毒牙", "Venom"),
        _ => ""
    };

    string EvolutionEffect(string id, int stage) => id switch
    {
        "ember" => stage switch
        {
            1 => Word("引发火爆", "Fire burst"),
            2 => Word("火爆范围扩大", "Wider fire burst"),
            _ => Word("大火爆并留下火带", "Wide burst + fire trail")
        },
        "gale" => stage switch
        {
            1 => Word("闪避冷却减0.2秒", "Dodge CD −0.2s"),
            2 => Word("闪避冷却减0.2秒并回灵", "Dodge CD −0.2s + mana"),
            _ => Word("闪避冷却减0.2秒、回灵并追击", "Dodge CD −0.2s, mana + follow-up")
        },
        "rift" => stage switch
        {
            1 => Word("追加隙蚀", "Extra rift hit"),
            2 => Word("对裂纹目标追加双倍隙蚀", "Double rift hit vs fractures"),
            _ => Word("双倍裂纹追伤并扩散隙蚀", "Fracture bonus + rift splash")
        },
        "shock" => Word($"雷击至多{stage+1}敌", $"Shock up to {stage+1} foes"),
        "frost" => stage switch
        {
            1 => Word("命中减速", "Slow target"),
            2 => Word("范围减速", "Area slow"),
            _ => Word("范围减速并冰爆", "Area slow + ice burst")
        },
        "venom" => stage switch
        {
            1 => Word("追加一层毒", "Apply poison"),
            2 => Word("向周围施毒", "Spread poison"),
            _ => Word("范围施毒并追伤流血敌人", "Spread poison + hit bleeding foes")
        },
        _ => ""
    };

    string ImprintText(string id) => id switch
    {
        "echo" => Word("追斩 +8物伤", "Echo +8 physical"),
        "charge" => Word("聚能 +5源质", "Charge +5"),
        "pierce" => Word("破甲 · 裂纹2秒", "Fracture 2s"),
        "blast" => Word("爆裂 · 范围火伤6", "Blast 6 fire"),
        "chill" => Word("震荡 · 范围减速1秒", "Chill 1s"),
        "toxin" => Word("淬毒 · 毒伤12", "Toxin 12"),
        _ => Word("无融合特性", "No imprint")
    };

    void SlowNearby(Mob target, float duration)
    {
        foreach (var mob in a.mobs)
            if (mob.hp > 0 && mob.p.DistanceTo(target.p) <= 48)
                mob.slow = Math.Max(mob.slow, duration);
        Flash(target.p, 48, TypeInk(Element.Frost));
    }

    void ApplyImprint(Mob target, string id)
    {
        switch (id)
        {
            case "echo": Hit(target, 8); break;
            case "charge": Charge(5); break;
            case "pierce": target.fracture = Math.Max(target.fracture, a.time + 2); break;
            case "blast": Area(target.p, 40, 6, element: Element.Ember); break;
            case "chill": SlowNearby(target, 1); break;
            case "toxin": ApplyPoison(target, 12); break;
        }
    }

    // Trigger once per swing / volley. Secondary hits never re-enter weapon effects.
    void ApplyEvolution(Mob target, string evolution, int stage, float power)
    {
        if (stage <= 0) return;
        switch (evolution)
        {
            case "ember":
                Area(target.p, stage >= 2 ? 54 : 32, power * .3f, element: Element.Ember);
                if (stage >= 3) a.zones.Add(new Zone { kind = 1, p = target.p, r = 30, t = .6f });
                break;
            case "gale":
                if (a.rolls < 2) a.roll = Math.Max(0, a.roll - .2f);
                if (stage >= 2) a.mp = Math.Min(100, a.mp + 3);
                if (stage >= 3) Hit(target, power * .4f);
                break;
            case "rift":
                float scale = stage >= 2 && target.fracture > a.time ? .8f : .4f;
                Hit(target, power * scale, element: Element.Rift);
                if (stage >= 3) Area(target.p, 42, power * .2f, element: Element.Rift);
                break;
            case "shock":
                foreach (var mob in a.mobs.Where(m => m.hp > 0 && m.p.DistanceTo(target.p) <= 90 &&
                             (!InVillage || map.Line(target.p, m.p, 1)))
                         .OrderBy(m => m.p.DistanceSquaredTo(target.p)).Take(stage + 1))
                {
                    Flash(target.p, 0, TypeInk(Element.Shock), "", mob.p);
                    Hit(mob, power * .3f, element: Element.Shock);
                }
                break;
            case "frost":
                if (stage == 1) target.slow = Math.Max(target.slow, 1.2f);
                else SlowNearby(target, 1.2f);
                if (stage >= 3) Area(target.p, 48, power * .45f, element: Element.Frost);
                break;
            case "venom":
                foreach (var mob in a.mobs)
                {
                    if (mob.hp <= 0 || (mob != target && (stage < 2 || mob.p.DistanceTo(target.p) > 42))) continue;
                    ApplyPoison(mob, power * .5f);
                    if (stage >= 3 && mob.bleedTime > 0) Hit(mob, power * .35f, element: Element.Poison);
                }
                break;
        }
        Flash(target.p, 8, Gold, EvolutionName(evolution));
    }

    void ResolveShotEffects(Shot shot, Mob target, bool signature)
    {
        bool imprint = !string.IsNullOrEmpty(shot.imprint);
        bool evolve = signature && shot.forgeStage > 0;
        if (!imprint && !evolve) return;
        if (imprint) ApplyImprint(target, shot.imprint);
        if (evolve) ApplyEvolution(target, shot.evolution, shot.forgeStage, shot.dmg);
        // In-flight projectiles are saved, including consumed triggers and their original weapon.
        foreach (var other in a.shots)
        {
            if (other.volleyId != shot.volleyId) continue;
            if (imprint) other.imprint = null;
            if (evolve) other.forgeStage = 0;
        }
    }
}
