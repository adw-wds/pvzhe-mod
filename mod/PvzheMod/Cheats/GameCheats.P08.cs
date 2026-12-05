using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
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

        
        static void ApplyGlobalOverrides()
        {
            try
            {
                EnsureGlobalOverridesLoaded();
                if (_globalOverrides == null || _globalOverrides.Count == 0) return;
                if (++_globalOverrideTimer % 5 == 0) ApplyOverridesToPlants(_globalOverrides);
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

    }
}
