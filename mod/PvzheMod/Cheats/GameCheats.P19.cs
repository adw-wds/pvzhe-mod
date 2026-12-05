using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        
        

        
        public static string NetUserLevelDir(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (key.StartsWith("DailyLevel-", System.StringComparison.Ordinal)) return "user://DailyLevel";
            if (key.StartsWith("OnlineLevel-", System.StringComparison.Ordinal)) return "user://OnlineLevel";
            return "";
        }

        
        
        
        
        static bool NetSafeLevelKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (key.Length > 120) return false;
            if (key == "." || key == "..") return false;
            if (key.Contains("..")) return false;
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                if (c == '/' || c == '\\' || c == ':' || c == '*' || c == '?'
                    || c == '"' || c == '<' || c == '>' || c == '|') return false;
                if (c < 32) return false;
            }
            return true;
        }

        
        
        
        public static string NetUserLevelPath(string key)
        {
            string dir = NetUserLevelDir(key);
            if (dir.Length == 0 || !NetSafeLevelKey(key)) return "";
            string direct = dir + "/" + key + ".json";
            try
            {
                if (Godot.FileAccess.FileExists(direct)) return direct;
                var da = Godot.DirAccess.Open(dir);
                if (da != null)
                {
                    var files = da.GetFiles();
                    for (int i = 0; i < files.Length; i++)
                    {
                        string fn = files[i];
                        if (string.IsNullOrEmpty(fn)) continue;
                        if (!fn.EndsWith(".json", System.StringComparison.OrdinalIgnoreCase)) continue;
                        string baseName = fn.Substring(0, fn.Length - 5);
                        if (string.Equals(baseName, key, System.StringComparison.OrdinalIgnoreCase))
                            return dir + "/" + fn;
                    }
                }
            }
            catch { }
            return direct;   
        }

        public static bool NetHasUserLevelFile(string key)
        {
            try
            {
                string p = NetUserLevelPath(key);
                return p.Length > 0 && Godot.FileAccess.FileExists(p);
            }
            catch { return false; }
        }

        public static string NetReadUserLevelFile(string key)
        {
            try
            {
                string p = NetUserLevelPath(key);
                if (p.Length == 0 || !Godot.FileAccess.FileExists(p)) return null;
                return Godot.FileAccess.GetFileAsString(p);
            }
            catch { return null; }
        }

        
        public static bool NetWriteUserLevelFile(string key, string text)
        {
            try
            {
                string p = NetUserLevelPath(key);
                if (p.Length == 0 || string.IsNullOrEmpty(text)) return false;
                string dir = NetUserLevelDir(key);
                if (Godot.DirAccess.Open(dir) == null)
                {
                    try { Godot.DirAccess.MakeDirRecursiveAbsolute(dir); } catch { }
                }
                var fa = Godot.FileAccess.Open(p, Godot.FileAccess.ModeFlags.Write);
                if (fa == null) return false;
                fa.StoreString(text);
                fa.Close();
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("关卡文件写入异常 " + key + ": " + ex.Message); return false; }
        }

        
        static void WalkSaveKeys(Godot.Variant node, string chapter, System.Collections.Generic.List<string[]> outp)
        {
            try
            {
                if (node.VariantType == Variant.Type.Dictionary)
                {
                    var d = node.AsGodotDictionary();
                    string cur = chapter;
                    if (d.ContainsKey("Name"))
                    {
                        var nv = d["Name"];
                        if (nv.VariantType == Variant.Type.String)
                        {
                            string s = CleanLevelText(nv.AsString());
                            if (!string.IsNullOrEmpty(s)) cur = s;
                        }
                    }
                    if (d.ContainsKey("SaveKey"))
                    {
                        var sv = d["SaveKey"];
                        if (sv.VariantType == Variant.Type.String)
                        {
                            string key = sv.AsString();
                            if (!string.IsNullOrEmpty(key)) outp.Add(new string[] { key, cur, "" });
                        }
                    }
                    foreach (var k in d.Keys)
                    {
                        if (k.VariantType != Variant.Type.String) continue;
                        var v = d[k];
                        if (v.VariantType == Variant.Type.Dictionary || v.VariantType == Variant.Type.Array)
                            WalkSaveKeys(v, cur, outp);
                    }
                }
                else if (node.VariantType == Variant.Type.Array)
                {
                    var a = node.AsGodotArray();
                    for (int i = 0; i < a.Count; i++) WalkSaveKeys(a[i], chapter, outp);
                }
            }
            catch { }
        }

        
        
        public static System.Collections.Generic.List<string[]> ListLevels(string type)
        {
            var outp = new System.Collections.Generic.List<string[]>();
            try
            {
                if (type == "daily") { ListLevelsFromDir("user://DailyLevel", outp); return outp; }
                if (type == "online") { ListLevelsFromDir("user://OnlineLevel", outp); return outp; }

                string mode = "Adventure";
                if (type == "fun") mode = "MiniGames";
                else if (type == "challenge") mode = "Challenge";
                else if (type == "puzzle") mode = "Puzzle";
                else if (type == "survival") mode = "Survival";

                var fa = Godot.FileAccess.Open("res://Asset/Config/Level/LevelResource.json", Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return outp;
                string jsonText = fa.GetAsText();
                fa.Close();
                var json = new Godot.Json();
                if (json.Parse(jsonText, false) != Godot.Error.Ok) return outp;
                if (json.Data.VariantType != Variant.Type.Dictionary) return outp;
                var root = json.Data.AsGodotDictionary();
                if (!root.ContainsKey(mode)) return outp;
                WalkSaveKeys(root[mode], "", outp);

                
                var counter = new System.Collections.Generic.Dictionary<string, int>();
                for (int i = 0; i < outp.Count; i++)
                {
                    string ch = outp[i][1];
                    int n;
                    if (!counter.TryGetValue(ch, out n)) n = 0;
                    n++;
                    counter[ch] = n;
                    outp[i][1] = string.IsNullOrEmpty(ch) ? outp[i][0] : ch + " 第" + n + "关";
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("选关列表异常: " + ex.Message); }
            return outp;
        }

        
        public static void BackToMenu()
        {
            try
            {
                var sm = FindType("SceneManager");
                if (sm == null) { NetLog.Warn("回主菜单: 找不到 SceneManager"); return; }
                var smInst = GetSingleton(sm);
                if (smInst == null) { NetLog.Warn("回主菜单: SceneManager 实例不可用"); return; }

                
                
                var argTs = new Type[4][];
                var argVs = new object[4][];
                argTs[0] = new[] { typeof(string), typeof(bool) };
                argVs[0] = new object[] { "MainMenu", false };
                argTs[1] = new[] { typeof(string) };
                argVs[1] = new object[] { "MainMenu" };
                argTs[2] = new[] { typeof(StringName), typeof(bool) };
                argVs[2] = new object[] { new StringName("MainMenu"), false };
                argTs[3] = new[] { typeof(StringName) };
                argVs[3] = new object[] { new StringName("MainMenu") };

                var names = new[] { "ChangeScene", "ChangeSceneTo", "SwitchScene", "GoToScene", "LoadScene" };
                for (int n = 0; n < names.Length; n++)
                {
                    for (int k = 0; k < argTs.Length; k++)
                    {
                        var m = sm.GetMethod(names[n], argTs[k]);
                        if (m == null) continue;
                        try
                        {
                            m.Invoke(smInst, argVs[k]);
                            NetLog.Info("结束对局: 已用 " + names[n] + "(" + argTs[k].Length + "参) 返回主菜单");
                            return;
                        }
                        catch (System.Exception ex) { NetLog.Warn("回主菜单尝试失败 " + names[n] + "/" + argTs[k].Length + ": " + ex.Message); }
                    }
                }

                
                var tree = Engine.GetMainLoop() as SceneTree;
                if (tree != null)
                {
                    var err = tree.ChangeSceneToFile("res://Scene/MainMenu.tscn");
                    NetLog.Info("结束对局: 兜底 ChangeSceneToFile -> " + err);
                    return;
                }
                NetLog.Warn("回主菜单: 所有方式均失败（SceneManager 无可用切场景方法）");
            }
            catch (System.Exception ex) { NetLog.Warn("回主菜单异常: " + ex.Message); }
        }

        
        public static bool EnterLevelByAnyKey(string key)
        {
            try
            {
                if (string.IsNullOrEmpty(key)) return false;
                if (key.StartsWith("DailyLevel-")) return OnlinePlayFile("user://DailyLevel/" + key + ".json", key).StartsWith("ok");
                if (key.StartsWith("OnlineLevel-")) return OnlinePlayFile("user://OnlineLevel/" + key + ".json", key).StartsWith("ok");
                return EnterLevelBySaveKey(key);
            }
            catch { return false; }
        }

        
        public static string NetGetLevelRef()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    var cfg = FindPropOrFieldVal(tdm, "currentLevelConfig");
                    if (cfg is Godot.Resource res)
                    {
                        string rp = res.ResourcePath;
                        if (!string.IsNullOrEmpty(rp) && (rp.StartsWith("res://") || rp.StartsWith("uid://"))) return rp;
                    }
                }
            }
            catch { }
            return NetGetLevelKey();
        }

        
        public static bool EnterLevelBySaveKey(string levelRef)
        {
            try
            {
                if (string.IsNullOrEmpty(levelRef)) return false;
                object cfg = null;
                if (levelRef.StartsWith("res://"))
                    cfg = Godot.GD.Load(levelRef);
                else if (levelRef.StartsWith("uid://"))
                    cfg = LoadLevelResourceByUid(levelRef);
                else
                {
                    string uid = FindLevelUidBySaveKey(levelRef);
                    if (!string.IsNullOrEmpty(uid)) cfg = LoadLevelResourceByUid(uid);
                }

                if (cfg == null) { Bootstrap.Log("联机进关: 找不到关卡配置 " + levelRef); return false; }
                
                
                if (IsGameplayReady())
                {
                    EnterLevelWithConfig(cfg, "LoadLevel");
                    Bootstrap.Log("联机进关: " + levelRef + " → " + cfg.GetType().Name);
                }
                else
                {
                    _pendingEnterCfg = cfg;
                    _pendingEnterMode = "LoadLevel";
                    _pendingLoadStarted = false;
                    Bootstrap.Log("联机进关: 玩法资源未就绪，已排队 " + levelRef + "（就绪后自动进关）");
                }
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("联机进关异常: " + ex.Message); return false; }
        }

        
        static object LoadLevelResourceByUid(string uid)
        {
            try
            {
                string path = Godot.ResourceUid.UidToPath(uid);
                if (string.IsNullOrEmpty(path)) path = Godot.ResourceUid.GetIdPath(Godot.ResourceUid.TextToId(uid));
                if (!string.IsNullOrEmpty(path))
                {
                    var r = Godot.GD.Load(path);
                    if (r != null) return r;
                }
            }
            catch { }
            try { return Godot.GD.Load(uid); } catch { return null; }
        }

        
        static string FindLevelUidBySaveKey(string saveKey)
        {
            try
            {
                var fa = Godot.FileAccess.Open("res://Asset/Config/Level/LevelResource.json", Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return "";
                string jsonText = fa.GetAsText();
                fa.Close();
                var json = new Godot.Json();
                if (json.Parse(jsonText, false) != Godot.Error.Ok) return "";
                return FindLevelUid(json.Data, saveKey);
            }
            catch { return ""; }
        }

        static string FindLevelUid(object data, string saveKey)
        {
            try
            {
                if (data is Godot.Variant vv)
                {
                    if (vv.VariantType == Variant.Type.Dictionary) return FindLevelUid(vv.AsGodotDictionary(), saveKey);
                    if (vv.VariantType == Variant.Type.Array) return FindLevelUid(vv.AsGodotArray(), saveKey);
                    return "";
                }
                if (data is Godot.Collections.Dictionary gd)
                {
                    try
                    {
                        if (gd.ContainsKey("SaveKey"))
                        {
                            var sk = gd["SaveKey"];
                            if (sk.VariantType == Variant.Type.String && sk.AsString() == saveKey && gd.ContainsKey("Level"))
                            {
                                var lv = gd["Level"];
                                if (lv.VariantType == Variant.Type.Dictionary)
                                {
                                    var lvd = lv.AsGodotDictionary();
                                    foreach (var k in new string[] { "Normal", "Difficult", "Ultimate" })
                                    {
                                        if (!lvd.ContainsKey(k)) continue;
                                        var uv = lvd[k];
                                        if (uv.VariantType == Variant.Type.String && !string.IsNullOrEmpty(uv.AsString())) return uv.AsString();
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                    foreach (var k in gd.Keys)
                    {
                        var r = FindLevelUid(gd[k], saveKey);
                        if (!string.IsNullOrEmpty(r)) return r;
                    }
                }
                else if (data is Godot.Collections.Array ga)
                {
                    for (int i = 0; i < ga.Count; i++)
                    {
                        var r = FindLevelUid(ga[i], saveKey);
                        if (!string.IsNullOrEmpty(r)) return r;
                    }
                }
            }
            catch { }
            return "";
        }

        
        public static long AddSun(long delta)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                if (_getSun == null) _getSun = tdm.GetType().GetMethod("GetSun", Type.EmptyTypes);
                if (_setSun == null) _setSun = tdm.GetType().GetMethod("SetSun", new Type[] { typeof(long) });
                if (_getSun == null || _setSun == null) return -1;
                long cur = (long)_getSun.Invoke(tdm, null);
                long next = System.Math.Max(0, cur + delta);
                _setSun.Invoke(tdm, new object[] { next });
                return next;
            }
            catch (System.Exception ex) { Bootstrap.Log("加减阳光异常: " + ex.Message); return -1; }
        }

        
        public static long GetSunCount()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                if (_getSun == null) _getSun = tdm.GetType().GetMethod("GetSun", Type.EmptyTypes);
                if (_getSun == null) return -1;
                return (long)_getSun.Invoke(tdm, null);
            }
            catch { return -1; }
        }

        
        static object GetTdmInstance()
        {
            try
            {
                if (_tdmType == null)
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name == "PlantsVsZombies")
                        {
                            _tdmType = asm.GetType("TowerDefenseManager");
                            if (_tdmType != null)
                            {
                                _instanceProp = _tdmType.GetProperty("Instance",
                                    BindingFlags.Public | BindingFlags.Static);
                                break;
                            }
                        }
                    }
                }
                if (_tdmType == null || _instanceProp == null) return null;
                return _instanceProp.GetValue(null);
            }
            catch { return null; }
        }

        
        static void ApplyCoin(Node root)
        {
            try
            {
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                var found = tree.Root.FindChildren("*", "CoinBank", true, false);
                foreach (var n in found)
                {
                    if (!GodotObject.IsInstanceValid(n)) continue;
                    if (_coinSetNum == null)
                        _coinSetNum = n.GetType().GetMethod("SetNum", new Type[] { typeof(long) });
                    if (_coinSetNum != null)
                        _coinSetNum.Invoke(n, new object[] { 1000000000L });   
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("无限金币异常: " + ex.GetType().Name + ": " + ex.Message); }
        }

    }
}
