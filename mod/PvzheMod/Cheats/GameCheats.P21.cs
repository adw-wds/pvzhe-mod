using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static readonly System.Collections.Generic.List<Node2D> _cachePlants = new();
        static readonly System.Collections.Generic.List<Node2D> _cacheZombies = new();

        
        public static System.Collections.Generic.List<Node2D> GetPlantCache() { return _cachePlants; }

        
        public static System.Collections.Generic.List<Node2D> GetZombieCache() { return _cacheZombies; }

        
        public static void ForceRefreshRoleCache()
        {
            try
            {
                var tree = Godot.Engine.GetMainLoop() as SceneTree;
                var root = tree != null ? tree.Root : null;
                if (root == null) return;
                _cacheDirty = true;
                RefreshRoleCache(root);
            }
            catch { }
        }
        static int _cacheTimer;
        static bool _cacheDirty = true;
        static bool _cacheDiagLogged, _bjFollowLogged, _orbitDiagLogged;

        
        
        
        private static int _fullRangeTimer;
        private static int _crystalTimer;
        private static int _spawnMultTimer;
        static readonly System.Collections.Generic.Dictionary<Type, System.Collections.Generic.List<System.Reflection.PropertyInfo>> _rangeProps = new();

        
        static void ApplyPlantFullRange()
        {
            try
            {
                foreach (var n2 in _cachePlants)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    var t = n2.GetType();
                    if (!_rangeProps.TryGetValue(t, out var props))
                    {
                        props = new System.Collections.Generic.List<System.Reflection.PropertyInfo>();
                        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                        {
                            if (p.GetMethod == null || p.SetMethod == null) continue;
                            if (!p.Name.Contains("Range") && !p.Name.Contains("range")) continue;
                            if (p.PropertyType == typeof(float) || p.PropertyType == typeof(double) || p.PropertyType == typeof(int))
                                props.Add(p);
                        }
                        _rangeProps[t] = props;
                    }
                    foreach (var p in props)
                    {
                        try
                        {
                            if (p.PropertyType == typeof(float)) p.SetValue(n2, 9999f);
                            else if (p.PropertyType == typeof(double)) p.SetValue(n2, 9999.0);
                            else if (p.PropertyType == typeof(int)) p.SetValue(n2, 9999);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        
        
        public static int SpawnAllField(string type)
        {
            int done = 0;
            try
            {
                System.Collections.Generic.List<string> ids = null;
                if (type == "plant") ids = GetPacketIds(true);
                else if (type == "zombie") ids = GetPacketIds(false);
                else if (type == "grave")
                {
                    ids = new System.Collections.Generic.List<string>();
                    var all = GetPacketIds(true);
                    for (int i = 0; i < all.Count; i++)
                        if (all[i] != null && all[i].IndexOf("Grave", StringComparison.OrdinalIgnoreCase) >= 0) ids.Add(all[i]);
                    if (ids.Count == 0) { Bootstrap.Log("刷墓碑: 未找到墓碑 id，改用僵尸"); ids = GetPacketIds(false); }
                }
                else { ids = GetPacketIds(true); }   
                if (ids == null || ids.Count == 0) { Bootstrap.Log("刷全场" + type + ": 无可用 id"); return 0; }
                for (int x = 1; x <= 8; x++)
                {
                    for (int y = 1; y <= 5; y++)
                    {
                        string id = ids[_bulletRand.Next(ids.Count)];
                        var grid = new Vector2I(x, y);
                        bool ok = (type == "prop") ? SpawnPacketToScene(id, grid) : SpawnCharacter(id, grid);
                        if (ok) done++;
                    }
                }
                Bootstrap.Log("刷全场" + type + ": " + done + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("刷全场" + type + " 异常: " + ex.Message); }
            return done;
        }

        
        
        public static int SpawnAllFieldWith(string id, bool isZombie, bool charm = false)
            => SpawnRegion(id, isZombie, charm, 1, 1, SpawnScope.Field);

        
        
        
        
        
        
        
        
        
        
        
        
        
        
        

        static void RefreshRoleCache(Node root)
        {
            if (!_cacheDirty && ++_cacheTimer < 60) return;
            _cacheTimer = 0; _cacheDirty = false;
            _cachePlants.Clear(); _cacheZombies.Clear();
            try
            {
                var tree = root != null ? root.GetTree() : null;
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                WalkRoleCache(start);
            }
            catch { }
            
            
            
            try { ApplyDrops(); } catch { }
            if (!_cacheDiagLogged) { _cacheDiagLogged = true; Bootstrap.Log("角色缓存: 植物=" + _cachePlants.Count + " 僵尸=" + _cacheZombies.Count); }
        }

        
        
        
        
        
        
        
        
        static readonly System.Collections.Generic.Dictionary<ulong, Vector2> _dropSeenZombie = new();
        static readonly System.Collections.Generic.Dictionary<ulong, Vector2> _dropSeenPlant = new();
        static int _dropLogged;

        static void ApplyDrops()
        {
            DiffDrops(_cacheZombies, _dropSeenZombie, ModSettings.ZombieDropCard,
                      ModSettings.ZombieDropId, ModSettings.ZombieDropCount, "僵尸");
            DiffDrops(_cachePlants, _dropSeenPlant, ModSettings.PlantDropCard,
                      ModSettings.PlantDropId, ModSettings.PlantDropCount, "植物");
        }

        static void DiffDrops(System.Collections.Generic.List<Node2D> alive,
                              System.Collections.Generic.Dictionary<ulong, Vector2> seen,
                              bool on, string cfgId, int count, string what)
        {
            try
            {
                var now = new System.Collections.Generic.Dictionary<ulong, Vector2>();
                for (int i = 0; i < alive.Count; i++)
                {
                    var n = alive[i];
                    if (n == null || !GodotObject.IsInstanceValid(n)) continue;
                    try { now[n.GetInstanceId()] = n.GlobalPosition; } catch { }
                }

                
                
                if (on && count > 0)
                {
                    foreach (var kv in seen)
                    {
                        if (now.ContainsKey(kv.Key)) continue;   
                        DropCardsAt(kv.Value, cfgId, count, what);
                    }
                }
                seen.Clear();
                foreach (var kv in now) seen[kv.Key] = kv.Value;
            }
            catch (System.Exception ex) { Bootstrap.Log("掉落差分异常(" + what + "): " + ex.Message); }
        }

        
        static void DropCardsAt(Vector2 world, string cfgId, int count, string what)
        {
            try
            {
                var grid = WorldToNearGrid(world);
                if (grid.X < 1 || grid.Y < 1) return;
                int done = 0;
                for (int i = 0; i < count; i++)
                {
                    string id = string.IsNullOrWhiteSpace(cfgId) ? RandomPacketId() : cfgId;
                    if (string.IsNullOrEmpty(id)) continue;
                    if (SpawnPacketToScene(id, grid, false)) done++;
                }
                if (_dropLogged < 20)
                {
                    _dropLogged++;
                    Bootstrap.Log("掉落(" + what + "): 位置=" + grid + " 要=" + count + " 实=" + done
                                  + " 卡=" + (string.IsNullOrWhiteSpace(cfgId) ? "随机" : cfgId));
                }
            }
            catch { }
        }

        
        
        
        
        static Vector2I WorldToNearGrid(Vector2 world)
        {
            try
            {
                int cols = GetMapColCount(), rows = GetMapRowCount();
                int bx = 1, by = 1;
                float bd = float.MaxValue;
                bool found = false;
                for (int x = 1; x <= cols; x++)
                    for (int y = 1; y <= rows; y++)
                    {
                        var w = NetGridToWorld(new Vector2I(x, y));
                        if (w.X < -1e6f) continue;          
                        float d = (w - world).LengthSquared();
                        if (d < bd) { bd = d; bx = x; by = y; found = true; }
                    }
                return found ? new Vector2I(bx, by) : new Vector2I(0, 0);
            }
            catch { return new Vector2I(0, 0); }
        }

        
        static string RandomPacketId()
        {
            try
            {
                
                var ids = GetPacketIds(true);
                if (ids == null || ids.Count == 0) return null;
                return ids[GD.RandRange(0, ids.Count - 1)];
            }
            catch { return null; }
        }

        static void WalkRoleCache(Node node)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    try
                    {
                        if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                        {
                            var camp = ESP.GetCamp(n2);
                            if (camp == "Plant") _cachePlants.Add(n2);
                            else if (camp == "Zombie") _cacheZombies.Add(n2);
                        }
                    }
                    catch { }
                    WalkRoleCache(child);
                }
            }
            catch { }
        }

        static void ApplyCombatMods(Node root)
        {
            try
            {
                
                if (!ModSettings.ZombieNoMove && _zombieLockPos.Count > 0)
                    _zombieLockPos.Clear();
                
                _seenZombiesThisPass.Clear();
                foreach (var n2 in _cacheZombies)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    _seenZombiesThisPass.Add(n2.GetInstanceId());
                    
                    
                    if (ModSettings.ZombieHP != 1.0f || ModSettings.ZombieInvincible) ApplyHP(n2, ModSettings.ZombieHP, ModSettings.ZombieInvincible);
                    if (ModSettings.ZombieNoMove) ApplyZombieNoMovePos(n2);
                }
                foreach (var n2 in _cachePlants)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    
                    ApplyAttackSpeed(n2, ModSettings.PlantAttackSpeed);
                    if (ModSettings.PlantHP != 1.0f || ModSettings.PlantInvincible) ApplyHP(n2, ModSettings.PlantHP, ModSettings.PlantInvincible);
                    if (ModSettings.ChomperFastSwallow) ApplyChomperFastSwallow(n2);   
                }
                
                if (_zombieLockPos.Count > _seenZombiesThisPass.Count)
                {
                    foreach (var id in new System.Collections.Generic.List<ulong>(_zombieLockPos.Keys))
                        if (!_seenZombiesThisPass.Contains(id)) _zombieLockPos.Remove(id);
                }
            }
            catch { }
        }

        static readonly System.Collections.Generic.HashSet<ulong> _seenZombiesThisPass = new();

        
        
        
        static System.Collections.Generic.Dictionary<ulong, Vector2> _zombieLockPos = new();
        static void ApplyZombieNoMovePos(Node2D z)
        {
            try
            {
                ulong id = z.GetInstanceId();
                Vector2 cur = z.GlobalPosition;
                if (!_zombieLockPos.TryGetValue(id, out Vector2 lockPos))
                {
                    _zombieLockPos[id] = cur;
                    return;
                }
                if (cur != lockPos)
                {
                    z.GlobalPosition = lockPos;
                    try
                    {
                        var setM = z.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                        if (setM != null) setM.Invoke(z, new object[] { lockPos });
                    }
                    catch { }
                }
            }
            catch { }
        }

    }
}
