using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static Godot.Range _gameSpeedSlider;
        static int _gameSpeedUiTimer;
        static bool _gameSpeedUiLocked;

        
        
        
        
        
        
        
        
        
        
        
        
        static void SyncNativeGameSpeed(Node root, bool wantLocked)
        {
            try
            {
                
                if (!wantLocked && !_gameSpeedUiLocked) { _gameSpeedUiTimer = 0; return; }
                
                if (wantLocked == _gameSpeedUiLocked && ++_gameSpeedUiTimer < 60) return;
                _gameSpeedUiTimer = 0;

                var tree = root != null ? root.GetTree() : null;
                var top = (tree != null && tree.Root != null) ? tree.Root : root;
                if (top == null) return;

                if (_gameSpeedSlider == null || !GodotObject.IsInstanceValid(_gameSpeedSlider))
                    _gameSpeedSlider = FindNodeByName(top, "GameSpeedSlider") as Godot.Range;
                if (_gameSpeedSlider == null) return;   

                if (wantLocked)
                {
                    
                    if ((float)_gameSpeedSlider.Value != 1.0f) _gameSpeedSlider.Value = 1.0;
                    
                    _gameSpeedSlider.Set("editable", false);
                }
                else
                {
                    _gameSpeedSlider.Set("editable", true);
                }

                if (wantLocked != _gameSpeedUiLocked)
                {
                    _gameSpeedUiLocked = wantLocked;
                    Bootstrap.Log(wantLocked
                        ? "联机：已锁定游戏原生「游戏速度」滑块（防止两端时间流速不一致）"
                        : "离线：已恢复游戏原生「游戏速度」滑块");
                }
            }
            catch { }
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

        
        static void ApplyImportedOverrides()
        {
            if (_importedOverrides != null && _importedOverrides.Count > 0) ApplyOverridesToPlants(_importedOverrides);
        }

        
        static void ApplyOverridesToPlants(System.Collections.Generic.List<(string id, string prop, string val)> list)
        {
            try
            {
                if (list == null || list.Count == 0) return;
                foreach (var n2 in _cachePlants)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    string id = GetPlantPacketId(n2);
                    if (string.IsNullOrEmpty(id)) continue;
                    foreach (var ov in list)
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

    }
}
