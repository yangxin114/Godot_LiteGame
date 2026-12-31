using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using V = Godot.Vector2;

// Chapter ground: TileMapLayers share one TileSet. Blocking comes only from the tile collision
// polygons, so painting in the editor changes gameplay without touching code.
public partial class CrossingMap : Node2D
{
    public const int Tile = 32;
    public static readonly Vector2I Grid = new(48, 36);
    public static readonly Vector2 Size = new(Grid.X * Tile, Grid.Y * Tile);
    static readonly Vector2I[] Steps = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
    TileMapLayer road, walls, props, clutter;
    readonly Dictionary<Vector2I, List<V[]>> solids = new();
    readonly Dictionary<Vector2I, Vector2I> piles = new();

    public bool Active { get; private set; } = true;
    public void SetActive(bool value) => Active = value;
    public int Piles => piles.Count;
    public Font Font { get; set; }
    public Vector2 Focus { get; set; }

    public override void _Ready()
    {
        road = GetNode<TileMapLayer>("Road"); walls = GetNode<TileMapLayer>("Walls");
        props = GetNode<TileMapLayer>("Props"); clutter = GetNode<TileMapLayer>("Clutter");
        foreach (var cell in clutter.GetUsedCells()) piles[cell] = clutter.GetCellAtlasCoords(cell);
        foreach(var cell in piles.Keys) original[cell]=(clutter.GetCellSourceId(cell),clutter.GetCellAtlasCoords(cell),clutter.GetCellAlternativeTile(cell));
        Rebuild();
    }
    V[][] Shapes(TileMapLayer layer, Vector2I cell)
    {

        var data = layer.GetCellTileData(cell);
        var list = new List<V[]>();
        for (int i = 0; i < data.GetCollisionPolygonsCount(0); i++)
        {
            var points = data.GetCollisionPolygonPoints(0, i);
            var poly = new V[points.Length];
            for (int j = 0; j < points.Length; j++) poly[j] = (cell + V.One * .5f) * Tile + points[j];
            list.Add(poly);
        }
        return list.ToArray();
    }
    void Rebuild()
    {
        solids.Clear();
        foreach (var layer in new[] { walls, props, clutter })
            foreach (var cell in layer.GetUsedCells())
            {
                var polys = Shapes(layer, cell);
                if (polys.Length > 0) solids[cell] = polys.ToList();
            }
    }
    IEnumerable<V[]> Nearby(V p, float radius)
    {
        Vector2I lo = new((int)MathF.Floor((p.X - radius) / Tile), (int)MathF.Floor((p.Y - radius) / Tile));
        Vector2I hi = new((int)MathF.Floor((p.X + radius) / Tile), (int)MathF.Floor((p.Y + radius) / Tile));
        for (int x = lo.X; x <= hi.X; x++) for (int y = lo.Y; y <= hi.Y; y++)
            if (solids.TryGetValue(new Vector2I(x, y), out var polys)) foreach (var poly in polys) yield return poly;
    }
    static V Closest(V[] poly, V p)
    {
        V best = poly[0]; float distance = float.MaxValue;
        for (int i = 0; i < poly.Length; i++)
        {
            V c = Geometry2D.GetClosestPointToSegment(p, poly[i], poly[(i + 1) % poly.Length]);
            float d = c.DistanceSquaredTo(p);
            if (d < distance) { distance = d; best = c; }
        }
        return best;
    }
    public bool Blocked(V p, float radius = 0)
    {
        if (!Active) return false;
        foreach (var poly in Nearby(p, radius))
        {
            if (Geometry2D.IsPointInPolygon(p, poly)) return true;
            if (radius > 0 && Closest(poly, p).DistanceTo(p) < radius-.001f) return true;
        }
        return false;
    }
    // Pushes a circle out of every overlapping tile polygon; tangential motion is preserved.
    public V Resolve(V p, float radius)
    {
        if (!Active) return p;
        for (int pass = 0; pass < 4; pass++)
        {
            V push = V.Zero; float depth = 0;
            foreach (var poly in Nearby(p, radius))
            {
                V c = Closest(poly, p); float d = c.DistanceTo(p);
                bool inside = Geometry2D.IsPointInPolygon(p, poly);
                float amount = inside ? d + radius : radius - d;
                if (amount <= depth) continue;
                V dir = inside ? c - p : p - c;
                if (dir.LengthSquared() < .0001f) dir = V.Up;
                depth = amount; push = dir.Normalized() * amount;
            }
            if (depth <= 0) break;
            p += push;
        }
        return Blocked(p,radius)?NearestFree(p,radius):p;
    }
    // Swept move for dashes, rushes and knocked-back bodies. Stops when forward progress is lost at a wall.
    public V Travel(V from, V to, float radius, out bool hit)
    {
        hit = false;
        if (!Active) return to;
        V delta = to - from, dir = delta.Normalized(); float length = delta.Length();
        if (length < .01f) return Resolve(to, radius);
        int steps = Math.Max(1, (int)MathF.Ceiling(length / (radius * .5f)));
        V at = from;
        for (int i = 1; i <= steps; i++)
        {
            V next = Resolve(from + delta * (i / (float)steps), radius);
            if ((next - from).Dot(dir) < length * i / steps - 1f) { hit = true; break; }
            at = next;
        }
        return at;
    }
    public bool IsRoad(V p) => road.GetCellSourceId(new Vector2I((int)MathF.Floor(p.X / Tile), (int)MathF.Floor(p.Y / Tile))) >= 0;
    public bool Free(V p, float radius) => RectBounds().HasPoint(p) && !Blocked(p, radius);
    static Rect2 RectBounds() => new(V.One * 20, Size - V.One * 40);
    public V NearestFree(V p, float radius)
    {
        if (Free(p, radius)) return p;
        Vector2I home = new((int)MathF.Floor(p.X / Tile), (int)MathF.Floor(p.Y / Tile));
        for (int ring = 1; ring < 24; ring++)
            for (int x = -ring; x <= ring; x++) for (int y = -ring; y <= ring; y++)
            {
                if (Math.Abs(x) != ring && Math.Abs(y) != ring) continue;
                V at = (home + new Vector2I(x, y) + V.One * .5f) * Tile;
                if (Free(at, radius)) return at;
            }
        return Size * .5f;
    }
    // Breadth-first search over tile centres; the player radius is smaller than a tile.
    public bool Reachable(V from, V to, float radius = 12)
    {
        if (!Active) return true;
        if (!Free(to, radius)) return false;
        Vector2I start = new((int)MathF.Floor(from.X / Tile), (int)MathF.Floor(from.Y / Tile));
        Vector2I goal = new((int)MathF.Floor(to.X / Tile), (int)MathF.Floor(to.Y / Tile));
        var seen = new HashSet<Vector2I> { start };
        var queue = new Queue<Vector2I>(); queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            if (cell == goal) return true;
            foreach (var step in Steps)
            {
                var next = cell + step;
                if (seen.Add(next) && Free((next + V.One * .5f) * Tile, radius)) queue.Enqueue(next);
            }
        }
        return false;
    }
    public bool Line(V from, V to, float radius)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(from.DistanceTo(to) / 8));
        for (int i = 0; i <= steps; i++) if (Blocked(from.Lerp(to, i / (float)steps), radius)) return false;
        return true;
    }
    public Vector2I? NearestPile(V p, float range)
    {
        Vector2I? best = null; float distance = range;
        foreach (var cell in piles.Keys)
        {
            float d = ((cell + V.One * .5f) * Tile).DistanceTo(p);
            if (d < distance) { distance = d; best = cell; }
        }
        return best;
    }
    public int BreakNear(V point, float radius, Action<V> onBreak)
    {
        int count = 0;
        foreach (var cell in piles.Keys.ToArray())
        {
            V at = (cell + V.One * .5f) * Tile;
            if (at.DistanceTo(point) > radius + Tile * .35f) continue;
            piles.Remove(cell); solids.Remove(cell); clutter.EraseCell(cell); onBreak(at); count++;
        }
        return count;
    }
    readonly Dictionary<Vector2I,(int source,Vector2I coords,int variant)> original = new();
    public void Reset()
    {
        piles.Clear();
        foreach (var cell in clutter.GetUsedCells()) clutter.EraseCell(cell);
        foreach (var (cell, atlas) in original) { clutter.SetCell(cell, atlas.source, atlas.coords,atlas.variant); piles[cell] = atlas.coords; }
        Rebuild();
    }
    public void Present(V cam, bool visible, Vector2 player)
    {
        Visible = visible; Position = -cam.Round();
        if (!visible) return;
        Focus = player;
        QueueRedraw();
    }
    public override void _Draw()
    {
        if (!Active || !Visible) return;
        var pile = NearestPile(Focus, 64);
        if (pile == null) return;
        float pulse = .55f + .35f * Mathf.Sin((float)Time.GetTicksMsec() * .006f);
        var cell = (pile.Value + V.One * .5f) * Tile;
        DrawRect(new Rect2(cell - V.One * 17, V.One * 34), new Color("e7c58f", pulse), false, 1.5f);
        DrawRect(new Rect2(cell - V.One * 19, V.One * 38), new Color("e7c58f", pulse * .45f), false, 1);
        if(Font!=null){
            string hint=Tr("可击破");
            float w=Font.GetStringSize(hint,HorizontalAlignment.Left,-1,12).X;
            var at=(cell+new V(-w/2,-25)).Round();
            DrawRect(new Rect2(at+new V(-4,-13),new V(w+8,17)),new Color("10191dda"));
            DrawString(Font,at,hint,HorizontalAlignment.Left,-1,12,new Color("f5e8c9"));
        }
    }
}
