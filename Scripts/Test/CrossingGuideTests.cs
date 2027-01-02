using Godot;
using System;
using System.Text.Json;

public partial class Crossing
{
    void CheckGuide(){
        var oldKeys=opt.keys;
        var legacy=(Key[])defaults.Clone();
        legacy[4]=Key.G;legacy[5]=Key.None;
        opt.keys=NormalizeKeys(legacy);
        if(opt.keys[4]!=Key.G||opt.keys[5]!=Key.E||!HintText("attack").Contains("G"))
            throw new Exception("legacy manual binding");
        Begin();ClearEnemies();notice=0;fade=after=passage=0;settings=mapOpen=quitAsk=false;
        a.perks[10]=1;a.mp=100;
        HandleInput(new InputEventKey{Keycode=Key.E,Pressed=true});
        if(a.e<=0||a.q!=0||a.mp>=100)throw new Exception("manual secondary");
        HandleInput(new InputEventKey{Keycode=Key.E,Pressed=false});
        Begin();ClearEnemies();a.perks[12]=1;a.autoMode=0;
        AutoCast();
        if(a.e>0)throw new Exception("auto without target");
        Spawn(2,a.p+Vector2.Right*20);
        float minimum=SkillCost(Primary)+SkillCost(Secondary);
        a.mp=minimum-.5f;AutoCast();
        if(a.e>0||a.mp!=minimum-.5f)throw new Exception("primary reserve");
        a.mp=minimum;a.aim=Vector2.Up;AutoCast();
        if(a.e<=0||a.aim!=Vector2.Up||Math.Abs(a.mp-SkillCost(Primary))>.001f)
            throw new Exception("auto aim or cost");
        int shots=a.shots.Count;
        AutoCast();
        if(a.e<=0||a.shots.Count!=shots)throw new Exception("auto cooldown");
        HandleInput(new InputEventKey{Keycode=Key.G,Pressed=true});
        HandleInput(new InputEventKey{Keycode=Key.G,Pressed=false});
        if(a.q<=0)throw new Exception("manual remap");
        opt.keys=oldKeys;
        Begin();ClearEnemies();a.perks[11]=1;a.autoMode=0;a.hp=a.max;AutoCast();
        if(a.e>0)throw new Exception("wasted heal");
        a.hp=a.max*.5f;float before=a.hp;AutoCast();
        if(a.e<=0||a.hp<=before)throw new Exception("missing heal");
        screen="camp";talk=-1;title=false;fade=passage=after=0;notice=-1;
        opt.seen.Clear();opt.tips=true;hintScene="";UpdateHint(1);
        if(hintId!="camp")throw new Exception("camp tip");
        UpdateHint(6);
        var saved=JsonSerializer.Deserialize<Options>(JsonSerializer.Serialize(opt,json),json);
        if(!saved.seen.Contains("camp")||NextHint()=="camp")throw new Exception("tip persistence");
        OpenGuide();ToggleTips();
        if(HintVisible())throw new Exception("disabled hint");
        ReplayTips();
        if(guideBook||settings||!opt.tips||NextHint()!="camp")throw new Exception("guide replay");
        GD.Print("GUIDE AUTO MP AIM HEAL REBIND REPLAY PASS");
    }
}