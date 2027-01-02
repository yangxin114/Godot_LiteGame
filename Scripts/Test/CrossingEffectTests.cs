using System;
using System.Linq;
using System.Text.Json.Nodes;
using Content;
using Core;
using Customization;

public partial class Crossing
{
    /// <summary>
    /// 效果系统自检：装备效果按注册表校验与叠加，一件装备可带多种效果；天赋修饰符经同一属性入口进入面板与实战；
    /// 升级抽选是不依赖场景的纯函数。任一项不符即抛异常。
    /// </summary>
    void CheckEffects(){
        var real=config;
        var items=JsonNode.Parse(JsonConfigLoader.ReadAllText("res://Data/Crossing/items.json")).AsArray();
        items.Add(new JsonObject{["Index"]=items.Count,["Icon"]=1,["Id"]="probe_charm",["Name"]="试作护符",["Slot"]=2,["Value"]=0,
            ["Effects"]=new JsonArray(new JsonObject{["Effect"]="move_bonus",["Value"]=0.05},new JsonObject{["Effect"]="fire_seconds",["Value"]=1.5},new JsonObject{["Effect"]="dash_speed",["Value"]=400})});
        CrossingCatalog.ReadText=path=>path.EndsWith("items.json")?items.ToJsonString():JsonConfigLoader.ReadAllText(path);
        try{
            config=null;LoadCatalog();
            int charm=config.ItemById["probe_charm"].Index,boots=config.ItemById["boots"].Index,springs=config.ItemById["springs"].Index;
            var gear=new int[3];gear[1]=boots;gear[2]=charm;
            // move_bonus adds across pieces, dash_speed takes the better piece, fire_seconds comes only from the new piece.
            if(Math.Abs(config.Equipped(gear,"move_bonus")-0.15f)>1e-6f||config.Equipped(gear,"fire_seconds")!=1.5f)throw new Exception("effect stacking");
            gear[0]=springs;
            if(config.Equipped(gear,"dash_speed")!=505)throw new Exception("dash_speed should take the best piece");
            if(config.Equipped(new[]{-1,-1,-1},"move_bonus",.25f)!=.25f)throw new Exception("effect fallback");
            string text=ItemEffect(charm);
            if(!text.Contains("+5%")||!text.Contains("+1.5s")||!text.Contains(Word("闪避距离","Dash range")))throw new Exception("multi-effect text: "+text);
            // Two guards keep the first piece's value rather than stacking.
            if(config.Equipped(new[]{config.ItemById["reed"].Index,config.ItemById["vest"].Index},"rapid_guard")!=0.75f)throw new Exception("guard stacking");
            // An effect name outside the registry is refused at load with the item named.
            items[charm]["Effects"][0]["Effect"]="ghost";
            try{new CrossingCatalog();throw new Exception("unknown effect accepted");}
            catch(InvalidOperationException e){if(!e.Message.Contains("probe_charm"))throw new Exception("unknown effect message: "+e.Message);}
            items[charm]["Effects"][0]["Effect"]="move_bonus";
        }
        finally{CrossingCatalog.ReadText=JsonConfigLoader.ReadAllText;config=real;}
        // Talent modifiers reach Stat and the panel's "other" column through the same entry.
        var stats=ContentLoader.LoadStats();var tags=ContentLoader.LoadTags();
        var rule=ContentValidator.Validate(new[]{("t.json","{\"Rules\":[{\"Id\":\"probe_ward\",\"Source\":{\"Type\":\"talent\"},\"Mods\":[{\"Stat\":\"ward\",\"Op\":\"flat\",\"Value\":0.1},{\"Stat\":\"ward\",\"Op\":\"increased\",\"Value\":0.5}]}]}")},stats,tags,RuleRefs())[0];
        float before=Stat("ward"),other=Other("ward");
        engine.Add(rule);
        float ward=Stat("ward");
        if(Math.Abs(Other("ward")-other-0.1f)>1e-6f)throw new Exception("panel column missing rule modifier");
        // (base + paths + gear + other + 0.1) * 1.5, capped by ward's cap
        float expected=Math.Min(Rules.ById["ward"].Cap,(before+0.1f)*1.5f);
        if(Math.Abs(ward-expected)>1e-5f)throw new Exception($"talent mods not applied: {ward} vs {expected}");
        engine.Remove("probe_ward");
        if(Math.Abs(Stat("ward")-before)>1e-6f)throw new Exception("talent mods not removed");
        // Upgrade roll is pure: fixed early offers, profile gates and the low-health patch.
        var random=new RandomService();
        int[] perks=new int[config.Perks.Length];
        int[] early=UpgradeRoll.Choose(config,perks,-1,false,false,2,1,Array.Empty<int>(),random,false);
        if(!early.SequenceEqual(new[]{0,1,2}))throw new Exception("level 2 offer");
        random.Seed(7);
        int[] hurt=UpgradeRoll.Choose(config,perks,-1,false,false,6,.3f,Array.Empty<int>(),random,false);
        if(hurt.Length!=3||!hurt.Contains(2)||hurt.Contains(7)||hurt.Contains(8))throw new Exception("low health offer "+string.Join(",",hurt));
        random.Seed(7);
        int[] forge=UpgradeRoll.Choose(config,perks,-1,true,true,6,1,Array.Empty<int>(),random,false);
        if(forge.Length!=3||forge.Distinct().Count()!=3)throw new Exception("unlocked offer");
        for(int level=2;level<=12;level++)foreach(bool reroll in new[]{false,true}){
            var offers=UpgradeRoll.Choose(config,perks,-1,false,false,level,1,early,random,reroll);
            if(offers.Distinct().Count()!=3||offers.Any(i=>!string.IsNullOrEmpty(config.Perks[i].Skill)))throw new Exception("spell in resonance pool");
        }
        // The scene path delegates with the same random stream.
        profile=new Profile();Begin();ClearEnemies();Array.Clear(a.perks);a.level=6;a.hp=a.max;
        RandomSource.Seed(11);var viaScene=RollChoices(false);Array.Clear(a.perks);
        RandomSource.Seed(11);var direct=UpgradeRoll.Choose(config,a.perks,Active,profile.forge,profile.library,a.level,a.hp/a.max,a.cards,RandomSource,false);
        if(!viaScene.SequenceEqual(direct))throw new Exception("scene roll differs from pure roll");
    }

    /// <summary>地点按 Kind 识别：换序后的地点表仍能找到三处中继、闸门与商店，开局守将站在神龛，随机偏移只作用于可移动的站点。</summary>
    void CheckSites(){
        var real=config;
        var sites=JsonNode.Parse(JsonConfigLoader.ReadAllText("res://Data/Crossing/sites.json")).AsArray();
        // Swap the shop (7) and the crate (4): positions stay, kinds move.
        string crate=sites[4]["Kind"].GetValue<string>(),shop=sites[7]["Kind"].GetValue<string>();sites[4]["Kind"]=shop;sites[7]["Kind"]=crate;
        CrossingCatalog.ReadText=path=>path.EndsWith("sites.json")?sites.ToJsonString():JsonConfigLoader.ReadAllText(path);
        try{
            config=null;LoadCatalog();
            if(config.SiteOf["shop"]!=4||config.SiteOf["crate"]!=7||config.SiteOf["bridge"]!=0||config.SiteOf["forge"]!=9)throw new Exception("site kinds by position");
            if(Enumerable.Range(0,10).Count(config.IsRelay)!=3||config.RelayRank(0)!=0||config.RelayRank(2)!=2||config.IsRelay(3))throw new Exception("relays");
            if(config.LooseSites.Contains(0)||config.LooseSites.Contains(3)||!config.LooseSites.Contains(7))throw new Exception("loose sites");
            hero=0;weapon=0;profile=new Profile();Begin(false);
            int shrine=Site("shrine");
            var guard=a.mobs.FirstOrDefault(m=>m.guard);
            if(guard==null||guard.p!=a.loc[shrine])throw new Exception("guard not at the shrine");
            a.drops.Clear();near=Site("crate");a.done[near]=false;Interact();
            if(a.pending!=""||!a.done[7]||a.drops.Count!=1)throw new Exception("crate interaction follows its kind: "+a.pending);
        }
        finally{CrossingCatalog.ReadText=JsonConfigLoader.ReadAllText;DetachActors();ClearEnemies();config=null;LoadCatalog();hero=0;weapon=0;profile=new Profile();}
        if(config.SiteOf["shop"]!=7)throw new Exception("real sites not restored");
    }
}
