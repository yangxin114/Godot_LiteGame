using Godot;
using System;
using System.Linq;
using V = Godot.Vector2;

public partial class Crossing
{
    CrossingMap map;

    void InitMap()
    {
        map = GD.Load<PackedScene>("res://Chapter/Crossing/Core/CrossingMap.tscn").Instantiate<CrossingMap>();
        AddChild(map); map.Font = font;
    }
    bool WorldShown => !a.boss && !training && !mapOpen && !settings && !quitAsk && screen != "camp" && !(screen == "gear" && gearReturn == "train");
    // The combat rules move positions first; tile polygons then push actors back and stop shots.
    void MapCollide()
    {
        if (!map.Active) return;
        a.p = map.Resolve(a.p, 9);
        foreach (var m in a.mobs) if (m.hp > 0) m.p = map.Resolve(m.p, m.k == 7 ? 22 : 8);
        for (int i = a.shots.Count - 1; i >= 0; i--)
            if (map.Blocked(a.shots[i].p, 2)) { Pop(1, a.shots[i].p, 18); a.shots.RemoveAt(i); }

    }
    void Smash(V at)
    {
        a.broken.Add(at); Pop(1, at, 34); Flash(at, 20, Gold); Sound(7);
        if (RandomSource.NextDouble() < .6) Drop(at, true);
    }
    void MapBreakNear(V point, float radius) => map.BreakNear(point, radius, Smash);
}
