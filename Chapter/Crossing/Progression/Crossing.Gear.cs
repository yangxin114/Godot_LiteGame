using System;
using System.Linq;
using Customization;
using C = Godot.Color;

public partial class Crossing
{
    // A live expedition owns its inventory. Only transfer it at settlement.
    void StoreWorkshop(bool victory)
    {
        if(training)return;
        if(victory){
            a.bag.Insert(0,WorkshopDrop(a.seed^7021,3));
            a.bag.Insert(0,WorkshopDrop(a.seed^7057,2));
        }
        profile.wornGear=new();
        profile.storedGear=new();
        void Register(CrossingCatalog.GearRoll item,bool worn){
            if(item==null||item.Weapon>=0)return;
            var copy=item.Copy();
            copy.ItemId=config.Items[item.Item].Id;
            profile.discoveredSlots.Add(config.Items[item.Item].Slot);
            (worn?profile.wornGear:profile.storedGear).Add(copy);
        }
        for(int i=0;i<a.gear.Length;i++)Register(Worn(i),true);
        foreach(var item in a.bag)Register(item,false);
    }
    void RestoreWorkshop()
    {
        void Restore(CrossingCatalog.GearRoll item,bool wear){
            if(item?.ItemId==null||!config.ItemById.TryGetValue(item.ItemId,out var entry))return;
            item.Item=entry.Index;
            if(!ValidRoll(item,false))return;
            if(wear&&a.gear[entry.Slot]<0)Equip(entry.Slot,item.Copy());
            else a.bag.Add(item.Copy());
        }
        foreach(var item in profile.wornGear)Restore(item,true);
        foreach(var item in profile.storedGear)Restore(item,false);
    }
    CrossingCatalog.GearRoll WorkshopDrop(int seed,int floor=0)
    {
        var groups=config.Items.Where(i=>(!i.NeedsForge||profile.forge)&&
            (string.IsNullOrEmpty(i.Requires)||Has(config.PerkById[i.Requires].Index))).GroupBy(i=>i.Slot).ToArray();
        var unseen=groups.Where(g=>!profile.discoveredSlots.Contains(g.Key)&&a.gear[g.Key]<0&&
            !a.bag.Any(r=>config.Items[r.Item].Slot==g.Key)).ToArray();
        if(unseen.Length>0)groups=unseen;
        uint n=unchecked((uint)seed*2654435761u);
        var pool=groups[n%groups.Length].ToArray();
        return config.RollGear(seed,pool[(n>>16)%pool.Length],floor>0,floor);
    }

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
    int QualityRank(CrossingCatalog.GearRoll roll) => roll == null ? -1 : roll.Weapon>=0&&roll.Quality=="legendary"?4:Array.IndexOf(config.Qualities, config.QualityOf(roll));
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
