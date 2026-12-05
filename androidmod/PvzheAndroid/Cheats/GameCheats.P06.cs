using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        
        
        
        enum SceneKind { Unknown, Other, Menu, Loading, TowerDefense }
        static SceneKind _sceneKind = SceneKind.Unknown;
        static ulong _sceneKindMs;
        static Node _sceneKindNode;

        static SceneKind SceneKindOf(Node root)
        {
            Node cs = null;
            try
            {
                var tree = root != null ? root.GetTree() : null;
                cs = tree != null ? tree.CurrentScene : null;
            }
            catch { }

            if (cs == null || !GodotObject.IsInstanceValid(cs)) { _sceneKind = SceneKind.Unknown; return _sceneKind; }

            ulong now = Time.GetTicksMsec();
            
            if (ReferenceEquals(cs, _sceneKindNode) && now - _sceneKindMs < 250) return _sceneKind;

            _sceneKindNode = cs;
            _sceneKindMs = now;
            try
            {
                var n = cs.GetType().Name;
                if (n.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0) _sceneKind = SceneKind.Loading;
                else if (n.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0) _sceneKind = SceneKind.Menu;
                else if (n.IndexOf("TowerDefense", StringComparison.OrdinalIgnoreCase) >= 0) _sceneKind = SceneKind.TowerDefense;
                else _sceneKind = SceneKind.Other;
            }
            catch { _sceneKind = SceneKind.Other; }
            return _sceneKind;
        }

        static void LogBattleStart(Node root)
        {
            try
            {
                
                if (SceneKindOf(root) != SceneKind.TowerDefense) return;
                var tree = root != null ? root.GetTree() : null;
                var cs = tree != null ? tree.CurrentScene : null;
                if (cs == null || !GodotObject.IsInstanceValid(cs)) return;
                var n = cs.GetType().Name;
                if (n != _battleSceneName)
                {
                    _battleSceneName = n;
                    Bootstrap.Log("进战斗: " + n);
                    try { Bootstrap.FlushLog(); } catch { }
                }
            }
            catch { }
        }

        
        static bool IsSceneLoadingFast(Node root)
        {
            var k = SceneKindOf(root);
            return k == SceneKind.Loading;
        }

        static bool IsSceneLoadingLegacy(Node root)
        {
            try
            {
                var tree = root.GetTree();
                var cs = tree != null ? tree.CurrentScene : null;
                if (cs != null && GodotObject.IsInstanceValid(cs))
                {
                    var n = cs.GetType().Name;
                    if (n.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (n.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                    if (n.IndexOf("TowerDefense", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                }
            }
            catch { }
            return false;
        }

    }
}
