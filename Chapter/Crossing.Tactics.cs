using System;
using System.Linq;
using Godot;
using V=Godot.Vector2;
using C=Godot.Color;

public partial class Crossing
{
    AudioStreamPlayer2D warningSound;
    double nextWarning;
    void SignalAttack(V world,float pitch){
        if(testing||muted||opt.sfx==0||clock<nextWarning)return;
        V p=world-cam;
        if(p.DistanceTo(Center)>410)return;
        nextWarning=clock+.38;
        warningSound.Position=p;
        warningSound.VolumeDb=-10+Mathf.LinearToDb(opt.sfx/100f);
        warningSound.PitchScale=pitch;
        warningSound.Play();
    }

    // A charge commits to its lane. Archers cover one exit and leave the opposite side free.
    V ArcherAim(Mob archer,V target){
        var leader=a.mobs.FirstOrDefault(x=>x.k is 3 or 6 && x.hp>0 && x.wind>0 &&
            x.p.DistanceTo(archer.p)<160 && x.p.DistanceTo(target)<145);
        if(leader==null)return archer.p.DirectionTo(target);
        var side=leader.dir.Orthogonal()*41*(leader.id%2==0?1:-1);
        if(InVillage && !map.Line(archer.p,target+side,2))return archer.p.DirectionTo(target);
        return archer.p.DirectionTo(target+side);
    }
    // Telegraph and collision use the same world-space band. Keep it reachable on foot.
    void StartCross(Mob boss){
        float lane=a.p.Y<185?229:139;
        a.zones.Add(new Zone{kind=6,p=new V(320,lane),r=Rules.CrossSafeHalf,t=Rules.CrossWarning,power=Rules.CrossDamage});
        boss.cd=(Rules.CrossWarning+.85f)*Threat.Rate;
        a.rupture=(Rules.CrossWarning+2.35f)*Threat.Rate;
        SignalAttack(boss.p,.55f);
        Say(Word("百骸 · 截江，移入青色安全带","Crosscut · move into the jade lane"));
    }
    void DrawCross(Zone z){
        float top=z.p.Y-z.r,bottom=z.p.Y+z.r;
        float f=Math.Clamp(1-z.t/Rules.CrossWarning,0,1);
        Rect(0,0,640,top,new C(Red,.14f+.12f*f));
        Rect(0,bottom,640,360-bottom,new C(Red,.14f+.12f*f));
        Rect(0,top,640,z.r*2,new C(Jade,.12f));
        Rect(0,top,640,2,Jade);Rect(0,bottom-2,640,2,Jade);
        Rect(0,top*f,640,2,Red);Rect(0,360-(360-bottom)*f,640,2,Red);
        for(int x=36;x<630;x+=64){
            DrawLine(new(x-5,top-13),new(x,top-8),Gold,2);DrawLine(new(x,top-8),new(x+5,top-13),Gold,2);
            DrawLine(new(x-5,bottom+13),new(x,bottom+8),Gold,2);DrawLine(new(x,bottom+8),new(x+5,bottom+13),Gold,2);
        }
        T(Word("安全  ","Safe  ")+$"{z.t:0.0}s",58,z.p.Y+3,12,Jade,true);
    }
    void StartVolley(Mob boss){
        a.rupture=Math.Max(a.rupture,1.7f*Threat.Rate);
        boss.cd=Math.Max(boss.cd,2.8f*Threat.Rate);
        boss.volley=1.1f;
        boss.fan=boss.p.DirectionTo(a.p);
        if(boss.fan==V.Zero)boss.fan=V.Down;
        SignalAttack(boss.p,.64f);
        Say(Word("骨雨 · 穿过箭隙","Bone rain · slip between lanes"));
    }
    void VolleyTick(Mob boss,float dt){
        if((boss.volley-=dt)>0)return;
        int spread=a.guardPhase==2?3:2;
        for(int i=-spread;i<=spread;i++){
            Shoot(boss.p,boss.fan.Rotated(i*.45f),2,13,a.guardPhase==2?180:151);
            a.shots[^1].bone=true;
        }
        // The echo locks to the cast position and leaves a punish window on a clean sidestep.
        a.zones.Add(new Zone{kind=7,p=a.p,r=a.guardPhase==2?53:43,t=Rules.BoneEchoDelay,power=Rules.BoneEchoPower});
        a.rupture=Math.Max(a.rupture,(Rules.BoneEchoDelay+.9f)*Threat.Rate);
        boss.cd=Math.Max(boss.cd,(Rules.BoneEchoDelay+.25f)*Threat.Rate);
        Say(Word("骨鸣 · 离开脚下红圈，趁破势反击","Echo · leave the circle, then counter"));
        Cue(1,.65f,-3);
    }
    void DrawVolley(Mob m,V p){
        float t=1-m.volley/1.1f;
        int spread=a.guardPhase==2?3:2;
        for(int i=-spread;i<=spread;i++){
            V dir=m.fan.Rotated(i*.45f);
            DrawLine(p,p+dir*242,new C(Red,.2f),10);
            DrawLine(p,p+dir*242,new C(Red,.8f),1);
            DrawLine(p+dir*220*t,p+dir*(220*t+19),Gold,3);
        }
    }
    void FieldLight(){
        if(a.boss||a.wave<=0)return;
        float t=Math.Min(1,a.wave/2);
        for(int i=0;i<25;i++){
            float z=motion*(14+i%5*4);
            V p=new((i*137+z)%670-15,(i*71+390-motion*24%390)%390-15);
            DrawLine(p,p+new V(-2,3),new C(Gold,t*(.33f+.22f*Mathf.Sin(i+motion*3))),1.5f);
        }
        if(a.lantern!=0){
            for(int j=0;j<5;j++)DrawRect(new Rect2(j,j,640-j*2,360-j*2),
                new C(Gold,(.12f+.055f*Mathf.Sin(motion*3))*(1-j*.16f)),false,2);
        }
    }
    void WeaponTrail(V p){
        if(weaponTime<=0)return;
        float t=1-weaponTime/.18f;
        if(isShot){
            var fire=p+weaponDir*23;
            DrawLine(fire,fire+weaponDir*(21-16*t),new C(Paper,1-t),4);
            for(int i=-1;i<=1;i++)DrawLine(fire,fire+weaponDir.Rotated(.42f*i)*27*t,new C(Gold,1-t),2);
        }else{
            if(EquippedWeapon.Mode=="sweep"){DrawCircle(p,Reach*t,new C(Gold,1-t),false,3);return;}
            if(EquippedWeapon.Mode=="thrust"){DrawLine(p,p+weaponDir*Reach*Mathf.Sin(t*Mathf.Pi),new C(Paper,1-t),4);return;}
            float end=weaponDir.Angle()+(t-.5f)*3.7f;
            float radius=Reach+(isThird?11:0);
            for(int i=0;i<6;i++)DrawArc(p,radius-i*1.6f,end-1.3f,end,18,
                new C(isThird?Gold:Jade,(1-t)*(1-i/6f)),1.8f);
        }
    }
    float weaponTime;
    V weaponDir;
    bool isThird,isShot;
}
