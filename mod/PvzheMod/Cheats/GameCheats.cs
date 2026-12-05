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
                    if (k.PhysicalKeycode == Godot.Key.Capslock || k.Keycode == Godot.Key.Capslock)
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

        
        
        
        
        static object FindWaveFeature()
        {
            try
            {
                var tdmT = FindType("TowerDefenseManager");
                if (tdmT != null)
                {
                    var ccP = tdmT.GetProperty("CurrentControl", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    object cc = null;
                    if (ccP != null && ccP.CanRead) { try { cc = ccP.GetValue(null); } catch { } }
                    if (cc == null)
                    {
                        var ccF = tdmT.GetField("currentControl", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                        cc = ccF != null ? ccF.GetValue(null) : null;
                    }
                    if (cc is GodotObject cg && GodotObject.IsInstanceValid(cg))
                    {
                        var gf = cg.GetType().GetMethod("GetFeature", new Type[] { typeof(StringName) });
                        if (gf == null) gf = cg.GetType().GetMethod("GetFeature", new Type[] { typeof(string) });
                        if (gf != null)
                        {
                            bool isSN = gf.GetParameters()[0].ParameterType == typeof(StringName);
                            try { var f = gf.Invoke(cg, new object[] { isSN ? new StringName("Wave") : (object)"Wave" }); if (f is GodotObject fg && GodotObject.IsInstanceValid(fg)) return f; } catch { }
                        }
                    }
                }
            }
            catch { }
            try
            {
                var wt = FindType("TowerDefenseBattleFeatureWave");
                var instF = wt != null ? wt.GetField("Instance", BindingFlags.Public | BindingFlags.Static) : null;
                var wave = instF != null ? instF.GetValue(null) : null;
                if (wave is GodotObject go && GodotObject.IsInstanceValid(go)) return wave;
            }
            catch { }
            return null;
        }

        
        
        
        static bool EnsureWaveStarted()
        {
            try
            {
                var wave = FindWaveFeature();
                if (wave == null) { Bootstrap.Log("开战: 找不到活跃 Wave 组件"); return false; }
                var rf = FindFieldInfo(wave, "readySetPlantOver");
                bool ready = rf != null && rf.GetValue(wave) is bool rb1 && rb1;
                if (!ready) SetPropOrField(wave, "readySetPlantOver", true);
                var ir = FindFieldInfo(wave, "isRunning");
                bool running = ir != null && ir.GetValue(wave) is bool rb2 && rb2;
                if (!running)
                {
                    var sw = FindMethodExact(wave.GetType(), "StartWave", Type.EmptyTypes);
                    if (sw != null) { try { sw.Invoke(wave, null); } catch (System.Exception ex) { Bootstrap.Log("开战 StartWave 异常: " + ex.Message); } }
                }
                Bootstrap.Log("开战: readySetPlantOver=true, StartWave 已执行 (wave=" + wave.GetType().Name + ")");
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("开战异常: " + ex.Message); return false; }
        }

        public static void InstantWinAll()
        {
            EnsureWaveStarted();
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
            
            try { KillAllZombies(GetTreeRoot()); } catch { }
            Bootstrap.Log("跳关完成: wave=" + waveOk + " emit=" + emitOk);
        }

        
        
        static bool TryInstantWinWave()
        {
            try
            {
                var wave = FindWaveFeature();
                if (wave == null) { Bootstrap.Log("跳关: 找不到活跃 Wave 组件"); return false; }
                SetPropOrField(wave, "waveStart", true);
                SetPropOrField(wave, "waveFinal", true);
                SetPropOrField(wave, "awaitSpawn", false);
                var emit = FindMethodExact(wave.GetType(), "EmitFinal", Type.EmptyTypes);
                if (emit != null) emit.Invoke(wave, null);
                Bootstrap.Log("跳关: Wave 最终波已触发 (waveFinal=true + EmitFinal)");
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("跳关 Wave 异常: " + ex.Message); return false; }
        }

        
        public static void FailGameNow()
        {
            EnsureWaveStarted();
            bool emitOk = false;
            try
            {
                var t = FindType("BattleEventBus");
                if (t == null) { Bootstrap.Log("失败: 找不到 BattleEventBus"); return; }
                var instField = t.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = instField != null ? instField.GetValue(null) : null;
                if (inst == null) { Bootstrap.Log("失败: BattleEventBus.Instance 为空"); return; }
                var m = t.GetMethod("EmitGameFailed", Type.EmptyTypes);
                if (m != null) { m.Invoke(inst, null); emitOk = true; Bootstrap.Log("失败: EmitGameFailed 已触发"); }
                else Bootstrap.Log("失败: 找不到 EmitGameFailed");
            }
            catch (System.Exception ex) { Bootstrap.Log("失败异常: " + ex.Message); }
            try { InvokeCommand("Lose"); } catch { }
            Bootstrap.Log("失败完成: emit=" + emitOk);
        }

        
        public static string DescribeScreenText()
        {
            try
            {
                var root = GetTreeRoot();
                if (root == null) return "err:no-root";
                var lines = new System.Collections.Generic.List<string>();
                CollectVisibleText(root, lines);
                var res = string.Join("\n", lines);
                if (res.Length > 6000) res = res.Substring(0, 6000);
                return string.IsNullOrWhiteSpace(res) ? "(无可见文本)" : res;
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        static void CollectVisibleText(Godot.Node node, System.Collections.Generic.List<string> lines)
        {
            if (lines.Count >= 120) return;
            try
            {
                if (node is Godot.Label lb && lb.Visible && !string.IsNullOrWhiteSpace(lb.Text))
                    lines.Add(lb.Text.Trim());
                else if (node is Godot.RichTextLabel rt && rt.Visible)
                {
                    var s = rt.Text;
                    if (!string.IsNullOrWhiteSpace(s)) lines.Add(s.Trim());
                }
                else if (node is Godot.Button b && b.Visible && !string.IsNullOrWhiteSpace(b.Text))
                    lines.Add(b.Text.Trim());
            }
            catch { }
            var children = node.GetChildren(false);
            for (int i = 0; i < children.Count && lines.Count < 120; i++)
            {
                var c = children[i];
                if (c is Godot.Node n) CollectVisibleText(n, lines);
            }
        }

        
        public static void OpenScreen(string screen)
        {
            string key = screen;
            if (screen == "Online") key = "OnlineLevel";
            try
            {
                var t = FindType("DialogManager");
                if (t == null) { Bootstrap.Log("打开界面: 找不到 DialogManager"); return; }
                var instProp = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = instProp != null ? instProp.GetValue(null) : null;
                if (inst == null) { Bootstrap.Log("打开界面: DialogManager.Instance 为空"); return; }
                var m = t.GetMethod("DialogCreate", new Type[] { typeof(StringName) });
                if (m == null) m = t.GetMethod("DialogCreate", new Type[] { typeof(string) });
                if (m == null) { Bootstrap.Log("打开界面: 找不到 DialogCreate 单参重载"); return; }
                m.Invoke(inst, new object[] { new StringName(key) });
                Bootstrap.Log("打开界面: DialogCreate(" + key + ")");
            }
            catch (System.Exception ex) { Bootstrap.Log("打开界面异常: " + ex.Message); }
        }
    }
}
