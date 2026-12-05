using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static Godot.HttpRequest _osPlay;
        static int _osPlayStage;
        static string _osPlayId = "";
        static string _osPlayMsg = "";
        
        static object _pendingEnterObj;
        
        static object _pendingEnterCfg;
        static string _pendingEnterMode = "LoadLevel";
        static bool _pendingLoadStarted;
        static long _pendingTickStart;

        static void EnsureResourceBeginLoad()
        {
            try
            {
                var t = FindType("ResourceManager");
                if (t == null) return;
                var ip = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = ip != null ? ip.GetValue(null) : null;
                if (inst == null) return;
                var m = t.GetMethod("BeginLoad", Type.EmptyTypes);
                if (m != null) { try { m.Invoke(inst, null); } catch { } }
            }
            catch { }
        }

        static bool IsGameplayReady()
        {
            try
            {
                var t = FindType("ResourceManager");
                if (t == null) return false;
                var ip = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = ip != null ? ip.GetValue(null) : null;
                if (inst == null) return false;
                var p = t.GetProperty("AreGameplayAtlasesReady", BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.CanRead)
                {
                    var v = p.GetValue(inst);
                    return v is bool b && b;
                }
                return false;
            }
            catch { return false; }
        }

        static void EnterOnlineLevelFromJson(object j)
        {
            try
            {
                var t = FindType("TowerDefenseLevelConfig");
                if (t == null) return;
                object cfg = System.Activator.CreateInstance(t);
                var dp = t.GetProperty("data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (dp != null && dp.CanWrite) dp.SetValue(cfg, j);
                var init = t.GetMethod("Init", Type.EmptyTypes);
                if (init != null) init.Invoke(cfg, null);
                EnterLevelWithConfig(cfg, "OnlineLevel");
            }
            catch (System.Exception ex) { Bootstrap.Log("待进关异常: " + ex.Message); }
        }

        
        static void TickPendingEnter()
        {
            if (_pendingEnterObj == null && _pendingEnterCfg == null) return;
            if (!_pendingLoadStarted)
            {
                _pendingLoadStarted = true;
                _pendingTickStart = System.Environment.TickCount64;
                EnsureResourceBeginLoad();
                return;
            }
            if (IsGameplayReady())
            {
                bool online = _pendingEnterObj != null;
                var j = _pendingEnterObj;
                var cfg = _pendingEnterCfg;
                string mode = _pendingEnterMode;
                _pendingEnterObj = null;
                _pendingEnterCfg = null;
                _pendingLoadStarted = false;
                if (online)
                {
                    EnterOnlineLevelFromJson(j);
                    _osPlayMsg = "ok:entered";
                    Bootstrap.Log("在线开玩: 资源就绪，已进关 TowerDefense (OnlineLevel)");
                }
                else if (cfg != null)
                {
                    EnterLevelWithConfig(cfg, mode);
                    Bootstrap.Log("联机进关: 资源就绪，已进关 " + mode);
                }
                return;
            }
            if (System.Environment.TickCount64 - _pendingTickStart > 240000)
            {
                _pendingEnterObj = null;
                _pendingEnterCfg = null;
                _pendingLoadStarted = false;
                _osPlayMsg = "err:resource-timeout";
                Bootstrap.Log("进关: 等待玩法资源就绪超时（放弃）");
            }
        }

        static void EnsureOsPlay()
        {
            if (_osPlay != null) return;
            try
            {
                var root = GetTreeRoot();
                if (root == null) return;
                _osPlay = new Godot.HttpRequest();
                _osPlay.Name = "PvzheModOnlinePlay";
                _osPlay.RequestCompleted += OnOsPlayDone;
                root.AddChild(_osPlay);
            }
            catch (System.Exception ex) { Bootstrap.Log("在线开玩: 建请求失败 " + ex.Message); _osPlay = null; }
        }

        public static string OnlinePlay(string id)
        {
            try
            {
                EnsureOsPlay();
                if (_osPlay == null) return "err:no-req";
                _osPlayId = id ?? "";
                _osPlayStage = 0;
                _osPlayMsg = "";
                string url = "https://api.pvzhe.com/workshop/levels/" + System.Uri.EscapeDataString(_osPlayId);
                var err = _osPlay.Request(url, new string[] { });
                if (err != Godot.Error.Ok) return "err:request-" + err;
                return "ok:loading";
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        public static string OnlinePlayStatus()
        {
            if (!string.IsNullOrEmpty(_osPlayMsg)) return _osPlayMsg;
            if (_pendingEnterObj != null) return "(资源加载中… 就绪后自动进关)";
            return "(未发起过)";
        }

        static void OnOsPlayDone(long result, long responseCode, string[] headers, byte[] body)
        {
            try
            {
                if (result != 0) { _osPlayMsg = "请求失败 result=" + result + " code=" + responseCode; return; }
                string txt = System.Text.Encoding.UTF8.GetString(body);
                if (_osPlayStage == 0)
                {
                    using (var doc = System.Text.Json.JsonDocument.Parse(txt))
                    {
                        var r0 = doc.RootElement;
                        string fileUrl = "";
                        if (r0.ValueKind == System.Text.Json.JsonValueKind.Object && r0.TryGetProperty("fileUrl", out var fu))
                            fileUrl = fu.GetString() ?? "";
                        if (string.IsNullOrEmpty(fileUrl)) { _osPlayMsg = "no-fileUrl"; return; }
                        _osPlayStage = 1;
                        _osPlay.Request("https://api.pvzhe.com" + fileUrl, new string[] { });
                    }
                }
                else
                {
                    var node = System.Text.Json.Nodes.JsonNode.Parse(txt);
                    if (node is System.Text.Json.Nodes.JsonObject o)
                    {
                        o["Name"] = "OnlineLevel-" + _osPlayId;
                        var rw = new System.Text.Json.Nodes.JsonObject();
                        rw["RewardType"] = "Coin";
                        rw["RewardFirst"] = "1000";
                        o["Reward"] = rw;
                        string outJson = System.Text.Json.JsonSerializer.Serialize(node);
                        EnterOnlineLevelAsConfig(outJson);
                        _osPlayMsg = "ok:entered " + _osPlayId;
                    }
                    else { _osPlayMsg = "err:not-object"; }
                }
            }
            catch (System.Exception ex) { _osPlayMsg = "解析异常: " + ex.Message; }
        }

        static void EnterOnlineLevelAsConfig(string jsonText)
        {
            try
            {
                var t = FindType("TowerDefenseLevelConfig");
                if (t == null) { Bootstrap.Log("在线开玩: 找不到 TowerDefenseLevelConfig"); return; }
                object cfg = System.Activator.CreateInstance(t);
                var j = new Godot.Json();
                j.Parse(jsonText);
                var dp = t.GetProperty("data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (dp != null && dp.CanWrite) dp.SetValue(cfg, j);
                var init = t.GetMethod("Init", Type.EmptyTypes);
                if (init != null) init.Invoke(cfg, null);
                EnterLevelWithConfig(cfg, "OnlineLevel");
                Bootstrap.Log("在线开玩: 已进关 TowerDefense (OnlineLevel)");
            }
            catch (System.Exception ex) { Bootstrap.Log("在线开玩进关异常: " + ex.Message); }
        }

        
        public static string OnlinePlayFile(string path, string levelId = null)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return "err:no-path";
                
                
                if (!string.IsNullOrEmpty(levelId))
                {
                    try
                    {
                        var gl = FindType("Global");
                        var gi = gl != null ? GetSingleton(gl) : null;
                        if (gi != null)
                        {
                            var gp = gl.GetProperty("enterLevelId", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (gp != null && gp.CanWrite) { try { gp.SetValue(gi, levelId); } catch { } }
                            else { var gf = FindFieldInfo(gi, "enterLevelId"); if (gf != null) { try { gf.SetValue(gi, levelId); } catch { } } }
                        }
                    }
                    catch { }
                }
                if (!Godot.FileAccess.FileExists(path)) return "err:no-file:" + path;
                string txt = Godot.FileAccess.GetFileAsString(path);
                if (string.IsNullOrEmpty(txt)) return "err:empty";
                var j = new Godot.Json();
                if (j.Parse(txt) != Godot.Error.Ok) return "err:bad-json";
                var d = j.Data;
                if (d.VariantType == Godot.Variant.Type.Dictionary)
                {
                    var dd = d.AsGodotDictionary();
                    dd["Name"] = "OnlineLevel-File";
                    var rw = new Godot.Collections.Dictionary();
                    rw["RewardType"] = "Coin";
                    rw["RewardFirst"] = "1000";
                    dd["Reward"] = rw;
                    j.Data = dd;
                }
                _pendingEnterObj = j;
                _pendingLoadStarted = false;
                Bootstrap.Log("在线开玩(文件): 已提交待进关 " + path + "（等 gameplay 资源就绪后自动进关）");
                return "ok:pending-load";
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        
        public static string StartBattleNow()
        {
            try
            {
                var root = GetTreeRoot();
                if (root == null) return "err:no-root";
                var node = FindNodeByTypeName(root, "TowerDefenseControlNew");
                if (node == null) return "err:no-control";
                var m = node.GetType().GetMethod("EmitViewBack", Type.EmptyTypes);
                if (m == null) return "err:no-method";
                m.Invoke(node, null);
                return "ok:viewback";
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        static Godot.Node FindNodeByTypeName(Godot.Node n, string tn)
        {
            if (n == null) return null;
            try { if (n.GetType().Name == tn) return n; } catch { }
            foreach (var child in n.GetChildren(false))
            {
                if (child is Godot.Node c)
                {
                    var r = FindNodeByTypeName(c, tn);
                    if (r != null) return r;
                }
            }
            return null;
        }

        
        public static string DescribeBattleStage()
        {
            try
            {
                var root = GetTreeRoot();
                var node = root == null ? null : FindNodeByTypeName(root, "TowerDefenseControlNew");
                if (node == null) return "no-control";
                var sb = new System.Text.StringBuilder();
                var t = node.GetType();
                string[] names = { "isGameRunning", "isInit", "hasProgress", "_chooseOverReceived", "_gameRunningEntryReady", "isGameStarted", "_isNetworkPaused", "waitPause" };
                foreach (var nm in names)
                {
                    try
                    {
                        var f = t.GetField(nm, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (f != null) sb.Append(nm + "=" + (f.GetValue(node) ?? "null") + " ");
                    }
                    catch { }
                    try
                    {
                        var p = t.GetProperty(nm, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (p != null && p.CanRead) sb.Append(nm + "=" + (p.GetValue(node) ?? "null") + " ");
                    }
                    catch { }
                }
                try
                {
                    var lf = t.GetField("levelControl", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    var lv = lf != null ? lf.GetValue(node) : null;
                    sb.Append("levelControl=" + (lv != null ? lv.GetType().Name : "null") + " ");
                }
                catch { }
                return sb.ToString().Trim();
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        static string DictKeys(object dict)
        {
            try
            {
                if (dict == null) return "null";
                var keys = new System.Collections.Generic.List<string>();
                var p = dict.GetType().GetProperty("Keys", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var ke = p != null ? (System.Collections.IEnumerable)p.GetValue(dict) : dict as System.Collections.IEnumerable;
                if (ke == null) return "?";
                foreach (var k in ke) { try { keys.Add(k.ToString()); } catch { } if (keys.Count >= 40) break; }
                return string.Join(",", keys);
            }
            catch { return "err"; }
        }

        
        
        public static string DescribeFeatureState()
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                var root = GetTreeRoot();
                var node = root == null ? null : FindNodeByTypeName(root, "TowerDefenseControlNew");
                sb.Append("control=" + (node != null ? "yes" : "no"));
                if (node == null) return sb.ToString();
                var t = node.GetType();
                try
                {
                    var fd = FindFieldInfo(node, "featureDictionary");
                    var v = fd != null ? fd.GetValue(node) : null;
                    sb.Append(" | featureKeys=[" + DictKeys(v) + "]");
                }
                catch { sb.Append(" | featureKeys=err"); }
                try
                {
                    var lcF = FindFieldInfo(node, "levelConfig");
                    var lc = lcF != null ? lcF.GetValue(node) : null;
                    if (lc == null) { sb.Append(" | levelConfig=null"); }
                    else
                    {
                        var lct = lc.GetType();
                        sb.Append(" | cfgType=" + lct.Name);
                        foreach (var pn in new[] { "name", "processName", "finishMethod" })
                        {
                            try
                            {
                                var p = lct.GetProperty(pn, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                object pv = null;
                                if (p != null && p.CanRead) pv = p.GetValue(lc);
                                if (pv == null) { var f = FindFieldInfo(lc, pn); if (f != null) pv = f.GetValue(lc); }
                                if (pv != null) sb.Append(" | cfg." + pn + "=" + pv);
                            }
                            catch { }
                        }
                        object fdv = null;
                        try { var fdP = lct.GetProperty("featureData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance); if (fdP != null && fdP.CanRead) fdv = fdP.GetValue(lc); } catch { }
                        if (fdv == null) { var ff = FindFieldInfo(lc, "featureData"); if (ff != null) { try { fdv = ff.GetValue(lc); } catch { } } }
                        sb.Append(" | cfg.featureData=[" + DictKeys(fdv) + "]");
                    }
                }
                catch { sb.Append(" | cfg=err"); }
                try
                {
                    var pr = FindFieldInfo(node, "process");
                    var pv2 = pr != null ? pr.GetValue(node) : null;
                    sb.Append(" | process=" + (pv2 != null ? pv2.GetType().Name : "null"));
                }
                catch { }
            }
            catch (System.Exception ex) { sb.Append(" err:" + ex.Message); }
            return sb.ToString();
        }

        
        
        public static string ForceWinAll()
        {
            try
            {
                var root = GetTreeRoot();
                var node = root == null ? null : FindNodeByTypeName(root, "TowerDefenseControlNew");
                if (node == null) return "ok:no-battle";
                var viaAward = ForceLevelAward(node);
                if (viaAward != null) return viaAward;
                EnsureWaveStarted();
                InstantWinAll();
                return "ok:instantwin-fallback";
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        
        
        static string ForceLevelAward(object node)
        {
            try
            {
                var lcF = FindFieldInfo(node, "levelControl");
                var lc = lcF != null ? lcF.GetValue(node) : null;
                if (lc == null) return null;
                var af = FindFieldInfo(lc, "awardCreate");
                if (af != null && af.GetValue(lc) is bool ab && ab) return "ok:already-award";
                var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                var mt = lc.GetType();
                var m = mt.GetMethod("AwardCreate", flags, null, new Type[] { typeof(Godot.Vector2) }, null);
                if (m == null) m = mt.GetMethod("AwardCreate", flags, null, Type.EmptyTypes, null);
                if (m == null) return null;
                if (m.GetParameters().Length == 0) m.Invoke(lc, null);
                else m.Invoke(lc, new object[] { new Godot.Vector2(512, 300) });
                return "ok:win-requested";
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        
        public static void AwardDiamondOnWin(int num = 10)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return;   
                CreateCurrency("Diamond", num);
                Bootstrap.Log("通关钻石奖杯: 生成钻石 x" + num);
            }
            catch (System.Exception ex) { Bootstrap.Log("钻石奖杯异常: " + ex.Message); }
        }

        
        public static void CompleteAllLevels()
        {
            UnlockAllFeatures();
            InvokeCommand("InstantWin");
            try
            {
                var t = FindType("BattleEventBus");
                if (t != null)
                {
                    var instField = t.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                    var inst = instField != null ? instField.GetValue(null) : null;
                    if (inst != null)
                    {
                        var m = t.GetMethod("EmitGameVictory", Type.EmptyTypes);
                        if (m != null) m.Invoke(inst, null);
                    }
                }
            }
            catch { }
            
            try
            {
                var gsmType = FindType("GameSaveManager");
                if (gsmType == null) { Bootstrap.Log("一键通关: 找不到 GameSaveManager"); return; }
                var instField = gsmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = instField != null ? instField.GetValue(null) : null;
                if (inst == null) { Bootstrap.Log("一键通关: GameSaveManager.Instance 为空"); return; }
                var getDict = gsmType.GetMethod("GetLevelDictionary", Type.EmptyTypes);
                var dict = getDict != null ? getDict.Invoke(inst, null) : null;
                if (dict == null) { Bootstrap.Log("一键通关: GetLevelDictionary 为空"); return; }
                int done = 0;
                var getVal = gsmType.GetMethod("GetLevelValue", new Type[] { typeof(string) });
                var setVal = gsmType.GetMethod("SetLevelValue", new Type[] { typeof(string), typeof(Godot.Collections.Dictionary) });
                if (dict is Godot.Collections.Dictionary gd)
                {
                    foreach (var kv in gd.Keys)
                    {
                        if (kv.VariantType == Variant.Type.Nil) continue;
                        string key = kv.ToString();
                        if (key.Length == 0 || getVal == null || setVal == null) continue;
                        var val = getVal.Invoke(inst, new object[] { key }) as Godot.Collections.Dictionary;
                        if (val == null) continue;
                        Godot.Collections.Dictionary keyDict = null;
                        if (val.ContainsKey("Key"))
                        {
                            var k = val["Key"];
                            if (k.VariantType == Variant.Type.Dictionary)
                                keyDict = k.AsGodotDictionary();
                        }
                        if (keyDict == null)
                        {
                            keyDict = new Godot.Collections.Dictionary();
                            val["Key"] = keyDict;
                        }
                        keyDict["Finish"] = 1;
                        
                        
                        val["Mower"] = true;
                        val["Difficult"] = true;
                        try { setVal.Invoke(inst, new object[] { key, val }); done++; } catch { }
                    }
                    
                    var save = gsmType.GetMethod("SaveGameConfig", Type.EmptyTypes);
                    if (save != null) { try { save.Invoke(inst, null); } catch { } }
                }
                Bootstrap.Log("一键通关全部: 已通关 " + done + " 个关卡（含钻石奖牌条件 Mower+Difficult）");
            }
            catch (System.Exception ex) { Bootstrap.Log("一键通关异常: " + ex.Message); }
            
            
            CompleteOfficialLevels();
        }

        
        
        static int CompleteOfficialLevels()
        {
            int done = 0;
            try
            {
                var gsmType = FindType("GameSaveManager");
                if (gsmType == null) { Bootstrap.Log("一键通关注册表: 找不到 GameSaveManager"); return 0; }
                var inst = gsmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (inst == null) { Bootstrap.Log("一键通关注册表: GameSaveManager.Instance 为空"); return 0; }
                var getVal = gsmType.GetMethod("GetLevelValue", new Type[] { typeof(string) });
                var setVal = gsmType.GetMethod("SetLevelValue", new Type[] { typeof(string), typeof(Godot.Collections.Dictionary) });
                if (getVal == null || setVal == null) { Bootstrap.Log("一键通关注册表: GetLevelValue/SetLevelValue 缺失"); return 0; }
                var keys = LoadOfficialLevelKeys();
                foreach (var key in keys)
                {
                    if (string.IsNullOrEmpty(key)) continue;
                    done += SetLevelFinish(inst, getVal, setVal, key, true, true, true);
                }
                var save = gsmType.GetMethod("SaveGameConfig", Type.EmptyTypes);
                if (save != null) { try { save.Invoke(inst, null); } catch { } }
                Bootstrap.Log("一键通关注册表: 官方关卡已通关 " + done + " 关");
            }
            catch (System.Exception ex) { Bootstrap.Log("一键通关注册表异常: " + ex.Message); }
            return done;
        }

        
        
        static void CollectSaveKeys(object data, System.Collections.Generic.List<string> keys)
        {
            try
            {
                if (data == null) return;
                
                if (data is Godot.Variant vv)
                {
                    if (vv.VariantType == Variant.Type.Dictionary) { CollectSaveKeys(vv.AsGodotDictionary(), keys); return; }
                    if (vv.VariantType == Variant.Type.Array) { CollectSaveKeys(vv.AsGodotArray(), keys); return; }
                    return;
                }
                if (data is Godot.Collections.Dictionary gd)
                {
                    foreach (var k in gd.Keys)
                    {
                        try
                        {
                            var v = gd[k];
                            if (k.VariantType == Variant.Type.String && k.AsString() == "SaveKey" && v.VariantType == Variant.Type.String)
                                keys.Add(v.AsString());
                            else CollectSaveKeys(v, keys);
                        }
                        catch { }
                    }
                }
                else if (data is Godot.Collections.Array ga)
                {
                    for (int i = 0; i < ga.Count; i++)
                    {
                        try { CollectSaveKeys(ga[i], keys); } catch { }
                    }
                }
            }
            catch { }
        }

        
        
        public static int CompleteAllDailyLevels()
        {
            int done = 0;
            try
            {
                var gsmType = FindType("GameSaveManager");
                if (gsmType == null) { Bootstrap.Log("每日挑战: 找不到 GameSaveManager"); return 0; }
                var instField = gsmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = instField != null ? instField.GetValue(null) : null;
                if (inst == null) { Bootstrap.Log("每日挑战: GameSaveManager.Instance 为空"); return 0; }
                var getDict = gsmType.GetMethod("GetLevelDictionary", Type.EmptyTypes);
                var dict = getDict != null ? getDict.Invoke(inst, null) : null;
                if (dict == null) { Bootstrap.Log("每日挑战: GetLevelDictionary 为空"); return 0; }
                var getVal = gsmType.GetMethod("GetLevelValue", new Type[] { typeof(string) });
                var setVal = gsmType.GetMethod("SetLevelValue", new Type[] { typeof(string), typeof(Godot.Collections.Dictionary) });
                if (dict is Godot.Collections.Dictionary gd)
                {
                    foreach (var kv in gd.Keys)
                    {
                        if (kv.VariantType == Variant.Type.Nil) continue;
                        string key = kv.ToString();
                        if (key.Length == 0 || !key.StartsWith("DailyLevel") || getVal == null || setVal == null) continue;
                        var val = getVal.Invoke(inst, new object[] { key }) as Godot.Collections.Dictionary;
                        if (val == null) continue;
                        Godot.Collections.Dictionary keyDict = null;
                        if (val.ContainsKey("Key"))
                        {
                            var k = val["Key"];
                            if (k.VariantType == Variant.Type.Dictionary)
                                keyDict = k.AsGodotDictionary();
                        }
                        if (keyDict == null)
                        {
                            keyDict = new Godot.Collections.Dictionary();
                            val["Key"] = keyDict;
                        }
                        keyDict["Finish"] = 1;
                        try { setVal.Invoke(inst, new object[] { key, val }); done++; } catch { }
                    }
                    var save = gsmType.GetMethod("SaveGameConfig", Type.EmptyTypes);
                    if (save != null) { try { save.Invoke(inst, null); } catch { } }
                }
                Bootstrap.Log("一键通关每日挑战: " + done + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("每日挑战异常: " + ex.Message); }
            return done;
        }

        
        public static string GetPacketDisplayName(string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg != null)
                {
                    var nameF = cfg.GetType().GetField("name", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (nameF != null && nameF.FieldType == typeof(string))
                    {
                        var n = (string)nameF.GetValue(cfg);
                        if (!string.IsNullOrEmpty(n) && n != id) return n;
                    }
                }
            }
            catch { }
            return id;
        }

        
        public static string GetPacketType(string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) return "";
                var f = cfg.GetType().GetField("type", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var v = f != null ? f.GetValue(cfg) : null;
                return v == null ? "" : v.ToString();
            }
            catch { return ""; }
        }

        
        public static string GetPacketDescriptionZh(string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) return "";
                string raw = null;
                foreach (var n in new[] { "describe", "handbookDescribe" })
                {
                    var f = cfg.GetType().GetField(n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (f != null && f.FieldType == typeof(string))
                    {
                        raw = f.GetValue(cfg) as string;
                        if (!string.IsNullOrEmpty(raw)) break;
                    }
                }
                if (string.IsNullOrEmpty(raw)) return "";
                string zh = raw;
                try
                {
                    if (raw.StartsWith("TOWERDEFENSE_") || raw.Contains("_"))
                        zh = Godot.TranslationServer.Translate(new Godot.StringName(raw));
                }
                catch { }
                return string.IsNullOrEmpty(zh) || zh == raw ? raw : zh;
            }
            catch { return ""; }
        }

        public static void InvokeCommand(string methodName)
        {
            try
            {
                var t = FindType("CommandManager");
                if (t == null) { Bootstrap.Log("命令失败: 找不到 CommandManager"); return; }
                var instField = t.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = instField != null ? instField.GetValue(null) : null;
                if (inst == null) { Bootstrap.Log("命令失败: CommandManager.Instance 为空（" + methodName + "）"); return; }
                var m = t.GetMethod(methodName, Type.EmptyTypes);
                if (m != null) { m.Invoke(inst, null); Bootstrap.Log("命令已执行: " + methodName); }
                else Bootstrap.Log("命令失败: 找不到方法 " + methodName);
            }
            catch (System.Exception ex) { Bootstrap.Log("命令异常 " + methodName + ": " + ex.Message); }
        }

        
        
        
        static bool _unlockFeatLogged;
        public static void UnlockAllFeatures()
        {
            try
            {
                var t = FindType("GlobalFeatureManager");
                if (t == null) return;
                var instProp = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = instProp != null ? instProp.GetValue(null) : null;
                if (inst == null) return;
                var unlock = t.GetMethod("Unlock", new Type[] { typeof(string), typeof(bool) });
                var isReg = t.GetMethod("IsRegistered", new Type[] { typeof(string) });
                if (unlock == null || isReg == null) return;
                string[] feats = new string[]
                {
                    "PacketBank", "Portal", "SeedBank", "RainMode", "ConveyorBelt",
                    "Glove", "ScreenEffect", "Sun", "Map", "Mower", "Brain",
                    "Adventure", "Challenge", "Survival", "MiniGame", "Puzzle",
                    "Shop", "Shovel", "Arena", "Garden", "Trade"
                };
                int unlocked = 0;
                for (int i = 0; i < feats.Length; i++)
                {
                    try
                    {
                        
                        if (!(bool)isReg.Invoke(inst, new object[] { feats[i] })) continue;
                        unlock.Invoke(inst, new object[] { feats[i], false });
                        unlocked++;
                    }
                    catch { }
                }
                
                try
                {
                    var cm = FindType("CommandManager");
                    if (cm != null)
                    {
                        var cmInstF = cm.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                        var cmInst = cmInstF != null ? cmInstF.GetValue(null) : null;
                        if (cmInst != null)
                        {
                            var dpoa = cm.GetField("debugPacketOpenAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (dpoa != null && dpoa.FieldType == typeof(bool) && !(bool)dpoa.GetValue(cmInst))
                                dpoa.SetValue(cmInst, true);
                        }
                    }
                }
                catch { }
                if (!_unlockFeatLogged) { _unlockFeatLogged = true; Bootstrap.Log("已解锁已注册功能 " + unlocked + " 个"); }
            }
            catch { }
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

        
        
        
        public static void SetAlmanacAllNow(Node root, bool forceRefresh = false)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                WalkSetAlmanac(root, forceRefresh);
                
                if (forceRefresh) Bootstrap.Log("图鉴全解已设置（强制刷新）");
            }
            catch { }
        }

        static void WalkSetAlmanac(Node node, bool forceRefresh)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (GodotObject.IsInstanceValid(child))
                {
                    var cn = child.GetType().FullName;
                    if (cn != null && cn.Contains("Almanac") && !cn.Contains("RuntimeTest"))
                    {
                        var f = child.GetType().GetField("plantShowAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (f != null && f.FieldType == typeof(bool) && !(bool)f.GetValue(child))
                            f.SetValue(child, true);
                        
                        if (forceRefresh && child.IsNodeReady())
                        {
                            var init = child.GetType().GetMethod("InitPlant", Type.EmptyTypes);
                            if (init != null) { try { init.Invoke(child, null); } catch { } }
                            var initz = child.GetType().GetMethod("InitZombie", Type.EmptyTypes);
                            if (initz != null) { try { initz.Invoke(child, null); } catch { } }
                        }
                    }
                }
                WalkSetAlmanac(child, forceRefresh);
            }
        }

        static bool _settingsLoaded;
        static bool _serverStarted;      
        static bool _onFrameErrorLogged;
        static bool _autoLoadDone;       
        static int _autoLoadTimer;       
        static int _autoLoadWaits;       
        public static void OnFrame(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                
                if (!_settingsLoaded)
                {
                    _settingsLoaded = true;
                    try
                    {
                        ModSettings.Load();
                        if (!ModSettings.ManualSaved) ModSettings.ForceAllOff();   
                        
                        Bootstrap.Log("ModSettings 已加载 InfiniteSun=" + ModSettings.InfiniteSun +
                            " NoCooldown=" + ModSettings.NoCooldown +
                            " BulletRandom=" + ModSettings.BulletRandom +
                            " CharmZombie=" + ModSettings.CharmZombie +
                            " UnlockPackets=" + ModSettings.UnlockPackets);
                    }
                    catch (System.Exception ex) { Bootstrap.Log("ModSettings.Load 异常: " + ex.Message); }
                }
                
                
                
                
                if (ModSettings.EngineLowRes) ApplyEnginePerfOnce();
                
                RegisterLoadingTranslations();
                
                TickPrewarmGameplayResources();
                
                if (!_serverStarted)
                {
                    _serverStarted = true;
                    try { RemoteServer.Start(); }
                    catch (System.Exception ex) { Bootstrap.Log("外置修改器启动异常: " + ex.Message); }
                }
                try { RemoteServer.Poll(); } catch { }
                
                try { TickPendingEnter(); } catch { }
                
                TickSkinScan();
                
                
                if (_iconExporting) TickIconExport(root);
                _consoleRoot = root;
                
                
                
                
                
                if (!_autoLoadDone && root != null && GodotObject.IsInstanceValid(root) && ++_autoLoadTimer % 30 == 0)
                {
                    int readyCount = -1;
                    try { var readyIds = GetPacketIds(true); readyCount = readyIds == null ? -1 : readyIds.Count; } catch { }
                    if (readyCount > 0)
                    {
                        _autoLoadDone = true;
                        Bootstrap.Log("自定义项目 游戏 config 已就绪（可用 id 数=" + readyCount + "），开始扫描");
                        try { CustomProjectManager.AutoLoadAll(); } catch (System.Exception ex) { Bootstrap.Log("自定义项目 自动加载异常: " + ex.Message); }
                    }
                    else if (_autoLoadWaits++ % 20 == 0)
                        Bootstrap.Log("自定义项目 等待游戏 config 就绪…（可用 id 数=" + readyCount + "）");
                }
                
                if (ModSettings.ConsoleEnabled && ++_consoleTimer % 30 == 0) EnableConsole(root);
                
                if (ModSettings.ConsoleEnabled)
                {
                    bool c = Input.IsPhysicalKeyPressed(Godot.Key.Capslock);
                    if (c && !_capPrev) ToggleConsoleIfIdle();
                    _capPrev = c;
                }
                
                {
                    bool f9 = Input.IsPhysicalKeyPressed(Godot.Key.F9);
                    if (f9 && !_panelKeyPrev) { try { CustomProjectPanel.Toggle(); } catch { } }
                    _panelKeyPrev = f9;
                }
                
                if (ModSettings.CustomLevelActive) CustomLevelTick(root);
                
                if (ModSettings.GlobalOverridesEnabled) ApplyGlobalOverrides();
                
                
                
                
                
                try { CheatPolicy.Tick(Time.GetTicksMsec()); }
                catch (Exception ex) { LogNetOnce("作弊策略", ex); }
                
                
                
                
                
                
                
                if (NetSession.State != NetState.Offline)
                {
                    try { NetSession.Tick(root); }
                    catch (Exception ex) { LogNetOnce("联机会话", ex); }
                }
                try { NetCursor.Tick(root); }
                catch (Exception ex) { LogNetOnce("联机光标", ex); }
                try { NetMirror.Tick(root); }
                catch (Exception ex) { LogNetOnce("实体镜像", ex); }
                try { NetSun.Tick(); }
                catch (Exception ex) { LogNetOnce("阳光共享", ex); }
                try { NetLevelShare.Tick(); }
                catch (Exception ex) { LogNetOnce("关卡文件", ex); }
                try { NetToast.Tick(root); }
                catch (Exception ex) { LogNetOnce("联机提示", ex); }
                try { NetGate.Tick(root); }
                catch (Exception ex) { LogNetOnce("准备门禁", ex); }
                
                
                
                
                
                try { NetPvp.Tick(root); }
                catch (Exception ex) { LogNetOnce("对战规则", ex); }
                try { PvpOverlay.Tick(root); }
                catch (Exception ex) { LogNetOnce("对战可视化", ex); }
                
                
                
                try { PvpFillZombieTray(); }
                catch (Exception ex) { LogNetOnce("对战卡槽", ex); }
                
                
                
                
                if (NetPvp.Active)
                {
                    
                    
                    
                    if (++_pvpMowerTimer >= 60)
                    {
                        _pvpMowerTimer = 0;
                        try
                        {
                            if (!_pvpMowerLogged)
                            {
                                _pvpMowerLogged = true;
                                string me;
                                if (PvpRemoveAllMowers(out me))
                                    Bootstrap.Log("对战：已用 CommandManager.RemoveAllMowers() 删除小推车");
                                else
                                    Bootstrap.Log("对战：RemoveAllMowers 失败 —— " + me);
                                Bootstrap.Log("对战：本关列数=" + NetMapGridNumX() +
                                              "（植物 1.." + NetPvp.PlantMaxColumn +
                                              "，僵尸 " + NetPvp.ZombieMinColumn + ".." + NetPvp.MapCols() + "）");
                            }
                            int kn = NetKillMowerNodes();
                            if (kn > 0)
                            {
                                Bootstrap.Log("对战：清除小推车节点 " + kn + " 个");
                                Bootstrap.FlushLog();
                            }
                        }
                        catch { }
                    }
                }
                
                
                if (NetPvp.Active)
                {
                    try { ApplyForceLevelFeatures(root); }
                    catch (Exception ex) { LogNetOnce("对战换卡池", ex); }
                }
                
                if (!ModSettings.AnyModActive()) return;
                
                if (IsSceneLoadingFast(root))
                {
                    if (ModSettings.ForceFog || ModSettings.CanChooseAll || ModSettings.GloveMode) ApplyForceLevelFeatures(root);
                    return;
                }
                
                if (ModSettings.MiddlePickup) ApplyMiddlePickup(root);
                
                RefreshRoleCache(root);
                
                
                
                if (ModSettings.PlantFullRange && ++_fullRangeTimer % 60 == 0) ApplyPlantFullRange();
                
                if (ModSettings.CrystalInfinite && ++_crystalTimer % 120 == 0) ApplyCrystalInfinite();
                if (ModSettings.InfiniteSun) ApplySun();
                if (ModSettings.InfiniteCoin) ApplyCoin(root);
                if (ModSettings.NoCooldown && ++_ncTimer % 30 == 0) ApplyNoCooldown(root);
                
                if (ModSettings.AlmanacAll && ++_almanacTimer % 30 == 0) SetAlmanacAllNow(root);
                
                
                
                if (ModSettings.IgnorePurple && ++_purpleTimer % 60 == 0)
                {
                    UnlockAllFeatures();
                    ForceUnlockPackets(root);
                }
                
                if (ModSettings.FogESP && ++_fogTimer % 30 == 0) ApplyFogESP(root);
                
                if (ModSettings.ClearCrater && ++_craterTimer % 60 == 0) ClearCraters(root);
                
                
                if (++_conveyorTimer % 30 == 0) ApplyConveyorFast(root);
                if (++_rainTimer % 30 == 0) ApplyRainFast(root);
                
                if (TrickAnyOn
                    && ++_trickTimer % 15 == 0) ApplyTrickFeatures(root);
                
                if (TrickConveyorOn && ++_trickCvTimer % 3 == 0) AutoTrickConveyorSlots(root);
                
                
                
                if (ModSettings.VaseRandom && ++_vaseTimer % 20 == 0) AutoRandomizeVases(root);
                
                
                
                
                
                if (ModSettings.SeedBankRandom) AutoRandomizeSeedBank(root);
                
                if ((ModSettings.VaseRandom || ModSettings.SeedBankRandom) && ++_rndDiagTimer >= 600)
                {
                    _rndDiagTimer = 0;
                    RandomEnvDiag(root);
                }
                
                if (ModSettings.ZombieColor || ModSettings.ZombieDance) ApplyZombieFun(root);
                
                if (ModSettings.BulletFollowMouse) ApplyBulletMouse(root);
                
                if (BulletModsActive()) ApplyBulletModsRuntime(root);
                
                if (ModSettings.PlantAutoFire && ++_autofireTimer % 30 == 0) ApplyPlantAutoFire(root);
                
                if (ModSettings.PlantAttackSpeed != 1.0f || ModSettings.ZombieAttackSpeed != 1.0f ||
                    ModSettings.PlantHP != 1.0f || ModSettings.ZombieHP != 1.0f ||
                    ModSettings.PlantInvincible || ModSettings.ZombieInvincible ||
                    ModSettings.PlantNoAttack || ModSettings.ZombieNoAttack || ModSettings.ZombieNoMove ||
                    ModSettings.ChomperFastSwallow ||   
                    _plantFireOrig.Count > 0)   
                {
                    if (++_combatTimer % 5 == 0) ApplyCombatMods(root);
                }
                
                if (false && ModSettings.GloveMode) ApplyGlove(root);   
                
                
                
                
                PropagateBossCharm();
                if ((ModSettings.CharmPlant || ModSettings.CharmZombie || ModSettings.BossCharmAura || _bossAuraSet.Count > 0 || _charmedSet.Count > 0) && ++_charmLoopTimer % 5 == 0)
                    ApplyCharmFromCache();
                
                
                
                if ((ModSettings.NoZombieSpawn || NetMirror.FreezeSpawnActive) && ++_noZombieTimer % 8 == 0)
                    RemoveZombiesForNoSpawn(root);
                
                
                
                
                SyncNativeGameSpeed(root, NetSession.InRoom);
                
                
                if ((ModSettings.CannonNoCooldown || ModSettings.CannonMultiShot > 1
                     || !string.IsNullOrEmpty(ModSettings.BulletType)) && ++_cannonTimer % 5 == 0)
                    ApplyCannonNoCooldown(root);
                
                if (ModSettings.IgnoreHouse && ++_houseTimer % 5 == 0) ApplyIgnoreHouse(root);
                
                if (ModSettings.IgnoreWarningLine && ++_warningTimer % 5 == 0) ApplyIgnoreWarningLine(root);
                
                if (ModSettings.WavePaused) ApplyWavePaused();
                
                TickTimeStop();
                TickWaveJump();
                
                if (ModSettings.SpawnMultiplier > 1 && ++_spawnMultTimer % 15 == 0) ApplySpawnMultiplier();
                
                
                if (ModSettings.ForceFog || ModSettings.CanChooseAll)
                    ApplyForceLevelFeatures(root);
                
                if (ModSettings.ForceRain && ++_forceRainTimer >= 180)
                {
                    _forceRainTimer = 0;
                    ApplyForceRainRuntime(root);
                }
                
                if (ModSettings.IgnoreRedLine && ++_redLineTimer % 10 == 0) ApplyIgnoreRedLine(root);
                
                if (ModSettings.PlantSquash || ModSettings.JellyMode) ApplyPlantSquash(root);
                
                if (ModSettings.BungiFastGrab || ModSettings.BungiIgnoreUmbrella || ModSettings.JackboxFastBomb ||
                    ModSettings.ZombiesFollowMouse || ModSettings.BungiSpawnJackbox)
                    ApplyBungiJackboxCheats(root);
                ApplyBungiAutoGrab(root);   
                
                if (++_projCacheTimer % 300 == 0) CacheProjectileKeys();
                
            }
            catch (System.Exception ex)
            {
                
                
                if (!_onFrameErrorLogged)
                {
                    _onFrameErrorLogged = true;
                    Bootstrap.Log("OnFrame 异常(首次): " + ex.GetType().Name + ": " + ex.Message);
                    Bootstrap.Log("  " + (ex.StackTrace != null ? ex.StackTrace.Replace("\n", "\n  ") : ""));
                    if (ex.InnerException != null)
                        Bootstrap.Log("  Inner: " + ex.InnerException.GetType().Name + ": " + ex.InnerException.Message);
                }
            }
        }

    }
}
