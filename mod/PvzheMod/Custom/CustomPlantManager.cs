using System;
using System.Collections.Generic;
using System.Text;

namespace PvzheMod;

public sealed class CustomPlantManager
{
    public static readonly Dictionary<string, CustomPlantDef> Dict = new();

    
    private static readonly Dictionary<string, object> _cfgs = new();

    public static string Load(string configPath)
    {
        try
        {
            if (!Godot.FileAccess.FileExists(configPath)) return "err:no-file";
            var fa = Godot.FileAccess.Open(configPath, Godot.FileAccess.ModeFlags.Read);
            if (fa == null) { Bootstrap.Log("自定义植物 Load: 无法打开 " + configPath); return "err:bad-config"; }
            string text = fa.GetAsText();
            fa.Close();
            var def = ParseDef(text);
            if (def == null || string.IsNullOrWhiteSpace(def.Name)) return "err:bad-config";
            
            if (ResolveTemplateConfig(def.Template) == null) return "err:bad-template";
            def.Dir = GetDirOf(configPath);
            try { ProbeLog(def); } catch { }
        
        var cfg = DuplicateTemplate(def);
        if (cfg == null) return "err:bad-template";
        ApplyParams(cfg, def);
        ApplyAttack(cfg, def);   
        ApplyTextures(cfg, def);
        
        ApplyCustomScene(cfg, def);
        
        bool existed = Dict.ContainsKey(def.Name);
        Dict[def.Name] = def;
        _cfgs[def.Name] = cfg;
        Bootstrap.Log("自定义植物" + (existed ? "已更新: " : "已加载: ") + def.Name + " 模板=" + def.Template);
        
        CustomProjectManager.ApplyCardIcon(def.Dir, cfg);
        
        try { if (RegisterToBank(def.Name)) Bootstrap.Log("自定义植物 卡包注册成功"); } catch (Exception ex) { Bootstrap.Log("自定义植物 卡包注册异常: " + ex.Message); }
        
        try { if (GameCheats.AddPacketToInventory(def.Name)) Bootstrap.Log("自定义植物已进卡栏: " + def.Name); else Bootstrap.Log("自定义植物未进卡栏(按名不可用,可刷出): " + def.Name); } catch (Exception ex) { Bootstrap.Log("自定义植物进卡栏异常: " + ex.Message); }
        return "ok";
    }
    catch (Exception ex) { Bootstrap.Log("自定义植物 Load 异常: " + ex.Message); return "err:bad-config"; }
    }

    
    private static CustomPlantDef ParseDef(string text)
    {
        try
        {
            var v = Godot.Json.ParseString(text);
            if (v.VariantType != Godot.Variant.Type.Dictionary) return null;
            var d = v.AsGodotDictionary();
            if (!TryGetStr(d, "name", out string name)) return null;
            var def = new CustomPlantDef
            {
                Name = name,
                Template = GetStr(d, "template", ""),
                Cost = (int)GetNum(d, "cost", 125),
                Cooldown = GetNum(d, "cooldown", 7.5),
                Hp = GetNum(d, "hp", 300),
                Scale = GetNum(d, "scale", 1.0),
                
                
                Scene = GetStr(d, "scene", ""),
            };
            var ad = GetDict(d, "attack");
            if (ad != null)
            {
                def.Attack.Damage = GetNum(ad, "damage", 40);
                def.Attack.Interval = GetNum(ad, "interval", 1.5);
                def.Attack.Range = GetNum(ad, "range", 2000);
                def.Attack.Bullet = GetStr(ad, "bullet", "Pea");
                def.Attack.Targets = GetStr(ad, "targets", "single");
                def.Attack.SunAmount = (int)GetNum(ad, "sunAmount", 25);
            }
            var fd = GetDict(d, "frame");
            if (fd != null)
            {
                def.Frame.Idle = GetStr(fd, "idle", "idle.png");
                def.Frame.Attack = GetStr(fd, "attack", "attack.png");
            }
            
            var pd = GetDict(d, "passive");
            if (pd != null)
            {
                def.Passive.Kind = GetStr(pd, "kind", "none");
                def.Passive.Value = GetNum(pd, "value", 0);
            }
            return def;
        }
        catch { return null; }
    }

    

    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    private static void ApplyCustomScene(object cfg, CustomPlantDef def)
    {
        try
        {
            if (def == null || string.IsNullOrWhiteSpace(def.Scene)) return;   

            var resDir = ToResPath(def);
            if (resDir == null)
            {
                Bootstrap.Log("自定义植物 真二创 失败(" + def.Name + "): 项目不在游戏目录下，res:// 看不见 → " + def.Dir
                            + "（把内容放到 <游戏根>\\PvzModContent 下即可）");
                return;
            }

            var full = resDir + "/" + def.Scene;
            var loaded = Godot.ResourceLoader.Load(full);
            if (loaded == null)
            {
                Bootstrap.Log("自定义植物 真二创 失败(" + def.Name + "): 加载不到 " + full + "（保持原生场景）");
                return;
            }

            var packed = loaded as Godot.PackedScene;
            if (packed == null)
            {
                Bootstrap.Log("自定义植物 真二创 失败(" + def.Name + "): " + full
                            + " 不是 PackedScene，而是 " + loaded.GetType().Name);
                return;
            }

            var hit = RegisterCustomScene(def, packed);
            Bootstrap.Log("自定义植物 真二创 生效(" + def.Name + "): 自建场景 " + full
                        + " 已登记 → 键=" + hit + "（游戏查 TOWERDEFENSE_CHARCATERS 前自动写入）");
            
            
            GameCheats.SelfTestCustomScene(def.Name);
        }
        catch (Exception ex)
        {
            Bootstrap.Log("自定义植物 真二创 异常(" + (def != null ? def.Name : "?") + "): "
                        + ex.GetType().Name + " " + ex.Message);
        }
    }

    
    
    
    
    
    private static string ToResPath(CustomPlantDef def)
    {
        if (def == null || string.IsNullOrEmpty(def.Dir)) return null;

        var abs = def.Dir.Replace('\\', '/').TrimEnd('/');
        var marker = "/" + CustomProjectManager.RootFolderName + "/";   

        var i = abs.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (i < 0) return null;

        return "res://" + abs.Substring(i + 1);   
    }

    private static Godot.Collections.Dictionary GetDict(Godot.Collections.Dictionary d, string key)    {
        foreach (var k in d.Keys)
            if (k.AsString().Equals(key, StringComparison.OrdinalIgnoreCase))
                return d[k].VariantType == Godot.Variant.Type.Dictionary ? d[k].AsGodotDictionary() : null;
        return null;
    }

    private static bool TryGetStr(Godot.Collections.Dictionary d, string key, out string val)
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

    private static string GetStr(Godot.Collections.Dictionary d, string key, string def)
    {
        return TryGetStr(d, key, out string val) ? val : def;
    }

    private static double GetNum(Godot.Collections.Dictionary d, string key, double def)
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

    private static string GetDirOf(string path)
    {
        int idx = -1;
        for (int i = 0; i < path.Length; i++)
            if (path[i] == '/' || path[i] == '\\') idx = i;
        return idx < 0 ? "" : path.Substring(0, idx);
    }

    public static string Remove(string name)
    {
        _cfgs.Remove(name);
        return Dict.Remove(name) ? "ok" : "err:not-found";
    }

    public static string ListJson()
    {
        var sb = new StringBuilder("[");
        bool first = true;
        foreach (var kv in Dict)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append("{\"name\":\"").Append(kv.Key)
              .Append("\",\"template\":\"").Append(kv.Value.Template)
              .Append("\",\"cost\":").Append(kv.Value.Cost).Append('}');
        }
        sb.Append(']');
        return sb.ToString();
    }

    

    
    public static bool Spawn(string name, Godot.Vector2I gridPos)
    {
        try
        {
            if (!_cfgs.TryGetValue(name, out var cfg)) { Bootstrap.Log("自定义植物 Spawn: 未注册 " + name); return false; }
            var plant = FindPlantMethod(cfg.GetType());
            if (plant == null) { Bootstrap.Log("自定义植物 Spawn: 找不到 Plant 方法"); return false; }
            object ret = null;
            try { ret = plant.Invoke(cfg, FillArgs(plant, new object[] { gridPos, true, true })); } catch (Exception ex) { Bootstrap.Log("自定义植物 Spawn 异常: " + ex.Message); return false; }
            
            if (ret is Godot.Node2D n2 && Godot.GodotObject.IsInstanceValid(n2) && Dict.TryGetValue(name, out var def))
            {
                ApplyDualTexture(n2, def);
                AttachAttackFx(n2, def);
                
                PassiveControllers.AttachPlant(n2, def);
            }
            return true;
        }
        catch (Exception ex) { Bootstrap.Log("自定义植物 Spawn 异常: " + ex.Message); return false; }
    }

    
    private static System.Reflection.MethodInfo FindPlantMethod(Type t)
    {
        foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
        {
            if (m.Name != "Plant" || m.IsGenericMethodDefinition) continue;
            var ps = m.GetParameters();
            if (ps.Length >= 1 && ps[0].ParameterType == typeof(Godot.Vector2I)) return m;
        }
        return null;
    }

    
    private static object[] FillArgs(System.Reflection.MethodInfo m, object[] given)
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

    public static bool SetNumField(object obj, string field, double val)
    {
        try
        {
            var f = FindNumField(obj, field);
            if (f == null) return false;
            if (f.FieldType == typeof(double)) { f.SetValue(obj, val); return true; }
            if (f.FieldType == typeof(float))  { f.SetValue(obj, (float)val); return true; }
            if (f.FieldType == typeof(int))    { f.SetValue(obj, (int)val); return true; }
        }
        catch { }
        return false;
    }

    private static System.Reflection.FieldInfo FindNumField(object obj, string field)
    {
        var t = obj.GetType();
        foreach (var name in new[] { field, "_" + field })
        {
            var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f == null) continue;
            if (f.FieldType == typeof(double) || f.FieldType == typeof(float) || f.FieldType == typeof(int)) return f;
        }
        return null;
    }

    static bool _ccNameLogged;   
    static bool _ccFailLogged;   
    static bool _rmFieldsLogged; 

    
    static readonly Dictionary<string, Godot.PackedScene> _customScenes =
        new Dictionary<string, Godot.PackedScene>(StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> _sceneInjectLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static bool _sceneNameProbed;

    internal static int CustomSceneCount => _customScenes.Count;

    
    
    
    
    internal static string RegisterCustomScene(CustomPlantDef def, Godot.PackedScene scene)
    {
        var key = def.Name;
        _customScenes[key] = scene;
        return key;
    }

    
    internal static bool TryGetCustomScene(string characterName, out Godot.PackedScene scene)
    {
        scene = null;
        if (string.IsNullOrEmpty(characterName)) return false;
        return _customScenes.TryGetValue(characterName, out scene) && scene != null;
    }

    
    internal static bool MarkSceneInjected(string characterName)
        => _sceneInjectLogged.Add(characterName ?? "");

    
    
    internal static void ProbeUnknownCharacter(string characterName)
    {
        if (_sceneNameProbed || string.IsNullOrEmpty(characterName)) return;
        _sceneNameProbed = true;
        var names = new StringBuilder();
        foreach (var k in _customScenes.Keys) { if (names.Length > 0) names.Append(','); names.Append(k); }
        Bootstrap.Log("自定义植物 真二创 探测: 游戏请求角色名 \"" + characterName
                    + "\" 既不在游戏字典也不在自建表[" + names + "] → 注册名与游戏请求名不一致");
    }

    
    
    
    
    private static object GetCharacterConfig(object cfg)
    {
        if (cfg == null) return null;
        const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        try
        {
            var t = cfg.GetType();
            
            foreach (var nm in new[] { "_characterConfig", "characterConfig", "_CharacterConfig", "CharacterConfig", "m_characterConfig" })
            {
                var f = t.GetField(nm, BF);
                if (f == null) continue;
                var v = f.GetValue(cfg);
                if (v != null)
                {
                    if (nm != "characterConfig" && !_ccNameLogged)
                    { _ccNameLogged = true; Bootstrap.Log("自定义植物: 角色层字段名 = " + nm + "（本版本与内置默认名不同，已自动适配）"); }
                    return v;
                }
            }
            
            foreach (var f in t.GetFields(BF))
            {
                if (!f.Name.Replace("_", "").Equals("characterConfig", StringComparison.OrdinalIgnoreCase)) continue;
                var v = f.GetValue(cfg);
                if (v != null)
                {
                    if (!_ccNameLogged) { _ccNameLogged = true; Bootstrap.Log("自定义植物: 角色层字段名 = " + f.Name + "（模糊匹配命中）"); }
                    return v;
                }
            }
            
            var p = t.GetProperty("CharacterConfig", BF) ?? t.GetProperty("characterConfig", BF);
            if (p != null) { var v = p.GetValue(cfg); if (v != null) return v; }
            
            if (!_ccFailLogged)
            {
                _ccFailLogged = true;
                var names = new StringBuilder();
                foreach (var f in t.GetFields(BF)) { if (names.Length > 0) names.Append(','); names.Append(f.Name); }
                Bootstrap.Log("自定义植物: 取不到角色层（含 characterConfig 的字段/属性均不存在或为空）顶层字段=[" + names + "]");
            }
        }
        catch { }
        return null;
    }

    private static object DuplicateConfig(object cfg)
    {
        try
        {
            var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
            if (dm != null) return dm.Invoke(cfg, new object[] { true });
        }
        catch { }
        return null;
    }

    private static object DuplicateTemplate(CustomPlantDef def)
    {
        var eff = ResolveEffectiveTemplate(def);
        if (eff != def.Template)
            Bootstrap.Log("自定义植物: cannon 寒冰语义 → 模板升级 " + def.Template + " → " + eff);
        var src = ResolveTemplateConfig(eff);
        if (src == null) { Bootstrap.Log("自定义植物: 模板 config 为空 " + eff); return null; }
        return DuplicateConfig(src);
    }

    
    
    
    
    
    static string ResolveEffectiveTemplate(CustomPlantDef def)
    {
        try
        {
            var t = def.Template ?? "";
            bool isCannon = TEMPLATES.TryGetValue(t, out var mapped)
                ? mapped == "PlantCobCannon"
                : t.IndexOf("CobCannon", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isCannon) return t;
            var b = def.Attack.Bullet ?? "";
            bool ice = b.IndexOf("Snow", StringComparison.OrdinalIgnoreCase) >= 0
                       || b.IndexOf("Ice", StringComparison.OrdinalIgnoreCase) >= 0
                       || b.IndexOf("寒", StringComparison.OrdinalIgnoreCase) >= 0;
            return ice ? "PlantIceCobCannon" : t;
        }
        catch { return def.Template; }
    }

    private static void ApplyParams(object cfg, CustomPlantDef def)
    {
        
        var cc = GetCharacterConfig(cfg);
        if (cc != null)
        {
            SetNumField(cc, "cost", def.Cost);
            SetNumField(cc, "packetCooldown", def.Cooldown);
            
            
            foreach (var hpName in new[] { "hitpoints", "hp", "maxHp", "maxHitpoints", "health", "maxHealth" })
                SetNumField(cc, hpName, def.Hp);
        }
        
        SetNumField(cfg, "overrideCost", def.Cost);
        SetNumField(cfg, "overridePacketCooldown", def.Cooldown);
    }

    
    
    
    
    
    
    
    
    
    
    
    

    
    private static void ApplyAttack(object cfg, CustomPlantDef def)
    {
        try
        {
            
            var cc = GetCharacterConfig(cfg);
            if (cc == null) return;
            var sf = FindSceneField(cc.GetType());
            if (sf == null) return;
            var packed = sf.GetValue(cc) as Godot.PackedScene;
            if (packed == null) return;
            var root = packed.Instantiate();

            bool ivHit = SetNodeInterval(root, def.Attack.Interval);
            bool pjHit = SetNodeProjectile(root, def.Attack.Bullet);
            
            var fireNode = FindFireNode(root);
            if (fireNode != null && fireNode != root)
            {
                ivHit |= SetNodeInterval(fireNode, def.Attack.Interval);
                pjHit |= SetNodeProjectile(fireNode, def.Attack.Bullet);
            }
            
            bool dmgHit = def.Attack.Damage > 0 &&
                (SetNumField(root, "fireDamage", def.Attack.Damage) | SetNumField(root, "damage", def.Attack.Damage));

            Bootstrap.Log("自定义植物 攻击应用: " + def.Name + " 攻速=" + def.Attack.Interval
                + "(" + (ivHit ? "命中" : "未命中") + ") 子弹=" + def.Attack.Bullet
                + "(" + (pjHit ? "命中" : "未命中") + ") 伤害兜底=" + (dmgHit ? "命中" : "无字段")
                + " fireNode=" + (fireNode != null ? fireNode.GetType().Name : "无"));
            root.QueueFree();
        }
        catch (Exception ex) { Bootstrap.Log("自定义植物 应用攻击异常: " + ex.Message); }
    }

    
    private static Godot.Node FindFireNode(Godot.Node root)
    {
        try
        {
            foreach (var child in root.GetChildren())
            {
                if (child == null || !Godot.GodotObject.IsInstanceValid(child)) continue;
                if (child.GetType().Name.Contains("FireComponent")) return child;
                var deeper = FindFireNode(child);
                if (deeper != null) return deeper;
            }
        }
        catch { }
        return null;
    }

    
    private static bool SetNodeInterval(Godot.Node node, double interval)
    {
        bool hit = false;
        try
        {
            if (node == null || interval <= 0) return false;
            var t = node.GetType();
            var bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            foreach (var fn in new[] { "fireInterval", "fireIntervalBase" })
            {
                var f = t.GetField(fn, bf);
                if (f == null) continue;
                if (f.FieldType == typeof(float)) { f.SetValue(node, (float)interval); hit = true; }
                else if (f.FieldType == typeof(double)) { f.SetValue(node, interval); hit = true; }
            }
            
            var p = t.GetProperty("fireInterval", bf);
            if (p != null && p.PropertyType == typeof(double))
            {
                var st = p.GetSetMethod(true);
                if (st != null) { st.Invoke(node, new object[] { (double)interval }); hit = true; }
            }
        }
        catch (Exception ex) { Bootstrap.Log("自定义植物 攻速应用异常: " + ex.Message); }
        return hit;
    }

    
    private static bool SetNodeProjectile(Godot.Node node, string bullet)
    {
        bool hit = false;
        try
        {
            if (node == null || string.IsNullOrWhiteSpace(bullet)) return false;
            var t = node.GetType();
            var bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var f = t.GetField("projectileName", bf);
            if (f != null && f.FieldType == typeof(string)) { f.SetValue(node, bullet); hit = true; return hit; }
            var p = t.GetProperty("projectileName", bf);
            if (p != null && p.PropertyType == typeof(string))
            {
                var st = p.GetSetMethod(true);
                if (st != null) { st.Invoke(node, new object[] { bullet }); hit = true; return hit; }
            }
            
            var fl = t.GetField("fireProjectileList", bf);
            if (fl != null && fl.GetValue(node) is System.Collections.IList il)
            {
                il.Clear();
                il.Add(bullet);
                hit = true;
            }
        }
        catch (Exception ex) { Bootstrap.Log("自定义植物 子弹应用异常: " + ex.Message); }
        return hit;
    }

    private static void ProbeLog(CustomPlantDef def)
    {
        var dcfg = DuplicateTemplate(def);
        if (dcfg == null) return;
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var topNames = new List<string>();
        foreach (var f in dcfg.GetType().GetFields(flags))
        {
            if (topNames.Count >= 30) break;
            topNames.Add(f.Name);
        }
        var cc = GetCharacterConfig(dcfg);
        var ccNames = new List<string>();
        if (cc != null)
        {
            foreach (var f in cc.GetType().GetFields(flags))
            {
                if (ccNames.Count >= 30) break;
                ccNames.Add(f.Name);
            }
        }
        var sb = new StringBuilder("自定义植物探测: [" + def.Template + "]");
        sb.Append(" 顶=[").Append(string.Join(",", topNames)).Append(']');
        sb.Append(" 字=[").Append(cc != null ? string.Join(",", ccNames) : "无").Append(']');
        foreach (var k in new[] { "cost", "packetCooldown", "hitpoints", "hp", "maxHp", "overrideCost", "overridePacketCooldown" })
        {
            bool top = FindNumField(dcfg, k) != null;
            bool ccHit = cc != null && FindNumField(cc, k) != null;
            sb.Append(' ').Append(k).Append('=').Append(top || ccHit ? "命中" : "未命中")
              .Append(top ? "(顶)" : (ccHit ? "(字)" : ""));
        }
        Bootstrap.Log(sb.ToString());
    }

    

    
    
    public static Godot.Texture2D LoadTex(string dir, string file)
    {
        try
        {
            var p = dir.Length == 0 ? file : dir + "/" + file;
            if (!Godot.FileAccess.FileExists(p)) return null;
            var img = new Godot.Image();
            var err = img.Load(p);   
            if (err != Godot.Error.Ok) { Bootstrap.Log("自定义植物: 图片加载失败 " + p + " " + err); return null; }
            return Godot.ImageTexture.CreateFromImage(img);
        }
        catch (Exception ex) { Bootstrap.Log("自定义植物: 贴图异常 " + ex.Message); return null; }
    }

    
    private static void ReplaceSpriteTextures(Godot.Node node, Godot.Texture2D idle, Godot.Texture2D attack, CustomPlantDef def)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is Godot.Sprite2D sp)
            {
                sp.Texture = idle;
                sp.Scale = new Godot.Vector2((float)def.Scale, (float)def.Scale);
            }
            else
            {
                
                TrySetTextureByReflection(child, idle, new Godot.Vector2((float)def.Scale, (float)def.Scale));
            }
            ReplaceSpriteTextures(child, idle, attack, def);
        }
    }

    
    
    public static void TrySetTextureByReflection(object node, Godot.Texture2D tex, Godot.Vector2 scale)
    {
        try
        {
            var t = node.GetType();
            if (!t.Name.Contains("Sprite")) return;
            var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            
            var tf = t.GetField("Texture", flags) ?? t.GetField("_texture", flags);
            if (tf != null)
            {
                if (typeof(Godot.Texture2D).IsAssignableFrom(tf.FieldType)) tf.SetValue(node, tex);
            }
            else
            {
                var tp = t.GetProperty("Texture", flags) ?? t.GetProperty("_texture", flags);
                if (tp != null && typeof(Godot.Texture2D).IsAssignableFrom(tp.PropertyType))
                    tp.GetSetMethod(true)?.Invoke(node, new object[] { tex });
            }

            
            var sf = t.GetField("Scale", flags) ?? t.GetField("_scale", flags);
            if (sf != null)
            {
                if (sf.FieldType == typeof(Godot.Vector2) || sf.FieldType == typeof(Godot.Vector2?)) sf.SetValue(node, scale);
            }
            else
            {
                var sp = t.GetProperty("Scale", flags) ?? t.GetProperty("_scale", flags);
                if (sp != null && sp.PropertyType == typeof(Godot.Vector2))
                    sp.GetSetMethod(true)?.Invoke(node, new object[] { scale });
            }
        }
        catch {  }
    }

    

    
    
    
    
    
    
    private static void ApplyDualTexture(Godot.Node2D node, CustomPlantDef def)
    {
        try
        {
            var idle = LoadTex(def.Dir, def.Frame.Idle);
            if (idle == null) { Bootstrap.Log("自定义植物: 待机图缺失(种后) " + def.Frame.Idle); return; }
            ReplaceSpriteTextures(node, idle, idle, def);
            bool hasAttackFile = !string.IsNullOrEmpty(def.Frame.Attack) && def.Frame.Attack != def.Frame.Idle;
            if (!hasAttackFile) return;   
            var attack = LoadTex(def.Dir, def.Frame.Attack);
            if (attack == null) { Bootstrap.Log("自定义植物: 攻击帧加载失败(种后) " + def.Name + " " + def.Frame.Attack); return; }
            bool writable = FindFirstTextureSprite(node) != null;
            Bootstrap.Log("自定义植物: 攻击帧已加载(" + def.Name + ") 可写Sprite=" + (writable ? "是" : "否") + " 运行时攻击切换=已知限制(未启用)");
        }
        catch (Exception ex) { Bootstrap.Log("自定义植物: 双纹应用异常 " + ex.Message); }
    }

    
    private static Godot.Node FindFirstTextureSprite(Godot.Node node)
    {
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        foreach (var child in node.GetChildren())
        {
            var t = child.GetType();
            if (t.Name.Contains("Sprite"))
            {
                var tf = t.GetField("Texture", flags) ?? t.GetField("_texture", flags);
                if (tf != null && typeof(Godot.Texture2D).IsAssignableFrom(tf.FieldType)) return child;
                var tp = tf == null ? (t.GetProperty("Texture", flags) ?? t.GetProperty("_texture", flags)) : null;
                if (tp != null && typeof(Godot.Texture2D).IsAssignableFrom(tp.PropertyType) && tp.GetSetMethod(true) != null) return child;
            }
            var deeper = FindFirstTextureSprite(child);
            if (deeper != null) return deeper;
        }
        return null;
    }

    
    private static void ApplyTextures(object cfg, CustomPlantDef def)
    {
        var idle = LoadTex(def.Dir, def.Frame.Idle);
        var attack = LoadTex(def.Dir, string.IsNullOrEmpty(def.Frame.Attack) ? def.Frame.Idle : def.Frame.Attack);
        if (idle == null) { Bootstrap.Log("自定义植物: 待机图缺失 " + def.Frame.Idle); return; }
        try
        {
            var cc = cfg.GetType().GetField("characterConfig", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var cco = cc?.GetValue(cfg);
            if (cco == null) return;
            var sf = FindSceneField(cco.GetType());
            if (sf == null) return;
            var packed = sf.GetValue(cco) as Godot.PackedScene;
            if (packed == null) return;
            var root = packed.Instantiate();
            ReplaceSpriteTextures(root, idle, attack, def);
            root.QueueFree();
        }
        catch (Exception ex) { Bootstrap.Log("自定义植物: 换图异常 " + ex.Message); }
    }

    
    private static System.Reflection.FieldInfo FindSceneField(Type t)
    {
        foreach (var n in new[] { "scene", "characterScene", "prefabScene", "_scene", "_characterScene" })
        {
            var f = t.GetField(n, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null && (f.FieldType == typeof(Godot.PackedScene) || f.FieldType.Name.Contains("PackedScene"))) return f;
        }
        return null;
    }

    

    
    public static void AttachAttackFx(Godot.Node2D node, CustomPlantDef def)
    {
        try
        {
            if (node.GetNodeOrNull("AttackFxController") != null) return;
            var idle = LoadTex(def.Dir, def.Frame.Idle);
            var attack = LoadTex(def.Dir, string.IsNullOrEmpty(def.Frame.Attack) ? def.Frame.Idle : def.Frame.Attack);
            if (idle == null) return;
            var ctrl = new AttackFxController
            {
                IdleTex = idle,
                AttackTex = attack,
                Def = def,
                HasAttack = !string.IsNullOrEmpty(def.Frame.Attack) && attack != null,
            };
            CollectSpriteNodes(node, ctrl.Sprites);
            if (ctrl.Sprites.Count == 0) { ctrl.QueueFree(); return; }
            node.AddChild(ctrl);
            ctrl.Name = "AttackFxController";
            Bootstrap.Log("自定义植物 攻击帧控制器: 挂接 " + def.Name + " 精灵=" + ctrl.Sprites.Count + " 有攻击帧=" + ctrl.HasAttack);
        }
        catch (Exception ex) { Bootstrap.Log("自定义植物 挂接攻击帧异常: " + ex.Message); }
    }

    static void CollectSpriteNodes(Godot.Node node, System.Collections.Generic.List<Godot.Sprite2D> list)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is Godot.Sprite2D sp) list.Add(sp);
            CollectSpriteNodes(child, list);
        }
    }

    
    
    
    
    

    public static bool RegisterToBank(string name)
    {
        try
        {
            if (!_cfgs.TryGetValue(name, out var cfg)) { Bootstrap.Log("自定义植物 注册: 未找到 " + name); return false; }
            var tdm = FindTdmInstance();
            if (tdm == null) { Bootstrap.Log("自定义植物 注册: TDM 不可用"); return false; }
            var bankData = InvokeGetPacketBankData(tdm, "GeneralPlant");
            if (bankData == null) { Bootstrap.Log("自定义植物 注册: GetPacketBankData(GeneralPlant) 返回 null"); return false; }
            var list = InvokeGetPlantList(bankData);
            if (list == null) { Bootstrap.Log("自定义植物 注册: GetPlantList 返回 null"); return false; }
            
            if (!RegisterConfigLookup(cfg, name)) { Bootstrap.Log("自定义植物 注册: config 查找注册失败，不追加列表"); return false; }
            if (!AddNameToContainer(list, name)) { Bootstrap.Log("自定义植物 注册: 列表追加失败"); return false; }
            Bootstrap.Log("自定义植物 已注册卡包: " + name);
            return true;
        }
        catch (Exception ex) { Bootstrap.Log("自定义植物 注册异常: " + ex.Message); return false; }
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

    
    static object FindResourceManagerInstance()
    {
        try
        {
            var rmType = FindType("ResourceManager");
            if (rmType == null) return null;
            var fld = rmType.GetField("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (fld != null)
            {
                var inst = fld.GetValue(null);
                if (inst != null) return inst;
            }
            var prop = rmType.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (prop != null)
            {
                try { return prop.GetValue(null); } catch { }
            }
        }
        catch { }
        return null;
    }

    
    static object FindTdmInstance()
    {
        try
        {
            var t = FindType("TowerDefenseManager");
            if (t == null) return null;
            var prop = t.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (prop != null)
            {
                try { var v = prop.GetValue(null); if (v != null) return v; } catch { }
            }
            var fld = t.GetField("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (fld != null)
            {
                var v = fld.GetValue(null);
                if (v != null) return v;
            }
        }
        catch { }
        return null;
    }

    
    static object InvokeGetPacketBankData(object tdm, string key)
    {
        try
        {
            var t = tdm.GetType();
            var m = t.GetMethod("GetPacketBankData", new Type[] { typeof(string) });
            if (m == null) return null;
            return m.Invoke(null, new object[] { key });
        }
        catch { return null; }
    }

    
    static object InvokeGetPlantList(object bank)
    {
        try
        {
            var m = bank.GetType().GetMethod("GetPlantList", Type.EmptyTypes);
            if (m == null) return null;
            return m.Invoke(bank, null);
        }
        catch { return null; }
    }

    
    
    
    
    
    static bool AddNameToContainer(object container, string name)
    {
        if (container == null) { Bootstrap.Log("自定义植物 注册: 列表容器为 null"); return false; }
        var t = container.GetType();

        
        
        
        
        if (container is Godot.Collections.Array garr)
        {
            try
            {
                if (garr.Contains(name))
                {
                    Bootstrap.Log("自定义植物 注册: 列表已含 " + name + "（Godot.Collections.Array），不重复追加");
                    return false;
                }
                garr.Add(name);
                Bootstrap.Log("自定义植物 注册: 列表追加命中 Godot.Collections.Array.Add(Variant)");
                return true;
            }
            catch (Exception ex)
            {
                Bootstrap.Log("自定义植物 注册: Godot.Collections.Array.Add 抛 " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        try
        {
            if (container is System.Collections.IList il)
            {
                if (il.Contains(name))
                {
                    Bootstrap.Log("自定义植物 注册: 列表已含 " + name + "（容器 " + t.FullName + "），不重复追加");
                    return false;
                }
                il.Add(name);
                Bootstrap.Log("自定义植物 注册: 列表追加命中 " + t.FullName + ".Add(IList)");
                return true;
            }
        }
        catch (Exception ex)
        {
            Bootstrap.Log("自定义植物 注册: IList.Add 抛 " + ex.GetType().Name + ": " + ex.Message
                        + "（容器 " + t.FullName + "）→ 继续尝试 Godot 风格方法名");
        }

        
        
        
        const System.Reflection.BindingFlags MF = System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var tried = new StringBuilder();
        foreach (var m in t.GetMethods(MF))
        {
            if (m.Name != "Add" && m.Name != "Append" && m.Name != "PushBack" && m.Name != "push_back") continue;
            var ps = m.GetParameters();
            if (ps.Length != 1) continue;
            var pt = ps[0].ParameterType;
            if (pt != typeof(string) && pt != typeof(object) && pt.Name != "Variant") continue;
            if (tried.Length > 0) tried.Append(',');
            tried.Append(m.Name).Append('(').Append(pt.Name).Append(')');
            try
            {
                m.Invoke(container, new object[] { name });
                Bootstrap.Log("自定义植物 注册: 列表追加命中 " + t.FullName + "." + m.Name + "(" + pt.Name + ")");
                return true;
            }
            catch (Exception ex)
            {
                Bootstrap.Log("自定义植物 注册: " + m.Name + "(" + pt.Name + ") 抛 " + ex.GetType().Name + ": " + ex.Message);
            }
        }
        Bootstrap.Log("自定义植物 注册: 列表追加失败——容器 " + t.FullName + " 无可用追加方法（试过: "
                    + (tried.Length > 0 ? tried.ToString() : "无") + "）");
        return false;
    }

    
    
    
    
    
    
    static bool RegisterConfigLookup(object cfg, string name)
    {
        try
        {
            
            if (GameCheats.RegisterCustomPacket(name, cfg, name)) return true;

            
            var rm = FindResourceManagerInstance();
            if (rm == null) { Bootstrap.Log("自定义植物 注册: ResourceManager 不可用"); return false; }
            var t = rm.GetType();
            var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            foreach (var fn in new[] { "_packetConfigCache", "packetConfigs", "_packetConfigs", "PacketConfigs", "_packetConfigDict" })
            {
                var f = t.GetField(fn, flags);
                if (f == null) continue;
                var v = f.GetValue(rm);
                if (v is System.Collections.IDictionary id)
                {
                    id[name] = cfg;
                    Bootstrap.Log("自定义植物 注册: config缓存字典命中 " + fn);
                    return true;
                }
            }
            
            
            if (!_rmFieldsLogged)
            {
                _rmFieldsLogged = true;
                var cand = new StringBuilder();
                foreach (var f in t.GetFields(flags))
                {
                    var n = f.Name;
                    if (n.IndexOf("config", StringComparison.OrdinalIgnoreCase) < 0
                        && n.IndexOf("cache", StringComparison.OrdinalIgnoreCase) < 0
                        && n.IndexOf("packet", StringComparison.OrdinalIgnoreCase) < 0
                        && n.IndexOf("character", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (cand.Length > 0) cand.Append(',');
                    cand.Append(n).Append(':').Append(f.FieldType.Name);
                }
                Bootstrap.Log("自定义植物 注册: 未找到config缓存字典；ResourceManager 候选成员=[" + cand + "]");
            }
            return false;
        }
        catch { return false; }
    }

    public static readonly Dictionary<string, string> TEMPLATES = new()
    {
        ["shooter"]  = "PlantPeaShooter",
        ["catapult"] = "PlantCabbagepult",
        ["cannon"]   = "PlantCobCannon",
        ["melee"]    = "PlantChomper",
        ["passive"]  = "PlantSunFlower",
        
        
        ["spike"]    = "PlantCaltrop",        
        ["umbrella"] = "PlantUmbrellaleaf",   
        ["magnet"]   = "PlantMagnetShroom",   
        ["squash"]   = "PlantSquash",         
        ["iceberg"]  = "PlantIcePea",         
        ["doom"]     = "PlantDoomShroom",     
        ["fume"]     = "PlantFumeShroom",     
        ["puff"]     = "PlantPuffShroom",     
    };

    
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
            
            var ids = GameCheats.GetPacketIds(true);
            if (ids != null)
            {
                foreach (var pid in ids)
                {
                    if (string.IsNullOrEmpty(pid)) continue;
                    if (pid.IndexOf(template, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var cfg2 = GameCheats.GetConfigPublic(pid);
                        if (cfg2 != null) { Bootstrap.Log("自定义植物: 模板探测命中 " + template + " → " + pid); return cfg2; }
                    }
                }
            }

            
            
            
            var mapped = TEMPLATES.TryGetValue(template, out var mid) ? mid : "(无映射)";
            var n = -2;
            try { var ids2 = GameCheats.GetPacketIds(true); n = ids2 == null ? -1 : ids2.Count; } catch { }
            Bootstrap.Log("自定义植物 模板解析失败: " + template
                        + " | 直接查 id 未命中"
                        + " | TEMPLATES 映射=" + mapped
                        + " | 游戏可用 id 数=" + n
                        + (n == 0 ? " ★ config 系统可能还没就绪（首帧调用太早）" : ""));
        }
        catch (Exception ex)
        {
            Bootstrap.Log("自定义植物 模板解析异常(" + template + "): " + ex.GetType().Name + " " + ex.Message);
        }
        return null;
    }

    
    
    public static string PlantTemplates()
    {
        var sb = new StringBuilder("[");
        bool first = true;
        try
        {
            var ids = GameCheats.GetPacketIds(true);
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
        catch (Exception ex) { Bootstrap.Log("植物模板枚举异常: " + ex.Message); }
        sb.Append(']');
        return sb.ToString();
    }

    static string EscapeJson(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}

public sealed class CustomPlantDef
{
    public string Name = "";
    public string Template = "";
    public int Cost = 125;
    public double Cooldown = 7.5;
    public double Hp = 300;
    public CustomAttackDef Attack = new();
    public CustomFrameDef Frame = new();
    public PassiveDef Passive = new();   
    public double Scale = 1.0;
    public string Dir = "";

    
    
    
    
    public string Scene = "";
}

public sealed class CustomAttackDef
{
    public double Damage = 40;
    public double Interval = 1.5;
    public double Range = 2000;
    public string Bullet = "Pea";
    public string Targets = "single";
    public int SunAmount = 25;
}

public sealed class CustomFrameDef
{
    public string Idle = "idle.png";
    public string Attack = "attack.png";
}


public sealed class AttackFxController : Godot.Node
{
    public Godot.Texture2D IdleTex;
    public Godot.Texture2D AttackTex;
    public CustomPlantDef Def;
    public System.Collections.Generic.List<Godot.Sprite2D> Sprites = new();
    public double AttackTimer;
    public double JitterTimer;
    public bool HasAttack;
    public double AttackCheckCooldown;

    public override void _Process(double delta)
    {
        if (Def == null || Sprites.Count == 0) return;
        AttackCheckCooldown -= delta;
        if (AttackCheckCooldown <= 0)
        {
            AttackCheckCooldown = 0.05;
            if (DetectFire())
            {
                if (HasAttack) { AttackTimer = 0.15; JitterTimer = 0.0; }
                else JitterTimer = 0.2;
            }
        }
        if (AttackTimer > 0)
        {
            AttackTimer -= delta;
            SetAllTex(AttackTex ?? IdleTex);
            if (AttackTimer <= 0) SetAllTex(IdleTex);
        }
        if (JitterTimer > 0)
        {
            JitterTimer -= delta;
            double ph = JitterTimer * 40.0;
            foreach (var s in Sprites)
                s.Scale = new Godot.Vector2((float)(Def.Scale * (1.0 + 0.15 * System.Math.Sin(ph))), (float)(Def.Scale * (1.0 - 0.15 * System.Math.Sin(ph))));
            if (JitterTimer <= 0)
                foreach (var s in Sprites) s.Scale = new Godot.Vector2((float)Def.Scale, (float)Def.Scale);
        }
    }

    bool DetectFire()
    {
        try
        {
            var parent = GetParent();
            if (parent == null) return false;
            foreach (var child in parent.GetChildren())
            {
                var t = child.GetType();
                if (!t.Name.Contains("FireComponent")) continue;
                var f = t.GetField("timer", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f == null) continue;
                var v = f.GetValue(child);
                double tv = v is float fv ? fv : (v is double dv ? dv : 0);
                if (tv <= 0.01) return true;
            }
        }
        catch { }
        return false;
    }

    void SetAllTex(Godot.Texture2D tex)
    {
        if (tex == null) return;
        
        foreach (var s in Sprites)
        {
            s.Texture = tex;
            s.Scale = new Godot.Vector2((float)Def.Scale, (float)Def.Scale);
        }
    }

    public override void _ExitTree()
    {
        if (IdleTex != null) SetAllTex(IdleTex);
        base._ExitTree();
    }
}
