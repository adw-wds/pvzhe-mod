using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        class IconJob
        {
            public Godot.SubViewport vp;
            public string path;
            public int frame;
        }
        static System.Collections.Generic.List<string> _iconQueue;
        static System.Collections.Generic.List<IconJob> _iconJobs;
        static int _iconIdx;
        static bool _iconExporting;

        public static bool IsIconExporting() { return _iconExporting; }
        public static int GetIconExportProgress() { return _iconQueue == null ? 0 : _iconIdx; }
        public static int GetIconExportTotal() { return _iconQueue == null ? 0 : _iconQueue.Count; }

        static void StartIconExport()
        {
            try
            {
                string iconsDir = GetLevelMakerDir() + "\\icons";
                Godot.DirAccess.MakeDirAbsolute(iconsDir);
                _iconQueue = new System.Collections.Generic.List<string>();
                foreach (var id in GetPacketIds(true)) if (!string.IsNullOrEmpty(id)) _iconQueue.Add(id);
                foreach (var id in GetPacketIds(false)) if (!string.IsNullOrEmpty(id)) _iconQueue.Add(id);
                _iconIdx = 0;
                _iconJobs = new System.Collections.Generic.List<IconJob>();
                _iconExporting = true;
                Bootstrap.Log("图标导出: 开始 " + _iconQueue.Count + " 张");
            }
            catch (System.Exception ex) { Bootstrap.Log("图标导出启动异常: " + ex.Message); _iconExporting = false; }
        }

        static void TickIconExport(Node root)
        {
            if (!_iconExporting) return;
            try
            {
                var tree = root != null ? root.GetTree() : null;
                
                for (int i = _iconJobs.Count - 1; i >= 0; i--)
                {
                    var job = _iconJobs[i];
                    job.frame++;
                    if (job.frame >= 12)
                    {
                        try
                        {
                            if (GodotObject.IsInstanceValid(job.vp))
                            {
                                var img = job.vp.GetTexture().GetImage();
                                if (img != null) SaveIconCentered(img, job.path);
                            }
                        }
                        catch { }
                        if (GodotObject.IsInstanceValid(job.vp)) job.vp.QueueFree();
                        _iconJobs.RemoveAt(i);
                    }
                }
                
                if (tree != null)
                {
                    for (int k = 0; k < 2 && _iconIdx < _iconQueue.Count; k++)
                    {
                        string id = _iconQueue[_iconIdx++];
                        try { CreateIconJob(id, tree); }
                        catch (System.Exception ex) { Bootstrap.Log("图标导出 " + id + " 异常: " + ex.Message); }
                    }
                }
                if (_iconIdx >= _iconQueue.Count && _iconJobs.Count == 0)
                {
                    _iconExporting = false;
                    Bootstrap.Log("图标导出: 完成");
                }
            }
            catch { }
        }

        static void CreateIconJob(string id, SceneTree tree)
        {
            var cfg = GetConfig(id);
            if (cfg == null) return;
            var t = FindType("TowerDefenseManager");
            if (t == null) return;
            var m = FindMethodExact(t, "GetPacketSprite", new Type[] { cfg.GetType() });
            if (m == null) return;
            var sprite = m.Invoke(null, new object[] { cfg });
            if (!(sprite is Godot.Node2D n2)) return;
            
            try
            {
                
                var clip = FindPropOrFieldVal(cfg, "packetAnimeClip");
                if (clip is string cs && !string.IsNullOrEmpty(cs))
                {
                    var sm = n2.GetType().GetMethod("SetClip", new Type[] { typeof(string) });
                    if (sm != null) sm.Invoke(n2, new object[] { cs });
                }
                var sc = FindPropOrFieldVal(cfg, "packetAnimeScale");
                var flip = FindPropOrFieldVal(cfg, "packetFlip");
                if (sc is Godot.Vector2 sv) n2.Scale = sv;
                if (flip is bool fb && fb) n2.Scale = new Godot.Vector2(-n2.Scale.X, n2.Scale.Y);
                SetPropOrField(n2, "forceCpuPoseRender", true);
                SetPropOrField(n2, "keepRenderSubmittedWhenPaused", true);
                SetPropOrField(n2, "forceLocalRender", true);
                SetPropOrField(n2, "ProcessMode", Godot.Node.ProcessModeEnum.Always);
            }
            catch { }
            
            var vp = new Godot.SubViewport();
            vp.Size = new Godot.Vector2I(256, 256);
            vp.RenderTargetUpdateMode = Godot.SubViewport.UpdateMode.Always;
            vp.TransparentBg = true;
            vp.AddChild(n2);
            tree.Root.AddChild(vp);
            string iconsDir = GetLevelMakerDir() + "\\icons";
            _iconJobs.Add(new IconJob { vp = vp, path = iconsDir + "\\" + id + ".png", frame = 0 });
        }

        
        static void SaveIconCentered(Godot.Image img, string path)
        {
            try
            {
                var used = img.GetUsedRect();
                if (used.Size.X < 2 || used.Size.Y < 2) { img.SavePng(path); return; }
                
                img.Crop(used.Size.X, used.Size.Y);
                int cw = img.GetWidth(), ch = img.GetHeight();
                if (cw > 150 || ch > 150)
                {
                    float sc = Mathf.Min(150f / cw, 150f / ch);
                    img.Resize((int)(cw * sc), (int)(ch * sc), Godot.Image.Interpolation.Bilinear);
                    cw = img.GetWidth(); ch = img.GetHeight();
                }
                var canvas = Godot.Image.CreateEmpty(160, 160, false, Godot.Image.Format.Rgba8);
                canvas.Fill(new Godot.Color(0, 0, 0, 0));
                canvas.BlendRect(img, new Godot.Rect2I(0, 0, cw, ch), new Godot.Vector2I((160 - cw) / 2, (160 - ch) / 2));
                canvas.SavePng(path);
            }
            catch { try { img.SavePng(path); } catch { } }
        }

        
        static string GetPacketDisplayNameZh(string id)
        {
            try
            {
                string name = GetPacketDisplayName(id);
                if (string.IsNullOrEmpty(name) || name == id) return id;
                if (name.StartsWith("TOWERDEFENSE_") || name.Contains("_NAME"))
                {
                    var zh = Godot.TranslationServer.Translate(new Godot.StringName(name));
                    if (!string.IsNullOrEmpty(zh) && zh != name) return zh;
                }
                return name;
            }
            catch { return id; }
        }

        
        static string DumpCardJson(string id, bool plant)
        {
            try
            {
                string name = GetPacketDisplayNameZh(id);
                double cost = -1, cd = -1;
                var cfg = GetConfig(id);
                if (cfg != null)
                {
                    var v = FindPropOrFieldVal(cfg, "overrideCost");
                    if (v is int ci && ci >= 0) cost = ci; else if (v is double cd2 && cd2 >= 0) cost = cd2; else if (v is float cf2 && cf2 >= 0) cost = cf2;
                    var w = FindPropOrFieldVal(cfg, "overridePacketCooldown");
                    if (w is double cdv && cdv >= 0) cd = cdv; else if (w is float cfv && cfv >= 0) cd = cfv; else if (w is int civ && civ >= 0) cd = civ;
                    
                    var cc = FindPropOrFieldVal(cfg, "characterConfig");
                    if (cost < 0 && cc != null)
                    {
                        var cv = FindPropOrFieldVal(cc, "cost");
                        if (cv is int ci2) cost = ci2; else if (cv is double dd2) cost = dd2; else if (cv is float ff2) cost = ff2;
                    }
                    if (cd < 0 && cc != null)
                    {
                        var cw = FindPropOrFieldVal(cc, "packetCooldown");
                        if (cw is double dd3) cd = dd3; else if (cw is float ff3) cd = ff3; else if (cw is int ci3) cd = ci3;
                    }
                }
                if (cost < 0) cost = 0;
                if (cd < 0) cd = 0;
                return "{ \"id\": \"" + EscapeJson(id) + "\", \"name\": \"" + EscapeJson(name) + "\", \"cost\": " + cost.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ", \"cooldown\": " + cd.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " }";
            }
            catch { return "{ \"id\": \"" + EscapeJson(id) + "\", \"name\": \"" + EscapeJson(id) + "\", \"cost\": 0, \"cooldown\": 0 }"; }
        }

        
        static string[] ReadLinesGodot(string path)
        {
            try
            {
                using var fa = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return new string[0];
                string text = fa.GetAsText();
                return text.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
            }
            catch { return new string[0]; }
        }

        static bool GodotFileExists(string path)
        {
            try { return Godot.FileAccess.FileExists(path); } catch { return false; }
        }

        static bool WriteTextGodot(string path, string content)
        {
            try
            {
                using var fa = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
                if (fa == null) return false;
                fa.StoreString(content);
                return true;
            }
            catch { return false; }
        }

        
        static int LastSlashIdx(string s)
        {
            int idx = -1;
            for (int i = 0; i < s.Length; i++) if (s[i] == '\\' || s[i] == '/') idx = i;
            return idx;
        }
        
        static int LastCharIdx(string s, char c)
        {
            int idx = -1;
            for (int i = 0; i < s.Length; i++) if (s[i] == c) idx = i;
            return idx;
        }
        
        static string ReplaceChars(string s, char from, char to)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++) sb.Append(s[i] == from ? to : s[i]);
            return sb.ToString();
        }

        
        public static string FileNameNoExt(string path)
        {
            try
            {
                int i = LastSlashIdx(path);
                string name = i >= 0 ? path.Substring(i + 1) : path;
                int d = LastCharIdx(name, '.');
                return d > 0 ? name.Substring(0, d) : name;
            }
            catch { return path; }
        }

        static string _levelsDir;
        
        static string GetLevelsDir()
        {
            try
            {
                if (_levelsDir != null) return _levelsDir;
                string dir = "";
                try { var exe = Godot.OS.GetExecutablePath(); int si = LastSlashIdx(exe); dir = si > 0 ? exe.Substring(0, si) : ""; } catch { }
                if (string.IsNullOrEmpty(dir)) dir = Godot.ProjectSettings.GlobalizePath("user://");
                dir = ReplaceChars(dir, '/', '\\');
                if (!dir.EndsWith("\\")) dir += "\\";
                _levelsDir = dir + "levels";
                try { Godot.DirAccess.MakeDirAbsolute(_levelsDir); } catch { }
                return _levelsDir;
            }
            catch { return null; }
        }

        
        public static System.Collections.Generic.List<string> ListCustomLevels()
        {
            var list = new System.Collections.Generic.List<string>();
            try
            {
                string dir = GetLevelsDir();
                if (string.IsNullOrEmpty(dir)) return list;
                using var da = Godot.DirAccess.Open(dir);
                if (da == null) return list;
                var files = da.GetFiles();
                for (int i = 0; i < files.Length; i++)
                {
                    string f = files[i];
                    if (f.EndsWith(".pvzlevel", StringComparison.OrdinalIgnoreCase))
                        list.Add(dir + "\\" + f);
                }
                list.Sort();
            }
            catch { }
            return list;
        }

        
        public static bool ImportLevelToLibrary(string srcPath)
        {
            try
            {
                string dir = GetLevelsDir();
                if (string.IsNullOrEmpty(dir)) return false;
                string dest = dir + "\\" + FileNameNoExt(srcPath) + ".pvzlevel";
                string content = "";
                using (var fr = Godot.FileAccess.Open(srcPath, Godot.FileAccess.ModeFlags.Read))
                {
                    if (fr == null) return false;
                    content = fr.GetAsText();
                }
                using (var fw = Godot.FileAccess.Open(dest, Godot.FileAccess.ModeFlags.Write))
                {
                    if (fw == null) return false;
                    fw.StoreString(content);
                }
                Bootstrap.Log("关卡库: 已导入 " + dest);
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("关卡库导入异常: " + ex.Message); return false; }
        }

    }
}
