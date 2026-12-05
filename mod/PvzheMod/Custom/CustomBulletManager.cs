using System;
using System.Collections.Generic;
using System.Text;
using System.Reflection;

namespace PvzheMod;











public sealed class CustomBulletManager
{
    
    static readonly Dictionary<string, object> _bullets = new();

    
    static readonly Dictionary<string, CustomBulletDef> _bulletDefs = new();

    
    static readonly HashSet<string> _probeLogged = new();

    

    
    public static string CustomBulletLoad(string file)
    {
        try
        {
            if (!Godot.FileAccess.FileExists(file)) return "err:no-file";
            var fa = Godot.FileAccess.Open(file, Godot.FileAccess.ModeFlags.Read);
            if (fa == null) { Bootstrap.Log("自制子弹 Load: 无法打开 " + file); return "err:bad-config"; }
            string text = fa.GetAsText();
            fa.Close();
            var def = ParseBulletDef(text);
            if (def == null || string.IsNullOrWhiteSpace(def.Name)) return "err:bad-config";
            def.Dir = GetDirOf(file);
            if (!RegisterBullet(def)) return "err:register-fail";
            _bulletDefs[def.Name] = def;
            return "ok";
        }
        catch (Exception ex) { Bootstrap.Log("自制子弹 Load 异常: " + ex.Message); return "err:bad-config"; }
    }

    
    public static string CustomBulletList()
    {
        var sb = new StringBuilder("[");
        bool first = true;
        foreach (var kv in _bulletDefs)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append("{\"name\":\"").Append(kv.Key)
              .Append("\",\"template\":\"").Append(kv.Value.Template)
              .Append("\",\"damage\":").Append(kv.Value.Damage).Append('}');
        }
        sb.Append(']');
        return sb.ToString();
    }

    
    public static string CustomBulletRemove(string name)
    {
        bool removed = _bullets.Remove(name) | _bulletDefs.Remove(name);   
        GameCheats.UnregisterProjectileKey(name);
        return removed ? "ok" : "err:not-found";
    }

    
    public static System.Collections.Generic.List<string> LoadedNames()
    {
        return new System.Collections.Generic.List<string>(_bulletDefs.Keys);
    }

    

    
    public static bool RegisterBullet(CustomBulletDef def)
    {
        try
        {
            if (def == null || string.IsNullOrWhiteSpace(def.Name)) return false;
            
            var src = LoadTemplateProjectile(def.Template);
            if (src == null) { Bootstrap.Log("自制子弹: 模板为空 " + def.Template); return false; }
            var cfg = DuplicateProjectile(src);
            if (cfg == null) { Bootstrap.Log("自制子弹: 克隆失败"); return false; }
            
            bool bd = SetNum(cfg, "baseDamage", def.Damage);
            bool sp = SetNum(cfg, "speed", def.Speed);
            bool pn = SetNum(cfg, "penetrateNum", def.Penetrate);
            bool sa = SetStr(cfg, "splatAudio", def.Audio);
            ApplyBulletScale(cfg, def);
            ApplyBulletSplat(cfg, def);   
            
            ApplyBulletTexture(cfg, def);
            
            ApplyBulletEffect(cfg, def);
            
            GameCheats.RegisterProjectileKey(def.Name);
            _bullets[def.Name] = cfg;
            
            CustomProjectManager.ApplyCardIcon(def.Dir, cfg);
            Bootstrap.Log("自制子弹已注册: " + def.Name + " 模板=" + def.Template + " 伤害=" + def.Damage
                + " [baseDamage=" + (bd ? "命中" : "无") + " speed=" + (sp ? "命中" : "无")
                + " penetrateNum=" + (pn ? "命中" : "无") + " splatAudio=" + (sa ? "命中" : "无") + "]");
            return true;
        }
        catch (Exception ex) { Bootstrap.Log("自制子弹注册异常: " + ex.Message); return false; }
    }

    

    
    
    
    static object LoadTemplateProjectile(string name)
    {
        try
        {
            if (string.IsNullOrEmpty(name)) return null;
            
            var tdm = FindType("TowerDefenseManager");
            if (tdm != null)
            {
                var m = tdm.GetMethod("GetProjectileConfig", new Type[] { typeof(string) });
                if (m != null)
                {
                    try { var r = m.Invoke(null, new object[] { name }); if (r != null) return r; } catch { }
                }
            }
            
            var rmType = FindType("ResourceManager");
            if (rmType == null) return null;
            var pr = rmType.GetField("PROJECTILE_RESOURCE", BindingFlags.NonPublic | BindingFlags.Static);
            var json = pr != null ? pr.GetValue(null) : null;
            if (json == null) return null;
            var dataP = json.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var data = dataP != null ? dataP.GetValue(json) : null;
            if (data is System.Collections.IDictionary d && d.Contains(name))
            {
                object v = null;
                try { v = d[name]; } catch { }
                string path = v as string;
                if (string.IsNullOrEmpty(path) && v != null) { try { path = v.ToString(); } catch { } }
                if (!string.IsNullOrEmpty(path))
                    return Godot.ResourceLoader.Load(path);
            }
        }
        catch (Exception ex) { Bootstrap.Log("自制子弹 模板加载异常: " + ex.Message); }
        return null;
    }

    
    static object DuplicateProjectile(object cfg)
    {
        try
        {
            var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
            if (dm != null) return dm.Invoke(cfg, new object[] { true });
        }
        catch { }
        return null;
    }

    

    
    static bool SetNum(object obj, string field, double val)
    {
        try
        {
            var f = FindField(obj, field);
            if (f == null) return false;
            if (f.FieldType == typeof(double)) { f.SetValue(obj, val); return true; }
            if (f.FieldType == typeof(float))  { f.SetValue(obj, (float)val); return true; }
            if (f.FieldType == typeof(int))    { f.SetValue(obj, (int)val); return true; }
            return false;
        }
        catch { return false; }
    }

    
    static bool SetStr(object obj, string field, string val)
    {
        try
        {
            var f = FindField(obj, field);
            if (f == null) return false;
            if (f.FieldType == typeof(string)) { f.SetValue(obj, val); return true; }
            return false;
        }
        catch { return false; }
    }

    
    static FieldInfo FindField(object obj, string field)
    {
        var t = obj.GetType();
        foreach (var name in new[] { field, "_" + field })
        {
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null) return f;
        }
        return null;
    }

    
    static object GetMember(object obj, string name)
    {
        try
        {
            var f = FindField(obj, name);
            if (f != null) return f.GetValue(obj);
            var p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (p != null) { try { return p.GetValue(obj); } catch { } }
        }
        catch { }
        return null;
    }

    
    static void ApplyBulletScale(object cfg, CustomBulletDef def)
    {
        try
        {
            var f = FindField(cfg, "scale");
            if (f == null) return;
            if (f.FieldType == typeof(Godot.Vector2)) f.SetValue(cfg, new Godot.Vector2((float)def.Scale, (float)def.Scale));
            else if (f.FieldType == typeof(Godot.Vector2?)) f.SetValue(cfg, new Godot.Vector2((float)def.Scale, (float)def.Scale));
        }
        catch { }
    }

    

    
    static Godot.Texture2D LoadTex(string dir, string file)
    {
        try
        {
            var p = dir.Length == 0 ? file : dir + "/" + file;
            if (!Godot.FileAccess.FileExists(p)) return null;
            var img = new Godot.Image();
            var err = img.Load(p);   
            if (err != Godot.Error.Ok) { Bootstrap.Log("自制子弹: 图片加载失败 " + p + " " + err); return null; }
            return Godot.ImageTexture.CreateFromImage(img);
        }
        catch (Exception ex) { Bootstrap.Log("自制子弹: 贴图异常 " + ex.Message); return null; }
    }

    
    static void ApplyBulletTexture(object cfg, CustomBulletDef def)
    {
        try
        {
            if (string.IsNullOrEmpty(def.Dir)) { Bootstrap.Log("自制子弹: 无 Dir（换图跳过）"); return; }
            var tex = LoadTex(def.Dir, "bullet.png");
            if (tex == null) { Bootstrap.Log("自制子弹: 子弹图缺失 " + def.Dir + "/bullet.png"); return; }
            if (!(GetMember(cfg, "projectileScene") is Godot.PackedScene packed))
            {
                Bootstrap.Log("自制子弹: 无 projectileScene（换图跳过）");
                return;
            }
            var root = packed.Instantiate();
            ReplaceSpriteTextures(root, tex, (float)def.Scale);
            root.QueueFree();
        }
        catch (Exception ex) { Bootstrap.Log("自制子弹 换图异常: " + ex.Message); }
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
                TrySetTextureByReflection(child, tex, new Godot.Vector2(scale, scale));
            }
            ReplaceSpriteTextures(child, tex, scale);
        }
    }

    
    static void TrySetTextureByReflection(object node, Godot.Texture2D tex, Godot.Vector2 scale)
    {
        try
        {
            var t = node.GetType();
            if (!t.Name.Contains("Sprite")) return;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            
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

    

    
    
    
    
    
    
    
    static void ApplyBulletEffect(object cfg, CustomBulletDef def)
    {
        try
        {
            string fx = string.IsNullOrEmpty(def.Effect) ? "none" : def.Effect.ToLowerInvariant();
            switch (fx)
            {
                case "burn":
                case "freeze":
                case "stun":
                {
                    bool hasBuffList = FindField(cfg, "buffList") != null;
                    bool setFlags = SetNum(cfg, "damageFlags", def.EffectValue);
                    ProbeBulletFieldsOnce(cfg, def.Template);
                    Bootstrap.Log("自制子弹: 效果 " + fx + " 挂接尝试 buffList=" + (hasBuffList ? "命中" : "无")
                        + " damageFlags=" + (setFlags ? "命中" : "无/失败") + "（buffList 为资源数组时需运行时探测更新）");
                    break;
                }
                case "explode":
                {
                    bool p = SetNum(cfg, "hitPesontage", def.EffectValue);
                    bool r = SetNum(cfg, "rangeSize", def.EffectValue);   
                    bool f = SetNum(cfg, "damageFlags", def.EffectValue);
                    ProbeBulletFieldsOnce(cfg, def.Template);
                    Bootstrap.Log("自制子弹: explode 范围 hitPesontage=" + (p ? "命中" : "无/失败")
                        + " rangeSize=" + (r ? "命中" : "无/失败") + " damageFlags=" + (f ? "命中" : "无/失败"));
                    break;
                }
                case "split":
                    Bootstrap.Log("自制子弹: split 分裂效果=已知限制(未实现)");
                    break;
                default:
                    break;   
            }
        }
        catch (Exception ex) { Bootstrap.Log("自制子弹 效果异常: " + ex.Message); }
    }

    
    static void ProbeBulletFieldsOnce(object cfg, string template)
    {
        try
        {
            var key = template + "|" + cfg.GetType().Name;
            if (!_probeLogged.Add(key)) return;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var names = new List<string>();
            foreach (var f in cfg.GetType().GetFields(flags))
            {
                if (names.Count >= 40) break;
                names.Add(f.Name);
            }
            Bootstrap.Log("自制子弹探测: [" + template + ":" + cfg.GetType().Name + "] " + string.Join(",", names));
        }
        catch { }
    }
    

    
    
    
    
    
    static void ApplyBulletSplat(object cfg, CustomBulletDef def)
    {
        try
        {
            string sp = string.IsNullOrEmpty(def.Splat) ? "none" : def.Splat.ToLowerInvariant();
            bool st = false;
            if (sp != "none")
                st = SetStr(cfg, "splatSceneType", def.Splat);   
            bool sc = false;
            string path = SplatScenePath(sp);
            if (!string.IsNullOrEmpty(path))
            {
                var packed = Godot.ResourceLoader.Load(path) as Godot.PackedScene;
                if (packed != null) sc = SetScene(cfg, "splatScene", packed);
            }
            if (sp != "none" || !string.IsNullOrEmpty(path))
                Bootstrap.Log("自制子弹: splat=" + sp + " splatSceneType=" + (st ? "命中" : "无") + " splatScene=" + (sc ? "命中" : "无/失败"));
        }
        catch (Exception ex) { Bootstrap.Log("自制子弹 splat 异常: " + ex.Message); }
    }

    
    static string SplatScenePath(string sp)
    {
        switch (sp)
        {
            case "fire":    return "res://Prefab/Particles/Splats/FireSplats/FireSplats.tscn";
            case "freeze":  return "res://Prefab/Particles/Splats/SnowPeaSplats/SnowPeaSplats.tscn";
            case "explode": return "res://Prefab/Particles/Splats/PeaBombSplats/PeaBombSplats.tscn";
            default:        return null;   
        }
    }

    
    static bool SetScene(object obj, string field, Godot.PackedScene val)
    {
        try
        {
            var f = FindField(obj, field);
            if (f == null) return false;
            if (typeof(Godot.PackedScene).IsAssignableFrom(f.FieldType)) { f.SetValue(obj, val); return true; }
        }
        catch { }
        return false;
    }
    

    static CustomBulletDef ParseBulletDef(string text)
    {
        try
        {
            var v = Godot.Json.ParseString(text);
            if (v.VariantType != Godot.Variant.Type.Dictionary) return null;
            var d = v.AsGodotDictionary();
            if (!TryGetStr(d, "name", out string name)) return null;
            var def = new CustomBulletDef
            {
                Name = name,
                Template = GetStr(d, "template", "Pea"),
                Damage = GetNum(d, "damage", 40),
                Speed = GetNum(d, "speed", 600),
                Range = GetNum(d, "range", 2000),
                Penetrate = (int)GetNum(d, "penetrate", 0),
                Scale = GetNum(d, "scale", 1.0),
                Effect = GetStr(d, "effect", "none"),
                EffectValue = GetNum(d, "effectValue", 2.0),
                Audio = GetStr(d, "audio", "Ignite"),
                Splat = GetStr(d, "splat", "none"),
            };
            return def;
        }
        catch { return null; }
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
}


public sealed class CustomBulletDef
{
    public string Name = "";        
    public string Template = "Pea"; 
    public double Damage = 40;      
    public double Speed = 600;      
    public double Range = 2000;     
    public int Penetrate = 0;       
    public double Scale = 1.0;      
    public string Effect = "none";  
    public double EffectValue = 2.0;
    public string Audio = "Ignite"; 
    public string Splat = "none";  
    public string Dir = "";
}
