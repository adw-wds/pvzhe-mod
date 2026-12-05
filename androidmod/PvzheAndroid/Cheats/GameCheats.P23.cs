using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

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

    }
}
