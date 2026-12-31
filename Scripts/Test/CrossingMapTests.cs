using Godot;
using System;
using System.Linq;
using V = Godot.Vector2;

public partial class Crossing
{
    // Runs before SelfTest through the crossing-test argument; keeps the existing test file untouched.
    void MapTests()
    {
        var ground = map.GetNode<TileMapLayer>("Ground");
        if (ground.GetUsedCells().Count != CrossingMap.Grid.X * CrossingMap.Grid.Y || ground.TileSet.TileSize != new Vector2I(32, 32)) throw new Exception("map grid");
        foreach (var name in new[] { "Road", "Walls", "Props", "Clutter" })
            if (map.GetNode<TileMapLayer>(name).GetUsedCells().Count == 0) throw new Exception("map layer " + name);
        if (ground.TileSet.GetPhysicsLayersCount() != 1 || !map.IsRoad(new V(800, 592)) || map.IsRoad(new V(200, 400))) throw new Exception("tile physics or road");

        foreach(int source in new[]{0,1})
            if(((TileSetAtlasSource)ground.TileSet.GetSource(source)).TextureRegionSize!=ground.TileSet.TileSize)
                throw new Exception("tile texture size");
        map.SetActive(true);
        if (!map.Blocked(new V(16, 16)) || map.Blocked(new V(760, 930), 9)) throw new Exception("wall collision");
        if (!map.Blocked(new V(24 * 32 + 16, 5 * 32 + 16)) || !map.Blocked(new V(4 * 32 + 16, 28 * 32 + 16), 0)) throw new Exception("building collision");
        V pushed = map.Resolve(new V(40, 300), 9);
        if (map.Blocked(pushed, 9) || pushed.X < 73) throw new Exception("resolve " + pushed);
        V slide = map.Resolve(new V(76, 300) + V.Left * 5, 9);
        if (Math.Abs(slide.X-73)>.01f || Math.Abs(slide.Y - 300) > .5f) throw new Exception("slide " + slide);
        map.Travel(new V(100, 300), new V(20, 300), 9, out bool hit);
        if (!hit) throw new Exception("travel hit");

        Begin();
        for (int i = 0; i < 10; i++)
        {
            V site = new(config.Sites[i].X, config.Sites[i].Y);
            if (map.Blocked(a.loc[i], 12) || !map.Reachable(a.p, site) || !map.Reachable(a.p, a.loc[i])) throw new Exception("unreachable site " + i);
        }
        V[] walk = { new(760, 930), a.loc[0], a.loc[1], a.loc[3] };
        for (int i = 0; i + 1 < walk.Length; i++) if (!map.Line(walk[i], walk[i + 1], 10)) throw new Exception("route blocked " + i);
        for (int t = 0; t < 360; t += 10)
        {
            V c = new V(775, 585) + V.Right.Rotated(Mathf.DegToRad(t)) * 200;
            if (map.Blocked(c, 10)) throw new Exception("waiting circle " + t);
        }
        if (scenery.Any(s => map.Blocked(s.p, 8))) throw new Exception("scenery in wall");
        for (int i = 0; i < 300; i++) { V e = Edge(); if (map.Blocked(e, 16)) throw new Exception("spawn in wall"); }
        V lane = map.NearestFree(new V(16, 16), 16);
        if (map.Blocked(lane, 16)) throw new Exception("nearest free");

        ClearEnemies(); a.shots.Clear(); Shoot(new V(120, 592), V.Left, 0, 1);
        for (int i = 0; i < 60; i++) { Projectiles(1f / 60); MapCollide(); }
        if (a.shots.Count != 0) throw new Exception("shot through wall");
        Spawn(2, new V(40, 300)); a.p = new V(40, 300); MapCollide();
        if (map.Blocked(a.p, 9) || map.Blocked(a.mobs[0].p, 8)) throw new Exception("actors not pushed");

        int piles = map.Piles;
        Vector2I? pile = map.NearestPile(new V(760, 930), 4000);
        if (pile == null || piles < 8) throw new Exception("piles missing");
        V at = (pile.Value + V.One * .5f) * 32;
        int flashes = fx.Count;
        if (map.BreakNear(at, 10, Smash) != 1 || map.Piles != piles - 1 || map.Blocked(at, 2) || fx.Count <= flashes) throw new Exception("pile break");
        Vector2I? next = map.NearestPile(at, 4000); V other = (next.Value + V.One * .5f) * 32;
        a.p = map.Resolve(other - V.Right * 30, 9); a.aim = a.p.DirectionTo(other); a.attack = 0; a.beat = 1; ClearEnemies(); Attack(false); MapCollide();
        if (map.Piles != piles - 2) throw new Exception("swing break");
        map.Reset();
        if (map.Piles != piles || !map.Blocked(at, 2)) throw new Exception("pile reset");

        EnterBoss(); Tick(1f / 60);
        if (map.Active || map.Blocked(new V(16, 16)) || WorldShown) throw new Exception("boss room isolation");
        Begin(); Tick(1f / 60);
        if (!map.Active || !WorldShown) throw new Exception("map after boss");
        EnterTraining();
        if (WorldShown || ReferenceEquals(savedRun, a)) throw new Exception("training room isolation");
        LeaveTraining(); Begin(); ClearEnemies();
        GD.Print("MAP PASS");
    }
}
