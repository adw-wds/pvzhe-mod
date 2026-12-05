using System;
using System.Collections.Generic;
using Godot;

namespace PvzheMod
{
    
    
    
    
    public static class GlobalColor
    {
        private static float _t;
        private static float _tq;               
        private static int _refresh;
        private static int _ensureCounter;
        private static int _btnTimer;
        private static int _diagTimer;
        private static bool _logged;
        
        
        private static bool _timeScaleDirty;
        private static Node _collectedScene;
        
        private static readonly List<Control> _labels = new List<Control>();   
        private static readonly List<Control> _buttons = new List<Control>();  

        private static bool _hooked;
        private static Node _root;
        private static ulong _lastFrame = ulong.MaxValue;
        
        
        private static bool _sceneLoading;
        private static int _loadingTimer;
        private static bool _loadingDiagLogged;

        
        
        static bool CheckSceneLoading(Node root)
        {
            int every = _sceneLoading ? 120 : 30;
            if (++_loadingTimer < every) return _sceneLoading;
            _loadingTimer = 0;
            bool prev = _sceneLoading;
            string csName = "";
            
            try
            {
                var tree = root != null ? root.GetTree() : null;
                var cs = tree != null ? tree.CurrentScene : null;
                if (cs != null && GodotObject.IsInstanceValid(cs))
                {
                    csName = cs.GetType().Name;
                    if (csName.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0)
                        _sceneLoading = true;
                    else if (csName.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             csName.IndexOf("Game", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             csName.IndexOf("Level", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             csName.IndexOf("Scene", StringComparison.OrdinalIgnoreCase) >= 0)
                        _sceneLoading = false;
                    else
                    {
                        
                        int budget = 1500;
                        _sceneLoading = FindLoadingNode(root, ref budget);
                    }
                }
                else
                {
                    int budget = 1500;
                    _sceneLoading = FindLoadingNode(root, ref budget);
                }
            }
            catch
            {
                int budget = 1500;
                _sceneLoading = FindLoadingNode(root, ref budget);
            }
            if (_sceneLoading != prev || !_loadingDiagLogged)
            {
                _loadingDiagLogged = true;
                Bootstrap.Log("加载检测: loading=" + _sceneLoading + " currentScene=" + (csName.Length > 0 ? csName : "(null)"));
            }
            return _sceneLoading;
        }

        static bool FindLoadingNode(Node node, ref int budget)
        {
            if (budget <= 0 || node == null || !GodotObject.IsInstanceValid(node)) return false;
            budget--;
            try
            {
                
                if (node.GetType().Name.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                foreach (var c in node.GetChildren())
                    if (FindLoadingNode(c, ref budget)) return true;
            }
            catch { }
            return false;
        }

        
        public static void OnFrame(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                _root = root;
                if (!_hooked)
                {
                    _hooked = true;
                    var tree = root.GetTree();
                    if (tree != null) tree.ProcessFrame += OnProcessFrame;
                    
                    try { DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Enabled); } catch { }
                }
                OnProcessFrame();
            }
            catch (Exception ex) { Bootstrap.Log("OnFrame 异常: " + ex.GetType().Name + ": " + ex.Message); }
        }

        
        static void OnProcessFrame()
        {
            try
            {
                var root = _root;
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                ulong pf = Engine.GetProcessFrames();
                if (pf == _lastFrame) return;
                _lastFrame = pf;
                
                
                try { RemoteServer.EnsurePump(root); RemoteServer.Start(); RemoteServer.Poll(); } catch { }
                
                try { RemoteInstaller.Tick(); } catch { }
                bool loading = CheckSceneLoading(root);
                if (loading)
                {
                    
                    
                }
                else
                {
                    
                    GameCheats.OnFrame(root);    
                    ESP.OnFrame(root);           
                    FunMessages.OnFrame(root);   
                    BackgroundFX.OnFrame(root);  
                }
                
                
                
                
                
                
                
                
                
                if (ModSettings.GameSpeed != 1.0f)
                {
                    _timeScaleDirty = true;
                    Engine.TimeScale = ModSettings.GameSpeed;
                }
                else if (_timeScaleDirty)
                {
                    _timeScaleDirty = false;
                    Engine.TimeScale = 1.0f;
                }
                _t += 0.02f * ModSettings.Speed;            
                _tq = (float)Math.Round(_t * 5f) / 5f;   
                if (!ModSettings.Enabled) return;
                if (!_logged) { _logged = true; Bootstrap.Log("OnFrame 运行中"); }

                
                
                
                var tree = root.GetTree();
                
                Node target = tree != null && tree.Root != null ? tree.Root : root;

                
                
                
                if (!loading && (_collectedScene != target || ++_refresh >= 60))
                {
                    _refresh = 0;
                    _collectedScene = target;
                    _labels.Clear();
                    _buttons.Clear();
                    CollectControls(target);
                }

                
                int colorInterval = ModSettings.PerfMode ? 30 : (ModSettings.NoFlicker ? 12 : 6);
                if ((_labels.Count > 0 || _buttons.Count > 0) && ++_btnTimer >= colorInterval)
                {
                    _btnTimer = 0;
                    Color bcolor = Colors.White;
                    if (ModSettings.TextColorMode == 1) bcolor = Colors.White;
                    else if (ModSettings.TextColorMode == 2) bcolor = Colors.Black;
                    else
                    {
                        float h = (_tq % 1f + 1f) % 1f;
                        switch (ModSettings.Style)
                        {
                            case 0: break;                          
                            case 1: h = 0.03f + h * 0.05f; break;   
                            case 2: h = 0.58f + h * 0.10f; break;   
                            case 3: h = h * 2.0f; break;            
                            case 4: h = 0.90f + h * 0.04f; break;   
                            case 5: h = 0.42f + h * 0.05f; break;   
                            case 6: bcolor = new Color(0.92f, 0.92f, 0.92f, 1f); h = -1f; break;  
                            case 7: h = h * 0.10f; break;           
                            case 8: h = 0.33f + h * 0.06f; break;   
                            case 9: h = 0.90f + h * 0.08f; break;   
                            case 10: h = 0.75f + h * 0.07f; break;  
                            case 11: h = 0.52f + h * 0.06f; break;  
                            case 12: h = 0.05f + h * 0.12f; break;  
                            case 13: h = 0.35f + h * 0.12f; break;  
                            case 14: h = 0.20f + h * 0.05f; break;  
                            case 15: h = 0.13f + h * 0.05f; break;  
                        }
                        if (h >= 0f) { var bc = HsvToRgb(h, 0.6f, 1f); bcolor = new Color(bc.r, bc.g, bc.b, 1f); }
                    }
                    for (int i = 0; i < _labels.Count; i++)
                    {
                        var c = _labels[i];
                        if (!GodotObject.IsInstanceValid(c)) continue;
                        c.AddThemeColorOverride("font_color", bcolor);
                        if (!c.HasMeta("pzmInit"))
                        {
                            c.SetMeta("pzmInit", true);
                            c.AddThemeConstantOverride("outline_size", 0);
                            c.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0f));
                        }
                    }
                    for (int i = 0; i < _buttons.Count; i++)
                    {
                        var c = _buttons[i];
                        if (!GodotObject.IsInstanceValid(c)) continue;
                        c.AddThemeColorOverride("font_color", bcolor);
                        if (c is Button)
                        {
                            c.AddThemeColorOverride("font_hover_color", bcolor);
                            c.AddThemeColorOverride("font_pressed_color", bcolor);
                        }
                        if (!c.HasMeta("pzmInit"))
                        {
                            c.SetMeta("pzmInit", true);
                            c.AddThemeConstantOverride("outline_size", 0);
                            c.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0f));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Bootstrap.Log("全局彩色异常: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        static (float r, float g, float b) HsvToRgb(float h, float s, float v)
        {
            int i = (int)(h * 6f);
            float f = h * 6f - i;
            float p = v * (1f - s);
            float q = v * (1f - f * s);
            float t = v * (1f - (1f - f) * s);
            switch (i % 6)
            {
                case 0: return (v, t, p);
                case 1: return (q, v, p);
                case 2: return (p, v, t);
                case 3: return (p, q, v);
                case 4: return (t, p, v);
                default: return (v, p, q);
            }
        }

        
        
        static void CollectControls(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Label || child is RichTextLabel)
                        _labels.Add((Control)child);
                    else if (child is Button || child is ItemList || child is Tree)
                        _buttons.Add((Control)child);
                }
                catch { }
                CollectControls(child);
            }
        }
    }
}
