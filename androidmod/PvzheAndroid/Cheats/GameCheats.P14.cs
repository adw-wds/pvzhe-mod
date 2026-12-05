using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

        
        static readonly System.Collections.Generic.List<Node2D> _plantCache = new System.Collections.Generic.List<Node2D>();
        public static System.Collections.Generic.List<Node2D> GetPlantCache() { return _plantCache; }

        
        
        
        public static string NetGetNodePacketId(Node2D n)
        {
            try
            {
                if (n == null) return null;
                
                
                string tname = n.GetType().Name;
                if (tname.IndexOf("Mower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tname.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0) return null;
                object cfg = FindPropOrFieldVal(n, "config");
                if (cfg == null) cfg = FindPropOrFieldVal(n, "characterConfig");
                if (cfg == null) cfg = FindPropOrFieldVal(n, "packetConfig");
                if (cfg == null) return null;
                string[] names = { "saveKey", "packetSaveKey", "id", "packetId", "characterId", "name" };
                for (int i = 0; i < names.Length; i++)
                {
                    var v = FindPropOrFieldVal(cfg, names[i]) as string;
                    if (string.IsNullOrEmpty(v)) continue;
                    if (GetConfig(v) != null) return v;
                }
            }
            catch { }
            return null;
        }

        
        
        
        
        public static bool NetIsGridOnLawn(Vector2I g)
        {
            return g.X >= 1 && g.X <= 40 && g.Y >= 1 && g.Y <= 8;
        }

        static MethodInfo _netMapGridPos;

        
        
        
        
        public static Vector2I NetWorldToGrid(Vector2 world)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    if (_netMapGridPos == null)
                        _netMapGridPos = tdm.GetType().GetMethod("GetMapGridPos", new Type[] { typeof(Vector2) });
                    if (_netMapGridPos != null && _netMapGridPos.Invoke(tdm, new object[] { world }) is Vector2I g
                        && NetIsGridOnLawn(g))
                        return g;
                }
            }
            catch { }
            try
            {
                var g2 = new Vector2I(1 + (int)(world.X / 80.0), 1 + (int)(world.Y / 100.0));
                if (NetIsGridOnLawn(g2)) return g2;
            }
            catch { }
            return new Vector2I(-1, -1);
        }

        
        
        
        public static Vector2I NetGetNodeGridPos(Node2D n)
        {
            try
            {
                if (n == null) return new Vector2I(-1, -1);
                var v = FindPropOrFieldVal(n, "gridPos");
                if (v is Vector2I gi && NetIsGridOnLawn(gi)) return gi;
                var w = NetGetNodeWorldPos(n);
                if (w.X > -1e6f) return NetWorldToGrid(w);
            }
            catch { }
            return new Vector2I(-1, -1);
        }

        
        public static Vector2 NetGetNodeWorldPos(Node2D n)
        {
            try { if (n != null && GodotObject.IsInstanceValid(n)) return n.GlobalPosition; } catch { }
            return new Vector2(-1e7f, -1e7f);
        }

        
        
        
        
        
        
        public static void NetPlaceEntity(Node2D n, float wx, float wy, int gx, int gy)
        {
            try
            {
                if (n == null || !GodotObject.IsInstanceValid(n)) return;
                if (gx < 1 || gy < 1 || gx > 40 || gy > 8) return;   
                if (wx > -1e5f && wx < 1e5f && wy > -1e5f && wy < 1e5f)
                    n.GlobalPosition = new Vector2(wx, wy);
            }
            catch { }
        }

        
        
        
        public static bool NetSpawnEntity(string packetId, Vector2I gridPos, bool charm)
        {
            try
            {
                if (string.IsNullOrEmpty(packetId)) return false;
                if (gridPos.X < 1) gridPos.X = 1;
                if (gridPos.Y < 1) gridPos.Y = 1;
                if (gridPos.Y > 8) gridPos.Y = 8;
                return SpawnCharacter(packetId, gridPos, charm);
            }
            catch { return false; }
        }

        
        public static void NetFreeEntity(Node2D n)
        {
            try { if (n != null && GodotObject.IsInstanceValid(n)) n.QueueFree(); } catch { }
        }

        
        
        public static void NetRefreshRoleCache()
        {
            try
            {
                var tree = Engine.GetMainLoop() as SceneTree;
                var root = tree != null ? tree.Root : null;
                if (root == null) return;
                _plantCache.Clear(); _zombieCache.Clear();
                CollectPlants(root, _plantCache);
                CollectZombies(root, _zombieCache);
            }
            catch { }
        }

    }
}
