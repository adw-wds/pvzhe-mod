using System;
using System.Collections.Generic;
using System.Text;

namespace PvzheMod;







public static class CustomCardManager
{
    
    static readonly Dictionary<string, CustomCardDef> _cards = new();

    

    
    public static string Load(string file)
    {
        try
        {
            if (!Godot.FileAccess.FileExists(file)) return "err:no-file";
            var fa = Godot.FileAccess.Open(file, Godot.FileAccess.ModeFlags.Read);
            if (fa == null) { Bootstrap.Log("自定义卡牌 Load: 无法打开 " + file); return "err:bad-config"; }
            string text = fa.GetAsText();
            fa.Close();
            var def = ParseCardDef(text);
            if (def == null || string.IsNullOrWhiteSpace(def.Name)) return "err:bad-config";
            def.Dir = GetDirOf(file);
            _cards[def.Name] = def;
            
            CustomProjectManager.ApplyCardIcon(def.Dir, def);
            Bootstrap.Log("自定义卡牌已加载: " + def.Name + " 费用=" + def.Cost + " 冷却=" + def.Cooldown
                + " 图鉴名=" + def.DisplayName);
            return "ok";
        }
        catch (Exception ex) { Bootstrap.Log("自定义卡牌 Load 异常: " + ex.Message); return "err:bad-config"; }
    }

    
    public static string List()
    {
        var sb = new StringBuilder("[");
        bool first = true;
        foreach (var kv in _cards)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append("{\"name\":\"").Append(kv.Key)
              .Append("\",\"cost\":").Append(kv.Value.Cost)
              .Append(",\"cooldown\":").Append(kv.Value.Cooldown)
              .Append(",\"displayName\":\"").Append(Escape(kv.Value.DisplayName)).Append('"').Append('}');
        }
        sb.Append(']');
        return sb.ToString();
    }

    
    public static string Remove(string name)
    {
        return _cards.Remove(name) ? "ok" : "err:not-found";
    }

    
    public static System.Collections.Generic.List<string> LoadedNames()
    {
        return new System.Collections.Generic.List<string>(_cards.Keys);
    }

    static string Escape(string s)
    {
        return string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    
    

    static CustomCardDef ParseCardDef(string text)
    {
        try
        {
            var v = Godot.Json.ParseString(text);
            if (v.VariantType != Godot.Variant.Type.Dictionary) return null;
            var d = v.AsGodotDictionary();
            if (!TryGetStr(d, "name", out string name)) return null;
            var def = new CustomCardDef
            {
                Name = name,
                Cost = (int)GetNum(d, "cost", 125),
                Cooldown = GetNum(d, "cooldown", 7.5),
                DisplayName = GetStr(d, "displayName", name),
                Desc = GetStr(d, "desc", ""),
            };
            
            var cd = GetDict(d, "card");
            if (cd != null)
            {
                def.Cost = (int)GetNum(cd, "cost", def.Cost);
                def.Cooldown = GetNum(cd, "cooldown", def.Cooldown);
                def.DisplayName = GetStr(cd, "displayName", def.DisplayName);
            }
            var fd = GetDict(d, "frame");
            if (fd != null)
            {
                def.Frame.Idle = GetStr(fd, "idle", "idle.png");
                def.Frame.Attack = GetStr(fd, "attack", "attack.png");
            }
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


public sealed class CustomCardDef
{
    public string Name = "";
    public int Cost = 125;
    public double Cooldown = 7.5;
    public string DisplayName = "";   
    public string Desc = "";          
    public string Dir = "";
    public Godot.Texture2D cardIcon = null;   
    public CustomFrameDef Frame = new();
}
