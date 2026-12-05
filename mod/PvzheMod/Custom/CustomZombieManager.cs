using System;
using System.Collections.Generic;
using System.Text;
using System.Reflection;

namespace PvzheMod;













public static class CustomZombieManager
{
    
    static readonly Dictionary<string, object> _zombies = new();

    
    static readonly Dictionary<string, CustomZombieDef> _zombieDefs = new();

    
    
    public static readonly Dictionary<string, string> TEMPLATES = new()
    {
        ["ZombieNormal"]     = "ZombieNormal",      
        ["ZombieConehead"]   = "ZombieConehead",    
        ["ZombieBuckethead"] = "ZombieBuckethead",  
        ["ZombieGiant"]      = "ZombieGiant",       
        ["ZombieRunner"]     = "ZombieRunner",      
        ["ZombieBungi"]      = "ZombieBungi",       
    };

    

    
    public static string Load(string file)
    {
        try
        {
            if (!Godot.FileAccess.FileExists(file)) return "err:no-file";
            var fa = Godot.FileAccess.Open(file, Godot.FileAccess.ModeFlags.Read);
            if (fa == null) { Bootstrap.Log("自定义僵尸 Load: 无法打开 " + file); return "err:bad-config"; }
            string text = fa.GetAsText();
            fa.Close();
            var def = ParseZombieDef(text);
            if (def == null || string.IsNullOrWhiteSpace(def.Name)) return "err:bad-config";
            
            
            if (ResolveTemplateConfig(def.Template) == null) return "err:bad-template";
            def.Dir = GetDirOf(file);
            if (!RegisterZombie(def)) return "err:register-fail";
            _zombieDefs[def.Name] = def;
            return "ok";
        }
        catch (Exception ex) { Bootstrap.Log("自定义僵尸 Load 异常: " + ex.Message); return "err:bad-config"; }
    }

    
    public static string List()
    {
        var sb = new StringBuilder("[");
        bool first = true;
        foreach (var kv in _zombieDefs)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append("{\"name\":\"").Append(kv.Key)
              .Append("\",\"template\":\"").Append(kv.Value.Template)
              .Append("\",\"hp\":").Append(kv.Value.Hp)
              .Append(",\"speed\":").Append(kv.Value.Speed)
              .Append(",\"damage\":").Append(kv.Value.Damage).Append('}');
        }
        sb.Append(']');
        return sb.ToString();
    }

    
    
    public static string ZombieTemplates()
    {
        var sb = new StringBuilder("[");
        bool first = true;
        try
        {
            var ids = GameCheats.GetPacketIds(false);
            if (ids != null)
            {
                foreach (var id in ids)
                {
                    if (string.IsNullOrEmpty(id)) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"key\":\"").Append(EscapeJson(id))
                      .Append("\",\"name\":\"").Append(EscapeJson(GameCheats.GetPacketDisplayNameZh(id))).Append("\"}");
                }
            }
        }
        catch (Exception ex) { Bootstrap.Log("僵尸模板枚举异常: " + ex.Message); }
        sb.Append(']');
        return sb.ToString();
    }

    
    static string EscapeJson(string s)
    {
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    
    public static string Remove(string name)
    {
        bool removed = _zombies.Remove(name) | _zombieDefs.Remove(name);   
        return removed ? "ok" : "err:not-found";
    }

    
    public static System.Collections.Generic.List<string> LoadedNames()
    {
        return new System.Collections.Generic.List<string>(_zombieDefs.Keys);
    }

    

    
    public static bool RegisterZombie(CustomZombieDef def)
    {
        try
        {
            if (def == null || string.IsNullOrWhiteSpace(def.Name)) return false;
            var src = ResolveTemplateConfig(def.Template);
            if (src == null) { Bootstrap.Log("自定义僵尸: 模板 config 为空 " + def.Template); return false; }
            var cfg = DuplicateConfig(src);
            if (cfg == null) { Bootstrap.Log("自定义僵尸: 克隆失败 " + def.Template); return false; }
            ApplyParams(cfg, def);
            ApplyTextures(cfg, def);
            
            _zombies[def.Name] = cfg;
            
            CustomProjectManager.ApplyCardIcon(def.Dir, cfg);
            Bootstrap.Log("自定义僵尸已注册: " + def.Name + " 模板=" + def.Template
                + " hp=" + def.Hp + " 移速=" + def.Speed + " 伤害=" + def.Damage);
            try { if (RegisterZombieToBank(def.Name)) Bootstrap.Log("自定义僵尸 卡包注册成功"); }
            catch (Exception ex) { Bootstrap.Log("自定义僵尸 卡包注册异常: " + ex.Message); }
            return true;
        }
        catch (Exception ex) { Bootstrap.Log("自定义僵尸注册异常: " + ex.Message); return false; }
    }

    

    
    
    public static bool Spawn(string name, Godot.Vector2I gridPos)
    {
        try
        {
            if (!_zombies.TryGetValue(name, out var cfg)) { Bootstrap.Log("自定义僵尸 Spawn: 未注册 " + name); return false; }
            
            try
            {
                var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                if (dm != null) { var dup = dm.Invoke(cfg, new object[] { true }); if (dup != null) cfg = dup; }
            }
            catch { }
            var plant = FindPlantMethod(cfg.GetType());
            if (plant == null) { Bootstrap.Log("自定义僵尸 Spawn: 找不到 Plant 方法"); return false; }
            object ret = null;
            try { ret = plant.Invoke(cfg, FillArgs(plant, new object[] { gridPos, true, true })); } catch (Exception ex) { Bootstrap.Log("自定义僵尸 Spawn 异常: " + ex.Message); return false; }
            
            if (ret is Godot.Node2D n2 && Godot.GodotObject.IsInstanceValid(n2) && _zombieDefs.TryGetValue(name, out var def))
                ZombieBehaviorControllers.AttachZombie(n2, def);
            return true;
        }
        catch (Exception ex) { Bootstrap.Log("自定义僵尸 Spawn 异常: " + ex.Message); return false; }
    }

    
    static System.Reflection.MethodInfo FindPlantMethod(Type t)
    {
        foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
        {
            if (m.Name != "Plant" || m.IsGenericMethodDefinition) continue;
            var ps = m.GetParameters();
            if (ps.Length >= 1 && ps[0].ParameterType == typeof(Godot.Vector2I)) return m;
        }
        return null;
    }

    
    static object[] FillArgs(System.Reflection.MethodInfo m, object[] given)
    {
        var ps = m.GetParameters();
        var args = new object[ps.Length];
        for (int i = 0; i < ps.Length; i++)
        {
            if (i < given.Length) args[i] = given[i];
            else if (ps[i].ParameterType == typeof(bool)) args[i] = true;
            else if (ps[i].ParameterType == typeof(int)) args[i] = 0;
            else if (ps[i].ParameterType == typeof(double)) args[i] = 0.0;
            else if (ps[i].ParameterType == typeof(float)) args[i] = 0f;
            else args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
        }
        return args;
    }

    
    
    
    static object ResolveTemplateConfig(string template)
    {
        try
        {
            if (string.IsNullOrEmpty(template)) return null;
            
            var direct = GameCheats.GetConfigPublic(template);
            if (direct != null) return direct;
            
            if (TEMPLATES.TryGetValue(template, out var id) && !string.IsNullOrEmpty(id))
            {
                var cfg = GameCheats.GetConfigPublic(id);
                if (cfg != null) return cfg;
            }
            
            var ids = GameCheats.GetPacketIds(false);
            if (ids != null)
            {
                foreach (var zid in ids)
                {
                    if (string.IsNullOrEmpty(zid)) continue;
                    if (zid.IndexOf(template, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var cfg2 = GameCheats.GetConfigPublic(zid);
                        if (cfg2 != null) { Bootstrap.Log("自定义僵尸: 模板探测命中 " + template + " → " + zid); return cfg2; }
                    }
                }
            }
        }
        catch { }
        return null;
    }

    
    static object DuplicateConfig(object cfg)
    {
        try
        {
            var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
            if (dm != null) return dm.Invoke(cfg, new object[] { true });
        }
        catch { }
        return null;
    }

    
    static void ApplyParams(object cfg, CustomZombieDef def)
    {
        var cc = GetCharacterConfig(cfg);
        if (cc != null)
        {
            CustomPlantManager.SetNumField(cc, "hp", def.Hp);
            CustomPlantManager.SetNumField(cc, "maxHp", def.Hp);
            CustomPlantManager.SetNumField(cc, "moveSpeed", def.Speed);
            CustomPlantManager.SetNumField(cc, "speed", def.Speed);
            CustomPlantManager.SetNumField(cc, "damage", def.Damage);
            CustomPlantManager.SetNumField(cc, "attackDamage", def.Damage);
        }
        CustomPlantManager.SetNumField(cfg, "hp", def.Hp);
        CustomPlantManager.SetNumField(cfg, "maxHp", def.Hp);
        CustomPlantManager.SetNumField(cfg, "moveSpeed", def.Speed);
        CustomPlantManager.SetNumField(cfg, "speed", def.Speed);
        CustomPlantManager.SetNumField(cfg, "damage", def.Damage);
        CustomPlantManager.SetNumField(cfg, "attackDamage", def.Damage);
    }

    static object GetCharacterConfig(object cfg)
    {
        try
        {
            var f = cfg.GetType().GetField("characterConfig", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null) return null;
            return f.GetValue(cfg);
        }
        catch { return null; }
    }

    

    static void ApplyTextures(object cfg, CustomZombieDef def)
    {
        try
        {
            if (string.IsNullOrEmpty(def.Dir)) { Bootstrap.Log("自定义僵尸: 无 Dir（换图跳过）"); return; }
            var idle = CustomPlantManager.LoadTex(def.Dir, def.Frame.Idle);
            if (idle == null) { Bootstrap.Log("自定义僵尸: 待机图缺失 " + def.Dir + "/" + def.Frame.Idle); return; }
            var cc = GetCharacterConfig(cfg);
            if (cc == null) { Bootstrap.Log("自定义僵尸: 无 characterConfig（换图跳过）"); return; }
            var sf = FindSceneField(cc.GetType());
            if (sf == null) { Bootstrap.Log("自定义僵尸: 无场景字段（换图跳过）"); return; }
            var packed = sf.GetValue(cc) as Godot.PackedScene;
            if (packed == null) { Bootstrap.Log("自定义僵尸: 场景为空（换图跳过）"); return; }
            var root = packed.Instantiate();
            ReplaceSpriteTextures(root, idle, (float)def.Scale);
            root.QueueFree();
            Bootstrap.Log("自定义僵尸 换图完成: " + def.Name);
        }
        catch (Exception ex) { Bootstrap.Log("自定义僵尸 换图异常: " + ex.Message); }
    }

    
    static void ReplaceSpriteTextures(Godot.Node node, Godot.Texture2D tex, float scale)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is Godot.Sprite2D sp)
            {
                sp.Texture = tex;
                sp.Scale = new Godot.Vector2(scale, scale);
            }
            else
            {
                CustomPlantManager.TrySetTextureByReflection(child, tex, new Godot.Vector2(scale, scale));
            }
            ReplaceSpriteTextures(child, tex, scale);
        }
    }

    static FieldInfo FindSceneField(Type t)
    {
        foreach (var n in new[] { "scene", "characterScene", "prefabScene", "_scene", "_characterScene" })
        {
            var f = t.GetField(n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null && (f.FieldType == typeof(Godot.PackedScene) || f.FieldType.Name.Contains("PackedScene"))) return f;
        }
        return null;
    }

    
    
    
    
    

    static bool RegisterZombieToBank(string name)
    {
        try
        {
            if (!_zombies.TryGetValue(name, out var cfg)) return false;
            
            if (!RegisterConfigLookup(cfg, name)) { Bootstrap.Log("自定义僵尸: config 查找注册失败，不追加列表"); return false; }
            var tdm = FindType("TowerDefenseManager");
            if (tdm == null) { Bootstrap.Log("自定义僵尸: 无 TowerDefenseManager"); return false; }
            var getBank = tdm.GetMethod("GetPacketBankData", new Type[] { typeof(string) });
            if (getBank == null) { Bootstrap.Log("自定义僵尸: 无 GetPacketBankData"); return false; }
            
            try
            {
                var bank = getBank.Invoke(null, new object[] { "GeneralZombie" });
                if (bank != null)
                {
                    var zl = bank.GetType().GetMethod("GetZombieList", Type.EmptyTypes);
                    if (zl != null)
                    {
                        var r = zl.Invoke(bank, null);
                        if (AddNameToList(r, name)) { Bootstrap.Log("自定义僵尸: 卡包注册 GeneralZombie 追加 " + name); return true; }
                    }
                }
            }
            catch { }
            
            var rm = FindResourceManagerInstance();
            if (rm == null) { Bootstrap.Log("自定义僵尸: ResourceManager 不可用"); return false; }
            var banksProp = rm.GetType().GetProperty("TOWERDEFENSE_PACKETBANKS", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var banks = banksProp != null ? banksProp.GetValue(rm) : null;
            if (banks is System.Collections.IDictionary bdict)
            {
                foreach (var bk in bdict.Keys)
                {
                    try
                    {
                        if (bk == null) continue;
                        var bank2 = getBank.Invoke(null, new object[] { bk });
                        if (bank2 == null) continue;
                        var zl2 = bank2.GetType().GetMethod("GetZombieList", Type.EmptyTypes);
                        if (zl2 == null) continue;
                        var r2 = zl2.Invoke(bank2, null);
                        if (AddNameToList(r2, name)) { Bootstrap.Log("自定义僵尸: 卡包注册 " + bk + " 追加 " + name); return true; }
                    }
                    catch { }
                }
                Bootstrap.Log("自定义僵尸: 未找到含 GetZombieList 的卡包");
                return false;
            }
            Bootstrap.Log("自定义僵尸: 无 TOWERDEFENSE_PACKETBANKS");
            return false;
        }
        catch (Exception ex) { Bootstrap.Log("自定义僵尸 卡包注册异常: " + ex.Message); return false; }
    }

    
    static bool AddNameToList(object container, string name)
    {
        try
        {
            if (container is System.Collections.IList il)
            {
                if (il.Contains(name)) return false;
                il.Add(name);
                return true;
            }
            if (container != null)
            {
                var t = container.GetType();
                var add = t.GetMethod("Add", new Type[] { typeof(string) });
                if (add != null)
                {
                    var contains = t.GetMethod("Contains", new Type[] { typeof(string) });
                    if (contains != null && contains.Invoke(container, new object[] { name }) is bool b && b) return false;
                    add.Invoke(container, new object[] { name });
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    
    static bool RegisterConfigLookup(object cfg, string name)
    {
        try
        {
            var rm = FindResourceManagerInstance();
            if (rm == null) { Bootstrap.Log("自定义僵尸: ResourceManager 不可用"); return false; }
            var t = rm.GetType();
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            foreach (var fn in new[] { "_packetConfigCache", "packetConfigs", "_packetConfigs", "PacketConfigs", "_packetConfigDict" })
            {
                var f = t.GetField(fn, flags);
                if (f == null) continue;
                var v = f.GetValue(rm);
                if (v is System.Collections.IDictionary id)
                {
                    id[name] = cfg;
                    Bootstrap.Log("自定义僵尸: config缓存字典命中 " + fn);
                    return true;
                }
            }
            Bootstrap.Log("自定义僵尸: 未找到config缓存字典");
            return false;
        }
        catch { return false; }
    }

    
    static object FindResourceManagerInstance()
    {
        try
        {
            var rmType = FindType("ResourceManager");
            if (rmType == null) return null;
            var fld = rmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
            if (fld != null)
            {
                var inst = fld.GetValue(null);
                if (inst != null) return inst;
            }
            var prop = rmType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            if (prop != null)
            {
                try { return prop.GetValue(null); } catch { }
            }
        }
        catch { }
        return null;
    }

    
    static Type FindType(string name)
    {
        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (asm.GetName().Name != "PlantsVsZombies") continue;
                    var t = asm.GetType(name);
                    if (t != null) return t;
                }
                catch { }
            }
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(name);
                    if (t != null) return t;
                }
                catch { }
            }
        }
        catch { }
        return null;
    }

    

    static CustomZombieDef ParseZombieDef(string text)
    {
        try
        {
            var v = Godot.Json.ParseString(text);
            if (v.VariantType != Godot.Variant.Type.Dictionary) return null;
            var d = v.AsGodotDictionary();
            if (!TryGetStr(d, "name", out string name)) return null;
            var def = new CustomZombieDef
            {
                Name = name,
                Template = GetStr(d, "template", "ZombieNormal"),
                Hp = GetNum(d, "hp", 200),
                Speed = GetNum(d, "speed", 0.5),
                Damage = GetNum(d, "damage", 20),
                Scale = GetNum(d, "scale", 1.0),
            };
            var fd = GetDict(d, "frame");
            if (fd != null)
            {
                def.Frame.Idle = GetStr(fd, "idle", "idle.png");
                def.Frame.Attack = GetStr(fd, "attack", "attack.png");
            }
            
            def.Behavior.Move = GetStr(d, "move", "walk");
            def.Behavior.Attack = GetStr(d, "attack", "bite");
            def.Behavior.RangedBullet = GetStr(d, "rangedBullet", "Pea");
            def.Behavior.Special = GetStr(d, "special", "none");
            def.Behavior.SpecialValue = GetNum(d, "specialValue", 0);
            return def;
        }
        catch { return null; }
    }

    static Godot.Collections.Dictionary GetDict(Godot.Collections.Dictionary d, string key)
    {
        foreach (var k in d.Keys)
            if (k.AsString().Equals(key, StringComparison.OrdinalIgnoreCase))
                return d[k].VariantType == Godot.Variant.Type.Dictionary ? d[k].AsGodotDictionary() : null;
        return null;
    }

    static bool TryGetStr(Godot.Collections.Dictionary d, string key, out string val)
    {
        foreach (var k in d.Keys)
        {
            if (!k.AsString().Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
            if (d[k].VariantType == Godot.Variant.Type.String) { val = d[k].AsString(); return true; }
            val = null;
            return false;
        }
        val = null;
        return false;
    }

    static string GetStr(Godot.Collections.Dictionary d, string key, string def)
    {
        return TryGetStr(d, key, out string val) ? val : def;
    }

    static double GetNum(Godot.Collections.Dictionary d, string key, double def)
    {
        foreach (var k in d.Keys)
        {
            if (!k.AsString().Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
            var v = d[k];
            if (v.VariantType == Godot.Variant.Type.Int) return v.AsInt64();
            if (v.VariantType == Godot.Variant.Type.Float) return v.AsDouble();
            return def;
        }
        return def;
    }

    
    static string GetDirOf(string path)
    {
        int idx = -1;
        for (int i = 0; i < path.Length; i++)
            if (path[i] == '/' || path[i] == '\\') idx = i;
        return idx < 0 ? "" : path.Substring(0, idx);
    }
}


public sealed class CustomZombieDef
{
    public string Name = "";
    public string Template = "ZombieNormal";   
    public double Hp = 200;
    public double Speed = 0.5;                 
    public double Damage = 20;                 
    public CustomFrameDef Frame = new();
    public double Scale = 1.0;
    public string Dir = "";
    public ZombieBehaviorDef Behavior = new();   
}
