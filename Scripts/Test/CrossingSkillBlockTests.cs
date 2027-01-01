using System;
using System.Collections.Generic;
using System.Linq;
using Content;

public partial class Crossing
{
    /// <summary>
    /// 技能积木第 3 步自检：参数表达式的解析与求值、积木表对非法写法的拒绝、
    /// 与技能目录的一一对应，以及真实积木表和原有施放形式一致。任一项不符即抛异常。
    /// </summary>
    void CheckSkillBlocks(){
        // 参数表达式
        float V(string name)=>name switch{"power"=>10,"delay"=>2,_=>throw new Exception("unexpected variable "+name)};
        if(BlockValue.Parse("power*0.65").Eval(V)!=6.5f||BlockValue.Parse("delay+0.5").Eval(V)!=2.5f||BlockValue.Parse("1").Eval(V)!=1)throw new Exception("block value eval");
        // 表达式从左到右计算，不区分优先级
        if(BlockValue.Parse("2+3*4").Eval(V)!=20)throw new Exception("block value order");
        if(!BlockValue.Parse("power*area".Replace("area","delay")).Names.SequenceEqual(new[]{"power","delay"}))throw new Exception("block value names");
        foreach(var bad in new[]{""," ","1*","a**b","Power","2a","(1)"})
            try{BlockValue.Parse(bad);throw new Exception("block value accepted "+bad);}
            catch(InvalidOperationException){}
        // 积木表的拒绝用例
        const string Fan="{\"Block\":\"fan\",\"Count\":1,\"Power\":2,\"Speed\":3,\"Spread\":0.1,\"Radius\":4}";
        string File(params string[] plans)=>"{\"Skills\":["+string.Join(",",plans)+"]}";
        string Plan(string id,string targeting,string reach,string blocks,string more="")=>$"{{\"Id\":\"{id}\",\"Targeting\":\"{targeting}\",\"Reach\":\"{reach}\",\"Blocks\":[{blocks}]{more}}}";
        SkillCatalog Parse(string json)=>SkillCatalog.FromJson(json);
        void Reject(string text,string json){
            try{Parse(json);}
            catch(InvalidOperationException e){if(!e.Message.Contains(text))throw new Exception("skill blocks: "+e.Message);return;}
            throw new Exception("skill blocks accepted "+text);
        }
        Reject("unknown Targeting",File(Plan("a","cursor","area",Fan)));
        Reject("unknown Reach",File(Plan("a","self","screen",Fan)));
        Reject("unknown Requires",File(Plan("a","self","area",Fan,",\"Requires\":[\"full_hp\"]")));
        Reject("unknown fizz",File(Plan("a","self","area","{\"Block\":\"fizz\"}")));
        Reject("no blocks",File(Plan("a","self","area","")));
        Reject("Duplicate skill plan",File(Plan("a","self","area",Fan),Plan("a","self","area",Fan)));
        Reject("needs Speed",File(Plan("a","self","area","{\"Block\":\"fan\",\"Count\":1,\"Power\":2,\"Spread\":0.1,\"Radius\":4}")));
        Reject("needs Mark",File(Plan("a","self","area","{\"Block\":\"consume_mark\"}")));
        Reject("unknown variable mana",File(Plan("a","self","area","{\"Block\":\"heal\",\"Power\":\"mana\"}")));
        Reject("Final and FinalWhen",File(Plan("a","self","area","{\"Block\":\"delayed_zones\",\"Count\":1,\"Delay\":1,\"Radius\":4,\"Power\":2,\"Final\":{\"Radius\":3,\"Power\":4}}")));
        Reject("LoneBonus and LoneBonusWhen",File(Plan("a","self","area","{\"Block\":\"chain\",\"Count\":1,\"Radius\":4,\"Power\":2,\"LoneBonus\":1}")));
        // 数字与字符串两种写法读出同一结果
        var mixed=Parse(File(Plan("a","self","area",Fan.Replace("\"Count\":1","\"Count\":\"1\"")))).ById["a"].Blocks[0];
        if(mixed.Count.Eval(V)!=1||mixed.Delay!=null||mixed.Follow!=null)throw new Exception("block value json");
        // 与技能目录一一对应
        var real=ContentLoader.ValidateSkills(config.Skills.Keys);
        if(real.Count!=config.Skills.Count)throw new Exception("skill plans "+real.Count);
        try{new SkillCatalog(real.Values.Append(new SkillPlan("ghost","self","area",Array.Empty<string>(),new List<BlockDef>{mixed}))).Cover(config.Skills.Keys);throw new Exception("plan without skill");}
        catch(InvalidOperationException e){if(!e.Message.Contains("ghost"))throw;}
        try{new SkillCatalog(real.Values.Where(p=>p.Id!="StarRain")).Cover(config.Skills.Keys);throw new Exception("skill without plan");}
        catch(InvalidOperationException e){if(!e.Message.Contains("StarRain"))throw;}
        // 每个术法的投放方式、前提与积木和原来的施放形式一致
        var expect=new Dictionary<string,(string Targeting,string Reach,string[] Requires,string[] Blocks)>{
            ["projectile"]=("direction","projectile",Array.Empty<string>(),new[]{"fan"}),
            ["area"]=("self","area",Array.Empty<string>(),new[]{"area_damage"}),
            ["speed"]=("self","auto_range",Array.Empty<string>(),new[]{"haste"}),
            ["heal"]=("self","auto_range",new[]{"hp_missing"},new[]{"heal"}),
            ["frost"]=("self","area",Array.Empty<string>(),new[]{"slow","area_damage"}),
            ["arc"]=("self","area",new[]{"enemy_in_range"},new[]{"chain"}),
            ["rain"]=("point","range",Array.Empty<string>(),new[]{"delayed_zones"})
        };
        foreach(var cast in config.Skills.Values){
            if(real.Values.Any(p=>p.Requires==null))throw new Exception("plan Requires");var plan=real[cast.Id];var (targeting,reach,requires,blocks)=expect[cast.Form];
            if(plan.Targeting!=targeting||plan.Reach!=reach||!plan.Requires.OrderBy(x=>x).SequenceEqual(requires.OrderBy(x=>x)))
                throw new Exception("plan shape "+cast.Id);
            var names=plan.Blocks.Select(b=>b.Block).ToList();
            foreach(var block in blocks)if(!names.Contains(block))throw new Exception("plan block "+cast.Id+" "+block);
            if(names.Any(n=>!SkillSchema.Blocks.Contains(n)))throw new Exception("unknown block in "+cast.Id);
        }
    }
}
