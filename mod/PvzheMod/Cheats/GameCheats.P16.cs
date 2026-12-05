using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static bool _netErrLogged;

        
        static int _netErrCount;

        
        
        
        
        
        
        static void LogNetOnce(string tag, Exception ex)
        {
            _netErrCount++;
            if (_netErrCount > 30) return;
            try
            {
                Bootstrap.Log(tag + ": 第 " + _netErrCount + " 次异常 " + ex.GetType().Name + " " + ex.Message);
                Bootstrap.Log(tag + ": 堆栈 " + (ex.StackTrace ?? "(无)"));
                if (ex.InnerException != null)
                    Bootstrap.Log(tag + ": 内部 " + ex.InnerException.GetType().Name + " " + ex.InnerException.Message);
            }
            catch { }
        }

        
        public static string NetGetNodeKind(Node2D n)
        {
            try { return n != null ? n.GetType().Name : ""; } catch { return ""; }
        }

        
        
        public static object PvpReadField(object obj, string name)
        {
            return FindPropOrFieldVal(obj, name);
        }

        
        
        
        public static int PacketCost(string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) return -1;
                var v = FindPropOrFieldVal(cfg, "overrideCost");
                if (v is int ci && ci >= 0) return ci;
                if (v is double cd && cd >= 0) return (int)cd;
                if (v is float cf && cf >= 0) return (int)cf;
                var cc = FindPropOrFieldVal(cfg, "characterConfig");
                if (cc != null)
                {
                    var cv = FindPropOrFieldVal(cc, "cost");
                    if (cv is int ci2) return ci2;
                    if (cv is double dd2) return (int)dd2;
                    if (cv is float ff2) return (int)ff2;
                }
                return -1;
            }
            catch { return -1; }
        }

        
        
        
        public static string ZombieShopJson()
        {
            var sb = new System.Text.StringBuilder("[");
            bool first = true;
            try
            {
                var ids = GetPacketIds(false);
                for (int i = 0; i < ids.Count; i++)
                {
                    string id = ids[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    if (NetPvp.IsBannedCard(id, true)) continue;
                    int cost = PacketCost(id);
                    if (cost < 0) cost = 0;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"id\":\"").Append(EscapeJson(id))
                      .Append("\",\"name\":\"").Append(EscapeJson(GetPacketDisplayNameZh(id)))
                      .Append("\",\"cost\":").Append(cost).Append('}');
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("僵尸商店枚举异常: " + ex.Message); }
            sb.Append(']');
            return sb.ToString();
        }

        
        public static string PacketBrief(string id)
        {
            return (GetPacketDisplayNameZh(id) ?? id) + "(" + PacketCost(id) + ")";
        }

        
        
        public static System.Collections.Generic.List<string> PvpZombieCardIds()
        {
            var outIds = new System.Collections.Generic.List<string>();
            try
            {
                var ids = GetPacketIds(false);
                for (int i = 0; i < ids.Count; i++)
                {
                    string id = ids[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    if (NetPvp.IsBannedCard(id, true)) continue;
                    outIds.Add(id);
                }
            }
            catch { }
            return outIds;
        }

        
        static System.Collections.Generic.HashSet<string> _pvpZombieIdSet;

        
        
        
        
        public static bool IsZombieCardId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            try
            {
                var set = _pvpZombieIdSet;
                if (set == null)
                {
                    set = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                    var ids = GetPacketIds(false);   
                    for (int i = 0; i < ids.Count; i++)
                    {
                        string s = ids[i];
                        if (string.IsNullOrEmpty(s)) continue;
                        set.Add(s);
                        set.Add(NetPvp.StripPrefix(s));
                    }
                    _pvpZombieIdSet = set;
                }
                if (set.Contains(id)) return true;
                if (set.Contains(NetPvp.StripPrefix(id))) return true;
                return false;
            }
            catch { }
            
            return id.StartsWith("Zombie", StringComparison.Ordinal);
        }

        
        public static int PvpCardCost(string id)
        {
            int c = PacketCost(id);
            return c < 0 ? 0 : c;
        }

        
        public static string PvpCardName(string id)
        {
            return GetPacketDisplayNameZh(id) ?? id;
        }

        
        
        
        public static string PvpCardIdInfo(string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) return "err:no-config(" + id + ")";
                string[] names = { "saveKey", "packetSaveKey", "id", "packetId", "characterId", "name", "key" };
                string s = "id=" + id;
                for (int i = 0; i < names.Length; i++)
                {
                    var v = FindPropOrFieldVal(cfg, names[i]) as string;
                    s += "|cfg." + names[i] + "=" + (string.IsNullOrEmpty(v) ? "(空)" : v);
                }
                s += "|banned=" + (NetPvp.IsBannedCard(id, false) ? 1 : 0);
                return s;
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        
        public static bool PvpWriteField(object obj, string name, object value)
        {
            try
            {
                if (obj == null) return false;
                var t = obj.GetType();
                var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null && !f.IsInitOnly) { f.SetValue(obj, value); return true; }
                var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (p != null && p.CanWrite) { p.SetValue(obj, value); return true; }
            }
            catch { }
            return false;
        }

        
        public static uint NetGetNodeId(Node2D n)
        {
            try { return n != null ? (uint)(n.GetInstanceId() & 0xFFFFFFFFUL) : 0u; } catch { return 0u; }
        }

        
        public static int NetGetNodeHpPercent(Node2D n)
        {
            try
            {
                if (n == null) return 100;
                double cur = -1, max = -1;
                string[] curNames = { "hp", "HP", "health", "Health", "currentHealth", "CurrentHealth", "bodyHp" };
                string[] maxNames = { "maxHp", "MaxHp", "maxHealth", "MaxHealth", "totalHp", "TotalHp" };
                for (int i = 0; i < curNames.Length && cur < 0; i++) cur = NetToDouble(FindPropOrFieldVal(n, curNames[i]));
                for (int i = 0; i < maxNames.Length && max < 0; i++) max = NetToDouble(FindPropOrFieldVal(n, maxNames[i]));
                if (cur >= 0 && max > 0) return (int)System.Math.Max(1, System.Math.Min(100, cur * 100.0 / max));
            }
            catch { }
            return 100;
        }

    }
}
