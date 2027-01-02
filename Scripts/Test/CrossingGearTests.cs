using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Customization;
using Godot;
using V = Godot.Vector2;

public partial class Crossing
{
    static CrossingCatalog.GearRoll Fixed(int item,string quality,params (string id,float value)[] affixes) => new() {
        Item=item, Quality=quality, Affixes=affixes.Select(x=>x.id).ToArray(), Values=affixes.Select(x=>x.value).ToArray() };
    static string Encoded(object value,JsonSerializerOptions options) => JsonSerializer.Serialize(value,options);

    // Pure assertions so SelfTest can also call this; RunGearTests wraps it for the standalone scene.
    public void GearTests()
    {
        var armor=config.Items.First(x=>x.Slot==0 && !x.NeedsForge);
        var boots=config.Items.First(x=>x.Slot==1 && !x.NeedsForge && string.IsNullOrEmpty(x.Requires));
        var charm=config.Items.First(x=>x.Slot==2);
        if(config.Qualities.Length<2 || config.AffixById.Count<4) throw new Exception("gear table");

        // Seeded roll: identical input gives identical output; affixes respect count, slot pool and quality band.
        var r1=config.RollGear(777,armor); var r2=config.RollGear(777,armor);
        if(Encoded(r1,json)!=Encoded(r2,json)) throw new Exception("roll stable");
        if(r1.Affixes.Length!=config.QualityOf(r1).Affixes || r1.Affixes.Distinct().Count()!=r1.Affixes.Length) throw new Exception("affix count");
        for(int i=0;i<r1.Affixes.Length;i++)
        {
            var affix=config.AffixById[r1.Affixes[i]]; var quality=config.QualityOf(r1);
            if(affix.Slots is {Length:>0} && !affix.Slots.Contains(armor.Slot)) throw new Exception("affix slot");
            float t=(r1.Values[i]-affix.Min)/(affix.Max-affix.Min);
            if(t<quality.Lo-1e-3f || t>quality.Hi+1e-3f) throw new Exception("affix range");
        }
        bool rough=false,rare=false;
        for(int seed=0;seed<400;seed++) { var q=config.QualityOf(config.RollGear(seed,armor)); rough|=q.Affixes==0; rare|=q.Affixes>=3; }
        if(!rough||!rare) throw new Exception("quality spread");

        // Old saves have no gearRolls: plain indices keep working and no affixes apply.
        Begin(); ClearEnemies();
        var node=JsonNode.Parse(Encoded(a,json)).AsObject(); node.Remove("gearRolls");
        profile.active=JsonSerializer.Deserialize<Run>(node.ToJsonString(),json); Begin(true);
        if(a.gearRolls.Length!=a.gear.Length || a.gearRolls.Any(x=>x!=null)) throw new Exception("legacy save");
        a.gear[1]=boots.Index;
        if(EquippedValue("move_bonus")!=boots.Value || GearSum("damage")!=0 || Math.Abs(HitPower-Dmg)>1e-6f) throw new Exception("legacy item");

        // Equip: base effect stays, affixes apply, max HP shifts with the item.
        ClearEnemies(); float max=a.max; a.hp=a.max;
        var chest=Fixed(armor.Index,"fine",("keen",.1f),("vital",10f));
        Equip(0,chest);
        if(a.gear[0]!=armor.Index || EquippedRoll(0)!=chest || Math.Abs(GearSum("damage")-.1f)>1e-6f ||
           Math.Abs(HitPower-Dmg*1.1f)>1e-5f || a.max!=max+10 || a.hp!=a.max || EquippedValue(armor.Effect)!=armor.Value) throw new Exception("equip");
        if(a.gear[1]!=boots.Index || EquippedRoll(1)!=null) throw new Exception("stale roll ignored");
        // Combat: identical random stream, only the damage affix differs.
        float Plain(float basis) { Spawn(2,a.p+V.Right*40); var m=a.mobs[0]; m.hp=5000; RandomSource.Seed(5); Hit(m,basis,true); float dealt=(float)m.Combat.Dealt/(m.Combat.Crits>0?1.5f:1); ClearEnemies(); return dealt; }
        float withGear=Plain(10); Equip(0,Fixed(armor.Index,"rough")); float plain=Plain(10);
        if(Math.Abs(withGear/plain-1.1f)>1e-3f) throw new Exception($"damage affix {withGear} vs {plain}");
        // Replacing with a roll lacking max_hp returns the bonus.
        Equip(0,Fixed(armor.Index,"fine",("keen",.1f),("vital",10f))); Equip(0,Fixed(armor.Index,"rough"));
        if(a.max!=max || a.hp>a.max) throw new Exception("max hp returned");

        // Skills: cooldown, cost and skill damage follow affixes; healing follows its own affix.
        Begin(); ClearEnemies(); a.mp=100;
        Equip(1,Fixed(boots.Index,"rare",("flowing",config.AffixById["flowing"].Max),("frugal",config.AffixById["frugal"].Max),("attuned",config.AffixById["attuned"].Max)));
        var data=Primary.Data; Skill(false);
        if(Math.Abs(a.q-data.Cooldown*(1-GearSum("cooldown")))>.01f || Math.Abs(a.mp-(100-data.ManaCost*(1-GearSum("mana_cost"))))>.01f) throw new Exception("skill cost cooldown");
        float SkillDealt() { a.shots.Clear(); Spawn(2,a.p+V.Right*70); var m=a.mobs[0]; m.hp=5000; a.aim=V.Right; a.q=0; RandomSource.Seed(9); Skill(false); for(int i=0;i<12;i++) Projectiles(.05f); float dealt=(float)m.Combat.Dealt/(m.Combat.Crits>0?1.5f:1); ClearEnemies(); return dealt; }
        float boosted=SkillDealt(); Equip(1,Fixed(boots.Index,"rough")); float unboosted=SkillDealt();
        if(unboosted<=0 || Math.Abs(boosted/unboosted-(1+config.AffixById["attuned"].Max))>1e-3f) throw new Exception($"skill damage {boosted} vs {unboosted}");
        a.perks[11]=1; Equip(2,Fixed(charm.Index,"fine",("mending",config.AffixById["mending"].Max)));
        a.hp=40; a.mp=100; a.e=0; Skill(true);
        if(Math.Abs(a.hp-(40+Secondary.Data.Effects[0].BaseValue*(1+config.AffixById["mending"].Max)))>.01f) throw new Exception("heal affix");

        // Save round trip keeps rolls; supply crates are seed-stable and equip through the same path.
        Save(); profile=JsonSerializer.Deserialize<Profile>(FileAccess.GetFileAsString(PathSlot),json); float heal=GearSum("heal");
        Begin(true);
        if(Math.Abs(GearSum("heal")-heal)>1e-6f || a.gear[2]!=charm.Index || EquippedRoll(2)?.Item!=charm.Index) throw new Exception("gear save");
        Begin(); a.seed=-123; near=4; Interact();
        if(a.pending!="" || !a.done[4] || a.drops.Count!=1 || a.bag.Count!=0)throw new Exception("supply drop");
        var s1=a.drops[0].gear;Interact();
        if(a.drops.Count!=1 || Encoded(s1,json)!=Encoded(SupplyRoll(4),json))throw new Exception("supply stable");
        a.p=a.drops[0].p;Pickup(20);
        HandleInput(new InputEventKey{Keycode=opt.keys[8],Pressed=true});
        HandleInput(new InputEventKey{Keycode=opt.keys[8],Pressed=false});
        if(a.bag.Count!=1 || a.drops.Count!=0)throw new Exception("bag pickup");
        ScatterGear(a.p,32,s1);a.drops.Single().age=1;
        HandleInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true,Position=GetGlobalTransformWithCanvas()*(a.drops.Single().p-cam)});
        if(a.bag.Count!=2 || !consumedLeft || a.attack>0)throw new Exception("mouse pickup");
        a.bag.RemoveAt(0);
        int slot=config.Items[a.stock].Slot; OpenGear();bagOpen=true;
        HandleInput(new InputEventKey{Keycode=Key.Enter,Pressed=true});
        HandleInput(new InputEventKey{Keycode=Key.Enter,Pressed=false});
        screen=gearReturn;bagOpen=false;
        if(a.gear[slot]!=a.stock || EquippedRoll(slot)?.Quality!=s1.Quality) throw new Exception("supply equip");
        var alt=Fixed(a.stock,"rare",("keen",.12f));a.bag.Add(alt);
        float hpRatio=a.hp/a.max;
        OpenGear();bagOpen=true;
        HandleInput(new InputEventKey{Keycode=Key.Enter,Pressed=true});
        HandleInput(new InputEventKey{Keycode=Key.Enter,Pressed=false});
        screen=gearReturn;bagOpen=false;
        if(EquippedRoll(slot)!=alt || a.bag.Single()!=s1)throw new Exception("swap");
        SwapBag(-1,slot);
        if(a.gear[slot]!=-1 || a.bag.Count!=2 || Math.Abs(hpRatio-a.hp/a.max)>.0001)throw new Exception("unequip");
        profile=JsonSerializer.Deserialize<Profile>(FileAccess.GetFileAsString(PathSlot),json); Begin(true);
        if(a.bag.Count!=2 || Encoded(a.bag[1],json)!=Encoded(s1,json))throw new Exception("bag persistence");
        SwapBag(1,slot);
        // Readable details: type, base → actual, multiplier, cooldown/cost, linkage and activation state.
        var detail=SkillDetail(2,0,Primary.Data.Cooldown,"");
        string type=DamageType(Primary.Data.DamageTypeId);
        if(!detail.effect.Contains(type) || !detail.effect.Contains("→") || !detail.effect.Contains("×") ||
           !detail.footer.Contains(Word("冷却 ","Cooldown ")) || !detail.footer.Contains(Word("灵力 ","MP ")) ||
           !(detail.link.Contains(Word("需 ","Needs "))^detail.link.Contains(Word("已联动","Active")))) throw new Exception("skill detail "+detail);
        Equip(1,Fixed(boots.Index,"fine",("flowing",config.AffixById["flowing"].Max)));
        if(!SkillDetail(2,0,Primary.Data.Cooldown,"").footer.Contains("→")) throw new Exception("cooldown detail");
        string title=GearTitle(s1);
        if(!title.Contains(L(config.QualityOf(s1).Name)) || !title.Contains(Gear[s1.Item]) ||
           GearAffixes(s1).Split("·").Length!=Math.Max(1,s1.Affixes.Length) || !SkillStatLine().Contains(Word("冷却 -","Cooldown -"))) throw new Exception("gear text "+title+" / "+GearAffixes(s1));
        if(!SkillDetail(5,0,100,"").link.Contains(Word("未激活","inactive"))) throw new Exception("burst state");
        var previousProfile=profile;
        var previousRun=a;
        try {
            profile=new();
            a=new Run {hp=100,max=100};
            for(int i=0;i<5;i++){
                var drop=WorkshopDrop(321+i);
                int target=config.Items[drop.Item].Slot;
                if(Worn(target)!=null)throw new Exception("duplicate starter slot");
                Equip(target,drop);
            }
            a.bag.Add(Fixed(5,"fine",("keen",.07f)));
            StoreWorkshop(false);
            profile=JsonSerializer.Deserialize<Profile>(Encoded(profile,json),json);
            var original=(int[])a.gear.Clone();
            a=new Run {hp=100,max=100};
            RestoreWorkshop();
            if(!a.gear.SequenceEqual(original)||a.bag.Single().Values.Single()!=.07f)
                throw new Exception("workshop round trip");
            StoreWorkshop(true);
            if(profile.storedGear.Count!=3||profile.wornGear.Count!=5)throw new Exception("boss payout");
            a.gear=new[]{-1,-1,5};
            a.gearRolls=new CrossingCatalog.GearRoll[]{null,null,Fixed(5,"fine",("keen",.07f))};
            profile.active=a;
            if(!ResolveContentIds(profile)||a.gear.Length!=5||a.gear[2]!=-1||a.gear[3]!=5||EquippedRoll(3)?.Values.Single()!=.07f)
                throw new Exception("legacy necklace migration");
            GD.Print("WORKSHOP FIVE SLOTS SAVE MIGRATION REWARDS PASS");
        } finally {profile=previousProfile;a=previousRun;}
        DetachActors(); screen="camp";
        GD.Print("GEAR ROLL LEGACY EQUIP COMBAT SKILL SAVE DETAIL PASS");
    }

    public void RunGearTests()
    {
        testing=true; profile=new();
        try { GearTests(); GetTree().Quit(); }
        catch(Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }
}
