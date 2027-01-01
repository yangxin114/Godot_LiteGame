using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Customization;
using File=System.IO.File;

public partial class Crossing
{
    /// <summary>
    /// 存档迁移自检：新档带格式版本与内容 Id，Id 优先于下标，下架装备丢弃而损坏数据交给备份或只隔离远征，
    /// 没有 Id 的旧档按冻结表解读。任一项不符即抛异常。
    /// </summary>
    void CheckSaveMigration(){
        string path=SavePath;
        profile=new Profile{lamps=7};Begin();a.bag.Add(config.RollGear(5,config.Items[3]));Save();
        int lamps=profile.lamps;string current=File.ReadAllText(path);
        if(!current.Contains("\"Format\":1")||!current.Contains("\"heroId\":\"scavenger\"")||!current.Contains("\"ItemId\":\"springs\""))throw new Exception("save lacks content ids");
        // The id wins over a stale index: the slot says scavenger, the id names the hunter.
        File.WriteAllText(path,current.Replace("\"heroId\":\"scavenger\"","\"heroId\":\"hunter\""));
        var read=ReadProfile(path);
        if(read.droppedRun||read.active.hero!=1||read.active.weapon!=0)throw new Exception("id did not override index");
        // An item removed from the game is dropped; the expedition continues.
        File.WriteAllText(path,current.Replace("\"ItemId\":\"springs\"","\"ItemId\":\"ghost_item\""));
        read=ReadProfile(path);
        if(read.droppedRun||read.active.bag.Count!=0)throw new Exception("removed item not dropped");
        // An index past the table with no id is corrupt data: never guessed. With no backup the camp profile survives.
        string corrupt=current.Replace("\"Item\":3","\"Item\":99").Replace("\"ItemId\":\"springs\"","\"ItemId\":null");
        File.WriteAllText(path,corrupt);
        if(File.Exists(path+".bak"))File.Delete(path+".bak");
        read=ReadProfile(path);
        if(!read.droppedRun||read.active!=null)throw new Exception("corrupt run not isolated");
        profile=new Profile();RestoreProfile();
        if(profile.active!=null||!damagedPrimary||profile.lamps!=lamps||!message.Contains("营地进度已保留"))throw new Exception("camp profile not kept: "+message);
        // A valid backup run is preferred over dropping the run.
        File.WriteAllText(path+".bak",current.Replace("\"heroId\":\"scavenger\"","\"heroId\":\"hunter\""));
        RestoreProfile();
        if(profile.active?.hero!=1||!damagedPrimary)throw new Exception("backup run not restored");
        // Legacy: a file written before ids were stored resolves through the frozen index tables.
        var node=JsonNode.Parse(current);
        var ids=new[]{"Format","Content","heroId","weaponId","starterId","stockId","huntItemId","gearIds","cardIds","kindId","ItemId","WeaponId"};
        void Strip(JsonNode n){
            if(n is JsonObject o){foreach(var key in o.Select(kv=>kv.Key).ToArray())if(ids.Contains(key))o.Remove(key);foreach(var v in o.Select(kv=>kv.Value))Strip(v);}
            else if(n is JsonArray a)foreach(var v in a)Strip(v);
        }
        Strip(node);
        var run=node["active"];run["hero"]=1;run["weapon"]=2;run["bag"][0]["Item"]=5;
        File.Delete(path+".bak");File.WriteAllText(path,node.ToJsonString());
        read=ReadProfile(path);
        if(read.droppedRun||read.Format!=0||read.active.hero!=1||read.active.weapon!=2||read.active.bag[0].Item!=5)throw new Exception("legacy save");
        File.WriteAllText(path,current);RestoreProfile();
    }

    /// <summary>
    /// 角色扩容自检：第三名英雄插在敌人中间并指定与位置无关的初始武器，第二只首领追加在末尾。
    /// 目录校验、营地名册、出发、天赋、存读档、首领战与结算都不再依赖固定编号。任一项不符即抛异常。
    /// </summary>
    void CheckRosterScale(){
        var table=JsonNode.Parse(JsonConfigLoader.ReadAllText("res://Data/Crossing/actors.json")).AsArray();
        foreach(var entry in table)if((int)entry["Index"]>=2)entry["Index"]=(int)entry["Index"]+1;
        table.Insert(2,new JsonObject{
            ["Index"]=2,["Id"]="pilgrim",["Kind"]="hero",["Name"]="行僧",["Sheet"]="res://Asserts/Crossing/hunter.png",
            ["Stats"]=new JsonObject{["hp"]=100,["speed"]=102,["damage"]=0},["Description"]="试作",["Talent"]="talent_hunter",
            ["Abilities"]=new JsonArray("FireBallSkill"),["Weapon"]="hammer"});
        table.Add(new JsonObject{
            ["Index"]=9,["Id"]="twin_bones",["Kind"]="enemy",["Name"]="双骸",["Role"]="boss",["Sheet"]="res://Asserts/Crossing/hundred_bones.png",
            ["Stats"]=new JsonObject{["hp"]=120,["speed"]=40,["damage"]=24},["XpReward"]=0,["Wind"]=1,["Reach"]=74,["Interval"]=3.5});
        string actors=table.ToJsonString();
        CrossingCatalog.ReadText=path=>path.EndsWith("actors.json")?actors:JsonConfigLoader.ReadAllText(path);
        try{
            config=null;LoadCatalog();
            int hammer=config.WeaponById["hammer"].Index;
            if(config.Heroes.Length!=3||config.Boss.Id!="hundred_bones"||kindHusk!=3||kindGuard!=7||config.ActorById["twin_bones"].Role!="boss")
                throw new Exception("shifted catalog");
            PlaceStands();
            if(spots.Length!=CampRoles+3||Who(CampRoles+2)!=L("行僧")||WeaponOf(2)!=hammer)throw new Exception("roster");
            hero=config.Heroes[2].Index;weapon=WeaponOf(2);profile=new Profile();Begin(false);
            if(a.hero!=2||a.weapon!=hammer||!ValidRun(a)||a.mobs.Any(m=>config.Actors[m.k].Kind!="enemy"))throw new Exception("third hero departure");
            ResetTalent();EmitCast(false,false);
            if(!engine.ActiveRules.Contains("talent_hunter"))throw new Exception("third hero talent");
            Save();
            var saved=ReadProfile(SavePath);
            if(saved.droppedRun||saved.active.hero!=2||saved.active.weapon!=hammer)throw new Exception("third hero save");
            DetachActors();Begin(true);
            if(a.hero!=2||a.weapon!=hammer)throw new Exception("third hero resume");
            EnterBoss();Spawn(config.ActorById["twin_bones"].Index,a.p);
            if(!Boss(a.mobs[0])||RoleOf(a.mobs[^1])!="boss"||!ValidRun(a))throw new Exception("second boss");
            End(true);
            if(profile.active!=null||profile.wins!=1)throw new Exception("settlement");
        }
        finally{
            CrossingCatalog.ReadText=JsonConfigLoader.ReadAllText;
            DetachActors();ClearEnemies();
            config=null;LoadCatalog();PlaceStands();hero=0;weapon=0;profile=new Profile();
        }
        if(kindHusk!=2)throw new Exception("real catalog not restored");
    }
}
