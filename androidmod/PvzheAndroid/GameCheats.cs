using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    
    public class ConsoleInputCatcher : Godot.Node
    {
        public override void _Input(Godot.InputEvent e)
        {
            try
            {
                if (e is Godot.InputEventKey k && k.Pressed && !k.Echo)
                {
                    if (k.PhysicalKeycode == Godot.Key.Volumedown || k.Keycode == Godot.Key.Volumedown
                        || k.PhysicalKeycode == Godot.Key.Volumeup || k.Keycode == Godot.Key.Volumeup)
                        GameCheats.ToggleConsoleIfIdle();
                }
            }
            catch { }
        }
    }

    
    
    
    
    public static partial class GameCheats
    {
        private static Type _tdmType;
        private static Type _rmType;   
        private static PropertyInfo _instanceProp;
        private static MethodInfo _getSun;
        private static MethodInfo _setSun;
        private static MethodInfo _coinSetNum;
        private static int _ncTimer;
        private static int _ncLogTimer;
        private static int _almanacTimer;
        private static int _purpleTimer;
        private static int _unlockTimer;   
        private static Type _attackCompType;
        private static bool _asLogged;
        private static bool _hpLogged;
        private static bool _charmLogged;
        private static bool _charmImmuneLogged;   
        private static int _combatLogTimer;
        private static int _combatTimer;

        
        public static void SkipWaveWait() { InvokeCommand("SkipWaveWait"); }
        
        public static void SkipFinalWave() { InvokeCommand("SkipToFinalWave"); }
        
        public static void SkipWave() { InvokeCommand("SkipToWave"); }

        
        static object GetSingleton(Type t)
        {
            try
            {
                var p = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(null);
                var f = t.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                if (f != null) return f.GetValue(null);
            }
            catch { }
            return null;
        }

        
        
        public static class CustomLevelSource
        {
            
            public const string TestLevelPath = "res://Asset/Config/Level/TowerDefense/Test/LevelTest.tres";

            
            public static object GetTestLevelConfig()
            {
                try { return Godot.GD.Load(TestLevelPath); }
                catch (System.Exception ex) { Bootstrap.Log("测试关卡: 加载配置异常 " + ex.Message); return null; }
            }
        }

        
        
        
        public static void LaunchTestLevel()
        {
            try
            {
                object cfg = CustomLevelSource.GetTestLevelConfig();
                if (cfg == null) { Bootstrap.Log("测试关卡: 配置加载失败 " + CustomLevelSource.TestLevelPath); return; }
                EnterLevelWithConfig(cfg);
            }
            catch (System.Exception ex) { Bootstrap.Log("测试关卡异常: " + ex.Message); }
        }

        
        static void EnterLevelWithConfig(object cfg, string mode = "LoadLevel")
        {
            try
            {
                var tdm = FindType("TowerDefenseManager");
                if (tdm == null) { Bootstrap.Log("进入对局: 找不到 TowerDefenseManager"); return; }
                var tdmInst = GetSingleton(tdm);
                if (tdmInst == null) { Bootstrap.Log("进入对局: TowerDefenseManager.Instance 为空"); return; }
                var cfgF = FindFieldInfo(tdmInst, "currentLevelConfig");
                if (cfgF == null) { Bootstrap.Log("进入对局: 找不到 currentLevelConfig 字段"); return; }
                cfgF.SetValue(tdmInst, cfg);
                var gl = FindType("Global");
                if (gl != null)
                {
                    var gInst = GetSingleton(gl);
                    var modeP = gl.GetProperty("enterLevelMode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (gInst != null && modeP != null)
                    {
                        var setter = modeP.GetSetMethod(true);
                        if (setter != null) setter.Invoke(gInst, new object[] { mode });
                    }
                }
                var sm = FindType("SceneManager");
                if (sm == null) { Bootstrap.Log("进入对局: 找不到 SceneManager"); return; }
                var smInst = GetSingleton(sm);
                var cs = sm.GetMethod("ChangeScene", new Type[] { typeof(string), typeof(bool) });
                if (smInst == null || cs == null) { Bootstrap.Log("进入对局: SceneManager/ChangeScene 不可用"); return; }
                cs.Invoke(smInst, new object[] { "TowerDefense", true });
                Bootstrap.Log("进入对局 TowerDefense 配置=" + cfg.GetType().Name);
            }
            catch (System.Exception ex) { Bootstrap.Log("进入对局异常: " + ex.Message); }
        }

        
        
        public static void InstantWinAll()
        {
            bool waveOk = TryInstantWinWave();
            bool emitOk = false;
            try
            {
                var t = FindType("BattleEventBus");
                if (t == null) { Bootstrap.Log("跳关: 找不到 BattleEventBus"); return; }
                var instField = t.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = instField != null ? instField.GetValue(null) : null;
                if (inst == null) { Bootstrap.Log("跳关: BattleEventBus.Instance 为空"); return; }
                var m = t.GetMethod("EmitGameVictory", Type.EmptyTypes);
                if (m != null) { m.Invoke(inst, null); emitOk = true; Bootstrap.Log("跳关: EmitGameVictory 已触发"); }
                else Bootstrap.Log("跳关: 找不到 EmitGameVictory");
            }
            catch (System.Exception ex) { Bootstrap.Log("跳关异常: " + ex.Message); }
            
            InvokeCommand("InstantWin");
            
            try { if (_lastRoot != null) KillAllZombies(_lastRoot); } catch { }
            Bootstrap.Log("跳关完成: wave=" + waveOk + " emit=" + emitOk);
        }

        
        
        static bool TryInstantWinWave()
        {
            try
            {
                var wt = FindType("TowerDefenseBattleFeatureWave");
                if (wt == null) { Bootstrap.Log("跳关: 找不到 TowerDefenseBattleFeatureWave"); return false; }
                var instF = wt.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                var wave = instF != null ? instF.GetValue(null) : null;
                if (wave == null || !GodotObject.IsInstanceValid(wave as GodotObject)) { Bootstrap.Log("跳关: Wave.Instance 为空"); return false; }
                SetPropOrField(wave, "waveStart", true);
                SetPropOrField(wave, "waveFinal", true);
                SetPropOrField(wave, "awaitSpawn", false);
                var emit = FindMethodExact(wt, "EmitFinal", Type.EmptyTypes);
                if (emit != null) emit.Invoke(wave, null);
                Bootstrap.Log("跳关: Wave 最终波已触发 (waveFinal=true + EmitFinal)");
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("跳关 Wave 异常: " + ex.Message); return false; }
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
        static bool _settingsLoadedDiag;
        static bool _onFrameErrorLogged;
        static int _logFlushTimer;
        public static void OnFrame(Node root)
        {
            
            bool _pd = ModSettings.PerfDiag;
            ulong _pfStart = 0, _pfNet0 = 0, _pfNet1 = 0;
            if (_pd) _pfStart = Time.GetTicksUsec();
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                _lastRoot = root;
                
                LogBattleStart(root);
                
                if (!_settingsLoaded)
                {
                    _settingsLoaded = true;
                    try { ModSettings.Load(); Bootstrap.Log("ModSettings 已加载"); }
                    catch (System.Exception ex) { Bootstrap.Log("ModSettings.Load 异常: " + ex.Message); }
                }
                else if (!_settingsLoadedDiag) { _settingsLoadedDiag = true; Bootstrap.Log("settingsLoaded 初始为 true（异常）"); }
                
                RegisterLoadingTranslations();
                
                TickPrewarmGameplayResources();
                
                TickSkinScan();
                
                if (++_saveTimer >= 300) { _saveTimer = 0; ModSettings.Save(); }
                
                if (_iconExporting) TickIconExport(root);
                
                if (++_logFlushTimer >= 600) { _logFlushTimer = 0; Bootstrap.FlushLog(); }
                
                if (ModSettings.CustomLevelActive) CustomLevelTick(root);
                
                if (ModSettings.GlobalOverridesEnabled) ApplyGlobalOverrides(root);
                _consoleRoot = root;
                
                if (ModSettings.ConsoleEnabled && ++_consoleTimer % 30 == 0) EnableConsole(root);
                
                if (ModSettings.ConsoleEnabled)
                {
                    bool c = Input.IsPhysicalKeyPressed(Godot.Key.Volumedown) || Input.IsPhysicalKeyPressed(Godot.Key.Volumeup);
                    if (c && !_capPrev) ToggleConsoleIfIdle();
                    _capPrev = c;
                }
                
                
                
                try { CheatPolicy.Tick(Time.GetTicksMsec()); }
                catch (Exception ex) { LogNetOnce("作弊策略", ex); }
                
                
                
                
                
                
                if (NetSession.State != NetState.Offline)
                {
                    try { NetSession.Tick(root); }
                    catch (Exception ex) { LogNetOnce("联机会话", ex); }
                }
                if (_pd) _pfNet0 = Time.GetTicksUsec();
                try { NetUI.Tick(root); }
                catch (Exception ex) { LogNetOnce("联机面板", ex); }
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
                
                
                if (NetPvp.Active && ++_pvpMowerTimer >= 60)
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
                        }
                        int kn = NetKillMowerNodes();
                        if (kn > 0) { Bootstrap.Log("对战：清除小推车节点 " + kn + " 个"); Bootstrap.FlushLog(); }
                    }
                    catch { }
                }
                try { TickPendingEnter(); } catch { }
                if (_pd) _pfNet1 = Time.GetTicksUsec();
                
                if (!ModSettings.AnyModActive()) { if (_pd) PerfAcc(_pfStart, _pfNet0, _pfNet1, 0); return; }
                
                if (IsSceneLoadingFast(root))
                {
                    if (ModSettings.ForceFog || ModSettings.CanChooseAll || ModSettings.GloveMode) ApplyForceLevelFeatures(root);
                    return;
                }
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
                
                
                NetCursor.Tick(root);
                
                if (ModSettings.VaseRandom && ++_vaseTimer % 20 == 0) AutoRandomizeVases(root);
                
                
                if (ModSettings.SeedBankRandom && (ModSettings.SeedBankEveryFrame || ++_sbTimer % 10 == 0)) AutoRandomizeSeedBank(root);
                
                if ((ModSettings.VaseRandom || ModSettings.SeedBankRandom) && ++_rndDiagTimer >= 600)
                {
                    _rndDiagTimer = 0;
                    RandomEnvDiag(root);
                }
                
                if (!ModSettings.NoFlicker && (ModSettings.ZombieColor || ModSettings.ZombieDance ||
                    ModSettings.ZombiesFollowMouse)) ApplyZombieFun(root);
                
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
                
                
                
                
                
                if ((ModSettings.NoZombieSpawn || NetMirror.FreezeSpawnActive) && ++_noZombieTimer % 8 == 0)
                    RemoveZombiesForNoSpawn(root);
                
                
                if (ModSettings.CannonMultiShot > 1 && ++_multiTimer % 30 == 0) ApplyCannonMultiShot(root);
                
                if (ModSettings.PlantFullRange && ++_fullRangeTimer % 60 == 0) ApplyPlantFullRange(root);
                
                if (ModSettings.CrystalInfinite && ++_crystalTimer % 120 == 0) ApplyCrystalInfinite();
                
                if (ModSettings.CannonNoCooldown && ++_cannonTimer % 15 == 0) ApplyCannonNoCooldown(root);
                
                if (ModSettings.IgnoreHouse && ++_houseTimer % 5 == 0) ApplyIgnoreHouse(root);
                
                if (ModSettings.IgnoreWarningLine && ++_warningTimer % 5 == 0) ApplyIgnoreWarningLine(root);
                
                if (ModSettings.WavePaused) ApplyWavePaused();
                
                if (ModSettings.SpawnMultiplier > 1 && ++_spawnMultTimer % 15 == 0) ApplySpawnMultiplier();
                
                
                
                if (ModSettings.ForceFog || ModSettings.CanChooseAll || ModSettings.GloveMode)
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
                
                if (ModSettings.ZombieNoAttack || ModSettings.PlantNoAttack) ApplyNoAttackAnimLock(root);
                
                if (_pd) PerfAcc(_pfStart, _pfNet0, _pfNet1, Time.GetTicksUsec());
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
                    
                    try { Bootstrap.FlushLog(); } catch { }
                }
            }
        }

        
        
        
        
        static long _pfPre, _pfNet, _pfFeat;
        static int _pfFrames;
        static ulong _pfWindowMs;

        static void PerfAcc(ulong start, ulong net0, ulong net1, ulong end)
        {
            try
            {
                if (net0 > start) _pfPre += (long)(net0 - start);
                if (net1 > net0) _pfNet += (long)(net1 - net0);
                if (end > net1) _pfFeat += (long)(end - net1);
                _pfFrames++;
                ulong now = Time.GetTicksMsec();
                if (_pfWindowMs == 0) { _pfWindowMs = now; Bootstrap.Log("性能诊断已启用（10 秒后输出均值）"); return; }
                if (now - _pfWindowMs < 10_000 || _pfFrames <= 0) return;

                long tot = _pfPre + _pfNet + _pfFeat;
                Bootstrap.Log("性能(均值us): 准备=" + (_pfPre / _pfFrames) + " 联机=" + (_pfNet / _pfFrames) +
                              " 功能=" + (_pfFeat / _pfFrames) + " 合计=" + (tot / _pfFrames) + "  帧数=" + _pfFrames);
                _pfPre = _pfNet = _pfFeat = 0;
                _pfFrames = 0;
                _pfWindowMs = now;
            }
            catch { }
        }

        
        
        
        
        
        
        
        
        
        
        static int _forceDrawCounter;
        static long _fdCount, _fdTicks;
        static long _fdLastReportTick = -1;
        const int ForceDrawInterval = 32;  
        
        
        
        
        
        
        public static void ForceDrawThrottled()
        {
            try
            {
                if (++_forceDrawCounter % ForceDrawInterval != 0) return;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                try { RenderingServer.ForceDraw(); } catch { }
                long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
                _fdTicks += dt;
                _fdCount++;
                
                if (_fdCount % 40 == 0)
                {
                    long now = System.Diagnostics.Stopwatch.GetTimestamp();
                    
                    if (_fdLastReportTick < 0 || (now - _fdLastReportTick) * 1000 / System.Diagnostics.Stopwatch.Frequency > 300)
                    {
                        _fdLastReportTick = now;
                        double avgMs = _fdTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / _fdCount;
                        Bootstrap.Log("[加载绘制] 次数=" + _fdCount + " 平均单次=" + avgMs.ToString("F2") + "ms 累计=" +
                            (_fdTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("F0") + "ms");
                    }
                }
            }
            catch { }
        }

        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        static bool _lazyCharOn;
        static readonly System.Collections.Generic.HashSet<string> _lazyPending =
            new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        static readonly System.Collections.Generic.Dictionary<string, string> _lazyNameToPath =
            new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);

        
        static object GetRmInstance()
        {
            try
            {
                var t = System.Type.GetType("ResourceManager") ?? FindTypeByName("ResourceManager");
                if (t == null) return null;
                var p = t.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (p != null) return p.GetValue(null);
                var f = t.GetField("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                return f?.GetValue(null);
            }
            catch { return null; }
        }

        static System.Type FindTypeByName(string name)
        {
            try
            {
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        var t = asm.GetType(name, false);
                        if (t != null) return t;
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        
        static object RmMember(object rm, string name)
        {
            try
            {
                if (rm == null) return null;
                var t = rm.GetType();
                var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
                if (p != null) return p.GetValue(rm);
                var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
                return f?.GetValue(rm);
            }
            catch { return null; }
        }

        
        
        
        public static System.Collections.Generic.Dictionary<string, Resource> TryLazyCharacterSceneRoots(
            System.Collections.Generic.IReadOnlyList<string> paths, string category)
        {
            try
            {
                
                
                
                
                
                
                
                
                return null;

                if (category != "CharacterScene") return null;
                if (paths == null || paths.Count == 0) return null;

                
                
                
                
                
                
                if (!_lazyCharOn)
                {
                    _lazyCharOn = true;
                    try
                    {
                        var fa = FileAccess.Open("res://Asset/Config/Character/CharacterResource.json", FileAccess.ModeFlags.Read);
                        if (fa != null)
                        {
                            string txt = fa.GetAsText();
                            fa.Close();
                            var json = new Json();
                            if (json.Parse(txt) == Error.Ok)
                            {
                                foreach (var kv in json.Data.AsGodotDictionary())
                                {
                                    string name = kv.Key.AsString();
                                    if (string.IsNullOrEmpty(name)) continue;
                                    var body = kv.Value.AsGodotDictionary();
                                    if (body == null || !body.ContainsKey("Scene")) continue;
                                    string uid = body["Scene"].AsString();
                                    if (string.IsNullOrEmpty(uid)) continue;
                                    string path = uid;
                                    if (uid.StartsWith("uid://"))
                                    {
                                        try { path = ResourceUid.UidToPath(uid); } catch { }
                                    }
                                    if (string.IsNullOrEmpty(path)) continue;
                                    _lazyNameToPath[name] = path;
                                    _lazyPending.Add(name);
                                }
                            }
                        }
                    }
                    catch (System.Exception ex) { Bootstrap.Log("[角色懒加载] 读注册表异常: " + ex.Message); }
                    if (_lazyNameToPath.Count == 0)
                    {
                        _lazyCharOn = false;      
                        Bootstrap.Log("[角色懒加载] 取不到角色注册表，已放弃（走原本全量加载）");
                        return null;
                    }
                    Bootstrap.Log("[角色懒加载] 已启用，跳过启动加载的角色数=" + _lazyNameToPath.Count);
                }

                
                var d = new System.Collections.Generic.Dictionary<string, Resource>(System.StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < paths.Count; i++)
                {
                    string p = paths[i];
                    if (string.IsNullOrEmpty(p)) continue;
                    d[p] = new PackedScene();
                }
                return d;
            }
            catch (System.Exception ex)
            {
                _lazyCharOn = false;
                Bootstrap.Log("[角色懒加载] 构造占位失败，回退全量加载: " + ex.Message);
                return null;
            }
        }

        
        public static void EnsureCharacterSceneLoaded(string characterName)
        {
            try
            {
                if (!_lazyCharOn || string.IsNullOrEmpty(characterName)) return;
                if (!_lazyPending.Contains(characterName)) return;
                string path;
                if (!_lazyNameToPath.TryGetValue(characterName, out path) || string.IsNullOrEmpty(path)) return;

                var res = GD.Load(path) as PackedScene;
                if (res == null) { Bootstrap.Log("[角色懒加载] 加载失败: " + characterName + " @ " + path); return; }

                var rm = GetRmInstance();
                var dict = RmMember(rm, "TOWERDEFENSE_CHARCATERS") as System.Collections.IDictionary;
                if (dict == null) return;
                dict[characterName] = res;
                _lazyPending.Remove(characterName);
            }
            catch (System.Exception ex) { Bootstrap.Log("[角色懒加载] 异常（该角色回退为空场景）: " + ex.Message); }
        }

        
        
        
        
        
        
        
        
        
        
        
        
        
        
        static bool _pwKick, _pwDone;
        static System.Collections.Generic.List<string> _pwPaths;
        static int _pwReqCursor, _pwLoaded, _pwFailed;
        static readonly System.Collections.Generic.List<Resource> _pwKeepAlive = new System.Collections.Generic.List<Resource>(1400);
        static ulong _pwT0;
        const int PwReqPerFrame = 32;      
        
        
        

        public static void TickPrewarmGameplayResources()
        {
            try
            {
                if (!_pwKick) { _pwKick = true; PwKickoff(); }
                if (_pwDone || _pwPaths == null || _pwPaths.Count == 0) return;
                PwPump();
            }
            catch (System.Exception ex)
            {
                _pwDone = true;
                Bootstrap.Log("[预加载] 异常，已停止（不影响功能）: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        static void PwKickoff()
        {
            _pwT0 = Time.GetTicksMsec();
            _pwPaths = new System.Collections.Generic.List<string>(1400);
            try
            {
                var fa = FileAccess.Open("res://Asset/Config/Character/FullGameplayResources.json", FileAccess.ModeFlags.Read);
                if (fa == null) { Bootstrap.Log("[预加载] 打不开 manifest，跳过"); _pwDone = true; return; }
                string txt = fa.GetAsText();
                fa.Close();
                var json = new Json();
                if (json.Parse(txt) != Error.Ok) { Bootstrap.Log("[预加载] manifest 解析失败，跳过"); _pwDone = true; return; }
                var d = json.Data.AsGodotDictionary();
                
                
                
                
                
                
                var keys = new string[] { "characterSceneRoots" };
                foreach (var key in keys)
                {
                    if (!d.ContainsKey(key)) continue;
                    try
                    {
                        foreach (var v in d[key].AsGodotArray())
                        {
                            string s = v.AsString();
                            if (!string.IsNullOrEmpty(s)) _pwPaths.Add(s);
                        }
                    }
                    catch { }
                }
            }
            catch (System.Exception ex)
            {
                Bootstrap.Log("[预加载] 读取异常，跳过: " + ex.Message);
                _pwDone = true;
                return;
            }
            if (_pwPaths.Count == 0) { _pwDone = true; return; }
            Bootstrap.Log("[预加载] 开始，待处理 root=" + _pwPaths.Count);
        }

        static void PwPump()
        {
            
            int reqEnd = _pwReqCursor + PwReqPerFrame;
            if (reqEnd > _pwPaths.Count) reqEnd = _pwPaths.Count;
            for (; _pwReqCursor < reqEnd; _pwReqCursor++)
            {
                try { ResourceLoader.LoadThreadedRequest(_pwPaths[_pwReqCursor], "", false); } catch { }
            }
            if (_pwReqCursor < _pwPaths.Count) return;   

            
            int pending = 0;
            for (int i = _pwPaths.Count - 1; i >= 0; i--)
            {
                ResourceLoader.ThreadLoadStatus st;
                try { st = ResourceLoader.LoadThreadedGetStatus(_pwPaths[i]); }
                catch { _pwPaths.RemoveAt(i); continue; }
                if (st == ResourceLoader.ThreadLoadStatus.InProgress) { pending++; continue; }
                if (st == ResourceLoader.ThreadLoadStatus.Loaded)
                {
                    
                    
                    try
                    {
                        var res = ResourceLoader.LoadThreadedGet(_pwPaths[i]);
                        if (res != null) { _pwKeepAlive.Add(res); _pwLoaded++; }
                    }
                    catch { }
                }
                else _pwFailed++;
                _pwPaths.RemoveAt(i);      
            }
            if (pending == 0)
            {
                _pwDone = true;
                Bootstrap.Log("[预加载] 完成 成功=" + _pwLoaded + " 失败=" + _pwFailed +
                    " 耗时=" + (Time.GetTicksMsec() - _pwT0) + "ms");
            }
        }

        
        
        
        
        
        
        
        static bool _loadingTrDone;
        public static void RegisterLoadingTranslations()
        {
            if (_loadingTrDone) return;
            _loadingTrDone = true;
            try
            {
                var t = new Translation();
                t.Locale = "zh_CN";
                void M(string k, string v) { try { t.AddMessage(k, v); } catch { } }
                M("LOAD_STARTUP", "正在启动");
                M("LOAD_MAP", "正在加载地图");
                M("LOAD_BGM", "正在索引背景音乐");
                M("LOAD_PROJECTILE", "正在加载子弹配置");
                M("LOAD_ARMOR", "正在加载护甲配置");
                M("LOAD_AUDIO", "正在加载音频");
                M("LOAD_CHARACTER_INDEX", "正在建立角色索引");
                M("LOAD_TALK", "正在加载对话");
                M("LOAD_TUTORIAL", "正在加载教程");
                M("LOAD_PACKETBANK", "正在加载卡包");
                M("LOAD_COLLECTABLE", "正在加载图鉴");
                M("LOAD_SHOVEL", "正在加载铲子");
                M("LOAD_MOWER", "正在加载小推车");
                M("LOAD_SHOP", "正在加载商店");
                M("LOAD_LEVEL", "正在加载关卡");
                
                M("LOAD_CHARACTER_SCENE_ROOTS", "正在加载角色资源");
                M("LOADING_FAILED", "加载失败");
                TranslationServer.AddTranslation(t);
                Bootstrap.Log("[加载文案] 已注册缺失的步骤翻译（含 LOAD_CHARACTER_SCENE_ROOTS）");
                
                
                
                
                
                try
                {
                    var tree = Engine.GetMainLoop() as SceneTree;
                    var cs = tree != null ? tree.CurrentScene : null;
                    if (cs != null && GodotObject.IsInstanceValid(cs))
                    {
                        var mi = cs.GetType().GetMethod("UpdateLoadingStepText",
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (mi != null)
                        {
                            var ps = mi.GetParameters();
                            object[] argv = new object[ps.Length];
                            for (int i = 0; i < ps.Length; i++)
                                argv[i] = (ps[i].ParameterType == typeof(int)) ? (object)0 : (ps[i].ParameterType == typeof(string) ? (object)"LOAD_STARTUP" : null);
                            mi.Invoke(cs, argv);
                        }
                    }
                }
                catch { }
            }
            catch (System.Exception ex) { Bootstrap.Log("[加载文案] 注册失败（不影响功能）: " + ex.Message); }
        }

        
        
        
        
        
        
        
        
        
        
        
        
        
        static bool _prewarmDisabled;          
        static ulong _prewarmLastMs;
        public static void PrewarmResourceRoots(System.Collections.Generic.IReadOnlyList<string> paths)
        {
            
            
            
            
            
            
            return;
        }

        
        static string _battleSceneName;
        
        
        
        
        
        enum SceneKind { Unknown, Other, Menu, Loading, TowerDefense }
        static SceneKind _sceneKind = SceneKind.Unknown;
        static ulong _sceneKindMs;
        static Node _sceneKindNode;

        static SceneKind SceneKindOf(Node root)
        {
            Node cs = null;
            try
            {
                var tree = root != null ? root.GetTree() : null;
                cs = tree != null ? tree.CurrentScene : null;
            }
            catch { }

            if (cs == null || !GodotObject.IsInstanceValid(cs)) { _sceneKind = SceneKind.Unknown; return _sceneKind; }

            ulong now = Time.GetTicksMsec();
            
            if (ReferenceEquals(cs, _sceneKindNode) && now - _sceneKindMs < 250) return _sceneKind;

            _sceneKindNode = cs;
            _sceneKindMs = now;
            try
            {
                var n = cs.GetType().Name;
                if (n.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0) _sceneKind = SceneKind.Loading;
                else if (n.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0) _sceneKind = SceneKind.Menu;
                else if (n.IndexOf("TowerDefense", StringComparison.OrdinalIgnoreCase) >= 0) _sceneKind = SceneKind.TowerDefense;
                else _sceneKind = SceneKind.Other;
            }
            catch { _sceneKind = SceneKind.Other; }
            return _sceneKind;
        }

        static void LogBattleStart(Node root)
        {
            try
            {
                
                if (SceneKindOf(root) != SceneKind.TowerDefense) return;
                var tree = root != null ? root.GetTree() : null;
                var cs = tree != null ? tree.CurrentScene : null;
                if (cs == null || !GodotObject.IsInstanceValid(cs)) return;
                var n = cs.GetType().Name;
                if (n != _battleSceneName)
                {
                    _battleSceneName = n;
                    Bootstrap.Log("进战斗: " + n);
                    try { Bootstrap.FlushLog(); } catch { }
                }
            }
            catch { }
        }

        
        static bool IsSceneLoadingFast(Node root)
        {
            var k = SceneKindOf(root);
            return k == SceneKind.Loading;
        }

        static bool IsSceneLoadingLegacy(Node root)
        {
            try
            {
                var tree = root.GetTree();
                var cs = tree != null ? tree.CurrentScene : null;
                if (cs != null && GodotObject.IsInstanceValid(cs))
                {
                    var n = cs.GetType().Name;
                    if (n.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (n.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                    if (n.IndexOf("TowerDefense", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                }
            }
            catch { }
            return false;
        }

        
        static bool _gloveDown;
        static Node2D _glovePlant;
        static Vector2 _gloveOffset;
        static System.Reflection.MethodInfo _gloveMapGridPos;

        static void ApplyGlove(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                bool down = Input.IsMouseButtonPressed(MouseButton.Left);
                if (down && !_gloveDown)
                {
                    if (_glovePlant == null || !GodotObject.IsInstanceValid(_glovePlant))
                    {
                        _glovePlant = FindPlantAtMouse(root);
                        if (_glovePlant != null)
                            _gloveOffset = _glovePlant.GlobalPosition - _glovePlant.GetGlobalMousePosition();
                    }
                    else
                    {
                        PlaceGlove(root);
                    }
                }
                _gloveDown = down;
                if (_glovePlant != null && GodotObject.IsInstanceValid(_glovePlant))
                    _glovePlant.GlobalPosition = _glovePlant.GetGlobalMousePosition() + _gloveOffset;
            }
            catch { }
        }

        static Node2D FindPlantAtMouse(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                Node2D best = null;
                float bestD = 80f;
                WalkGloveFind(start, ref best, ref bestD);
                return best;
            }
            catch { return null; }
        }

        static void WalkGloveFind(Node node, ref Node2D best, ref float bestD)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try
                        {
                            if (ESP.GetCamp(n2) == "Plant")
                            {
                                float d = n2.GlobalPosition.DistanceTo(n2.GetGlobalMousePosition());
                                if (d < bestD) { bestD = d; best = n2; }
                            }
                        }
                        catch { }
                    }
                }
                catch { }
                WalkGloveFind(child, ref best, ref bestD);
            }
        }

        static void PlaceGlove(Node root)
        {
            try
            {
                var plant = _glovePlant;
                if (plant == null || !GodotObject.IsInstanceValid(plant)) { _glovePlant = null; return; }
                Vector2 pos = plant.GetGlobalMousePosition();
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    try
                    {
                        if (_gloveMapGridPos == null)
                            _gloveMapGridPos = tdm.GetType().GetMethod("GetMapGridPos", new Type[] { typeof(Vector2) });
                        if (_gloveMapGridPos != null && _gloveMapGridPos.Invoke(tdm, new object[] { pos }) is Vector2I gridPos)
                        {
                            if (_getMapCellPlantPos == null)
                                _getMapCellPlantPos = tdm.GetType().GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                            if (_getMapCellPlantPos != null)
                                pos = (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { gridPos });
                            TrySetPlantGrid(plant, gridPos);
                        }
                    }
                    catch { }
                }
                plant.GlobalPosition = pos;
                
                try
                {
                    var setM = plant.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                    if (setM != null) setM.Invoke(plant, new object[] { pos });
                }
                catch { }
                _glovePlant = null;
            }
            catch { _glovePlant = null; }
        }

        static void TrySetPlantGrid(Node2D plant, Vector2I gridPos)
        {
            try
            {
                var t = plant.GetType();
                
                Vector2I oldGrid = default;
                try
                {
                    var gf = t.GetField("_gridPos", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (gf != null && gf.FieldType == typeof(Vector2I)) oldGrid = (Vector2I)gf.GetValue(plant);
                }
                catch { }
                
                foreach (var name in new[] { "_gridPos", "gridPos", "theGridPos", "cell", "gridPosition", "theRow", "theCol", "row", "col", "_row", "_col" })
                {
                    try
                    {
                        var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (f != null)
                        {
                            if (f.FieldType == typeof(Vector2I)) f.SetValue(plant, gridPos);
                            else if (f.FieldType == typeof(int))
                            {
                                if (name.Contains("ow") || name.Contains("Row") || name.Contains("row")) f.SetValue(plant, gridPos.Y);
                                else f.SetValue(plant, gridPos.X);
                            }
                        }
                    }
                    catch { }
                }
                
                if (oldGrid != gridPos)
                {
                    try
                    {
                        var om = t.GetMethod("OnGridPositionChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                        if (om != null) om.Invoke(plant, new object[] { oldGrid, gridPos });
                    }
                    catch { }
                }
                
                try
                {
                    var cm = t.GetMethod("CancelCellMoveTween", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    if (cm != null) cm.Invoke(plant, null);
                }
                catch { }
            }
            catch { }
        }

        static System.Random _bulletRand = new System.Random();
        static int _mouseTimer;
        static int _autofireTimer;

        
        
        
        static GodotObject _cachedBulletField;
        static int _bfFindTimer;
        static void ApplyBulletMouse(Node root)
        {
            try
            {
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                if (_cachedBulletField == null || !GodotObject.IsInstanceValid(_cachedBulletField))
                {
                    if (++_bfFindTimer % 30 != 0) return;
                    _cachedBulletField = FindBulletField(tree.Root);
                    if (_cachedBulletField == null) return;
                }
                MoveBulletsToMouse(_cachedBulletField);
            }
            catch { }
        }

        static GodotObject FindBulletField(Node node)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child == null || !GodotObject.IsInstanceValid(child)) continue;
                    if (child.GetType().Name == "BulletField") return child;
                    var r = FindBulletField(child);
                    if (r != null) return r;
                }
            }
            catch { }
            return null;
        }

        
        
        
        static int _bfRunTimer;
        static int _bfRerollTimer;
        static bool _bfFindDiag, _bfFoundDiag, _bfProcDiag, _bfRandomApiDiag, _bfRandomFailDiag;
        static void ApplyBulletModsRuntime(Node root)
        {
            if (++_bfRunTimer % 2 != 0) return;
            try
            {
                if (_cachedBulletField == null || !GodotObject.IsInstanceValid(_cachedBulletField))
                {
                    if (++_bfFindTimer % 30 != 0) return;
                    var tree = root != null ? root.GetTree() : null;
                    _cachedBulletField = tree != null && tree.Root != null ? FindBulletField(tree.Root) : null;
                    if (_cachedBulletField == null)
                    {
                        if (!_bfFindDiag) { _bfFindDiag = true; Bootstrap.Log("子弹mod: 未找到 BulletField（随机/追踪不会生效）"); }
                        return;
                    }
                    if (!_bfFoundDiag) { _bfFoundDiag = true; Bootstrap.Log("子弹mod: 找到 BulletField 类型=" + _cachedBulletField.GetType().Name); }
                }
                var bf = _cachedBulletField;
                if (_bfDataField == null)
                {
                    var t = bf.GetType();
                    _bfDataField = t.GetField("_data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfCountField = t.GetField("_activeCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfIdxField = t.GetField("_activeIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (_bfDataField == null) return;
                }
                var arr = _bfDataField.GetValue(bf) as System.Array;
                if (arr == null) return;
                if (_lastAppliedKey == null || _lastAppliedKey.Length != arr.Length)
                    _lastAppliedKey = new string[arr.Length];   
                int count = 0;
                if (_bfCountField != null) { try { count = (int)_bfCountField.GetValue(bf); } catch { } }
                var idxs = _bfIdxField != null ? _bfIdxField.GetValue(bf) as int[] : null;
                int loop = (idxs != null) ? Math.Min(count, idxs.Length) : arr.Length;
                _bfRerollCounter++;    
                bool reroll = false;   
                for (int i = 0; i < loop; i++)
                {
                    int idx = (idxs != null) ? idxs[i] : i;
                    if (idx < 0 || idx >= arr.Length) continue;
                    SetBulletRuntime(arr, idx, reroll);
                }
            }
            catch { }
        }

        
        static void SetBulletRuntime(System.Array arr, int idx, bool reroll)
        {
            try
            {
                var boxed = arr.GetValue(idx);
                if (boxed == null) return;
                var bt = boxed.GetType();
                var af = bt.GetField("active", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (af == null) return;
                bool active = (bool)af.GetValue(boxed);
                
                if (!active)
                {
                    if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length) _lastAppliedKey[idx] = null;
                    return;
                }
                if (!_bfProcDiag)
                {
                    _bfProcDiag = true;
                    Bootstrap.Log("子弹mod: 处理活动子弹 idx=" + idx + " 追踪=" + ModSettings.BulletTrack + " 随机=" + ModSettings.BulletRandom + " 跟随鼠标=" + ModSettings.BulletFollowMouse + " 自定义=" + (ModSettings.BulletType.Length > 0));
                }
                
                
                bool changed = ApplyTrackRuntime(boxed, bt);
                var cf = bt.GetField("config", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cf != null)
                {
                    object curCfg = cf.GetValue(boxed);
                    string curKey = GetCfgKey(curCfg);
                    string prev = (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length) ? _lastAppliedKey[idx] : null;
                    bool needRandom = true;
                    if (prev != null)
                    {
                        if (prev.StartsWith("RETRY@"))
                        {
                            int t = -1;
                            try { t = int.Parse(prev.Substring(6)); } catch { }
                            needRandom = t < 0 || (_bfRerollCounter - t) >= REROLL_GAP;
                        }
                        else if (curKey == prev) needRandom = false;   
                    }
                    if (needRandom)
                    {
                        
                        
                        object newCfg = RandomProjectileConfig(curCfg);
                        if (!ReferenceEquals(newCfg, curCfg))
                        {
                            
                            object ch = null;
                            try
                            {
                                var fc = bt.GetField("fireCharacter", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                if (fc != null) ch = fc.GetValue(boxed);
                            }
                            catch { }
                            if (TryChangeBulletViaApi(idx, newCfg, cf.FieldType, ch))
                            {
                                if (!_bfRandomApiDiag) { _bfRandomApiDiag = true; Bootstrap.Log("子弹mod: 随机/自定义换种类API成功"); }
                                if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length)
                                    _lastAppliedKey[idx] = GetCfgKey(newCfg) ?? curKey ?? "";
                                
                                boxed = arr.GetValue(idx);
                                if (boxed == null) return;
                                bt = boxed.GetType();
                                ApplyTrackRuntime(boxed, bt);
                                arr.SetValue(boxed, idx);
                                return;
                            }
                            if (!_bfRandomFailDiag) { _bfRandomFailDiag = true; Bootstrap.Log("子弹mod: 换种类API失败（回退只改大小），每" + REROLL_GAP + "周期重试"); }
                            
                            cf.SetValue(boxed, newCfg);
                            changed = true;
                            if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length)
                                _lastAppliedKey[idx] = "RETRY@" + _bfRerollCounter;   
                        }
                        else
                        {
                            
                            if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length)
                                _lastAppliedKey[idx] = curKey ?? "";
                        }
                    }
                }
                if (changed) arr.SetValue(boxed, idx);
            }
            catch { }
        }

        
        static string GetCfgKey(object cfg)
        {
            try
            {
                if (cfg == null) return null;
                var v = FindPropOrFieldVal(cfg, "name");
                if (v is string s && !string.IsNullOrEmpty(s)) return s;
                v = FindPropOrFieldVal(cfg, "saveKey");
                if (v is string s2 && !string.IsNullOrEmpty(s2)) return s2;
                return null;
            }
            catch { return null; }
        }

        
        static bool ApplyTrackRuntime(object boxed, Type bt)
        {
            bool changed = false;
            try
            {
                
                var tof = bt.GetField("trackOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tof != null && tof.FieldType == typeof(bool))
                {
                    bool cur = (bool)tof.GetValue(boxed);
                    bool target = ModSettings.BulletFollowMouse ? false : (ModSettings.BulletTrack ? true : cur);
                    if (cur != target) { tof.SetValue(boxed, target); changed = true; }
                }
                
                var tif = bt.GetField("trackSearchInterval", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tif != null && ModSettings.BulletTrack && (int)tif.GetValue(boxed) != 1)
                { tif.SetValue(boxed, 1); changed = true; }
            }
            catch { }
            return changed;
        }

        static System.Reflection.MethodInfo _bfChangeMethod;   
        static System.Reflection.MethodInfo _bfChangeMethod2;  
        static bool _bfChangeDiag;
        static bool _bfInPlaceDiag;
        
        
        
        static bool TryChangeBulletViaApi(int idx, object newCfg, Type cfgType, object character)
        {
            try
            {
                if (_bfChangeMethod2 == null && _bfChangeMethod == null && _cachedBulletField != null && GodotObject.IsInstanceValid(_cachedBulletField))
                {
                    var bft = _cachedBulletField.GetType();
                    var charType = FindType("TowerDefenseCharacter");
                    
                    _bfChangeMethod2 = FindMethodExact(bft, "TryChangeBulletDataInPlace", new Type[] { typeof(int), cfgType });
                    _bfChangeMethod = FindMethodExact(bft, "ChangeBulletData", new Type[] { typeof(int), cfgType, charType, typeof(double?) });
                    if (!_bfChangeDiag)
                    {
                        _bfChangeDiag = true;
                        Bootstrap.Log("随机种类: API=" + (_bfChangeMethod2 != null ? "TryChangeBulletDataInPlace" : "无") + (_bfChangeMethod != null ? "+ChangeBulletData" : "") + " cfgType=" + cfgType.Name);
                    }
                }
                
                
                if (_bfChangeMethod2 != null)
                {
                    try
                    {
                        object ret2 = _bfChangeMethod2.Invoke(_cachedBulletField, new object[] { idx, newCfg });
                        if (!_bfInPlaceDiag)
                        {
                            _bfInPlaceDiag = true;
                            Bootstrap.Log("随机种类: inPlace结果=" + (ret2 != null ? ret2.ToString() : "null"));
                        }
                        
                        if (ret2 != null && ret2.ToString() == "Changed") return true;
                        if (IsBulletConfigNow(idx, newCfg)) return true;
                    }
                    catch { }
                }
                
                if (_bfChangeMethod != null && character != null)
                {
                    try
                    {
                        var ret = _bfChangeMethod.Invoke(_cachedBulletField, new object[] { idx, newCfg, character, null });
                        if (ret is int ri && ri == idx) return true;
                        if (IsBulletConfigNow(idx, newCfg)) return true;
                    }
                    catch { }
                }
            }
            catch (System.Exception ex)
            {
                if (!_bfChangeDiag) { _bfChangeDiag = true; Bootstrap.Log("随机种类异常: " + ex.Message); }
            }
            return false;
        }

        
        
        static bool IsBulletConfigNow(int idx, object newCfg)
        {
            try
            {
                if (_cachedBulletField == null || !GodotObject.IsInstanceValid(_cachedBulletField) || _bfDataField == null) return false;
                var arr = _bfDataField.GetValue(_cachedBulletField) as System.Array;
                if (arr == null || idx < 0 || idx >= arr.Length) return false;
                var boxed = arr.GetValue(idx);
                if (boxed == null) return false;
                var cf = boxed.GetType().GetField("config", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (cf == null) return false;
                var v = cf.GetValue(boxed);
                if (v == null) return false;
                if (ReferenceEquals(v, newCfg)) return true;
                
                var sk1 = FindPropOrFieldVal(v, "saveKey") as string;
                var sk2 = FindPropOrFieldVal(newCfg, "saveKey") as string;
                if (!string.IsNullOrEmpty(sk1) && sk1 == sk2) return true;
                return false;
            }
            catch { return false; }
        }

        static string[] _lastAppliedKey;   
        static int _bfRerollCounter;       
        const int REROLL_GAP = 30;         
        static System.Reflection.FieldInfo _bfDataField;
        static System.Reflection.FieldInfo _bfCountField;
        static System.Reflection.FieldInfo _bfIdxField;

        
        static void MoveBulletsToMouse(GodotObject bf)
        {
            try
            {
                if (_bfDataField == null)
                {
                    var t = bf.GetType();
                    _bfDataField = t.GetField("_data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfCountField = t.GetField("_activeCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfIdxField = t.GetField("_activeIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (_bfDataField == null) { Bootstrap.Log("跟随鼠标: 找不到 BulletField._data " + t.FullName); return; }
                }
                var arr = _bfDataField.GetValue(bf) as System.Array;
                if (arr == null) return;
                Vector2 mouse;
                try
                {
                    mouse = ((Node2D)bf).GetGlobalMousePosition();
                }
                catch { return; }
                int count = 0;
                if (_bfCountField != null) { try { count = (int)_bfCountField.GetValue(bf); } catch { } }
                var idxs = _bfIdxField != null ? _bfIdxField.GetValue(bf) as int[] : null;
                if (idxs != null)
                {
                    for (int i = 0; i < count && i < idxs.Length; i++)
                    {
                        int idx = idxs[i];
                        if (idx < 0 || idx >= arr.Length) continue;
                        MoveBulletPos(arr, idx, mouse);
                    }
                }
                else
                {
                    for (int i = 0; i < arr.Length; i++)
                    {
                        object v = arr.GetValue(i);
                        if (v == null) continue;
                        try
                        {
                            var af = v.GetType().GetField("active", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (af != null && !(bool)af.GetValue(v)) continue;
                        }
                        catch { continue; }
                        MoveBulletPos(arr, i, mouse);
                    }
                }
            }
            catch { }
        }

        
        
        public static void StopAllTracking()
        {
            try
            {
                var mt = Godot.Engine.GetMainLoop() as SceneTree;
                var root = mt != null ? mt.Root : null;
                if (root == null) return;
                WalkStopTracking(root);
            }
            catch { }
        }

        static void WalkStopTracking(Node node)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child != null && GodotObject.IsInstanceValid(child))
                    {
                        try
                        {
                            if (child.GetType().Name == "BulletField") StopBulletTracking(child);
                        }
                        catch { }
                        WalkStopTracking(child);
                    }
                }
            }
            catch { }
        }

        static void StopBulletTracking(GodotObject bf)
        {
            try
            {
                if (_bfDataField == null)
                {
                    var t = bf.GetType();
                    _bfDataField = t.GetField("_data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfCountField = t.GetField("_activeCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfIdxField = t.GetField("_activeIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (_bfDataField == null) return;
                }
                var arr = _bfDataField.GetValue(bf) as System.Array;
                if (arr == null) return;
                int count = 0;
                if (_bfCountField != null) { try { count = (int)_bfCountField.GetValue(bf); } catch { } }
                var idxs = _bfIdxField != null ? _bfIdxField.GetValue(bf) as int[] : null;
                if (idxs != null)
                {
                    for (int i = 0; i < count && i < idxs.Length; i++)
                    {
                        int idx = idxs[i];
                        if (idx < 0 || idx >= arr.Length) continue;
                        ClearTrack(arr, idx);
                    }
                }
                else
                {
                    for (int i = 0; i < arr.Length; i++)
                    {
                        object v = arr.GetValue(i);
                        if (v == null) continue;
                        try
                        {
                            var af = v.GetType().GetField("active", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (af != null && !(bool)af.GetValue(v)) continue;
                        }
                        catch { continue; }
                        ClearTrack(arr, i);
                    }
                }
            }
            catch { }
        }

        static void ClearTrack(System.Array arr, int idx)
        {
            try
            {
                var boxed = arr.GetValue(idx);
                if (boxed == null) return;
                var bt = boxed.GetType();
                var tof = bt.GetField("trackOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tof != null && tof.FieldType == typeof(bool) && (bool)tof.GetValue(boxed))
                {
                    tof.SetValue(boxed, false);
                    arr.SetValue(boxed, idx);
                }
            }
            catch { }
        }

        static void MoveBulletPos(System.Array arr, int idx, Vector2 mouse)
        {
            try
            {
                var boxed = arr.GetValue(idx);
                if (boxed == null) return;
                var bt = boxed.GetType();
                var pf = bt.GetField("pos", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var vf = bt.GetField("vel", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (pf == null || vf == null || pf.FieldType != typeof(Vector2) || vf.FieldType != typeof(Vector2)) return;
                var pos = (Vector2)pf.GetValue(boxed);
                
                var tof = bt.GetField("trackOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tof != null && tof.FieldType == typeof(bool) && (bool)tof.GetValue(boxed))
                    tof.SetValue(boxed, false);
                var vel = (Vector2)vf.GetValue(boxed);
                float speed = vel.Length();
                if (speed < 1f) speed = 300f;
                var dir = mouse - pos;
                if (dir.LengthSquared() <= 4f) return;   
                
                var nv = dir.Normalized() * speed;
                if (nv.DistanceSquaredTo(vel) > 1f)
                {
                    vf.SetValue(boxed, nv);
                    arr.SetValue(boxed, idx);
                }
            }
            catch { }
        }

        
        public static bool ShouldIgnorePlantLimit()
        {
            return ModSettings.PlantOverlap || ModSettings.IgnoreTerrain;
        }

        
        
        
        
        public static bool ShouldUnlockAll()
        {
            return ModSettings.IgnorePurple && !IsAlmanacOpen();
        }

        static int _almanacOpenTimer;
        static bool _almanacOpenCached;
        
        static bool IsAlmanacOpen()
        {
            if (++_almanacOpenTimer % 30 != 0) return _almanacOpenCached;
            _almanacOpenCached = false;
            try
            {
                if (_lastRoot != null && GodotObject.IsInstanceValid(_lastRoot)) _almanacOpenCached = FindAlmanacVisible(_lastRoot);
            }
            catch { }
            return _almanacOpenCached;
        }

        static bool FindAlmanacVisible(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (GodotObject.IsInstanceValid(child))
                    {
                        var cn = child.GetType().FullName ?? "";
                        if (cn.Contains("Almanac") && !cn.Contains("RuntimeTest"))
                        {
                            if (child is Godot.CanvasItem ci && ci.IsVisibleInTree()) return true;
                        }
                    }
                }
                catch { }
                if (FindAlmanacVisible(child)) return true;
            }
            return false;
        }

        
        public static bool ShouldVaseESP()
        {
            return ModSettings.VaseESP;
        }

        
        
        
        public static bool BulletModsActive() { return ModSettings.BulletFollowMouse || ModSettings.BulletTrack || ModSettings.BulletRandom || ModSettings.BulletType.Length > 0; }

        
        
        
        
        
        static int _trackTrue, _trackFalse, _trackLogTimer;
        public static bool ShouldTrackBullets(bool original)
        {
            bool r;
            if (ModSettings.BulletFollowMouse) r = false;   
            else if (ModSettings.BulletTrack) r = true;      
            else r = original;   
            if (r) _trackTrue++; else _trackFalse++;
            if (++_trackLogTimer >= 30)
            {
                _trackLogTimer = 0;
                Bootstrap.Log("子弹决策: 追踪=" + _trackTrue + " 直线=" + _trackFalse
                    + " (鼠=" + ModSettings.BulletFollowMouse + " 随=" + ModSettings.BulletRandom + " 追=" + ModSettings.BulletTrack + ")");
                _trackTrue = _trackFalse = 0;
            }
            return r;
        }

        
        
        
        static void AddPlantGridTypeAll()
        {
            try
            {
                var ids = GetPacketIds(true);
                if (ids == null || ids.Count == 0) return;
                int fixedCount = 0, already = 0, fail1 = 0, fail2 = 0, fail3 = 0, fail4 = 0;
                foreach (var id in ids)
                {
                    try
                    {
                        var cfg = GetConfig(id);
                        if (cfg == null) { fail1++; continue; }
                        var cc = GetCharConfig(cfg);
                        if (cc == null) { fail2++; continue; }
                        var pg = FindPropOrFieldVal(cc, "plantGridType");
                        if (pg == null) { fail3++; continue; }
                        bool has = false;
                        if (pg is System.Collections.IEnumerable en)
                            foreach (var e in en) if (e != null && e.ToString() == "PLANT") { has = true; break; }
                        if (has) { already++; continue; }
                        var ga = pg.GetType().GetGenericArguments();
                        object plantEnum = null;
                        if (ga.Length == 1)
                        {
                            try { plantEnum = Enum.Parse(ga[0], "PLANT"); } catch { }
                        }
                        if (plantEnum == null) { fail4++; continue; }
                        var addM = pg.GetType().GetMethod("Add", new Type[] { ga[0] });
                        if (addM != null) { addM.Invoke(pg, new object[] { plantEnum }); fixedCount++; }
                    }
                    catch { fail4++; }
                }
                Bootstrap.Log("紫卡种植: 修复=" + fixedCount + " 已有PLANT=" + already + " 失败(config=" + fail1 + ",cc=" + fail2 + ",pg=" + fail3 + ",add=" + fail4 + ")");
            }
            catch (System.Exception ex) { Bootstrap.Log("紫卡种植异常: " + ex.Message); }
        }

        
        
        
        
        static bool _unlockLogged;
        public static void ForceUnlockPackets(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                int n = 0;
                WalkUnlockPacket(start, ref n);
                if (n > 0 && !_unlockLogged) { _unlockLogged = true; Bootstrap.Log("卡牌解锁: 处理 " + n + " 张"); }
            }
            catch { }
        }

        static void WalkUnlockPacket(Node node, ref int n)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name == "TowerDefenseInGamePacketShow")
                    {
                        if (FindPropOrFieldVal(child, "_lock") is bool lb && lb)
                            SetPropOrField(child, "_lock", false);
                        n++;
                    }
                }
                catch { }
                WalkUnlockPacket(child, ref n);
            }
        }

        
        static object FindPropOrFieldVal(object obj, string name)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(obj);
                    var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (f != null) return f.GetValue(obj);
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        
        static object GetCharConfig(object cfg)
        {
            if (cfg == null) return null;
            
            
            var v = FindPropOrFieldVal(cfg, "characterConfig");
            if (v == null) v = FindPropOrFieldVal(cfg, "_characterConfig");
            return v;
        }

        
        static void SetPropOrField(object obj, string name, object value)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (p != null && p.GetIndexParameters().Length == 0)
                    {
                        var setter = p.GetSetMethod(true);
                        if (setter != null) { setter.Invoke(obj, new object[] { value }); return; }
                    }
                    var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (f != null) { f.SetValue(obj, value); return; }
                    t = t.BaseType;
                }
            }
            catch { }
        }


        
        public static int TrackIntervalOverride(int original)
        {
            return ModSettings.BulletTrack ? 1 : original;
        }

        
        
        public static float RandomizeSpeed(float speed)
        {
            if (!ModSettings.BulletRandom) return speed;
            return speed * (float)(0.7 + _bulletRand.NextDouble() * 0.6);
        }

        static string[] _projKeys;
        static bool _rpcLogged;
        static bool _rpcCalled;
        static int _rpcHit;

        static readonly string _bulletCachePath = "user://mod_bullets.txt";   
        
        
        static string[] _defaultProjKeys;
        static string[] GetDefaultProjKeys()
        {
            if (_defaultProjKeys != null) return _defaultProjKeys;
            var l = new System.Collections.Generic.List<string>(140);
            AddProjKeysA(l); AddProjKeysB(l); AddProjKeysC(l); AddProjKeysD(l);
            AddProjKeysE(l); AddProjKeysF(l); AddProjKeysG(l);
            _defaultProjKeys = l.ToArray();
            return _defaultProjKeys;
        }
        
        static void AddProjKeysA(System.Collections.Generic.List<string> l)
        {
            l.Add("PeaDefault"); l.Add("PeaTrack"); l.Add("FirePea"); l.Add("FirePeaTrack"); l.Add("FireZombiePea");
            l.Add("SnowPea"); l.Add("SnowPeaTrack"); l.Add("SnowPeaCatapult"); l.Add("SnowPeaFull"); l.Add("SnowPeaFullBody");
            l.Add("GoldPea"); l.Add("IceFirePea"); l.Add("IceFirePeaTrack"); l.Add("WhiteFirePea"); l.Add("MegaFirePea");
            l.Add("MegaFirePeaTrack"); l.Add("PeaVase"); l.Add("PeaArmorDefault"); l.Add("SnowPeaArmor"); l.Add("FirePeaArmor");
        }
        static void AddProjKeysB(System.Collections.Generic.List<string> l)
        {
            l.Add("IceFirePeaArmor"); l.Add("MegaFirePeaArmor"); l.Add("FirePeaSDefault"); l.Add("FirePeaUDefault"); l.Add("ZombiePeaDefault");
            l.Add("SpikeDefault"); l.Add("SpikeFull"); l.Add("SpikeTrack"); l.Add("SpikeTrackMini"); l.Add("SpikeCatapult");
            l.Add("IceSpike"); l.Add("PuffDefault"); l.Add("PuffBig"); l.Add("IcePuff"); l.Add("HypnoPuff");
            l.Add("ButterDefault"); l.Add("ButterCatapult"); l.Add("ButterTrack"); l.Add("KernalDefault"); l.Add("KernalCatapult");
        }
        static void AddProjKeysC(System.Collections.Generic.List<string> l)
        {
            l.Add("KernalLine"); l.Add("KernalTrack"); l.Add("MelonDefault"); l.Add("MelonLine"); l.Add("WinterMelonDefault");
            l.Add("WinterMelonLine"); l.Add("WinterMelonTrack"); l.Add("WinterMelonCustomTrack"); l.Add("WinterMelonXDefault"); l.Add("NutDefault");
            l.Add("GloomDefault"); l.Add("IceSwordFull"); l.Add("IceSpearDefault"); l.Add("SpikeMelonDefault"); l.Add("FireNoteTrack");
            l.Add("IceFireNoteTrack"); l.Add("MegaFireNote"); l.Add("CyberDefault"); l.Add("FireCyber"); l.Add("IceFireCyber");
        }
        static void AddProjKeysD(System.Collections.Generic.List<string> l)
        {
            l.Add("MegaFireCyber"); l.Add("PowDefault"); l.Add("FirePow"); l.Add("IceFirePow"); l.Add("MegaFirePow");
            l.Add("IceBallTrack"); l.Add("IceBallCatapult"); l.Add("CabbageLine"); l.Add("CabbageTrack"); l.Add("CabbageCatapult");
            l.Add("SunshroomDefault"); l.Add("SunshroomCustom0"); l.Add("SunshroomBig"); l.Add("SunshroomBigCustom0"); l.Add("MagnetDefault");
            l.Add("MagnetDisable"); l.Add("StarDefault"); l.Add("StarMedium"); l.Add("FireStar"); l.Add("FireStarMedium");
        }
        static void AddProjKeysE(System.Collections.Generic.List<string> l)
        {
            l.Add("SnowStar"); l.Add("PotatoStar"); l.Add("BigStarDefault"); l.Add("BigFireStar"); l.Add("FireStarF");
            l.Add("StarFull"); l.Add("ShootingStartsBigStarFull"); l.Add("StarBigCatGatlingPea"); l.Add("FireStarBigCatGatlingPea"); l.Add("SunDefault");
            l.Add("SunTrack"); l.Add("SunTrackExplode"); l.Add("AxeDefault"); l.Add("CabbageCobDefault"); l.Add("CabbageCobButter");
            l.Add("GarlicDefault"); l.Add("GarlicP"); l.Add("CatapultDefault"); l.Add("PotatoCobCannonCob"); l.Add("PumpkinCannonCob");
        }
        static void AddProjKeysF(System.Collections.Generic.List<string> l)
        {
            l.Add("DoomCobCannonCob"); l.Add("PeaCobCannonCob"); l.Add("CupidDefault"); l.Add("CaskButterDefault"); l.Add("CaskDefault");
            l.Add("MeteorStar"); l.Add("MeteorStarS"); l.Add("JalaCabbageDefault"); l.Add("JalaDefault"); l.Add("CoinSilver");
            l.Add("CoinGold"); l.Add("CoinDiamond"); l.Add("CoinSilverTrack"); l.Add("CoinGoldTrack"); l.Add("CoinDiamondTrack");
            l.Add("CoinSilverTrackPlantMarigoldG"); l.Add("CoinGoldTrackPlantMarigoldG"); l.Add("CoinDiamondTrackPlantMarigoldG"); l.Add("CactusKnifeFull"); l.Add("IcePieceFullBody");
        }
        static void AddProjKeysG(System.Collections.Generic.List<string> l)
        {
            l.Add("CoinTQTrackPlantMarigoldG"); l.Add("CoinYB1TrackPlantMarigoldG"); l.Add("CoinYB2TrackPlantMarigoldG"); l.Add("SnowBulletDefault"); l.Add("SnowBulletPower");
            l.Add("SmallPotatoDefault"); l.Add("CobCannonCob"); l.Add("IceCobCannonCob"); l.Add("CaskPeaDefault"); l.Add("PeaBombDefault"); l.Add("FirePeaBomb");
            l.Add("PowShroomDefault"); l.Add("ChestDefault"); l.Add("SpikeZTrack"); l.Add("StarCaltrop"); l.Add("BossDaveJackMissile");
            l.Add("GoldPeaDefault");
        }
        static void SaveCachedKeys(string[] keys)
        {
            try
            {
                var fa = Godot.FileAccess.Open(_bulletCachePath, Godot.FileAccess.ModeFlags.Write);
                if (fa != null)
                {
                    fa.StoreString(string.Join("\n", keys));
                    fa.Close();
                }
            }
            catch { }
        }
        static string[] LoadCachedKeys()
        {
            try
            {
                if (!Godot.FileAccess.FileExists(_bulletCachePath)) return new string[0];
                var fa = Godot.FileAccess.Open(_bulletCachePath, Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return new string[0];
                string all = fa.GetAsText();
                fa.Close();
                return all.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);
            }
            catch { return new string[0]; }
        }
        
        public static string[] GetProjectileKeys()
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0)
                {
                    CacheProjectileKeys();
                    if (_projKeys == null || _projKeys.Length == 0)
                        _projKeys = LoadCachedKeys();
                    if (_projKeys == null || _projKeys.Length == 0)
                        _projKeys = GetDefaultProjKeys();
                }
                return _projKeys ?? GetDefaultProjKeys();
            }
            catch { return GetDefaultProjKeys(); }
        }
        
        static System.Collections.Generic.Dictionary<string, string> _bulletZh;
        static System.Collections.Generic.Dictionary<string, string> GetBulletZh()
        {
            if (_bulletZh != null) return _bulletZh;
            var d = new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
            AddBulletZhA(d); AddBulletZhB(d); AddBulletZhC(d); AddBulletZhD(d); AddBulletZhE(d);
            _bulletZh = d;
            return _bulletZh;
        }
        
        static void AddBulletZhA(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Pea"] = "豌豆"; d["Cob"] = "玉米"; d["Melon"] = "西瓜"; d["WinterMelon"] = "冰瓜"; d["Snow"] = "寒冰";
            d["Ice"] = "寒冰"; d["Fire"] = "火焰"; d["Star"] = "星星"; d["Butter"] = "黄油"; d["Ball"] = "弹球";
            d["Spore"] = "孢子"; d["Garlic"] = "大蒜"; d["Basketball"] = "篮球"; d["Gold"] = "金"; d["Zombie"] = "僵尸";
            d["Plant"] = "植物"; d["Track"] = "追踪"; d["Big"] = "大"; d["Small"] = "小"; d["Fast"] = "快速";
        }
        static void AddBulletZhB(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Slow"] = "减速"; d["Basic"] = "普通"; d["Default"] = "默认"; d["Normal"] = "普通"; d["Giant"] = "巨人";
            d["Coin"] = "金币"; d["Diamond"] = "钻石"; d["Marigold"] = "金盏花"; d["Cannon"] = "炮"; d["Medium"] = "中";
            d["Large"] = "大"; d["Sun"] = "阳光"; d["Potato"] = "土豆"; d["Mine"] = "地雷"; d["Cherry"] = "樱桃";
            d["Bomb"] = "炸弹"; d["Nut"] = "坚果"; d["Wall"] = "墙"; d["Kelp"] = "海草"; d["Puff"] = "烟雾";
        }
        static void AddBulletZhC(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Shroom"] = "蘑菇"; d["Mushroom"] = "蘑菇"; d["Fume"] = "烟雾"; d["Cactus"] = "仙人掌"; d["Petal"] = "花瓣";
            d["Seed"] = "种子"; d["Fruit"] = "果实"; d["Acid"] = "酸液"; d["Venom"] = "毒液"; d["Plasma"] = "等离子";
            d["Laser"] = "激光"; d["Lightning"] = "闪电"; d["Thunder"] = "雷电"; d["Wind"] = "风"; d["Leaf"] = "叶子";
            d["Bone"] = "骨头"; d["Note"] = "音符"; d["Hammer"] = "锤子"; d["Queen"] = "女王"; d["Wave"] = "波";
        }
        static void AddBulletZhD(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Split"] = "分裂"; d["Triple"] = "三连"; d["Double"] = "双发"; d["Twin"] = "双"; d["Chain"] = "连锁";
            d["Pierce"] = "穿透"; d["Homing"] = "追踪"; d["Fly"] = "飞行"; d["Magnet"] = "磁铁"; d["Shadow"] = "影";
            d["Blood"] = "血"; d["Dark"] = "暗"; d["Light"] = "光"; d["Holy"] = "圣光"; d["Tangle"] = "缠绕";
            d["Grape"] = "葡萄"; d["Apple"] = "苹果"; d["Egg"] = "蛋"; d["Pine"] = "松果"; d["Chili"] = "辣椒";
        }
        static void AddBulletZhE(System.Collections.Generic.Dictionary<string, string> d)
        {
            d["Doughnut"] = "甜甜圈"; d["Corn"] = "玉米"; d["Squash"] = "南瓜"; d["Pumpkin"] = "南瓜"; d["Repeater"] = "连发";
            d["SnowPea"] = "寒冰豌豆"; d["FirePea"] = "火豌豆"; d["Gatling"] = "机枪"; d["TwinSunflower"] = "双子向日葵"; d["Sunflower"] = "向日葵";
            d["CherryBomb"] = "樱桃炸弹"; d["Doom"] = "毁灭"; d["FumeShroom"] = "烟雾蘑菇";
            d["CobCannonCob"] = "玉米炮炮弹"; d["IceCobCannonCob"] = "寒冰玉米炮弹";
        }
        public static string TranslateBulletName(string key)
        {
            if (string.IsNullOrEmpty(key)) return key;
            if (GetBulletZh().TryGetValue(key, out var exact)) return exact;
            var sb = new System.Text.StringBuilder();
            var word = new System.Text.StringBuilder();
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(key[i - 1]))
                    AppendBulletWord(sb, word);
                word.Append(c);
            }
            AppendBulletWord(sb, word);
            return sb.ToString();
        }
        static void AppendBulletWord(System.Text.StringBuilder sb, System.Text.StringBuilder word)
        {
            if (word.Length == 0) return;
            string p = word.ToString();
            if (GetBulletZh().TryGetValue(p, out var zh)) sb.Append(zh);
            else sb.Append(p);
            word.Clear();
        }

        static void CacheProjectileKeys()
        {
            try
            {
                if (_projKeys != null && _projKeys.Length > 0) return;   
                var rmType = FindType("ResourceManager");
                if (rmType == null) { if (!_rpcLogged) { _rpcLogged = true; Bootstrap.Log("随机子弹: 找不到 ResourceManager"); } }
                string[] keys = null;
                
                if (rmType != null)
                {
                    try
                    {
                        var pr = rmType.GetField("PROJECTILE_RESOURCE", BindingFlags.NonPublic | BindingFlags.Static);
                        var json = pr != null ? pr.GetValue(null) : null;
                        if (json != null)
                        {
                            var dataP = json.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            var data = dataP != null ? dataP.GetValue(json) : null;
                            if (data is System.Collections.IDictionary d)
                            {
                                keys = new string[d.Count];
                                int i = 0;
                                foreach (var k in d.Keys) { keys[i++] = k as string; }
                            }
                        }
                    }
                    catch { }
                }
                
                if (keys == null || keys.Length == 0)
                {
                    try
                    {
                        var instField = rmType != null ? rmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static) : null;
                        var inst = instField != null ? instField.GetValue(null) : null;
                        var prop = rmType != null ? rmType.GetProperty("PROJECTILE_CONFIG", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) : null;
                        var dict = prop != null ? prop.GetValue(inst) : null;
                        if (dict is System.Collections.Generic.Dictionary<string, Godot.Resource> gd)
                        {
                            keys = new string[gd.Count];
                            int i = 0;
                            foreach (var k in gd.Keys) { keys[i++] = k; }
                        }
                        else if (dict is System.Collections.IDictionary idict)
                        {
                            keys = new string[idict.Count];
                            int i = 0;
                            foreach (var k in idict.Keys) { keys[i++] = k as string; }
                        }
                    }
                    catch { }
                }
                
                if (keys == null || keys.Length == 0) keys = GetDefaultProjKeys();
                _projKeys = keys;
                if (_projKeys != null && _projKeys.Length > 0)
                {
                    if (!_rpcLogged) { _rpcLogged = true; Bootstrap.Log("随机子弹: 配置池=" + _projKeys.Length + " 全部=" + string.Join(",", _projKeys)); }
                    SaveCachedKeys(_projKeys);
                }
            }
            catch (System.Exception ex) { if (!_rpcLogged) { _rpcLogged = true; Bootstrap.Log("随机子弹异常: " + ex.Message); } }
        }

        
        
        
        static System.Reflection.MethodInfo _rpcGetCfg; 
        static bool _rpcHitLog;
        static object _projResData;   
        static System.Collections.Generic.Dictionary<string, object> _projPathCache = new();   
        
        static object LoadProjectileByPath(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (_projPathCache.TryGetValue(name, out var hit)) return hit;
                if (_projResData == null)
                {
                    var rmType = FindType("ResourceManager");
                    var pr = rmType != null ? rmType.GetField("PROJECTILE_RESOURCE", BindingFlags.NonPublic | BindingFlags.Static) : null;
                    var json = pr != null ? pr.GetValue(null) : null;
                    _projResData = json != null ? json.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(json) : null;
                }
                object result = null;
                if (_projResData is System.Collections.IDictionary d && d.Contains(name))
                {
                    
                    object v = null;
                    try { v = d[name]; } catch { }
                    string path = v as string;
                    if (string.IsNullOrEmpty(path) && v != null) { try { path = v.ToString(); } catch { } }
                    if (!string.IsNullOrEmpty(path))
                        result = Godot.ResourceLoader.Load(path);
                }
                if (result != null) _projPathCache[name] = result;
                return result;
            }
            catch { return null; }
        }
        static System.Collections.Generic.Dictionary<string, object> _projDictCache = new();   
        static object GetProjCfgCached(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (_projDictCache.TryGetValue(name, out var c)) return c;
                object r = null;
                if (_rpcGetCfg != null) r = _rpcGetCfg.Invoke(null, new object[] { name });
                _projDictCache[name] = r;
                return r;
            }
            catch { return null; }
        }
        public static object RandomProjectileConfig(object currentConfig)
        {
            if (!_rpcCalled)
            {
                _rpcCalled = true;
                Bootstrap.Log("随机子弹: RandomProjectileConfig 被调用 随机=" + ModSettings.BulletRandom + " 当前config=" + (currentConfig != null ? currentConfig.GetType().Name : "null"));
            }
            try
            {
                
                if (!string.IsNullOrEmpty(ModSettings.BulletType))
                {
                    if (_rpcGetCfg == null)
                    {
                        var tdmType = FindType("TowerDefenseManager");
                        _rpcGetCfg = tdmType != null ? tdmType.GetMethod("GetProjectileConfig", new Type[] { typeof(string) }) : null;
                        if (_rpcGetCfg == null) return currentConfig;
                    }
                    string bt = ModSettings.BulletType;
                    if (bt == "IceCobCannonCob") bt = "CobCannonCob";   
                    var fixedCfg = GetProjCfgCached(bt);
                    if (fixedCfg == null)
                        fixedCfg = LoadProjectileByPath(bt);   
                    if (fixedCfg != null)
                    {
                        _rpcHit++;
                        if (_rpcHit == 1)
                            Bootstrap.Log("自定义子弹: 生效 类型=" + ModSettings.BulletType + " 旧=" + (currentConfig != null ? currentConfig.GetType().Name : "null"));
                        return fixedCfg;
                    }
                    if (!_rpcHitLog) { _rpcHitLog = true; Bootstrap.Log("自定义子弹: 未找到类型=" + ModSettings.BulletType + "（字典+清单路径均失败）"); }
                    return currentConfig;
                }
                if (!ModSettings.BulletRandom) return currentConfig;
                if (_projKeys == null || _projKeys.Length == 0) { CacheProjectileKeys(); if (_projKeys == null || _projKeys.Length == 0) return currentConfig; }
                
                string name = PickRandomProjectileName();
                
                if (_rpcGetCfg == null)
                {
                    var tdmType = FindType("TowerDefenseManager");
                    _rpcGetCfg = tdmType != null ? tdmType.GetMethod("GetProjectileConfig", new Type[] { typeof(string) }) : null;
                    if (_rpcGetCfg == null) return currentConfig;
                }
                if (string.IsNullOrEmpty(name)) return currentConfig;
                var cfg = GetProjCfgCached(name);
                if (cfg == null) cfg = LoadProjectileByPath(name);   
                if (cfg != null)
                {
                    _rpcHit++;
                    if (_rpcHit == 1)
                        Bootstrap.Log("随机子弹: 换种类生效 新=" + name + " 旧=" + (currentConfig != null ? currentConfig.GetType().Name : "null"));
                }
                return cfg ?? currentConfig;
            }
            catch (System.Exception ex) { Bootstrap.Log("随机子弹换种类异常: " + ex.Message); return currentConfig; }
        }

        
        static string PickRandomProjectileName()
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0) return "";
                for (int i = 0; i < 8; i++)
                {
                    var n = _projKeys[_bulletRand.Next(_projKeys.Length)];
                    if (string.IsNullOrEmpty(n)) continue;
                    if (n.Contains("Coin") || n.Contains("Sun") || n.Contains("Magnet") ||
                        n.Contains("Chest") || n.Contains("Token") || n.Contains("Silver") || n.Contains("Gold") ||
                        n.Contains("Catapult") || n.Contains("Cannon") || n.Contains("Cob") || n.Contains("Butter") ||
                        n.Contains("Kernal") || n.Contains("Spike") || n.Contains("Puff") ||
                        n.Contains("Squash") || n.Contains("Chomper") || n.Contains("Cabbage") || n.Contains("Doom") ||
                        n.Contains("Grenade") || n.Contains("Bomb") || n.Contains("Mine"))
                        continue;
                    return n;
                }
                return _projKeys[_bulletRand.Next(_projKeys.Length)];
            }
            catch { return _projKeys != null && _projKeys.Length > 0 ? _projKeys[0] : ""; }
        }

        
        
        
        public static Godot.Vector2 RandomizeVel(Godot.Vector2 vel)
        {
            if (!ModSettings.BulletRandom) return vel;
            float len = vel.Length();
            if (len < 1f) return vel;
            float ang = (float)((_bulletRand.NextDouble() * 2.0 - 1.0) * 0.44);   
            float nx = vel.X * Mathf.Cos(ang) - vel.Y * Mathf.Sin(ang);
            float ny = vel.X * Mathf.Sin(ang) + vel.Y * Mathf.Cos(ang);
            return new Godot.Vector2(nx, ny).Normalized() * len * (float)(0.7 + _bulletRand.NextDouble() * 0.6);
        }

        static bool _bulkPlanting;
        static System.Reflection.MethodInfo _plantColumnMethod;

        
        
        
        
        public static bool ShouldNoCostRise() { return ModSettings.NoCostRise; }
        
        public static bool ShouldZeroCost() { return ModSettings.ZeroCost; }
        
        public static bool ShouldForceChoose() { return ModSettings.CanChooseAll; }
        
        public static bool ShouldBossNoBow() { return ModSettings.BossNoBow; }
        
        public static bool ShouldNoThrowImp() { return ModSettings.NoThrowImp; }
        
        public static bool ShouldInstantGrow() { return ModSettings.InstantGrow; }

        static int _noZombieTimer;
        static int _multiTimer;
        static int _fullRangeTimer;
        static int _spawnMultTimer;
        static int _crystalTimer;
        static Node _lastRoot;
        static int _cannonTimer;
        static int _cannonLogTimer;
        static int _houseTimer;
        static bool _houseLogged;
        static int _warningTimer;
        static bool _warningLineLogged;
        static int _squashTimer;
        static readonly System.Collections.Generic.List<Node2D> _squashCache = new();
        static int _squashRefreshTimer;
        
        static void RemoveAllZombies(Node root)
        {
            try
            {
                var list = new System.Collections.Generic.List<Node2D>();
                CollectZombies(root, list);
                for (int i = 0; i < list.Count; i++)
                {
                    var n2 = list[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    try { n2.QueueFree(); } catch { }
                }
            }
            catch { }
        }

        
        
        
        
        static void RemoveZombiesForNoSpawn(Node root)
        {
            try
            {
                if (!NetMirror.FreezeSpawnActive) { RemoveAllZombies(root); return; }
                var list = new System.Collections.Generic.List<Node2D>();
                CollectZombies(root, list);
                int n = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var n2 = list[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    if (NetMirror.IsMirroredEntity(n2)) continue;   
                    try { n2.QueueFree(); n++; } catch { }
                }
                if (n > 0 && !_netPurgeLogged)
                {
                    _netPurgeLogged = true;
                    Bootstrap.Log("联机镜像: 客机已开始清理本地刷的僵尸（房主同步来的会保留）");
                }
            }
            catch { }
        }

        static bool _netPurgeLogged;

        
        public static int KillAllPlants()
        {
            int n = 0;
            try
            {
                var root = _lastRoot;
                if (root == null || !GodotObject.IsInstanceValid(root)) return 0;
                var list = new System.Collections.Generic.List<Node2D>();
                CollectPlants(root, list);
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    if (p == null || !GodotObject.IsInstanceValid(p)) continue;
                    try { p.QueueFree(); n++; } catch { }
                }
                Bootstrap.Log("一键植物死亡: " + n + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("一键植物死亡异常: " + ex.Message); }
            return n;
        }

        

        
        
        
        
        public static void CompleteMode(string mode)
        {
            int done = 0;
            try
            {
                var gsmType = FindType("GameSaveManager");
                if (gsmType == null) { Bootstrap.Log("通关" + mode + ": 找不到 GameSaveManager"); return; }
                var inst = gsmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (inst == null) { Bootstrap.Log("通关" + mode + ": GameSaveManager.Instance 为空"); return; }
                var getVal = gsmType.GetMethod("GetLevelValue", new Type[] { typeof(string) });
                var setVal = gsmType.GetMethod("SetLevelValue", new Type[] { typeof(string), typeof(Godot.Collections.Dictionary) });
                if (getVal == null || setVal == null) { Bootstrap.Log("通关" + mode + ": GetLevelValue/SetLevelValue 缺失"); return; }
                
                var getDict = gsmType.GetMethod("GetLevelDictionary", Type.EmptyTypes);
                var dict = getDict != null ? getDict.Invoke(inst, null) : null;
                if (dict is Godot.Collections.Dictionary gd)
                {
                    foreach (var from in gd.Keys)
                    {
                        if (from.VariantType == Variant.Type.Nil) continue;
                        string key = from.ToString();
                        if (!KeyMatchesMode(key, mode)) continue;
                        done += SetLevelFinish(inst, getVal, setVal, key, true, true, true);
                    }
                }
                
                var officialKeys = LoadOfficialLevelKeys();
                foreach (var key in officialKeys)
                {
                    if (string.IsNullOrEmpty(key) || !KeyMatchesMode(key, mode)) continue;
                    done += SetLevelFinish(inst, getVal, setVal, key, true, true, true);
                }
                var save = gsmType.GetMethod("SaveGameConfig", Type.EmptyTypes);
                save?.Invoke(inst, null);
                Bootstrap.Log("通关" + mode + ": " + done + " 关");
            }
            catch (System.Exception ex) { Bootstrap.Log("通关" + mode + " 异常: " + ex.Message); }
        }

        
        
        static bool KeyMatchesMode(string key, string mode)
        {
            try
            {
                switch (mode)
                {
                    case "Adventure": return key.StartsWith("Level") && !key.StartsWith("TryLevel");
                    case "Challenge": return key.StartsWith("Challenge");
                    case "MiniGame": return key.StartsWith("MiniGames") || key.StartsWith("Shooting") || key.StartsWith("Try");
                    case "PuzzleGame": return key.StartsWith("Vase") || key.StartsWith("IZM") && !key.StartsWith("IZM2");
                    case "Survival": return key.StartsWith("Survival");
                    case "IZM2": return key.StartsWith("IZM2");
                }
            }
            catch { }
            return false;
        }

        
        static System.Collections.Generic.List<string> LoadOfficialLevelKeys()
        {
            var keys = new System.Collections.Generic.List<string>();
            try
            {
                var fa = Godot.FileAccess.Open("res://Asset/Config/Level/LevelResource.json", Godot.FileAccess.ModeFlags.Read);
                if (fa == null) { Bootstrap.Log("关卡注册表: 打开 LevelResource.json 失败"); return keys; }
                string jsonText = fa.GetAsText();
                fa.Close();
                var json = new Godot.Json();
                if (json.Parse(jsonText, false) != Godot.Error.Ok) { Bootstrap.Log("关卡注册表: LevelResource.json 解析失败"); return keys; }
                CollectSaveKeys(json.Data, keys);
            }
            catch (System.Exception ex) { Bootstrap.Log("关卡注册表异常: " + ex.Message); }
            return keys;
        }

        
        static int SetLevelFinish(object gsm, System.Reflection.MethodInfo getVal, System.Reflection.MethodInfo setVal, string key, bool mower, bool difficult, bool finish)
        {
            try
            {
                Godot.Collections.Dictionary levelValue = null;
                try { levelValue = getVal.Invoke(gsm, new object[] { key }) as Godot.Collections.Dictionary; } catch { }
                if (levelValue == null) levelValue = new Godot.Collections.Dictionary();
                if (!levelValue.ContainsKey("Key")) levelValue["Key"] = new Godot.Collections.Dictionary();
                if (finish) { try { levelValue["Key"].AsGodotDictionary()["Finish"] = 1; } catch { } }
                if (mower) levelValue["Mower"] = true;
                if (difficult) levelValue["Difficult"] = true;
                if (levelValue.ContainsKey("Star")) levelValue["Star"] = 3;
                levelValue["Reward"] = true;
                try { setVal.Invoke(gsm, new object[] { key, levelValue }); return 1; } catch { }
            }
            catch { }
            return 0;
        }

        
        
        public static void GetShopAllItems()
        {
            try
            {
                var rm = FindType("ResourceManager");
                if (rm == null) { Bootstrap.Log("商店: 找不到 ResourceManager"); return; }
                var inst = rm.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (inst == null) { Bootstrap.Log("商店: ResourceManager.Instance 为空"); return; }
                var shopsF = rm.GetField("SHOPS", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var shops = shopsF != null ? shopsF.GetValue(inst) : null;
                if (!(shops is System.Collections.IDictionary sdict)) { Bootstrap.Log("商店: SHOPS 为空"); return; }
                var gsmType = FindType("GameSaveManager");
                var gsm = gsmType?.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (gsm == null || gsmType == null) { Bootstrap.Log("商店: GameSaveManager 为空"); return; }
                var setFeat = gsmType.GetMethod("SetFeatureValue", new Type[] { typeof(string), typeof(Godot.Variant) });
                var getPkt = gsmType.GetMethod("GetTowerDefensePacketValue", new Type[] { typeof(string) });
                var setPkt = gsmType.GetMethod("SetTowerDefensePacketValue", new Type[] { typeof(string), typeof(Godot.Collections.Dictionary) });
                string[] types = new string[] { "Total", "Item", "Packet", "Custom", "Garden" };
                int count = 0;
                foreach (System.Collections.DictionaryEntry kv in sdict)
                {
                    var shop = kv.Value;
                    if (shop == null) continue;
                    try
                    {
                        var initM = shop.GetType().GetMethod("Init", Type.EmptyTypes);
                        initM?.Invoke(shop, null);
                    }
                    catch { }
                    var gptl = FindMethodByPrefix(shop.GetType(), "GetPageTypeList", new Type[] { typeof(string) });
                    if (gptl == null) continue;
                    foreach (var type in types)
                    {
                        object pages = null;
                        try { pages = gptl.Invoke(shop, new object[] { type }); } catch { }
                        if (!(pages is System.Collections.IEnumerable pageEnum)) continue;
                        foreach (var pageObj in pageEnum)
                        {
                            var itemList = FindPropOrFieldVal(pageObj, "itemList");
                            if (!(itemList is System.Collections.IEnumerable itemEnum)) continue;
                            foreach (var itemObj in itemEnum)
                            {
                                var stageList = FindPropOrFieldVal(itemObj, "stageList");
                                if (!(stageList is System.Collections.IEnumerable stageEnum)) continue;
                                foreach (var stageObj in stageEnum)
                                {
                                    var saveType = FindPropOrFieldVal(stageObj, "saveType") as string;
                                    var saveKey = FindPropOrFieldVal(stageObj, "saveKey") as string;
                                    if (string.IsNullOrEmpty(saveType) || string.IsNullOrEmpty(saveKey)) continue;
                                    try
                                    {
                                        if (saveType == "Feature")
                                        {
                                            var openMaxNum = FindPropOrFieldVal(stageObj, "openMaxNum");
                                            if (openMaxNum != null && setFeat != null)
                                            {
                                                setFeat.Invoke(gsm, new object[] { saveKey, Godot.Variant.From(openMaxNum) });
                                                count++;
                                            }
                                        }
                                        else if (saveType == "TowerDefensePacket" && getPkt != null && setPkt != null)
                                        {
                                            Godot.Collections.Dictionary pv = getPkt.Invoke(gsm, new object[] { saveKey }) as Godot.Collections.Dictionary;
                                            if (pv == null) pv = new Godot.Collections.Dictionary();
                                            pv["Unlock"] = true;
                                            setPkt.Invoke(gsm, new object[] { saveKey, pv });
                                            count++;
                                        }
                                    }
                                    catch { }
                                }
                            }
                        }
                    }
                }
                var saveM = gsmType.GetMethod("SaveGameConfig", Type.EmptyTypes);
                saveM?.Invoke(gsm, null);
                Bootstrap.Log("商店全部物品: " + count + " 项已解锁");
            }
            catch (System.Exception ex) { Bootstrap.Log("商店全部物品异常: " + ex.Message); }
        }

        
        public static void ResetAllBrains()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = null;
                try { var cp = _tdmType.GetProperty("CurrentControl", BindingFlags.Public | BindingFlags.Static); if (cp != null) control = cp.GetValue(null); } catch { }
                if (control == null) { Bootstrap.Log("重置脑子: 无当前关卡"); return; }
                var gf = FindMethodExact(control.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                var brain = gf != null ? gf.Invoke(control, new object[] { new Godot.StringName("Brain") }) : null;
                if (brain == null || !GodotObject.IsInstanceValid(brain as GodotObject)) { Bootstrap.Log("重置脑子: 无 Brain feature"); return; }
                var bl = FindFieldVal(brain, "brainLine");
                if (bl is System.Collections.IList blist)
                {
                    for (int i = 0; i < blist.Count; i++)
                    {
                        if (blist[i] is Godot.Node n && GodotObject.IsInstanceValid(n)) { try { n.QueueFree(); } catch { } }
                    }
                    try { blist.Clear(); } catch { }
                }
                var cm = FindMethodByPrefix(brain.GetType(), "CreateBrain", new Type[] { typeof(int), typeof(int) });
                if (cm == null) return;
                int gridNum = 5;
                try
                {
                    var mfM = _tdmType.GetMethod("GetMapFeature", Type.EmptyTypes);
                    object mapFeat = mfM != null ? mfM.Invoke(null, null) : null;
                    if (mapFeat != null)
                    {
                        var cfg = FindPropOrFieldVal(mapFeat, "config");
                        var gn = FindPropOrFieldVal(cfg, "gridNum");
                        if (gn is Godot.Vector2I gv && gv.Y > 0 && gv.Y <= 20) gridNum = gv.Y;
                    }
                }
                catch { }
                var getLineUse = _tdmType.GetMethod("GetMapLineUse", new Type[] { typeof(int) });
                int done = 0;
                for (int j = 1; j <= gridNum; j++)
                {
                    bool lineUse = false;
                    try { if (getLineUse != null) lineUse = (bool)getLineUse.Invoke(tdm, new object[] { j }); } catch { }
                    if (!lineUse) continue;
                    try { cm.Invoke(brain, new object[] { j, -1 }); done++; } catch { }
                }
                Bootstrap.Log("重置脑子: " + done + " 行");
            }
            catch (System.Exception ex) { Bootstrap.Log("重置脑子异常: " + ex.Message); }
        }

        
        
        public static void ToggleScreenEffect(string name, bool add)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = null;
                
                try { var cp = _tdmType.GetProperty("CurrentControl", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static); if (cp != null) control = cp.GetValue(null); } catch { }
                if (control == null) control = FindFieldVal(tdm, "currentControl");
                if (control == null) { Bootstrap.Log("屏幕效果: 无当前关卡"); return; }
                
                var gf = FindMethodExact(control.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                var se = gf != null ? gf.Invoke(control, new object[] { new Godot.StringName("ScreenEffect") }) : null;
                if (se == null) { Bootstrap.Log("屏幕效果: 无 ScreenEffect feature"); return; }
                var hasM = FindMethodByPrefix(se.GetType(), "HasScreenEffect", new Type[] { typeof(string) });
                var addM = FindMethodByPrefix(se.GetType(), "AddScreenEffect", new Type[] { typeof(string) });
                var delM = FindMethodByPrefix(se.GetType(), "DeleteScreenEffect", new Type[] { typeof(string) });
                if (hasM == null) return;
                bool exists = (bool)hasM.Invoke(se, new object[] { name });
                if (add && !exists && addM != null) { addM.Invoke(se, new object[] { name }); Bootstrap.Log("屏幕效果: 已添加 " + name); }
                else if (!add && exists && delM != null) { delM.Invoke(se, new object[] { name }); Bootstrap.Log("屏幕效果: 已移除 " + name); }
                else Bootstrap.Log("屏幕效果: " + name + (add ? " 已存在" : " 不存在"));
                
                if (!add) DeleteScreenEffectNodes(name);
            }
            catch (System.Exception ex) { Bootstrap.Log("屏幕效果异常: " + ex.Message); }
        }

        
        static void DeleteScreenEffectNodes(string name)
        {
            try
            {
                var root = _lastRoot;
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                string prefix = name == "Storm" ? "ScreenEffectStorm" : "ScreenEffectRain";
                WalkDeleteEffect(root, prefix);
            }
            catch { }
        }

        static void WalkDeleteEffect(Node node, string prefix)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name.StartsWith(prefix)) child.QueueFree();
                }
                catch { }
                WalkDeleteEffect(child, prefix);
            }
        }

        
        
        public static void ApplyWavePaused()
        {
            try
            {
                if (!ModSettings.WavePaused) return;
                var cm = FindType("CommandManager");
                if (cm == null) return;
                var inst = cm.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (inst == null) return;
                var f = cm.GetField("debugWavePaused", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(bool) && !(bool)f.GetValue(inst))
                    f.SetValue(inst, true);
            }
            catch { }
        }

        
        static readonly System.Collections.Generic.Dictionary<string, double> _spawnOrigNums = new System.Collections.Generic.Dictionary<string, double>();
        static int _spawnMultLastWave = -1;
        static object _spawnMultCfg;
        static bool _spawnMultLogged;

        
        
        static object FindWaveFeatureInstance(object control)
        {
            try
            {
                var t = control.GetType();
                while (t != null)
                {
                    foreach (var f in t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                    {
                        var ft = f.FieldType;
                        if (!ft.IsGenericType) continue;
                        if (ft.GetGenericTypeDefinition() != typeof(System.Collections.Generic.Dictionary<,>)) continue;
                        var ga = ft.GetGenericArguments();
                        if (ga.Length != 2 || ga[1].Name != "TowerDefenseBattleFeature") continue;
                        var dict = f.GetValue(control);
                        if (dict == null) continue;
                        var valuesProp = ft.GetProperty("Values");
                        if (valuesProp == null) continue;
                        var vals = valuesProp.GetValue(dict) as System.Collections.IEnumerable;
                        if (vals == null) continue;
                        foreach (var v in vals)
                        {
                            if (v != null && v.GetType().Name == "TowerDefenseBattleFeatureWave") return v;
                        }
                    }
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        
        
        public static void ApplySpawnMultiplier()
        {
            try
            {
                int mult = ModSettings.SpawnMultiplier;
                if (mult <= 1) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = FindFieldVal(tdm, "currentControl");   
                if (control == null) control = FindPropOrFieldVal(tdm, "currentControl");
                if (control == null) return;
                object wave = null;
                
                try
                {
                    var gf = FindMethodExact(control.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                    if (gf != null) wave = gf.Invoke(control, new object[] { new Godot.StringName("Wave") });
                }
                catch { }
                
                if (wave == null) wave = FindWaveFeatureInstance(control);
                if (wave == null)
                {
                    if (!_spawnMultLogged) { _spawnMultLogged = true; Bootstrap.Log("刷怪倍数: 未找到 Wave feature"); }
                    return;
                }
                var cfg = FindPropOrFieldVal(wave, "config");
                if (cfg == null) return;
                if (!ReferenceEquals(_spawnMultCfg, cfg)) { _spawnMultCfg = cfg; _spawnMultLastWave = -1; _spawnOrigNums.Clear(); }
                int curWave = 0;
                var cw = FindFieldVal(wave, "currentWave");
                if (cw is int cwi) curWave = cwi;
                else if (cw is double cwd) curWave = (int)cwd;
                if (curWave == _spawnMultLastWave) return;
                _spawnMultLastWave = curWave;
                var waveArr = FindPropOrFieldVal(cfg, "wave");   
                if (!(waveArr is System.Collections.IEnumerable waveEnum)) return;
                int waveIdx = 0;
                foreach (var waveObj in waveEnum)
                {
                    if (waveObj == null) { waveIdx++; continue; }
                    if (waveIdx != curWave && waveIdx != curWave + 1) { waveIdx++; continue; }
                    
                    var spawnList = FindFieldVal(waveObj, "spawn");
                    if (spawnList == null) spawnList = FindFieldVal(waveObj, "Spawn");
                    if (spawnList == null) spawnList = FindPropOrFieldVal(waveObj, "spawn");
                    if (!(spawnList is System.Collections.IEnumerable spawnEnum)) { waveIdx++; continue; }
                    int spIdx = 0;
                    foreach (var spawnObj in spawnEnum)
                    {
                        if (spawnObj == null) { spIdx++; continue; }
                        try
                        {
                            string key = waveIdx + "_" + spIdx;
                            
                            var numF = spawnObj.GetType().GetField("num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (numF == null) numF = spawnObj.GetType().GetField("Num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            double curVal = -1;
                            if (numF != null)
                            {
                                var v = numF.GetValue(spawnObj);
                                if (v is int iv) curVal = iv;
                                else if (v is double dv) curVal = dv;
                            }
                            if (curVal < 0)
                            {
                                var numP = spawnObj.GetType().GetProperty("num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                if (numP == null) numP = spawnObj.GetType().GetProperty("Num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                if (numP != null && numP.PropertyType == typeof(int)) curVal = (int)numP.GetValue(spawnObj);
                                else if (numP != null && numP.PropertyType == typeof(double)) curVal = (double)numP.GetValue(spawnObj);
                            }
                            if (curVal < 0) { spIdx++; continue; }
                            double orig;
                            if (!_spawnOrigNums.TryGetValue(key, out orig)) { orig = curVal; _spawnOrigNums[key] = orig; }
                            double target = Math.Round(orig * mult, 1);
                            if (Math.Abs(curVal - target) > 0.001)
                            {
                                if (numF != null && numF.FieldType == typeof(int)) numF.SetValue(spawnObj, (int)target);
                                else if (numF != null) numF.SetValue(spawnObj, target);
                                else
                                {
                                    var numP2 = spawnObj.GetType().GetProperty("num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                    if (numP2 == null) numP2 = spawnObj.GetType().GetProperty("Num", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                    if (numP2 != null) numP2.SetValue(spawnObj, (int)target);
                                }
                            }
                        }
                        catch { }
                        spIdx++;
                    }
                    waveIdx++;
                }
                if (!_spawnMultLogged) { _spawnMultLogged = true; Bootstrap.Log("刷怪倍数: " + mult + "x（每波应用，原始值已缓存）"); }
            }
            catch { }
        }

        
        static bool _customLevelInit;       
        static int _customWave;             
        static int _customWaveTimer;        
        static int _customExitTimer;        
        static bool _customNoSpawnSaved;    
        static bool _customNoSpawnTouched;  
        static bool _coffeeGamble;          
        class CustomWaveDef { public int delay; public string zombie; public int num; }
        static System.Collections.Generic.List<CustomWaveDef> _customWaves;   
        static string _importedMap;
        static string _importedCardMode;
        static string _importedTemplate;      
        static System.Collections.Generic.List<(string name, string val)> _importedFeatures;  
        static System.Collections.Generic.List<string> _importedCards;
        static System.Collections.Generic.List<CustomWaveDef> _importedWaves;
        static System.Collections.Generic.List<(string id, string prop, string val)> _importedOverrides;   
        static System.Collections.Generic.List<(int x, int y, string id)> _importedPrePlant;              
        static System.Collections.Generic.List<(int x, int y, string id)> _importedPreZombie;             
        static bool _customPreDone;            
        static int _overrideApplyTimer;        
        static int _globalOverrideTimer;       
        static bool _consoleReady;             
        static int _consoleTimer;              
        static Node _consoleRoot;              
        static double _consoleKeyLastMs = -1000; 
        static bool _capPrev;                  
        static System.Collections.Generic.List<(string id, string prop, string val)> _ovWalkList;      
        static System.Collections.Generic.List<(string id, string prop, string val)> _globalOverrides; 
        static bool _globalOverridesLoaded;
        static string _globalOverridesPath;

        
        public static void LaunchCustomLevel()
        {
            try
            {
                ModSettings.CustomLevelActive = true;
                _customLevelInit = false;
                _customWave = 0;
                _customWaveTimer = 0;
                _customExitTimer = 0;
                _customNoSpawnSaved = ModSettings.NoZombieSpawn;
                _customNoSpawnTouched = false;
                _coffeeGamble = true;
                _customWaves = DefaultWaves();
                object cfg = CustomLevelSource.GetTestLevelConfig();
                if (cfg == null) { Bootstrap.Log("自制关卡: 配置加载失败 " + CustomLevelSource.TestLevelPath); return; }
                
                ApplyCustomLevelConfig(cfg);
                EnterLevelWithConfig(cfg);
            }
            catch (System.Exception ex) { Bootstrap.Log("自制关卡异常: " + ex.Message); }
        }

        
        static void ApplyCustomLevelConfig(object cfg)
        {
            try
            {
                var mapF = FindFieldInfo(cfg, "map");
                if (mapF != null && mapF.FieldType == typeof(string)) { mapF.SetValue(cfg, "Frontlawn"); Bootstrap.Log("自制关卡: 地图=Frontlawn(前院)"); }
                var bm = FindFieldInfo(cfg, "_packetBankMethod");
                if (bm != null && bm.FieldType.IsEnum)
                {
                    bool set = false;
                    try { bm.SetValue(cfg, Enum.Parse(bm.FieldType, "PRESET", true)); set = true; } catch { }
                    if (!set) { try { bm.SetValue(cfg, System.Enum.ToObject(bm.FieldType, 2)); set = true; } catch { } }
                    if (set) Bootstrap.Log("自制关卡: 卡槽模式=PRESET(禁自选)");
                }
                var coffeeCfg = GetCoffeeBeanConfig();
                var pbl = FindFieldInfo(cfg, "packetBankList");
                if (pbl != null && pbl.FieldType.IsArray && coffeeCfg != null)
                {
                    var elem = pbl.FieldType.GetElementType();
                    var arr = System.Array.CreateInstance(elem, 6);
                    for (int i = 0; i < 6; i++) { try { arr.SetValue(coffeeCfg, i); } catch { } }
                    pbl.SetValue(cfg, arr);
                    Bootstrap.Log("自制关卡: 预设卡槽=咖啡豆 x6");
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("自制关卡配置改造异常: " + ex.Message); }
        }

        
        static object GetCoffeeBeanConfig()
        {
            try
            {
                var plantIds = GetPacketIds(true);
                if (plantIds == null) return null;
                string id = null;
                foreach (var pid in plantIds)
                {
                    if (pid == null) continue;
                    if (pid.IndexOf("Coffeebean", StringComparison.OrdinalIgnoreCase) >= 0 || pid.IndexOf("CoffeeBean", StringComparison.OrdinalIgnoreCase) >= 0) { id = pid; break; }
                }
                if (id == null)
                {
                    foreach (var pid in plantIds)
                    {
                        if (pid == null || pid.IndexOf("Coffee", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (pid.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (pid.IndexOf("Blover", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (pid.IndexOf("Sheild", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        id = pid; break;
                    }
                }
                if (id == null) { Bootstrap.Log("自制关卡: 未找到咖啡豆卡 id"); return null; }
                Bootstrap.Log("自制关卡: 咖啡豆卡 id=" + id);
                return GetConfig(id);
            }
            catch (System.Exception ex) { Bootstrap.Log("自制关卡咖啡豆异常: " + ex.Message); return null; }
        }

        
        static System.Collections.Generic.List<CustomWaveDef> DefaultWaves()
        {
            var l = new System.Collections.Generic.List<CustomWaveDef>();
            l.Add(new CustomWaveDef { delay = 25, zombie = "ZombieNormal", num = 3 });
            l.Add(new CustomWaveDef { delay = 25, zombie = "ZombieNormal", num = 5 });
            l.Add(new CustomWaveDef { delay = 25, zombie = "ZombieNormal", num = 8 });
            return l;
        }

        
        static bool ParsePvzLevelFile(string path)
        {
            try
            {
                if (!GodotFileExists(path)) { Bootstrap.Log("导入关卡: 文件不存在 " + path); return false; }
                string[] lines = ReadLinesGodot(path);
                _importedMap = null; _importedCardMode = null; _importedTemplate = null;
                _importedFeatures = new System.Collections.Generic.List<(string, string)>();
                _importedCards = new System.Collections.Generic.List<string>();
                _importedWaves = new System.Collections.Generic.List<CustomWaveDef>();
                _importedOverrides = new System.Collections.Generic.List<(string, string, string)>();
                _importedPrePlant = new System.Collections.Generic.List<(int, int, string)>();
                _importedPreZombie = new System.Collections.Generic.List<(int, int, string)>();
                _customPreDone = false;
                foreach (var raw in lines)
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToUpperInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "MAP": _importedMap = val; break;
                        case "TEMPLATE": _importedTemplate = val; break;
                        case "FEATURE":
                            { int cidx = val.IndexOf(':'); _importedFeatures.Add((cidx > 0 ? val.Substring(0, cidx).Trim() : val.Trim(), val)); }
                            break;
                        case "CARDMODE": _importedCardMode = val.ToLowerInvariant(); break;
                        case "CARDS":
                            foreach (var c in val.Split(','))
                            {
                                var t = c.Trim();
                                if (t.Length == 0) continue;
                                int x = t.IndexOf('×');
                                if (x > 0 && int.TryParse(t.Substring(x + 1), out int cnt))
                                {
                                    string id = t.Substring(0, x).Trim();
                                    for (int i = 0; i < cnt; i++) _importedCards.Add(id);
                                }
                                else _importedCards.Add(t);
                            }
                            break;
                        case "WAVE":
                            
                            var d = new CustomWaveDef { delay = 25, zombie = "ZombieNormal", num = 1 };
                            string rest = val;
                            int colon = val.IndexOf(':');
                            if (colon > 0)
                            {
                                if (int.TryParse(val.Substring(0, colon).Trim(), out int dv)) d.delay = dv;
                                rest = val.Substring(colon + 1);
                            }
                            int x2 = rest.IndexOf('×');
                            if (x2 > 0)
                            {
                                d.zombie = rest.Substring(0, x2).Trim();
                                if (int.TryParse(rest.Substring(x2 + 1).Trim(), out int c2)) d.num = c2;
                            }
                            else
                            {
                                int xi = rest.ToLowerInvariant().IndexOf('x');
                                if (xi > 0)
                                {
                                    d.zombie = rest.Substring(0, xi).Trim();
                                    if (int.TryParse(rest.Substring(xi + 1).Trim(), out int c3)) d.num = c3;
                                }
                                else d.zombie = rest.Trim();
                            }
                            if (d.zombie.Length == 0) d.zombie = "ZombieNormal";
                            _importedWaves.Add(d);
                            break;
                        case "OVERRIDE":
                            
                            {
                                int co = val.IndexOf(':');
                                if (co > 0)
                                {
                                    string id = val.Substring(0, co).Trim();
                                    foreach (var kv in val.Substring(co + 1).Split(','))
                                    {
                                        var t = kv.Trim();
                                        int eq2 = t.IndexOf('=');
                                        if (eq2 > 0) _importedOverrides.Add((id, t.Substring(0, eq2).Trim().ToLowerInvariant(), t.Substring(eq2 + 1).Trim()));
                                    }
                                }
                            }
                            break;
                        case "PREPLANT":
                        case "PREZOMBIE":
                            
                            {
                                int cc = val.IndexOf(':');
                                if (cc > 0)
                                {
                                    var pos = val.Substring(0, cc).Trim().Split(',');
                                    string id = val.Substring(cc + 1).Trim();
                                    if (pos.Length == 2 && int.TryParse(pos[0].Trim(), out int px) && int.TryParse(pos[1].Trim(), out int py))
                                    {
                                        if (key == "PREPLANT") _importedPrePlant.Add((px, py, id));
                                        else _importedPreZombie.Add((px, py, id));
                                    }
                                }
                            }
                            break;
                    }
                }
                Bootstrap.Log("导入关卡: 解析完成 地图=" + (_importedMap ?? "默认") + " 卡=" + _importedCards.Count + " 波=" + _importedWaves.Count);
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("导入关卡解析异常: " + ex.Message); return false; }
        }

        
        public static void ImportLevelFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                if (!ParsePvzLevelFile(path)) return;
                ModSettings.CustomLevelActive = true;
                _customLevelInit = false;
                _customWave = 0;
                _customWaveTimer = 0;
                _customExitTimer = 0;
                _customNoSpawnSaved = ModSettings.NoZombieSpawn;
                _customNoSpawnTouched = false;
                _coffeeGamble = false;
                _customWaves = (_importedWaves != null && _importedWaves.Count > 0) ? _importedWaves : DefaultWaves();
                
                object cfg;
                if (!string.IsNullOrEmpty(_importedTemplate))
                {
                    cfg = Godot.GD.Load(_importedTemplate);
                    if (cfg == null) { Bootstrap.Log("导入关卡: 官方模板加载失败 " + _importedTemplate); return; }
                    Bootstrap.Log("导入关卡: 已加载官方模板 " + _importedTemplate);
                }
                else
                {
                    cfg = CustomLevelSource.GetTestLevelConfig();
                    if (cfg == null) { Bootstrap.Log("导入关卡: 基础配置加载失败"); return; }
                }
                
                if (!string.IsNullOrEmpty(_importedMap))
                {
                    var mapF = FindFieldInfo(cfg, "map");
                    if (mapF != null && mapF.FieldType == typeof(string)) mapF.SetValue(cfg, _importedMap);
                }
                
                var bm = FindFieldInfo(cfg, "_packetBankMethod");
                if (bm != null && bm.FieldType.IsEnum)
                {
                    string mode = _importedCardMode ?? "preset";
                    string enumName = mode.StartsWith("choose") ? "CHOOSE" : "PRESET";
                    try { bm.SetValue(cfg, Enum.Parse(bm.FieldType, enumName, true)); } catch { }
                }
                
                if (_importedCards != null && _importedCards.Count > 0)
                {
                    var pbl = FindFieldInfo(cfg, "packetBankList");
                    if (pbl != null && pbl.FieldType.IsArray)
                    {
                        var elem = pbl.FieldType.GetElementType();
                        var arr = System.Array.CreateInstance(elem, _importedCards.Count);
                        for (int i = 0; i < _importedCards.Count; i++)
                        {
                            var cc = GetConfig(_importedCards[i]);
                            if (cc != null) { try { arr.SetValue(cc, i); } catch { } }
                        }
                        pbl.SetValue(cfg, arr);
                    }
                }
                
                if (_importedFeatures != null && _importedFeatures.Count > 0)
                {
                    foreach (var (fname, _) in _importedFeatures)
                    {
                        string fn = fname.ToUpperInvariant();
                        if (fn == "FOG") ModSettings.ForceFog = true;
                        else if (fn == "RAIN") ModSettings.ForceRain = true;
                        else if (fn == "BOSS") ModSettings.BossNoBow = true;
                        else if (fn == "SEEDRANDOM") ModSettings.SeedBankRandom = true;
                        else if (fn == "CHOOSEALL") ModSettings.CanChooseAll = true;
                        else if (fn == "NOREDLINE") ModSettings.IgnoreRedLine = true;
                        else if (fn == "NOSPAWN") ModSettings.NoZombieSpawn = true;
                        else if (fn == "WAVEPAUSE") ModSettings.WavePaused = true;
                        else if (fn == "VASERANDOM") ModSettings.VaseRandom = true;
                        else if (fn == "CONVEYOR") ModSettings.ConveyorFast = true;
                    }
                    ModSettings.Save();
                    Bootstrap.Log("导入关卡: 应用机制 " + _importedFeatures.Count + " 项");
                }
                EnterLevelWithConfig(cfg);
                Bootstrap.Log("导入关卡: 进入对局 " + FileNameNoExt(path));
            }
            catch (System.Exception ex) { Bootstrap.Log("导入关卡异常: " + ex.Message); }
        }

        
        public static string ExportPvzData()
        {
            try
            {
                string json = BuildPvzDataJson();
                string dir = GetExeDir();
                string path = dir + (dir.EndsWith("\\") || dir.EndsWith("/") ? "" : "\\") + "pvz_data.json";
                WriteTextGodot(path, json);
                Bootstrap.Log("导出图鉴数据: " + path);
                return path;
            }
            catch (System.Exception ex) { Bootstrap.Log("导出图鉴数据异常: " + ex.Message); return null; }
        }

        
        static string GetExeDir()
        {
            try { var exe = Godot.OS.GetExecutablePath(); int si = LastSlashIdx(exe); if (si > 0) return ReplaceChars(exe.Substring(0, si), '/', '\\'); } catch { }
            return Godot.ProjectSettings.GlobalizePath("user://");
        }

        
        static string BuildPvzDataJson()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("{");
            
            sb.AppendLine("  \"plants\": [");
            var pRows = new System.Collections.Generic.List<string>();
            var plants = GetPacketIds(true);
            foreach (var id in plants) { if (string.IsNullOrEmpty(id)) continue; pRows.Add("    " + DumpCardJson(id, true)); }
            sb.AppendLine(string.Join(",\n", pRows));
            sb.AppendLine("  ],");
            
            sb.AppendLine("  \"zombies\": [");
            var zRows = new System.Collections.Generic.List<string>();
            var zombies = GetPacketIds(false);
            foreach (var id in zombies) { if (string.IsNullOrEmpty(id)) continue; zRows.Add("    " + DumpCardJson(id, false)); }
            sb.AppendLine(string.Join(",\n", zRows));
            sb.AppendLine("  ],");
            
            sb.AppendLine("  \"maps\": [");
            var mRows = new System.Collections.Generic.List<string>();
            var maps = new (string id, string name, int cols, int rows)[]
            {
                ("Frontlawn", "前院", 9, 5),
                ("FrontlawnNight", "前院·夜晚", 9, 5),
                ("Pool", "泳池", 9, 6),
                ("PoolNight", "泳池·夜晚", 9, 6),
                ("Roof", "屋顶", 9, 5),
                ("RoofNight", "屋顶·夜晚", 9, 5),
                ("Fog", "迷雾", 9, 6),
                ("NightFog", "迷雾·夜晚", 9, 6),
                ("TreasureIslandFrontLawn", "藏宝岛前院", 9, 5),
                ("Vase", "罐子关", 9, 5),
            };
            foreach (var m in maps) mRows.Add("    { \"id\": \"" + m.id + "\", \"name\": \"" + m.name + "\", \"cols\": " + m.cols + ", \"rows\": " + m.rows + " }");
            sb.AppendLine(string.Join(",\n", mRows));
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        
        public static string ExportLevelMakerAssets()
        {
            try
            {
                string lmDir = GetLevelMakerDir();
                string mapsDir = lmDir + "\\maps";
                Godot.DirAccess.MakeDirAbsolute(lmDir);
                Godot.DirAccess.MakeDirAbsolute(mapsDir);
                
                WriteTextGodot(lmDir + "\\pvz_data.json", BuildPvzDataJson());
                
                var maps = new (string id, string res)[]
                {
                    ("Frontlawn", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Frontlawn/Frontlawn.jpg"),
                    ("FrontlawnNight", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Frontlawn/FrontlawnNight.jpg"),
                    ("Pool", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Backyard/PoolBase.jpg"),
                    ("PoolNight", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Backyard/PoolBaseNight.jpg"),
                    ("Roof", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Roof/Roof.jpg"),
                    ("RoofNight", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Roof/RoofNight.jpg"),
                    ("Fog", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Backyard/PoolBase.jpg"),
                    ("NightFog", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Backyard/PoolBaseNight.jpg"),
                    ("TreasureIslandFrontLawn", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/TreasureIsland/TreasureIslandFrontlawn.jpg"),
                    ("Vase", "res://Asset/Texture/TowerDefense/Background/TowerDefenseMap/Frontlawn/Frontlawn.jpg"),
                };
                int okMaps = 0;
                foreach (var m in maps)
                {
                    try
                    {
                        var tex = Godot.GD.Load<Godot.Texture2D>(m.res);
                        if (tex != null && GodotObject.IsInstanceValid(tex))
                        {
                            var img = tex.GetImage();
                            if (img != null) { img.SavePng(mapsDir + "\\" + m.id + ".png"); okMaps++; }
                        }
                    }
                    catch { }
                }
                
                StartIconExport();
                Bootstrap.Log("导出制作器资源包: " + lmDir + " 地图" + okMaps + "张");
                return lmDir;
            }
            catch (System.Exception ex) { Bootstrap.Log("导出制作器资源包异常: " + ex.Message); return null; }
        }

        static string GetLevelMakerDir()
        {
            string dir = GetExeDir();
            return dir + (dir.EndsWith("\\") || dir.EndsWith("/") ? "" : "\\") + "levelmaker";
        }

        
        static void CollectOfficialTres(string dir, string chapter, System.Collections.Generic.List<string> rows)
        {
            var da = Godot.DirAccess.Open(dir);
            if (da == null) return;
            var files = da.GetFiles();
            for (int i = 0; i < files.Length; i++)
            {
                var f = files[i];
                if (f.EndsWith(".tres", StringComparison.OrdinalIgnoreCase))
                {
                    string id = FileNameNoExt(f);
                    rows.Add("    { \"id\": \"" + EscapeJson(id) + "\", \"name\": \"" + EscapeJson(chapter + " / " + id) + "\", \"path\": \"" + EscapeJson(dir + "/" + f) + "\" }");
                }
            }
            var dirs = da.GetDirectories();
            for (int i = 0; i < dirs.Length; i++)
                CollectOfficialTres(dir + "/" + dirs[i], chapter, rows);
        }

        
        public static string ExportOfficialLevelList()
        {
            try
            {
                var rows = new System.Collections.Generic.List<string>();
                string baseDir = "res://Asset/Config/Level/TowerDefense";
                var chapters = new[] { "Chapter1", "Chapter2", "Chapter3", "Chapter4", "Chapter5", "Chapter6", "Chapter7", "Chapter8", "Chapter9", "Challenge", "MiniGames", "IZM", "IZM2", "Survival", "Quiz", "Shooting", "Vase" };
                foreach (var ch in chapters)
                    CollectOfficialTres(baseDir + "/" + ch, ch, rows);
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("[");
                sb.AppendLine(string.Join(",\n", rows));
                sb.AppendLine("]");
                string path = GetLevelMakerDir() + "\\official_levels.json";
                WriteTextGodot(path, sb.ToString());
                Bootstrap.Log("导出官方关卡清单: " + rows.Count + " 关 -> " + path);
                return path;
            }
            catch (System.Exception ex) { Bootstrap.Log("导出官方关卡清单异常: " + ex.Message); return null; }
        }

        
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

        
        static string GlobalOverridesPath()
        {
            if (_globalOverridesPath != null) return _globalOverridesPath;
            _globalOverridesPath = ModSettings.SaveDir + "plant_overrides.txt";
            return _globalOverridesPath;
        }

        static void EnsureGlobalOverridesLoaded()
        {
            if (_globalOverridesLoaded) return;
            _globalOverridesLoaded = true;
            try
            {
                string path = GlobalOverridesPath();
                if (!GodotFileExists(path)) return;
                var lines = ReadLinesGodot(path);
                if (lines.Length == 0) return;
                var list = new System.Collections.Generic.List<(string, string, string)>();
                foreach (var raw in lines)
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    var parts = line.Split('|');
                    if (parts.Length < 3) continue;
                    string id = parts[0].Trim();
                    string prop = parts[1].Trim().ToLowerInvariant();
                    string val = parts[2].Trim();
                    if (id.Length == 0 || val.Length == 0) continue;
                    list.Add((id, prop, val));
                }
                if (list.Count > 0)
                {
                    _globalOverrides = list;
                    Bootstrap.Log("全局属性覆盖: 已加载 " + list.Count + " 条");
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("全局属性覆盖加载异常: " + ex.Message); }
        }

        
        public static int GetGlobalOverrideCount()
        {
            try { EnsureGlobalOverridesLoaded(); return _globalOverrides == null ? 0 : _globalOverrides.Count; }
            catch { return 0; }
        }

        
        public static void ClearGlobalOverrides()
        {
            try
            {
                _globalOverrides = null;
                _globalOverridesLoaded = true;
                string path = GlobalOverridesPath();
                using (var fw = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write))
                {
                    if (fw != null) fw.StoreString("");
                }
                Bootstrap.Log("全局属性覆盖: 已清除");
            }
            catch { }
        }

        
        static void ApplyGlobalOverrides(Node root)
        {
            try
            {
                EnsureGlobalOverridesLoaded();
                if (_globalOverrides == null || _globalOverrides.Count == 0) return;
                if (++_globalOverrideTimer % 5 == 0) ApplyOverridesToPlants(root, _globalOverrides);
            }
            catch { }
        }

        
        public static void ToggleConsoleIfIdle()
        {
            double now = (double)Time.GetTicksMsec();
            if (now - _consoleKeyLastMs < 300) return;
            _consoleKeyLastMs = now;
            OpenConsolePanel();
        }

        
        public static void OpenConsolePanel()
        {
            try
            {
                if (_consoleRoot == null || !GodotObject.IsInstanceValid(_consoleRoot)) { Bootstrap.Log("打开控制台: 无场景"); return; }
                var tree = _consoleRoot.GetTree();
                var top = (tree != null && tree.Root != null) ? tree.Root : _consoleRoot;
                var cm = FindNodeByName(top, "CommandManager");
                if (cm == null) { Bootstrap.Log("打开控制台: 控制台未加载"); return; }
                
                SetProcessModeAlways(cm);
                
                bool visible = false;
                if (FindPropOrFieldVal(cm, "_guiLayer") is Godot.CanvasLayer gl) visible = gl.Visible;
                var m = FindMethodExact(cm.GetType(), "SetCommandLayerVisible", new[] { typeof(bool) });
                if (m != null)
                {
                    m.Invoke(cm, new object[] { !visible });
                    Bootstrap.Log("打开控制台: " + (visible ? "已关闭" : "已打开") + " gui=" + (!visible) + " paused=" + (cm.GetTree() != null ? cm.GetTree().Paused.ToString() : "?"));
                }
                else
                {
                    if (FindPropOrFieldVal(cm, "_guiLayer") is Godot.CanvasLayer gl2) gl2.Visible = !visible;
                    var tree2 = cm.GetTree();
                    if (tree2 != null) tree2.Paused = !visible;
                    Bootstrap.Log("打开控制台: " + (visible ? "已关闭(兜底)" : "已打开(兜底)"));
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("打开控制台异常: " + ex.Message); }
        }

        
        static int SetProcessModeAlways(Node n)
        {
            int count = 0;
            if (n == null) return 0;
            try { n.ProcessMode = Godot.Node.ProcessModeEnum.Always; count++; } catch { }
            foreach (var c in n.GetChildren(true))
            {
                try { c.ProcessMode = Godot.Node.ProcessModeEnum.Always; count++; } catch { }
                count += SetProcessModeAlways(c);
            }
            return count;
        }

        
        static Node FindNodeByName(Node start, string name)
        {
            if (start == null) return null;
            if (start.Name.ToString() == name) return start;
            foreach (var c in start.GetChildren(true))
            {
                var r = FindNodeByName(c, name);
                if (r != null) return r;
            }
            return null;
        }

        
        
        static void EnableConsole(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                var cm = (tree != null && tree.Root != null) ? FindNodeByName(tree.Root, "CommandManager") : null;
                if (cm == null)
                {
                    
                    var scene = Godot.GD.Load<Godot.PackedScene>("res://Core/CommandManager/CommandManager.tscn");
                    if (scene == null) { Bootstrap.Log("控制台: 场景加载失败"); return; }
                    cm = scene.Instantiate();
                    if (cm == null) { Bootstrap.Log("控制台: 实例化失败"); return; }
                    root.AddChild(cm);   
                    
                    try { cm.AddChild(new ConsoleInputCatcher()); } catch { }
                    _consoleReady = false;   
                }
                if (_consoleReady) return;   
                var t = cm.GetType();
                
                try
                {
                    var dbgF = t.GetField("debug", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (dbgF != null && dbgF.FieldType == typeof(bool)) dbgF.SetValue(cm, true);
                }
                catch { }
                
                
                try { cm.ProcessMode = Godot.Node.ProcessModeEnum.Always; } catch { }
                int setN = SetProcessModeAlways(cm);
                
                try
                {
                    if (FindPropOrFieldVal(cm, "_guiLayer") is Godot.CanvasLayer clG) clG.Layer = 200;
                }
                catch { }
                
                try
                {
                    var obF = FindFieldRec(t, "_openButton");
                    if (obF != null && obF.GetValue(cm) is Godot.Control ob) ob.Visible = false;
                }
                catch { }
                try { var init = t.GetMethod("Init", Type.EmptyTypes); if (init != null) init.Invoke(cm, null); } catch { }
                _consoleReady = true;
                Bootstrap.Log("控制台: 已开启（Always节点=" + setN + " layer=200）");
            }
            catch (System.Exception ex) { Bootstrap.Log("控制台开启异常: " + ex.Message); }
        }

        
        static string EscapeJson(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
        }

        
        static void ApplyImportedOverrides(Node root)
        {
            if (_importedOverrides != null && _importedOverrides.Count > 0) ApplyOverridesToPlants(root, _importedOverrides);
        }

        
        static void ApplyOverridesToPlants(Node root, System.Collections.Generic.List<(string id, string prop, string val)> list)
        {
            try
            {
                if (list == null || list.Count == 0) return;
                var tree = root != null ? root.GetTree() : null;
                if (tree == null || tree.Root == null) return;
                _ovWalkList = list;
                OverrideWalk(tree.Root);
                _ovWalkList = null;
            }
            catch { }
        }

        static void OverrideWalk(Node node)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    try
                    {
                        if (child is Node2D n2 && GodotObject.IsInstanceValid(n2) && ESP.GetCamp(n2) == "Plant")
                        {
                            string id = GetPlantPacketId(n2);
                            if (string.IsNullOrEmpty(id)) continue;
                            if (_ovWalkList == null) continue;
                            foreach (var ov in _ovWalkList)
                            {
                                if (!string.Equals(ov.id, id, StringComparison.OrdinalIgnoreCase)) continue;
                                double v;
                                if (!double.TryParse(ov.val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) continue;
                                string p = ov.prop;
                                if (p == "fireinterval" || p == "攻速") ApplyPlantFireIntervalDirect(n2, v);
                                else if (p == "hp" || p == "血量") ApplyPlantHpDirect(n2, v);
                                else if (p == "cost" || p == "阳光") ApplyPlantCostDirect(n2, v);
                                else if (p == "cooldown" || p == "冷却") ApplyPlantCooldownDirect(n2, v);
                            }
                        }
                    }
                    catch { }
                    OverrideWalk(child);
                }
            }
            catch { }
        }

        
        static string GetPlantPacketId(Node2D n)
        {
            try
            {
                var cfg = FindPropOrFieldVal(n, "config");
                if (cfg == null) cfg = FindPropOrFieldVal(n, "packetConfig");
                if (cfg == null) return null;
                var id = FindPropOrFieldVal(cfg, "id") as string;
                if (string.IsNullOrEmpty(id)) id = FindPropOrFieldVal(cfg, "name") as string;
                if (string.IsNullOrEmpty(id)) id = FindPropOrFieldVal(cfg, "saveKey") as string;
                return id;
            }
            catch { return null; }
        }

        
        static void ApplyPlantFireIntervalDirect(Node2D n, double v)
        {
            try
            {
                var comp = FindPlantFireComponent(n);
                if (comp == null) return;
                var t = comp.GetType();
                var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                var f = t.GetField("fireInterval", bf);
                if (f != null && f.FieldType == typeof(float)) { f.SetValue(comp, (float)v); var fb = t.GetField("fireIntervalBase", bf); if (fb != null && fb.FieldType == typeof(float)) fb.SetValue(comp, (float)v); }
                var nfp = n.GetType().GetProperty("fireInterval", bf);
                if (nfp != null && nfp.PropertyType == typeof(double)) { var st = nfp.GetSetMethod(true); if (st != null) st.Invoke(n, new object[] { (double)v }); }
            }
            catch { }
        }

        
        static void ApplyPlantHpDirect(Node2D n, double v)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst == null) return;
                var f = FindFieldInfo(inst, "hitpoints");
                if (f != null)
                {
                    if (f.FieldType == typeof(double)) f.SetValue(inst, (double)v);
                    else if (f.FieldType == typeof(float)) f.SetValue(inst, (float)v);
                }
                var fb = FindFieldInfo(inst, "hitpointsBase");
                if (fb != null)
                {
                    if (fb.FieldType == typeof(double)) fb.SetValue(inst, (double)v);
                    else if (fb.FieldType == typeof(float)) fb.SetValue(inst, (float)v);
                }
            }
            catch { }
        }

        
        static void ApplyPlantCostDirect(Node2D n, double v)
        {
            try
            {
                var cfg = FindPropOrFieldVal(n, "config");
                if (cfg == null) return;
                var f = FindFieldInfo(cfg, "overrideCost");
                if (f != null)
                {
                    if (f.FieldType == typeof(int)) f.SetValue(cfg, (int)v);
                    else if (f.FieldType == typeof(double)) f.SetValue(cfg, (double)v);
                    else if (f.FieldType == typeof(float)) f.SetValue(cfg, (float)v);
                }
            }
            catch { }
        }

        
        static void ApplyPlantCooldownDirect(Node2D n, double v)
        {
            try
            {
                var cfg = FindPropOrFieldVal(n, "config");
                if (cfg == null) return;
                var f = FindFieldInfo(cfg, "overridePacketCooldown");
                if (f != null)
                {
                    if (f.FieldType == typeof(double)) f.SetValue(cfg, (double)v);
                    else if (f.FieldType == typeof(float)) f.SetValue(cfg, (float)v);
                    else if (f.FieldType == typeof(int)) f.SetValue(cfg, (int)v);
                }
            }
            catch { }
        }

        
        static void CustomLevelTick(Node root)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null)
                {
                    
                    if (++_customExitTimer > 60)
                    {
                        ModSettings.CustomLevelActive = false;
                        if (_customNoSpawnTouched) { ModSettings.NoZombieSpawn = _customNoSpawnSaved; _customNoSpawnTouched = false; }
                        _coffeeGamble = false;
                    }
                    return;
                }
                _customExitTimer = 0;
                
                if (!_customNoSpawnTouched) { ModSettings.NoZombieSpawn = true; _customNoSpawnTouched = true; }
                
                if (!_customLevelInit)
                {
                    _customLevelInit = SetupCustomSeedBank(root);
                    if (_customLevelInit) Bootstrap.Log("自制关卡: 卡槽已改造（咖啡豆 x6）");
                }
                
                if (!_customPreDone)
                {
                    _customPreDone = true;
                    if (_importedPrePlant != null)
                        foreach (var p in _importedPrePlant) { try { SpawnCharacter(p.id, new Vector2I(p.x, p.y)); } catch { } }
                    if (_importedPreZombie != null)
                        foreach (var z in _importedPreZombie) { try { SpawnCharacter(z.id, new Vector2I(z.x, z.y)); } catch { } }
                    if ((_importedPrePlant != null && _importedPrePlant.Count > 0) || (_importedPreZombie != null && _importedPreZombie.Count > 0))
                        Bootstrap.Log("自制关卡: 初始布局已生成");
                }
                
                if (_importedOverrides != null && _importedOverrides.Count > 0 && ++_overrideApplyTimer % 5 == 0) ApplyImportedOverrides(root);
                
                var waves = _customWaves ?? DefaultWaves();
                if (_customWave < waves.Count)
                {
                    var w = waves[_customWave];
                    if (++_customWaveTimer >= w.delay * 60)
                    {
                        _customWaveTimer = 0;
                        int spawned = 0;
                        for (int i = 0; i < w.num; i++)
                        {
                            var grid = new Vector2I(_bulletRand.Next(1, 9), _bulletRand.Next(1, 6));
                            if (SpawnCharacter(w.zombie, grid)) spawned++;
                        }
                        Bootstrap.Log("自制关卡: 第" + (_customWave + 1) + "波 刷 " + w.zombie + " x" + spawned);
                        _customWave++;
                    }
                }
                else if (_customWave == waves.Count)
                {
                    _customWave++;
                    Bootstrap.Log("自制关卡: 全部波次完成，胜利");
                    InvokeCommand("InstantWin");
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("自制关卡Tick异常: " + ex.Message); }
        }

        
        static bool SetupCustomSeedBank(Node root)
        {
            try
            {
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return false;
                var sbNodes = tree.Root.FindChildren("*", "TowerDefenseInGameSeedBank", true, false);
                if (sbNodes == null || sbNodes.Count == 0) return false;
                var sb = sbNodes[0];
                var t = sb.GetType();
                var delAll = t.GetMethod("DeleteAllPacket", Type.EmptyTypes);
                if (delAll != null) { try { delAll.Invoke(sb, null); } catch { } }
                
                var cfg = GetCoffeeBeanConfig();
                if (cfg == null) { Bootstrap.Log("自制关卡: 咖啡豆配置为空"); return false; }
                
                System.Reflection.MethodInfo add = null;
                foreach (var mi in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    if (mi.Name == "AddPacket" && mi.GetParameters().Length == 2) { add = mi; break; }
                if (add == null) { Bootstrap.Log("自制关卡: 找不到 AddPacket"); return false; }
                for (int i = 0; i < 6; i++)
                {
                    try { add.Invoke(sb, FillArgs(add, new object[] { cfg, true })); } catch { }
                }
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("自制关卡卡槽异常: " + ex.Message); return false; }
        }

        
        public static void ClearSeedBankAll(Node root)
        {
            try
            {
                var tree = root != null ? root.GetTree() : null;
                if (tree == null || tree.Root == null) { Bootstrap.Log("清空卡槽: 无场景"); return; }
                var sbNodes = tree.Root.FindChildren("*", "TowerDefenseInGameSeedBank", true, false);
                if (sbNodes == null || sbNodes.Count == 0) { Bootstrap.Log("清空卡槽: 未找到卡槽"); return; }
                var sb = sbNodes[0];
                var delAll = sb.GetType().GetMethod("DeleteAllPacket", Type.EmptyTypes);
                if (delAll == null) { Bootstrap.Log("清空卡槽: 无 DeleteAllPacket 方法"); return; }
                delAll.Invoke(sb, null);
                Bootstrap.Log("清空卡槽: 已清空");
            }
            catch (System.Exception ex) { Bootstrap.Log("清空卡槽异常: " + ex.Message); }
        }

        
        static bool IsCoffeeBeanConfig(object config)
        {
            try
            {
                if (config == null) return false;
                foreach (var fn in new[] { "id", "saveKey", "name", "packetName" })
                {
                    var v = FindPropOrFieldVal(config, fn) as string;
                    if (string.IsNullOrEmpty(v)) continue;
                    if (v.IndexOf("Coffeebean", StringComparison.OrdinalIgnoreCase) >= 0 || v.IndexOf("CoffeeBean", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
                return false;
            }
            catch { return false; }
        }

        
        static void RandomSpawnAt(Vector2I gridPos, double plantChance)
        {
            try
            {
                bool plant = _bulletRand.NextDouble() < plantChance;
                var ids = GetPacketIds(plant);
                if (ids == null || ids.Count == 0) { Bootstrap.Log("咖啡豆赌博: 无可用" + (plant ? "植物" : "僵尸") + " id"); return; }
                string id = ids[_bulletRand.Next(ids.Count)];
                bool ok = SpawnCharacter(id, gridPos);
                Bootstrap.Log("咖啡豆赌博: 原地生成" + (plant ? "植物" : "僵尸") + " " + id + (ok ? " 成功" : " 失败"));
            }
            catch (System.Exception ex) { Bootstrap.Log("咖啡豆赌博异常: " + ex.Message); }
        }

        public static void OnPlantPlaced(object packetShow, Vector2I gridPos)
        {
            try
            {
                if (!ModSettings.PlantColumn && !ModSettings.PlantTriple && !ModSettings.CustomLevelActive) return;
                if (_bulkPlanting) return;
                if (packetShow == null) return;
                var config = FindPropOrFieldVal(packetShow, "config");
                if (config == null) return;
                
                if (ModSettings.CustomLevelActive && _coffeeGamble && IsCoffeeBeanConfig(config))
                {
                    RandomSpawnAt(gridPos, 0.5);
                    return;   
                }
                _bulkPlanting = true;
                try
                {
                    if (_plantColumnMethod == null)
                        _plantColumnMethod = FindMethodByPrefix(config.GetType(), "Plant", new Type[] { typeof(Vector2I), typeof(bool), typeof(bool) });
                    if (_plantColumnMethod == null) return;
                    int rows = GetMapRowCount();
                    
                    if (ModSettings.PlantColumn)
                    {
                        for (int row = 1; row <= rows; row++)
                        {
                            if (row == gridPos.Y) continue;
                            try { _plantColumnMethod.Invoke(config, FillArgs(_plantColumnMethod, new object[] { new Vector2I(gridPos.X, row), true, true })); } catch { }
                        }
                    }
                    
                    if (ModSettings.PlantTriple)
                    {
                        for (int i = 0; i < 2; i++)
                            try { _plantColumnMethod.Invoke(config, FillArgs(_plantColumnMethod, new object[] { gridPos, true, true })); } catch { }
                    }
                    Bootstrap.Log("种列/三倍: 点击位置=" + gridPos + " 地图行数=" + rows);
                }
                finally { _bulkPlanting = false; }
            }
            catch { }
        }

        
        static int GetMapRowCount()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    var m = tdm.GetType().GetMethod("GetMapGridNum", Type.EmptyTypes);
                    if (m != null && m.Invoke(tdm, null) is Vector2I v && v.Y > 0 && v.Y <= 60)
                        return v.Y;
                }
            }
            catch { }
            return 5;
        }

        
        static void ApplyFogESP(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node target = tree != null && tree.Root != null ? tree.Root : root;
                int count = 0;
                WalkFogHide(target, ref count);
            }
            catch { }
        }

        static void WalkFogHide(Node node, ref int count)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    
                    if (child.GetType().Name == "TowerDefenseFog")
                    {
                        count++;
                        
                        try
                        {
                            var m = child.GetType().GetMethod("SetCanVisible", new Type[] { typeof(bool) });
                            if (m != null) m.Invoke(child, new object[] { false });
                        }
                        catch { }
                        try
                        {
                            var f = child.GetType().GetField("canVisible", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (f != null && f.FieldType == typeof(bool) && (bool)f.GetValue(child))
                                f.SetValue(child, false);
                        }
                        catch { }
                        try
                        {
                            var sf = child.GetType().GetField("sprite", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (sf != null && sf.GetValue(child) is Godot.Sprite2D spr && GodotObject.IsInstanceValid(spr))
                            {
                                var cm = spr.Modulate;
                                if (cm.A > 0.01f)
                                    spr.Modulate = new Color(cm.R, cm.G, cm.B, 0f);
                            }
                        }
                        catch { }
                    }
                }
                catch { }
                WalkFogHide(child, ref count);
            }
        }

        
        static void SetNodeVisible(Node node, bool v)
        {
            try
            {
                var t = node.GetType();
                while (t != null && t != typeof(object))
                {
                    var p = t.GetProperty("Visible", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (p != null && p.PropertyType == typeof(bool))
                    {
                        var setter = p.GetSetMethod(true);
                        if (setter != null) { setter.Invoke(node, new object[] { v }); return; }
                        var f = t.GetField("Visible", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (f != null) { f.SetValue(node, v); return; }
                    }
                    t = t.BaseType;
                }
            }
            catch { }
        }

        
        public static bool ShouldPreventSleep(object sleepComp)
        {
            return ModSettings.NoSleep;
        }

        
        
        public static bool ShouldBlockFogVisible(object fog, bool visible)
        {
            if (ModSettings.FogESP && visible)
            {
                try
                {
                    if (fog != null)
                    {
                        var t = fog.GetType();
                        var f = t.GetField("canVisible", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (f != null && f.FieldType == typeof(bool) && (bool)f.GetValue(fog))
                            f.SetValue(fog, false);
                        
                        var sf = t.GetField("sprite", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (sf != null && sf.GetValue(fog) is Godot.Sprite2D spr && GodotObject.IsInstanceValid(spr))
                        {
                            var m = spr.Modulate;
                            if (m.A > 0.01f)
                                spr.Modulate = new Color(m.R, m.G, m.B, 0f);
                        }
                    }
                }
                catch { }
                return true;   
            }
            return false;
        }

        static int _craterTimer;

        static int _zombieFunTimer;
        static int _zombieCacheTimer;
        static int _zombieFunLogTimer;
        static int _zombieApplyTimer;   
        static readonly System.Collections.Generic.List<Node2D> _zombieCache = new System.Collections.Generic.List<Node2D>();

        
        public static System.Collections.Generic.List<Node2D> GetZombieCache() { return _zombieCache; }

        
        static bool _netErrLogged;

        
        static void LogNetOnce(string tag, Exception ex)
        {
            if (_netErrLogged) return;
            _netErrLogged = true;
            try { Bootstrap.Log(tag + ": 首次异常 " + ex.Message); } catch { }
            try { Bootstrap.Log(tag + ": 堆栈 " + (ex.StackTrace ?? "")); } catch { }
        }

        
        public static string NetGetNodeKind(Node2D n)
        {
            try { return n != null ? n.GetType().Name : ""; } catch { return ""; }
        }

        
        
        public static object PvpReadField(object obj, string name)
        {
            return FindPropOrFieldVal(obj, name);
        }

        
        public static bool PvpWriteField(object obj, string name, object value)
        {
            try
            {
                if (obj == null) return false;
                var t = obj.GetType();
                var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null && !f.IsInitOnly) { f.SetValue(obj, value); return true; }
                var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (p != null && p.CanWrite) { p.SetValue(obj, value); return true; }
            }
            catch { }
            return false;
        }

        
        
        public static int PacketCost(string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) return -1;
                var v = FindPropOrFieldVal(cfg, "overrideCost");
                if (v is int ci && ci >= 0) return ci;
                if (v is double cd && cd >= 0) return (int)cd;
                if (v is float cf && cf >= 0) return (int)cf;
                var cc = FindPropOrFieldVal(cfg, "characterConfig");
                if (cc != null)
                {
                    var cv = FindPropOrFieldVal(cc, "cost");
                    if (cv is int ci2) return ci2;
                    if (cv is double dd2) return (int)dd2;
                    if (cv is float ff2) return (int)ff2;
                }
                return -1;
            }
            catch { return -1; }
        }

        
        public static string ZombieShopJson()
        {
            var sb = new System.Text.StringBuilder("[");
            bool first = true;
            try
            {
                var ids = GetPacketIds(false);
                for (int i = 0; i < ids.Count; i++)
                {
                    string id = ids[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    if (NetPvp.IsBannedCard(id, true)) continue;
                    int cost = PacketCost(id);
                    if (cost < 0) cost = 0;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"id\":\"").Append(EscapeJson(id))
                      .Append("\",\"name\":\"").Append(EscapeJson(GetPacketDisplayNameZh(id)))
                      .Append("\",\"cost\":").Append(cost).Append('}');
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("僵尸商店枚举异常: " + ex.Message); }
            sb.Append(']');
            return sb.ToString();
        }

        
        public static string PacketBrief(string id)
        {
            return (GetPacketDisplayNameZh(id) ?? id) + "(" + PacketCost(id) + ")";
        }

        
        
        public static System.Collections.Generic.List<string> PvpZombieCardIds()
        {
            var outIds = new System.Collections.Generic.List<string>();
            try
            {
                var ids = GetPacketIds(false);
                for (int i = 0; i < ids.Count; i++)
                {
                    string id = ids[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    if (NetPvp.IsBannedCard(id, true)) continue;
                    outIds.Add(id);
                }
            }
            catch { }
            return outIds;
        }

        
        public static int PvpCardCost(string id)
        {
            int c = PacketCost(id);
            return c < 0 ? 0 : c;
        }

        
        public static string PvpCardName(string id)
        {
            return GetPacketDisplayNameZh(id) ?? id;
        }

        
        
        
        public static string PacketShowId(object packetShow)
        {
            try
            {
                if (packetShow == null) return null;
                string pn = null;
                var cfg = FindPropOrFieldVal(packetShow, "config");
                if (cfg != null)
                {
                    pn = FindPropOrFieldVal(cfg, "saveKey") as string;
                    if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(cfg, "packetName") as string;
                    if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(cfg, "id") as string;
                }
                if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(packetShow, "originalSaveKey") as string;
                if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(packetShow, "saveKey") as string;
                return pn;
            }
            catch { return null; }
        }

        
        
        static bool IsPvpBannedPlant(string packetId)
        {
            return NetPvp.IsBannedCard(packetId, false);
        }

        
        
        
        public static bool ShouldBlockThisPlant(object packetShow)
        {
            try
            {
                if (!NetSession.InRoom || !NetSession.IsBattleMode) return false;
                
                if (NetSession.MyFaction == NetFaction.Zombie)
                {
                    if (!_pvpBanLogged) { _pvpBanLogged = true; Bootstrap.Log("对战模式：已拦截僵尸方种植"); }
                    return true;
                }
                string id = PacketShowId(packetShow);
                if (!IsPvpBannedPlant(id)) return false;
                if (!_pvpBanLogged)
                {
                    _pvpBanLogged = true;
                    Bootstrap.Log("对战模式：已拦截禁卡 " + id);
                }
                return true;
            }
            catch { return false; }
        }
        static bool _pvpBanLogged;
        
        static bool _pvpZoneLogged;

        
        
        
        public static bool ShouldBlockPlantAt(object packetShow, Vector2I gridPos)
        {
            try
            {
                if (!NetSession.InRoom || !NetSession.IsBattleMode) return false;
                
                if (NetSession.MyFaction == NetFaction.Zombie)
                {
                    if (!_pvpZoneLogged) { _pvpZoneLogged = true; Bootstrap.Log("对战模式：已拦截僵尸方种植"); }
                    return true;
                }
                
                if (IsPvpBannedPlant(PacketShowId(packetShow)))
                {
                    if (!_pvpBanLogged) { _pvpBanLogged = true; Bootstrap.Log("对战模式：已拦截禁卡"); }
                    return true;
                }
                
                if (gridPos.X > NetPvp.PlantMaxColumn)
                {
                    if (!_pvpZoneLogged)
                    {
                        _pvpZoneLogged = true;
                        Bootstrap.Log("对战模式：已拦截越区种植 x=" + gridPos.X +
                                      "（植物限 1.." + NetPvp.PlantMaxColumn + " 列）");
                    }
                    return true;
                }
                return false;
            }
            catch { return false; }
        }

        
        public static uint NetGetNodeId(Node2D n)
        {
            try { return n != null ? (uint)(n.GetInstanceId() & 0xFFFFFFFFUL) : 0u; } catch { return 0u; }
        }

        
        public static int NetGetNodeHpPercent(Node2D n)
        {
            try
            {
                if (n == null) return 100;
                double cur = -1, max = -1;
                string[] curNames = { "hp", "HP", "health", "Health", "currentHealth", "CurrentHealth", "bodyHp" };
                string[] maxNames = { "maxHp", "MaxHp", "maxHealth", "MaxHealth", "totalHp", "TotalHp" };
                for (int i = 0; i < curNames.Length && cur < 0; i++) cur = NetToDouble(FindPropOrFieldVal(n, curNames[i]));
                for (int i = 0; i < maxNames.Length && max < 0; i++) max = NetToDouble(FindPropOrFieldVal(n, maxNames[i]));
                if (cur >= 0 && max > 0) return (int)System.Math.Max(1, System.Math.Min(100, cur * 100.0 / max));
            }
            catch { }
            return 100;
        }

        

        
        static readonly System.Collections.Generic.List<Node2D> _plantCache = new System.Collections.Generic.List<Node2D>();
        public static System.Collections.Generic.List<Node2D> GetPlantCache() { return _plantCache; }

        
        
        
        public static string NetGetNodePacketId(Node2D n)
        {
            try
            {
                if (n == null) return null;
                
                
                string tname = n.GetType().Name;
                if (tname.IndexOf("Mower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tname.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0) return null;
                object cfg = FindPropOrFieldVal(n, "config");
                if (cfg == null) cfg = FindPropOrFieldVal(n, "characterConfig");
                if (cfg == null) cfg = FindPropOrFieldVal(n, "packetConfig");
                if (cfg == null) return null;
                string[] names = { "saveKey", "packetSaveKey", "id", "packetId", "characterId", "name" };
                for (int i = 0; i < names.Length; i++)
                {
                    var v = FindPropOrFieldVal(cfg, names[i]) as string;
                    if (string.IsNullOrEmpty(v)) continue;
                    if (GetConfig(v) != null) return v;
                }
            }
            catch { }
            return null;
        }

        
        
        
        
        public static bool NetIsGridOnLawn(Vector2I g)
        {
            return g.X >= 1 && g.X <= 40 && g.Y >= 1 && g.Y <= 8;
        }

        static MethodInfo _netMapGridPos;

        
        
        
        
        public static Vector2I NetWorldToGrid(Vector2 world)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    if (_netMapGridPos == null)
                        _netMapGridPos = tdm.GetType().GetMethod("GetMapGridPos", new Type[] { typeof(Vector2) });
                    if (_netMapGridPos != null && _netMapGridPos.Invoke(tdm, new object[] { world }) is Vector2I g
                        && NetIsGridOnLawn(g))
                        return g;
                }
            }
            catch { }
            try
            {
                var g2 = new Vector2I(1 + (int)(world.X / 80.0), 1 + (int)(world.Y / 100.0));
                if (NetIsGridOnLawn(g2)) return g2;
            }
            catch { }
            return new Vector2I(-1, -1);
        }

        
        
        
        public static Vector2I NetGetNodeGridPos(Node2D n)
        {
            try
            {
                if (n == null) return new Vector2I(-1, -1);
                var v = FindPropOrFieldVal(n, "gridPos");
                if (v is Vector2I gi && NetIsGridOnLawn(gi)) return gi;
                var w = NetGetNodeWorldPos(n);
                if (w.X > -1e6f) return NetWorldToGrid(w);
            }
            catch { }
            return new Vector2I(-1, -1);
        }

        
        public static Vector2 NetGetNodeWorldPos(Node2D n)
        {
            try { if (n != null && GodotObject.IsInstanceValid(n)) return n.GlobalPosition; } catch { }
            return new Vector2(-1e7f, -1e7f);
        }

        
        
        
        
        
        
        public static void NetPlaceEntity(Node2D n, float wx, float wy, int gx, int gy)
        {
            try
            {
                if (n == null || !GodotObject.IsInstanceValid(n)) return;
                if (gx < 1 || gy < 1 || gx > 40 || gy > 8) return;   
                if (wx > -1e5f && wx < 1e5f && wy > -1e5f && wy < 1e5f)
                    n.GlobalPosition = new Vector2(wx, wy);
            }
            catch { }
        }

        
        
        
        public static bool NetSpawnEntity(string packetId, Vector2I gridPos, bool charm)
        {
            try
            {
                if (string.IsNullOrEmpty(packetId)) return false;
                if (gridPos.X < 1) gridPos.X = 1;
                if (gridPos.Y < 1) gridPos.Y = 1;
                if (gridPos.Y > 8) gridPos.Y = 8;
                return SpawnCharacter(packetId, gridPos, charm);
            }
            catch { return false; }
        }

        
        public static void NetFreeEntity(Node2D n)
        {
            try { if (n != null && GodotObject.IsInstanceValid(n)) n.QueueFree(); } catch { }
        }

        
        
        public static void NetRefreshRoleCache()
        {
            try
            {
                var tree = Engine.GetMainLoop() as SceneTree;
                var root = tree != null ? tree.Root : null;
                if (root == null) return;
                _plantCache.Clear(); _zombieCache.Clear();
                CollectPlants(root, _plantCache);
                CollectZombies(root, _zombieCache);
            }
            catch { }
        }

        

        
        
        public static int NetGetPlantReady()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                var control = GetBattleControl(tdm);
                if (control == null) return -1;
                var wave = FindWaveFeatureInstance(control);
                if (wave == null) return -1;
                object v = FindFieldVal(wave, "readySetPlantOver");
                if (v is bool b) return b ? 1 : 0;
            }
            catch { }
            return -1;
        }

        
        
        
        
        public static bool NetIsSceneLoading()
        {
            try
            {
                var root = GetTreeRoot();
                return root != null && IsSceneLoadingFast(root);
            }
            catch { return false; }
        }

        
        
        
        
        public static bool ShouldBlockClientAward()
        {
            try
            {
                if (NetSession.State == NetState.Offline) return false;   
                if (!NetSession.InRoom) return false;
                return !NetSession.IsHost;                                
            }
            catch { return false; }
        }

        
        public static bool NetIsInBattleLevel()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                var control = GetBattleControl(tdm);
                if (control == null) return false;
                return FindWaveFeatureInstance(control) != null;
            }
            catch { return false; }
        }

        
        
        
        
        
        
        
        
        
        public static bool NetZeroLocalSpawns()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                object control = GetBattleControl(tdm);
                if (control == null) return false;
                object wave = FindWaveFeatureInstance(control);
                if (wave == null) return false;
                var cfg = FindPropOrFieldVal(wave, "config");
                if (cfg == null) return false;
                var waveArr = FindPropOrFieldVal(cfg, "wave");       
                if (!(waveArr is System.Collections.IEnumerable waveEnum)) return false;

                int changed = 0;
                foreach (var waveObj in waveEnum)
                {
                    if (waveObj == null) continue;
                    var spawnList = FindFieldVal(waveObj, "spawn");
                    if (spawnList == null) spawnList = FindPropOrFieldVal(waveObj, "spawn");
                    if (!(spawnList is System.Collections.IEnumerable spawnEnum)) continue;
                    foreach (var spawnObj in spawnEnum)
                    {
                        if (spawnObj == null) continue;
                        try
                        {
                            var st = spawnObj.GetType();
                            const System.Reflection.BindingFlags BF =
                                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

                            
                            var numF = st.GetField("num", BF) ?? st.GetField("Num", BF);
                            if (numF != null)
                            {
                                object raw = numF.GetValue(spawnObj);
                                int cv = raw is int iv ? iv : (raw is double dv ? (int)dv : -1);
                                if (cv == 0) continue;
                                if (!_netSpawnBackup.ContainsKey(spawnObj))
                                    _netSpawnBackup[spawnObj] = new NetSpawnNum { F = numF, Orig = cv };
                                if (numF.FieldType == typeof(double)) numF.SetValue(spawnObj, 0.0);
                                else numF.SetValue(spawnObj, 0);
                                changed++;
                                continue;
                            }

                            var numP = st.GetProperty("num", BF) ?? st.GetProperty("Num", BF);
                            if (numP != null && numP.CanWrite)
                            {
                                object raw = numP.GetValue(spawnObj);
                                int cv = raw is int iv2 ? iv2 : (raw is double dv2 ? (int)dv2 : -1);
                                if (cv == 0) continue;
                                if (!_netSpawnBackup.ContainsKey(spawnObj))
                                    _netSpawnBackup[spawnObj] = new NetSpawnNum { P = numP, Orig = cv };
                                if (numP.PropertyType == typeof(double)) numP.SetValue(spawnObj, 0.0);
                                else numP.SetValue(spawnObj, 0);
                                changed++;
                            }
                        }
                        catch { }
                    }
                }
                if (changed > 0)
                {
                    _netWaveZeroed = true;
                    Bootstrap.Log("联机镜像: 客机本关刷怪已清零（" + changed + " 处），僵尸全部由房主同步");
                }
                return changed > 0;
            }
            catch { return false; }
        }

        static bool _netWaveZeroed;

        
        sealed class NetSpawnNum
        {
            public System.Reflection.FieldInfo F;
            public System.Reflection.PropertyInfo P;
            public int Orig;
        }

        static readonly System.Collections.Generic.Dictionary<object, NetSpawnNum> _netSpawnBackup =
            new System.Collections.Generic.Dictionary<object, NetSpawnNum>();

        
        
        public static void NetWaveSpawnsRestore()
        {
            try
            {
                if (_netSpawnBackup.Count == 0) { _netWaveZeroed = false; return; }
                int n = 0;
                foreach (var kv in _netSpawnBackup)
                {
                    var b = kv.Value;
                    if (b == null) continue;
                    try
                    {
                        if (b.F != null)
                        {
                            if (b.F.FieldType == typeof(double)) b.F.SetValue(kv.Key, (double)b.Orig);
                            else b.F.SetValue(kv.Key, b.Orig);
                            n++;
                        }
                        else if (b.P != null && b.P.CanWrite)
                        {
                            if (b.P.PropertyType == typeof(double)) b.P.SetValue(kv.Key, (double)b.Orig);
                            else b.P.SetValue(kv.Key, b.Orig);
                            n++;
                        }
                    }
                    catch { }
                }
                _netSpawnBackup.Clear();
                _netWaveZeroed = false;
                if (n > 0) Bootstrap.Log("联机镜像: 已还原本地刷怪数量（" + n + " 处）");
            }
            catch { }
        }

        
        public static bool NetWaveZeroed { get { return _netWaveZeroed; } }

        static bool _netNoWaves;

        
        public static bool NetNoLocalWavesOn { get { return _netNoWaves; } }

        
        
        
        
        
        
        
        
        
        
        public static bool NetNoLocalWaves(bool on)
        {
            if (on == _netNoWaves) return true;      
            if (!on)
            {
                _netNoWaves = false;
                NetWaveSpawnsRestore();
                return true;
            }

            bool haveWave = false;
            try
            {
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    var control = GetBattleControl(tdm);
                    var wave = control != null ? FindWaveFeatureInstance(control) : null;
                    if (wave != null)
                    {
                        SetPropOrField(wave, "waveStart", false);
                        SetPropOrField(wave, "awaitSpawn", false);
                        haveWave = true;
                    }
                }
            }
            catch { }

            NetZeroLocalSpawns();                   

            if (haveWave)
            {
                _netNoWaves = true;
                Bootstrap.Log("联机镜像: 客机波次已停用（不刷怪、不推进），僵尸全由房主同步");
            }
            return haveWave;
        }

        
        
        public static bool NetGetNodeCharmed(Node2D n)
        {
            try
            {
                if (n == null) return false;
                string[] names = { "charm", "charmed", "isCharm", "isCharmed", "mindControl", "isMindControl" };
                for (int i = 0; i < names.Length; i++)
                {
                    object v = FindPropOrFieldVal(n, names[i]);
                    if (v is bool b) return b;
                }
            }
            catch { }
            return false;
        }

        
        
        
        
        public static bool NetSetWaveIndex(int waveIndex)
        {
            try
            {
                if (waveIndex < 0) return false;
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                var control = GetBattleControl(tdm);
                if (control == null) return false;
                var wave = FindWaveFeatureInstance(control);
                if (wave == null) return false;

                if (!NetSession.IsHost)
                {
                    int total = NetGetWaveTotal(wave);
                    if (total > 1 && waveIndex >= total)
                    {
                        if (!_netWaveClampLogged)
                        {
                            _netWaveClampLogged = true;
                            Bootstrap.Log("联机镜像: 客机波次夹到 " + (total - 1) + "（总 " + total + " 波），避免客机自行通关弹奖杯");
                        }
                        waveIndex = total - 1;
                    }
                }

                var cur = FindFieldVal(wave, "currentWave");
                if (cur != null && System.Convert.ToInt32(cur) == waveIndex) return true;
                SetPropOrField(wave, "currentWave", waveIndex);
                return true;
            }
            catch { return false; }
        }

        static bool _netWaveClampLogged;

        
        static int NetGetWaveTotal(object wave)
        {
            try
            {
                var cfg = FindPropOrFieldVal(wave, "config");
                if (cfg != null)
                {
                    var arr = FindPropOrFieldVal(cfg, "wave");
                    if (arr is System.Collections.ICollection col && col.Count > 0) return col.Count;
                }
                string[] names = { "totalWave", "maxWave", "waveCount", "totalWaves", "allWaveCount" };
                for (int i = 0; i < names.Length; i++)
                {
                    object v = FindPropOrFieldVal(wave, names[i]);
                    if (v is int n && n > 0) return n;
                }
            }
            catch { }
            return -1;
        }

static MethodInfo _netGetSun, _netSetSun;

        
        public static long NetGetSun()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                if (_netGetSun == null) _netGetSun = tdm.GetType().GetMethod("GetSun", Type.EmptyTypes);
                if (_netGetSun == null) return -1;
                return System.Convert.ToInt64(_netGetSun.Invoke(tdm, null));
            }
            catch { return -1; }
        }

        
        public static bool NetSetSun(long v)
        {
            try
            {
                if (v < 0) v = 0;
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                if (_netSetSun == null) _netSetSun = tdm.GetType().GetMethod("SetSun", new Type[] { typeof(long) });
                if (_netSetSun == null) return false;
                _netSetSun.Invoke(tdm, new object[] { v });
                return true;
            }
            catch { return false; }
        }

        
        public static bool NetInBattle()
        {
            try
            {
                var tdm = GetTdmInstance();
                return tdm != null && GetBattleControl(tdm) != null;
            }
            catch { return false; }
        }

        
        public static int NetGetWave()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return -1;
                var control = GetBattleControl(tdm);
                if (control == null) return -1;
                var wave = FindWaveFeatureInstance(control);
                if (wave == null) return -1;
                var v = FindFieldVal(wave, "currentWave");
                if (v == null) return -1;
                return System.Convert.ToInt32(v);
            }
            catch { return -1; }
        }

        
        public static int NetGetZombieCount()
        {
            try { return _zombieCache != null ? _zombieCache.Count : -1; }
            catch { return -1; }
        }

        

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

        
        
        static double NetToDouble(object v)
        {
            if (v is double d) return d;
            if (v is float f) return f;
            if (v is int i) return i;
            if (v is long l) return l;
            if (v is uint u) return u;
            if (v is short s) return s;
            if (v is byte b) return b;
            return -1;
        }
        
        public static string CleanLevelText(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try
            {
                var sb = new System.Text.StringBuilder(s.Length);
                int depth = 0;
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c == '[') { depth++; continue; }
                    if (c == ']') { if (depth > 0) depth--; continue; }
                    if (depth > 0) continue;
                    if (c == '\n' || c == '\r' || c == '|') { sb.Append(' '); continue; }
                    sb.Append(c);
                }
                string r = sb.ToString().Trim();
                while (r.Contains("  ")) r = r.Replace("  ", " ");
                if (r.Length > 40) r = r.Substring(0, 40);
                return r;
            }
            catch { return s; }
        }
        static Node GetTreeRoot()
        {
            try
            {
                var tree = Engine.GetMainLoop();
                if (tree is SceneTree st && st.Root != null) return st.Root;
            }
            catch { }
            return null;
        }
        
        public static void ListLevelsFromDir(string userDir, System.Collections.Generic.List<string[]> outp)
        {
            try
            {
                var da = Godot.DirAccess.Open(userDir);
                if (da == null)
                {
                    
                    
                    try { Godot.DirAccess.MakeDirRecursiveAbsolute(userDir); } catch { }
                    Bootstrap.Log("选关列表: " + userDir + " 不存在（已尝试创建；需要先在游戏内下载过，或由房主推送）");
                    return;
                }
                var files = da.GetFiles();
                for (int i = 0; i < files.Length; i++)
                {
                    string fn = files[i];
                    if (string.IsNullOrEmpty(fn)) continue;
                    if (!fn.EndsWith(".json", System.StringComparison.OrdinalIgnoreCase)) continue;
                    string key = fn.Substring(0, fn.Length - 5);
                    string full = userDir + "/" + fn;
                    string name = key, desc = "";
                    try
                    {
                        var fa = Godot.FileAccess.Open(full, Godot.FileAccess.ModeFlags.Read);
                        if (fa != null)
                        {
                            string txt = fa.GetAsText();
                            fa.Close();
                            var j = new Godot.Json();
                            if (j.Parse(txt, false) == Godot.Error.Ok && j.Data.VariantType == Variant.Type.Dictionary)
                            {
                                var d = j.Data.AsGodotDictionary();
                                if (d.ContainsKey("LevelName")) name = CleanLevelText(d["LevelName"].AsString());
                                if (d.ContainsKey("Description")) desc = CleanLevelText(d["Description"].AsString());
                            }
                        }
                    }
                    catch { }
                    if (string.IsNullOrEmpty(name)) name = key;
                    outp.Add(new string[] { key, name, desc });
                }
                Bootstrap.Log("选关列表: " + userDir + " → " + outp.Count + " 关");
            }
            catch (System.Exception ex) { Bootstrap.Log("选关目录异常 " + userDir + ": " + ex.Message); }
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

        

        static string _jackboxId;
        static bool _jackboxIdLogged;
        
        static string FindJackboxId()
        {
            if (_jackboxId != null) return _jackboxId;
            _jackboxId = "";
            try
            {
                var ids = GetPacketIds(false);
                foreach (var id in ids)
                {
                    if (id != null && id.IndexOf("Jackbox", System.StringComparison.OrdinalIgnoreCase) >= 0) { _jackboxId = id; return id; }
                }
            }
            catch { }
            if (_jackboxId.Length == 0 && !_jackboxIdLogged)
            {
                _jackboxIdLogged = true;
                Bootstrap.Log("小丑: 未找到 Jackbox 卡 id");
            }
            return _jackboxId;
        }

        static bool _bjBungiLogged, _bjJackLogged, _bjGrabLogged, _bjBombLogged;
        static bool _bungiAutoGrab;   
        static System.Collections.Generic.List<Vector2I> _bungiGridQueue = new();   
        static int _bungiDiagTimer;   
        static int _bjAutoTimer;
        static int _bjTimer;
        static System.Reflection.MethodInfo _setLogPos;   
        static System.Reflection.MethodInfo _getSprite;   
        static System.Reflection.FieldInfo _shadowField;  
        
        static void ApplyBungiJackboxCheats(Node root)
        {
            try
            {
                bool fastGrab = ModSettings.BungiFastGrab;
                bool noUmbrella = ModSettings.BungiIgnoreUmbrella;
                bool fastBomb = ModSettings.JackboxFastBomb;
                bool followMouse = ModSettings.ZombiesFollowMouse;
                if (!_bjFollowLogged) { _bjFollowLogged = true; Bootstrap.Log("吸附: 僵尸缓存=" + _zombieCache.Count + " followMouse=" + followMouse); }
                bool spawnJack = ModSettings.BungiSpawnJackbox;
                if (!(fastGrab || noUmbrella || fastBomb || followMouse || spawnJack)) return;
                if (++_bjTimer % 15 != 0) return;   
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                var zs = new System.Collections.Generic.List<Node2D>();
                var ps = new System.Collections.Generic.List<Node2D>();
                CollectZombies(start, zs);
                CollectPlants(start, ps);
                Vector2 mouse = default;
                if (followMouse && zs.Count > 0)
                {
                    try
                    {
                        mouse = zs[0].GetGlobalMousePosition();
                        
                        var vr = root.GetViewport().GetVisibleRect().Size;
                        if (vr.X > 0) mouse.X = Mathf.Clamp(mouse.X, 30f, vr.X - 30f);
                        if (vr.Y > 0) mouse.Y = Mathf.Clamp(mouse.Y, 30f, vr.Y - 30f);
                    }
                    catch { followMouse = false; }
                }
                for (int i = 0; i < zs.Count; i++)
                {
                    var n2 = zs[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    var tName = n2.GetType().Name;
                    bool isBungi = tName.IndexOf("Bungi", StringComparison.Ordinal) >= 0;
                    bool isJackbox = tName.IndexOf("Jackbox", StringComparison.Ordinal) >= 0;
                    
                    if (isBungi && !_bjBungiLogged) { _bjBungiLogged = true; Bootstrap.Log("飞贼小丑: 发现飞贼类型=" + tName + " 总僵尸=" + zs.Count); }
                    if (isJackbox && !_bjJackLogged) { _bjJackLogged = true; Bootstrap.Log("飞贼小丑: 发现小丑类型=" + tName + " 总僵尸=" + zs.Count); }
                    
                    if (followMouse && !(isJackbox && fastBomb))
                    {
                        
                        if (_setLogPos == null)
                            _setLogPos = n2.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                        var newPos = n2.GlobalPosition.Lerp(mouse, 0.35f);
                        if (_setLogPos != null) _setLogPos.Invoke(n2, new object[] { newPos });
                        n2.GlobalPosition = newPos;
                        
                        if (_getSprite == null)
                            _getSprite = n2.GetType().GetMethod("get_sprite", Type.EmptyTypes);
                        if (_getSprite != null)
                        {
                            var sp = _getSprite.Invoke(n2, null);
                            if (sp is Godot.Node2D sp2 && GodotObject.IsInstanceValid(sp2)) sp2.GlobalPosition = newPos;
                        }
                        
                        if (_shadowField == null)
                            _shadowField = n2.GetType().GetField("shadowSprite", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (_shadowField != null)
                        {
                            var sh = _shadowField.GetValue(n2);
                            if (sh is Godot.Node2D sh2 && GodotObject.IsInstanceValid(sh2)) sh2.GlobalPosition = newPos;
                        }
                    }
                    if (isBungi && (fastGrab || noUmbrella || spawnJack))
                    {
                        if (noUmbrella) SetPropOrField(n2, "canBlock", false);
                        if (fastGrab || spawnJack) TryBungiGrab(n2, spawnJack, ps);
                    }
                    if (isJackbox && fastBomb) TryJackboxBomb(n2, zs, ps);
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("飞贼小丑异常: " + ex.Message); }
        }

        
        
        static void ApplyBungiAutoGrab(Node root)
        {
            try
            {
                if (!_bungiAutoGrab) return;
                if (++_bjAutoTimer % 15 != 0) return;   
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                var zs = new System.Collections.Generic.List<Node2D>();
                CollectZombies(start, zs);
                bool any = false;
                for (int i = 0; i < zs.Count; i++)
                {
                    var z = zs[i];
                    if (z == null || !GodotObject.IsInstanceValid(z)) continue;
                    if (z.GetType().Name.IndexOf("Bungi", StringComparison.Ordinal) < 0) continue;
                    var hasPlant = FindFieldVal(z, "hasPlant");
                    if (hasPlant is bool hp && hp) continue;
                    
                    if (_bungiGridQueue.Count > 0)
                    {
                        var g = _bungiGridQueue[0];
                        _bungiGridQueue.RemoveAt(0);
                        SpreadBungiToGrid(z, g);
                    }
                    
                    if (ModSettings.BungiFastGrab)
                    {
                        SetPropOrField(z, "waitGrab", true);
                        SetPropOrField(z, "waitTimer", 3.0);
                    }
                    any = true;
                }
                if (!any && _bungiGridQueue.Count == 0) _bungiAutoGrab = false;
                
                if (_bungiAutoGrab && ++_bungiDiagTimer % 120 == 0)
                {
                    for (int i = 0; i < zs.Count; i++)
                    {
                        var z2 = zs[i];
                        if (z2 == null || !GodotObject.IsInstanceValid(z2)) continue;
                        if (z2.GetType().Name.IndexOf("Bungi", StringComparison.Ordinal) < 0) continue;
                        try
                        {
                            Bootstrap.Log("飞贼诊断: " + z2.Name + " grid=" + FindPropOrFieldVal(z2, "gridPos") +
                                " pos=" + z2.GlobalPosition + " z=" + FindPropOrFieldVal(z2, "z") +
                                " ground=" + FindPropOrFieldVal(z2, "isGround") + " wait=" + FindPropOrFieldVal(z2, "waitGrab") +
                                " has=" + FindPropOrFieldVal(z2, "hasPlant"));
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        
        
        static void SpreadBungiToGrid(Node2D z, Vector2I grid)
        {
            try
            {
                
                SetPropOrField(z, "gridPos", grid);
                if (_getMapCellPlantPos == null && _tdmType != null)
                    _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                if (_getMapCellPlantPos == null) return;
                var pos = (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { grid });
                if (_setLogPos == null)
                    _setLogPos = z.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                if (_setLogPos != null) _setLogPos.Invoke(z, new object[] { pos });
                z.GlobalPosition = pos;
            }
            catch { }
        }

        
        static void TryBungiGrab(Node2D bungi, bool spawnJack, System.Collections.Generic.List<Node2D> ps)
        {
            try
            {
                var hasPlant = FindFieldVal(bungi, "hasPlant");
                if (hasPlant is bool hp && hp) return;
                Node2D target = null;
                double best = double.MaxValue;
                for (int i = 0; i < ps.Count; i++)
                {
                    var p = ps[i];
                    if (p == null || !GodotObject.IsInstanceValid(p)) continue;
                    var tn = p.GetType().Name;
                    if (tn.IndexOf("Mower", StringComparison.OrdinalIgnoreCase) >= 0 || tn.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0) continue;   
                    double d = (p.GlobalPosition - bungi.GlobalPosition).LengthSquared();
                    if (d < best) { best = d; target = p; }
                }
                if (target == null) return;
                if (!_bjGrabLogged)
                {
                    _bjGrabLogged = true;
                    Bootstrap.Log("飞贼秒偷: 触发 " + bungi.GetType().Name + " 偷 " + target.GetType().Name + " 植物数=" + ps.Count);
                }
                
                
                
                SetPropOrField(bungi, "waitGrab", true);
                SetPropOrField(bungi, "waitTimer", 3.0);
                if (spawnJack) SpawnFastJackboxAt(bungi);
            }
            catch { }
        }

        
        static void SpawnFastJackboxAt(Node2D bungi)
        {
            try
            {
                string id = FindJackboxId();
                if (id.Length == 0) return;
                var grid = FindPropOrFieldVal(bungi, "gridPos");
                if (grid is Vector2I gp && gp.X >= 1)
                {
                    SpawnCharacter(id, gp);
                    Bootstrap.Log("飞贼小丑: 偷后在 " + gp + " 生成 " + id);
                }
            }
            catch { }
        }

        
        static void TryJackboxBomb(Node2D jack, System.Collections.Generic.List<Node2D> zs, System.Collections.Generic.List<Node2D> ps)
        {
            try
            {
                var over = FindFieldVal(jack, "over");
                if (over is bool ov && ov) return;
                string camp = ESP.GetCamp(jack);
                bool friendly = camp != "Zombie";   
                var targets = friendly ? zs : ps;
                Vector2 jp = jack.GlobalPosition;
                Node2D target = null;
                double best = double.MaxValue;
                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t == null || !GodotObject.IsInstanceValid(t) || t == (Node2D)jack) continue;
                    double d = (t.GlobalPosition - jp).LengthSquared();
                    if (d < best) { best = d; target = t; }
                }
                if (!_bjBombLogged)
                {
                    _bjBombLogged = true;
                    var ceM = jack.GetType().GetMethod("CreateEffect", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    Bootstrap.Log("小丑秒炸: 触发 " + jack.GetType().Name + " camp=" + (camp ?? "null") + " 目标=" + (target != null ? target.GetType().Name : "无") + " CreateEffect=" + (ceM != null) + " 植物数=" + ps.Count + " 僵尸数=" + zs.Count);
                }
                if (target != null)
                {
                    
                    jack.GlobalPosition = target.GlobalPosition + new Vector2(-20f, 0f);
                }
                try
                {
                    var ce = jack.GetType().GetMethod("CreateEffect", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (ce != null) ce.Invoke(jack, null);
                }
                catch { }
                try { jack.QueueFree(); } catch { }
            }
            catch { }
        }

        
        public static void BungiGrabAllField()
        {
            int n = 0;
            try
            {
                var root = _lastRoot;
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                var zs = new System.Collections.Generic.List<Node2D>();
                var ps = new System.Collections.Generic.List<Node2D>();
                CollectZombies(start, zs);
                CollectPlants(start, ps);
                foreach (var z in zs)
                {
                    if (z == null || !GodotObject.IsInstanceValid(z)) continue;
                    if (z.GetType().Name.IndexOf("Bungi", StringComparison.Ordinal) >= 0)
                    {
                        TryBungiGrab(z, ModSettings.BungiSpawnJackbox, ps);
                        n++;
                    }
                }
                Bootstrap.Log("飞贼偷取全场: 触发 " + n + " 个飞贼");
            }
            catch (System.Exception ex) { Bootstrap.Log("飞贼偷全场异常: " + ex.Message); }
        }

        
        public static int SpawnBungiAllField()
        {
            int done = 0;
            try
            {
                var ids = GetPacketIds(false);
                string bungiId = null;
                for (int i = 0; i < ids.Count; i++)
                    if (ids[i] != null && ids[i].IndexOf("Bungi", StringComparison.OrdinalIgnoreCase) >= 0) { bungiId = ids[i]; break; }
                if (bungiId == null) { Bootstrap.Log("全图生成飞贼: 未找到飞贼 id"); return 0; }
                
                int cols = 8, rows = 5;
                try
                {
                    var tdm = GetTdmInstance();
                    if (tdm != null)
                    {
                        var m = tdm.GetType().GetMethod("GetMapGridNum", Type.EmptyTypes);
                        if (m != null && m.Invoke(tdm, null) is Vector2I gv && gv.X > 0 && gv.X <= 40 && gv.Y > 0 && gv.Y <= 40)
                        { cols = gv.X; rows = gv.Y; }
                    }
                }
                catch { }
                for (int x = 1; x <= cols; x++)
                    for (int y = 1; y <= rows; y++)
                    {
                        var grid = new Vector2I(x, y);
                        if (SpawnCharacter(bungiId, grid)) done++;
                    }
                if (done > 0)
                {
                    _bungiGridQueue.Clear();
                    for (int gx = 1; gx <= cols; gx++)
                        for (int gy = 1; gy <= rows; gy++)
                            _bungiGridQueue.Add(new Vector2I(gx, gy));
                    _bungiAutoGrab = true;   
                }
                Bootstrap.Log("全图生成飞贼: " + bungiId + " x" + done + " (地图 " + cols + "x" + rows + ")");
            }
            catch (System.Exception ex) { Bootstrap.Log("全图生成飞贼异常: " + ex.Message); }
            return done;
        }

        
        static void ClearCraters(Node root)
        {
            try
            {
                var tree = root.GetTree();
                if (tree == null) return;
                foreach (var n in tree.GetNodesInGroup("Crater"))
                {
                    try { if (GodotObject.IsInstanceValid(n)) n.QueueFree(); } catch { }
                }
            }
            catch { }
        }

        
        static void ApplyNoCooldown(Node root)
        {
            int count = 0;
            var tree = root.GetTree();
            Node start = tree != null && tree.Root != null ? tree.Root : root;
            WalkSetCooldown(start, ref count);
            if (++_ncLogTimer >= 120)
            {
                _ncLogTimer = 0;
                Bootstrap.Log("无冷却扫描: 卡牌节点=" + count);
            }
        }

        static void WalkSetCooldown(Node node, ref int count)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (TrySetCooldown(child)) count++;
                WalkSetCooldown(child, ref count);
            }
        }

        
        public static void KillAllZombies(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                KillWalk(start);
                Bootstrap.Log("杀光僵尸: 已执行");
            }
            catch { }
        }

        static void KillWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Zombie")
                        n2.QueueFree();
                }
                KillWalk(child);
            }
        }

        static bool TrySetCooldown(object obj)
        {
            try
            {
                var t = obj.GetType();
                if (t == null) return false;
                
                if (t.Name.Contains("PacketShow"))
                {
                    var p = t.GetProperty("coldDownOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (p != null && p.PropertyType == typeof(bool) && (bool)p.GetValue(obj))
                    {
                        
                        var setter = p.GetSetMethod(true);
                        if (setter != null) setter.Invoke(obj, new object[] { false });
                    }
                    var tf = t.GetField("coldDownTimer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (tf != null && tf.FieldType == typeof(double) && (double)tf.GetValue(obj) > 0.0)
                        tf.SetValue(obj, 0.0);
                    return true;
                }
                
                var f = t.GetField("overridePacketCooldown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(double))
                {
                    f.SetValue(obj, 0.0);
                    var fs = t.GetField("overrideStartingCooldown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (fs != null && fs.FieldType == typeof(double)) fs.SetValue(obj, 0.0);
                }
            }
            catch { }
            return false;
        }

        
        static void ApplySun()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return;
                if (_getSun == null) _getSun = tdm.GetType().GetMethod("GetSun", Type.EmptyTypes);
                if (_setSun == null) _setSun = tdm.GetType().GetMethod("SetSun", new Type[] { typeof(long) });
                if (_getSun == null || _setSun == null) return;
                long cur = (long)_getSun.Invoke(tdm, null);
                if (cur < 9999) _setSun.Invoke(tdm, new object[] { 9999L });
            }
            catch (System.Exception ex) { Bootstrap.Log("无限阳光异常: " + ex.GetType().Name + ": " + ex.Message); }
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

        

        static void ApplyCombatMods(Node root)
        {
            try
            {
                
                if (!ModSettings.ZombieNoMove && _zombieLockPos.Count > 0)
                    _zombieLockPos.Clear();
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                _seenZombiesThisPass.Clear();
                CombatWalk(tree.Root);
                
                if (_zombieLockPos.Count > _seenZombiesThisPass.Count)
                {
                    foreach (var id in new System.Collections.Generic.List<ulong>(_zombieLockPos.Keys))
                        if (!_seenZombiesThisPass.Contains(id)) _zombieLockPos.Remove(id);
                }
            }
            catch { }
        }

        static readonly System.Collections.Generic.HashSet<ulong> _seenZombiesThisPass = new();

        static void CombatWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Zombie" || camp == "Plant")
                    {
                        bool zombie = camp == "Zombie";
                        float aspeed = zombie ? ModSettings.ZombieAttackSpeed : ModSettings.PlantAttackSpeed;
                        float hp = zombie ? ModSettings.ZombieHP : ModSettings.PlantHP;
                        bool inv = zombie ? ModSettings.ZombieInvincible : ModSettings.PlantInvincible;
                        
                        if (!zombie)
                        {
                            ApplyAttackSpeed(n2, aspeed);
                            if (ModSettings.ChomperFastSwallow) ApplyChomperFastSwallow(n2);   
                        }
                        
                        
                        if (hp != 1.0f || inv) ApplyHP(n2, hp, inv);
                        
                        if (zombie && ModSettings.ZombieNoMove)
                        {
                            _seenZombiesThisPass.Add(n2.GetInstanceId());
                            ApplyZombieNoMovePos(n2);
                        }
                        
                    }
                }
                CombatWalk(child);
            }
        }

        
        
        static System.Collections.Generic.Dictionary<ulong, Vector2> _zombieLockPos = new();
        static void ApplyZombieNoMovePos(Node2D z)
        {
            try
            {
                ulong id = z.GetInstanceId();
                if (!_zombieLockPos.TryGetValue(id, out Vector2 lockPos))
                {
                    _zombieLockPos[id] = z.GlobalPosition;
                    return;
                }
                if (z.GlobalPosition != lockPos)
                    z.GlobalPosition = lockPos;
                PauseSpriteAnim(z);   
            }
            catch { }
        }

        
        
        public static bool ShouldPlantNoAttack() { return ModSettings.PlantNoAttack; }
        
        
        
        public static bool ShouldZombieNoAttack(GodotObject comp)
        {
            bool on = ModSettings.ZombieNoAttack;
            try
            {
                if (comp == null) { if (++_zNoAtkTimer <= 30) Bootstrap.Log("僵尸攻击: comp=null 开关=" + on); return false; }
                var p = FindFieldVal(comp, "parent");
                if (p == null)
                {
                    if (++_zNoAtkTimer <= 30) Bootstrap.Log("僵尸攻击: 找不到parent comp=" + comp.GetType().Name + " 开关=" + on);
                    return false;
                }
                bool zombie = ESP.GetCamp((Node2D)p) == "Zombie";
                
                
                if (on && (++_zNoAtkTimer <= 30 || _zNoAtkTimer % 600 == 0))
                    Bootstrap.Log("僵尸攻击: 开关=" + on + " comp=" + comp.GetType().Name + " 父=" + p.GetType().Name + " zombie=" + zombie);
                return on && zombie;
            }
            catch (Exception ex) { if (++_zNoAtkTimer <= 30) Bootstrap.Log("僵尸攻击异常: " + ex.Message + " 开关=" + on); return false; }
        }
        static int _zNoAtkTimer;
        
        
        public static bool ShouldZombieNoMove(GodotObject comp)
        {
            bool on = ModSettings.ZombieNoMove || ModSettings.ZombiesFollowMouse;
            try
            {
                if (comp == null) { if (++_zNoMoveTimer <= 30) Bootstrap.Log("僵尸移动: comp=null 开关=" + on); return false; }
                var p = FindFieldVal(comp, "parent");
                if (p == null) p = comp; 
                if (p == null) { if (++_zNoMoveTimer <= 30) Bootstrap.Log("僵尸移动: 无可判断节点 开关=" + on); return false; }
                
                
                if (NetPvp.Active && NetPvp.IsTargetZombie(p)) return true;
                bool zombie = ESP.GetCamp((Node2D)p) == "Zombie";
                
                if (on && (++_zNoMoveTimer <= 30 || _zNoMoveTimer % 600 == 0))
                    Bootstrap.Log("僵尸移动: 开关=" + on + " comp=" + comp.GetType().Name + " parent=" + (p != null ? p.GetType().Name : "null") + " zombie=" + zombie);
                return on && zombie;
            }
            catch (Exception ex)
            {
                if (++_zNoMoveTimer <= 30) Bootstrap.Log("僵尸移动异常: " + ex.GetType().Name + ": " + ex.Message + " 开关=" + on);
                return false;
            }
        }
        static int _zNoMoveTimer;

        
        static readonly System.Collections.Generic.List<Node2D> _animLockList = new();
        static int _animLockScanTimer;
        static void ApplyNoAttackAnimLock(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                if (++_animLockScanTimer >= 60)
                {
                    _animLockScanTimer = 0;
                    _animLockList.Clear();
                    var tree = root.GetTree();
                    Node start = tree != null && tree.Root != null ? tree.Root : root;
                    WalkAnimLock(start);
                }
                for (int i = _animLockList.Count - 1; i >= 0; i--)
                {
                    var n = _animLockList[i];
                    if (n == null || !GodotObject.IsInstanceValid(n)) { _animLockList.RemoveAt(i); continue; }
                    PauseSpriteAnim(n);
                }
            }
            catch { }
        }

        static void WalkAnimLock(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try
                        {
                            string camp = ESP.GetCamp(n2);
                            if (camp == "Zombie" || camp == "Plant") _animLockList.Add(n2);
                        }
                        catch { }
                    }
                }
                catch { }
                WalkAnimLock(child);
            }
        }

        
        static void PauseSpriteAnim(Node2D node)
        {
            try
            {
                var spr = FindFieldVal(node, "sprite");
                if (spr == null) return;
                var so = spr as GodotObject;
                if (so == null || !GodotObject.IsInstanceValid(so)) return;
                var f = spr.GetType().GetField("pause", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(bool))
                {
                    if (!(bool)f.GetValue(spr)) f.SetValue(spr, true);
                }
            }
            catch { }
        }

        
        
        
        static System.Collections.Generic.HashSet<ulong> _fireConfigured = new();
        static int _fireCfgTimer;
        static bool _fireDiagNoZombie, _fireDiagFired, _fireDiagErr;
        static void ApplyPlantAutoFire(Node root)
        {
            if (!ModSettings.PlantAutoFire) return;
            try
            {
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                if (_fireCompType == null) _fireCompType = FindType("FireComponent");
                if (_fireCompType == null) return;
                
                bool hasZombie = false;
                var zombies = new System.Collections.Generic.List<Node2D>();
                CollectZombies(tree.Root, zombies);
                hasZombie = zombies.Count > 0;
                
                if (++_fireCfgTimer >= 1800) { _fireCfgTimer = 0; _fireConfigured.Clear(); }
                WalkPlantFire(tree.Root, hasZombie);
            }
            catch { }
        }

        static readonly System.Collections.Generic.Dictionary<Type, System.Reflection.PropertyInfo> _fireNumProps = new();
        static readonly System.Collections.Generic.Dictionary<Type, System.Reflection.FieldInfo> _fireNumFields = new();

        
        static void CollectPlants(Node node, System.Collections.Generic.List<Node2D> list)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try { if (ESP.GetCamp(n2) == "Plant") list.Add(n2); } catch { }
                    }
                    CollectPlants(child, list);
                }
            }
            catch { }
        }

        
        
        static void ApplyCannonMultiShot(Node root)
        {
            try
            {
                var list = new System.Collections.Generic.List<Node2D>();
                CollectPlants(root, list);
                int want = ModSettings.CannonMultiShot;
                foreach (var n2 in list)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    var t = n2.GetType();
                    if (!_fireNumProps.TryGetValue(t, out var pi))
                    {
                        pi = t.GetProperty("fireNum", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                        _fireNumProps[t] = pi;
                        if (pi == null)
                        {
                            var fi = t.GetField("fireNum", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            _fireNumFields[t] = fi;
                        }
                    }
                    if (pi != null)
                    {
                        var cur = pi.GetValue(n2);
                        if (cur is int ci && ci != want)
                        {
                            
                            var st = pi.GetSetMethod(true);
                            if (st != null) st.Invoke(n2, new object[] { want });
                            else pi.SetValue(n2, want);
                        }
                    }
                    else if (_fireNumFields.TryGetValue(t, out var fi) && fi != null)
                    {
                        var cur = fi.GetValue(n2);
                        if (cur is int ci && ci != want) fi.SetValue(n2, want);
                    }
                }
            }
            catch { }
        }

        static readonly System.Collections.Generic.Dictionary<Type, System.Collections.Generic.List<System.Reflection.PropertyInfo>> _rangeProps = new();

        
        static void ApplyPlantFullRange(Node root)
        {
            try
            {
                var list = new System.Collections.Generic.List<Node2D>();
                CollectPlants(root, list);
                foreach (var n2 in list)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    var t = n2.GetType();
                    if (!_rangeProps.TryGetValue(t, out var props))
                    {
                        props = new System.Collections.Generic.List<System.Reflection.PropertyInfo>();
                        foreach (var p in t.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                        {
                            if (p.GetMethod == null || p.SetMethod == null) continue;
                            if (!p.Name.Contains("Range") && !p.Name.Contains("range")) continue;
                            if (p.PropertyType == typeof(float) || p.PropertyType == typeof(double) || p.PropertyType == typeof(int))
                                props.Add(p);
                        }
                        _rangeProps[t] = props;
                    }
                    foreach (var p in props)
                    {
                        try
                        {
                            
                            var st = p.GetSetMethod(true);
                            if (st == null) continue;
                            if (p.PropertyType == typeof(float)) st.Invoke(n2, new object[] { 9999f });
                            else if (p.PropertyType == typeof(double)) st.Invoke(n2, new object[] { 9999.0 });
                            else if (p.PropertyType == typeof(int)) st.Invoke(n2, new object[] { 9999 });
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        
        public static int SpawnAllField(string type)
        {
            int done = 0;
            try
            {
                System.Collections.Generic.List<string> ids = null;
                if (type == "plant") ids = GetPacketIds(true);
                else if (type == "zombie") ids = GetPacketIds(false);
                else if (type == "grave")
                {
                    ids = new System.Collections.Generic.List<string>();
                    var all = GetPacketIds(true);
                    for (int i = 0; i < all.Count; i++)
                        if (all[i] != null && all[i].IndexOf("Grave", StringComparison.OrdinalIgnoreCase) >= 0) ids.Add(all[i]);
                    if (ids.Count == 0) { Bootstrap.Log("刷墓碑: 未找到墓碑 id，改用僵尸"); ids = GetPacketIds(false); }
                }
                else { ids = GetPacketIds(true); }   
                if (ids == null || ids.Count == 0) { Bootstrap.Log("刷全场" + type + ": 无可用 id"); return 0; }
                for (int x = 1; x <= 8; x++)
                {
                    for (int y = 1; y <= 5; y++)
                    {
                        string id = ids[_bulletRand.Next(ids.Count)];
                        var grid = new Vector2I(x, y);
                        bool ok = (type == "prop") ? SpawnPacketToScene(id, grid) : SpawnCharacter(id, grid);
                        if (ok) done++;
                    }
                }
                Bootstrap.Log("刷全场" + type + ": " + done + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("刷全场" + type + " 异常: " + ex.Message); }
            return done;
        }

        
        public static int SpawnAllFieldWith(string id, bool isZombie)
        {
            int done = 0;
            try
            {
                if (string.IsNullOrEmpty(id)) return 0;
                for (int x = 1; x <= 8; x++)
                {
                    for (int y = 1; y <= 5; y++)
                    {
                        var grid = new Vector2I(x, y);
                        bool ok = isZombie ? SpawnCharacter(id, grid) : SpawnPacketToScene(id, grid);
                        if (ok) done++;
                    }
                }
                Bootstrap.Log("刷全场自选: " + id + (isZombie ? " 僵尸" : "") + " x" + done);
            }
            catch (System.Exception ex) { Bootstrap.Log("刷全场自选异常: " + ex.Message); }
            return done;
        }

        static void CollectZombies(Node node, System.Collections.Generic.List<Node2D> list)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try
                        {
                            if (ESP.GetCamp(n2) == "Zombie") list.Add(n2);
                        }
                        catch { }
                    }
                    CollectZombies(child, list);
                }
            }
            catch { }
        }

        static void WalkPlantFire(Node node, bool hasZombie)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    try
                    {
                        if (ESP.GetCamp(n2) == "Plant") EnablePlantFullFire(n2, hasZombie);
                    }
                    catch { }
                }
                WalkPlantFire(child, hasZombie);
            }
        }

        
        static bool _fireDiagLogged;
        static void EnablePlantFullFire(Node2D plant, bool hasZombie)
        {
            try
            {
                var cm = FindFieldVal(plant, "componentManager");
                object comp = null;
                if (cm != null) comp = FindAttackComponent(cm, _fireCompType);
                if (comp == null) comp = FindFieldVal(plant, "fireComponent");
                if (comp == null)
                {
                    
                    if (!_fireDiagLogged)
                    {
                        _fireDiagLogged = true;
                        var sb = new System.Text.StringBuilder();
                        try
                        {
                            var dict = FindFieldVal(cm, "_runtimeByInstanceId");
                            if (dict is System.Collections.IDictionary idict)
                            {
                                foreach (System.Collections.DictionaryEntry e in idict)
                                    if (e.Value != null && sb.Length < 250) sb.Append(e.Value.GetType().Name).Append(" ");
                            }
                        }
                        catch { }
                        Bootstrap.Log("全图开火: 无FireComponent 植物=" + plant.GetType().Name + " cm=" + (cm != null) + " 组件=[" + sb + "]");
                    }
                    return;   
                }
                var ct = comp.GetType();
                
                var clf = ct.GetField("checkAllLine", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (clf != null && clf.FieldType == typeof(bool) && !(bool)clf.GetValue(comp)) clf.SetValue(comp, true);
                
                var chf = ct.GetField("checkHeight", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (chf != null && chf.FieldType == typeof(bool) && (bool)chf.GetValue(comp)) chf.SetValue(comp, false);
                
                var tf = ct.GetField("timer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tf != null && tf.FieldType == typeof(float))
                {
                    float v = (float)tf.GetValue(comp);
                    if (v > 0f) tf.SetValue(comp, 0f);
                }
                
                ulong id = plant.GetInstanceId();
                if (_fireConfigured.Add(id))
                {
                    var sl = ct.GetMethod("SetCheckLength", new Type[] { typeof(float) });
                    if (sl != null) sl.Invoke(comp, new object[] { 2000f });   
                    Bootstrap.Log("全图开火已配置: " + plant.GetType().Name);
                }
                
                if (hasZombie)
                {
                    try
                    {
                        var fen = ct.GetField("fireEventName", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        string fe = fen != null && fen.FieldType == typeof(string) ? (string)fen.GetValue(comp) : null;
                        if (string.IsNullOrEmpty(fe)) fe = "fire";
                        var curFire = ct.GetField("currentFireEvent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (curFire != null && curFire.FieldType == typeof(string) && (string)curFire.GetValue(comp) != fe)
                            curFire.SetValue(comp, fe);
                        var fire = ct.GetMethod("Fire", Type.EmptyTypes);
                        if (fire != null) fire.Invoke(comp, null);
                        if (!_fireDiagFired) { _fireDiagFired = true; Bootstrap.Log("全图开火: 强制Fire成功 " + plant.GetType().Name); }
                    }
                    catch (Exception ex)
                    {
                        if (!_fireDiagErr) { _fireDiagErr = true; Bootstrap.Log("全图开火: Fire异常 " + plant.GetType().Name + " " + ex.Message); }
                    }
                }
                else if (!_fireDiagNoZombie)
                {
                    _fireDiagNoZombie = true;
                    Bootstrap.Log("全图开火: 场上无僵尸(CollectZombies=0) 植物=" + plant.GetType().Name + " — 有僵尸在场才会强制开火");
                }
            }
            catch { }
        }

        
        
        
        static void ApplyConveyorFast(Node root)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                var gm = _tdmType.GetMethod("GetConveyorBeltFeature", Type.EmptyTypes);
                var feat = gm != null ? gm.Invoke(tdm, null) : null;
                if (feat == null) return;
                var cfg = FindFieldVal(feat, "config");
                if (cfg == null) return;
                var t = cfg.GetType();
                var f = t.GetField("interval", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f == null) return;
                
                if (!ReferenceEquals(_convCfgRef, cfg)) { _convCfgRef = cfg; _convOrigSet = false; }
                if (ModSettings.ConveyorFast)
                {
                    if (!_convOrigSet) { _convOrigVal = f.GetValue(cfg); _convOrigSet = true; }
                    if (f.FieldType == typeof(double))
                    {
                        double cur = (double)f.GetValue(cfg);
                        if (cur > 0.3) f.SetValue(cfg, 0.3);   
                    }
                    else if (f.FieldType == typeof(float))
                    {
                        float cur = (float)f.GetValue(cfg);
                        if (cur > 0.3f) f.SetValue(cfg, 0.3f);
                    }
                    if (!_conveyorLogged) { _conveyorLogged = true; Bootstrap.Log("传送带加速: interval=" + f.GetValue(cfg)); }
                }
                else if (_convOrigSet)
                {
                    f.SetValue(cfg, _convOrigVal);   
                    _convOrigSet = false;
                    Bootstrap.Log("传送带加速已关闭，恢复 interval=" + _convOrigVal);
                }
            }
            catch { }
        }

        
        
        
        
        
        
        
        static void AutoRandomizeSeedBank(Node root)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object sb = null;
                try
                {
                    var gm = _tdmType.GetMethod("GetSeedBankFeature", Type.EmptyTypes);
                    var feat = gm != null ? gm.Invoke(tdm, null) : null;
                    if (feat != null) sb = FindFieldVal(feat, "seedBank");
                    if (sb == null)
                    {
                        var gm2 = _tdmType.GetMethod("GetSeedBank", Type.EmptyTypes);
                        sb = gm2 != null ? gm2.Invoke(tdm, null) : null;
                    }
                }
                catch { }
                if (sb == null) { _sbDone = false; return; }
                var listObj = FindFieldVal(sb, "packetList");
                if (!(listObj is System.Collections.IEnumerable en)) { _sbDone = false; return; }
                int count = 0;
                foreach (var _ in en) count++;
                if (count == 0) { _sbDone = false; _lastSbCount = 0; return; }
                if (count > _lastSbCount) { _lastSbCount = count; _sbDone = false; }   
                
                var target = TrickPoolIds();
                bool useTrick = target.Count > 0;
                if (!useTrick)
                {
                    
                    if (_sbDone)
                    {
                        int gap = ModSettings.SeedBankEveryFrame ? 1 : 10;
                        if (++_sbRetryTimer < gap) return;
                        _sbDone = false;
                        _sbRetryTimer = 0;
                    }
                    target = ModSettings.SeedBankRandomZombie ? GetPacketIds(false) : GetPacketIds(true);
                    if (target.Count == 0) { Bootstrap.Log("卡槽随机: 无卡池（" + (ModSettings.SeedBankRandomZombie ? "僵尸" : "植物") + "）"); return; }
                }
                var rnd = new Random();
                int changed = 0;
                int failed = 0;
                foreach (var packetShow in en)
                {
                    if (packetShow == null || !GodotObject.IsInstanceValid((GodotObject)packetShow)) { failed++; continue; }
                    
                    try
                    {
                        var sel = FindPropOrFieldVal(packetShow, "select");
                        if (sel is bool sl && sl) continue;
                    }
                    catch { }
                    
                    if (useTrick)
                    {
                        var ck = FindPropOrFieldVal(packetShow, "config");
                        var curKey = ck != null ? FindPropOrFieldVal(ck, "saveKey") as string : null;
                        if (curKey != null && target.Contains(curKey)) continue;
                    }
                    
                    string id = (ModSettings.TrickFixedOnly && useTrick) ? target[0] : target[rnd.Next(target.Count)];
                    var cfg = GetConfig(id);
                    if (cfg == null) { failed++; continue; }
                    object dup = null;
                    try
                    {
                        var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                        if (dm != null) dup = dm.Invoke(cfg, new object[] { true });
                    }
                    catch { }
                    if (dup == null) dup = cfg;
                    var init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType(), typeof(bool) });
                    if (init == null) init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType() });
                    if (init == null) { failed++; continue; }
                    init.Invoke(packetShow, FillArgs(init, new object[] { dup, false }));
                    
                    var rp = FindMethodByPrefix(packetShow.GetType(), "RefreshPreview", Type.EmptyTypes);
                    if (rp != null) { try { rp.Invoke(packetShow, null); } catch { } }
                    var ub = FindMethodByPrefix(packetShow.GetType(), "UpdateBackgroundTexture", Type.EmptyTypes);
                    if (ub != null) { try { ub.Invoke(packetShow, null); } catch { } }
                    
                    var cfg2 = FindPropOrFieldVal(packetShow, "config");
                    var key = cfg2 != null ? FindPropOrFieldVal(cfg2, "saveKey") as string : null;
                    if (key == id) changed++;
                    else { failed++; Bootstrap.Log("卡槽随机: 卡未生效 期望=" + id + " 实际=" + key); }
                }
                if (changed == 0 && !useTrick) { _sbDone = false; _lastSbCount = 0; Bootstrap.Log("卡槽随机: 全部失败，稍后重试 (失败 " + failed + ")"); }
                else { _sbDone = true; _sbRetryTimer = 0; if (changed > 0) Bootstrap.Log("卡槽随机: 成功 " + changed + " 失败 " + failed + (useTrick ? " 张(目标池)" : " 张")); }
            }
            catch (System.Exception ex) { Bootstrap.Log("卡槽随机异常: " + ex.Message); }
        }

        
        
        
        

        static int _trickTimer;
        static int _trickCvTimer;
        static readonly System.Collections.Generic.Dictionary<string, object> _trickFeatRef = new();
        static readonly System.Collections.Generic.Dictionary<string, string> _trickApplied = new();

        
        static System.Collections.Generic.List<string> TrickPoolIds()
        {
            var r = new System.Collections.Generic.List<string>();
            string raw = ModSettings.TrickPool ?? "";
            foreach (var part in raw.Split(new[] { ',', ' ', ';', '|', '\r', '\n', '\t', '，', '、' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                string s = part.Trim();
                if (s.Length > 0 && !r.Contains(s)) r.Add(s);
            }
            return r;
        }

        
        static bool TrickBoxOn => ModSettings.TrickEnabled || ModSettings.TrickBox;
        static bool TrickRainOn => ModSettings.TrickEnabled || ModSettings.TrickRain;
        static bool TrickConveyorOn => ModSettings.TrickEnabled || ModSettings.TrickConveyor;
        static bool TrickAnyOn => ModSettings.TrickEnabled || ModSettings.TrickBox || ModSettings.TrickRain || ModSettings.TrickConveyor;

        
        static readonly System.Collections.Generic.Dictionary<string, object> _trickPoolFeat = new();
        static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<object>> _trickPoolBackup = new();
        static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, object>>> _trickLookupBackup = new();

        
        static void RestoreTrickPool(string featKey)
        {
            try
            {
                if (!_trickPoolFeat.TryGetValue(featKey, out var feat) || feat == null) return;
                bool slot = featKey == "SlotMachine";
                var fld = feat.GetType().GetField(slot ? "_slotItems" : "_packetList", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (fld != null && fld.GetValue(feat) is System.Collections.IList il)
                {
                    il.Clear();
                    if (_trickPoolBackup.TryGetValue(featKey, out var items))
                        foreach (var it in items) { try { il.Add(it); } catch { } }
                }
                if (slot)
                {
                    var lk = FindFieldVal(feat, "_slotItemLookup");
                    if (lk != null)
                    {
                        var cl = lk.GetType().GetMethod("Clear");
                        if (cl != null) { try { cl.Invoke(lk, null); } catch { } }
                        var ad = lk.GetType().GetMethod("Add");
                        if (ad != null && _trickLookupBackup.TryGetValue(featKey, out var kvs))
                            foreach (var kv in kvs) { try { ad.Invoke(lk, new object[] { kv.Key, kv.Value }); } catch { } }
                    }
                }
                Bootstrap.Log("篡改: 已还原 " + featKey + " 原始池");
            }
            catch { }
            _trickPoolFeat.Remove(featKey);
            _trickPoolBackup.Remove(featKey);
            _trickLookupBackup.Remove(featKey);
        }

        
        static void ApplyTrickFeatures(Node root)
        {
            try
            {
                bool on = TrickAnyOn;
                if (!on)
                {
                    
                    RestoreTrickPool("SlotMachine");
                    RestoreTrickPool("RainMode");
                    _trickFeatRef.Clear(); _trickApplied.Clear(); return;
                }
                var ids = TrickPoolIds();
                if (ids.Count == 0)
                {
                    RestoreTrickPool("SlotMachine");
                    RestoreTrickPool("RainMode");
                    _trickFeatRef.Clear(); _trickApplied.Clear(); return;   
                }
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = GetBattleControl(tdm);
                if (control == null) return;   
                string sig = string.Join(",", ids) + (ModSettings.TrickFixedOnly ? "|F" : "|R");
                if (TrickBoxOn) TrickLockPool(control, "SlotMachine", ids, sig, true);
                if (TrickRainOn) TrickLockPool(control, "RainMode", ids, sig, false);
            }
            catch { }
        }

        
        static object GetBattleControl(object tdm)
        {
            try
            {
                var cf = _tdmType.GetField("currentControl", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                      ?? _tdmType.GetField("currentControl", BindingFlags.Public | BindingFlags.Static);
                return cf != null ? cf.GetValue(tdm) : null;
            }
            catch { return null; }
        }

        
        static object GetControlFeature(object control, string key)
        {
            try
            {
                if (control == null) return null;
                var d = FindFieldVal(control, "featureDictionary");
                if (d is System.Collections.IDictionary idic)
                {
                    foreach (System.Collections.DictionaryEntry e in idic)
                    {
                        string k = e.Key != null ? e.Key.ToString() : "";
                        if (k.Equals(key, StringComparison.OrdinalIgnoreCase)) return e.Value;
                    }
                }
            }
            catch { }
            return null;
        }

        
        static void TrickLockPool(object control, string featKey, System.Collections.Generic.List<string> ids, string sig, bool slotMachine)
        {
            try
            {
                object feat = GetControlFeature(control, featKey);
                if (feat == null) return;   
                if (_trickFeatRef.TryGetValue(featKey, out var lf) && ReferenceEquals(lf, feat)
                    && _trickApplied.TryGetValue(featKey, out var ls) && ls == sig) return;
                string poolField = slotMachine ? "_slotItems" : "_packetList";
                var fld = feat.GetType().GetField(poolField, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (fld == null) { Bootstrap.Log("篡改: " + featKey + " 找不到池字段 " + poolField); return; }
                object list = fld.GetValue(feat);
                if (!(list is System.Collections.IList il)) { Bootstrap.Log("篡改: " + featKey + " 池不是 IList"); return; }
                var add = list.GetType().GetMethod("Add");
                Type elemType = add != null && add.GetParameters().Length == 1 ? add.GetParameters()[0].ParameterType : null;
                if (elemType == null) { Bootstrap.Log("篡改: " + featKey + " 取不到元素类型"); return; }
                
                if (!_trickPoolFeat.TryGetValue(featKey, out var pf) || !ReferenceEquals(pf, feat))
                {
                    _trickPoolFeat[featKey] = feat;
                    var orig = new System.Collections.Generic.List<object>();
                    foreach (var o in il) orig.Add(o);
                    _trickPoolBackup[featKey] = orig;
                    var lkb = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, object>>();
                    if (slotMachine)
                    {
                        var lk0 = FindFieldVal(feat, "_slotItemLookup");
                        if (lk0 is System.Collections.IDictionary d0)
                            foreach (System.Collections.DictionaryEntry e0 in d0)
                                lkb.Add(new System.Collections.Generic.KeyValuePair<string, object>(e0.Key != null ? e0.Key.ToString() : "", e0.Value));
                    }
                    _trickLookupBackup[featKey] = lkb;
                    Bootstrap.Log("篡改: 已快照 " + featKey + " 原始池 " + orig.Count + " 项");
                }
                il.Clear();
                var lookup = slotMachine ? FindFieldVal(feat, "_slotItemLookup") : null;
                if (lookup != null)
                {
                    var lkClear = lookup.GetType().GetMethod("Clear");
                    if (lkClear != null) { try { lkClear.Invoke(lookup, null); } catch { } }
                }
                int n = 0;
                foreach (var id in ids)
                {
                    object item = slotMachine ? MakeSlotItem(elemType, id) : MakeRainPacket(elemType, id);
                    if (item == null) continue;
                    try { il.Add(item); n++; } catch { }
                    if (lookup != null)
                    {
                        var lkAdd = lookup.GetType().GetMethod("Add");
                        if (lkAdd != null) { try { lkAdd.Invoke(lookup, new object[] { id, item }); } catch { } }
                    }
                }
                if (n > 0)
                {
                    _trickFeatRef[featKey] = feat;
                    _trickApplied[featKey] = sig;
                    Bootstrap.Log("篡改: " + featKey + " 已锁定 " + n + " 张目标卡（池=" + string.Join(",", ids) + "）");
                }
                else
                {
                    
                    RestoreTrickPool(featKey);
                    Bootstrap.Log("篡改: " + featKey + " 重建失败（0 张），已回滚原池");
                }
            }
            catch { }
        }

        
        static object MakeSlotItem(Type elemType, string id)
        {
            try
            {
                object item = Activator.CreateInstance(elemType, true);
                SetPropOrField(item, "Key", id);
                if (!((FindPropOrFieldVal(item, "Key") as string) == id)) { Bootstrap.Log("篡改: SlotItem.Key 写入失败 " + id); return null; }
                SetPropOrField(item, "DisplayKey", id);
                var tf = elemType.GetField("Type", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tf != null) tf.SetValue(item, Enum.ToObject(tf.FieldType, 0));
                var af = elemType.GetField("Amount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (af != null) af.SetValue(item, 1);
                var wf = elemType.GetField("Weight", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (wf != null) wf.SetValue(item, 1);
                return item;
            }
            catch { return null; }
        }

        
        static object MakeRainPacket(Type elemType, string id)
        {
            try
            {
                object obj = Activator.CreateInstance(elemType, true);
                SetPropOrField(obj, "name", id);
                SetPropOrField(obj, "weight", 1);
                SetPropOrField(obj, "maxNum", -1);
                SetPropOrField(obj, "minNum", -1);
                SetPropOrField(obj, "maxMagnification", 1.0);
                SetPropOrField(obj, "minMagnification", 1.0);
                return obj;
            }
            catch { return null; }
        }

        
        static void AutoTrickConveyorSlots(Node root)
        {
            try
            {
                if (!TrickConveyorOn) return;
                var ids = TrickPoolIds();
                if (ids.Count == 0) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = GetBattleControl(tdm);
                if (control == null) return;
                object feat = GetControlFeature(control, "ConveyorBelt");
                if (feat == null) return;
                var mgr = FindFieldVal(feat, "conveyorBeltManager");
                if (mgr == null) return;
                var gp = FindMethodByPrefix(mgr.GetType(), "GetPacketChildren", new Type[] { typeof(bool) });
                if (gp == null) return;
                bool mobile = false;
                try { var mb = FindPropOrFieldVal(mgr, "isMobileUI"); if (mb is bool m) mobile = m; } catch { }
                object children = gp.Invoke(mgr, new object[] { mobile });
                if (!(children is System.Collections.IEnumerable enu)) return;
                var rnd = new Random();
                foreach (var child in enu)
                {
                    try
                    {
                        if (child == null || !GodotObject.IsInstanceValid(child as GodotObject)) continue;
                        
                        try { var sel = FindPropOrFieldVal(child, "select"); if (sel is bool sl && sl) continue; } catch { }
                        var ck = FindPropOrFieldVal(child, "config");
                        var cur = ck != null ? FindPropOrFieldVal(ck, "saveKey") as string : null;
                        if (cur != null && ids.Contains(cur)) continue;
                        string id = ModSettings.TrickFixedOnly ? ids[0] : ids[rnd.Next(ids.Count)];
                        ReplacePacketShowContent(child, id);
                    }
                    catch { }
                }
            }
            catch { }
        }

        
        static void ReplacePacketShowContent(object packetShow, string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) return;
                object dup = null;
                try
                {
                    var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                    if (dm != null) dup = dm.Invoke(cfg, new object[] { true });
                }
                catch { }
                if (dup == null) dup = cfg;
                var init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType(), typeof(bool) });
                if (init == null) init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType() });
                if (init == null) return;
                init.Invoke(packetShow, FillArgs(init, new object[] { dup, false }));
                var rp = FindMethodByPrefix(packetShow.GetType(), "RefreshPreview", Type.EmptyTypes);
                if (rp != null) { try { rp.Invoke(packetShow, null); } catch { } }
                var ub = FindMethodByPrefix(packetShow.GetType(), "UpdateBackgroundTexture", Type.EmptyTypes);
                if (ub != null) { try { ub.Invoke(packetShow, null); } catch { } }
            }
            catch { }
        }


        
        
        
        public static bool OnPresentBoxExplode(object box)
        {
            try
            {
                if (!TrickBoxOn) return false;
                var ids = TrickPoolIds();
                if (ids.Count == 0) return false;
                string id = ModSettings.TrickFixedOnly ? ids[0] : ids[new Random().Next(ids.Count)];
                var cfg = GetConfig(id);
                if (cfg == null) return false;
                var cell = FindPropOrFieldVal(box, "cell");
                var gp = FindPropOrFieldVal(box, "gridPos");
                if (cell == null || !(gp is Vector2I g)) return false;
                
                try
                {
                    System.Reflection.MethodInfo rm = null;
                    foreach (var m in cell.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                        if (m.Name == "RemoveCharacter" && m.GetParameters().Length == 1) { rm = m; break; }
                    if (rm != null) rm.Invoke(cell, new object[] { box });
                }
                catch { }
                bool isZombie = !id.StartsWith("Plant", StringComparison.OrdinalIgnoreCase);
                if (isZombie)
                {
                    SpawnCharacter(id, g, false);
                }
                else
                {
                    object dup = cfg;
                    try
                    {
                        var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                        if (dm != null) { var d = dm.Invoke(cfg, new object[] { true }); if (d != null) dup = d; }
                    }
                    catch { }
                    var p1 = FindMethodByPrefix(dup.GetType(), "Plant", new Type[] { typeof(Vector2I), typeof(bool), typeof(bool) });
                    if (p1 != null) p1.Invoke(dup, FillArgs(p1, new object[] { g, true, true }));
                    else { var p0 = FindMethodByPrefix(dup.GetType(), "Plant", new Type[] { typeof(Vector2I) }); if (p0 != null) p0.Invoke(dup, new object[] { g }); }
                }
                
                try { if (box is Godot.Node n0) n0.QueueFree(); } catch { }
                Bootstrap.Log("篡改: 礼盒开出 " + id + " @" + g);
                return true;
            }
            catch { return false; }
        }

        
        
        public static bool OnRandomPacketPlantExplode(object plant)
        {
            try
            {
                if (!TrickBoxOn) return false;
                var ids = TrickPoolIds();
                if (ids.Count == 0) return false;
                string id = ModSettings.TrickFixedOnly ? ids[0] : ids[new Random().Next(ids.Count)];
                var cfg = GetConfig(id);
                if (cfg == null) { Bootstrap.Log("篡改: 抽卡植物目标卡无效 " + id + "，走原逻辑"); return false; }
                string tn = plant != null ? plant.GetType().Name : "";
                
                bool toSlot = tn.IndexOf("LuckyBlover", StringComparison.OrdinalIgnoreCase) >= 0;
                if (toSlot)
                {
                    var tdm = GetTdmInstance();
                    if (tdm == null) { Bootstrap.Log("篡改: 抽卡植物无 TDM 实例，走原逻辑"); return false; }
                    System.Reflection.MethodInfo ap = null;
                    foreach (var m in tdm.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                        if (m.Name == "AddPacket" && m.GetParameters().Length == 2) { ap = m; break; }
                    if (ap == null) { Bootstrap.Log("篡改: 抽卡植物找不到 AddPacket，走原逻辑"); return false; }
                    try { ap.Invoke(tdm, FillArgs(ap, new object[] { id, null })); }
                    catch (System.Exception ex) { Bootstrap.Log("篡改: 抽卡植物给卡异常 " + id + " → " + ex.Message); return false; }
                }
                else
                {
                    
                    System.Reflection.MethodInfo sp = null;
                    foreach (var m in plant.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                        if (m.Name == "SpawnPacket" && m.GetParameters().Length == 7) { sp = m; break; }
                    if (sp == null) { Bootstrap.Log("篡改: 抽卡植物找不到 SpawnPacket，走原逻辑"); return false; }
                    try { sp.Invoke(plant, FillArgs(sp, new object[] { cfg, GetLogicalPos(plant), 15.0, false, false, true })); }
                    catch (System.Exception ex) { Bootstrap.Log("篡改: 抽卡植物掉卡异常 " + id + " → " + ex.Message); return false; }
                }
                try { if (plant is Godot.Node pn) pn.QueueFree(); } catch { }
                Bootstrap.Log("篡改: 抽卡植物给出 " + id + (toSlot ? "（已入卡槽）" : "（掉落卡牌）"));
                return true;
            }
            catch { return false; }
        }

        
        static Godot.Vector2 GetLogicalPos(object n)
        {
            try
            {
                var m = n.GetType().GetMethod("GetLogicalGlobalPosition", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (m != null && m.Invoke(n, null) is Godot.Vector2 v) return v;
            }
            catch { }
            try { if (n is Godot.Node2D n2) return n2.GlobalPosition; } catch { }
            return Godot.Vector2.Zero;
        }

        
        static void RandomEnvDiag(Node root)
        {
            try
            {
                int vaseCount = 0, sbCount = 0;
                var tree = root != null ? root.GetTree() : null;
                if (tree != null)
                {
                    var g = tree.GetNodesInGroup("Vase");
                    vaseCount = g.Count;
                }
                try
                {
                    var tdm = GetTdmInstance();
                    if (tdm != null && _tdmType != null)
                    {
                        object sb = null;
                        var gm = _tdmType.GetMethod("GetSeedBankFeature", Type.EmptyTypes);
                        var feat = gm != null ? gm.Invoke(tdm, null) : null;
                        if (feat != null) sb = FindFieldVal(feat, "seedBank");
                        if (sb == null) { var gm2 = _tdmType.GetMethod("GetSeedBank", Type.EmptyTypes); sb = gm2 != null ? gm2.Invoke(tdm, null) : null; }
                        if (sb != null && FindFieldVal(sb, "packetList") is System.Collections.IEnumerable en)
                            foreach (var _ in en) sbCount++;
                    }
                }
                catch { }
                Bootstrap.Log("随机环境诊断: Vase罐子=" + vaseCount + " 卡槽卡=" + sbCount);
            }
            catch { }
        }

        
        
        static void AutoRandomizeVases(Node root)
        {
            try
            {
                var tree = root != null ? root.GetTree() : null;
                if (tree == null) return;
                Godot.Collections.Array<Node> vases = tree.GetNodesInGroup("Vase");
                int count = vases.Count;
                if (count == 0) { _vaseDone = false; _lastVaseCount = 0; return; }
                if (count > _lastVaseCount) { _lastVaseCount = count; _vaseDone = false; }   
                if (_vaseDone) return;
                RandomizeVases(root, true, vases);
                _vaseDone = true;
                Bootstrap.Log("罐子自动随机: 完成 " + count + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("罐子自动随机异常: " + ex.Message); }
        }

        static System.Collections.Generic.List<string> _vasePool;
        static Random _rndVase = new Random();

        
        static void EnsureVasePool()
        {
            if (_vasePool != null && _vasePool.Count > 0) return;
            _vasePool = new System.Collections.Generic.List<string>();
            foreach (var id in GetPacketIds(true)) if (id != null && !id.Contains("Vase")) _vasePool.Add(id);
            foreach (var id in GetPacketIds(false)) if (id != null && !id.Contains("Vase")) _vasePool.Add(id);
        }

        
        static void RandomizeOneVase(Node vaseNode)
        {
            if (vaseNode == null || !GodotObject.IsInstanceValid(vaseNode)) return;
            EnsureVasePool();
            if (_vasePool.Count == 0) return;
            var id = _vasePool[_rndVase.Next(_vasePool.Count)];
            var cfg = GetConfig(id);
            if (cfg == null) return;
            object dup = null;
            try
            {
                var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                if (dm != null) dup = dm.Invoke(cfg, new object[] { true });
            }
            catch { }
            if (dup == null) dup = cfg;
            SetPropOrField(vaseNode, "packetConfig", dup);
            SetPropOrField(vaseNode, "packetName", id);
        }

        
        
        public static void OnVaseAboutToBreak(object comp)
        {
            try
            {
                if (!ModSettings.VaseRandom) return;
                if (comp == null) return;
                var vase = FindFieldVal(comp, "parent");   
                if (vase == null) return;
                RandomizeOneVase(vase as Node);
            }
            catch { }
        }

        static System.Collections.Generic.List<string> _packetPool;
        static Random _rndPacket = new Random();

        
        static void EnsurePacketPool()
        {
            if (_packetPool != null && _packetPool.Count > 0) return;
            _packetPool = new System.Collections.Generic.List<string>();
            foreach (var id in GetPacketIds(true)) if (id != null) _packetPool.Add(id);
        }

        
        static void RandomizeOnePacket(object packetShow)
        {
            try
            {
                if (packetShow == null || !GodotObject.IsInstanceValid((GodotObject)packetShow)) return;
                EnsurePacketPool();
                if (_packetPool.Count == 0) return;
                var id = _packetPool[_rndPacket.Next(_packetPool.Count)];
                var cfg = GetConfig(id);
                if (cfg == null) return;
                object dup = null;
                try
                {
                    var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                    if (dm != null) dup = dm.Invoke(cfg, new object[] { true });
                }
                catch { }
                if (dup == null) dup = cfg;
                var init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType(), typeof(bool) });
                if (init == null) init = FindMethodByPrefix(packetShow.GetType(), "Init", new Type[] { dup.GetType() });
                if (init == null) return;
                init.Invoke(packetShow, FillArgs(init, new object[] { dup, false }));
            }
            catch { }
        }

        
        
        public static void OnPacketAboutToPlant(object packetShow)
        {
            try
            {
                
                if (ModSettings.BloverClearAll && packetShow != null && GodotObject.IsInstanceValid((GodotObject)packetShow))
                {
                    try
                    {
                        
                        
                        string pn = null;
                        var cfg = FindPropOrFieldVal(packetShow, "config");
                        if (cfg != null)
                        {
                            pn = FindPropOrFieldVal(cfg, "saveKey") as string;
                            if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(cfg, "packetName") as string;
                            if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(cfg, "id") as string;
                        }
                        if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(packetShow, "originalSaveKey") as string;
                        if (string.IsNullOrEmpty(pn)) pn = FindPropOrFieldVal(packetShow, "saveKey") as string;
                        if (!string.IsNullOrEmpty(pn) && pn.IndexOf("Blover", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            var tree = (packetShow as Godot.Node)?.GetTree();
                            if (tree != null && tree.Root != null)
                            {
                                RemoveAllZombies(tree.Root);
                                Bootstrap.Log("三叶草吹飞: 已吹飞所有僵尸");
                            }
                        }
                    }
                    catch { }
                }
                if (!ModSettings.SeedBankRandom) return;
                if (packetShow == null) return;
                
                
                
            }
            catch { }
        }

        
        
        
        
        
        public static void RandomizeVases(Node root, bool forceShow = false, Godot.Collections.Array<Node> vases = null)
        {
            try
            {
                if (vases == null)
                {
                    var tree = root != null ? root.GetTree() : null;
                    if (tree == null) return;
                    vases = tree.GetNodesInGroup("Vase");
                }
                if (vases.Count == 0) { Bootstrap.Log("罐子随机: 未找到罐子（Vase 组为空）"); return; }
                EnsureVasePool();
                if (_vasePool.Count == 0) { Bootstrap.Log("罐子随机: 无可用卡池"); return; }
                int changed = 0;
                int failed = 0;
                foreach (Node vaseNode in vases)
                {
                    if (vaseNode == null || !GodotObject.IsInstanceValid(vaseNode)) { failed++; continue; }
                    var id = _vasePool[_rndVase.Next(_vasePool.Count)];
                    var cfg = GetConfig(id);
                    if (cfg == null) { failed++; continue; }
                    object dup = null;
                    try
                    {
                        var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                        if (dm != null) dup = dm.Invoke(cfg, new object[] { true });
                    }
                    catch { }
                    if (dup == null) dup = cfg;
                    SetPropOrField(vaseNode, "packetConfig", dup);
                    SetPropOrField(vaseNode, "packetName", id);
                    if (forceShow)
                    {
                        
                        var refresh = FindMethodByPrefix(vaseNode.GetType(), "RefreshPacketShowFromConfig", Type.EmptyTypes);
                        if (refresh != null) { try { refresh.Invoke(vaseNode, null); } catch { } }
                        SetPropOrField(vaseNode, "showPacket", true);
                    }
                    
                    var verify = FindPropOrFieldVal(vaseNode, "packetName") as string;
                    if (verify == id) changed++;
                    else failed++;
                }
                Bootstrap.Log("罐子随机: 成功 " + changed + " 失败 " + failed + (forceShow ? "（已显示）" : ""));
            }
            catch (System.Exception ex) { Bootstrap.Log("罐子随机异常: " + ex.Message); }
        }

        
        
        static void ApplyRainFast(Node root)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                var gm = _tdmType.GetMethod("GetRainModeFeature", Type.EmptyTypes);
                var feat = gm != null ? gm.Invoke(tdm, null) : null;
                if (feat == null) return;
                var cfg = FindFieldVal(feat, "config");
                if (cfg == null) return;
                var f = cfg.GetType().GetField("interval", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f == null) return;
                if (!ReferenceEquals(_rainCfgRef, cfg)) { _rainCfgRef = cfg; _rainOrigSet = false; }
                if (ModSettings.RainFast)
                {
                    if (!_rainOrigSet) { _rainOrigVal = f.GetValue(cfg); _rainOrigSet = true; }
                    if (f.FieldType == typeof(double))
                    {
                        double cur = (double)f.GetValue(cfg);
                        if (cur > 0.3) f.SetValue(cfg, 0.3);
                    }
                    else if (f.FieldType == typeof(float))
                    {
                        float cur = (float)f.GetValue(cfg);
                        if (cur > 0.3f) f.SetValue(cfg, 0.3f);
                    }
                    if (!_rainLogged) { _rainLogged = true; Bootstrap.Log("种子雨加速: interval=" + f.GetValue(cfg)); }
                }
                else if (_rainOrigSet)
                {
                    f.SetValue(cfg, _rainOrigVal);   
                    _rainOrigSet = false;
                    Bootstrap.Log("种子雨加速已关闭，恢复 interval=" + _rainOrigVal);
                }
            }
            catch { }
        }

        
        public static void CharmAll(Node root, string camp)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                int n = 0;
                CharmWalk(start, camp, ref n);
                Bootstrap.Log("魅惑" + camp + ": 已魅惑 " + n + " 个");
            }
            catch { }
        }

        static void CharmWalk(Node node, string camp, ref int n)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2) && ESP.GetCamp(n2) == camp)
                    {
                        
                        ClearHypnosisImmune(n2);
                        bool add = !BuffHas(n2, "Hypnoses");
                        if (add) { InvokeHypnoses(n2); n++; }
                        
                        SetCharmFlagAndClearTarget(n2);
                        if (IsTypeOf(n2, "TowerDefenseZombie")) SetCampEnum(n2, "PLANT");
                    }
                }
                catch { }
                CharmWalk(child, camp, ref n);
            }
        }

        
        public static void UncharmAll(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                int n = 0;
                UncharmWalk(start, ref n);
                Bootstrap.Log("还原魅惑: 已还原 " + n + " 个");
            }
            catch { }
        }

        static void UncharmWalk(Node node, ref int n)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2) && BuffHas(n2, "Hypnoses"))
                    {
                        InvokeHypnoses(n2);   
                        n++;
                    }
                }
                catch { }
                UncharmWalk(child, ref n);
            }
        }

        
        static bool BuffHas(Node2D n, string buffName)
        {
            try
            {
                var m = n.GetType().GetMethod("BuffGet", new Type[] { typeof(string) });
                if (m != null)
                {
                    var r = m.Invoke(n, new object[] { buffName });
                    return r != null;
                }
            }
            catch { }
            return false;
        }

        
        
        static void InvokeHypnoses(Node2D n)
        {
            try
            {
                var mi = FindMethodByPrefix(n.GetType(), "Hypnoses", new Type[] { typeof(double) });
                if (mi != null) mi.Invoke(n, FillArgs(mi, new object[] { -1.0 }));
                else if (!_asLogged) { _asLogged = true; Bootstrap.Log("魅惑buff失败: 找不到 Hypnoses 方法 " + n.GetType().Name); }
            }
            catch (System.Exception ex) { if (!_asLogged) { _asLogged = true; Bootstrap.Log("魅惑buff异常: " + ex.Message); } }
        }

        
        static void ApplyCharm(Node2D n)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst == null || !GodotObject.IsInstanceValid((GodotObject)inst)) return;
                var t = inst.GetType();
                var hf = t.GetField("hypnoses", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (hf != null && hf.FieldType == typeof(bool) && !(bool)hf.GetValue(inst))
                {
                    hf.SetValue(inst, true);
                    if (!_charmLogged) { _charmLogged = true; Bootstrap.Log("魅惑已生效"); }
                }
            }
            catch { }
        }

        
        
        static readonly System.Collections.Generic.Dictionary<ulong, double> _zombieAtkOrig = new();
        static bool _zombieAtkLogged;
        
        
        static void ApplyZombieAttackSpeed(Node2D n, float mult)
        {
            try
            {
                if (mult <= 0.01f) mult = 0.01f;
                var acField = n.GetType().GetField("attackComponent", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (acField == null) return;
                var ac = acField.GetValue(n);
                if (ac == null || !GodotObject.IsInstanceValid((GodotObject)ac)) return;
                var t = ac.GetType();
                var baseField = t.GetField("attackIntervalBase", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var intField = t.GetField("attackInterval", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (baseField == null || intField == null || baseField.FieldType != typeof(double) || intField.FieldType != typeof(double)) return;
                ulong id = n.GetInstanceId();
                
                if (Math.Abs(mult - 1.0f) < 0.001f)
                {
                    if (_zombieAtkOrig.TryGetValue(id, out double o0))
                    {
                        double cb0 = (double)baseField.GetValue(ac);
                        if (Math.Abs(cb0 - o0) > 0.001) baseField.SetValue(ac, o0);
                        double ci0 = (double)intField.GetValue(ac);
                        if (Math.Abs(ci0 - o0) > 0.001) intField.SetValue(ac, o0);
                        _zombieAtkOrig.Remove(id);
                    }
                    return;
                }
                double curB = (double)baseField.GetValue(ac);
                double curI = (double)intField.GetValue(ac);
                if (curB <= 0.0 && curI <= 0.0) return;
                double orig;
                if (!_zombieAtkOrig.TryGetValue(id, out orig)) { orig = curB > 0.0 ? curB : curI; _zombieAtkOrig[id] = orig; }
                else
                {
                    
                    double expected = orig / mult;
                    if (Math.Abs(curB - expected) > 0.001 && Math.Abs(curB - orig) > 0.001) { orig = curB; _zombieAtkOrig[id] = orig; }
                }
                double target = Math.Round(orig / mult, 3);
                if (Math.Abs(curB - target) > 0.001) baseField.SetValue(ac, target);
                if (Math.Abs(curI - target) > 0.001) intField.SetValue(ac, target);
            }
            catch (System.Exception ex) { if (!_zombieAtkLogged) { _zombieAtkLogged = true; Bootstrap.Log("僵尸攻速异常: " + ex.Message); } }
        }

        
        sealed class PlantFireState
        {
            public double fire;
            public float offset;
            public float anime;
            public float restore;
            public int checkMax;
            public bool fireDirect;
        }
        static readonly System.Collections.Generic.Dictionary<ulong, PlantFireState> _plantFireOrig = new();
        static bool _plantFireLogged;
        static bool _fcDiag;   
        
        
        
        
        
        static void ApplyAttackSpeed(Node2D n, float mult)
        {
            try
            {
                if (mult <= 0.01f) mult = 0.01f;
                
                
                
                if (_plantFireOrig.Count == 0) return;
                ulong id = n.GetInstanceId();
                
                object comp = FindPlantFireComponent(n);
                System.Reflection.FieldInfo fi = null, fb = null, fo = null, fa = null, fr = null, fx = null, fd = null;
                if (comp != null)
                {
                    var t = comp.GetType();
                    System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    fi = t.GetField("fireInterval", bf);
                    fb = t.GetField("fireIntervalBase", bf);
                    fo = t.GetField("fireIntervalOffset", bf);
                    fa = t.GetField("fireAnimeTimeScale", bf);
                    fr = t.GetField("restoreTime", bf);
                    fx = t.GetField("checkIntervalMax", bf);
                    fd = t.GetField("fireDirect", bf);
                }
                
                var nfp = n.GetType().GetProperty("fireInterval", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                bool hasF = fi != null && fi.FieldType == typeof(float);
                bool hasD = nfp != null && nfp.PropertyType == typeof(double);
                bool hasO = fo != null && fo.FieldType == typeof(float);
                bool hasA = fa != null && fa.FieldType == typeof(float);
                bool hasR = fr != null && fr.FieldType == typeof(float);
                bool hasX = fx != null && fx.FieldType == typeof(int);
                bool hasG = fd != null && fd.FieldType == typeof(bool);
                if (!hasF && !hasD) { if (!_fcDiag) { _fcDiag = true; Bootstrap.Log("植物射速: 无 fireInterval 控制点 植物=" + n.GetType().Name); } return; }
                double cur = hasF ? (double)(float)fi.GetValue(comp) : (double)nfp.GetValue(n);
                if (cur <= 0.0) return;
                PlantFireState st;
                if (!_plantFireOrig.TryGetValue(id, out st))
                {
                    st = new PlantFireState();
                    st.fire = cur;
                    st.offset = hasO ? (float)fo.GetValue(comp) : 0f;
                    st.anime = hasA ? (float)fa.GetValue(comp) : 1f;
                    st.restore = hasR ? (float)fr.GetValue(comp) : 0f;
                    st.checkMax = hasX ? (int)fx.GetValue(comp) : 0;
                    st.fireDirect = hasG ? (bool)fd.GetValue(comp) : false;
                    _plantFireOrig[id] = st;
                }
                
                if (Math.Abs(mult - 1.0f) < 0.001f)
                {
                    if (hasF) { fi.SetValue(comp, (float)st.fire); if (fb != null && fb.FieldType == typeof(float)) fb.SetValue(comp, (float)st.fire); }
                    if (hasD) SetFireIntervalVal(n, nfp, st.fire);
                    if (hasO) fo.SetValue(comp, st.offset);
                    if (hasA) fa.SetValue(comp, st.anime);
                    if (hasR) fr.SetValue(comp, st.restore);
                    if (hasX) fx.SetValue(comp, st.checkMax);
                    if (hasG) fd.SetValue(comp, st.fireDirect);
                    _plantFireOrig.Remove(id);
                    return;
                }
                
                {
                    double expected = st.fire / mult;
                    if (Math.Abs(cur - expected) > 0.001 && Math.Abs(cur - st.fire) > 0.001) st.fire = cur;
                }
                double target = Math.Round(st.fire / mult, 3);
                bool changed = false;
                if (hasF && Math.Abs((float)fi.GetValue(comp) - (float)target) > 0.001f) { fi.SetValue(comp, (float)target); if (fb != null && fb.FieldType == typeof(float)) fb.SetValue(comp, (float)target); changed = true; }
                if (hasD && Math.Abs((double)nfp.GetValue(n) - target) > 0.001) { SetFireIntervalVal(n, nfp, target); changed = true; }
                
                if (hasO && Math.Abs((float)fo.GetValue(comp)) > 0.0001f) { fo.SetValue(comp, 0f); changed = true; }
                if (hasA)
                {
                    float ta = Math.Max(1f, mult);
                    if (Math.Abs((float)fa.GetValue(comp) - ta) > 0.01f) { fa.SetValue(comp, ta); changed = true; }
                }
                if (hasR && Math.Abs((float)fr.GetValue(comp)) > 0.0001f) { fr.SetValue(comp, 0f); changed = true; }
                if (hasX && (int)fx.GetValue(comp) != 0) { fx.SetValue(comp, 0); changed = true; }
                
                if (hasG && !(bool)fd.GetValue(comp)) { fd.SetValue(comp, true); changed = true; }
                if (changed && !_plantFireLogged) { _plantFireLogged = true; Bootstrap.Log("植物射速: " + n.GetType().Name + " fireInterval " + cur.ToString("0.00") + "->" + target.ToString("0.00") + " offset=" + (hasO ? st.offset.ToString("0.00") : "n/a") + " mult=" + mult + " 源=" + (hasF ? "FireComponent" : "") + (hasD ? "+节点" : "")); }
            }
            catch (System.Exception ex) { if (!_asLogged) { _asLogged = true; Bootstrap.Log("攻速异常: " + ex.Message); } }
        }

        
        static object FindPlantFireComponent(Node2D n)
        {
            try
            {
                if (_fireCompType == null) _fireCompType = FindType("FireComponent");
                if (_fireCompType == null) { if (!_fcDiag) { _fcDiag = true; Bootstrap.Log("植物射速: 找不到 FireComponent 类型"); } return null; }
                var cm = FindFieldVal(n, "componentManager");
                if (cm != null)
                {
                    var c = FindAttackComponent(cm, _fireCompType);
                    if (c != null) return c;
                    
                    c = FindComponentByTypeName(cm, "FireComponent");
                    if (c != null) return c;
                }
                var f = FindFieldVal(n, "fireComponent");
                if (f == null) f = FindFieldVal(n, "_fireComponent");
                if (f != null && GodotObject.IsInstanceValid((GodotObject)f)) return f;
                foreach (var child in n.GetChildren(true))
                {
                    try
                    {
                        if (child != null && GodotObject.IsInstanceValid(child))
                        {
                            if (_fireCompType.IsInstanceOfType(child)) return child;
                            var sub = FindFireComponentRec(child);
                            if (sub != null) return sub;
                        }
                    }
                    catch { }
                }
                if (!_fcDiag) { _fcDiag = true; Bootstrap.Log("植物射速: 找不到 FireComponent 植物=" + n.GetType().Name + " cm=" + (cm != null)); }
            }
            catch { }
            return null;
        }

        
        static object FindFireComponentRec(Node node)
        {
            try
            {
                foreach (var c in node.GetChildren(true))
                {
                    if (c == null || !GodotObject.IsInstanceValid(c)) continue;
                    if (_fireCompType.IsInstanceOfType(c)) return c;
                    var sub = FindFireComponentRec(c);
                    if (sub != null) return sub;
                }
            }
            catch { }
            return null;
        }

        
        static void SetFireIntervalVal(object n, System.Reflection.PropertyInfo fp, double val)
        {
            try
            {
                var setter = fp.GetSetMethod(true);
                if (setter != null) setter.Invoke(n, new object[] { val });
                else fp.SetValue(n, val);
            }
            catch { }
        }

        static bool _chompLogged;
        
        static void ApplyChomperFastSwallow(Node2D n)
        {
            try
            {
                if (!n.GetType().Name.Contains("Chomper")) return;
                var cf = n.GetType().GetField("_chomperComponent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cf == null) cf = n.GetType().GetField("chomperComponent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cf == null) return;
                var comp = cf.GetValue(n);
                if (comp == null) return;
                var t = comp.GetType();
                var chewT = t.GetField("chewTimer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var curT = t.GetField("currentChewTime", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (chewT == null || curT == null) return;
                float cur = (float)curT.GetValue(comp);
                float now = (float)chewT.GetValue(comp);
                if (now < cur) chewT.SetValue(comp, cur + 1f);   
            }
            catch (System.Exception ex) { if (!_chompLogged) { _chompLogged = true; Bootstrap.Log("大嘴花异常: " + ex.Message); } }
        }

        
        static object FindAttackComponent(object cm, Type attackType)
        {
            try
            {
                var dict = FindFieldVal(cm, "_runtimeByInstanceId");
                if (dict is System.Collections.IDictionary idict)
                {
                    foreach (System.Collections.DictionaryEntry e in idict)
                    {
                        if (e.Value != null && attackType.IsInstanceOfType(e.Value))
                            return e.Value;
                    }
                }
            }
            catch { }
            try
            {
                var gr = cm.GetType().GetMethod("GetRuntime", Type.EmptyTypes);
                if (gr != null) return gr.MakeGenericMethod(attackType).Invoke(cm, null);
            }
            catch { }
            return null;
        }

        
        
        static object FindComponentByTypeName(object cm, string typeName)
        {
            try
            {
                string[] fields = { "_runtimeByInstanceId", "componentDictionary", "componentList", "_componentSet", "_attachments", "_ownerGameplayActivationRuntimes" };
                foreach (var fn in fields)
                {
                    var v = FindFieldVal(cm, fn);
                    if (v == null) continue;
                    if (v is System.Collections.IDictionary d)
                    {
                        foreach (System.Collections.DictionaryEntry e in d)
                            if (IsTypeNamed(e.Value, typeName)) return e.Value;
                    }
                    else if (v is System.Collections.IEnumerable en && !(v is string))
                    {
                        foreach (var o in en)
                            if (IsTypeNamed(o, typeName)) return o;
                    }
                }
            }
            catch { }
            return null;
        }

        static bool IsTypeNamed(object o, string typeName)
        {
            try
            {
                if (o == null) return false;
                if (o is GodotObject g && !GodotObject.IsInstanceValid(g)) return false;
                return o.GetType().Name == typeName;
            }
            catch { return false; }
        }

        
        static void ApplyHP(Node2D n, float mult, bool invincible)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst == null || !GodotObject.IsInstanceValid((GodotObject)inst)) return;
                var t = inst.GetType();
                if (mult != 1.0f)
                {
                    var sp = t.GetProperty("hitpointScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (sp != null && sp.PropertyType == typeof(double))
                    {
                        double cur = (double)sp.GetValue(inst);
                        double target = Math.Max(1.0, (double)mult);
                        if (Math.Abs(cur - target) > 0.01)
                        {
                            var setter = sp.GetSetMethod(true);
                            if (setter != null) setter.Invoke(inst, new object[] { target });
                        }
                    }
                }
                
            }
            catch (System.Exception ex) { if (!_hpLogged) { _hpLogged = true; Bootstrap.Log("血量异常: " + ex.Message); } }
        }

        
        static object FindFieldVal(object obj, string name)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (f != null) return f.GetValue(obj);
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        

        static MethodInfo _getBankData;
        static MethodInfo _getPlantList;
        static MethodInfo _getZombieList;
        static MethodInfo _getPacketConfig;
        static MethodInfo _addPacket;
        static MethodInfo _spawnPacket;
        static MethodInfo _getMapCellPlantPos;
        static MethodInfo _plant;

        
        public static System.Collections.Generic.List<string> GetPacketIds(bool plant)
        {
            var list = new System.Collections.Generic.List<string>();
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return list;
                if (_getBankData == null)
                    _getBankData = _tdmType.GetMethod("GetPacketBankData", new Type[] { typeof(string) });
                if (_getBankData == null) return list;
                var bank = _getBankData.Invoke(null, new object[] { plant ? "GeneralPlant" : "GeneralZombie" });
                if (bank == null) { Bootstrap.Log("获取卡包ID失败: GetPacketBankData 返回 null"); return list; }
                object result = null;
                if (plant)
                {
                    if (_getPlantList == null) _getPlantList = bank.GetType().GetMethod("GetPlantList", Type.EmptyTypes);
                    if (_getPlantList == null) return list;
                    result = _getPlantList.Invoke(bank, null);
                }
                else
                {
                    
                    if (_rmType == null) _rmType = FindType("ResourceManager");
                    object rmInst = null;
                    if (_rmType != null)
                    {
                        try
                        {
                            
                            var fld = _rmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                            if (fld != null) rmInst = fld.GetValue(null);
                            if (rmInst == null)
                            {
                                var p = _rmType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                                if (p != null) rmInst = p.GetValue(null);
                            }
                        }
                        catch { }
                    }
                    if (rmInst == null) { Bootstrap.Log("获取卡包ID: ResourceManager.Instance 为空"); return list; }
                    var banksProp = rmInst.GetType().GetProperty("TOWERDEFENSE_PACKETBANKS", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (banksProp == null) { Bootstrap.Log("获取卡包ID: 找不到 TOWERDEFENSE_PACKETBANKS"); return list; }
                    var banks = banksProp.GetValue(rmInst);
                    if (banks is System.Collections.IDictionary bdict)
                    {
                        foreach (var bk in bdict.Keys)
                        {
                            try
                            {
                                if (bk == null) continue;
                                var bank2 = _getBankData.Invoke(null, new object[] { bk });
                                if (bank2 == null) continue;
                                var zl = bank2.GetType().GetMethod("GetZombieList", Type.EmptyTypes);
                                if (zl == null) continue;
                                var r = zl.Invoke(bank2, null);
                                if (r is System.Collections.IEnumerable en2)
                                {
                                    foreach (var item in en2)
                                    {
                                        if (item == null) continue;
                                        string s = item is string str ? str : item.ToString();
                                        if (s.Length > 0 && !list.Contains(s)) list.Add(s);
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
                
                if (result is System.Collections.IEnumerable en)
                {
                    foreach (var item in en)
                    {
                        if (item == null) continue;
                        string s = item is string str ? str : item.ToString();
                        if (s.Length > 0) list.Add(s);
                    }
                }
                Bootstrap.Log("获取卡包ID: " + (plant ? "植物" : "僵尸") + " 数量=" + list.Count);
            }
            catch { }
            return list;
        }

        
        
        
        public static bool AddPacketToInventory(string id, bool charm = false)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                if (_addPacket == null)
                    _addPacket = tdm.GetType().GetMethod("AddPacket");   
                if (_addPacket == null) return false;
                if (charm)
                {
                    var cfg = GetConfig(id);
                    if (cfg != null)
                    {
                        SetConfigHypnoses(cfg, true);
                        _addPacket.Invoke(tdm, new object[] { id, null });
                        SetConfigHypnoses(cfg, false);   
                        return true;
                    }
                }
                _addPacket.Invoke(tdm, new object[] { id, null });
                return true;
            }
            catch { return false; }
        }

        
        
        
        public static bool SpawnPacketToScene(string id, Vector2I gridPos, bool charm = false)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { Bootstrap.Log("刷卡牌失败: 无 TDM 实例"); return false; }
                var cfg = GetConfig(id);
                if (cfg == null) { Bootstrap.Log("刷卡牌失败: GetConfig(" + id + ") 为空"); return false; }
                
                try
                {
                    var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                    if (dm != null) { var dup = dm.Invoke(cfg, new object[] { true }); if (dup != null) cfg = dup; }
                }
                catch { }
                if (charm)
                {
                    var dup = DuplicateConfig(cfg);
                    if (dup != null)
                    {
                        SetConfigHypnoses(dup, true);
                        cfg = dup;
                    }
                }
                if (_getMapCellPlantPos == null)
                    _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                if (_getMapCellPlantPos == null) { Bootstrap.Log("刷卡牌失败: 找不到 GetMapCellPlantPos"); return false; }
                var pos = (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { gridPos });
                if (_spawnPacket == null)
                    _spawnPacket = FindMethodByPrefix(tdm.GetType(), "SpawnPacket", new Type[] { cfg.GetType(), typeof(Vector2), typeof(double), typeof(bool) });
                if (_spawnPacket == null) { Bootstrap.Log("刷卡牌失败: 找不到 SpawnPacket 方法"); return false; }
                _spawnPacket.Invoke(tdm, FillArgs(_spawnPacket, new object[] { cfg, pos, 30.0, false }));
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("刷卡牌异常: " + ex.Message); return false; }
        }

        
        static void SetConfigHypnoses(object cfg, bool val)
        {
            try
            {
                var f = cfg.GetType().GetField("overrideHypnoses", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(bool)) f.SetValue(cfg, val);
            }
            catch { }
        }

        
        static object DuplicateConfig(object cfg)
        {
            try
            {
                var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                if (dm != null) return dm.Invoke(cfg, new object[] { true });
            }
            catch { }
            return null;
        }

        
        
        
        
        public static bool SpawnCharacter(string id, Vector2I gridPos, bool charm = false)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) { Bootstrap.Log("刷实物失败: GetConfig(" + id + ") 为空"); return false; }
                
                try
                {
                    var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                    if (dm != null) { var dup = dm.Invoke(cfg, new object[] { true }); if (dup != null) cfg = dup; }
                }
                catch { }
                if (_plant == null)
                    _plant = FindMethodByPrefix(cfg.GetType(), "Plant", new Type[] { typeof(Vector2I), typeof(bool), typeof(bool) });
                if (_plant == null) { Bootstrap.Log("刷实物失败: 找不到 Plant 方法"); return false; }
                
                object origHypnoses = null;
                bool hypnosesSet = false;
                if (charm)
                {
                    try
                    {
                        var hf = cfg.GetType().GetField("overrideHypnoses", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (hf != null && hf.FieldType == typeof(bool))
                        {
                            origHypnoses = hf.GetValue(cfg);
                            hf.SetValue(cfg, true);
                            hypnosesSet = true;
                        }
                    }
                    catch { }
                }
                object ret = null;
                try { ret = _plant.Invoke(cfg, FillArgs(_plant, new object[] { gridPos, true, true })); } catch { }
                if (hypnosesSet)
                {
                    try
                    {
                        var hf = cfg.GetType().GetField("overrideHypnoses", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (hf != null) hf.SetValue(cfg, origHypnoses ?? false);
                    }
                    catch { }
                }
                if (charm)
                {
                    Bootstrap.Log("刷实物魅惑: " + id + " overrideHypnoses=" + hypnosesSet + " ret=" + (ret != null ? ret.GetType().Name : "null"));
                    
                    if (ret is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try
                        {
                            var hm = n2.GetType().GetMethod("Hypnoses", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (hm != null)
                            {
                                var ps = hm.GetParameters();
                                hm.Invoke(n2, FillArgs(hm, new object[] { -1.0, true }));
                            }
                        }
                        catch { }
                    }
                }
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("刷实物异常: " + ex.Message); return false; }
        }

        
        
        public static void OnCellShovel(object cell)
        {
            try
            {
                if (!ModSettings.ShovelCherry) return;
                var cid = FindCherryId();
                if (cid.Length == 0) { if (!_cherryIdLogged) { _cherryIdLogged = true; Bootstrap.Log("铲子樱桃: 未找到樱桃卡ID"); } return; }
                Node2D zombie = PickRandomZombie();
                if (zombie == null)
                {
                    
                    try
                    {
                        if (cell is Node co)
                        {
                            var tree = co.GetTree();
                            if (tree != null && tree.Root != null) zombie = FindAnyZombie(tree.Root);
                        }
                    }
                    catch { }
                }
                if (zombie == null || !GodotObject.IsInstanceValid(zombie)) return;
                var grid = FindPropOrFieldVal(zombie, "gridPos");
                if (grid is Vector2I gp && gp.X >= 1)
                {
                    SpawnCharacter(cid, gp);
                    Bootstrap.Log("铲子樱桃: 在僵尸脚下 " + gp + " 生成 " + cid);
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("铲子樱桃异常: " + ex.Message); }
        }

        static string _cherryId;
        static bool _cherryIdLogged;
        
        static string FindCherryId()
        {
            if (_cherryId != null) return _cherryId;
            _cherryId = "CherryBomb";   
            try
            {
                var ids = GetPacketIds(true);
                foreach (var id in ids)
                {
                    if (id.IndexOf("Cherry", System.StringComparison.OrdinalIgnoreCase) >= 0) { _cherryId = id; return id; }
                }
            }
            catch { }
            return _cherryId;
        }

        
        static Node2D PickRandomZombie()
        {
            try
            {
                if (_zombieCache.Count == 0) return null;
                for (int i = 0; i < 30; i++)
                {
                    var z = _zombieCache[_bulletRand.Next(_zombieCache.Count)];
                    if (z != null && GodotObject.IsInstanceValid(z)) return z;
                }
            }
            catch { }
            return null;
        }

        
        static Node2D FindAnyZombie(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2) && ESP.GetCamp(n2) == "Zombie")
                        return n2;
                }
                catch { }
                var r = FindAnyZombie(child);
                if (r != null) return r;
            }
            return null;
        }

        static object GetConfig(string id)
        {
            try
            {
                if (_tdmType == null) { GetTdmInstance(); if (_tdmType == null) return null; }
                if (_getPacketConfig == null)
                    _getPacketConfig = _tdmType.GetMethod("GetPacketConfig", new Type[] { typeof(string) });
                if (_getPacketConfig == null) return null;
                return _getPacketConfig.Invoke(null, new object[] { id });
            }
            catch { return null; }
        }

        
        static System.Reflection.MethodInfo FindMethodByPrefix(Type t, string name, Type[] prefixTypes)
        {
            try
            {
                foreach (var mi in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static))
                {
                    if (mi.Name != name) continue;
                    var ps = mi.GetParameters();
                    if (ps.Length < prefixTypes.Length) continue;
                    bool ok = true;
                    for (int i = 0; i < prefixTypes.Length; i++)
                        if (ps[i].ParameterType != prefixTypes[i]) { ok = false; break; }
                    if (ok) return mi;
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("FindMethodByPrefix(" + name + ") 异常: " + ex.Message); }
            return null;
        }

        
        
        
        static System.Reflection.MethodInfo FindMethodExact(Type t, string name, Type[] paramTypes)
        {
            try
            {
                foreach (var mi in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static))
                {
                    if (mi.Name != name) continue;
                    if (mi.IsGenericMethodDefinition) continue;   
                    var ps = mi.GetParameters();
                    if (ps.Length != paramTypes.Length) continue;
                    bool ok = true;
                    for (int i = 0; i < ps.Length; i++)
                        if (ps[i].ParameterType != paramTypes[i]) { ok = false; break; }
                    if (ok) return mi;
                }
            }
            catch { }
            return null;
        }

        
        static object[] FillArgs(System.Reflection.MethodInfo mi, object[] head)
        {
            var ps = mi.GetParameters();
            var args = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                if (i < head.Length) args[i] = head[i];
                else args[i] = ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null;
            }
            return args;
        }

        

        static MethodInfo _coinCreate;
        static MethodInfo _ybCreate;
        static MethodInfo _goldCreate;
        static MethodInfo _getMower;
        static MethodInfo _mowerRun;
        static Type _objectEnumType;
        static MethodInfo _foic;
        static MethodInfo _getCharNode;

        
        
        
        static void ApplyCrystalInfinite()
        {
            try
            {
                var gsmType = FindType("GameSaveManager");
                if (gsmType == null) return;
                object inst = null;
                var instF = gsmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                if (instF != null) inst = instF.GetValue(null);
                if (inst == null) return;
                var getKv = gsmType.GetMethod("GetKeyValue", new Type[] { typeof(string) });
                if (getKv == null) return;
                long cur = 0;
                try
                {
                    var v = getKv.Invoke(inst, new object[] { "CrystalNum" });
                    if (v is Godot.Variant gv && gv.VariantType == Variant.Type.Int) cur = gv.AsInt64();
                    else if (v is long lv) cur = lv;
                    else if (v is int iv) cur = iv;
                }
                catch { }
                if (cur >= 1000000000L) return;   
                var setKv = gsmType.GetMethod("SetKeyValue", new Type[] { typeof(string), typeof(Godot.Variant) });
                if (setKv == null) return;
                setKv.Invoke(inst, new object[] { "CrystalNum", Godot.Variant.From(1000000000L) });
                try
                {
                    var save = gsmType.GetMethod("SaveGameConfig", Type.EmptyTypes);
                    if (save == null) save = gsmType.GetMethod("Save", Type.EmptyTypes);
                    save?.Invoke(inst, null);
                }
                catch { }
                Bootstrap.Log("无限水晶: CrystalNum 已设为 1000000000 (原=" + cur + ")");
            }
            catch (System.Exception ex) { Bootstrap.Log("无限水晶异常: " + ex.Message); }
        }

        
        
        public static void CreateCurrency(string type, int num)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { Bootstrap.Log("货币失败: 无 TowerDefenseManager 实例（需在关卡内）"); return; }
                
                var curCtrlF = _tdmType.GetField("currentControl", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var curCtrl = curCtrlF != null ? curCtrlF.GetValue(tdm) : null;
                if (curCtrl == null)
                {
                    try
                    {
                        var cp = _tdmType.GetProperty("CurrentControl", BindingFlags.Public | BindingFlags.Static);
                        curCtrl = cp != null ? cp.GetValue(null) : null;
                    }
                    catch { }
                }
                if (curCtrl == null) { Bootstrap.Log("货币失败: 当前不在关卡内（请进入关卡再刷钱袋/奖杯/货币）"); return; }
                if (num <= 0) num = 1;
                if (num > 200) num = 200;
                
                if (_objectEnumType == null)
                {
                    var objCfg = FindType("ObjectManagerConfig");
                    if (objCfg != null) _objectEnumType = objCfg.GetNestedType("OBJECT");
                }
                if (_objectEnumType == null) { Bootstrap.Log("货币失败: 找不到 OBJECT 枚举"); return; }
                string enumName = type == "Silver" ? "COIN_SILVER" : (type == "Gold" ? "COIN_GOLD" : (type == "LuckyBag" ? "COIN_LUCKY_BAG" : "COIN_DIAMOND"));
                object enumVal;
                try { enumVal = System.Enum.Parse(_objectEnumType, enumName); }
                catch { Bootstrap.Log("货币失败: 枚举 " + enumName + " 不存在"); return; }
                
                if (_foic == null)
                    _foic = tdm.GetType().GetMethod("FallingObjectItemCreate", new Type[] { _objectEnumType, typeof(Vector2), typeof(double), typeof(Vector2), typeof(double) });
                if (_foic == null) { Bootstrap.Log("货币失败: 找不到 FallingObjectItemCreate"); return; }
                if (_getMapCellPlantPos == null)
                    _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                if (_getMapCellPlantPos == null) { Bootstrap.Log("货币失败: 找不到 GetMapCellPlantPos"); return; }
                var pos = (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { new Vector2I(4, 2) });
                if (_getCharNode == null) _getCharNode = _tdmType.GetMethod("GetCharacterNode", Type.EmptyTypes);
                var cn = _getCharNode != null ? _getCharNode.Invoke(tdm, null) : null;
                int ok = 0;
                for (int i = 0; i < num; i++)
                {
                    var item = _foic.Invoke(tdm, new object[] { enumVal, pos, 0.0, default(Vector2), 0.0 });
                    if (item is GodotObject g && GodotObject.IsInstanceValid(g))
                    {
                        if (cn != null)
                        {
                            var reparent = g.GetType().GetMethod("Reparent", new Type[] { typeof(Node), typeof(bool) });
                            if (reparent != null) reparent.Invoke(g, new object[] { cn, false });
                        }
                        ok++;
                    }
                }
                Bootstrap.Log("生成货币: " + enumName + " x" + ok + " @ " + pos);
            }
            catch (System.Exception ex) { Bootstrap.Log("货币异常: " + ex.Message); }
        }

        
        
        public static void SpawnAward(string sceneGetter, string tag)
        {
            try
            {
                var tree = Godot.Engine.GetMainLoop() as SceneTree;
                var root = tree != null ? tree.Root : null;
                if (root == null) { Bootstrap.Log("奖杯失败: 无场景树"); return; }
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { Bootstrap.Log("奖杯失败: 无 TowerDefenseManager 实例"); return; }
                var getter = _tdmType.GetMethod(sceneGetter, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (getter == null) { Bootstrap.Log("奖杯失败: 找不到 " + sceneGetter); return; }
                var scene = getter.Invoke(null, null) as Godot.PackedScene;
                if (scene == null) { Bootstrap.Log("奖杯失败: 场景为空 " + sceneGetter); return; }
                var node = scene.Instantiate();
                if (node == null) { Bootstrap.Log("奖杯失败: Instantiate 失败"); return; }
                
                Node parent = null;
                var st = Godot.Engine.GetMainLoop() as SceneTree;
                if (st != null && st.CurrentScene != null && GodotObject.IsInstanceValid(st.CurrentScene))
                    parent = st.CurrentScene;
                if (parent == null)
                {
                    if (_getCharNode == null) _getCharNode = _tdmType.GetMethod("GetCharacterNode", Type.EmptyTypes);
                    if (_getCharNode != null)
                    {
                        var cnObj = _getCharNode.Invoke(tdm, null);
                        if (cnObj is Godot.Node cn && GodotObject.IsInstanceValid(cn)) parent = cn;
                    }
                }
                if (parent == null) parent = root;
                parent.CallDeferred("add_child", node);
                if (node is Godot.Node2D n2)
                {
                    if (_getMapCellPlantPos == null)
                        _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                    var pos = _getMapCellPlantPos != null ? (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { new Vector2I(4, 2) }) : new Vector2(400f, 300f);
                    n2.GlobalPosition = pos;
                    Bootstrap.Log("奖杯: 已生成 " + sceneGetter + " @ " + pos + " 节点=" + node.GetType().Name);
                }
                else Bootstrap.Log("奖杯: 节点非 Node2D: " + node.GetType().Name);
                var init = node.GetType().GetMethod("Init", new Type[] { typeof(string) });
                try { init?.Invoke(node, new object[] { tag ?? "" }); } catch { }
            }
            catch (System.Exception ex) { Bootstrap.Log("奖杯/钱袋异常: " + ex.Message); }
        }

        
        public static int LaunchAllMowers()
        {
            int count = 0;
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return 0;
                if (_getMower == null) _getMower = _tdmType.GetMethod("GetMower", Type.EmptyTypes);
                if (_getMower == null) return 0;
                var arr = _getMower.Invoke(tdm, null) as Godot.Collections.Array;
                if (arr == null) return 0;
                for (int i = 0; i < arr.Count; i++)
                {
                    var m = arr[i].AsGodotObject();
                    if (m == null || !GodotObject.IsInstanceValid(m)) continue;
                    if (_mowerRun == null) _mowerRun = m.GetType().GetMethod("Run", Type.EmptyTypes);
                    if (_mowerRun != null) { _mowerRun.Invoke(m, null); count++; }
                }
                Bootstrap.Log("启动小推车: " + count + " 辆");
            }
            catch { }
            return count;
        }

        
        
        public static void RemoveAllMowers(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                int n = 0;
                RemoveMowerWalk(start, ref n);
                
                try
                {
                    var tdm = GetTdmInstance();
                    if (tdm != null && _tdmType != null)
                    {
                        var cc = FindPropOrFieldVal(tdm, "currentControl");
                        if (cc != null)
                        {
                            var getFeat = FindMethodExact(cc.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                            var mf = getFeat != null ? getFeat.Invoke(cc, new object[] { new Godot.StringName("Mower") }) : null;
                            if (mf != null)
                            {
                                var ml = FindPropOrFieldVal(mf, "mowerLine");
                                if (ml is System.Collections.IList il)
                                    for (int i = 0; i < il.Count; i++) il[i] = null;
                            }
                        }
                    }
                }
                catch { }
                Bootstrap.Log("清理小推车: 移除 " + n + " 辆");
            }
            catch { }
        }

        static void RemoveMowerWalk(Node node, ref int n)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name.StartsWith("TowerDefenseMower") && GodotObject.IsInstanceValid(child))
                    {
                        child.QueueFree();
                        n++;
                    }
                }
                catch { }
                RemoveMowerWalk(child, ref n);
            }
        }

        
        
        public static void RestoreAllMowers()
        {
            int done = 0;
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { Bootstrap.Log("恢复小推车: 无 TDM"); return; }
                object cc = FindFieldVal(tdm, "currentControl");
                if (cc == null) { Bootstrap.Log("恢复小推车: 无当前关卡"); return; }
                
                var gf = FindMethodExact(cc.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                var mf = gf != null ? gf.Invoke(cc, new object[] { new Godot.StringName("Mower") }) : null;
                if (mf == null) { Bootstrap.Log("恢复小推车: 无 Mower feature"); return; }
                
                var root = _lastRoot;
                if (root != null && GodotObject.IsInstanceValid(root))
                {
                    int n = 0;
                    RemoveMowerWalk(root, ref n);
                }
                
                var ml = FindPropOrFieldVal(mf, "mowerLine");
                ClearMowerLine(ml);
                
                var createM = FindMethodByPrefix(mf.GetType(), "CreateMower", new Type[] { typeof(int), typeof(int) });
                if (createM == null) { Bootstrap.Log("恢复小推车: 找不到 CreateMower"); return; }
                int gridNum = 5;
                var mapF = _tdmType.GetMethod("GetMapFeature", Type.EmptyTypes);
                object mapFeat = mapF != null ? mapF.Invoke(null, null) : null;
                if (mapFeat != null)
                {
                    var cfg = FindPropOrFieldVal(mapFeat, "config");
                    var gn = FindPropOrFieldVal(cfg, "gridNum");
                    if (gn is Godot.Vector2I gv && gv.Y > 0 && gv.Y <= 20) gridNum = gv.Y;
                }
                var getLineUse = _tdmType.GetMethod("GetMapLineUse", new Type[] { typeof(int) });
                Bootstrap.Log("恢复小推车: gridNum=" + gridNum + " mowerLine.Count=" + GetCollectionCount(ml) + " GetFeature=" + (mf != null));
                for (int j = 1; j <= gridNum; j++)
                {
                    bool lineUse = false;
                    try { if (getLineUse != null) lineUse = (bool)getLineUse.Invoke(tdm, new object[] { j }); } catch { }
                    if (!lineUse) continue;
                    try
                    {
                        var ret = createM.Invoke(mf, new object[] { j, -1 });
                        if (ret != null) done++;
                        else Bootstrap.Log("恢复小推车: 行" + j + " 创建失败(CreateMower返回null)");
                    }
                    catch (System.Exception ex) { Bootstrap.Log("恢复小推车: 行" + j + " 异常 " + ex.Message); }
                }
                Bootstrap.Log("恢复小推车: 成功 " + done + " 辆");
            }
            catch (System.Exception ex) { Bootstrap.Log("恢复小推车异常: " + ex.Message); }
        }

        
        static void ClearMowerLine(object ml)
        {
            try
            {
                if (ml == null) return;
                if (ml is System.Collections.IList il)
                {
                    for (int i = 0; i < il.Count; i++) il[i] = null;
                    return;
                }
                var t = ml.GetType();
                var countP = t.GetProperty("Count", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                var idxP = t.GetProperty("Item", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (countP == null || idxP == null) return;
                int count = (int)countP.GetValue(ml);
                for (int i = 0; i < count; i++)
                    idxP.SetValue(ml, null, new object[] { i });
            }
            catch { }
        }

        static int GetCollectionCount(object ml)
        {
            try
            {
                if (ml == null) return -1;
                if (ml is System.Collections.ICollection c) return c.Count;
                var countP = ml.GetType().GetProperty("Count", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (countP != null) return (int)countP.GetValue(ml);
            }
            catch { }
            return -1;
        }

        
        
        public static void DiagnoseMowers(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                var lines = new System.Collections.Generic.List<string>();
                CollectMowerStates(start, lines);
                Bootstrap.Log("小推车诊断: 共 " + lines.Count + " 辆");
                for (int i = 0; i < lines.Count; i++) Bootstrap.Log("  小推车: " + lines[i]);
                var zs = new System.Collections.Generic.List<string>();
                CollectZombieStates(start, zs);
                Bootstrap.Log("僵尸诊断: 共 " + zs.Count + " 只");
                for (int i = 0; i < zs.Count; i++) Bootstrap.Log("  僵尸: " + zs[i]);
                var tdm = GetTdmInstance();
                if (tdm != null && _tdmType != null)
                {
                    var m = _tdmType.GetMethod("IsGameRunning", Type.EmptyTypes);
                    if (m != null) { try { Bootstrap.Log("IsGameRunning=" + m.Invoke(tdm, null)); } catch { } }
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("小推车诊断异常: " + ex.Message); }
        }

        static void CollectMowerStates(Node node, System.Collections.Generic.List<string> lines)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && n2.GetType().Name.StartsWith("TowerDefenseMower"))
                    {
                        var sb = new System.Text.StringBuilder();
                        sb.Append("run=" + FindPropOrFieldVal(n2, "run"));
                        sb.Append(" hitbox=" + FindPropOrFieldVal(n2, "IsHitBoxEnabled"));
                        var cs = n2.GetType().GetMethod("CanStartRun", Type.EmptyTypes);
                        if (cs != null) { try { sb.Append(" canStart=" + cs.Invoke(n2, null)); } catch { } }
                        var mhc = FindPropOrFieldVal(n2, "mowerHitComponent");
                        sb.Append(" hitComp=" + (mhc != null && GodotObject.IsInstanceValid((GodotObject)mhc)));
                        sb.Append(" camp=" + ESP.GetCamp(n2));
                        sb.Append(" X=" + System.Math.Round(n2.GlobalPosition.X, 1));
                        lines.Add(sb.ToString());
                    }
                }
                catch { }
                CollectMowerStates(child, lines);
            }
        }

        static void CollectZombieStates(Node node, System.Collections.Generic.List<string> lines)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && ESP.GetCamp(n2) == "Zombie")
                    {
                        var die = FindPropOrFieldVal(n2, "die");
                        var inst = FindPropOrFieldVal(n2, "instance");
                        var idie = inst != null ? FindPropOrFieldVal(inst, "die") : null;
                        lines.Add("camp=" + ESP.GetCamp(n2) + " die=" + die + "/" + idie + " X=" + System.Math.Round(n2.GlobalPosition.X, 1));
                    }
                }
                catch { }
                CollectZombieStates(child, lines);
            }
        }

        

        static bool _ilAttackLogged;
        static bool _ilScaleLogged;
        static bool _ilBlockLogged;
        static int _ilAttackLogTimer;
        static int _ilScaleLogTimer;
        static int _ilBlockLogTimer;
        static int _attackTick;
        static int _charmTick;
        static int _charmLogTimer;
        static int _fogTimer;
        static int _saveTimer;
        static bool _probeDone;

        static void Probe()
        {
            if (_probeDone) return;
            _probeDone = true;
            
            try { System.IO.File.WriteAllText(@"mod\il_probe.txt", "IL callbacks executed\r\n"); } catch { }
        }

        
        public static double ScaleAttackInterval(object comp, double interval)
        {
            Probe();
            try
            {
                var parent = FindFieldVal(comp, "parent");
                if (parent is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (!_ilAttackLogged)
                    {
                        _ilAttackLogged = true;
                        Bootstrap.Log("IL攻速触发: parent=" + parent.GetType().Name + " camp=" + (camp ?? "null") + " 植物倍率=" + ModSettings.PlantAttackSpeed + " 僵尸倍率=" + ModSettings.ZombieAttackSpeed);
                    }
                    if (camp == "Plant" && ModSettings.PlantAttackSpeed > 0.01f && ModSettings.PlantAttackSpeed != 1.0f)
                        return interval / ModSettings.PlantAttackSpeed;
                    if (camp == "Zombie" && ModSettings.ZombieAttackSpeed > 0.01f && ModSettings.ZombieAttackSpeed != 1.0f)
                        return interval / ModSettings.ZombieAttackSpeed;
                }
                else if (!_ilAttackLogged)
                {
                    _ilAttackLogged = true;
                    Bootstrap.Log("IL攻速: 找不到 parent " + (comp != null ? comp.GetType().Name : "null"));
                }
            }
            catch (System.Exception ex) { if (!_ilAttackLogged) { _ilAttackLogged = true; Bootstrap.Log("IL攻速异常: " + ex.Message); } }
            return interval;
        }

        
        public static float ScaleDamageFloat(object hurtComp, float num)
        {
            Probe();
            try
            {
                var owner = FindFieldVal(hurtComp, "_damageOwner");
                if (owner is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (!_ilScaleLogged)
                    {
                        _ilScaleLogged = true;
                        Bootstrap.Log("IL伤害缩放触发: owner=" + owner.GetType().Name + " camp=" + (camp ?? "null") + " 植物无敌=" + ModSettings.PlantInvincible + " 植物血量=" + ModSettings.PlantHP);
                    }
                    if (camp == "Plant")
                    {
                        if (ModSettings.PlantInvincible) return 0f;
                        
                    }
                    if (camp == "Zombie")
                    {
                        if (ModSettings.ZombieInvincible) return 0f;
                    }
                }
                else if (!_ilScaleLogged)
                {
                    _ilScaleLogged = true;
                    Bootstrap.Log("IL伤害缩放: 找不到 owner " + (hurtComp != null ? hurtComp.GetType().Name : "null"));
                }
            }
            catch (System.Exception ex) { if (!_ilScaleLogged) { _ilScaleLogged = true; Bootstrap.Log("IL伤害缩放异常: " + ex.Message); } }
            return num;
        }

        
        public static bool IsDamageBlocked(object hurtComp)
        {
            Probe();
            try
            {
                var owner = FindFieldVal(hurtComp, "_damageOwner");
                if (owner is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (!_ilBlockLogged)
                    {
                        _ilBlockLogged = true;
                        Bootstrap.Log("IL无敌屏蔽触发: owner=" + owner.GetType().Name + " camp=" + (camp ?? "null"));
                    }
                    if (camp == "Plant" && ModSettings.PlantInvincible) return true;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) return true;
                }
            }
            catch { }
            return false;
        }

        

        
        
        public static bool ShouldSkipCooldownSet(bool value)
        {
            return value && ModSettings.NoCooldown;
        }

        
        
        public static void ForcePacketUsable(object packet)
        {
            try
            {
                if (!ModSettings.NoCooldown && !ModSettings.IgnorePurple) return;
                if (packet == null) return;
                var t = packet.GetType();
                if (ModSettings.NoCooldown)
                {
                    var po = t.GetProperty("coldDownOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (po != null && po.PropertyType == typeof(bool) && (bool)po.GetValue(packet))
                    {
                        
                        var setter = po.GetSetMethod(true);
                        if (setter != null) setter.Invoke(packet, new object[] { false });
                    }
                    var tf = t.GetField("coldDownTimer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (tf != null && tf.FieldType == typeof(double) && (double)tf.GetValue(packet) > 0.0)
                        tf.SetValue(packet, 0.0);
                    var cf = t.GetField("coldDown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (cf != null && cf.FieldType == typeof(double) && (double)cf.GetValue(packet) > 0.0)
                        cf.SetValue(packet, 0.0);
                }
                if (ModSettings.IgnorePurple)
                {
                    
                    
                    
                    
                    var lf = t.GetField("_lock", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (lf != null && lf.FieldType == typeof(bool) && (bool)lf.GetValue(packet))
                        lf.SetValue(packet, false);
                }
            }
            catch { }
        }

        
        
        
        static readonly System.Collections.Generic.HashSet<ulong> _charmedSet = new System.Collections.Generic.HashSet<ulong>();
        static readonly System.Collections.Generic.Dictionary<ulong, float> _charmFacing = new System.Collections.Generic.Dictionary<ulong, float>();   
        static bool _charmDiagLogged;
        static bool _charmCallLogged;
        static int _charmDiagTimer;
        static int _accelDiagTimer;
        static int _asDiagTimer;
        static int _accelCallCount;
        static int _charmStateDiagTimer;
        static string _lastCharmState;
        static System.Type _fireCompType;
        static readonly System.Collections.Generic.Dictionary<ulong, float> _charmLastScaleX = new System.Collections.Generic.Dictionary<ulong, float>();
        static readonly System.Collections.Generic.Dictionary<ulong, Godot.Vector2> _charmLastPos = new System.Collections.Generic.Dictionary<ulong, Godot.Vector2>();
        static int _charmFlipCount;
        static int _charmMoveCount;
        static int _charmJitterCount;
        static int _flipReportTimer;
        static int _conveyorTimer;
        static bool _conveyorLogged;
        static object _convCfgRef;
        static object _convOrigVal;
        static bool _convOrigSet;
        static int _rainTimer;
        static int _forceLvTimer;
        static bool _forceLevelApplied;
        static object _forceLvControlRef;
        static string _forceSceneName;   
        static int _forceRainTimer;
        static int _redLineTimer;
        static bool _redLineLogged;
        static bool _rainLogged;
        static object _rainCfgRef;
        static object _rainOrigVal;
        static bool _rainOrigSet;
        static int _vaseTimer;
        static bool _vaseDone;
        static int _lastVaseCount;
        static int _sbTimer;
        static bool _sbDone;
        static int _lastSbCount;
        static int _sbRetryTimer;   
        static int _rndDiagTimer;

        public static void ApplyCharmPatch(object character)
        {
            Probe();
            try
            {
                
                if (!_charmCallLogged)
                {
                    _charmCallLogged = true;
                    var instT = character != null ? FindFieldVal(character, "instance") : null;
                    Bootstrap.Log("魅惑函数入口: argType=" + (character != null ? character.GetType().Name : "null") + " isNode2D=" + (character is Node2D) + " inst=" + (instT != null ? "ok" : "null") + " 植开关=" + ModSettings.CharmPlant + " 僵开关=" + ModSettings.CharmZombie);
                }
                if (++_charmTick % 10 != 0) return;
                if (!(character is Node2D n2)) return;
                var inst = FindFieldVal(character, "instance");
                if (inst == null || !GodotObject.IsInstanceValid((GodotObject)inst)) return;
                ulong id = ((GodotObject)inst).GetInstanceId();
                bool isPlant = IsTypeOf(n2, "TowerDefensePlant");
                bool isZombie = IsTypeOf(n2, "TowerDefenseZombie");
                
                if (!_charmDiagLogged || ++_charmDiagTimer >= 300)
                {
                    if (_charmDiagTimer >= 300) _charmDiagTimer = 0;
                    _charmDiagLogged = true;
                    Bootstrap.Log("魅惑诊断: type=" + n2.GetType().Name + " isPlant=" + isPlant + " isZombie=" + isZombie + " 植开关=" + ModSettings.CharmPlant + " 僵开关=" + ModSettings.CharmZombie);
                }
                if (!isPlant && !isZombie) return;
                bool wantCharm = (isPlant && ModSettings.CharmPlant) || (isZombie && ModSettings.CharmZombie);
                bool already = _charmedSet.Contains(id);
                if (wantCharm && !already)
                {
                    
                    
                    try
                    {
                        ClearHypnosisImmune(n2);   
                        if (!BuffHas(n2, "Hypnoses")) InvokeHypnoses(n2);
                        
                        SetCharmFlagAndClearTarget(n2);
                        
                        if (IsTypeOf(n2, "TowerDefenseZombie")) SetCampEnum(n2, "PLANT");
                        _charmedSet.Add(id);
                        if (!_charmLogged) { _charmLogged = true; Bootstrap.Log("魅惑已生效(Hypnoses): " + n2.GetType().Name); }
                    }
                    catch { }
                }
                else if (wantCharm && already)
                {
                    
                    try { ClearHypnosisImmune(n2); if (!BuffHas(n2, "Hypnoses")) InvokeHypnoses(n2); SetCharmFlagAndClearTarget(n2); if (IsTypeOf(n2, "TowerDefenseZombie")) SetCampEnum(n2, "PLANT"); } catch { }
                }
                else if (!wantCharm && already)
                {
                    try
                    {
                        if (BuffHas(n2, "Hypnoses")) InvokeHypnoses(n2);   
                        _charmedSet.Remove(id);
                        _charmFacing.Remove(id);
                        Bootstrap.Log("魅惑已还原: " + n2.GetType().Name);
                    }
                    catch { }
                }
            }
            catch (System.Exception ex) { if (!_charmLogged) { _charmLogged = true; Bootstrap.Log("魅惑异常: " + ex.Message); } }
        }

        
        static bool IsTypeOf(Node2D n, string typeName)
        {
            try
            {
                var target = FindType(typeName);
                if (target == null) return false;
                return target.IsAssignableFrom(n.GetType());
            }
            catch { return false; }
        }

        
        static bool SetCampEnum(Node2D n, string enumName)
        {
            try
            {
                var t = n.GetType();
                var campProp = t.GetProperty("camp", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (campProp == null) return false;
                var cur = campProp.GetValue(n);
                object target;
                try { target = Enum.Parse(campProp.PropertyType, enumName); }
                catch { return false; }
                if (cur.Equals(target)) return true;
                var setter = campProp.GetSetMethod(true);
                if (setter == null) return false;
                setter.Invoke(n, new object[] { target });
                return true;
            }
            catch { return false; }
        }

        
        static System.Reflection.FieldInfo FindFieldInfo(object obj, string name)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (f != null) return f;
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        
        
        static void ClearHypnosisImmune(Node2D n)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst == null) return;
                var uf = FindFieldInfo(inst, "unUseBuffFlags");
                if (uf == null || uf.FieldType != typeof(int)) return;
                int flags = (int)uf.GetValue(inst);
                if ((flags & 8) != 0)
                {
                    uf.SetValue(inst, flags & ~8);
                    if (!_charmImmuneLogged) { _charmImmuneLogged = true; Bootstrap.Log("魅惑: 清除免疫位 unUseBuffFlags " + flags + "->" + (flags & ~8) + " " + n.GetType().Name); }
                }
            }
            catch { }
        }

        
        static void SetCharmFlagAndClearTarget(Node2D n)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst != null && GodotObject.IsInstanceValid((GodotObject)inst))
                {
                    var t = inst.GetType();
                    var hf = t.GetField("hypnoses", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (hf != null && hf.FieldType == typeof(bool)) hf.SetValue(inst, true);
                }
                var comp = FindFieldVal(n, "attackComponent");
                if (comp == null) comp = FindFieldVal(n, "_attackComponent");
                if (comp != null)
                {
                    var ct = comp.GetType();
                    var tf = ct.GetField("target", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (tf != null) tf.SetValue(comp, null);
                }
            }
            catch { }
        }

        
        static void ApplyCannonNoCooldown(Node root)
        {
            int count = 0;
            var tree = root.GetTree();
            Node start = tree != null && tree.Root != null ? tree.Root : root;
            CannonWalk(start, ref count);
            if (++_cannonLogTimer >= 120) { _cannonLogTimer = 0; Bootstrap.Log("炮类无冷却: 炮=" + count); }
        }

        static void CannonWalk(Node node, ref int count)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (TrySetCannonCooldown(child)) count++;
                }
                catch { }
                CannonWalk(child, ref count);
            }
        }

        static bool TrySetCannonCooldown(object obj)
        {
            try
            {
                var t = obj.GetType();
                var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                
                
                
                
                
                var cc = FindFieldVal(obj, "_cannonComponent");
                if (cc == null) cc = FindFieldVal(obj, "cannonComponent");
                if (cc == null)
                {
                    var cm0 = FindFieldVal(obj, "componentManager");
                    if (cm0 != null) cc = FindComponentByTypeName(cm0, "CannonComponent");
                }
                if (cc == null) return false;
                if (cc is GodotObject g0 && !GodotObject.IsInstanceValid(g0)) return false;
                var ct = cc.GetType();
                var rem = ct.GetField("_restTimerRemaining", bf);
                if (rem != null && rem.FieldType == typeof(double)) rem.SetValue(cc, 0.0);
                var prem = ct.GetField("_pausedRestTimerRemaining", bf);
                if (prem != null && prem.FieldType == typeof(double)) prem.SetValue(cc, 0.0);
                return true;
            }
            catch { }
            return false;
        }

        
        static void ApplyIgnoreHouse(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                HouseWalk(start);
            }
            catch { }
        }

        static void HouseWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name.Contains("ZombieWon"))
                        TryResetFailPresentation(child);
                }
                catch { }
                HouseWalk(child);
            }
        }

        static void TryResetFailPresentation(object won)
        {
            try
            {
                var t = won.GetType();
                var f = t.GetField("_failurePresentationStarted", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f == null || f.FieldType != typeof(bool)) return;
                if (!(bool)f.GetValue(won)) return;
                f.SetValue(won, false);
                var sp = t.GetField("_sprite", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (sp != null && sp.GetValue(won) is GodotObject s) s.Set("visible", false);
                var cr = t.GetField("_colorRect", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cr != null && cr.GetValue(won) is GodotObject c)
                {
                    var m = c.Get("modulate");
                    if (m.VariantType == Variant.Type.Color) c.Set("modulate", new Color(m.AsColor().R, m.AsColor().G, m.AsColor().B, 0f));
                }
                try { if (won is Node wonNode) CloseFailDialogs(wonNode.GetTree()); } catch { }
                if (!_houseLogged) { _houseLogged = true; Bootstrap.Log("无视进家: 已拦截失败流程"); }
            }
            catch { }
        }

        static void CloseFailDialogs(SceneTree tree)
        {
            if (tree == null || tree.Root == null) return;
            foreach (var n in tree.Root.GetChildren(true))
            {
                try
                {
                    if (n is Node nd && nd.GetType().Name.Contains("DialogBoxBattleFail") && GodotObject.IsInstanceValid(nd))
                    {
                        nd.Set("visible", false);
                        nd.QueueFree();
                    }
                }
                catch { }
            }
        }

        
        
        
        
        static void ApplyIgnoreWarningLine(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                WarningLineFeatureWalk(start);
            }
            catch { }
        }

        static void WarningLineFeatureWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    
                    if (child.GetType().Name == "WarningLine")
                    {
                        var t = child.GetType();
                        var ff = t.GetField("feature", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        var feat = ff?.GetValue(child);
                        if (feat != null)
                        {
                            var ft = feat.GetType();
                            var f = ft.GetField("_triggered", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (f != null && f.FieldType == typeof(bool) && !(bool)f.GetValue(feat))
                            {
                                f.SetValue(feat, true);
                                if (!_warningLineLogged) { _warningLineLogged = true; Bootstrap.Log("无视警戒线: 已预置 _triggered (feature=" + ft.Name + ")"); }
                            }
                        }
                        
                        try
                        {
                            if (ModSettings.IgnoreWarningLine) child.Set("process_mode", 3);   
                        }
                        catch { }
                    }
                }
                catch { }
                WarningLineFeatureWalk(child);
            }
        }

        
        static void ApplyForceRainRuntime(Node root)
        {
            try
            {
                var ids = GetPacketIds(true);
                if (ids.Count == 0) { Bootstrap.Log("强制种子雨: 无植物卡池"); return; }
                var id = ids[_bulletRand.Next(ids.Count)];
                var grid = new Vector2I(GD.RandRange(1, 9), GD.RandRange(1, 5));
                bool ok = SpawnPacketToScene(id, grid);
                Bootstrap.Log("强制种子雨: " + (ok ? "掉落 " : "失败 ") + id + " @" + grid);
            }
            catch (System.Exception ex) { Bootstrap.Log("强制种子雨异常: " + ex.Message); }
        }

        
        
        
        
        static void ApplyForceLevelFeatures(Node root)
        {
            try
            {
                if (_forceLevelApplied) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                object control = null;
                try
                {
                    var cp = _tdmType.GetProperty("CurrentControl", BindingFlags.Public | BindingFlags.Static);
                    if (cp != null) control = cp.GetValue(null);
                }
                catch { }
                if (control == null) return;   
                
                if (!ReferenceEquals(_forceLvControlRef, control)) { _forceLvControlRef = control; _forceLevelApplied = false; }
                
                try
                {
                    var cs = root != null && root.GetTree() != null ? root.GetTree().CurrentScene : null;
                    string csn = cs != null && GodotObject.IsInstanceValid(cs) ? cs.GetType().Name : "";
                    if (csn.Length > 0 && csn != _forceSceneName)
                    {
                        _forceSceneName = csn;
                        _forceLevelApplied = false;
                    }
                }
                catch { }
                var ct = control.GetType();
                var readyF = ct.GetField("_battleGraphReady", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (readyF == null) return;
                bool ready = (bool)readyF.GetValue(control);
                if (ready) return;   
                var lc = FindPropOrFieldVal(control, "levelConfig");
                if (lc == null) return;
                var fd = FindPropOrFieldVal(lc, "featureData");
                if (!(fd is System.Collections.IDictionary fdDict)) return;
                bool isOld = lc.GetType().Name == "TowerDefenseLevelConfig";

                
                if (ModSettings.ForceFog && !fdDict.Contains("Fog"))
                {
                    object fogMgr = null;
                    try
                    {
                        var ft = FindType("TowerDefenseLevelFogManagerConfig");
                        if (ft != null) fogMgr = Activator.CreateInstance(ft);
                    }
                    catch { }
                    var fogData = new Godot.Collections.Dictionary();
                    fogData["Open"] = true; fogData["BeginColumn"] = 5; fogData["ExtraColumns"] = 10;
                    fogData["BlowReturnDelay"] = 25.0; fogData["BlowDistance"] = 1400.0;
                    fogData["BlowDuration"] = 1.5; fogData["ReturnDuration"] = 3.0;
                    fogData["EntryDuration"] = 3.0; fogData["EntryStartX"] = 1350.0;
                    if (fogMgr != null)
                    {
                        TrySetField(fogMgr, "open", true);
                        TrySetField(fogMgr, "beginColumn", 5);
                        TrySetField(fogMgr, "extraColumns", 10);
                        
                        if (isOld) TrySetField(lc, "fogManager", fogMgr);
                        
                        try
                        {
                            var ex = fogMgr.GetType().GetMethod("Export", Type.EmptyTypes);
                            if (ex != null) fdDict["Fog"] = ex.Invoke(fogMgr, null);
                            else fdDict["Fog"] = fogData;
                        }
                        catch { fdDict["Fog"] = fogData; }
                    }
                    else
                    {
                        fdDict["Fog"] = fogData;
                    }
                    Bootstrap.Log("强制迷雾: 已注入 Fog featureData");
                }

                
                if (ModSettings.CanChooseAll)
                {
                    
                    fdDict.Remove("ConveyorBelt");
                    fdDict.Remove("RainMode");
                    if (isOld)
                    {
                        var pm = FindFieldRec(lc.GetType(), "_packetBankMethod");
                        if (pm != null)
                        {
                            try { pm.SetValue(lc, Enum.Parse(pm.FieldType, "CHOOSE")); } catch { }
                        }
                    }
                    if (!fdDict.Contains("SeedBank"))
                    {
                        var sbData = new Godot.Collections.Dictionary();
                        sbData["Method"] = "CHOOSE";
                        sbData["PlantColumn"] = false;
                        sbData["ColdDownStart"] = true;
                        sbData["ColdDownUse"] = true;
                        var pkt = new Godot.Collections.Array();
                        foreach (var id in GetPacketIds(true))
                        {
                            var d = new Godot.Collections.Dictionary();
                            d["Name"] = id;
                            pkt.Add(d);
                        }
                        sbData["Packet"] = pkt;
                        fdDict["SeedBank"] = sbData;
                        var pbData = new Godot.Collections.Dictionary();
                        pbData["PacketBankName"] = "";
                        fdDict["PacketBank"] = pbData;
                        Bootstrap.Log("强制选卡: 已注入 SeedBank/PacketBank featureData（" + pkt.Count + " 张）");
                    }
                }

                
                
                
                
                if (ModSettings.GloveMode)
                {
                    if (!fdDict.Contains("Glove"))
                    {
                        fdDict["Glove"] = new Godot.Collections.Dictionary();
                        Bootstrap.Log("强制手套: 已注入 Glove featureData（原生手套）");
                    }
                    
                    try
                    {
                        var gsmType = FindType("GameSaveManager");
                        var gsm = gsmType?.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                        if (gsm != null && gsmType != null)
                        {
                            var setFeat = gsmType.GetMethod("SetFeatureValue", new Type[] { typeof(string), typeof(Godot.Variant) });
                            if (setFeat != null)
                            {
                                setFeat.Invoke(gsm, new object[] { "Glove", Godot.Variant.From(1) });
                                Bootstrap.Log("强制手套: 已写存档 SetFeatureValue(Glove)=1");
                            }
                        }
                    }
                    catch { }
                }

                _forceLevelApplied = true;
            }
            catch (System.Exception ex) { Bootstrap.Log("强制关卡功能异常: " + ex.Message); }
        }

        
        
        
        static void ApplyIgnoreRedLine(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                RedLineWalk(start);
                
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;
                try
                {
                    var mf = _tdmType.GetMethod("GetMapFeature", Type.EmptyTypes);
                    object mapFeat = mf != null ? mf.Invoke(tdm, null) : null;
                    if (mapFeat != null)
                    {
                        var sf = FindFieldRec(mapFeat.GetType(), "stripeRow");
                        if (sf != null && sf.FieldType == typeof(int))
                        {
                            int cur = (int)sf.GetValue(mapFeat);
                            if (cur != -1)
                            {
                                sf.SetValue(mapFeat, -1);
                                if (!_redLineLogged) { _redLineLogged = true; Bootstrap.Log("无视红线: stripeRow " + cur + " → -1（两边可种）"); }
                            }
                        }
                    }
                }
                catch { }
            }
            catch { }
        }

        static void RedLineWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name == "WarningLine")
                    {
                        try { child.Set("process_mode", 3); } catch { }   
                    }
                }
                catch { }
                RedLineWalk(child);
            }
        }

        
        static System.Reflection.FieldInfo FindFieldRec(System.Type t, string name)
        {
            while (t != null && t != typeof(object))
            {
                var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null) return f;
                t = t.BaseType;
            }
            return null;
        }

        
        static void TrySetField(object obj, string name, object val)
        {
            try
            {
                var f = FindFieldRec(obj.GetType(), name);
                if (f != null) f.SetValue(obj, val);
            }
            catch { }
        }

        
        
        static bool _squashDiag;
        static void ApplyPlantSquash(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                
                if (_squashCache.Count == 0 || ++_squashRefreshTimer >= 30)
                {
                    _squashRefreshTimer = 0;
                    _squashCache.Clear();
                    var tree = root.GetTree();
                    Node start = tree != null && tree.Root != null ? tree.Root : root;
                    CollectSquashRoles(start);
                    if (!_squashDiag)
                    {
                        _squashDiag = true;
                        int p = 0, z = 0;
                        foreach (var n in _squashCache)
                        {
                            try { if (ESP.GetCamp(n) == "Zombie") z++; else p++; } catch { }
                        }
                        Bootstrap.Log("Q弹/果冻: 角色缓存 植物=" + p + " 僵尸=" + z + " 果冻=" + ModSettings.JellyMode + " 缓存总数=" + _squashCache.Count);
                    }
                }
                ulong frame = Engine.GetProcessFrames();
                bool jelly = ModSettings.JellyMode;
                
                float period = jelly ? 12 : 30;
                float ph = (float)((frame % period) / (double)period) * Mathf.Pi * 2f;
                float sy = 1f - 0.5f * Mathf.Sin(ph);
                for (int i = 0; i < _squashCache.Count; i++)
                {
                    var n2 = _squashCache[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2))
                    {
                        _squashCache.RemoveAt(i); i--; continue;
                    }
                    if (jelly)
                    {
                        
                        float sx = 1f + 0.35f * Mathf.Sin(ph * 2f);
                        n2.Scale = new Vector2(sx, sy);
                    }
                    else
                    {
                        n2.Scale = new Vector2(n2.Scale.X, sy);   
                    }
                }
            }
            catch { }
        }

        static void CollectSquashRoles(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        var camp = ESP.GetCamp(n2);
                        if (camp == "Plant" || camp == "Zombie")
                            _squashCache.Add(n2);
                    }
                }
                catch { }
                CollectSquashRoles(child);
            }
        }

        
        
        public static void AccelerateTimer(object comp, double delta)
        {
            Probe();
            try
            {
                
                if (++_accelCallCount >= 120)
                {
                    _accelCallCount = 0;
                    Bootstrap.Log("加速调用: comp=" + (comp != null ? comp.GetType().Name : "null") + " 植物=" + ModSettings.PlantAttackSpeed + " 僵尸=" + ModSettings.ZombieAttackSpeed);
                }
                var parent = FindFieldVal(comp, "parent");
                if (parent is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    
                    
                    double mult;
                    if (camp == "Plant") mult = ModSettings.PlantAttackSpeed;
                    else if (camp == "Zombie") mult = ModSettings.ZombieAttackSpeed;
                    else return;
                    if (mult > 0.01 && Math.Abs(mult - 1.0) > 0.001)
                    {
                        double t = GetFieldVal(comp, "timer");
                        if (t > 0.0)
                        {
                            double nt = t - delta * (mult - 1.0);
                            SetFieldVal(comp, "timer", nt);
                            if (++_accelDiagTimer >= 120)
                            {
                                _accelDiagTimer = 0;
                                Bootstrap.Log("加速执行: " + parent.GetType().Name + " camp=" + (camp ?? "null") + " timer=" + t.ToString("0.00") + "->" + nt.ToString("0.00") + " mult=" + mult);
                            }
                        }
                        else if (++_accelDiagTimer >= 120)
                        {
                            _accelDiagTimer = 0;
                            string finfo = "notfound";
                            try { var fi = comp.GetType().GetField("timer", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); if (fi != null) finfo = "found type=" + fi.FieldType.Name + " val=" + fi.GetValue(comp); } catch (System.Exception ex) { finfo = "err:" + ex.Message; }
                            Bootstrap.Log("加速失败: timer=" + t + " field=" + finfo + " comp=" + comp.GetType().Name);
                        }
                    }
                    if (!_ilAttackLogged || ++_ilAttackLogTimer >= 120)
                    {
                        if (_ilAttackLogTimer >= 120) _ilAttackLogTimer = 0;
                        _ilAttackLogged = true;
                        Bootstrap.Log("IL攻速触发: parent=" + parent.GetType().Name + " camp=" + (camp ?? "null") + " 植物=" + ModSettings.PlantAttackSpeed + " 僵尸=" + ModSettings.ZombieAttackSpeed);
                    }
                }
            }
            catch { }
        }

        
        
        
        
        public static void AccelerateFireTimer(object comp, double delta)
        {
            try
            {
                if (comp == null) return;
                float mult = ModSettings.PlantAttackSpeed;
                if (mult <= 0.01f || Math.Abs(mult - 1.0f) < 0.001f) return;
                var t = comp.GetType();
                var fi = t.GetField("timer", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (fi == null) return;
                bool isFloat = fi.FieldType == typeof(float);
                double cur = isFloat ? (float)fi.GetValue(comp) : (double)fi.GetValue(comp);
                if (cur <= 0.0) return;
                double nt = cur - delta * (mult - 1.0);
                fi.SetValue(comp, isFloat ? (object)(float)nt : (object)nt);
            }
            catch { }
        }

        
        
        
        
        public static void CannonNoCooldownTick(object comp)
        {
            try
            {
                if (!ModSettings.CannonNoCooldown || comp == null) return;
                var t = comp.GetType();
                var bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var rem = t.GetField("_restTimerRemaining", bf);
                if (rem != null && rem.FieldType == typeof(double)) rem.SetValue(comp, 0.0);
                var prem = t.GetField("_pausedRestTimerRemaining", bf);
                if (prem != null && prem.FieldType == typeof(double)) prem.SetValue(comp, 0.0);
            }
            catch { }
        }

        
        public static void ApplyAttackSpeedPatch(object comp)
        {
            Probe();
            try
            {
                if (++_attackTick % 3 != 0) return;   
                var parent = FindFieldVal(comp, "parent");
                if (parent is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Plant" && ModSettings.PlantAttackSpeed > 0.01f && ModSettings.PlantAttackSpeed != 1.0f)
                    {
                        double baseV = GetFieldVal(comp, "attackIntervalBase");
                        if (baseV <= 0.0) baseV = 1.5;
                        SetFieldVal(comp, "attackInterval", baseV / ModSettings.PlantAttackSpeed);
                    }
                    if (camp == "Zombie" && ModSettings.ZombieAttackSpeed > 0.01f && ModSettings.ZombieAttackSpeed != 1.0f)
                    {
                        double baseV = GetFieldVal(comp, "attackIntervalBase");
                        if (baseV <= 0.0) baseV = 1.5;
                        SetFieldVal(comp, "attackInterval", baseV / ModSettings.ZombieAttackSpeed);
                    }
                    if (!_ilAttackLogged || ++_ilAttackLogTimer >= 120)
                    {
                        if (_ilAttackLogTimer >= 120) _ilAttackLogTimer = 0;
                        _ilAttackLogged = true;
                        Bootstrap.Log("IL攻速触发: parent=" + parent.GetType().Name + " camp=" + (camp ?? "null") + " 植物=" + ModSettings.PlantAttackSpeed + " 僵尸=" + ModSettings.ZombieAttackSpeed);
                    }
                }
                else if (!_ilAttackLogged)
                {
                    _ilAttackLogged = true;
                    Bootstrap.Log("IL攻速: 找不到 parent " + (comp != null ? comp.GetType().Name : "null"));
                }
            }
            catch (System.Exception ex) { if (!_ilAttackLogged) { _ilAttackLogged = true; Bootstrap.Log("IL攻速异常: " + ex.Message); } }
        }

        
        public static double ScaleDamageInstance(object inst, double num)
        {
            Probe();
            double result = num;
            try
            {
                var character = FindFieldVal(inst, "character");
                if (character is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    
                    if (camp == "Plant" && ModSettings.PlantInvincible) result = 0.0;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) result = 0.0;
                    if (!_ilScaleLogged || ++_ilScaleLogTimer >= 120)
                    {
                        if (_ilScaleLogTimer >= 120) _ilScaleLogTimer = 0;
                        _ilScaleLogged = true;
                        Bootstrap.Log("IL伤害缩放: camp=" + (camp ?? "null") + " 伤=" + num + "->" + result + " 植无敌=" + ModSettings.PlantInvincible + " 植血=" + ModSettings.PlantHP + " 僵无敌=" + ModSettings.ZombieInvincible + " 僵血=" + ModSettings.ZombieHP);
                    }
                }
            }
            catch (System.Exception ex) { if (!_ilScaleLogged) { _ilScaleLogged = true; Bootstrap.Log("IL伤害缩放异常: " + ex.Message); } }
            return result;
        }

        
        public static bool IsDamageBlockedInstance(object inst)
        {
            Probe();
            try
            {
                var character = FindFieldVal(inst, "character");
                if (character is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Plant" && ModSettings.PlantInvincible) return true;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) return true;
                    if (!_ilBlockLogged || ++_ilBlockLogTimer >= 120)
                    {
                        if (_ilBlockLogTimer >= 120) _ilBlockLogTimer = 0;
                        _ilBlockLogged = true;
                        Bootstrap.Log("IL无敌屏蔽: camp=" + (camp ?? "null") + " 植无敌=" + ModSettings.PlantInvincible + " 僵无敌=" + ModSettings.ZombieInvincible + " -> " + ((camp == "Plant" && ModSettings.PlantInvincible) || (camp == "Zombie" && ModSettings.ZombieInvincible)));
                    }
                }
            }
            catch { }
            return false;
        }

        static double GetFieldVal(object o, string name)
        {
            try
            {
                var t = o.GetType();
                while (t != null)
                {
                    var fi = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (fi != null) return (double)fi.GetValue(o);
                    t = t.BaseType;
                }
            }
            catch { }
            return 0.0;
        }

        static void SetFieldVal(object o, string name, double val)
        {
            try
            {
                var t = o.GetType();
                while (t != null)
                {
                    var fi = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (fi != null) { fi.SetValue(o, val); return; }
                    t = t.BaseType;
                }
            }
            catch { }
        }


        

        
        public static Type NetFindType(string name) { return FindType(name); }

        
        public static Node NetTreeRoot() { try { return GetTreeRoot(); } catch { return null; } }

        
        
        public static Node NetCharacterNode()
        {
            try
            {
                if (_tdmType == null) return null;
                var m = _tdmType.GetMethod("GetCharacterNode", Type.EmptyTypes);
                return m != null ? m.Invoke(null, null) as Node : null;
            }
            catch { return null; }
        }

        
        
        
        
        public static Node NetBattleControlNode()
        {
            try
            {
                
                
                
                
                var root = GetTreeRoot();
                if (root == null) return null;
                return FindNodeByTypeName(root, "TowerDefenseControlNew");
            }
            catch { return null; }
        }

        
        public static int NetMapGridNumX()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return 0;
                var m = tdm.GetType().GetMethod("GetMapGridNum", Type.EmptyTypes);
                if (m != null && m.Invoke(tdm, null) is Vector2I n) return n.X;
            }
            catch { }
            return 0;
        }

        
        
        
        public static int NetKillMowerNodes()
        {
            int n = 0;
            try
            {
                var root = GetTreeRoot();
                if (root == null) return 0;
                n = KillMowerWalk(root, 0);
            }
            catch { }
            return n;
        }

        static int KillMowerWalk(Node node, int depth)
        {
            int n = 0;
            if (node == null || depth > 14) return 0;
            try
            {
                var kids = node.GetChildren(true);
                for (int i = 0; i < kids.Count; i++)
                {
                    var c = kids[i];
                    if (c == null) continue;
                    string tn = c.GetType().Name;
                    if (tn.StartsWith("TowerDefenseMower", StringComparison.Ordinal))
                    {
                        try { c.QueueFree(); n++; } catch { }
                        continue;   
                    }
                    n += KillMowerWalk(c, depth + 1);
                }
            }
            catch { }
            return n;
        }

        
        public static object NetGetFeature(string name)
        {
            try
            {
                var ctrl = NetBattleControlNode();
                if (ctrl == null) return null;

                
                var fd = FindFieldInfo(ctrl, "featureDictionary");
                var v = fd != null ? fd.GetValue(ctrl) : null;
                if (v is System.Collections.IDictionary dict)
                {
                    foreach (System.Collections.DictionaryEntry e in dict)
                    {
                        object val = e.Value;
                        if (val == null) continue;
                        string k = e.Key as string ?? (e.Key != null ? e.Key.ToString() : "");
                        if (k.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return val;
                        if (val.GetType().Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return val;
                    }
                }

                
                
                
                var ms = ctrl.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < ms.Length; i++)
                {
                    string nm = ms[i].Name;
                    if (nm != "GetFeature" && !nm.EndsWith(".GetFeature", StringComparison.Ordinal)) continue;
                    var ps = ms[i].GetParameters();
                    if (ps.Length != 1) continue;
                    object arg = ps[0].ParameterType == typeof(string) ? (object)name : new Godot.StringName(name);
                    try { var r = ms[i].Invoke(ctrl, new object[] { arg }); if (r != null) return r; } catch { }
                }
            }
            catch { }
            return null;
        }

        
        
        
        
        
        
        
        
        
        
        
        public static bool PvpAddWarningColumn(int column, out string err)
        {
            err = "";
            try
            {
                object warn = NetGetFeature("WarningLine");
                if (warn == null) { err = "拿不到 WarningLine feature"; return false; }
                var m = warn.GetType().GetMethod("AddWarningColumn", new Type[] { typeof(int) });
                if (m == null) { err = "找不到 AddWarningColumn"; return false; }
                m.Invoke(warn, new object[] { column });
                PvpWriteField(warn, "_triggered", true);
                _pvpWarnFeature = warn;
                return true;
            }
            catch (Exception ex) { err = ex.GetType().Name + " " + ex.Message; return false; }
        }

        
        public static void PvpKeepWarningLineInert()
        {
            try { if (_pvpWarnFeature != null) PvpWriteField(_pvpWarnFeature, "_triggered", true); }
            catch { }
        }

        
        public static bool PvpRemoveAllMowers(out string err)
        {
            err = "";
            try
            {
                var t = FindType("CommandManager");
                if (t == null) { err = "找不到 CommandManager"; return false; }
                object inst = null;
                var p = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (p != null) inst = p.GetValue(null);
                if (inst == null)
                {
                    var f = t.GetField("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    if (f != null) inst = f.GetValue(null);
                }
                if (inst == null) { err = "CommandManager.Instance 为空"; return false; }
                var m = t.GetMethod("RemoveAllMowers", Type.EmptyTypes);
                if (m == null) { err = "找不到 RemoveAllMowers"; return false; }
                m.Invoke(inst, null);
                return true;
            }
            catch (Exception ex) { err = ex.GetType().Name + " " + ex.Message; return false; }
        }

        
        
        
        
        
        
        
        
        
        
        
        
        
        public static bool ShouldForceIzMMode()
        {
            try
            {
                if (NetPvp.Active && NetSession.MyFaction == NetFaction.Zombie)
                {
                    if (!_izmForcedLogged)
                    {
                        _izmForcedLogged = true;
                        Bootstrap.Log("对战：已让僵尸方处于 IZM 模式（卡槽会走 CategoryChoose(\"Zombie\")）");
                        Bootstrap.FlushLog();
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }

        public static void PvpFillZombieTray()
        {
            try
            {
                if (!PvpCardExperiment) return;
                PvpFillZombieTrayV3();
                return;
                if (!NetPvp.Active || NetSession.MyFaction != NetFaction.Zombie) return;
                if (_pvpTrayDone) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;

                var gm = _tdmType.GetMethod("GetPacketBankFeature", Type.EmptyTypes);
                if (gm == null) { _pvpTrayDone = true; Bootstrap.Log("卡槽: 找不到 GetPacketBankFeature"); Bootstrap.FlushLog(); return; }
                object bank = gm.Invoke(tdm, null);
                if (bank == null) return;   

                var bt = bank.GetType();
                var ids = NetPvp.ZombieTrayIds();
                var arr = new Godot.Collections.Array();
                for (int i = 0; i < ids.Count; i++)
                {
                    var cc = GetConfig(ids[i]);
                    
                    if (cc is Godot.GodotObject go) arr.Add(go);
                }
                if (arr.Count == 0) { _pvpTrayDone = true; Bootstrap.Log("卡槽: 僵尸卡配置全为空"); Bootstrap.FlushLog(); return; }

                
                try { bt.GetMethod("PacketBankInit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(bank, null); } catch { }

                var plc = bt.GetMethod("PacketListChoose", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (plc != null)
                {
                    plc.Invoke(bank, new object[] { arr });
                    _pvpTrayDone = true;
                    Bootstrap.Log("对战：已用 PacketListChoose 把 " + arr.Count + " 张僵尸卡交给卡槽（" + bt.Name + "）");
                    Bootstrap.FlushLog();
                    return;
                }

                
                var svp = bt.GetMethod("SetVirtualizedPackets", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (svp == null) { _pvpTrayDone = true; Bootstrap.Log("卡槽: " + bt.Name + " 上既没有 PacketListChoose 也没有 SetVirtualizedPackets"); Bootstrap.FlushLog(); return; }
                svp.Invoke(bank, new object[] { arr });
                _pvpTrayDone = true;
                Bootstrap.Log("对战：已把 " + arr.Count + " 张僵尸卡灌入卡槽（退化路径 SetVirtualizedPackets）");
                Bootstrap.FlushLog();
            }
            catch (Exception ex) { _pvpTrayDone = true; Bootstrap.Log("卡槽异常: " + ex.GetType().Name + " " + ex.Message); Bootstrap.FlushLog(); }
        }

        public static void PvpFillZombieTrayV3()
        {
            try
            {
                if (NetPvp.Active == false || NetSession.MyFaction != NetFaction.Zombie) return;
                if (_pvpTrayV3Done) return;
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return;

                var gm = _tdmType.GetMethod("GetPacketBankFeature", Type.EmptyTypes);
                if (gm == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 找不到 GetPacketBankFeature"); Bootstrap.FlushLog(); return; }
                object bank = gm.Invoke(tdm, null);
                if (bank == null) return;   
                var bt = bank.GetType();

                
                object seed = null;
                try
                {
                    
                    
                    seed = NetGetFeature("SeedBank");
                    if (seed == null)
                    {
                        var gfm = bt.GetMethod("GetFeature");
                        if (gfm != null)
                        {
                            var ps2 = gfm.GetParameters();
                            if (ps2.Length == 1)
                            {
                                object a2 = ps2[0].ParameterType == typeof(string) ? (object)"SeedBank" : new Godot.StringName("SeedBank");
                                seed = gfm.Invoke(bank, new object[] { a2 });
                            }
                        }
                    }
                }
                catch (Exception ex) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 取 SeedBank 异常 " + ex.Message); Bootstrap.FlushLog(); return; }
                if (seed == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 拿不到 SeedBank feature"); Bootstrap.FlushLog(); return; }

                object scfg = PvpReadField(seed, "config");
                if (scfg == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: SeedBank.config 为空"); Bootstrap.FlushLog(); return; }

                
                string bankName = PvpBestZombieBankName();
                if (string.IsNullOrEmpty(bankName)) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 找不到含僵尸卡的卡包"); Bootstrap.FlushLog(); return; }

                
                
                
                
                object fcfg = PvpReadField(bank, "config");
                if (fcfg == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 拿不到 PacketBank.config"); Bootstrap.FlushLog(); return; }
                string oldName = PvpReadField(fcfg, "packetBankType") as string;
                if (!PvpWriteField(fcfg, "packetBankType", bankName))
                {
                    _pvpTrayV3Done = true;
                    Bootstrap.Log("卡槽V3: packetBankType 写入失败（类型=" + fcfg.GetType().Name + "）");
                    Bootstrap.FlushLog();
                    return;
                }

                
                
                var pbi = bt.GetMethod("PacketBankInit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (pbi == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 找不到 PacketBankInit"); Bootstrap.FlushLog(); return; }
                pbi.Invoke(bank, null);

                
                try
                {
                    var gbd = _tdmType.GetMethod("GetPacketBankData", new Type[] { typeof(string) });
                    var data = gbd != null ? gbd.Invoke(null, new object[] { bankName }) : null;
                    if (data != null)
                    {
                        var spd = bt.GetMethod("SetPacketBankData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (spd != null) spd.Invoke(bank, new object[] { data });
                    }
                    var cc = bt.GetMethod("CategoryChoose", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (cc != null)
                    {
                        var p0 = cc.GetParameters()[0].ParameterType;
                        object cat = p0 == typeof(string) ? (object)"Zombie" : new Godot.StringName("Zombie");
                        cc.Invoke(bank, new object[] { cat, true });
                    }
                }
                catch { }

                _pvpTrayV3Done = true;
                Bootstrap.Log("对战V3：packetBankType " + oldName + " → " + bankName + "，已 PacketBankInit + SetPacketBankData + CategoryChoose(Zombie)");
                Bootstrap.FlushLog();
            }
            catch (Exception ex) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3异常: " + ex.GetType().Name + " " + ex.Message); Bootstrap.FlushLog(); }
        }

        
        
        
        
        
        
        
        
        static bool PvpFillEntryArray(object owner, string objField, string objField2, string arrField, string[] names, out string err)
        {
            err = "";
            try
            {
                object target = owner;
                
                var of = FindFieldInfo(owner, objField) ?? FindFieldInfo(owner, objField2);
                if (of == null) { err = "找不到字段 " + objField + "/" + objField2; return false; }
                if (!of.FieldType.IsArray)
                {
                    target = of.GetValue(owner);
                    if (target == null) { err = objField + " 为空"; return false; }
                    var af = FindFieldInfo(target, arrField) ?? FindFieldInfo(target, arrField.Substring(0, 1).ToUpperInvariant() + arrField.Substring(1));
                    if (af == null) { err = "找不到 " + of.FieldType.Name + "." + arrField; return false; }
                    of = af;
                }
                if (!of.FieldType.IsArray) { err = of.Name + " 不是数组（" + of.FieldType.Name + "）"; return false; }

                var elem = of.FieldType.GetElementType();
                var arr = System.Array.CreateInstance(elem, names.Length);
                int n = 0;
                for (int i = 0; i < names.Length; i++)
                {
                    object item = null;
                    try { item = Activator.CreateInstance(elem); } catch { }
                    if (item == null) continue;
                    bool set = PvpWriteField(item, "Name", names[i]);
                    if (!set) set = PvpWriteField(item, "PacketName", names[i]);
                    if (!set) continue;
                    arr.SetValue(item, n++);
                }
                if (n == 0) { err = elem.Name + " 上没有 Name/PacketName 字段"; return false; }
                if (n != arr.Length) { var t2 = System.Array.CreateInstance(elem, n); System.Array.Copy(arr, t2, n); arr = t2; }
                of.SetValue(target, arr);
                return true;
            }
            catch (Exception ex) { err = ex.GetType().Name + " " + ex.Message; return false; }
        }

        
        
        public static string PvpBestZombieBankName()
        {
            if (_pvpBestBankTried) return _pvpBestBank;
            try
            {
                if (_tdmType == null) return null;
                var gbd = _tdmType.GetMethod("GetPacketBankData", new Type[] { typeof(string) });
                if (gbd == null) return null;
                var rmType = FindType("ResourceManager");
                if (rmType == null) return null;
                var fld = rmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                object rm = fld != null ? fld.GetValue(null) : null;
                if (rm == null) { var p = rmType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static); if (p != null) rm = p.GetValue(null); }
                if (rm == null) return null;
                var bp = rm.GetType().GetProperty("TOWERDEFENSE_PACKETBANKS", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (bp == null) return null;
                if (!(bp.GetValue(rm) is System.Collections.IDictionary banks)) return null;

                int best = 0;
                foreach (var k in banks.Keys)
                {
                    try
                    {
                        string name = k as string ?? k.ToString();
                        var d = gbd.Invoke(null, new object[] { name });
                        if (d == null) continue;
                        var zl = d.GetType().GetMethod("GetZombieList", Type.EmptyTypes);
                        if (zl == null) continue;
                        var r = zl.Invoke(d, null);
                        if (!(r is System.Collections.ICollection c)) continue;
                        if (c.Count > best) { best = c.Count; _pvpBestBank = name; }
                    }
                    catch { }
                }
                _pvpBestBankTried = true;
                Bootstrap.Log("卡槽V3: 僵尸卡最多的卡包 = " + _pvpBestBank + "（" + best + " 张）");
                Bootstrap.FlushLog();
            }
            catch { _pvpBestBankTried = true; }
            return _pvpBestBank;
        }

        
        
        
        
        public static bool IsZombieCardId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            try
            {
                var set = _pvpZombieIdSet;
                if (set == null)
                {
                    set = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                    var ids = GetPacketIds(false);   
                    for (int i = 0; i < ids.Count; i++)
                    {
                        string s = ids[i];
                        if (string.IsNullOrEmpty(s)) continue;
                        set.Add(s);
                        set.Add(NetPvp.StripPrefix(s));
                    }
                    _pvpZombieIdSet = set;
                }
                if (set.Contains(id)) return true;
                if (set.Contains(NetPvp.StripPrefix(id))) return true;
                return false;
            }
            catch { }
            
            return id.StartsWith("Zombie", StringComparison.Ordinal);
        }

        
        
        
        
        
        
        public static Vector2 NetGridToWorld(Vector2I grid)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return new Vector2(-1e7f, -1e7f);
                if (_getMapCellPlantPos == null)
                    _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                if (_getMapCellPlantPos == null) return new Vector2(-1e7f, -1e7f);
                if (_getMapCellPlantPos.Invoke(null, new object[] { grid }) is Vector2 v) return v;
            }
            catch { }
            return new Vector2(-1e7f, -1e7f);
        }

        
        
        
        
        public static Vector2 NetMapCellPos(Vector2I grid)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return new Vector2(-1e7f, -1e7f);
                var m = tdm.GetType().GetMethod("GetMapCellPos", new Type[] { typeof(Vector2I) });
                if (m == null) return new Vector2(-1e7f, -1e7f);
                if (m.Invoke(tdm, new object[] { grid }) is Vector2 v) return v;
            }
            catch { }
            return new Vector2(-1e7f, -1e7f);
        }

        
        
        public static float NetLawnLength()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return 0f;
                var t = tdm.GetType();
                float cell = 0f;
                var ms = t.GetMethod("GetMapGridSize", Type.EmptyTypes);
                if (ms != null && ms.Invoke(tdm, null) is Vector2 sz) cell = sz.X;
                int cols = 0;
                var mn = t.GetMethod("GetMapGridNum", Type.EmptyTypes);
                if (mn != null && mn.Invoke(tdm, null) is Vector2I n) cols = n.X;
                if (cell > 0f && cols > 0) return cell * cols - 20f;
            }
            catch { }
            return 0f;
        }
        const bool PvpCardExperiment = true;
        static bool _pvpBankLogged;
        static object _pvpBankLcRef;
        static bool _pvpReachLogged;
        static bool _pvpMowerLogged;
        static int _pvpMowerTimer;
        static bool _pvpPreSpawnDone, _pvpBankDone;
        static bool _pvpTrayDone;
        static bool _pvpTrayV3Done;
        static string _pvpBestBank;
        static bool _pvpBestBankTried;
        static object _pvpWarnFeature;
        static bool _izmForcedLogged;
        static System.Collections.Generic.HashSet<string> _pvpZombieIdSet;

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
    }
}
