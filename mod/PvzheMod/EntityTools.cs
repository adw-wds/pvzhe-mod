using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Godot;

namespace PvzheMod
{
    
    
    
    
    
    public static class EntityTools
    {
        static readonly BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        static bool IsSimple(Type t)
        {
            return t == typeof(float) || t == typeof(double) || t == typeof(int) || t == typeof(bool) ||
                   t == typeof(string) || t == typeof(uint) || t == typeof(long) || t == typeof(byte) || t == typeof(short);
        }

        
        
        static bool IsGameType(Type t)
        {
            if (t == null) return false;
            string ns = t.Namespace;
            if (string.IsNullOrEmpty(ns)) return true;          
            if (ns.StartsWith("Godot")) return false;
            if (ns.StartsWith("System")) return false;
            return true;
        }

        static string TypeName(Type t)
        {
            if (t == typeof(float)) return "float";
            if (t == typeof(double)) return "double";
            if (t == typeof(int)) return "int";
            if (t == typeof(bool)) return "bool";
            if (t == typeof(string)) return "string";
            if (t == typeof(uint)) return "uint";
            if (t == typeof(long)) return "long";
            if (t == typeof(byte)) return "byte";
            if (t == typeof(short)) return "short";
            return t.Name;
        }

        
        public static string EnumerateJson()
        {
            
            GameCheats.ForceRefreshRoleCache();
            var sb = new StringBuilder("[");
            bool first = true;
            try
            {
                foreach (var n in GameCheats.GetPlantCache())
                    first = AppendEntity(sb, n, "Plant", ref first);
                foreach (var n in GameCheats.GetZombieCache())
                    first = AppendEntity(sb, n, "Zombie", ref first);
            }
            catch (Exception ex) { Bootstrap.Log("EntityTools 枚举异常: " + ex.Message); }
            sb.Append(']');
            return sb.ToString();
        }

        static bool AppendEntity(StringBuilder sb, Node2D n, string camp, ref bool first)
        {
            if (n == null || !GodotObject.IsInstanceValid(n)) return first;
            try
            {
                if (!first) sb.Append(',');
                first = false;
                string name = n.GetType().Name;
                if (name.StartsWith("TowerDefense", StringComparison.Ordinal)) name = name.Substring("TowerDefense".Length);
                sb.Append("{\"id\":").Append(n.GetInstanceId())
                  .Append(",\"name\":\"").Append(Esc(name))
                  .Append("\",\"camp\":\"").Append(camp)
                  .Append("\",\"x\":").Append(n.GlobalPosition.X.ToString("0", CultureInfo.InvariantCulture))
                  .Append(",\"y\":").Append(n.GlobalPosition.Y.ToString("0", CultureInfo.InvariantCulture))
                  .Append('}');
            }
            catch { }
            return first;
        }

        
        static Node2D FindById(ulong id)
        {
            foreach (var n in GameCheats.GetPlantCache())
                if (n != null && GodotObject.IsInstanceValid(n) && n.GetInstanceId() == id) return n;
            foreach (var n in GameCheats.GetZombieCache())
                if (n != null && GodotObject.IsInstanceValid(n) && n.GetInstanceId() == id) return n;
            return null;
        }

        
        static readonly (string Key, string Label)[] _plantSem = { ("hp","血量"), ("hitpointScale","血量倍率"), ("attack","攻速秒"), ("scale","大小"), ("cost","阳光"), ("cooldown","冷却秒") };
        static readonly (string Key, string Label)[] _zombieSem = { ("hp","血量"), ("hitpointScale","血量倍率"), ("scale","大小") };

        static bool IsZombieNode(Node2D n)
        {
            try { return n.GetType().Name.StartsWith("TowerDefenseZombie", StringComparison.Ordinal); }
            catch { return false; }
        }

        static void EmitSemantics(StringBuilder sb, Node2D n, ref bool first)
        {
            try
            {
                var arr = IsZombieNode(n) ? _zombieSem : _plantSem;
                foreach (var (k, lbl) in arr)
                {
                    double val;
                    if (!GameCheats.ReadEntityReal(n, k, out val)) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"f\":\"").Append(k)
                      .Append("\",\"t\":\"").Append(Esc(lbl))
                      .Append("\",\"v\":").Append(val.ToString("0.###", CultureInfo.InvariantCulture))
                      .Append('}');
                }
            }
            catch { }
        }

        
        public static string GetPropsJson(ulong id)
        {
            var n = FindById(id);
            if (n == null) return "{\"err\":\"not-found\"}";
            var sb = new StringBuilder("[");
            bool first = true;
            EmitSemantics(sb, n, ref first);   
            var t = n.GetType();
            while (IsGameType(t))
            {
                foreach (var f in t.GetFields(Flags | BindingFlags.DeclaredOnly))
                {
                    if (!IsSimple(f.FieldType)) continue;
                    object v;
                    try { v = f.GetValue(n); } catch { continue; }
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"f\":\"").Append(Esc(f.Name))
                      .Append("\",\"t\":\"").Append(TypeName(f.FieldType))
                      .Append("\",\"v\":").Append(ValJson(f.FieldType, v))
                      .Append('}');
                }
                t = t.BaseType;
            }
            sb.Append(']');
            return sb.ToString();
        }

        
        
        
        public static string SetProp(ulong id, string field, string val)
        {
            var n = FindById(id);
            if (n == null) return "err:实体不存在";
            if (string.IsNullOrEmpty(field)) return "err:缺少字段名";
            
            if (field == "hp" || field == "hitpointScale" || field == "scale" || field == "attack" || field == "cost" || field == "cooldown")
            {
                double dv;
                if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out dv)) return "err:数值无效 " + val;
                return GameCheats.WriteEntityReal(n, field, dv);
            }
            
            var t = n.GetType();
            while (IsGameType(t))
            {
                var f = t.GetField(field, Flags | BindingFlags.DeclaredOnly);
                if (f != null)
                {
                    try
                    {
                        object v = ParseVal(f.FieldType, val);
                        f.SetValue(n, v);
                        return "ok";
                    }
                    catch (Exception ex) { Bootstrap.Log("EntityTools 设置失败 " + field + ": " + ex.Message); return "err:" + ex.Message; }
                }
                t = t.BaseType;
            }
            return "err:找不到字段 " + field;
        }

        static object ParseVal(Type ft, string val)
        {
            if (ft == typeof(float)) return float.Parse(val, CultureInfo.InvariantCulture);
            if (ft == typeof(double)) return double.Parse(val, CultureInfo.InvariantCulture);
            if (ft == typeof(int)) return int.Parse(val, CultureInfo.InvariantCulture);
            if (ft == typeof(bool)) return val == "1" || val == "true" || val == "True" || val == "on";
            if (ft == typeof(uint)) return uint.Parse(val, CultureInfo.InvariantCulture);
            if (ft == typeof(long)) return long.Parse(val, CultureInfo.InvariantCulture);
            if (ft == typeof(byte)) return byte.Parse(val, CultureInfo.InvariantCulture);
            if (ft == typeof(short)) return short.Parse(val, CultureInfo.InvariantCulture);
            return val;
        }

        static string ValJson(Type ft, object v)
        {
            if (v == null) return "\"\"";
            if (ft == typeof(string)) return "\"" + Esc((string)v) + "\"";
            if (ft == typeof(bool)) return ((bool)v) ? "true" : "false";
            if (ft == typeof(float)) return ((float)v).ToString("0.###", CultureInfo.InvariantCulture);
            if (ft == typeof(double)) return ((double)v).ToString("0.###", CultureInfo.InvariantCulture);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        static string Esc(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        
        static readonly Dictionary<string, Dictionary<string, double>> _gOver = new(StringComparer.Ordinal);  
        static readonly Dictionary<string, double> _gOrig = new(StringComparer.Ordinal);                       

        public static string SetGlobalOverride(string type, string prop, double val)
        {
            if (!_gOver.TryGetValue(type, out var d)) { d = new Dictionary<string, double>(StringComparer.Ordinal); _gOver[type] = d; }
            d[prop] = val;
            RecordOrigOnce(type, prop);
            ApplyType(type, prop, val, false);
            return "ok";
        }

        public static string RemoveGlobalOverride(string type, string prop)
        {
            if (_gOver.TryGetValue(type, out var d) && d.Remove(prop))
            {
                double orig = _gOrig.TryGetValue(type + "\u0000" + prop, out var ov) ? ov : 1;
                ApplyType(type, prop, orig, true);
                if (d.Count == 0) _gOver.Remove(type);
                return "ok";
            }
            return "no-override";
        }

        public static string GetGlobalOverridesJson()
        {
            var sb = new StringBuilder("[");
            bool first = true;
            foreach (var kv in _gOver)
                foreach (var p in kv.Value)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"type\":\"").Append(Esc(kv.Key))
                      .Append("\",\"p\":\"").Append(Esc(p.Key))
                      .Append("\",\"v\":").Append(p.Value.ToString("0.##", CultureInfo.InvariantCulture))
                      .Append('}');
                }
            sb.Append(']');
            return sb.ToString();
        }

        static void RecordOrigOnce(string type, string prop)
        {
            if (_gOrig.ContainsKey(type + "\u0000" + prop)) return;
            foreach (var n in AllEntities())
            {
                if (!TypeMatches(n, type)) continue;
                double? v = ReadPropValue(n, prop);
                if (v.HasValue) { _gOrig[type + "\u0000" + prop] = v.Value; return; }
            }
        }

        static void ApplyType(string type, string prop, double val, bool restore)
        {
            foreach (var n in AllEntities())
            {
                if (!TypeMatches(n, type)) continue;
                if (prop == "attack")
                {
                    var f = FindField(n, "_fireInterval"); if (f == null) f = FindField(n, "fireInterval");
                    if (f != null)
                    {
                        double orig = _gOrig.TryGetValue(type + "\u0000attack", out var ov) ? ov : 1;
                        SetFieldNum(f, n, restore ? orig : (val > 0.01 ? orig / val : orig));
                    }
                    continue;
                }
                ApplyProp(n, prop, val);
            }
        }

        static void ApplyProp(Node2D n, string prop, double val)
        {
            try
            {
                
                if (prop == "hp" || prop == "scale" || prop == "cost" || prop == "cooldown" || prop == "hitpointScale")
                { GameCheats.WriteEntityReal(n, prop, val); return; }
                
                var f = FindField(n, prop);
                if (f != null)
                {
                    if (f.FieldType == typeof(bool)) f.SetValue(n, val > 0.5);
                    else SetFieldNum(f, n, val);
                    return;
                }
                
                switch (prop)
                {
                    case "scale": n.Scale = new Vector2((float)val, (float)val); break;
                    case "invincible": { var fi = FindField(n, "invincible"); if (fi != null) fi.SetValue(n, val > 0.5); } break;
                    case "hp": { var fi = FindNumericField(n, "Hp", "Health"); if (fi != null) SetFieldNum(fi, n, val); } break;
                    case "damage": { var fi = FindNumericField(n, "Damage", "Attack"); if (fi != null) SetFieldNum(fi, n, val); } break;
                    case "range": { var fi = FindNumericField(n, "Range"); if (fi != null) SetFieldNum(fi, n, val); } break;
                    case "speed": { var fi = FindNumericField(n, "Speed"); if (fi != null) SetFieldNum(fi, n, val); } break;
                    case "cost": { var fi = FindNumericField(n, "Cost"); if (fi != null) SetFieldNum(fi, n, val); } break;
                    case "cooldown": { var fi = FindNumericField(n, "Cooldown"); if (fi != null) SetFieldNum(fi, n, val); } break;
                    case "sun": { var fi = FindNumericField(n, "SunNum", "Sun"); if (fi != null) SetFieldNum(fi, n, val); } break;
                }
            }
            catch { }
        }

        static void SetFieldNum(FieldInfo f, object o, double v)
        {
            if (f.FieldType == typeof(float)) f.SetValue(o, (float)v);
            else if (f.FieldType == typeof(double)) f.SetValue(o, v);
            else if (f.FieldType == typeof(int)) f.SetValue(o, (int)v);
        }

        static FieldInfo FindField(Node2D n, string name)
        {
            var t = n.GetType();
            while (IsGameType(t))
            {
                var f = t.GetField(name, Flags | BindingFlags.DeclaredOnly);
                if (f != null) return f;
                t = t.BaseType;
            }
            return null;
        }

        static FieldInfo FindHpField(Node2D n)
        {
            var t = n.GetType();
            while (IsGameType(t))
            {
                foreach (var f in t.GetFields(Flags | BindingFlags.DeclaredOnly))
                    if ((f.Name.IndexOf("Hp", StringComparison.OrdinalIgnoreCase) >= 0 || f.Name.IndexOf("Health", StringComparison.OrdinalIgnoreCase) >= 0) && IsSimple(f.FieldType))
                        return f;
                t = t.BaseType;
            }
            return null;
        }

        static double? ReadPropValue(Node2D n, string prop)
        {
            try
            {
                
                if (prop == "hp" || prop == "scale" || prop == "cost" || prop == "cooldown" || prop == "hitpointScale")
                {
                    double rv;
                    if (GameCheats.ReadEntityReal(n, prop, out rv)) return rv;
                }
                
                var f = FindField(n, prop);
                if (f != null)
                {
                    if (f.FieldType == typeof(bool)) return (bool)f.GetValue(n) ? 1 : 0;
                    return Convert.ToDouble(f.GetValue(n), CultureInfo.InvariantCulture);
                }
                
                switch (prop)
                {
                    case "scale": return n.Scale.X;
                    case "invincible": { var fi = FindField(n, "invincible"); if (fi != null && fi.GetValue(n) is bool b) return b ? 1 : 0; return null; }
                    case "hp": return ReadNumeric(n, "Hp", "Health");
                    case "damage": return ReadNumeric(n, "Damage", "Attack");
                    case "range": return ReadNumeric(n, "Range");
                    case "speed": return ReadNumeric(n, "Speed");
                    case "cost": return ReadNumeric(n, "Cost");
                    case "cooldown": return ReadNumeric(n, "Cooldown");
                    case "sun": return ReadNumeric(n, "SunNum", "Sun");
                    case "attack": { var fi = FindField(n, "_fireInterval"); if (fi == null) fi = FindField(n, "fireInterval"); if (fi != null) return Convert.ToDouble(fi.GetValue(n), CultureInfo.InvariantCulture); return null; }
                }
            }
            catch { }
            return null;
        }

        static double? ReadNumeric(Node2D n, params string[] keys)
        {
            var f = FindNumericField(n, keys);
            if (f == null) return null;
            try { return Convert.ToDouble(f.GetValue(n), CultureInfo.InvariantCulture); } catch { return null; }
        }

        static FieldInfo FindNumericField(Node2D n, params string[] keys)
        {
            var t = n.GetType();
            while (IsGameType(t))
            {
                foreach (var f in t.GetFields(Flags | BindingFlags.DeclaredOnly))
                {
                    if (!IsSimple(f.FieldType)) continue;
                    foreach (var k in keys)
                        if (f.Name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)
                            return f;
                }
                t = t.BaseType;
            }
            return null;
        }

        static bool TypeMatches(Node2D n, string type)
        {
            if (string.IsNullOrEmpty(type)) return false;
            try { return n.GetType().Name.IndexOf(type, StringComparison.OrdinalIgnoreCase) >= 0; }
            catch { return false; }
        }

        static IEnumerable<Node2D> AllEntities()
        {
            foreach (var n in GameCheats.GetPlantCache())
                if (n != null && GodotObject.IsInstanceValid(n)) yield return n;
            foreach (var n in GameCheats.GetZombieCache())
                if (n != null && GodotObject.IsInstanceValid(n)) yield return n;
        }

        
        public static string GetTypePropsJson(string type)
        {
            var t = FindTypeInGame(type);
            if (t == null) { Bootstrap.Log("GetTypePropsJson(" + type + "): 未找到类型"); return "{\"err\":\"no-type\"}"; }
            Bootstrap.Log("GetTypePropsJson(" + type + "): 命中 " + t.FullName + " @" + t.Assembly.GetName().Name);
            var sb = new StringBuilder("[");
            bool first = true;
            
            foreach (var f in t.GetFields(Flags | BindingFlags.DeclaredOnly))
            {
                if (!IsSimple(f.FieldType)) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"f\":\"").Append(Esc(f.Name))
                  .Append("\",\"t\":\"").Append(TypeName(f.FieldType)).Append("\"}");
            }
            sb.Append(']');
            Bootstrap.Log("GetTypePropsJson(" + type + "): 专属字段数=" + ((sb.Length > 1) ? (sb.Length - 1).ToString() : "0"));
            return sb.ToString();
        }

        
        public static string GetTypeListJson()
        {
            var sb = new StringBuilder("[");
            bool first = true;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { if (asm.GetName().Name != "PlantsVsZombies") continue; } catch { continue; }
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types)
                {
                    string tn = t.Name;
                    string id = null;
                    if (tn.StartsWith("TowerDefensePlant", StringComparison.Ordinal)) id = "Plant" + tn.Substring("TowerDefensePlant".Length);
                    else if (tn.StartsWith("TowerDefenseZombie", StringComparison.Ordinal)) id = "Zombie" + tn.Substring("TowerDefenseZombie".Length);
                    else continue;
                    if (!seen.Add(id)) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    string name = id;
                    try { name = GameCheats.GetPacketDisplayNameZh(id); } catch { }
                    if (string.IsNullOrEmpty(name) || name == id) name = tn.Replace("TowerDefense", "");
                    sb.Append("{\"id\":\"").Append(Esc(id))
                      .Append("\",\"name\":\"").Append(Esc(name)).Append("\"}");
                }
            }
            sb.Append(']');
            return sb.ToString();
        }

        
        static object GetConfigObj(string id)
        {
            try { return GameCheats.GetConfigPublic(id); } catch { return null; }
        }

        static object GetCharacterConfig(object packetCfg)
        {
            try
            {
                if (packetCfg == null) return null;
                var t = packetCfg.GetType();
                var f = t.GetField("_characterConfig", Flags);
                if (f != null) return f.GetValue(packetCfg);
                var p = t.GetProperty("characterConfig", BindingFlags.Public | BindingFlags.Instance);
                if (p != null) return p.GetValue(packetCfg);
                return null;
            }
            catch { return null; }
        }

        
        public static string GetPacketConfigPropsJson(string id)
        {
            var cfg = GetConfigObj(id);
            if (cfg == null) { Bootstrap.Log("GetPacketConfigPropsJson(" + id + "): no-cfg"); return "{\"err\":\"no-cfg\"}"; }
            Bootstrap.Log("GetPacketConfigPropsJson(" + id + "): cfg=" + cfg.GetType().FullName);
            var sb = new StringBuilder("[");
            bool first = true;
            AddSimpleFields(sb, cfg, cfg.GetType(), ref first, "packet");
            var cc = GetCharacterConfig(cfg);
            if (cc != null) AddSimpleFields(sb, cc, cc.GetType(), ref first, "char");
            sb.Append(']');
            return sb.ToString();
        }

        static void AddSimpleFields(StringBuilder sb, object o, Type t, ref bool first, string group)
        {
            while (IsGameType(t))
            {
                foreach (var f in t.GetFields(Flags | BindingFlags.DeclaredOnly))
                {
                    if (!IsSimple(f.FieldType)) continue;
                    object v;
                    try { v = f.GetValue(o); } catch { continue; }
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"f\":\"").Append(Esc(f.Name))
                      .Append("\",\"t\":\"").Append(TypeName(f.FieldType))
                      .Append("\",\"g\":\"").Append(group)
                      .Append("\",\"v\":").Append(ValJson(f.FieldType, v))
                      .Append('}');
                }
                t = t.BaseType;
            }
        }

        public static bool SetPacketConfigProp(string id, string field, string val)
        {
            var cfg = GetConfigObj(id);
            if (cfg == null) return false;
            var cc = GetCharacterConfig(cfg);
            if (TrySetField(cc, field, val)) return true;
            return TrySetField(cfg, field, val);
        }

        static bool TrySetField(object o, string field, string val)
        {
            if (o == null || string.IsNullOrEmpty(field)) return false;
            var t = o.GetType();
            while (IsGameType(t))
            {
                var f = t.GetField(field, Flags | BindingFlags.DeclaredOnly);
                if (f != null)
                {
                    try { f.SetValue(o, ParseVal(f.FieldType, val)); return true; }
                    catch { return false; }
                }
                t = t.BaseType;
            }
            return false;
        }

        static Type FindTypeInGame(string type)
        {
            if (string.IsNullOrEmpty(type)) return null;
            try
            {
                string tail = type;
                if (tail.StartsWith("Plant", StringComparison.Ordinal)) tail = tail.Substring(5);
                else if (tail.StartsWith("Zombie", StringComparison.Ordinal)) tail = tail.Substring(6);
                string[] cands = { "TowerDefense" + type, "TowerDefensePlant" + tail, "TowerDefenseZombie" + tail, type };
                
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    foreach (var c in cands)
                    {
                        try { var mt = asm.GetType(c); if (mt != null) return mt; } catch { }
                    }
                }
                
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type[] types;
                    try { types = asm.GetTypes(); } catch { continue; }
                    foreach (var t in types)
                        if (t.Name.IndexOf(type, StringComparison.OrdinalIgnoreCase) >= 0)
                            return t;
                }
            }
            catch { }
            return null;
        }
    }
}
