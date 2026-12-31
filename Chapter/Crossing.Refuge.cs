using Godot;
using System;
using System.Linq;
using V=Godot.Vector2;

public partial class Crossing
{
    readonly AStarGrid2D paths=new();
    V[] route=Array.Empty<V>();
    int waypoint;
    readonly int[] order=Enumerable.Range(0,15).ToArray();
    bool Party(int i)=>i is >=6 and <=9 or >=12;
    bool Sealed(int i)=>i is >=6 and <=9||i==13&&profile.wins==0;
    // Coordinates refer to the centre of each actor, allowing 16 px below for feet.
    bool OpenGround(V p)
    {
        if(!Geometry2D.IsPointInPolygon(p,groundBorder))return false;
        for(int i=0;i<spots.Length;i++)
            if(i!=12+Selected&&p.DistanceSquaredTo(spots[i])<17*17)return false;
        return true;
    }
    void Plan(V destination)
    {
        const int step=6;
        if(paths.Region.Size.X==0){
            paths.Region=new Rect2I(16,36,102,35);
            paths.CellSize=V.One*step;
            paths.DiagonalMode=AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles;
            paths.Update();
        }
        Vector2I from=default,to=default;
        float bestStart=float.MaxValue,bestEnd=float.MaxValue;
        for(int y=36;y<71;y++)for(int x=16;x<118;x++){
            var id=new Vector2I(x,y);
            V pos=(V)id*step;
            bool free=OpenGround(pos);
            paths.SetPointSolid(id,!free);
            if(!free)continue;
            float start=walker.DistanceSquaredTo(pos),end=destination.DistanceSquaredTo(pos);
            if(start<bestStart){from=id;bestStart=start;}
            if(end<bestEnd){to=id;bestEnd=end;}
        }
        route=paths.GetPointPath(from,to);waypoint=0;
        travel=route.Length>0;
    }
    void StepCamp(float dt)
    {
        if(opt.weather==0 && clock>=weatherChange) SetWeather();
        int Down(int i)=>Input.IsKeyPressed(opt.keys[i])?1:0;
        V dir=new(Down(3)-Down(2),Down(1)-Down(0)),before=walker;
        if(dir!=V.Zero){
            travel=false;approach=-1;
            V delta=dir.Normalized()*dt*125;
            if(OpenGround(walker+new V(delta.X,0)))walker.X+=delta.X;
            if(OpenGround(walker+new V(0,delta.Y)))walker.Y+=delta.Y;
        }
        if(travel){
            if(approach>=0&&walker.DistanceTo(goal)<35){look=walker.DirectionTo(goal);OpenCamp(approach);}
            else {
                float left=125*dt;
                while(left>0 && waypoint<route.Length){
                    V point=route[waypoint];
                    float distance=walker.DistanceTo(point);
                    walker=walker.MoveToward(point,left);left-=distance;
                    if(left>=0)waypoint++;
                }
                if(waypoint>=route.Length)travel=false;
            }
        }
        if(before!=walker){look=before.DirectionTo(walker);stride+=dt*10;}else stride=0;
    }
    // Keep feet planted, compress the coat at the waist and lift the head.
    void Breathe(Texture2D sheet,Rect2 src,V p,float size,int id)
    {
        float phase=(float)clock*(2.1f+id%5*.16f)+id*1.71f;
        float rise=Mathf.Round((1+Mathf.Sin(phase))*size*.025f);
        V origin=(p-V.One*size/2).Round();
        void Strip(float a,float b,float upper,float lower){
            DrawTextureRectRegion(sheet,new Rect2(origin+V.Down*(size*a-upper),new V(size,size*(b-a)+upper-lower)),
                new Rect2(src.Position+V.Down*src.Size.Y*a,new V(src.Size.X,src.Size.Y*(b-a))));
        }
        Strip(0,.5f,rise,rise);
        Strip(.5f,.78f,rise,0);
        Strip(.78f,1,0,0);
    }
    void Crowd(V offset,float t)
    {
        motion=t;
        float Depth(int i)=>i==14?walker.Y:spots[i].Y;
        Array.Sort(order,(i,j)=>Depth(i).CompareTo(Depth(j)));
        foreach(int i in order){
            if(i==14){
                V at=walker-offset;
                DrawArc(at+V.Down*15,12,0,Mathf.Tau,28,Jade,1);
                if(stride>0||hit>0)Actor(Selected,at,42,look,stride>0,Math.Max(0,hit/.29f),Paper);
                else Stand(Selected,at,47,Colors.White);
                continue;
            }
            if(i==12+Selected)continue;
            V p=spots[i]-offset;
            bool active=closest==i||approach==i||GetLocalMousePosition().DistanceTo(p)<26;
            if(i==11){
                V label=p+new V(0,9);
                Wash(label.X-38,label.Y-14,76,21);
                T(Who(i),label.X,label.Y,12,active?Paper:Jade,true);
                continue;
            }
            DrawLine(p+new V(-9,15),p+new V(9,15),new Color("16131d99"),6);
            if(Party(i))DrawArc(p+V.Down*14,14,0,Mathf.Tau,30,Sealed(i)?Grey:Gold,1);
            Resident(i,p,i==10&&hit>0?43:Party(i)?40:35);
            if(active) Orbit(p,22,Jade,0);
            if(i<6){
                DrawCircle(p+V.Up*25,5,Ink);
                DrawCircle(p+V.Up*25,3,Jade);
                DrawLine(p+new V(-2,-22),p+new V(-4,-19),Jade,2);
            }
            if(active||i==11||i==13||i==0||i==4){
                Wash(p.X-34,p.Y-49,68,20);
                T(i==0?Word("守灯人·传承","Legacy"):i==4?Word("观测者·注视","Gaze"):Who(i),p.X,p.Y-35,10,Party(i)||i==11?Gold:Jade,true);
            }
            if(Sealed(i))Icon(11,p+new V(14,10),15);

        }
        if(travel)for(int k=waypoint;k<route.Length;k+=3)DrawCircle(route[k]-offset,1.5f,Gold);
    }
}
