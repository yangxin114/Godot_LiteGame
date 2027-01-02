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
        // "hero" entries are playable; everything else is an enemy classified by Role.
        public string Kind { get; init; } = "";
        public string Sheet { get; init; }
        public Dictionary<string,float> Stats { get; init; }
        public string[] Abilities { get; init; }
        public string Talent { get; init; }
        // Starting weapon id. Independent of the actor's position in the table.
        public string Weapon { get; init; }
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
        // Effect/Value is the original single effect; Effects lists any number. Both are read together.
        public string Effect { get; init; }
        public ItemEffect[] Effects { get; init; }
        public IEnumerable<ItemEffect> AllEffects => (Effects ?? Array.Empty<ItemEffect>())
            .Concat(Effect != null ? new[] { new ItemEffect { Effect = Effect, Value = Value } } : Array.Empty<ItemEffect>());
        public bool NeedsForge { get; init; }
        public string Requires { get; init; }
        public float Value { get; init; }
    }
    public sealed class ItemEffect
    {
        public string Effect { get; init; }
        public float Value { get; init; }
    }
    /// <summary>How the values of one effect from several equipped pieces combine: sum, the largest, or only the first piece.</summary>
    public static readonly Dictionary<string,string> EffectStack=new(){
        ["barrier"]="sum", ["crit"]="sum", ["dash_cd"]="sum", ["ember_power"]="sum", ["frost_power"]="sum", ["mana_regen"]="sum", ["melee_bonus"]="sum", ["poison_power"]="sum", ["shock_power"]="sum", ["shot_bonus"]="sum", ["skill_power"]="sum",
        ["rapid_guard"]="first",["first_guard"]="first",["move_bonus"]="sum",["extra_chain"]="sum",["fire_seconds"]="sum",["dash_speed"]="max"};
    /// <summary>Aggregated value of one base effect across the equipped pieces; fallback when no piece carries it.</summary>
    public float Equipped(IEnumerable<int> gear,string effect,float fallback=0)
    {
        var values=gear.Where(i=>i>=0&&i<Items.Length).SelectMany(i=>Items[i].AllEffects).Where(e=>e.Effect==effect).Select(e=>e.Value).ToArray();
        if(values.Length==0)return fallback;
        return EffectStack[effect] switch { "sum"=>values.Sum(), "max"=>values.Max(), _=>values[0] };
    }
    public sealed class Perk : Entry
    {
        public float Value { get; init; }
        public string Skill { get; init; }
        public bool Repeatable { get; init; }
    }
    public sealed class Site : Entry
    {
        // What interacting here does: bridge, lane and shrine are the three power relays, then gate, crate, hunt, herb, shop, mirror, forge.
        public string Kind { get; init; }
        public int X { get; init; }
        public int Y { get; init; }
    }
    public sealed class Cast : Entry
    {
        // Optional .tres path. Skills not pre-registered in SkillRegistry load from here, so this entry is their single definition.
        public string Resource {get;init;}
        SkillData data;
        public SkillData Data=>data??=SkillRegistry.Get(Id)??(Resource==null?null:SkillRegistry.Register(Resource));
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
    }

    public sealed class Weapon : Entry
    {
        public string Pattern {get;init;}
        public string[] Evolutions {get;init;}
        public string Imprint {get;init;}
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
        public string Evolution {get;set;}="";
        public string Imprint {get;set;}="";
        public string Temper {get;set;}="";
        public GearRoll Copy(){
            var copy=(GearRoll)MemberwiseClone();
            copy.ArmStats=ArmStats?.ToArray()??Array.Empty<string>();
            copy.Affixes=(string[])Affixes.Clone();
            copy.Values=(float[])Values.Clone();
            return copy;
        }
        public string Signature {get;set;}="";
        public string[] ArmStats {get;set;}=Array.Empty<string>();
        public bool StarterArm {get;set;}
        public int ArmSeed {get;set;}
        public int Trait {get;set;}
        public int Seal {get;set;}
        public int Item { get; set; }
        // Stable ids written next to the indices at save time; loading prefers them (see CrossingMigration).
        public string ItemId { get; set; }
        public string WeaponId { get; set; }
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
    static readonly Quality LegendaryArm=new(){Id="legendary",Name="传世"};
    public Quality QualityOf(GearRoll roll) => roll?.Weapon>=0&&roll.Quality=="legendary"?LegendaryArm:Qualities.FirstOrDefault(q=>q.Id==roll?.Quality);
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
            Challenge=skilled, Item=item.Index, ItemId=item.Id, Quality=quality.Id, Affixes=pool.Take(count).Select(x=>x.Id).ToArray(),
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
    public Actor[] Actors { get; } = Indexed<Actor>("actors");
    /// <summary>学会后能与主技互换位置的术法形态。运行时与存档校验都以此为准。</summary>
    public static bool Swappable(Cast cast)=>cast!=null&&(cast.Form is "rain" or "frost");
    /// <summary>可玩角色，按表内顺序。数量不限，与敌人共用编号空间但由 Kind 区分。</summary>
    public Actor[] Heroes { get; }
    public Dictionary<string,Actor> ActorById { get; }
    public Dictionary<string,Weapon> WeaponById { get; }
    public Dictionary<string,Item> ItemById { get; }
    public Dictionary<string,Perk> PerkById { get; }
    /// <summary>本章首领，由 balance.json 的 Boss 指定。</summary>
    public Actor Boss { get; }
    public Perk[] Perks { get; } = Indexed<Perk>("perks",16);
    public Item[] Items { get; } = Indexed<Item>("items",6);
    public Site[] Sites { get; } = Indexed<Site>("sites",10);
    public Dictionary<string,int> SiteOf { get; }
    public bool IsRelay(int site)=>site>=0&&site<Sites.Length&&Sites[site].Kind is "bridge" or "lane" or "shrine";
    /// <summary>Position of a relay among the three; relay cooldowns and retry flags are stored by this rank.</summary>
    public int RelayRank(int site)=>Enumerable.Range(0,site).Count(IsRelay);
    /// <summary>Sites whose position is rolled per run; relays and the main gate keep their authored coordinates.</summary>
    public int[] LooseSites { get; }
    public Dictionary<string,Cast> Skills { get; } = Read<Cast>("skills").ToDictionary(x=>x.Id);

    /// <summary>Reads one table by res:// path. Tests substitute this to load catalogs that are not on disk.</summary>
    internal static Func<string,string> ReadText=JsonConfigLoader.ReadAllText;
    static T[] Read<T>(string file) where T:Entry
    {
        var path = $"res://Data/Crossing/{file}.json";
        var entries = JsonSerializer.Deserialize<T[]>(ReadText(path) ?? throw new InvalidOperationException(path));
        if (entries == null || entries.Any(x=>string.IsNullOrWhiteSpace(x?.Id)) ||
            entries.Select(x=>x.Id).Distinct().Count()!=entries.Length)
            throw new InvalidOperationException($"Missing or duplicate Id in {path}");
        return entries;
    }
    // Index is the persisted slot. File order and display names have no effect.
    static T[] Indexed<T>(string file,int? count=null) where T:Entry
    {
        var entries=Read<T>(file).OrderBy(x=>x.Index).ToArray();
        // Weapons, items and perks may grow past their original size; the first entries are the ones saves and rules rely on.
        bool grows=typeof(T)==typeof(Weapon) || typeof(T)==typeof(Item) || typeof(T)==typeof(Perk);
        if((count.HasValue&&(grows?entries.Length<count.Value:entries.Length!=count.Value)) || entries.Where((e,i)=>e.Index!=i || string.IsNullOrWhiteSpace(e.Name)).Any())
            throw new InvalidOperationException($"{file}: expected named slots from 0"+(count.HasValue?$" to {count.Value-1}":""));
        return entries;
    }
    public CrossingCatalog()
    {
        const string gearPath="res://Data/Crossing/gear.json";
        var gear=JsonSerializer.Deserialize<GearTable>(ReadText(gearPath) ?? throw new InvalidOperationException(gearPath));
        Qualities=gear?.Qualities; Affixes=gear?.Affixes;
        if(Qualities==null || Qualities.Length==0 || Affixes==null || Affixes.Length==0 ||
           Qualities.Select(x=>x?.Id).Distinct().Count()!=Qualities.Length || Affixes.Select(x=>x?.Id).Distinct().Count()!=Affixes.Length ||
           Qualities.Any(q=>string.IsNullOrWhiteSpace(q.Id) || string.IsNullOrWhiteSpace(q.Name) || q.Weight<0 || q.Affixes<0 || q.Lo<0 || q.Lo>q.Hi || q.Hi>1) ||
           Affixes.Any(x=>string.IsNullOrWhiteSpace(x.Id) || string.IsNullOrWhiteSpace(x.Name) || x.Min>x.Max || x.Min<0 ||
                           (x.Stat!="max_hp" && !Balance.ById.ContainsKey(x.Stat)) ||
                           x.Slots?.Any(s=>s is <0 or >4)==true) ||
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
            if(weapon.Pattern is not ("blade" or "rifle" or "pike" or "scatter" or "hammer" or "bow") ||
               weapon.Imprint is not ("echo" or "charge" or "pierce" or "blast" or "chill" or "toxin") ||
               weapon.Evolutions is not {Length:2} || weapon.Evolutions.Distinct().Count()!=2 ||
               weapon.Evolutions.Any(e=>e is not ("ember" or "frost" or "shock" or "venom" or "rift" or "gale")) ||
               weapon.Mode is not ("gun" or "thrust" or "sweep" or "slash") ||
               weapon.Mode!="gun" && weapon.Reach<=0 || weapon.Shots is <1 or >32 || weapon.SpecialShots is <1 or >32 ||
               weapon.Arc<0 || weapon.Slow<0 || weapon.Life<=0 || weapon.SpecialLife<=0 || weapon.Glyph is <0 or >7 ||
               weapon.Speed<=0 || weapon.Damage<=0 || weapon.Interval<=0 || weapon.SpecialCooldown<=0 ||
               weapon.SpecialDamage<=0 || weapon.Icon is <0 or >=32 || weapon.SpecialIcon is <0 or >=32)
                throw new InvalidOperationException($"Invalid weapon: {weapon.Id}");
        foreach(var site in Sites)
            if(site.Icon is <8 or >15 || site.X is <64 or >1472 || site.Y is <145 or >1049)
                throw new InvalidOperationException($"Invalid site: {site.Id}");
        SiteOf=Sites.Select((s,i)=>(s.Kind,i)).ToDictionary(p=>p.Kind,p=>p.i);
        if(Sites.Length!=10||SiteOf.Count!=Sites.Length||Enumerable.Range(0,Sites.Length).Count(IsRelay)!=3||
           new[]{"bridge","lane","shrine","gate","crate","hunt","herb","shop","mirror","forge"}.Any(k=>!SiteOf.ContainsKey(k)))
            throw new InvalidOperationException("sites.json needs one site of each kind and three relays");
        LooseSites=Sites.Select((s,i)=>i).Where(i=>!IsRelay(i)&&Sites[i].Kind!="gate").ToArray();
        foreach(var actor in Actors)
            if(string.IsNullOrEmpty(actor.Sheet) || actor.Stats["hp"]<=0 || actor.Stats["speed"]<=0)
                throw new InvalidOperationException($"Invalid actor: {actor.Id}");
            else if(actor.Kind=="hero"){
                if(actor.Role!="" || actor.Abilities==null || actor.Abilities.Length==0 || !Skills.ContainsKey(actor.Abilities[0]) ||
                   string.IsNullOrEmpty(actor.Talent) || !Weapons.Any(w=>w.Id==actor.Weapon))
                    throw new InvalidOperationException($"Invalid hero: {actor.Id}");
            }else if(actor.Kind=="enemy"){
                if(actor.Role is not ("fodder" or "skill" or "elite" or "boss") || actor.Wind<=0 || actor.Interval<=0 || actor.Stats["damage"]<0 || actor.Abilities!=null)
                    throw new InvalidOperationException($"Invalid enemy: {actor.Id}");
            }else throw new InvalidOperationException($"Actor {actor.Id}: Kind must be hero or enemy");
        Heroes=Actors.Where(a=>a.Kind=="hero").ToArray();
        if(Heroes.Length==0)throw new InvalidOperationException("No hero in actors");
        if(!Links.Select(r=>r.Id).SequenceEqual(new[]{"kindle","fork","riposte"})||
           Links.Any(r=>r.First<0||r.First>=Perks.Length||r.Second<0||r.Second>=Perks.Length||
             r.First==r.Second||r.Damage<=0||r.Radius<=0||r.Hits<1)||Links[2].Period<=0)
            throw new InvalidOperationException("Invalid resonance triggers or timing");
        PerkById=Perks.ToDictionary(perk=>perk.Id);
        if(!Items.Any(x=>!x.NeedsForge && string.IsNullOrEmpty(x.Requires)))
            throw new InvalidOperationException("No unconditional item available");
        foreach(var item in Items)
            if(item.Slot is <0 or >4 || item.Value<0 ||
               item.AllEffects.Any(e=>e.Effect==null||!EffectStack.ContainsKey(e.Effect)) ||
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
            if(perk.Icon is <0 or >=32 || !string.IsNullOrEmpty(perk.Skill) && !Skills.ContainsKey(perk.Skill))
                throw new InvalidOperationException($"Invalid perk: {perk.Id}");
        ActorById=Actors.ToDictionary(x=>x.Id);WeaponById=Weapons.ToDictionary(x=>x.Id);ItemById=Items.ToDictionary(x=>x.Id);
        Boss=ActorById.TryGetValue(Balance.Boss??"",out var boss)&&boss.Role=="boss"?boss:throw new InvalidOperationException($"Unknown boss: {Balance.Boss}");
    }
}
