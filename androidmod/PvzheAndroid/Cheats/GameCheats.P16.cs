using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        public static string NetGetLevelKey()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return "";
                var cfg = FindPropOrFieldVal(tdm, "currentLevelConfig");
                if (cfg != null)
                {
                    foreach (var nm in new string[] { "saveKey", "SaveKey", "name", "Name", "levelId", "LevelId", "id", "Id" })
                    {
                        var s = FindPropOrFieldVal(cfg, nm) as string;
                        if (!string.IsNullOrEmpty(s)) return s;
                    }
                }
            }
            catch { }
            return "";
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
                    Bootstrap.Log("联机进关: 玩法资源未就绪，已排队 " + levelRef);
                }
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("联机进关异常: " + ex.Message); return false; }
        }

        
        static object _pendingEnterCfg;
        static string _pendingEnterMode = "LoadLevel";
        static bool _pendingLoadStarted;
        static long _pendingTickStart;

        
        static bool IsGameplayReady()
        {
            try
            {
                var t = FindType("ResourceManager");
                if (t == null) return false;
                var ip = t.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var inst = ip != null ? ip.GetValue(null) : null;
                if (inst == null) return false;
                var p = t.GetProperty("AreGameplayAtlasesReady", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (p != null && p.CanRead) { var v = p.GetValue(inst); return v is bool b && b; }
                return false;
            }
            catch { return false; }
        }

        
        static void TickPendingEnter()
        {
            if (_pendingEnterCfg == null) return;
            if (!_pendingLoadStarted)
            {
                _pendingLoadStarted = true;
                _pendingTickStart = System.Environment.TickCount64;
                return;
            }
            if (IsGameplayReady())
            {
                var cfg = _pendingEnterCfg;
                string mode = _pendingEnterMode;
                _pendingEnterCfg = null;
                _pendingLoadStarted = false;
                EnterLevelWithConfig(cfg, mode);
                Bootstrap.Log("联机进关: 资源就绪，已进关 " + mode);
                return;
            }
            if (System.Environment.TickCount64 - _pendingTickStart > 240000)
            {
                _pendingEnterCfg = null;
                _pendingLoadStarted = false;
                Bootstrap.Log("联机进关: 等待玩法资源就绪超时（放弃）");
            }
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
                if (key.StartsWith("DailyLevel-")) return EnterOnlineLevelFile("user://DailyLevel/" + key + ".json");
                if (key.StartsWith("OnlineLevel-")) return EnterOnlineLevelFile("user://OnlineLevel/" + key + ".json");
                return EnterLevelBySaveKey(key);
            }
            catch { return false; }
        }

        
        static bool EnterOnlineLevelFile(string path)
        {
            try
            {
                if (!Godot.FileAccess.FileExists(path)) { Bootstrap.Log("联机进关: 关卡 json 不存在 " + path); return false; }
                string txt = Godot.FileAccess.GetFileAsString(path);
                if (string.IsNullOrEmpty(txt)) return false;
                var j = new Godot.Json();
                if (j.Parse(txt) != Godot.Error.Ok) { Bootstrap.Log("联机进关: json 解析失败 " + path); return false; }
                var d = j.Data;
                if (d.VariantType == Godot.Variant.Type.Dictionary)
                {
                    var dd = d.AsGodotDictionary();
                    dd["Name"] = "OnlineLevel-File";
                    j.Data = dd;
                }
                var t = FindType("TowerDefenseLevelConfig");
                if (t == null) { Bootstrap.Log("联机进关: 找不到 TowerDefenseLevelConfig"); return false; }
                object cfg = System.Activator.CreateInstance(t);
                const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var dp = t.GetProperty("data", BF);
                if (dp != null && dp.CanWrite) dp.SetValue(cfg, j.Data);
                var init = t.GetMethod("Init", System.Type.EmptyTypes);
                if (init != null) init.Invoke(cfg, null);
                if (IsGameplayReady())
                {
                    EnterLevelWithConfig(cfg, "OnlineLevel");
                    Bootstrap.Log("联机进关(文件): " + path);
                }
                else
                {
                    _pendingEnterCfg = cfg;
                    _pendingEnterMode = "OnlineLevel";
                    _pendingLoadStarted = false;
                    Bootstrap.Log("联机进关(文件): 玩法资源未就绪，已排队 " + path);
                }
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("联机进关(文件)异常: " + ex.Message); return false; }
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

        
        
        static void ApplyZombieFun(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                if (++_zombieCacheTimer >= 30)
                {
                    _zombieCacheTimer = 0;
                    _zombieCache.Clear();
                    
                    var tree = root.GetTree();
                    Node start = tree != null && tree.Root != null ? tree.Root : root;
                    WalkZombieFun(start);
                    if (++_zombieFunLogTimer >= 4) { _zombieFunLogTimer = 0; Bootstrap.Log("僵尸趣味: 缓存僵尸=" + _zombieCache.Count); }
                }
                
                if (++_zombieApplyTimer % 3 != 0) return;
                ulong frame = Engine.GetProcessFrames();
                for (int i = 0; i < _zombieCache.Count; i++)
                {
                    var n2 = _zombieCache[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    if (ModSettings.ZombieColor)
                        n2.Modulate = Color.FromHsv((float)((frame * 0.01) % 1.0), 0.9f, 1f);
                    if (ModSettings.ZombieDance)
                        n2.Rotation = Mathf.Sin((float)((frame % 720) * 0.01745f * 3f)) * 0.25f;
                }
            }
            catch (System.Exception ex) { if (!_zombieFunLogged) { _zombieFunLogged = true; Bootstrap.Log("僵尸趣味异常: " + ex.Message); } }
        }

        static bool _zombieFunLogged;
        static bool _bjFollowLogged, _orbitDiagLogged;

        static void WalkZombieFun(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && ESP.GetCamp(n2) == "Zombie")
                        _zombieCache.Add(n2);
                }
                catch { }
                WalkZombieFun(child);
            }
        }

    }
}
