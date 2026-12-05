using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    public static partial class GameCheats
    {
        
        
        
        
        
        internal static bool IsPlantEntity(Node2D n)
        {
            try { return n.GetType().Name.StartsWith("TowerDefensePlant", StringComparison.Ordinal); }
            catch { return false; }
        }

        
        internal static bool ReadEntityReal(Node2D n, string prop, out double v)
        {
            v = 0;
            try
            {
                switch (prop)
                {
                    case "hp":
                    {
                        var inst = FindFieldVal(n, "instance");
                        var f = inst == null ? null : FindFieldInfo(inst, "hitpoints");
                        if (f == null) return false;
                        v = Convert.ToDouble(f.GetValue(inst), System.Globalization.CultureInfo.InvariantCulture);
                        return true;
                    }
                    case "hitpointScale":
                    {
                        var inst = FindFieldVal(n, "instance");
                        if (inst == null) return false;
                        var sp = inst.GetType().GetProperty("hitpointScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (sp != null && sp.PropertyType == typeof(double)) { v = (double)sp.GetValue(inst); return true; }
                        var f = FindFieldInfo(inst, "hitpointScale");
                        if (f != null) { v = Convert.ToDouble(f.GetValue(inst), System.Globalization.CultureInfo.InvariantCulture); return true; }
                        return false;
                    }
                    case "scale":
                    {
                        var tp = FindFieldVal(n, "transformPoint");
                        if (tp is Node2D nd && GodotObject.IsInstanceValid(nd)) { v = nd.Scale.X; return true; }
                        v = n.Scale.X; return true;
                    }
                    case "attack":
                    {
                        if (!IsPlantEntity(n)) return false;
                        var comp = FindPlantFireComponent(n);
                        if (comp == null) return false;
                        var t = comp.GetType();
                        var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                        var f = t.GetField("fireInterval", bf);
                        if (f != null && f.FieldType == typeof(float)) { v = (double)(float)f.GetValue(comp); return true; }
                        var nfp = n.GetType().GetProperty("fireInterval", bf);
                        if (nfp != null && nfp.PropertyType == typeof(double)) { v = (double)nfp.GetValue(n); return true; }
                        return false;
                    }
                    case "cost":
                    {
                        if (!IsPlantEntity(n)) return false;
                        var cfg = FindPropOrFieldVal(n, "config");
                        var f = cfg == null ? null : FindFieldInfo(cfg, "overrideCost");
                        if (f == null) return false;
                        v = Convert.ToDouble(f.GetValue(cfg), System.Globalization.CultureInfo.InvariantCulture);
                        return true;
                    }
                    case "cooldown":
                    {
                        if (!IsPlantEntity(n)) return false;
                        var cfg = FindPropOrFieldVal(n, "config");
                        var f = cfg == null ? null : FindFieldInfo(cfg, "overridePacketCooldown");
                        if (f == null) return false;
                        v = Convert.ToDouble(f.GetValue(cfg), System.Globalization.CultureInfo.InvariantCulture);
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        
        internal static string WriteEntityReal(Node2D n, string prop, double v)
        {
            try
            {
                switch (prop)
                {
                    case "hp": ApplyPlantHpDirect(n, v); return "ok";
                    case "hitpointScale":
                    {
                        var inst = FindFieldVal(n, "instance");
                        if (inst == null) return "err:无 instance";
                        var t = inst.GetType();
                        var sp = t.GetProperty("hitpointScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (sp != null && sp.PropertyType == typeof(double))
                        {
                            
                            var setter = sp.GetSetMethod(true);
                            if (setter != null) { setter.Invoke(inst, new object[] { v }); return "ok"; }
                            return "err:hitpointScale 无 setter";
                        }
                        var f = FindFieldInfo(inst, "hitpointScale");
                        if (f != null && (f.FieldType == typeof(double) || f.FieldType == typeof(float)))
                        {
                            if (f.FieldType == typeof(double)) f.SetValue(inst, (double)v);
                            else f.SetValue(inst, (float)v);
                            return "ok";
                        }
                        return "err:hitpointScale 无控制点";
                    }
                    case "scale":
                    {
                        var s = (float)v;
                        var tp = FindFieldVal(n, "transformPoint");
                        if (tp is Node2D nd && GodotObject.IsInstanceValid(nd)) { nd.Scale = new Vector2(s, s); return "ok"; }
                        n.Scale = new Vector2(s, s); return "ok";
                    }
                    case "attack":
                        if (!IsPlantEntity(n)) return "err:仅植物有攻速";
                        ApplyPlantFireIntervalDirect(n, v); return "ok";
                    case "cost":
                        if (!IsPlantEntity(n)) return "err:仅植物有价格";
                        ApplyPlantCostDirect(n, v); return "ok";
                    case "cooldown":
                        if (!IsPlantEntity(n)) return "err:仅植物有冷却";
                        ApplyPlantCooldownDirect(n, v); return "ok";
                }
            }
            catch (Exception ex) { return "err:" + ex.Message; }
            return "err:未知字段 " + prop;
        }

        
        
        public static bool SpawnPacketAt(string id, int row, int col)
        {
            try
            {
                if (string.IsNullOrEmpty(id)) return false;
                var config = GetConfig(id);
                if (config == null) return false;
                var m = FindMethodByPrefix(config.GetType(), "Plant", new Type[] { typeof(Vector2I), typeof(bool), typeof(bool) });
                if (m == null) return false;
                m.Invoke(config, FillArgs(m, new object[] { new Vector2I(col, row), true, true }));
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("外置刷物: " + id + " 异常 " + ex.Message); return false; }
        }

        
        
        
        

        static Node BoardUiRoot()
        {
            try { if (_lastRoot != null && GodotObject.IsInstanceValid(_lastRoot)) return _lastRoot; } catch { }
            try { return GetTreeRoot(); } catch { return null; }
        }

        
        public static string BoardSaveUi(string name, string partsCsv)
        {
            var r = BoardUiRoot();
            if (r == null) return "err:拿不到场景根节点（先进游戏）";
            return BoardSave(r, name, partsCsv);
        }

        
        public static string BoardLoadUi(string fileOrName, string partsCsv)
        {
            var r = BoardUiRoot();
            if (r == null) return "err:拿不到场景根节点（先进游戏）";
            return BoardLoad(r, fileOrName, partsCsv);
        }
    }
}
