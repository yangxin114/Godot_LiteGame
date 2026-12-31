using System;
using System.Linq;
using Customization;
using C = Godot.Color;

public partial class Crossing
{
    // Supply crates at sites 4/5 derive their roll from the run seed, so cancelling, reopening or reloading repeats it.
    CrossingCatalog.GearRoll SupplyRoll(int site) => config.RollGear(
        unchecked(a.seed * 73856093 ^ site * 19349663 ^ a.stock * 83492791), config.Items[a.stock],false);
    void Equip(int slot, CrossingCatalog.GearRoll roll)
    {
        var old = EquippedRoll(slot);
        a.gear[slot] = roll?.Item ?? a.stock;
        if (a.gearRolls == null || a.gearRolls.Length < a.gear.Length) Array.Resize(ref a.gearRolls, a.gear.Length);
        a.gearRolls[slot] = roll;
        a.barrierHp=Math.Min(a.barrierHp,Stat("barrier"));
        float delta = (roll?.Stat(config, "max_hp") ?? 0) - (old?.Stat(config, "max_hp") ?? 0);
        if (delta == 0) return;
        float ratio=a.hp/a.max; a.max+=delta; a.hp=ratio*a.max;
    }
    int QualityRank(CrossingCatalog.GearRoll roll) => roll == null ? -1 : Array.IndexOf(config.Qualities, config.QualityOf(roll));
    C QualityColor(CrossingCatalog.GearRoll roll) => QualityRank(roll) switch { < 0 => Paper, 0 => Grey, 2 => Jade, > 2 => Gold, _ => Paper };
    string GearTitle(CrossingCatalog.GearRoll roll, int fallback = -1)
    {
        if(roll?.Weapon>=0)return ArmTitle(roll);
        var quality = config.QualityOf(roll);
        return (roll?.Seal>0?"◆ "+SealName(roll.Seal)+" · ":"")+(quality == null ? "" : L(quality.Name) + " · ") + Gear[roll?.Item ?? fallback];
    }
    static string Percent(float value) => $"{100 * value:0.#}%";
    string AffixText(CrossingCatalog.Affix affix, float value) => (affix.Id.StartsWith("stat_")?StatLabel(Rules.ById[affix.Stat]):L(affix.Name)) + " " + (affix.Stat switch
    {
        "max_hp" => Word("生命上限 +", "Max HP +") + $"{value:0}",
        "cooldown" => Word("冷却 -", "Cooldown -") + Percent(value),
        "mana_cost" => Word("灵耗 -", "MP cost -") + Percent(value),
        "damage" => Word("伤害 +", "Damage +") + Percent(value),
        "crit" => Word("暴击 +", "Crit +") + Percent(value),
        "skill_power" => Word("技能伤害 +", "Skill damage +") + Percent(value),
        "area" => Word("范围 +", "Area +") + Percent(value),
        "heal" => Word("治疗 +", "Healing +") + Percent(value),
        _ => "+"+StatValue(Rules.ById[affix.Stat],value)
    });
    string GearAffixes(CrossingCatalog.GearRoll roll)
    {
        if (roll == null) return "";
        return string.Join(" · ", Enumerable.Range(0, roll.Affixes.Length)
            .Where(i => i < roll.Values.Length && config.AffixById.ContainsKey(roll.Affixes[i]))
            .Select(i => AffixText(config.AffixById[roll.Affixes[i]], roll.Values[i])));
    }
    string GearSummary(CrossingCatalog.GearRoll roll, int fallback = -1)
    {
        string effect = ItemEffect(roll?.Item ?? fallback), affixes = GearAffixes(roll);
        return affixes == "" ? effect : effect + "    " + affixes;
    }
    string SkillStatLine() => string.Join("   ", new[] {
        ("skill_power", Word("技能伤害 +", "Skill damage +")), ("cooldown", Word("冷却 -", "Cooldown -")),
        ("mana_cost", Word("灵耗 -", "MP cost -")), ("area", Word("范围 +", "Area +")), ("heal", Word("治疗 +", "Healing +")) }
        .Where(x => GearSum(x.Item1) > 0).Select(x => x.Item2 + Percent(GearSum(x.Item1))));
}
