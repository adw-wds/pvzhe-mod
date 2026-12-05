using System;
using Godot;

namespace PvzheMod
{
    
    
    
    
    
    
    
    
    
    public static class FrameDriver
    {
        private static bool _hooked;
        private static Node _root;
        private static int _procHeartbeat;
        private static bool _sceneLoading;
        private static int _loadingTimer;
        private static bool _loadingDiagLogged;
        private static bool _battleScene;
        private static int _battleTimer;
        private static int _ensureCounter;
        private static bool _frameErrorLogged;
        
        
        private static bool _timeScaleDirty;

        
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
                    if (tree != null) tree.ProcessFrame += Tick;
                }
                Tick();
            }
            catch (Exception ex)
            {
                
                if (!_frameErrorLogged)
                {
                    _frameErrorLogged = true;
                    Bootstrap.Log("FrameDriver.OnFrame 异常(首次): " + ex.GetType().Name + ": " + ex.Message);
                    Bootstrap.Log("  " + (ex.StackTrace != null ? ex.StackTrace.Replace("\n", "\n  ") : ""));
                    if (ex.InnerException != null)
                        Bootstrap.Log("  Inner: " + ex.InnerException.GetType().Name + ": " + ex.InnerException.Message);
                }
            }
        }

        
        static void Tick()
        {
            try
            {
                var root = _root;
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                
                if (++_procHeartbeat >= 1800) { _procHeartbeat = 0; Bootstrap.Log("FrameDriver 心跳: 主循环运行中"); Bootstrap.FlushLog(); }

                
                
                ChangeLog.Tick();

                bool loading = CheckSceneLoading(root);
                
                GameCheats.PerfTick(root, loading);

                
                GameCheats.OnFrame(root);
                
                if (loading)
                {
                    
                    return;
                }

                
                if (++_battleTimer >= 30) { _battleTimer = 0; _battleScene = IsBattleScene(root); }

                
                
                ESP.OnFrame(root);
                
                
                
                
                
                if (!ModSettings.PerfMode)
                {
                    FunMessages.OnFrame(root);   
                    BackgroundFX.OnFrame(root);  
                }

                
                ApplyGameSpeed();

                
                Tas.Tick(root);

                
                
                
                if (_battleScene) return;

                
                GlobalColor.Tick(root);
            }
            catch (Exception ex)
            {
                Bootstrap.Log("FrameDriver 异常: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        
        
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
                             csName.IndexOf("Scene", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             csName.IndexOf("TowerDefense", StringComparison.OrdinalIgnoreCase) >= 0)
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

        
        
        
        static bool IsBattleScene(Node root)
        {
            try
            {
                var tree = root.GetTree();
                var cs = tree != null ? tree.CurrentScene : null;
                if (cs != null)
                {
                    var n = cs.GetType().Name;
                    return n.StartsWith("TowerDefense", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { }
            return false;
        }

        
        
        
        
        
        
        
        
        
        
        
        
        static void ApplyGameSpeed()
        {
            if (ModSettings.GameSpeed != 1.0f)
            {
                _timeScaleDirty = true;
                Engine.TimeScale = ModSettings.GameSpeed;
                return;
            }
            if (_timeScaleDirty)
            {
                _timeScaleDirty = false;
                Engine.TimeScale = 1.0f;   
            }
        }
    }
}
