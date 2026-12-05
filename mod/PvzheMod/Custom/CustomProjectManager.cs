using System;

namespace PvzheMod;







public static class CustomProjectManager
{
    
    
    
    public const string LegacyBaseDir = "CHANGE_ME_PROJECT_DIR";

    
    public const string RootMarkerName = "pvzmod_content.txt";

    
    public const string RootFolderName = "PvzModContent";

    static string _root;

    
    
    
    
    
    
    
    
    
    
    public static string BaseDir
    {
        get
        {
            if (_root == null) _root = ResolveRoot();
            return _root;
        }
    }

    static string ResolveRoot()
    {
        try
        {
            var exeDir = GetExeDir();
            if (!string.IsNullOrEmpty(exeDir))
            {
                
                var marker = exeDir + "\\" + RootMarkerName;
                if (Godot.FileAccess.FileExists(marker))
                {
                    try
                    {
                        var text = Godot.FileAccess.GetFileAsString(marker);
                        if (text != null)
                        {
                            text = text.Replace("\r", "").Replace("\n", "").Trim();
                            if (text.Length > 0 && text.IndexOf(':') == 1) return text.TrimEnd('\\', '/');
                        }
                    }
                    catch { }
                }

                
                var beside = exeDir + "\\" + RootFolderName;
                if (Godot.DirAccess.DirExistsAbsolute(beside)) return beside;
            }
        }
        catch { }

        
        return LegacyBaseDir;
    }

    
    static string GetExeDir()
    {
        try
        {
            var p = Godot.OS.GetExecutablePath();
            if (string.IsNullOrEmpty(p)) return null;
            p = p.Replace('/', '\\');
            var i = p.LastIndexOf('\\');
            return i > 0 ? p.Substring(0, i) : null;
        }
        catch { return null; }
    }

    
    public static string GetTypeDir(string type)
    {
        switch (type)
        {
            case "plant":
                
                if (Godot.DirAccess.DirExistsAbsolute(BaseDir + "\\custom_plants"))
                    return BaseDir + "\\custom_plants";
                return BaseDir + "\\custom_projects\\plant";
            case "zombie":
                return BaseDir + "\\custom_projects\\zombie";
            case "bullet":
                return BaseDir + "\\custom_projects\\bullet";
            case "card":
                return BaseDir + "\\custom_projects\\card";
            default:
                return BaseDir + "\\custom_projects\\" + type;
        }
    }

    
    public static string ResolveProjectPath(string type, string name)
    {
        return GetTypeDir(type) + "\\" + name + "\\config.json";
    }

    

    
    public static string Load(string type, string file)
    {
        switch (type)
        {
            case "plant": return CustomPlantManager.Load(file);
            case "bullet": return CustomBulletManager.CustomBulletLoad(file);
            case "zombie": return CustomZombieManager.Load(file);
            case "card": return CustomCardManager.Load(file);
            default: return "err:bad-type";
        }
    }

    
    public static string List(string type)
    {
        switch (type)
        {
            case "plant": return CustomPlantManager.ListJson();
            case "bullet": return CustomBulletManager.CustomBulletList();
            case "zombie": return CustomZombieManager.List();
            case "card": return CustomCardManager.List();
            default: return "[]";
        }
    }

    
    public static string Remove(string type, string name)
    {
        switch (type)
        {
            case "plant": return CustomPlantManager.Remove(name);
            case "bullet": return CustomBulletManager.CustomBulletRemove(name);
            case "zombie": return CustomZombieManager.Remove(name);
            case "card": return CustomCardManager.Remove(name);
            default: return "err:bad-type";
        }
    }

    
    public static string AutoLoadAll()
    {
        int ok = 0, fail = 0;
        
        
        Bootstrap.Log("自定义项目 内容根: " + BaseDir);

        var types = new[] { "plant", "zombie", "bullet", "card" };
        foreach (var type in types)
        {
            var dir = GetTypeDir(type);
            if (!Godot.DirAccess.DirExistsAbsolute(dir)) continue;
            var d = Godot.DirAccess.Open(dir);
            if (d == null) continue;
            var dirs = d.GetDirectories();
            for (int i = 0; i < dirs.Length; i++)
            {
                var cfg = dir + "/" + dirs[i] + "/config.json";
                if (!Godot.FileAccess.FileExists(cfg)) continue;
                var r = Load(type, cfg);
                if (r == "ok") ok++;
                else
                {
                    fail++;
                    
                    
                    Bootstrap.Log("自定义项目 加载失败: " + type + "/" + dirs[i] + " -> " + r);
                }
            }
        }
        Bootstrap.Log("自定义项目 自动加载: 成功 " + ok + " 失败 " + fail);
        return ok + "/" + fail;
    }

    

    
    public static void ApplyCardIcon(string dir, object cfg)
    {
        try
        {
            var iconPath = dir + "/icon.png";
            if (!Godot.FileAccess.FileExists(iconPath)) return;
            var img = new Godot.Image();
            if (img.Load(iconPath) != Godot.Error.Ok) return;
            var tex = Godot.ImageTexture.CreateFromImage(img);
            
            SetTextureField(cfg, tex);
            Bootstrap.Log("自定义项目 卡牌图标应用: " + dir);
        }
        catch (Exception ex) { Bootstrap.Log("自定义项目 卡牌图标异常: " + ex.Message); }
    }

    
    static void SetTextureField(object obj, Godot.Texture2D tex)
    {
        foreach (var n in new[] { "icon", "packetIcon", "texture", "_icon", "cardIcon" })
        {
            var f = obj.GetType().GetField(n, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null && (f.FieldType == typeof(Godot.Texture2D) || f.FieldType.IsAssignableFrom(typeof(Godot.Texture2D))))
            { f.SetValue(obj, tex); return; }
        }
    }
}
