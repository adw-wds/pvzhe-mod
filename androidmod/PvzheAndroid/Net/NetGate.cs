using System;
using System.Collections.Generic;
using Godot;
using PvzheMod;














public static class NetGate
{
    const int TickMs = 200;

    static readonly Dictionary<ushort, byte> _ready = new Dictionary<ushort, byte>();
    static ulong _lastTickMs;
    static bool _wePaused;
    static CanvasLayer _layer;
    static Label _title, _detail;
    static bool _lastBroadcast = true;   

    public static bool AllReady { get; private set; }
    public static int ReadyCount { get; private set; }
    public static int TotalCount { get; private set; }
    
    public static bool Waiting { get { return _wePaused; } }

    public static void Reset()
    {
        _ready.Clear();
        AllReady = false;
        ReadyCount = 0;
        TotalCount = 0;
        _lastBroadcast = true;
        HideOverlay();
        if (_wePaused)
        {
            _wePaused = false;
            try
            {
                var tree = Engine.GetMainLoop() as SceneTree;
                if (tree != null) tree.Paused = false;
            }
            catch { }
        }
    }

    public static void Tick(Node root)
    {
        try { TickCore(root); } catch { }
    }

    static void TickCore(Node root)
    {
        if (root == null) return;
        if (!NetSession.InRoom || !NetSession.Started)
        {
            if (_ready.Count > 0 || _wePaused) Reset();
            return;
        }

        ulong now = Time.GetTicksMsec();
        if (now - _lastTickMs < TickMs) return;
        _lastTickMs = now;

        bool myReady = GameCheats.NetGetPlantReady() == 1;

        
        if (myReady != _lastBroadcast)
        {
            _lastBroadcast = myReady;
            Broadcast(myReady);
        }
        _ready[NetSession.MyPlayerId] = (byte)(myReady ? 1 : 0);

        
        int total = 0, ready = 0;
        var players = NetSession.Players;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (p == null) continue;
            total++;
            byte r;
            if (_ready.TryGetValue(p.Id, out r) && r != 0) ready++;
        }
        if (total == 0) total = 1;   

        ReadyCount = ready;
        TotalCount = total;
        AllReady = myReady && ready >= total;

        if (myReady && !AllReady) ShowWaiting(root, ready, total);
        else HideWaiting();
    }

    static void Broadcast(bool ready)
    {
        try
        {
            var w = new BitWriter();
            w.WriteByte(NetProto.SyncReady);
            w.WriteU16(NetSession.MyPlayerId);
            w.WriteByte((byte)(ready ? 1 : 0));
            NetSession.SendSync(w.ToArray());
        }
        catch { }
    }

    
    public static void OnReady(ushort id, bool ready)
    {
        try { _ready[id] = (byte)(ready ? 1 : 0); } catch { }
    }

    
    static void ShowWaiting(Node root, int ready, int total)
    {
        EnsureLayer(root);
        if (_layer == null || !GodotObject.IsInstanceValid(_layer)) return;

        if (_title != null && GodotObject.IsInstanceValid(_title)) _title.Text = "等待成员准备";
        if (_detail != null && GodotObject.IsInstanceValid(_detail))
            _detail.Text = "已准备 " + ready + " / " + total + "\n所有人选完卡后自动开始";
        _layer.Visible = true;

        if (!_wePaused)
        {
            try
            {
                var tree = root.GetTree();
                if (tree != null && !tree.Paused) { tree.Paused = true; _wePaused = true; }
            }
            catch { }
        }
    }

    static void HideWaiting()
    {
        HideOverlay();
        if (!_wePaused) return;
        _wePaused = false;
        try
        {
            var tree = Engine.GetMainLoop() as SceneTree;
            if (tree != null) tree.Paused = false;
        }
        catch { }
    }

    static void HideOverlay()
    {
        try { if (_layer != null && GodotObject.IsInstanceValid(_layer)) _layer.Visible = false; } catch { }
    }

    static void EnsureLayer(Node root)
    {
        if (_layer != null && GodotObject.IsInstanceValid(_layer)) return;

        
        _layer = new CanvasLayer { Name = "NetGateLayer", Layer = 158, ProcessMode = Node.ProcessModeEnum.Always };

        var dim = new ColorRect { Color = new Color(0f, 0f, 0f, 0.45f) };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        dim.MouseFilter = Control.MouseFilterEnum.Ignore;
        _layer.AddChild(dim);

        var cc = new CenterContainer();
        cc.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        cc.MouseFilter = Control.MouseFilterEnum.Ignore;
        _layer.AddChild(cc);

        var panel = new PanelContainer();
        var sb = new StyleBoxFlat();
        sb.BgColor = new Color(0.10f, 0.13f, 0.16f, 0.96f);
        sb.BorderColor = new Color(0.45f, 0.78f, 0.62f, 0.95f);
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(14);
        sb.SetContentMarginAll(22);
        panel.AddThemeStyleboxOverride("panel", sb);
        panel.MouseFilter = Control.MouseFilterEnum.Ignore;
        cc.AddChild(panel);

        var vb = new VBoxContainer();
        vb.Alignment = BoxContainer.AlignmentMode.Center;
        vb.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vb);

        _title = new Label { Text = "等待成员准备", HorizontalAlignment = HorizontalAlignment.Center };
        _title.AddThemeFontSizeOverride("font_size", 26);
        _title.AddThemeColorOverride("font_color", new Color(0.75f, 1f, 0.86f));
        vb.AddChild(_title);

        _detail = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        _detail.AddThemeFontSizeOverride("font_size", 15);
        _detail.AddThemeColorOverride("font_color", new Color(0.85f, 0.9f, 0.95f));
        vb.AddChild(_detail);

        root.AddChild(_layer);
        _layer.Visible = false;
    }

    
    public static string Describe()
    {
        if (NetSession.State == NetState.Offline || !NetSession.Started) return "";
        if (AllReady) return "全员已准备";
        return "准备进度 " + ReadyCount + "/" + TotalCount + (Waiting ? "（等待中）" : "");
    }
}
