using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 生成货币 / 一键启动小推车 =====

        static MethodInfo _coinCreate;
        static MethodInfo _ybCreate;
        static MethodInfo _goldCreate;
        static MethodInfo _getMower;
        static MethodInfo _mowerRun;
        static Type _objectEnumType;
        static MethodInfo _foic;
        static MethodInfo _getCharNode;

        /// <summary>生成指定货币到关卡中部：type=Silver银币 / Gold金币 / Diamond钻石，num 数量。
        /// 用 FallingObjectItemCreate 直接指定对象类型（CoinCreate 的 num 是面值，会按比例拆分成不同币种）。</summary>
        public static void CreateCurrency(string type, int num)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { Bootstrap.Log("货币失败: 无 TowerDefenseManager 实例（需在关卡内）"); return; }
                // 必须在真实战斗场景内才能刷——主菜单/选关界面点按钮会触发游戏资源加载主线程死锁 → 卡死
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
                // ObjectManagerConfig.OBJECT 枚举类型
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
                // FallingObjectItemCreate(ObjectManagerConfig.OBJECT, Vector2, double, Vector2, double)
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

        /// <summary>生成游戏原生奖杯/钱袋本体（Award 系统场景）：sceneGetter = get_TOWER_DEFENSE_AWARD_TROPHY(奖杯) / ..._PURSE(钱袋)。
        /// 直接 Instantiate + 挂场景树根（任何场景都显示，不再依赖 GetCharacterNode/currentControl）。</summary>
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
                // 父节点：优先当前激活场景（局内=战斗场景，Award 局内一定显示），兜底 GetCharacterNode/场景树根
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

        /// <summary>无限水晶：把 KeyValue["CrystalNum"] 设为 10 亿（在线关卡兑换货币）。
        /// 水晶 = 通关 OnlineLevel 数，由 GameSaveManager.RefreshCrystalNum 在 Load/SetUserCurrent 时重算，
        /// 所以这里定时检查，被重算回真实值就再设回 10 亿并保存。</summary>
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
                if (cur >= 1000000000L) return;   // 已够，不重复写档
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

        /// <summary>一键启动所有小推车（割草机）：遍历 GetMower() 调用 Run()。</summary>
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

        /// <summary>彻底移除全部小推车：从场景树遍历删（游戏自带 RemoveAllMowers 只删 mowerLine 里引用的小推车，
        /// 启动后的小推车已从 mowerLine 移除、删不到），再清空 mowerFeature.mowerLine 引用避免 RestoreAllMowers 跳过重建。</summary>
        public static void RemoveAllMowers(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                int n = 0;
                RemoveMowerWalk(start, ref n);
                // 清空 mowerFeature.mowerLine 引用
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

        /// <summary>恢复全部小推车（自研，确定重建）：删掉场上小推车 + 清空 mowerLine + 按使用行 CreateMower 重建。
        /// 官方 RestoreAllMowers 只在 mowerLine[row] 无效时重建——小推车启动/用掉后引用仍有效 → 不重建 → 用户"恢复没用"。</summary>
        public static void RestoreAllMowers()
        {
            int done = 0;
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { Bootstrap.Log("恢复小推车: 无 TDM"); return; }
                object cc = FindFieldVal(tdm, "currentControl");
                if (cc == null) { Bootstrap.Log("恢复小推车: 无当前关卡"); return; }
                // GetFeature 有泛型 GetFeature<T> 重载，GetMethod 会 AmbiguousMatchException —— 必须用 FindMethodExact
                var gf = FindMethodExact(cc.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                var mf = gf != null ? gf.Invoke(cc, new object[] { new Godot.StringName("Mower") }) : null;
                if (mf == null) { Bootstrap.Log("恢复小推车: 无 Mower feature"); return; }
                // 1) 删掉场上已有小推车（防重复）
                var root = GetTreeRoot();
                if (root != null)
                {
                    int n = 0;
                    RemoveMowerWalk(root, ref n);
                }
                // 2) 清空 mowerLine 引用（强制重建——Godot Array<T> 可能不实现非泛型 IList，需通用清空）
                var ml = FindPropOrFieldVal(mf, "mowerLine");
                ClearMowerLine(ml);
                // 3) 按使用行重建
                var createM = FindMethodByPrefix(mf.GetType(), "CreateMower", new Type[] { typeof(int), typeof(int) });
                if (createM == null) { Bootstrap.Log("恢复小推车: 找不到 CreateMower"); return; }
                int gridNum = 5;
                var mapF = _tdmType.GetMethod("GetMapFeature", Type.EmptyTypes);
                object mapFeat = mapF != null ? mapF.Invoke(null, null) : null;
                if (mapFeat != null)
                {
                    var cfg = FindPropOrFieldVal(mapFeat, "config");
                    var gn = FindPropOrFieldVal(cfg, "gridNum");
                    if (gn is Vector2I gv && gv.Y > 0 && gv.Y <= 20) gridNum = gv.Y;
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

        /// <summary>通用清空集合元素为 null（Godot Array&lt;T&gt; 可能不实现非泛型 IList）。</summary>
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
                var countP = t.GetProperty("Count", BindingFlags.Public | BindingFlags.Instance);
                var idxP = t.GetProperty("Item", BindingFlags.Public | BindingFlags.Instance);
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
                var countP = ml.GetType().GetProperty("Count", BindingFlags.Public | BindingFlags.Instance);
                if (countP != null) return (int)countP.GetValue(ml);
            }
            catch { }
            return -1;
        }

        /// <summary>诊断小推车/僵尸状态：打印每辆小推车的 run/hitbox/canStart/camp 和僵尸 camp/die，
        /// 用于定位"僵尸无视小推车"（小推车不杀僵尸）是哪一环断了。</summary>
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
