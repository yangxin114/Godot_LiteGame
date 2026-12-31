using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Skills;

namespace Customization;

public sealed class CrossingCatalog
{
    public CrossingBalance Balance {get;}=CrossingBalance.Load();
    public abstract class Entry
    {
        public int Index { get; init; }
        public string Id { get; init; }
        public string Name { get; init; }
        public string Description { get; init; }
        public int Icon { get; init; }
    }
    public sealed class Actor : Entry
    {
        public string Sheet { get; init; }
        public Dictionary<string,float> Stats { get; init; }
        public string[] Abilities { get; init; }
        public string Talent { get; init; }
        public float Wind { get; init; }
        public float Reach { get; init; }
        public float Interval { get; init; }
        public int XpReward { get; init; }
        // "fodder" enemies are tuned to drop quickly; anything else is a skill check with fixed hp.
        public string Role { get; init; } = "";
    }
    public sealed class Item : Entry
    {
        public int Slot { get; init; }
        public string Effect { get; init; }
        public bool NeedsForge { get; init; }
        public string Requires { get; init; }
        public float Value { get; init; }
    }
    public sealed class Perk : Entry
    {
        public float Value { get; init; }
        public string Skill { get; init; }
        public bool Repeatable { get; init; }
    }
    public sealed class Site : Entry
    {
        public int X { get; init; }
        public int Y { get; init; }
    }
    public sealed class Cast : Entry
    {
        public float Spread {get;init;}
        public int Cue {get;init;}
        public int Targets {get;init;}
        public int Waves {get;init;}
        public float Delay {get;init;}
        public float Interval {get;init;}
        public float Range {get;init;}
        public float Duration {get;init;}
        public string Damage { get; init; }
        public string Form { get; init; }
        public float Power { get; init; }
        public float Radius { get; init; }
        public float Speed { get; init; }
        public SkillData Data => SkillRegistry.Get(Id);
    }

    public sealed class Weapon : Entry
    {
        public float Technique {get;init;}
        public string Mode {get;init;}
        public string English {get;init;}
        public int Glyph {get;init;}
        public float Reach {get;init;}
        public int Shots {get;init;}
        public int SpecialShots {get;init;}
        public bool Pierce {get;init;}
        public float Slow {get;init;}
        public float Arc {get;init;}
        public float Life {get;init;}
        public float SpecialLife {get;init;}
        public int SpecialIcon { get; init; }
        public float Damage { get; init; }
        public float Interval { get; init; }
        public float SpecialDamage { get; init; }
        public float SpecialCooldown { get; init; }
        public float Speed { get; init; }
    }
    public sealed class Loot : Entry
    {
        public int Weight { get; init; }
        public int PropWeight { get; init; }
        public int Heal { get; init; }
        public int Mana { get; init; }
        public int Coins { get; init; }
        public int Charge { get; init; }
    }
    public sealed class Quality : Entry
    {
        public int Weight { get; init; }
        public int Affixes { get; init; }
        public float Lo { get; init; }
        public float Hi { get; init; }
    }
    public sealed class Affix : Entry
    {
        public string Stat { get; init; }
        public float Min { get; init; }
        public float Max { get; init; }
        public int[] Slots { get; init; }
    }
    sealed class GearTable
    {
        public Quality[] Qualities { get; init; }
        public Affix[] Affixes { get; init; }
    }
    // Persisted per equipped slot. Ids stay stable across config reorders; unknown ids are ignored.
    public sealed class Resonance : Entry {
        public int Hits {get;init;}=1;
        public float Period {get;init;}
        public int First {get;init;}
        public int Second {get;init;}
        public float Damage {get;init;}
        public float Radius {get;init;}
        public string English {get;init;}
        public string Hint {get;init;}
    }
    public Resonance[] Links {get;}=Indexed<Resonance>("resonances",3);
    public sealed class GearRoll
    {
        public bool Challenge {get;set;}
        public int Weapon {get;set;}=-1;
        public int Forge {get;set;}
        public string Temper {get;set;}="";
        public GearRoll Copy(){
            var copy=(GearRoll)MemberwiseClone();
            copy.Affixes=(string[])Affixes.Clone();
            copy.Values=(float[])Values.Clone();
            return copy;
        }
        public int Trait {get;set;}
        public int Seal {get;set;}
        public int Item { get; set; }
        public string Quality { get; set; } = "";
        public string[] Affixes { get; set; } = Array.Empty<string>();
        public float[] Values { get; set; } = Array.Empty<float>();
        public float Stat(CrossingCatalog catalog, string stat)
        {
            float sum = 0;
            for (int i = 0; i < Affixes.Length && i < Values.Length; i++)
                if (catalog.AffixById.TryGetValue(Affixes[i], out var affix) && affix.Stat == stat) sum += Values[i];
            return sum;
        }
    }
    public Weapon[] Weapons { get; } = Indexed<Weapon>("weapons",6);
    readonly Loot[] loot = Read<Loot>("loot");
    public Quality[] Qualities { get; }
    public Affix[] Affixes { get; }
    public Dictionary<string,Affix> AffixById { get; }
    public Quality QualityOf(GearRoll roll) => Qualities.FirstOrDefault(q=>q.Id==roll?.Quality);
    // skilled=false is for sources that are not operation rewards; those exclude stats that solve elites.
    public GearRoll RollGear(int seed,Item item,bool skilled=true,int floor=0)
    {
        var random = new Core.RandomService(); random.Seed(seed);
        int ticket=random.RangeInt(0,Qualities.Sum(q=>q.Weight));
        var quality=Qualities.First(q=>(ticket-=q.Weight)<0);
        if(Array.IndexOf(Qualities,quality)<floor)quality=Qualities[Math.Min(floor,Qualities.Length-1)];
        var pool=Affixes.Where(x=>(x.Slots==null || x.Slots.Length==0 || x.Slots.Contains(item.Slot)) && (skilled || x.Stat is not ("metal_edge" or "wood_edge" or "breach" or "elite" or "execute" or "bleed"))).ToArray();
        for(int i=pool.Length-1;i>0;i--){int j=random.RangeInt(0,i+1);(pool[i],pool[j])=(pool[j],pool[i]);}
        // Preserve one broad-purpose mod and at most one elemental roll per drop.
        bool Element(Affix m)=>m.Stat.EndsWith("_edge")||m.Stat.EndsWith("_ward");
        var firstElement=pool.FirstOrDefault(Element);
        pool=pool.Where(m=>!Element(m)||m==firstElement).OrderBy(m=>Element(m)&&quality.Affixes==1?1:0).ToArray();
        if(pool.Length>1&&Element(pool[0]))(pool[0],pool[1])=(pool[1],pool[0]);
        int count=Math.Min(quality.Affixes,pool.Length);
        return new GearRoll {
            Challenge=skilled, Item=item.Index, Quality=quality.Id, Affixes=pool.Take(count).Select(x=>x.Id).ToArray(),
            Values=pool.Take(count).Select(x=>x.Min+(x.Max-x.Min)*random.Range(quality.Lo,quality.Hi)).ToArray()
        };
    }
    public Dictionary<string,Loot> LootById { get; }
    public Loot RollLoot(bool prop,Core.RandomService random)
    {
        int Weight(Loot item) => prop?item.PropWeight:item.Weight;
        int ticket=random.RangeInt(0,loot.Sum(Weight));
        return loot.First(item=>(ticket-=Weight(item))<0);
    }
    public Actor[] Actors { get; } = Indexed<Actor>("actors",8);
    public Dictionary<string,Perk> PerkById { get; }
    public Perk[] Perks { get; } = Indexed<Perk>("perks",16);
    public Item[] Items { get; } = Indexed<Item>("items",6);
    public Site[] Sites { get; } = Indexed<Site>("sites",10);
    public Dictionary<string,Cast> Skills { get; } = Read<Cast>("skills").ToDictionary(x=>x.Id);

    static T[] Read<T>(string file) where T:Entry
    {
        var path = $"res://Data/Crossing/{file}.json";
        var entries = JsonSerializer.Deserialize<T[]>(JsonConfigLoader.ReadAllText(path) ?? throw new InvalidOperationException(path));
        if (entries == null || entries.Any(x=>string.IsNullOrWhiteSpace(x?.Id)) ||
            entries.Select(x=>x.Id).Distinct().Count()!=entries.Length)
            throw new InvalidOperationException($"Missing or duplicate Id in {path}");
        return entries;
    }
    // Index is the persisted slot. File order and display names have no effect.
    static T[] Indexed<T>(string file,int count) where T:Entry
    {
        var entries=Read<T>(file).OrderBy(x=>x.Index).ToArray();
        if((typeof(T)==typeof(Weapon) || typeof(T)==typeof(Item) || typeof(T)==typeof(Perk) ? entries.Length<count : entries.Length!=count) || entries.Where((e,i)=>e.Index!=i || string.IsNullOrWhiteSpace(e.Name)).Any())
            throw new InvalidOperationException($"{file}: expected named slots 0..{count-1}");
        return entries;
    }
    public CrossingCatalog()
    {
        const string gearPath="res://Data/Crossing/gear.json";
        var gear=JsonSerializer.Deserialize<GearTable>(JsonConfigLoader.ReadAllText(gearPath) ?? throw new InvalidOperationException(gearPath));
        Qualities=gear?.Qualities; Affixes=gear?.Affixes;
        if(Qualities==null || Qualities.Length==0 || Affixes==null || Affixes.Length==0 ||
           Qualities.Select(x=>x?.Id).Distinct().Count()!=Qualities.Length || Affixes.Select(x=>x?.Id).Distinct().Count()!=Affixes.Length ||
           Qualities.Any(q=>string.IsNullOrWhiteSpace(q.Id) || string.IsNullOrWhiteSpace(q.Name) || q.Weight<0 || q.Affixes<0 || q.Lo<0 || q.Lo>q.Hi || q.Hi>1) ||
           Affixes.Any(x=>string.IsNullOrWhiteSpace(x.Id) || string.IsNullOrWhiteSpace(x.Name) || x.Min>x.Max || x.Min<0 ||
                           (x.Stat!="max_hp" && !Balance.ById.ContainsKey(x.Stat)) ||
                           x.Slots?.Any(s=>s is <0 or >2)==true) ||
           Qualities.Sum(q=>q.Weight)<=0)
            throw new InvalidOperationException("Invalid gear table");
        AffixById=Affixes.ToDictionary(x=>x.Id);
        foreach(var item in Items)
        {
            int pool=Affixes.Count(x=>x.Slots==null || x.Slots.Length==0 || x.Slots.Contains(item.Slot));
            if(Qualities.Any(q=>q.Affixes>pool)) throw new InvalidOperationException($"No affixes for slot: {item.Id}");
        }
        LootById=loot.ToDictionary(x=>x.Id);
        if(!LootById.ContainsKey("coin") || loot.Sum(x=>x.Weight)<=0 || loot.Sum(x=>x.PropWeight)<=0 ||
            loot.Any(x=>x.Icon is <0 or >=32 || x.Weight<0 || x.PropWeight<0 ||
                        x.Heal<0 || x.Mana<0 || x.Coins<0 || x.Charge<0))
            throw new InvalidOperationException("Invalid loot table");
        foreach(var weapon in Weapons)
            if(weapon.Mode is not ("gun" or "thrust" or "sweep" or "slash") ||
               weapon.Mode!="gun" && weapon.Reach<=0 || weapon.Shots is <1 or >32 || weapon.SpecialShots is <1 or >32 ||
               weapon.Arc<0 || weapon.Slow<0 || weapon.Life<=0 || weapon.SpecialLife<=0 || weapon.Glyph is <0 or >5 ||
               weapon.Speed<=0 || weapon.Damage<=0 || weapon.Interval<=0 || weapon.SpecialCooldown<=0 ||
               weapon.SpecialDamage<=0 || weapon.Icon is <0 or >=32 || weapon.SpecialIcon is <0 or >=32)
                throw new InvalidOperationException($"Invalid weapon: {weapon.Id}");
        foreach(var site in Sites)
            if(site.Icon is <8 or >15 || site.X is <64 or >1472 || site.Y is <145 or >1049)
                throw new InvalidOperationException($"Invalid site: {site.Id}");
        foreach(var actor in Actors)
            if(string.IsNullOrEmpty(actor.Sheet) || actor.Stats["hp"]<=0 || actor.Stats["speed"]<=0 || actor.Role is not ("" or "fodder" or "skill" or "elite" or "boss") ||
               (actor.Index>=2 ? actor.Wind<=0 || actor.Interval<=0 || actor.Stats["damage"]<0 :
                 actor.Abilities==null || actor.Abilities.Length==0 || !Skills.ContainsKey(actor.Abilities[0]) || string.IsNullOrEmpty(actor.Talent)))
                throw new InvalidOperationException($"Invalid actor: {actor.Id}");
        if(!Links.Select(r=>r.Id).SequenceEqual(new[]{"kindle","fork","riposte"})||
           Links.Any(r=>r.First<0||r.First>=Perks.Length||r.Second<0||r.Second>=Perks.Length||
             r.First==r.Second||r.Damage<=0||r.Radius<=0||r.Hits<1)||Links[2].Period<=0)
            throw new InvalidOperationException("Invalid resonance triggers or timing");
        PerkById=Perks.ToDictionary(perk=>perk.Id);
        if(!Items.Any(x=>!x.NeedsForge && string.IsNullOrEmpty(x.Requires)))
            throw new InvalidOperationException("No unconditional item available");
        foreach(var item in Items)
            if(item.Slot is <0 or >2 || item.Value<0 ||
               item.Effect is not ("rapid_guard" or "first_guard" or "move_bonus" or "dash_speed" or "extra_chain" or "fire_seconds") ||
               (!string.IsNullOrEmpty(item.Requires) && !PerkById.ContainsKey(item.Requires))) throw new InvalidOperationException($"Invalid slot: {item.Id}");
        foreach(var skill in Skills.Values)
            if((skill.Form is "heal" or "speed" ? skill.Damage!=null : skill.Damage!="physical" && !CrossingBalance.TypeKeys.Contains(skill.Damage)) || skill.Cue is <0 or >=12 || skill.Data==null || skill.Data.Cooldown<=0 || skill.Data.ManaCost<0 || skill.Icon is <0 or >=32 ||
               skill.Form switch {
                   "speed" or "heal" => skill.Data.Effects.Count==0,
                   "projectile" => skill.Spread<0 || skill.Speed<=0 || skill.Radius<=0 || skill.Data.ProjectileCount is <1 or >32,
                   "area"=>skill.Radius<=0,
                   "arc"=>skill.Radius<=0 || skill.Targets<=0,
                   "frost"=>skill.Radius<=0 || skill.Duration<=0,
                   "rain"=>skill.Radius<=0 || skill.Waves is <1 or >20 || skill.Delay<0 || skill.Interval<=0 || skill.Range<=0,
                   _ => true
               }) throw new InvalidOperationException($"Invalid skill: {skill.Id}");
        foreach(var perk in Perks)
            if(perk.Icon is <0 or >=32 || perk.Index>=16 && string.IsNullOrEmpty(perk.Skill) || !string.IsNullOrEmpty(perk.Skill) && !Skills.ContainsKey(perk.Skill))
                throw new InvalidOperationException($"Invalid perk: {perk.Id}");
    }
}
