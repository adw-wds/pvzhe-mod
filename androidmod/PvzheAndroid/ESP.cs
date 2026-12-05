using System.Collections.Generic;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    
    
    
    
    public static class ESP
    {
        private static CanvasLayer _layer;
        private static int _frame;
        private static int _logTimer;
        private static int _zombieCount;
        private static int _plantCount;
        private static int _node2dCount;
        private static int _charCount;
        private static readonly List<string> _typeNames = new List<string>();
        private static readonly List<Node> _drawn = new List<Node>();
        private static Label _hud;

        public static void OnFrame(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;

                bool needESP = ModSettings.ESPEnabled;
                bool needScale = ModSettings.ZombieScale != 1.0f || ModSettings.PlantScale != 1.0f;
                if (!needESP && !needScale)
                {
                    
                    if (_drawn.Count > 0)
                    {
                        foreach (var d in _drawn) if (GodotObject.IsInstanceValid(d)) d.QueueFree();
                        _drawn.Clear();
                    }
                    
                    if (++_frame % 3 != 0) return;
                    if (++_logTimer >= 100)
                    {
                        _logTimer = 0;
                        
                        _zombieCount = 0; _plantCount = 0; _node2dCount = 0; _charCount = 0;
                        Walk(tree.Root, false, false);
                    }
                    return;
                }

                if (needESP && (_layer == null || !GodotObject.IsInstanceValid(_layer)))
                {
                    _layer = new CanvasLayer();
                    _layer.Name = "PvzESP";
                    _layer.Layer = 100;
                    _layer.ProcessMode = Godot.Node.ProcessModeEnum.Always;
                    tree.Root.AddChild(_layer);
                    
                    _hud = new Label();
                    _hud.Name = "PvzESPHud";
                    _hud.Position = new Vector2(20, 16);
                    _hud.AddThemeFontSizeOverride("font_size", 20);
                    _hud.ZIndex = 300;
                    _layer.AddChild(_hud);
                }

                
                if (needESP && ModSettings.VaseESP) HookVaseFrame(root);

                if (++_frame % 3 != 0)
                {
                    
                    if (needScale) { _zombieCount = 0; _plantCount = 0; WalkScale(tree.Root); }
                    return;
                }

                if (needESP)
                {
                    foreach (var d in _drawn) if (GodotObject.IsInstanceValid(d)) d.QueueFree();
                    _drawn.Clear();
                }
                _zombieCount = 0;
                _plantCount = 0;
                _node2dCount = 0;
                _charCount = 0;
                if (needScale)
                    WalkScale(tree.Root);   
                if (needESP)
                    Walk(tree.Root, true, false);   
                if (_hud != null && GodotObject.IsInstanceValid(_hud))
                    _hud.Text = "僵尸: " + _zombieCount + "  植物: " + _plantCount;
                if (++_logTimer >= 100)
                {
                    _logTimer = 0;
                    Bootstrap.Log("ESP 扫描: Node2D=" + _node2dCount + " 角色=" + _charCount + " 僵尸=" + _zombieCount + " 植物=" + _plantCount + " 框=" + _drawn.Count);
                    if (_typeNames.Count > 0)
                    {
                        var sb = new System.Text.StringBuilder();
                        for (int i = 0; i < _typeNames.Count; i++) { if (i > 0) sb.Append(','); sb.Append(_typeNames[i]); }
                        Bootstrap.Log("节点类型: " + sb.ToString());
                        _typeNames.Clear();
                    }
                }
            }
            catch { }
        }

        
        static void WalkScale(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2)
                {
                    string camp = GetCamp(n2);
                    if (camp != null)
                    {
                        bool zombie = camp == "Zombie";
                        if (zombie) _zombieCount++; else _plantCount++;
                        float s = zombie ? ModSettings.ZombieScale : ModSettings.PlantScale;
                        n2.Scale = new Vector2(s, s);
                    }
                }
                WalkScale(child);
            }
        }

        static void Walk(Node node, bool needESP, bool needScale)
        {
            
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2)
                {
                    _node2dCount++;
                    var tn = n2.GetType().Name;
                    if (!tn.StartsWith("Godot") && !tn.StartsWith("TowerDefenseGroundItem") && _typeNames.Count < 10 && !_typeNames.Contains(tn))
                        _typeNames.Add(tn);
                    
                    if (needESP && ModSettings.VaseESP && tn.Contains("Vase"))
                        _vaseCount++;
                    string camp = GetCamp(n2);
                    if (camp != null)
                    {
                        _charCount++;
                        bool zombie = camp == "Zombie";
                        if (zombie) _zombieCount++; else _plantCount++;
                        if (needScale)
                        {
                            float s = zombie ? ModSettings.ZombieScale : ModSettings.PlantScale;
                            n2.Scale = new Vector2(s, s);
                        }
                        if (needESP && ((zombie && ModSettings.ESPZombie) || (!zombie && ModSettings.ESPPlant)))
                            DrawBox(n2, zombie);
                    }
                }
                Walk(child, needESP, needScale);
            }
        }

        
        
        static readonly System.Collections.Concurrent.ConcurrentDictionary<System.Type, System.Reflection.FieldInfo> _campFieldCache = new();
        public static string GetCamp(Node2D n)
        {
            try
            {
                var t = n.GetType();
                if (!_campFieldCache.TryGetValue(t, out var f))
                {
                    
                    var bt = t;
                    while (bt != null)
                    {
                        f = bt.GetField("_camp", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (f != null) break;
                        bt = bt.BaseType;
                    }
                    _campFieldCache[t] = f;
                }
                if (f == null) return null;
                var v = f.GetValue(n);
                if (v == null) return "";
                var s = v.ToString().ToLowerInvariant();
                if (s.Contains("zombie")) return "Zombie";
                if (s.Contains("plant")) return "Plant";
                return s;
            }
            catch { return null; }
        }

        
        
        static void RevealVase(Node2D n)
        {
            try
            {
                var t = n.GetType();
                
                var m = FindMethod(t, "SetFrontShellRevealed");
                if (m != null) { try { m.Invoke(n, new object[] { true }); } catch { } }
                
                var pf = FindField(t, "_packetShow");
                if (pf != null)
                {
                    var ps = pf.GetValue(n) as CanvasItem;
                    if (ps != null && GodotObject.IsInstanceValid(ps))
                    {
                        ps.Visible = true;
                        ps.Modulate = new Color(ps.Modulate.R, ps.Modulate.G, ps.Modulate.B, 1f);
                    }
                }
            }
            catch { }
        }

        static bool _vaseHooked;
        private static Node _hookRoot;
        private static int _vaseCount;

        
        
        static void HookVaseFrame(Node root)
        {
            try
            {
                if (_vaseHooked) return;
                _vaseHooked = true;
                _hookRoot = root;
                var tree = root.GetTree();
                if (tree != null) tree.PhysicsFrame += OnVaseFrame;
            }
            catch { }
        }

        static void OnVaseFrame()
        {
            try
            {
                var root = _hookRoot;
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                WalkReveal(tree.Root);
            }
            catch { }
        }

        static void WalkReveal(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    var tn = n2.GetType().Name;
                    if (tn.Contains("Vase")) RevealVase(n2);
                }
                WalkReveal(child);
            }
        }

        static System.Reflection.FieldInfo FindField(System.Type t, string name)
        {
            var bt = t;
            while (bt != null)
            {
                var f = bt.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null) return f;
                bt = bt.BaseType;
            }
            return null;
        }

        static System.Reflection.MethodInfo FindMethod(System.Type t, string name)
        {
            var bt = t;
            while (bt != null)
            {
                var m = bt.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (m != null) return m;
                bt = bt.BaseType;
            }
            return null;
        }

        
        static string ReadVaseContent(Node2D n)
        {
            try
            {
                var t = n.GetType();
                foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (f.FieldType.Name.Contains("PacketConfig"))
                    {
                        var cfg = f.GetValue(n);
                        if (cfg != null)
                        {
                            var sk = cfg.GetType().GetField("saveKey", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (sk != null)
                            {
                                var v = sk.GetValue(cfg);
                                if (v != null) return v.ToString();
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        static void DrawBox(Node2D n, bool zombie)
        {
            try
            {
                var pos = n.GlobalPosition;
                float w = zombie ? 46 : 42;
                float h = zombie ? 72 : 58;
                var color = zombie ? new Color(1f, 0.2f, 0.2f) : new Color(0.2f, 1f, 0.3f);

                
                var line = new Line2D();
                line.Points = new Vector2[]
                {
                    new Vector2(-w / 2, -h / 2), new Vector2(w / 2, -h / 2),
                    new Vector2(w / 2, h / 2), new Vector2(-w / 2, h / 2), new Vector2(-w / 2, -h / 2)
                };
                line.Width = 2f;
                line.DefaultColor = color;
                line.Position = pos;
                _layer.AddChild(line);
                _drawn.Add(line);

                
                if (_hud != null && GodotObject.IsInstanceValid(_hud))
                {
                    var link = new Line2D();
                    var hudPos = new Vector2(_hud.Position.X + 40, _hud.Position.Y + 14);
                    link.Points = new Vector2[] { hudPos, pos };
                    link.Width = 1f;
                    link.DefaultColor = new Color(color.R, color.G, color.B, 0.5f);
                    _layer.AddChild(link);
                    _drawn.Add(link);
                }
            }
            catch { }
        }

        static void Destroy()
        {
            foreach (var d in _drawn) if (GodotObject.IsInstanceValid(d)) d.QueueFree();
            _drawn.Clear();
            if (_hud != null && GodotObject.IsInstanceValid(_hud)) _hud.QueueFree();
            _hud = null;
            if (_layer != null && GodotObject.IsInstanceValid(_layer)) _layer.QueueFree();
            _layer = null;
        }
    }
}
