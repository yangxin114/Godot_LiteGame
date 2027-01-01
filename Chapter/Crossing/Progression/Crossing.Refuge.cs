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
            if(i!=CampRoles+SelectedSlot&&p.DistanceSquaredTo(spots[i])<17*17)return false;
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
            for(int i=0;i<spots.Length;i++)if((walker+delta).DistanceSquaredTo(spots[i])<17*17)TouchResident(i);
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
    int touched=-1;
    double touchTime=-2;
    void TouchResident(int i){
        if(i==11||i==CampRoles+SelectedSlot||i==touched&&clock-touchTime<.85)return;
        touched=i;touchTime=clock;
    }
    void ResidentSign(int i,V p,bool active,float t){
        Color tint=Sealed(i)?Grey:i>=12?Gold:Jade;
        V tip=(p+new V(0,-21+1.5f*Mathf.Sin(3*t+i))).Round();
        if((active||i<6||Party(i))&&!Sealed(i)){
            Rect(tip.X-4,tip.Y-10,9,10,Ink);
            Rect(tip.X-2,tip.Y-9,5,7,tint);
            Rect(tip.X,tip.Y-8,1,4,Ink);
            Rect(tip.X-1,tip.Y-1,3,1,tint);
        }
        if(active)for(int side=-1;side<=1;side+=2){
            float x=p.X+side*16;
            Rect(x,p.Y+7,2,9,tint);Rect(x+(side<0?0:-6),p.Y+15,8,1,tint);
        }
        float f=(float)(clock-touchTime)/.8f;
        if(touched==i&&f>=0&&f<1)for(int k=0;k<16;k++){
            float dx=(k%2==0?1:-1)*(12+(k*7%22)*f);
            float dy=14-(25+k*13%38)*f+10*f*f;
            Rect(Mathf.Round(p.X+dx),Mathf.Round(p.Y+dy),k%3==0?3:1,2,new Color(k%3==0?Gold:tint,1-f));
        }
    }
    void Crowd(V offset,float t)
    {
        motion=t;
        float Depth(int i)=>i==14?walker.Y:spots[i].Y;
        Array.Sort(order,(i,j)=>Depth(i).CompareTo(Depth(j)));
        foreach(int i in order){
            if(i==14){
                V at=walker-offset;
                Rect(at.X-10,at.Y+14,20,3,new Color(Ink,.7f));
                if(stride>0||hit>0)Actor(Selected,at,42,look,stride>0,Math.Max(0,hit/.29f),Paper);
                else Stand(Selected,at,47,Colors.White);
                continue;
            }
            if(i==CampRoles+SelectedSlot)continue;
            V p=spots[i]-offset;
            bool active=closest==i||approach==i||GetLocalMousePosition().DistanceTo(p)<26;
            if(i==11){
                V label=p+new V(0,9);
                Wash(label.X-38,label.Y-14,76,21);
                T(Who(i),label.X,label.Y,12,active?Paper:Jade,true);
                continue;
            }
            DrawLine(p+new V(-9,15),p+new V(9,15),new Color("16131d99"),6);
            Resident(i,p,i==10&&hit>0?43:Party(i)?40:35);
            ResidentSign(i,p,active,t);
            if(active||i==11||i==13||i==0||i==4){
                Wash(p.X-40,p.Y-54,80,19);
                T(i==0?Word("守灯人·传承","Legacy"):i==4?Word("观测者·注视","Gaze"):Who(i),p.X,p.Y-40,11,Party(i)||i==11?Gold:Jade,true);
            }
            if(Sealed(i))Icon(11,p+new V(14,10),15);

        }
        if(travel)for(int k=waypoint;k<route.Length;k+=3){var q=route[k]-offset;Rect(q.X,q.Y,2,2,Gold);}
    }
}
