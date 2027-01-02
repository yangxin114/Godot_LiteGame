using Godot;
using System;

public partial class Crossing
{
    // One deliberate press, at most 120 ms early. Never replay input across menus.
    enum Intent { None, Primary, Secondary, Heavy, Dodge }
    Intent queued;
    const float InputGrace=.12f;
    float intentLeft;

    float WaitFor(Intent action)=>action switch {
        Intent.Secondary=>a.e/(a.burst>0?1.5f:1),
        Intent.Primary=>a.q/(a.burst>0?1.5f:1),
        Intent.Heavy=>a.special,
        Intent.Dodge=>Math.Max(a.dashTime,a.rolls==0?a.roll:0),
        _=>0
    };

    void RequestAction(Intent action){
        queued=Intent.None;
        float wait=WaitFor(action);
        if(wait>0 && wait<=InputGrace){
            queued=action;
            intentLeft=InputGrace;
            return;
        }
        switch(action){
            case Intent.Secondary:Skill(true);break;
            case Intent.Primary:Skill(false);break;
            case Intent.Heavy:if(!testing)AimNow();Attack(true);break;
            case Intent.Dodge:
                if(a.rolls<=0 || a.dashTime>0){Denied(Word("闪避恢复中","Recovering dash"));return;}
                if(a.rolls==2)a.roll=DodgeTime;
                a.ignited=false;if(Wears(1))a.zones.Add(new(){kind=1,fresh=true,p=a.p,r=Rules.EmberRadius,t=Rules.EmberSeconds});
                a.rolls--;a.dashTime=.18f;a.perfect=false;
                a.dash=Movement().Normalized();
                if(a.dash==Vector2.Zero){if(!testing)AimNow();a.dash=a.aim;}
                Pop(3,a.p,55);Cue(1,1.75f,-6);Flash(a.p,18,Jade);
                break;
        }
    }
    void FlushIntent(float dt){
        if(queued==Intent.None)return;
        if(WaitFor(queued)<=0){RequestAction(queued);return;}
        if((intentLeft-=dt)<=0)queued=Intent.None;
    }
}
