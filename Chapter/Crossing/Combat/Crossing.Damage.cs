using Godot;
using System;
using Cast=Customization.CrossingCatalog.Cast;

public partial class Crossing
{
    static Element SpellType(Cast cast)=>ParseType(cast.Damage);
    static Element ThreatType(Danger source)=>source switch{
        Danger.Crosscut=>Element.Frost,Danger.Gate or Danger.Echo=>Element.Shock,
        Danger.Blast=>Element.Poison,Danger.Arrow=>Element.Ember,Danger.Rupture or Danger.Bone=>Element.Rift,_=>Element.Plain
    };
    static readonly System.Collections.Generic.Dictionary<string,Element> elements=new(){
        ["physical"]=Element.Plain,["ember"]=Element.Ember,["frost"]=Element.Frost,
        ["shock"]=Element.Shock,["riftbite"]=Element.Rift,["poison"]=Element.Poison,["soul"]=Element.Soul
    };
    static readonly System.Collections.Generic.Dictionary<Element,string> typeKeys=System.Linq.Enumerable.ToDictionary(elements,p=>p.Value,p=>p.Key);
    static string TypeKey(Element e)=>e==Element.Plain?"":typeKeys[e];
    static Element ParseType(string key)=>key!=null&&elements.TryGetValue(key,out var e)?e:Element.Plain;
    static Element AttributeType(string id)=>id.EndsWith("_power")?ParseType(id[..^6]):id.EndsWith("_resist")?ParseType(id[..^7]):Element.Plain;
    Color TypeInk(Element e)=>e switch{
        Element.Frost=>new("96d8ed"),Element.Shock=>new("f2d580"),Element.Ember=>new("ffab76"),Element.Rift=>new("c7ace6"),Element.Poison=>new("b4ce70"),Element.Soul=>new("b2f0dc"),_=>Paper
    };
    float TypeScale(Element e)=>e==Element.Plain?1:1+Stat(TypeKey(e)+"_power");
    string SpellTitle(Cast c)=>SpellType(c)==Element.Plain?DamageType("Physical"):StatLabel(Rules.ById[TypeKey(SpellType(c))+"_power"]);
    float SpellShown(Cast c)=>SkillBase(c)*HitPower*TypeScale(SpellType(c));
    float ReactHit(Mob m,Element e){
        if(e==Element.Ember){m.cinder=a.time+Rules.CinderTime;return 1;}
        if(e==Element.Shock&&m.slow>0&&a.time>=m.shockAt){
            m.shockAt=a.time+Rules.ReactDelay;
            Flash(m.p+Vector2.Up*16,11,TypeInk(e),Word("导电","Surge"));
            return 1+Rules.DischargeBoost;
        }
        if(e!=Element.Rift||m.cinder<=a.time||m.collapseAt>a.time)return 1;
        m.cinder=0;m.collapseAt=a.time+Rules.ReactDelay;
        if(a.rolls<2&&a.cinderReady<=a.time){
            a.roll=Math.Max(0,a.roll-Rules.CinderRefund);a.cinderReady=a.time+Rules.ReactDelay;
        }
        Flash(m.p+Vector2.Up*16,15,TypeInk(e),Word("烬裂","Rupture"));
        return 1+Rules.CinderBoost;
    }
}
