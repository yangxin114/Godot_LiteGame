using Godot;
using System;
using System.Collections.Generic;
using V = Godot.Vector2;

public partial class Crossing
{
    bool InVillage => !a.boss && !training;
    readonly CrossingPursuit pursuit = new();
    V Pursuit(V source)=>pursuit.Direction(map,source,a.p);
}

/// <summary>追逐流向场：以玩家所在格为终点做一次反向搜索，全体追击者共用。玩家换格或地图上堆垛数量变化时重建。</summary>
class CrossingPursuit
{
    readonly Dictionary<Vector2I,Vector2I> next = new();
    Vector2I goal = new(-1,-1);
    int piles=-1;
    static readonly Vector2I[] Neighbours={ Vector2I.Left,Vector2I.Right,Vector2I.Up,Vector2I.Down };
    /// <summary>新开一局时作废缓存，下一步重新搜索。</summary>
    public void Reset(){piles=-1;}
    /// <summary>给出从 source 出发朝 target 前进的方向；无路可走时直线朝向目标。</summary>
    /// <param name="map">地图碰撞与通行查询。</param>
    /// <param name="source">追击者位置。</param>
    /// <param name="target">玩家位置。</param>
    public V Direction(CrossingMap map, V source, V target)
    {
        const int size=CrossingMap.Tile;
        static Vector2I Cell(V p)=>(Vector2I)(p/size).Floor();
        static V CenterOf(Vector2I c)=>((V)c+V.One*.5f)*size;
        var here=Cell(target);
        if(here!=goal || piles!=map.Piles){
            goal=here;piles=map.Piles;
            next.Clear();next[here]=here;
            Queue<Vector2I> queue=new();queue.Enqueue(here);
            while(queue.TryDequeue(out var cell)){
                foreach(var delta in Neighbours){
                    var n=cell+delta;
                    if(next.ContainsKey(n)||!map.Free(CenterOf(n),8))continue;
                    next[n]=cell;queue.Enqueue(n);
                }
            }
        }
        var current=Cell(source);
        if(!next.TryGetValue(current,out var nextCell)) return source.DirectionTo(target);
        var aim=CenterOf(nextCell);
        if(!map.Line(source,aim,7))aim=CenterOf(current);
        return source.DirectionTo(aim);
    }
}
