using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 图标分帧导出（游戏内渲染卡牌图标截图，每帧 2 张）=====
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
        static int _iconOk;
        static int _iconSaved;

        static void _iconFail(string why, string id)
        {
            if (_iconOk == 0 && _iconIdx <= 6) Bootstrap.Log("图标导出: 跳过 " + id + " -> " + why);
        }

        public static bool IsIconExporting() { return _iconExporting; }
        public static int GetIconExportProgress() { return _iconQueue == null ? 0 : _iconIdx; }
        public static int GetIconExportTotal() { return _iconQueue == null ? 0 : _iconQueue.Count; }
        public static string GetIconDir() { return GetLevelMakerDir() + "\\icons"; }

        /// <summary>卡图导出状态（WPF 刷物页直接读这个目录里的 &lt;id&gt;.png）。</summary>
        public static string GetIconInfoJson()
        {
            string dir = GetIconDir();
            int count = 0;
            try
            {
                if (System.IO.Directory.Exists(dir))
                {
                    // ★ 合并进主程序集后，带通配符的 GetFiles(2 参) 会 MissingMethod（.NET9），只能用 1 参重载自己过滤
                    var files = System.IO.Directory.GetFiles(dir);
                    for (int i = 0; i < files.Length; i++)
                        if (files[i].EndsWith(".png", StringComparison.OrdinalIgnoreCase)) count++;
                }
            }
            catch { }
            string esc = dir.Replace("\\", "\\\\").Replace("\"", "\\\"");
            return "{\"dir\":\"" + esc + "\",\"exporting\":" + (_iconExporting ? "true" : "false") +
                   ",\"progress\":" + GetIconExportProgress() + ",\"total\":" + GetIconExportTotal() +
                   ",\"count\":" + count + "}";
        }

        public static void StartIconExport()
        {
            try
            {
                if (_iconExporting) return;
                string iconsDir = GetLevelMakerDir() + "\\icons";
                try { System.IO.Directory.CreateDirectory(iconsDir); } catch (System.Exception ex) { Bootstrap.Log("图标导出: 建目录失败 " + iconsDir + " : " + ex.Message); }
                _iconQueue = new System.Collections.Generic.List<string>();
                foreach (var id in GetPacketIds(true)) if (!string.IsNullOrEmpty(id)) _iconQueue.Add(id);
                foreach (var id in GetPacketIds(false)) if (!string.IsNullOrEmpty(id)) _iconQueue.Add(id);
                _iconIdx = 0;
                _iconOk = 0;
                _iconSaved = 0;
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
                // 处理已渲染 >=3 帧的 job（截图保存 + 释放）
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
                // 创建新 job（每帧 2 张）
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
                    Bootstrap.Log("图标导出: 完成 queue=" + _iconQueue.Count + " jobs=" + _iconOk + " saved=" + _iconSaved);
                }
            }
            catch { }
        }

        static void CreateIconJob(string id, SceneTree tree)
        {
            var cfg = GetConfig(id);
            if (cfg == null) { _iconFail("cfg==null", id); return; }
            var t = FindType("TowerDefenseManager");
            if (t == null) { _iconFail("no TowerDefenseManager", id); return; }
            // ★ 真实签名（mdump 取证）: static AdobeAnimateSprite GetPacketSprite(TowerDefensePacketConfig, Boolean)
            //   之前按 (cfg.GetType()) 单参查找永远匹配不到 → 694 张全是 "no GetPacketSprite"，一张都没导出。
            System.Reflection.MethodInfo m = FindMethodExact(t, "GetPacketSprite", new Type[] { cfg.GetType(), typeof(bool) });
            if (m == null)
            {
                foreach (var cand in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
                {
                    if (cand.Name != "GetPacketSprite") continue;
                    var ps = cand.GetParameters();
                    if (ps.Length == 2 && ps[1].ParameterType == typeof(bool)) { m = cand; break; }
                }
            }
            if (m == null) { _iconFail("no GetPacketSprite", id); return; }
            object sprite = null;
            try { sprite = m.Invoke(null, new object[] { cfg, false }); } catch (System.Exception ex) { _iconFail("invoke:" + ex.Message, id); return; }
            if (!(sprite is Godot.Node2D n2)) { _iconFail("sprite=" + (sprite == null ? "null" : sprite.GetType().Name), id); return; }
            _iconOk++;
            // 卡牌图标渲染配置：SubViewport 离屏截图必须 CPU pose 渲染（卡牌节点同款配置）
            try
            {
                // 播放卡牌图标动画剪辑（packetAnimeClip=BodyIdle），否则 sprite 空白
                var clip = FindPropOrFieldVal(cfg, "packetAnimeClip");
                if (clip is string cs && !string.IsNullOrEmpty(cs))
                {
                    var sm = n2.GetType().GetMethod("SetClip", new Type[] { typeof(string) });
                    if (sm != null) sm.Invoke(n2, new object[] { cs });
                }
                var sc = FindPropOrFieldVal(cfg, "packetAnimeScale");
                var flip = FindPropOrFieldVal(cfg, "packetFlip");
                // ★ 卡槽里的小图（~44px）截出来太小，放大 2 倍再截，导出图才够清晰
                if (sc is Godot.Vector2 sv) n2.Scale = sv * 2f;
                if (flip is bool fb && fb) n2.Scale = new Godot.Vector2(-n2.Scale.X, n2.Scale.Y);
                SetPropOrField(n2, "forceCpuPoseRender", true);
                SetPropOrField(n2, "keepRenderSubmittedWhenPaused", true);
                SetPropOrField(n2, "forceLocalRender", true);
                SetPropOrField(n2, "ProcessMode", Godot.Node.ProcessModeEnum.Always);
            }
            catch { }
            // SubViewport 离屏渲染截图（大一点，裁剪后居中）
            var vp = new Godot.SubViewport();
            vp.Size = new Godot.Vector2I(256, 256);
            vp.RenderTargetUpdateMode = Godot.SubViewport.UpdateMode.Always;
            vp.TransparentBg = true;
            vp.AddChild(n2);
            tree.Root.AddChild(vp);
            string iconsDir = GetLevelMakerDir() + "\\icons";
            _iconJobs.Add(new IconJob { vp = vp, path = iconsDir + "\\" + SafeFileId(id) + ".png", frame = 0 });
        }

        /// <summary>把卡 id 转成安全文件名（避免 / : * 等字符导致写盘失败）。</summary>
        public static string SafeFileId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "_";
            var sb = new System.Text.StringBuilder(id.Length);
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (c < 32 || c == '\\' || c == '/' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|') sb.Append('_');
                else sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>图标截图：裁剪到非透明内容并居中到 160×160 透明画布。</summary>
        static void SaveIconCentered(Godot.Image img, string path)
        {
            try
            {
                var used = img.GetUsedRect();
                Godot.Image src = img;
                if (used.Size.X >= 2 && used.Size.Y >= 2) src = img.GetRegion(used);
                int cw = src.GetWidth(), ch = src.GetHeight();
                // ★ 统一缩放到 150 以内（小的也要放大），否则卡图在 UI 里只有指甲盖大
                if (cw > 1 && ch > 1)
                {
                    float sc = 150f / Mathf.Max(cw, ch);
                    if (Mathf.Abs(sc - 1f) > 0.02f)
                    {
                        src.Resize(Mathf.Max(1, (int)(cw * sc)), Mathf.Max(1, (int)(ch * sc)), Godot.Image.Interpolation.Bilinear);
                        cw = src.GetWidth(); ch = src.GetHeight();
                    }
                }
                var canvas = Godot.Image.CreateEmpty(160, 160, false, Godot.Image.Format.Rgba8);
                canvas.Fill(new Godot.Color(0, 0, 0, 0));
                canvas.BlendRect(src, new Godot.Rect2I(0, 0, cw, ch), new Godot.Vector2I((160 - cw) / 2, (160 - ch) / 2));
                var err = canvas.SavePng(path);
                if (err != Godot.Error.Ok) Bootstrap.Log("图标导出: 保存失败 " + path + " err=" + err);
                else _iconSaved++;
            }
            catch (System.Exception ex)
            {
                Bootstrap.Log("图标导出: 保存异常 " + path + " " + ex.Message);
                try { img.SavePng(path); } catch { }
            }
        }

        /// <summary>取卡显示名，若为翻译 key 则用游戏翻译系统转中文（供导出图鉴数据）。</summary>
        public static string GetPacketDisplayNameZh(string id)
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

        /// <summary>单张卡导出 JSON（id/中文名/卡层属性 cost/cooldown）。</summary>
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
                    // 角色配置兜底（override 未设置时用角色真实属性）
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

        /// <summary>Godot FileAccess 读取所有行（规避 AOT 裁剪导致 System.IO.File.ReadAllLines 不可用）。</summary>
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

        /// <summary>手写找最后分隔符（AOT 下 System.String.LastIndexOfAny 被裁剪不可用）。</summary>
        static int LastSlashIdx(string s)
        {
            int idx = -1;
            for (int i = 0; i < s.Length; i++) if (s[i] == '\\' || s[i] == '/') idx = i;
            return idx;
        }
        /// <summary>手写找最后字符（AOT 保险，避免 LastIndexOf(char) 被裁）。</summary>
        static int LastCharIdx(string s, char c)
        {
            int idx = -1;
            for (int i = 0; i < s.Length; i++) if (s[i] == c) idx = i;
            return idx;
        }
        /// <summary>把路径统一为反斜杠（Godot DirAccess 对混合斜杠可能打不开目录）。</summary>
        static string ReplaceChars(string s, char from, char to)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++) sb.Append(s[i] == from ? to : s[i]);
            return sb.ToString();
        }

        /// <summary>取文件名（去目录去扩展名）。</summary>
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
        /// <summary>关卡库目录（游戏 exe 目录/levels/）。</summary>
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

        /// <summary>列出关卡库（levels/*.pvzlevel）绝对路径，供「关卡栏」显示。</summary>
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

        /// <summary>复制关卡文件到关卡库（levels/），供「关卡栏」显示。</summary>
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
