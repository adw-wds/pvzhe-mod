using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

        
        
        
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

        
        public static bool PvpRemoveAllMowers(out string err)
        {
            err = "";
            try
            {
                var t = FindType("CommandManager");
                if (t == null) { err = "找不到 CommandManager"; return false; }
                object inst = null;
                var p = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (p != null) inst = p.GetValue(null);
                if (inst == null)
                {
                    var f = t.GetField("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    if (f != null) inst = f.GetValue(null);
                }
                if (inst == null) { err = "CommandManager.Instance 为空"; return false; }
                var m = t.GetMethod("RemoveAllMowers", Type.EmptyTypes);
                if (m == null) { err = "找不到 RemoveAllMowers"; return false; }
                m.Invoke(inst, null);
                return true;
            }
            catch (Exception ex) { err = ex.GetType().Name + " " + ex.Message; return false; }
        }

        
        public static object NetGetFeature(string name)
        {
            try
            {
                var ctrl = NetBattleControlNode();
                if (ctrl == null) return null;

                
                var fd = FindFieldInfo(ctrl, "featureDictionary");
                var v = fd != null ? fd.GetValue(ctrl) : null;
                if (v is System.Collections.IDictionary dict)
                {
                    foreach (System.Collections.DictionaryEntry e in dict)
                    {
                        object val = e.Value;
                        if (val == null) continue;
                        string k = e.Key as string ?? (e.Key != null ? e.Key.ToString() : "");
                        if (k.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return val;
                        if (val.GetType().Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return val;
                    }
                }

                
                
                
                var ms = ctrl.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < ms.Length; i++)
                {
                    string nm = ms[i].Name;
                    if (nm != "GetFeature" && !nm.EndsWith(".GetFeature", StringComparison.Ordinal)) continue;
                    var ps = ms[i].GetParameters();
                    if (ps.Length != 1) continue;
                    object arg = ps[0].ParameterType == typeof(string) ? (object)name : new Godot.StringName(name);
                    try { var r = ms[i].Invoke(ctrl, new object[] { arg }); if (r != null) return r; } catch { }
                }
            }
            catch { }
            return null;
        }

        
        
        
        
        
        
        
        
        
        
        
        public static bool PvpAddWarningColumn(int column, out string err)
        {
            err = "";
            try
            {
                object warn = NetGetFeature("WarningLine");
                if (warn == null) { err = "拿不到 WarningLine feature"; return false; }
                var m = warn.GetType().GetMethod("AddWarningColumn", new Type[] { typeof(int) });
                if (m == null) { err = "找不到 AddWarningColumn"; return false; }
                m.Invoke(warn, new object[] { column });
                PvpWriteField(warn, "_triggered", true);
                _pvpWarnFeature = warn;
                return true;
            }
            catch (Exception ex) { err = ex.GetType().Name + " " + ex.Message; return false; }
        }

        static object _pvpWarnFeature;
        
        public static void PvpKeepWarningLineInert()
        {
            try { if (_pvpWarnFeature != null) PvpWriteField(_pvpWarnFeature, "_triggered", true); }
            catch { }
        }

        
        
        
        
        
        
        
        
        
        
        
        
        
        public static bool ShouldForceIzMMode()
        {
            try
            {
                if (NetPvp.Active && NetSession.MyFaction == NetFaction.Zombie)
                {
                    if (!_izmForcedLogged)
                    {
                        _izmForcedLogged = true;
                        Bootstrap.Log("对战：已让僵尸方处于 IZM 模式（卡槽会走 CategoryChoose(\"Zombie\")）");
                        Bootstrap.FlushLog();
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }
        static bool _izmForcedLogged;

        
        public static Type NetFindType(string name) { return FindType(name); }

        
        
        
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

        
        
        
        
        
        
        public static Vector2 NetGridToWorld(Vector2I grid)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return new Vector2(-1e7f, -1e7f);
                if (_getMapCellPlantPos == null)
                    _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                if (_getMapCellPlantPos == null) return new Vector2(-1e7f, -1e7f);
                if (_getMapCellPlantPos.Invoke(null, new object[] { grid }) is Vector2 v) return v;
            }
            catch { }
            return new Vector2(-1e7f, -1e7f);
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
                _cacheTimer = 0; _cacheDirty = false;
                _cachePlants.Clear(); _cacheZombies.Clear();
                WalkRoleCache(root);
            }
            catch { }
        }

        
        static double NetToDouble(object v)
        {
            if (v is double d) return d;
            if (v is float f) return f;
            if (v is int i) return i;
            if (v is long l) return l;
            if (v is uint u) return u;
            if (v is short s) return s;
            if (v is byte b) return b;
            return -1;
        }

        static MethodInfo _netGetSun, _netSetSun;

        
        public static long NetGetSun()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                if (_netGetSun == null) _netGetSun = tdm.GetType().GetMethod("GetSun", Type.EmptyTypes);
                if (_netGetSun == null) return -1;
                return System.Convert.ToInt64(_netGetSun.Invoke(tdm, null));
            }
            catch { return -1; }
        }

        
        public static bool NetSetSun(long v)
        {
            try
            {
                if (v < 0) v = 0;
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                if (_netSetSun == null) _netSetSun = tdm.GetType().GetMethod("SetSun", new Type[] { typeof(long) });
                if (_netSetSun == null) return false;
                _netSetSun.Invoke(tdm, new object[] { v });
                return true;
            }
            catch { return false; }
        }

        
        public static bool NetInBattle()
        {
            try
            {
                var tdm = GetTdmInstance();
                return tdm != null && GetBattleControl(tdm) != null;
            }
            catch { return false; }
        }

        
        public static int NetGetWave()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                var control = GetBattleControl(tdm);
                if (control == null) return -1;
                var wave = FindWaveFeatureInstance(control);
                if (wave == null) return -1;
                var v = FindFieldVal(wave, "currentWave");
                if (v == null) return -1;
                return System.Convert.ToInt32(v);
            }
            catch { return -1; }
        }

        
        public static int NetGetZombieCount()
        {
            try { return _cacheZombies != null ? _cacheZombies.Count : -1; }
            catch { return -1; }
        }

    }
}
