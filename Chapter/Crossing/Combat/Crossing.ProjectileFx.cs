using Godot;
using System;
using System.Collections.Generic;
using V=Godot.Vector2;
using C=Godot.Color;

public partial class Crossing
{
    // 代码绘制的元素击中特效记录：位置、类型、起始时刻、强弱、朝向。
    readonly List<(V P, Element Element, float At, bool Strong, float Angle)> typeHits = new();

    /// <summary>弹体与拖尾的颜色。物理沿用原来的青白。</summary>
    /// <param name="e">伤害类型。</param>
    /// <returns>颜色。</returns>
    C ShotInk(Element e)=>e==Element.Plain?Jade:TypeInk(e);

    /// <summary>击中特效在特效表里的行。物理用星芒，火用爆裂，霜用霜环，其余类型由代码另画。</summary>
    /// <param name="e">伤害类型。</param>
    /// <returns>行号，不在表内返回 -1。</returns>
    int ImpactRow(Element e)=>e switch{Element.Ember=>2,Element.Frost=>3,Element.Shock or Element.Rift or Element.Poison or Element.Soul=>-1,_=>1};

    /// <summary>登记一次代码绘制的元素击中特效。</summary>
    /// <param name="pos">命中位置。</param>
    /// <param name="element">伤害类型。</param>
    /// <param name="strong">是否重击。</param>
    /// <param name="angle">来袭方向。</param>
    void TypeImpact(V pos,Element element,bool strong,float angle){
        if(typeHits.Count>=48)typeHits.RemoveAt(0);
        typeHits.Add((pos,element,(float)motion,strong,angle));
    }

    /// <summary>弹体按武器或伤害类型绘制。敌方弹保持朱红，友方弹用青白与各自类型色。</summary>
    /// <param name="s">子弹。</param>
    void DrawShot(Shot s){
        V at=s.p-cam;
        if(s.kind==2){DrawLine(at,at-s.v*.045f,Red,3);DrawCircle(at,4,Red);return;}
        C ink=ShotInk(s.element);
        DrawLine(at,at-s.v*.045f,ink,3);
        if(s.kind==1&&s.element==Element.Plain&&s.weaponId==null){Frame(particles,9,at,26,false,Paper);return;}
        DrawSetTransform(at.Round(),s.v.Angle(),V.One);
        if(s.element!=Element.Plain)DrawCircle(V.Zero,9,new C(ink,.22f));
        if(s.weaponId!=null)DrawWeaponShot(s.weaponId);else if(s.element!=Element.Plain)DrawElementShot(s.element);else DrawCircle(V.Zero,4,ink);
        DrawSetTransform(V.Zero);
    }

    /// <summary>朝向 +X 的武器弹形，骨白弹体配一圈墨边。</summary>
    /// <param name="weapon">武器 Id。</param>
    void DrawWeaponShot(string weapon){
        switch(weapon){
            case "ring":
                DrawArc(V.Zero,5,0,Mathf.Tau,16,Gold,2);
                break;
            case "cannon":
                DrawCircle(V.Zero,5,Ink);
                DrawCircle(V.Zero,4,TypeInk(Element.Rift));
                break;
            case "blade":DrawArc(V.Zero,6,-1.9f,1.9f,12,Ink,4);DrawArc(V.Zero,6,-1.7f,1.7f,12,Paper,2);break;
            case "rifle":DrawLine(new(-6,0),new(5,0),Ink,4);DrawLine(new(-5,0),new(4,0),Paper,2);break;
            case "pike":DrawLine(new(-8,0),new(2,0),Ink,4);DrawLine(new(-7,0),new(2,0),Grey,2);DrawColoredPolygon(new[]{new V(2,-2.5f),new V(8,0),new V(2,2.5f)},Paper);break;
            case "scatter":DrawCircle(V.Zero,3.2f,Ink);DrawCircle(V.Zero,2.2f,Paper);break;
            case "hammer":DrawCircle(V.Zero,5,Ink);DrawCircle(V.Zero,4,Grey);DrawCircle(new(-1.5f,-1.5f),1.6f,Paper);break;
            case "bow":DrawLine(new(-7,0),new(6,0),Ink,3);DrawLine(new(-6,0),new(5,0),Paper,1.5f);DrawColoredPolygon(new[]{new V(5,-1.5f),new V(8,0),new V(5,1.5f)},Paper);DrawLine(new(-5,0),new(-8,-3),Gold,1.5f);DrawLine(new(-5,0),new(-8,3),Gold,1.5f);break;
            default:DrawCircle(V.Zero,4,Paper);break;
        }
    }

    /// <summary>朝向 +X 的元素弹体，每种类型一个独立轮廓。</summary>
    /// <param name="element">伤害类型。</param>
    void DrawElementShot(Element element){
        C ink=TypeInk(element);
        switch(element){
            case Element.Frost:DrawColoredPolygon(new[]{new V(7,0),new V(0,-3.5f),new V(-6,0),new V(0,3.5f)},ink);DrawLine(new(-3,0),new(4,0),Paper,1);DrawLine(new(-2,-2),new(-5,-4),ink,1);DrawLine(new(-2,2),new(-5,4),ink,1);break;
            case Element.Shock:{V[] zig={new(6,0),new(2,-3),new(-1,2),new(-4,-3),new(-7,0)};DrawPolyline(zig,ink,2.5f);DrawPolyline(new[]{zig[0],zig[1]},Paper,1);break;}
            case Element.Ember:DrawColoredPolygon(new[]{new V(-2,-2),new V(-9,0),new V(-2,2)},new C("c9502f"));DrawCircle(new(-1,0),4,ink);DrawCircle(new(1,0),2.2f,new C("ffe2a8"));break;
            case Element.Rift:DrawArc(V.Zero,5,.6f,2.5f,8,ink,2);DrawArc(V.Zero,5,3.7f,5.6f,8,ink,2);DrawLine(new(-1.5f,0),new(1.5f,0),Paper,1);break;
            case Element.Poison:DrawCircle(new(-7,-1),1.2f,ink);DrawCircle(new(-4,1.5f),1.8f,ink);DrawCircle(new(1,0),3.5f,ink);DrawCircle(new(2,-.5f),1.2f,Paper);break;
            case Element.Soul:DrawCircle(V.Zero,3,ink);DrawCircle(V.Zero,1.5f,Paper);break;
            default:DrawCircle(V.Zero,4,ink);break;
        }
    }

    /// <summary>绘制并清理代码绘制的元素击中特效。形状随时间展开后消散，不使用随机数。</summary>
    void DrawTypeHits(){
        foreach(var h in typeHits){
            float t=((float)motion-h.At)/TypeHitDuration(h.Element);
            if(t<0||t>=1)continue;
            C ink=TypeInk(h.Element);C fade=new(ink,1-t);V at=h.P-cam;float reach=h.Strong?34:20;
            switch(h.Element){
                case Element.Shock:
                    DrawCircle(at,3*(1-t),new C(Paper,1-t));
                    for(int j=0;j<4;j++){
                        float a=h.Angle+j*Mathf.Tau/4+(j%2)*.5f;V dir=V.Right.Rotated(a);V side=dir.Orthogonal();
                        V[] bolt={at,at+dir*reach*.4f*t+side*3,at+dir*reach*.7f*t-side*3,at+dir*reach*t};
                        DrawPolyline(bolt,fade,1.6f);
                    }
                    break;
                case Element.Rift:{float r=reach*(.4f+.6f*t);DrawArc(at,r,.5f+t*1.2f,2.4f+t*1.2f,10,fade,2);DrawArc(at,r,3.6f+t*1.2f,5.5f+t*1.2f,10,fade,2);
                    for(int j=0;j<4;j++)DrawLine(at+V.Right.Rotated(h.Angle+j*Mathf.Tau/4)*(r+4),at+V.Right.Rotated(h.Angle+j*Mathf.Tau/4)*(r+1),fade,1.5f);break;}
                case Element.Poison:
                    DrawCircle(at,4*(1-t),new C(ink,.5f*(1-t)));
                    for(int j=0;j<6;j++){V dir=V.Right.Rotated(h.Angle+j*Mathf.Tau/6+.3f);DrawCircle(at+dir*reach*t*.9f+V.Down*t*t*14,2.2f*(1-t*.5f),fade);}
                    break;
                case Element.Soul:
                    DrawCircle(at,(6+t*reach*.8f)*(1-t),new C(ink,.45f*(1-t)),false,1.5f);
                    for(int j=1;j<=3;j++)DrawCircle(at+V.Up*t*(8+j*5)+V.Right.Rotated(h.Angle+j*2.1f)*3,1.6f*(1-t),fade);
                    break;
            }
        }
        typeHits.RemoveAll(h=>(float)motion-h.At>=TypeHitDuration(h.Element));
    }

    /// <summary>每种代码绘制击中特效的时长。</summary>
    /// <param name="element">伤害类型。</param>
    /// <returns>秒。</returns>
    static float TypeHitDuration(Element element)=>element switch{Element.Shock=>.16f,Element.Poison=>.32f,_=>.3f};
}
