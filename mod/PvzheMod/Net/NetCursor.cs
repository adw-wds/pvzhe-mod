using System.Collections.Generic;
using Godot;







public static class NetCursor
{
    
    const int SendIntervalMs = 100;
    
    const int StaleMs = 3000;
    
    const float FixedScale = 8f;

    static CanvasLayer _layer;
    static ulong _lastSendMs;
    static readonly Dictionary<ushort, Cursor> _cursors = new Dictionary<ushort, Cursor>();

    sealed class Cursor
    {
        public Node2D Node;
        public Polygon2D Arrow;
        public Label Name;
        public Vector2 World;
        public ulong LastMs;
        public byte Slot = 255;
    }

    
    public static void Reset()
    {
        foreach (var kv in _cursors) Free(kv.Value);
        _cursors.Clear();
        _lastSendMs = 0;
    }

    
    public static void MarkBattleStarted() { Reset(); }

    static void Free(Cursor c)
    {
        try { if (c != null && c.Node != null && GodotObject.IsInstanceValid(c.Node)) c.Node.QueueFree(); } catch { }
    }

    
    public static void OnRemoteCursor(ushort id, int fx, int fy)
    {
        var c = EnsureCursor(id);
        if (c == null) return;
        c.World = new Vector2(fx / FixedScale, fy / FixedScale);
        c.LastMs = Time.GetTicksMsec();
        if (c.Node != null && GodotObject.IsInstanceValid(c.Node)) c.Node.Visible = true;
    }

    public static void Tick(Node root)
    {
        try { TickCore(root); }
        catch { }   
    }

    static ulong _lastErrMs;

    static void TickCore(Node root)
    {
        if (root == null) return;
        if (!NetSession.InRoom)
        {
            if (_cursors.Count > 0) Reset();
            return;
        }
        EnsureLayer(root);

        ulong now = Time.GetTicksMsec();
        if (now - _lastErrMs < 3000) return;   
        _lastErrMs = now - 3000;

        
        if (!NetSession.Started)
        {
            if (_cursors.Count > 0) Reset();
            return;
        }

        Viewport vp = null;
        Camera2D cam = null;
        try
        {
            vp = root.GetViewport();
            if (vp != null) cam = vp.GetCamera2D();
        }
        catch { }

        SendMine(now, vp, cam);
        SyncPeers();
        Layout(vp, cam, now);
    }

    static void EnsureLayer(Node root)
    {
        if (_layer != null && GodotObject.IsInstanceValid(_layer)) return;
        _layer = new CanvasLayer { Name = "NetCursorLayer", Layer = 152 };
        root.AddChild(_layer);
        _cursors.Clear();
    }

    
    static void SendMine(ulong now, Viewport vp, Camera2D cam)
    {
        if (now - _lastSendMs < SendIntervalMs) return;
        
        if (!NetBudget.TryTake()) return;
        _lastSendMs = now;
        Vector2 w = MouseWorld(vp, cam);
        NetSession.SendCursor((int)(w.X * FixedScale), (int)(w.Y * FixedScale));
    }

    
    static Vector2 MouseWorld(Viewport vp, Camera2D cam)
    {
        try
        {
            if (cam != null && GodotObject.IsInstanceValid(cam)) return cam.GetGlobalMousePosition();
            if (vp != null) return vp.GetMousePosition();
        }
        catch { }
        return Vector2.Zero;
    }

    
    static Vector2 ToScreen(Viewport vp, Camera2D cam, Vector2 world)
    {
        try
        {
            if (cam == null || !GodotObject.IsInstanceValid(cam)) return world;
            Vector2 half = vp != null ? vp.GetVisibleRect().Size * 0.5f : new Vector2(640, 360);
            return (world - cam.GetScreenCenterPosition()) * cam.Zoom + half;
        }
        catch { }
        return world;
    }

    
    static void SyncPeers()
    {
        var seen = new List<ushort>();
        foreach (var p in NetSession.Players)
        {
            if (p == null || p.Id == NetSession.MyPlayerId) continue;
            var c = EnsureCursor(p.Id);
            if (c == null) continue;
            seen.Add(p.Id);

            if (c.Slot != p.Color)
            {
                c.Slot = p.Color;
                PeerColors.GetRgb(p.Color, out float r, out float g, out float b);
                var col = new Color(r, g, b);
                if (c.Arrow != null && GodotObject.IsInstanceValid(c.Arrow)) c.Arrow.Color = col;
                if (c.Name != null && GodotObject.IsInstanceValid(c.Name)) c.Name.Modulate = col;
            }
            if (c.Name != null && GodotObject.IsInstanceValid(c.Name)) c.Name.Text = ": " + (p.Nick ?? "");
        }

        
        
        
        if (seen.Count == 0) return;

        List<ushort> gone = null;
        foreach (var kv in _cursors)
        {
            bool stillHere = false;
            for (int i = 0; i < seen.Count; i++) if (seen[i] == kv.Key) { stillHere = true; break; }
            if (!stillHere) { if (gone == null) gone = new List<ushort>(); gone.Add(kv.Key); }
        }
        if (gone == null) return;
        foreach (var id in gone)
        {
            Free(_cursors[id]);
            _cursors.Remove(id);
        }
    }

    static Cursor EnsureCursor(ushort id)
    {
        if (_cursors.TryGetValue(id, out var c)) return c;
        if (_layer == null || !GodotObject.IsInstanceValid(_layer)) return null;

        var node = new Node2D { Name = "NetCur" + id };
        var arrow = new Polygon2D
        {
            Polygon = new Vector2[] { new Vector2(0, 0), new Vector2(0, 18), new Vector2(13, 13) },
            Color = new Color(1, 1, 1)
        };
        node.AddChild(arrow);

        var label = new Label { Text = "", Position = new Vector2(14, 12) };
        node.AddChild(label);

        _layer.AddChild(node);
        c = new Cursor { Node = node, Arrow = arrow, Name = label };
        _cursors[id] = c;
        return c;
    }

    
    static void Layout(Viewport vp, Camera2D cam, ulong now)
    {
        foreach (var kv in _cursors)
        {
            var c = kv.Value;
            if (c?.Node == null || !GodotObject.IsInstanceValid(c.Node)) continue;
            bool fresh = c.LastMs != 0 && now - c.LastMs <= StaleMs;
            c.Node.Visible = fresh;
            if (!fresh) continue;
            c.Node.Position = ToScreen(vp, cam, c.World);
        }
    }
}
