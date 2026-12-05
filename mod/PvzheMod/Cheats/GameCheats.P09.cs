using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ================= 联机：禁用游戏【原生】加速选项 =================
        static Godot.Range _gameSpeedSlider;
        static int _gameSpeedUiTimer;
        static bool _gameSpeedUiLocked;

        /// <summary>联机时把游戏原生控制台「速度」页的 GameSpeedSlider 拨回 1.0 并锁死拖动；离线时还原。
        ///
        /// ★ 为什么必须单独处理：游戏自己的 CommandManager 滑块（CommandManager.cs）执行的是
        ///     Global.TimeScale = value  →  Global.cs 里 setter 转手写 Engine.TimeScale
        ///   这是游戏侧**唯一**写 Engine.TimeScale 的地方，而它跟 MOD 的 ModSettings.GameSpeed
        ///   作用在同一个量上、彼此却互不知情。所以只锁 MOD 那一侧（CheatPolicy 复位 GameSpeed）
        ///   拦不住玩家用游戏 UI 加速 —— 一旦两端倍速不同，僵尸移动速度、波次节奏、命中判定会
        ///   整体漂移，就是「同步失败」。
        ///
        /// ★ 做法上刻意**不**每帧强写 Engine.TimeScale（那会盖掉其它依赖它的机制）：
        ///   只把 slider.Value 设回 1.0，它自身的 ValueChanged 会把 Global.TimeScale 一并归位；
        ///   再置 editable=false 断掉拖动入口。两件事都是"改一次"，不是持续压制。</summary>
        static void SyncNativeGameSpeed(Node root, bool wantLocked)
        {
            try
            {
                // 离线且从未锁过 → 完全不介入，零开销
                if (!wantLocked && !_gameSpeedUiLocked) { _gameSpeedUiTimer = 0; return; }
                // 状态没变就低频复核（每 60 帧 ≈ 1 秒）—— 滑块不会被高频改动
                if (wantLocked == _gameSpeedUiLocked && ++_gameSpeedUiTimer < 60) return;
                _gameSpeedUiTimer = 0;

                var tree = root != null ? root.GetTree() : null;
                var top = (tree != null && tree.Root != null) ? tree.Root : root;
                if (top == null) return;

                if (_gameSpeedSlider == null || !GodotObject.IsInstanceValid(_gameSpeedSlider))
                    _gameSpeedSlider = FindNodeByName(top, "GameSpeedSlider") as Godot.Range;
                if (_gameSpeedSlider == null) return;   // 控制台未挂载：下次再试

                if (wantLocked)
                {
                    // ① 拨回 1.0（触发 ValueChanged → Global.TimeScale 归位）
                    if ((float)_gameSpeedSlider.Value != 1.0f) _gameSpeedSlider.Value = 1.0;
                    // ② 断掉拖动入口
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

        /// <summary>开启游戏原生作弊控制台（CommandManager.tscn）：官方 debug=false 时隐藏 OpenButton+禁用整个控制台，MOD 强制 debug=true 恢复。
        /// OpenButton 已移除（不再在右下角显示按钮），开关方式：电脑=Caps Lock / ModUI 按钮。</summary>
        static void EnableConsole(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                var cm = (tree != null && tree.Root != null) ? FindNodeByName(tree.Root, "CommandManager") : null;
                if (cm == null)
                {
                    // 首次挂载 或 切场景后重新挂载（每次 cm 为 null 都会重新挂载）
                    var scene = Godot.GD.Load<Godot.PackedScene>("res://Core/CommandManager/CommandManager.tscn");
                    if (scene == null) { Bootstrap.Log("控制台: 场景加载失败"); return; }
                    cm = scene.Instantiate();
                    if (cm == null) { Bootstrap.Log("控制台: 实例化失败"); return; }
                    root.AddChild(cm);   // 触发 _Ready（debug=false → 隐藏 OpenButton + 禁用）
                    // 挂按键输入监听（_Input 事件驱动，比每帧轮询可靠；电脑=Caps Lock）
                    try { cm.AddChild(new ConsoleInputCatcher()); } catch { }
                    _consoleReady = false;   // 新挂载需重新设置整树 Always
                }
                if (_consoleReady) return;   // 整树 Always 已确保 → 每 30 帧低开销跳过
                var t = cm.GetType();
                // 强制 debug=true（public bool 字段，直接反射写）
                try
                {
                    var dbgF = t.GetField("debug", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (dbgF != null && dbgF.FieldType == typeof(bool)) dbgF.SetValue(cm, true);
                }
                catch { }
                // 整棵树 ProcessMode=Always：SetCommandLayerVisible 会 GetTree().Paused=true，
                // 不设 Always 则面板控件不响应输入（“里面的东西都动不了”）
                try { cm.ProcessMode = Godot.Node.ProcessModeEnum.Always; } catch { }
                int setN = SetProcessModeAlways(cm);
                // 作弊面板置顶（GUILayer.layer 100→200，高于 MOD UI 150）
                try
                {
                    if (FindPropOrFieldVal(cm, "_guiLayer") is Godot.CanvasLayer clG) clG.Layer = 200;
                }
                catch { }
                // 删除右下角控制台按钮：官方 debug=true 时 _openButton 默认可见，须显式隐藏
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

        /// <summary>JSON 字符串转义。</summary>
        static string EscapeJson(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
        }

        /// <summary>应用导入关卡的属性覆盖：对场上植物按 id 匹配（fireInterval/hp/cost/cooldown）。</summary>
        static void ApplyImportedOverrides()
        {
            if (_importedOverrides != null && _importedOverrides.Count > 0) ApplyOverridesToPlants(_importedOverrides);
        }

        /// <summary>通用：对场上植物应用一组属性覆盖（fireInterval/hp/cost/cooldown）。</summary>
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

        /// <summary>从植物节点取卡 id（config.id/name/saveKey）。</summary>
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

        /// <summary>直接设置植物 FireComponent.fireInterval（覆盖属性用，不走倍率）。</summary>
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

        /// <summary>直接设置植物血量（instance.hitpoints + hitpointsBase）。</summary>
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

        /// <summary>直接设置植物卡阳光消耗（config.overrideCost）。</summary>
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

        /// <summary>直接设置植物卡冷却（config.overridePacketCooldown）。</summary>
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
