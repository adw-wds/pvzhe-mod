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

    }
}
