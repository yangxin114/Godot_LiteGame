using Godot;
using System;
using System.Collections.Generic;
using V = Godot.Vector2;

public partial class Crossing
{
    // Share a reverse search between pursuers. Refresh only as the player crosses a cell or a pile breaks.
    readonly Dictionary<Vector2I,Vector2I> chaseNext = new();
    Vector2I chaseGoal = new(-1,-1);
    int chasePiles=-1;
    static readonly Vector2I[] Neighbours={ Vector2I.Left,Vector2I.Right,Vector2I.Up,Vector2I.Down };
    bool InVillage => !a.boss && !training;
    V Pursuit(V source)
    {
        const int size=CrossingMap.Tile;
        static Vector2I Cell(V p)=>(Vector2I)(p/size).Floor();
        static V CenterOf(Vector2I c)=>((V)c+V.One*.5f)*size;
        var goal=Cell(a.p);
        if(goal!=chaseGoal || chasePiles!=map.Piles){
            chaseGoal=goal;chasePiles=map.Piles;
            chaseNext.Clear();chaseNext[goal]=goal;
            Queue<Vector2I> queue=new();queue.Enqueue(goal);
            while(queue.TryDequeue(out var here)){
                foreach(var delta in Neighbours){
                    var next=here+delta;
                    if(chaseNext.ContainsKey(next)||!map.Free(CenterOf(next),8))continue;
                    chaseNext[next]=here;queue.Enqueue(next);
                }
            }
        }
        var current=Cell(source);
        if(!chaseNext.TryGetValue(current,out var nextCell)) return source.DirectionTo(a.p);
        var target=CenterOf(nextCell);
        if(!map.Line(source,target,7))target=CenterOf(current);
        return source.DirectionTo(target);
    }
}
