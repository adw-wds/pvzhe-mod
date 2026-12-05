using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 在线开玩（OnlinePlay）：按 id 拉详情 fileUrl -> 玩法 json -> 构造配置进 TowerDefense =====
        static Godot.HttpRequest _osPlay;
        static int _osPlayStage;
        static string _osPlayId = "";
        static string _osPlayMsg = "";
        // ---- 待进关（资源就绪后自动 ChangeScene）----
        static object _pendingEnterObj;
        /// <summary>待进关的关卡配置（玩法资源未就绪时排队；就绪后自动 ChangeScene）。</summary>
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

        /// <summary>每帧检查：等待 gameplay 资源就绪后自动进关（在线关卡 json 与普通关卡配置共用）。</summary>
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

        /// <summary>从本地玩法 json 文件进在线关（客户端已拉取玩法数据并注入 Name/Reward）。绕开游戏内网络层。</summary>
        public static string OnlinePlayFile(string path, string levelId = null)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return "err:no-path";
                // 关键：官方结算 AwardCreate 会 OnlineLevelPost(Global.enterLevelId,"completion") 回传服务器计通关人数；
                // 不进关设置它会用默认 "-1" -> 官网人数不涨。进关前把真实关卡 id 写进 Global.enterLevelId。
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

        /// <summary>在选卡/准备界面“确认开战”：触发 TowerDefenseControlNew.EmitViewBack（单人 GameReady 等待该事件后 ToGameRunning）。</summary>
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

        /// <summary>读取战斗控制对象当前状态字段（诊断用）。</summary>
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

        /// <summary>诊断：dump 战斗控制对象已注册的 feature 键、关卡配置 featureData/processName/finishMethod，
        /// 用于排查 headless 进关后为何没有注册 Wave 等 feature。</summary>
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

        /// <summary>统一“通关”：结算入口都是 levelControl.AwardCreate（Vase/普通 Wave 关的 Finish() 最终都调它），
        /// 直接触发即可出结算+存档；只有找不到 levelControl 时才退回 InstantWinAll 兜底。</summary>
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

        /// <summary>直接触发 levelControl.AwardCreate(pos)（内部 awardCreate 置位+删进度+EmitGameVictory+Online 奖励+Save+结算 UI）。
        /// 成功返回 "ok:..."，levelControl 缺失/方法缺失返回 null（由调用方走兜底）。</summary>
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

        /// <summary>通关钻石奖杯：胜利后在局内生成钻石（胜利奖励变钻石奖杯，替代纯金币）。不在局内则跳过。</summary>
        public static void AwardDiamondOnWin(int num = 10)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return;   // 不在局内
                CreateCurrency("Diamond", num);
                Bootstrap.Log("通关钻石奖杯: 生成钻石 x" + num);
            }
            catch (System.Exception ex) { Bootstrap.Log("钻石奖杯异常: " + ex.Message); }
        }

        /// <summary>一键通关全部：解锁全部功能 + 触发全局胜利 + 遍历所有关卡设置 Finish=1（真正通关）。</summary>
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
            // 真正通关所有关卡：遍历 GetLevelDictionary()，对每关设置 ["Key"]["Finish"] = 1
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
                        // 钻石奖牌条件（DragMenuSelectItemChapter.Init）：done(Finish>0) + mower(Mower) + finish(Difficult/Ultimate)
                        // 都满足 → 章节右下角显示 DIMOND_MEDAL 钻石奖牌；只设 Finish → 银色奖牌
                        val["Mower"] = true;
                        val["Difficult"] = true;
                        try { setVal.Invoke(inst, new object[] { key, val }); done++; } catch { }
                    }
                    // 保存
                    var save = gsmType.GetMethod("SaveGameConfig", Type.EmptyTypes);
                    if (save != null) { try { save.Invoke(inst, null); } catch { } }
                }
                Bootstrap.Log("一键通关全部: 已通关 " + done + " 个关卡（含钻石奖牌条件 Mower+Difficult）");
            }
            catch (System.Exception ex) { Bootstrap.Log("一键通关异常: " + ex.Message); }
            // 0.27 新增关卡不在存档字典里（未游玩/未解锁不注册）→ 额外遍历官方关卡注册表 LevelResource.json
            // 的 SaveKey 全部设 Finish=1+Mower+Difficult，覆盖 0.27 全部新关卡（Chapter9 等）。
            CompleteOfficialLevels();
        }

        /// <summary>遍历官方关卡注册表 Asset/Config/Level/LevelResource.json（0.27 全部关卡含新增）设 Finish=1+Mower+Difficult。
        /// 存档字典 GetLevelDictionary 只含已注册关卡，新关卡不在其中 → 必须从注册表补齐。</summary>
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

        /// <summary>递归收集官方关卡注册表 JSON 中所有 SaveKey（Variant/Dictionary/Array 混合结构）。
        /// 注意：Godot.Json.Data 及字典取值都是 Variant，必须先按 VariantType 解包再递归，否则收集不到。</summary>
        static void CollectSaveKeys(object data, System.Collections.Generic.List<string> keys)
        {
            try
            {
                if (data == null) return;
                // Variant 解包（Json.Data 顶层 + 嵌套取值都是 Variant）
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

        /// <summary>一键通关每日挑战：遍历 LevelDictionary，所有以 DailyLevel 开头的关卡设 Key.Finish=1 并保存。
        /// 每日挑战与在线关卡同结构存储（LevelDictionary["DailyLevel-日期-序号"]["Key"]["Finish"]）。</summary>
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

        /// <summary>刷怪显示名：从 GetPacketConfig(id).name 读取中文显示名（图鉴上的名字），失败回退 id。</summary>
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

        /// <summary>卡牌颜色分级（PACKET_TYPE：WHITE/GOLD/DIAMOND/COLOUR/STAR/ORIGINAL/ZOMBIE/COVER/GRAY）。</summary>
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

        /// <summary>图鉴简介：describe / handbookDescribe，做一次游戏本地化翻译。</summary>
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

        /// <summary>解锁已注册全局功能（紫卡/模式等限制）。只解锁 FeatureInit.json 里真实注册的 feature——
        /// 未注册的调 Unlock 会在游戏内部 GD.PushError 刷屏（每 5 秒 20+ 条×17 行栈）导致游戏/UI 卡死。
        /// 用 IsRegistered 预检（它是安全检查，不 PushError）。</summary>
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
                        // 只解锁已注册的（未注册的 Unlock 会内部 PushError 刷屏）
                        if (!(bool)isReg.Invoke(inst, new object[] { feats[i] })) continue;
                        unlock.Invoke(inst, new object[] { feats[i], false });
                        unlocked++;
                    }
                    catch { }
                }
                // 游戏内置开关：debugPacketOpenAll=true 打开所有卡包（紫卡可选）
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
                // 优先搜索主程序集（目标类型都在主程序集），避免其他程序集 GetType 抛异常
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
                // 兜底：搜索全部程序集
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

        /// <summary>图鉴全解：持续设置 plantShowAll=true（让图鉴打开时游戏分批加载全部条目）。
        /// 注意：默认不主动调用 InitPlant/InitZombie——那会让图鉴 Detach 并一次性重建全部条目导致卡死。
        /// forceRefresh=true（用户手动开开关）时若图鉴已打开，刷新一次让全解立即生效。</summary>
        public static void SetAlmanacAllNow(Node root, bool forceRefresh = false)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                WalkSetAlmanac(root, forceRefresh);
                // 优化：定时调用不刷日志（原每秒 2 次写盘），仅手动强制刷新记录一次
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
                        // 图鉴已打开且手动开启开关：主动刷新一次让全解立即生效（仅一次，用户主动操作）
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
        static bool _serverStarted;      // 外置修改器遥控服务已启动（首帧启动一次）
        static bool _onFrameErrorLogged;
        static bool _autoLoadDone;       // 自定义项目自动加载已完成（等游戏 config 就绪后一次性）
        static int _autoLoadTimer;       // 就绪轮询节流（每 30 帧探一次，避免每帧开销）
        static int _autoLoadWaits;       // 已等待次数（仅用于限制日志频率）
        public static void OnFrame(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                // 首次运行加载持久化设置（Bootstrap.Init 未被注入调用，这里补上；否则每次启动全默认）
                if (!_settingsLoaded)
                {
                    _settingsLoaded = true;
                    try
                    {
                        ModSettings.Load();
                        if (!ModSettings.ManualSaved) ModSettings.ForceAllOff();   // 未手动保存过 → 默认全部关闭
                        // 诊断：确认 Load 是否真实生效（重进游戏后这些值应对应 modsettings.txt）
                        Bootstrap.Log("ModSettings 已加载 InfiniteSun=" + ModSettings.InfiniteSun +
                            " NoCooldown=" + ModSettings.NoCooldown +
                            " BulletRandom=" + ModSettings.BulletRandom +
                            " CharmZombie=" + ModSettings.CharmZombie +
                            " UnlockPackets=" + ModSettings.UnlockPackets);
                    }
                    catch (System.Exception ex) { Bootstrap.Log("ModSettings.Load 异常: " + ex.Message); }
                }
                // 引擎渲染优化：★ 2026-10-16 改为【只在用户开了「低配渲染」时才自动应用】。
                //  原来无条件在首帧就锁 60fps + 强开垂直同步，用户实测「连满帧都到不了」——
                //  本可跑更高帧的机器被 MOD 悄悄锁死，而 MOD 不该猜引擎调度。
                //  外置修改器的「立即应用渲染优化」按钮行为不变，由用户显式触发。
                if (ModSettings.EngineLowRes) ApplyEnginePerfOnce();
                // 补全加载界面缺的步骤文案（让最耗时的角色资源加载阶段不再显示成「卡在 7/7」）
                RegisterLoadingTranslations();
                // ★ 后台预加载 1241 个 gameplay root（利用 OnFrame 比游戏资源加载早 ~24 秒的窗口）
                TickPrewarmGameplayResources();
                // 外置修改器遥控服务：首帧启动监听，每帧应用 /set 指令（PC 专用）
                if (!_serverStarted)
                {
                    _serverStarted = true;
                    try { RemoteServer.Start(); }
                    catch (System.Exception ex) { Bootstrap.Log("外置修改器启动异常: " + ex.Message); }
                }
                try { RemoteServer.Poll(); } catch { }
                // 待进关状态机：等 gameplay 资源就绪后自动 ChangeScene
                try { TickPendingEnter(); } catch { }
                // 皮肤分帧扫描（每帧几张，不阻塞主线程；空闲时零开销）
                TickSkinScan();
                // 自动存档已移除（改手动：仅外置修改器"保存设置"按钮写 modsettings.txt）
                // 图标分帧导出（制作器资源包，每帧处理几帧渲染）
                if (_iconExporting) TickIconExport(root);
                _consoleRoot = root;
                // 自定义项目自动加载：**必须等游戏 config 系统就绪**再扫描 custom_projects。
                // 首帧时 GetPacketIds 还是空的（游戏自己的 packet/config 库尚未建立），
                // 此时任何模板 id 都查不到，会把所有自定义项目误判成"模板名不存在"。
                // 所以这里用 GetPacketIds(true) 非空作为就绪判据——它正是模板解析依赖的能力，
                // 探测它本身即"用得上才算就绪"，而不是猜某个时间点。未就绪则不置 _autoLoadDone，下帧再试。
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
                // 游戏原生控制台（CommandManager）：主菜单/任意场景挂载开启（每 30 帧检测，切场景后重新挂）
                if (ModSettings.ConsoleEnabled && ++_consoleTimer % 30 == 0) EnableConsole(root);
                // Caps Lock 轮询兜底（事件监听+轮询双保险；官方 ~ 键由游戏自身 Command 动作处理不受影响）
                if (ModSettings.ConsoleEnabled)
                {
                    bool c = Input.IsPhysicalKeyPressed(Godot.Key.Capslock);
                    if (c && !_capPrev) ToggleConsoleIfIdle();
                    _capPrev = c;
                }
                // 自定义项目面板：F9 切换（边沿轮询，与 Caps Lock 同模式；不依赖控制台开关，始终生效）
                {
                    bool f9 = Input.IsPhysicalKeyPressed(Godot.Key.F9);
                    if (f9 && !_panelKeyPrev) { try { CustomProjectPanel.Toggle(); } catch { } }
                    _panelKeyPrev = f9;
                }
                // 自制关卡（阳光豆赌博）：卡槽/波次/种阳光豆随机生成（先于总开关快速路径，模式开启即跑）
                if (ModSettings.CustomLevelActive) CustomLevelTick(root);
                // 全局植物属性覆盖（所有关卡生效，制作器导出的 plant_overrides.txt）
                if (ModSettings.GlobalOverridesEnabled) ApplyGlobalOverrides();
                // ★★★ 作弊策略强制落地：独立于中继连接 ★★★
                //   CheatPolicy.Tick 原来挂在 NetSession.Tick 末尾，而 NetSession.Tick 开头有
                //   `if (_t == null) return;` —— 一旦中继连接断开/重连，作弊锁会静默失效，
                //   玩家又能随便开作弊。房主禁用作弊是硬承诺，不能依赖网络是否健在，
                //   所以这里单独驱动一次（内部 250ms 节流，房主自身也一样受限）。
                try { CheatPolicy.Tick(Time.GetTicksMsec()); }
                catch (Exception ex) { LogNetOnce("作弊策略", ex); }
                // ★★★ 联机会话必须放在总开关快速路径【之前】★★★
                //   AnyModActive() 只统计战斗/功能开关，【不含任何联机开关】。玩家把作弊全关掉
                //   （或被 CheatPolicy 联机时强制关闭）时它会返回 false，OnFrame 直接 return，
                //   于是 NetSession.Tick 永不执行 → 不 poll 中继连接 → 收不到服务器挑战帧
                //   → 永远卡在“已连上、未鉴权”。症状：连不上服务器、没有延迟、没有房间号、
                //   加密显示未启用（中继侧表现为 TCP 已建立但 15 秒读不到一个字节）。
                //   切场景/加载中同样要保持心跳，所以也放在 IsSceneLoadingFast 之前。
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
                // ★★★ 对战模式同样必须在总开关快速路径【之前】★★★
                //   原因和上面的联机会话一样：联机时 CheatPolicy 会强制关闭全部修改器开关，
                //   AnyModActive() 随即返回 false、OnFrame 提前 return —— 对战代码就永远跑不到。
                //   症状：分边能选（那是 NetSession 的事，在快速路径之前），但标靶僵尸不上、红线不画、
                //   僵尸卡槽不出、波次照常刷怪，即「只有选阵营有用，其他都没用」。
                try { NetPvp.Tick(root); }
                catch (Exception ex) { LogNetOnce("对战规则", ex); }
                try { PvpOverlay.Tick(root); }
                catch (Exception ex) { LogNetOnce("对战可视化", ex); }
                // ★ 僵尸卡不再走自绘浮窗（PvpShopUI / NetPvpUI 已删）——
                //   改用原版选卡界面：把关卡卡池换成 GeneralZombie 即可，
                //   卡槽、冷却、阳光扣费全部沿用原版交互，和植物方完全一致。
                try { PvpFillZombieTray(); }
                catch (Exception ex) { LogNetOnce("对战卡槽", ex); }
                // ★ 删小推车：**不需要任何注入窗口**，任何时候都能调。
                //   之前写在 ApplyForceLevelFeatures 里 —— 那个函数开头 if(ready) return，
                //   而日志一直是“battleGraphReady 已为 true”，所以那段代码**从来没执行到**，
                //   日志里连一行都没有。这就是“小推车还在”的原因。
                if (NetPvp.Active)
                {
                    // ★ 持续清理，不是只删一次。
                    //   用户反馈“小推车还是有、还会刷新” —— 游戏在关卡里会重新生成小推车，
                    //   一次性删掉很快就被补回来。改成每 60 帧扫一次场景把 TowerDefenseMower* 清掉。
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
                // ★ 对战换卡池（僵尸方用 GeneralZombie）：必须在 battleGraphReady 之前注入，
                //   且必须在 AnyModActive 快速路径之前 —— 联机时开关全关会被提前 return 掉。
                if (NetPvp.Active)
                {
                    try { ApplyForceLevelFeatures(root); }
                    catch (Exception ex) { LogNetOnce("对战换卡池", ex); }
                }
                // 总开关快速路径：所有战斗/功能开关全关 → 零开销退出（战斗场景最受益——每帧只读布尔字段）
                if (!ModSettings.AnyModActive()) return;
                // 加载/切场景中：跳过所有战斗功能（减少加载界面卡顿）；强制迷雾/强制选卡仍需在关卡加载窗口注入
                if (IsSceneLoadingFast(root))
                {
                    if (ModSettings.ForceFog || ModSettings.CanChooseAll || ModSettings.GloveMode) ApplyForceLevelFeatures(root);
                    return;
                }
                // 中键 / 长按提取：复制一张同样的卡进卡槽（只在开关打开时跑）
                if (ModSettings.MiddlePickup) ApplyMiddlePickup(root);
                // 共享角色缓存（植物/僵尸，每 60 帧刷新）——所有功能共用，避免各自全树遍历
                RefreshRoleCache(root);
                // 炮类/投手一次发射多枚（数量可调，每 30 帧应用一次）
                // 炮类一次多发已并入 ApplyCannonNoCooldown 的统一遍历（旧实现在这里调 ApplyCannonMultiShot，已删）
                // 全植物全图射程（每 60 帧应用一次）
                if (ModSettings.PlantFullRange && ++_fullRangeTimer % 60 == 0) ApplyPlantFullRange();
                // 无限水晶（每 2 秒检查，CrystalNum<10亿 才写档+保存）
                if (ModSettings.CrystalInfinite && ++_crystalTimer % 120 == 0) ApplyCrystalInfinite();
                if (ModSettings.InfiniteSun) ApplySun();
                if (ModSettings.InfiniteCoin) ApplyCoin(root);
                if (ModSettings.NoCooldown && ++_ncTimer % 30 == 0) ApplyNoCooldown(root);
                // 图鉴全解：持续设置 plantShowAll（不主动 Init，避免卡顿）；无论图鉴何时打开都生效
                if (ModSettings.AlmanacAll && ++_almanacTimer % 30 == 0) SetAlmanacAllNow(root);
                // 无视紫卡限制：解锁全局功能 + 卡牌解锁。
                // 注意：不能调 AddPlantGridTypeAll（给植物补 PLANT 会让 ProcessPacketPick 走合体分支，
                // FindPlantInCell 要求格子里已有植物 → 空地种不了）。紫卡能单独放靠 CanPacketPlant 恒 true（patcher 注入）。
                if (ModSettings.IgnorePurple && ++_purpleTimer % 60 == 0)
                {
                    UnlockAllFeatures();
                    ForceUnlockPackets(root);
                }
                // 迷雾透视：隐藏 fogNode（降频 30 帧，够快不卡）
                if (ModSettings.FogESP && ++_fogTimer % 30 == 0) ApplyFogESP(root);
                // 清除弹坑（降频 60 帧，弹坑删除不需要太快）
                if (ModSettings.ClearCrater && ++_craterTimer % 60 == 0) ClearCraters(root);
                // 传送带加速送卡 / 种子雨加速掉落：无条件每 30 帧调用一次，
                // 内部按开关状态设置 interval（开=压缩到 0.3，关=恢复原值），避免关闭后仍生效。
                if (++_conveyorTimer % 30 == 0) ApplyConveyorFast(root);
                if (++_rainTimer % 30 == 0) ApplyRainFast(root);
                // 刷出物篡改引擎（老虎机盲盒/种子雨 卡池锁定为目标池）：每 15 帧应用一次
                if (TrickAnyOn
                    && ++_trickTimer % 15 == 0) ApplyTrickFeatures(root);
                // 传送带卡槽篡改：TrickConveyor + 目标池时每 3 帧把传送带上的卡替换成目标池
                if (TrickConveyorOn && ++_trickCvTimer % 3 == 0) AutoTrickConveyorSlots(root);
                // 联机会话（M2：房间/名单/开战/光标）已上移到总开关快速路径【之前】执行，
                // 否则关闭全部作弊开关后 NetSession.Tick 不再运行，联机直接失效。
                // 罐子内物品随机（自动）：进罐子关卡自动随机一次 + 强制显示内容（透视，不用暂停）
                if (ModSettings.VaseRandom && ++_vaseTimer % 20 == 0) AutoRandomizeVases(root);
                // 卡槽卡牌随机 / 篡改（自动）：进关卡把底部种子卡槽/传送带槽里的卡替换成目标卡。
                // SeedBankEveryFrame=true → 每帧尝试（1 帧 1 刷）；false → 每 10 帧。
                // ★ D 组：AutoRandomizeSeedBank 内部已改成「每帧只刷 1 张卡（轮转指针）」，
                //   所以这里不再需要 %10 节流——旧写法每 10 帧把整排卡一次性全刷，
                //   那一帧内要做 N 次 Duplicate+Init+重建贴图，正是「太慢」的根源。
                if (ModSettings.SeedBankRandom) AutoRandomizeSeedBank(root);
                // 随机环境诊断（任一随机开关开启时每 10 秒报告一次当前罐子/卡槽数量，方便排查）
                if ((ModSettings.VaseRandom || ModSettings.SeedBankRandom) && ++_rndDiagTimer >= 600)
                {
                    _rndDiagTimer = 0;
                    RandomEnvDiag(root);
                }
                // 趣味：僵尸变色 / 跳舞（每帧持续设置，避免被游戏覆盖）
                if (ModSettings.ZombieColor || ModSettings.ZombieDance) ApplyZombieFun(root);
                // 子弹跟随鼠标：每帧拉（平滑不卡）
                if (ModSettings.BulletFollowMouse) ApplyBulletMouse(root);
                // 运行时子弹 mod（追踪/随机/自定义）：Spawn 完全原版（不再注入，规避 readonly ref IL 风险曾致攻击卡/没子弹）
                if (BulletModsActive()) ApplyBulletModsRuntime(root);
                // 自动开火（全图锁敌）：放宽 FireComponent 射程，让游戏原生自动开火（独立开关 PlantAutoFire）
                if (ModSettings.PlantAutoFire && ++_autofireTimer % 30 == 0) ApplyPlantAutoFire(root);
                // 战斗增强：攻速 / 血量 / 无敌 / 禁攻击 / 禁移动（降频到每 5 帧，避免每帧全树递归+反射卡顿）
                if (ModSettings.PlantAttackSpeed != 1.0f || ModSettings.ZombieAttackSpeed != 1.0f ||
                    ModSettings.PlantHP != 1.0f || ModSettings.ZombieHP != 1.0f ||
                    ModSettings.PlantInvincible || ModSettings.ZombieInvincible ||
                    ModSettings.PlantNoAttack || ModSettings.ZombieNoAttack || ModSettings.ZombieNoMove ||
                    ModSettings.ChomperFastSwallow ||   // 大嘴花秒吞咽（只开这个也要调 ApplyCombatMods）
                    _plantFireOrig.Count > 0)   // 有残留 fireInterval 修改（植物攻速曾开过）→ 开关全关也要调用恢复
                {
                    if (++_combatTimer % 5 == 0) ApplyCombatMods(root);
                }
                // 原生手套（GloveMode）：由游戏正常初始化加载 GloveManager（在 ApplyForceLevelFeatures 注入 featureData）
                if (false && ModSettings.GloveMode) ApplyGlove(root);   // 鼠标模拟已停用，改用游戏原生手套
                // 魅惑植物/僵尸：每 5 帧从共享缓存遍历应用（内部按开关魅惑/还原，%10 分摊防卡顿）。
                // 开关全关但场上还有残留魅惑角色（_charmedSet 非空）时也要跑 → 还原。
                // 魅惑 boss 光环（C 组）：每 30 帧重算一次「被魅惑僵王覆盖的僵尸」，
                // 必须在 ApplyCharmFromCache 之前跑，后者才看得到最新的光环集合。
                PropagateBossCharm();
                if ((ModSettings.CharmPlant || ModSettings.CharmZombie || ModSettings.BossCharmAura || _bossAuraSet.Count > 0 || _charmedSet.Count > 0) && ++_charmLoopTimer % 5 == 0)
                    ApplyCharmFromCache();
                // 禁止出僵尸：每 15 帧清理场上僵尸。
                // ★ 联机镜像模式下只清【本地波次刷出来的】那一批，保留房主同步过来的真僵尸
                //   （旧写法无条件 RemoveAllZombies 会把镜像僵尸一起删了 → 客机永远没僵尸）。
                if ((ModSettings.NoZombieSpawn || NetMirror.FreezeSpawnActive) && ++_noZombieTimer % 8 == 0)
                    RemoveZombiesForNoSpawn(root);
                // ★ 对战模式的四个 Tick 已上移到总开关快速路径【之前】，此处不再重复调用
                // ★ 联机：禁用游戏【原生】的加速选项（CommandManager「速度」页的 GameSpeedSlider）
                //   它直接写 Global.TimeScale → Engine.TimeScale，跟 MOD 的 GameSpeed 是同一个量却互不知情，
                //   只锁 MOD 那一侧拦不住玩家用游戏 UI 加速 → 两端时间流速不同 = 同步失败。
                SyncNativeGameSpeed(root, NetSession.InRoom);
                // 炮类（玉米加农炮等）统一处理：换炮弹 / 一次多发 / 无冷却。
                // 三个功能共用一次场景树遍历，任一个开启就跑；每 5 帧一次（发射检测需要足够密度）。
                if ((ModSettings.CannonNoCooldown || ModSettings.CannonMultiShot > 1
                     || !string.IsNullOrEmpty(ModSettings.BulletType)) && ++_cannonTimer % 5 == 0)
                    ApplyCannonNoCooldown(root);
                // 无视僵尸进家：持续重置失败流程（僵尸进家不判失败，每 5 帧）
                if (ModSettings.IgnoreHouse && ++_houseTimer % 5 == 0) ApplyIgnoreHouse(root);
                // 僵尸碰到警戒线不失败：预置 _triggered=true 阻止 GameFail（每 5 帧）
                if (ModSettings.IgnoreWarningLine && ++_warningTimer % 5 == 0) ApplyIgnoreWarningLine(root);
                // 波次暂停：设官方 CommandManager.debugWavePaused（每帧保持，波次不推进）
                if (ModSettings.WavePaused) ApplyWavePaused();
                // ★ E 组：时停（PC 版按住 Shift）+ 无尽跳轮推进
                TickTimeStop();
                TickWaveJump();
                // 刷怪倍数：波次变化时把 Spawn Num × 倍数（每 15 帧检查）
                if (ModSettings.SpawnMultiplier > 1 && ++_spawnMultTimer % 15 == 0) ApplySpawnMultiplier();
                // 强制关卡功能（强制迷雾/强制选卡）：在关卡 feature 创建前（_battleGraphReady=false 窗口）注入 featureData。
                // 每帧检测（窗口很短，% 定时会错过导致注入失败）。
                if (ModSettings.ForceFog || ModSettings.CanChooseAll)
                    ApplyForceLevelFeatures(root);
                // 强制种子雨（运行时模拟，必定生效）：每 3 秒随机在地图刷一张随机植物卡掉落
                if (ModSettings.ForceRain && ++_forceRainTimer >= 180)
                {
                    _forceRainTimer = 0;
                    ApplyForceRainRuntime(root);
                }
                // 无视红线：红线（警戒线）区域也能种植物/僵尸（禁掉警戒线检测节点 + 种植本就无限制）
                if (ModSettings.IgnoreRedLine && ++_redLineTimer % 10 == 0) ApplyIgnoreRedLine(root);
                // Q弹/果冻模式：植物+僵尸向下压扁/向上拉伸 + 果冻左右摇摆（缓存后每帧设置，流畅）
                if (ModSettings.PlantSquash || ModSettings.JellyMode) ApplyPlantSquash(root);
                // 飞贼/小丑组合技（秒偷/无视保护伞/秒炸+瞬移/吸附鼠标/偷后生成小丑；每帧，数量少开销小）
                if (ModSettings.BungiFastGrab || ModSettings.BungiIgnoreUmbrella || ModSettings.JackboxFastBomb ||
                    ModSettings.ZombiesFollowMouse || ModSettings.BungiSpawnJackbox)
                    ApplyBungiJackboxCheats(root);
                ApplyBungiAutoGrab(root);   // 全图生成的飞贼自动抓取（waitGrab=true）
                // 子弹列表缓存：每 5 秒尝试一次（主菜单/战斗都能拿到，成功后写缓存文件，面板下拉不再依赖进战斗）
                if (++_projCacheTimer % 300 == 0) CacheProjectileKeys();
                // 联机功能已移除
            }
            catch (System.Exception ex)
            {
                // 诊断：OnFrame 内任何异常都会导致后续功能全部失效（总开关被吞），必须暴露出来
                // 优化：只记录首次（含完整堆栈+Inner），避免每帧重复抛异常写盘拖慢游戏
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
