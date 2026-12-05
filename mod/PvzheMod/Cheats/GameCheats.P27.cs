using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 可靠版 IL 回调（简单 call 模式注入，patcher 用这些） =====

        /// <summary>无冷却判断：由 patcher 注入到 TowerDefenseInGamePacketShow.set_coldDownOpen 开头。
        /// value=true（开启冷却）且 NoCooldown 开关开时返回 true（跳过设置，卡牌不进入冷却）。</summary>
        public static bool ShouldSkipCooldownSet(bool value)
        {
            return value && ModSettings.NoCooldown;
        }

        /// <summary>卡牌强制可用：由 patcher 注入到卡牌 _PhysicsProcess / ApplyCachedRuntimeAvailability 开头。
        /// NoCooldown 开时立即关闭已开启的冷却；IgnorePurple 开时强制解除锁定 + 可用（紫卡无限制）。</summary>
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
                        // .NET 9 下 PropertyInfo.SetValue 会 MissingMethodException，必须用 setter Invoke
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
                    // 紫卡解锁：只 _lock=false（卡牌不锁定）。
                    // 注意：不能强制 _cachedRuntimeAvailability=true——那是游戏每帧按阳光+前置植物算的，
                    // 强制会与游戏状态打架导致"卡牌显示亮但点击拿不起来/种植失败"。
                    // 前置植物由 HasRequiredPlantCover 注入恒 true 解决，阳光靠无限阳光/正常攒。
                    var lf = t.GetField("_lock", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (lf != null && lf.FieldType == typeof(bool) && (bool)lf.GetValue(packet))
                        lf.SetValue(packet, false);
                }
            }
            catch { }
        }

        /// <summary>魅惑：由 patcher 注入到 TowerDefenseCharacter.BatchProcessUpdate 开头。
        /// 攻击敌我判断用 camp！所以魅惑 = 反转 camp（植物→ZOMBIE，僵尸→PLANT）；
        /// 用 instanceId 集合记录已反转的角色，关闭开关时自动还原。</summary>
        static readonly System.Collections.Generic.HashSet<ulong> _charmedSet = new System.Collections.Generic.HashSet<ulong>();

        /// <summary>取角色的 instance 唯一 id（拿不到返回 0）。魅惑逻辑用它做集合键。</summary>
        static ulong NodeIdOf(Node2D n2)
        {
            try
            {
                var inst = FindFieldVal(n2, "instance");
                if (inst == null || !GodotObject.IsInstanceValid((GodotObject)inst)) return 0;
                return ((GodotObject)inst).GetInstanceId();
            }
            catch { return 0; }
        }

        // ── 魅惑 boss 光环（C 组）────────────────────────────────────────
        // 僵王被魅惑后，把它身边的敌方僵尸一起拉成魅惑（它们本来就是它的手下）。
        // 每 30 帧重算一次 _bossAuraSet，ApplyCharmPatch 再按这个集合决定要不要魅惑。
        // 注意：光环只是“标记”，真正的魅惑动作仍然走 ApplyCharmPatch，避免两套魅惑代码分叉。
        static readonly System.Collections.Generic.HashSet<ulong> _bossAuraSet = new System.Collections.Generic.HashSet<ulong>();
        static int _bossAuraTimer;
        static bool _bossAuraLogged;

        /// <summary>重算「被魅惑 boss 光环覆盖的僵尸」。开销很低：每 30 帧一次，只扫两趟僵尸缓存。</summary>
        static void PropagateBossCharm()
        {
            if (++_bossAuraTimer % 30 != 0) return;
            try
            {
                // 先清空：这样关掉开关、或场上没有魅惑僵王时，光环会自动失效
                _bossAuraSet.Clear();
                if (!ModSettings.BossCharmAura) return;
                float r = ModSettings.BossCharmRadius * 80f;   // 格 → 像素（PC 版格宽约 80）
                if (r <= 0f) return;
                // ① 找「已魅惑的僵王」的坐标
                var bosses = new System.Collections.Generic.List<Vector2>();
                foreach (var n2 in _cacheZombies)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    if (!IsTypeOf(n2, "TowerDefenseZombieBoss")) continue;
                    ulong bid = NodeIdOf(n2);
                    if (bid == 0 || !_charmedSet.Contains(bid)) continue;
                    bosses.Add(n2.GlobalPosition);
                }
                if (bosses.Count == 0) return;
                // ② 把半径内的僵尸记进光环集合（不在这里动手，交给 ApplyCharmPatch 统一魅惑）
                foreach (var n2 in _cacheZombies)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    ulong id = NodeIdOf(n2);
                    if (id == 0 || _charmedSet.Contains(id)) continue;
                    var p = n2.GlobalPosition;
                    for (int i = 0; i < bosses.Count; i++)
                        if (p.DistanceTo(bosses[i]) <= r) { _bossAuraSet.Add(id); break; }
                }
                if (_bossAuraSet.Count > 0 && !_bossAuraLogged)
                {
                    _bossAuraLogged = true;
                    Bootstrap.Log("BOSS魅惑光环: 覆盖 " + _bossAuraSet.Count + " 个僵尸 半径=" + r);
                }
            }
            catch { }
        }
        static readonly System.Collections.Generic.Dictionary<ulong, float> _charmFacing = new System.Collections.Generic.Dictionary<ulong, float>();   // 魅惑目标朝向符号（1=朝右 -1=朝左），持续保持防游戏改回
        static bool _charmDiagLogged;
        static bool _charmCallLogged;
        static int _charmDiagTimer;
        static int _accelDiagTimer;
        static int _accelCallCount;
        static int _asDiagTimer;
        static int _charmStateDiagTimer;
        static string _lastCharmState;
        static System.Type _fireCompType;
        static readonly System.Collections.Generic.Dictionary<ulong, float> _charmLastScaleX = new System.Collections.Generic.Dictionary<ulong, float>();
        static readonly System.Collections.Generic.Dictionary<ulong, Godot.Vector2> _charmLastPos = new System.Collections.Generic.Dictionary<ulong, Godot.Vector2>();
        static int _charmFlipCount;
        static int _charmMoveCount;
        static int _charmJitterCount;
        static int _flipReportTimer;
        static int _cannonTimer;
        static int _cannonLogTimer;
        static int _houseTimer;
        static bool _houseLogged;
        static int _warningTimer;
        static bool _warningLineLogged;
        static int _squashTimer;
        static readonly System.Collections.Generic.List<Node2D> _squashCache = new();
        static int _squashRefreshTimer;
        static int _conveyorTimer;
        static int _forceLvTimer;
        static bool _forceLevelApplied;
        static object _forceLvControlRef;
        static string _forceSceneName;   // 场景变化检测（control 可能复用，引用重置不可靠）
        static int _forceRainTimer;
        static int _redLineTimer;
        static bool _redLineLogged;
        static bool _conveyorLogged;
        static object _convCfgRef;
        static object _convOrigVal;
        static bool _convOrigSet;
        static int _rainTimer;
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
        // ★ D 组：卡槽随机改成「每帧只刷 1 张（轮转）」，这几个是它的状态。
        //   _rndSb 提到静态是为了不再每次调用 new Random()（旧代码每帧新建一个，浪费且种子退化）。
        static readonly Random _rndSb = new Random();
        static int _sbCursor;          // 轮转指针：下一次该刷 packetList 里的第几张
        static int _sbRoundChanged;    // 本轮累计成功张数（走完一轮才打日志，避免刷屏）
        static int _sbRetryTimer;   // 成功后定时重新随机（保持卡槽一直随机状态）
        static int _rndDiagTimer;

        public static void ApplyCharmPatch(object character)
        {
            Probe();
            try
            {
                // 诊断：入口绝对日志（确认 ApplyCharmPatch 是否被调用 + character 类型）
                if (!_charmCallLogged)
                {
                    _charmCallLogged = true;
                    var instT = character != null ? FindFieldVal(character, "instance") : null;
                    Bootstrap.Log("魅惑函数入口: argType=" + (character != null ? character.GetType().Name : "null") + " isNode2D=" + (character is Node2D) + " inst=" + (instT != null ? "ok" : "null") + " 植开关=" + ModSettings.CharmPlant + " 僵开关=" + ModSettings.CharmZombie);
                }
                if (++_charmTick % 10 != 0) return;
                if (!(character is Node2D n2)) return;
                ulong id = NodeIdOf(n2);
                if (id == 0) return;
                bool isPlant = IsTypeOf(n2, "TowerDefensePlant");
                bool isZombie = IsTypeOf(n2, "TowerDefenseZombie");
                bool isBoss = IsTypeOf(n2, "TowerDefenseZombieBoss");   // 僵王（Hypnoses 可能免疫，需额外强制改阵营）
                // 诊断：每 300 帧打印类型识别结果（排查魅惑不生效：isPlant/isZombie 可能都 false）
                if (!_charmDiagLogged || ++_charmDiagTimer >= 300)
                {
                    if (_charmDiagTimer >= 300) _charmDiagTimer = 0;
                    _charmDiagLogged = true;
                    Bootstrap.Log("魅惑诊断: type=" + n2.GetType().Name + " isPlant=" + isPlant + " isZombie=" + isZombie + " 植开关=" + ModSettings.CharmPlant + " 僵开关=" + ModSettings.CharmZombie);
                }
                if (!isPlant && !isZombie) return;
                // boss 光环里的僵尸：即使没开「魅惑僵尸」开关也要魅惑（光环是独立功能）
                bool inAura = isZombie && _bossAuraSet.Contains(id);
                bool wantCharm = (isPlant && ModSettings.CharmPlant) || (isZombie && (ModSettings.CharmZombie || inAura));
                bool already = _charmedSet.Contains(id);
                if (wantCharm && !already)
                {
                    // 用游戏原生 Hypnoses()（buff 全权处理转向/移动/攻击方向）——手动 SetCampEnum 只改属性，
                    // 游戏移动组件不认 camp → "魅惑僵尸还是往家走"（2026-08-21 用户反馈，改回 Hypnoses 方案）
                    try
                    {
                        ClearHypnosisImmune(n2);   // 清魅惑免疫位（海妖/僵王等），否则 Hypnoses 不生效
                        if (!BuffHas(n2, "Hypnoses")) InvokeHypnoses(n2);
                        // 僵王/Boss 可能免疫 Hypnoses：额外强制 instance.hypnoses + 清攻击目标，保证魅惑生效
                        SetCharmFlagAndClearTarget(n2);
                        // 所有僵尸（含僵王/车类Zamboni/钻石等）：Hypnoses 免疫时强制改阵营为植物方，确保魅惑生效
                        if (isZombie) SetCampEnum(n2, "PLANT");
                        _charmedSet.Add(id);
                        if (!_charmLogged) { _charmLogged = true; Bootstrap.Log("魅惑已生效(Hypnoses): " + n2.GetType().Name); }
                    }
                    catch { }
                }
                else if (wantCharm && already)
                {
                    // 持续保持 buff（游戏可能自动移除魅惑状态）；僵王额外强制魅惑标志
                    try { ClearHypnosisImmune(n2); if (!BuffHas(n2, "Hypnoses")) InvokeHypnoses(n2); SetCharmFlagAndClearTarget(n2); if (isZombie) SetCampEnum(n2, "PLANT"); } catch { }
                }
                else if (!wantCharm && already)
                {
                    try
                    {
                        if (BuffHas(n2, "Hypnoses")) InvokeHypnoses(n2);   // Hypnoses() 有 buff 删、无 buff 加
                        _charmedSet.Remove(id);
                        _charmFacing.Remove(id);
                        Bootstrap.Log("魅惑已还原: " + n2.GetType().Name);
                    }
                    catch { }
                }
            }
            catch (System.Exception ex) { if (!_charmLogged) { _charmLogged = true; Bootstrap.Log("魅惑异常: " + ex.Message); } }
        }

        /// <summary>从共享角色缓存遍历，逐个交给 ApplyCharmPatch（内部每 10 次调用处理一次，天然分摊不卡）。
        /// 由 OnFrame 每 5 帧调用；开关开则魅惑新增角色、关则还原残留魅惑角色。</summary>
        static int _charmLoopTimer;
        static void ApplyCharmFromCache()
        {
            try
            {
                foreach (var n2 in _cacheZombies)
                    if (n2 != null && GodotObject.IsInstanceValid(n2)) ApplyCharmPatch(n2);
                foreach (var n2 in _cachePlants)
                    if (n2 != null && GodotObject.IsInstanceValid(n2)) ApplyCharmPatch(n2);
            }
            catch { }
        }

        /// <summary>反射判断节点是否继承自指定类型名。</summary>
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

        /// <summary>设置 camp 属性为指定枚举名（PLANT/ZOMBIE）。</summary>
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

        /// <summary>沿基类链反射取字段 FieldInfo（可写值）。</summary>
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

        /// <summary>清除魅惑免疫位：instance.unUseBuffFlags 的 bit 8。海妖/僵王等免疫魅惑的僵尸设置了该位，
        /// HypnosesComponent.Hypnoses 检查到 (unUseBuffFlags & 8)!=0 直接 return 不添加 buff → 必须清掉才能魅惑。</summary>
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

        /// <summary>魅惑修复：设 instance.hypnoses=true（真正魅惑标志）+ 清 attackComponent.target（重新寻敌）。</summary>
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

        /// <summary>无视僵尸进家：持续重置失败流程（TowerDefenseZombieWon.LevelFail 的表现层），僵尸进家不判失败。
        /// 原理：LevelFail 以 _failurePresentationStarted 做一次性标记，持续把它复位 + 隐藏获胜画面 + 关失败弹窗，
        /// 让失败流程无法完成（游戏继续运行）。</summary>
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
                // 隐藏僵尸获胜画面
                var sp = t.GetField("_sprite", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (sp != null && sp.GetValue(won) is GodotObject s) s.Set("visible", false);
                // 恢复黑幕透明度
                var cr = t.GetField("_colorRect", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cr != null && cr.GetValue(won) is GodotObject c)
                {
                    var m = c.Get("modulate");
                    if (m.VariantType == Variant.Type.Color) c.Set("modulate", new Color(m.AsColor().R, m.AsColor().G, m.AsColor().B, 0f));
                }
                // 关闭失败弹窗（若已出现）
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

        /// <summary>僵尸碰到警戒线不失败：把 TowerDefenseBattleFeatureWarningLine._triggered 持续设为 true。
        /// 原理：OnWarningLineTriggered 开头 if(_triggered) return——预置 true 后触发直接短路，不调 GameFail；
        /// 且 Process 也 if(_triggered) return，不再检测僵尸。
        /// 注意：feature 是 Resource（不在场景树里）——必须通过树里的 WarningLine 节点（它有 public feature 字段）拿到实例。</summary>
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
                    // 树里的节点是 WarningLine（检测线）；feature 是 Resource 不在树里，从 WarningLine.feature 字段拿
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
                        // 兜底：也把 WarningLine 节点自身 ProcessMode 置 Disabled（彻底停止检测/触发）
                        try
                        {
                            if (ModSettings.IgnoreWarningLine) child.Set("process_mode", 3);   // Disabled
                        }
                        catch { }
                    }
                }
                catch { }
                WarningLineFeatureWalk(child);
            }
        }

        /// <summary>强制种子雨（运行时模拟）：每 3 秒在地图随机格子刷一张随机植物卡掉落——不依赖关卡初始化时序，必定生效。</summary>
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

        /// <summary>僵尸方卡槽切换只记一次日志。</summary>
        static bool _pvpBankLogged;

        /// <summary>卡槽/关卡配置注入的**实验开关，当前关闭**。
        ///
        /// 关掉的原因：这几处抢时间窗口的写法会破坏所有关卡的选卡
        /// （用户反馈“有些关卡选不了卡”“选不了僵尸卡全部的关卡”）。
        /// 正确做法应该先把游戏自己的卡槽机制读清楚（源码在
        /// 魔改版mod\魔改版源码\GDScript源码\scripts），再按它的机制实现 ——
        /// 而不是靠转储方法名猜哪个 API 能用。
        /// 关掉后至少不会再把原本能用的关卡选卡弄坏。</summary>
        const bool PvpCardExperiment = true;
        /// <summary>已经换过卡槽的那个 levelConfig 实例。
        /// ★ 必须判实例：ApplyForceLevelFeatures 在 featureData 不是字典时会提前 return，
        ///   不会置 _forceLevelApplied，于是本帧失败下帧重试 —— 没有这层判重就会每帧重建一次卡槽数组。</summary>
        static object _pvpBankLcRef;
        /// <summary>“已进入换卡槽注入窗口”的诊断只报一次。</summary>
        static bool _pvpReachLogged;
        /// <summary>小推车开关只处理一次/只记一次日志。</summary>
        static bool _pvpMowerLogged;
        /// <summary>持续清理小推车的计时（每 60 帧扫一次场景）。</summary>
        static int _pvpMowerTimer;
        /// <summary>PreSpawn / PacketBank 每关只改一次。</summary>
        static bool _pvpPreSpawnDone, _pvpBankDone;
        /// <summary>僵尸卡是否已经灌进实时卡槽。</summary>
        static bool _pvpTrayDone;

        /// <summary>把僵尸卡灌进**实时卡槽**（TowerDefenseInGamePacketBank.SetVirtualizedPackets）。
        ///
        /// ★★ 为什么改成这个：之前改 levelConfig 注定没用 —— 日志原话
        ///    “battleGraphReady 已为 true —— 注入窗口已经错过了”。
        ///    进关加载那几帧帧驱动根本不在跑，等我恢复时图早就建好了，窗口必然错过。
        ///    而 SetVirtualizedPackets 是游戏自己的卡槽 API，任何时候都能调，不依赖时机。
        ///
        /// 另外游戏自带 PACKET_BANK_ZOMBIE_PANEL（僵尸卡槽面板），
        /// 说明“僵尸卡槽”本身就是原生概念，只是关卡给它的列表是空的。</summary>
        /// <summary>按**反编译出的真实逻辑**换僵尸卡槽。
        ///
        /// 反编译 `TowerDefenseBattleFeaturePacketBank.GameInit` 后的真实顺序：
        ///     PacketBankInit();
        ///     if (TowerDefenseManager.Instance.IsIZMMode() || IsIZM2Mode()) CategoryChoose("Zombie");
        ///     else CategoryChoose("White", true);
        /// 而 PacketBankInit 里真正取数据的是：
        ///     SetPacketBankData(TowerDefenseManager.GetPacketBankData(config.packetBankType));
        ///
        /// ★ 三个之前猜错的地方：
        ///   1. 字段叫 `packetBankType`（不是我猜的 packetBank），而且它在
        ///      **TowerDefenseBattleFeatureSeedBank.config** 上，**不在 levelConfig 上** ——
        ///      我之前改 levelConfig 什么都没发生，就是因为改错了对象。
        ///   2. 顺序是 PacketBankInit → SetPacketBankData → CategoryChoose，不能反。
        ///   3. `PacketListChoose` 不是干这个的（那是玩家选完卡提交用的）。</summary>
        static bool _pvpTrayV3Done;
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
                if (bank == null) return;   // feature 还没建好，下次再试
                var bt = bank.GetType();

                // ① 拿 SeedBank feature（卡槽模式与卡包名都在它 config 上）
                object seed = null;
                try
                {
                    // ★ 改用 NetGetFeature（control.featureDictionary，项目里已经在用的取法）。
                    //   原来走 bank.GetType().GetMethod("GetFeature") —— 日志就是死在“找不到 GetFeature”。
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

                // ② 选一个真的含僵尸卡的卡包
                string bankName = PvpBestZombieBankName();
                if (string.IsNullOrEmpty(bankName)) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 找不到含僵尸卡的卡包"); Bootstrap.FlushLog(); return; }

                // ★★ packetBankType 在 **PacketBank feature 自己的 config** 上，
                //    不是在 SeedBank.config 上（PacketBankInit 里写的是 config.packetBankType，
                //    那个 config 是 feature 自己的成员）。上一版写到 seed.config 上 —— 对象错了，
                //    所以字段写了也没用，僵尸分类仍是空的。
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

                // ③ 直接调 PacketBankInit —— 它会自己读 packetBankType 并完成
                //    SetPacketBankData + CategoryChoose（IZM 时选 Zombie）。
                var pbi = bt.GetMethod("PacketBankInit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (pbi == null) { _pvpTrayV3Done = true; Bootstrap.Log("卡槽V3: 找不到 PacketBankInit"); Bootstrap.FlushLog(); return; }
                pbi.Invoke(bank, null);

                // ④ 兜底：再显式设一次数据并切分类（顺序与源码一致）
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

        static string _pvpBestBank;
        static bool _pvpBestBankTried;
        /// <summary>在所有卡包里挑一个僵尸卡最多的（返回包名）。
        /// 和 GetPacketIds(false) 用的是同一条已验证路径（TOWERDEFENSE_PACKETBANKS + GetZombieList）。</summary>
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
                if (bank == null) return;   // 卡槽 feature 还没建好，下次再试

                var bt = bank.GetType();
                var ids = NetPvp.ZombieTrayIds();
                var arr = new Godot.Collections.Array();
                for (int i = 0; i < ids.Count; i++)
                {
                    var cc = GetConfig(ids[i]);
                    // Godot 的 Array.Add 只收 Variant，配置是 GodotObject 派生（隐式转换到 Variant）
                    if (cc is Godot.GodotObject go) arr.Add(go);
                }
                if (arr.Count == 0) { _pvpTrayDone = true; Bootstrap.Log("卡槽: 僵尸卡配置全为空"); Bootstrap.FlushLog(); return; }

                // PacketBankInit 会按关卡数据重建卡槽，所以必须先建再灌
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

                // 退化路径：老的 SetVirtualizedPackets（实测能调用成功但界面不跟随）
                var svp = bt.GetMethod("SetVirtualizedPackets", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (svp == null) { _pvpTrayDone = true; Bootstrap.Log("卡槽: " + bt.Name + " 上既没有 PacketListChoose 也没有 SetVirtualizedPackets"); Bootstrap.FlushLog(); return; }
                svp.Invoke(bank, new object[] { arr });
                _pvpTrayDone = true;
                Bootstrap.Log("对战：已把 " + arr.Count + " 张僵尸卡灌入卡槽（退化路径 SetVirtualizedPackets）");
                Bootstrap.FlushLog();
            }
            catch (Exception ex) { _pvpTrayDone = true; Bootstrap.Log("卡槽异常: " + ex.GetType().Name + " " + ex.Message); Bootstrap.FlushLog(); }
        }

        /// <summary>把关卡配置里「某对象下的条目数组」填成指定名字列表。
        ///
        /// 条目形状取自 docs/level-format-analysis.md：
        ///   PreSpawn.Packet   → { "Name": "ZombieTarget", ... }
        ///   PacketBank.Packet → { "PacketName": "ZombieNormal", ... }
        /// 两个名字都试，哪个能写进去用哪个。
        /// ★ 这是在用**游戏自己的**生成/卡槽机制，而不是我反射调 Plant 硬生成 ——
        ///   后者实测返回 true 但实体会掉地（场景扫描恒为僵尸数=0）。</summary>
        static bool PvpFillEntryArray(object owner, string objField, string objField2, string arrField, string[] names, out string err)
        {
            err = "";
            try
            {
                object target = owner;
                // 先找到「装着数组的那个对象」：字段本身是数组就直接用，否则取它的值再找数组字段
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

        /// <summary>换卡槽没生效时把**卡在哪一步**说出来（只报一次）。
        /// 之前所有提前 return 都是静默的，日志里根本看不出是“没走到”还是“走到了但阵营不对”。</summary>
        static void PvpDiag(string why)
        {
            if (!NetPvp.Active || _pvpReachLogged) return;
            // ★ 必须进了战斗关才报：否则第一帧（还在主菜单，control 必然为空）
            //   就把这一次机会用掉了，日志里只剩“CurrentControl 为空”这种没用的信息。
            if (!NetIsInBattleLevel()) return;
            _pvpReachLogged = true;
            Bootstrap.Log("对战换卡槽: 未生效 —— " + why);
            Bootstrap.FlushLog();
        }

        /// <summary>强制关卡功能（每关一次）：在关卡 feature 创建前（_battleGraphReady=false 窗口）向 levelConfig 注入：
        /// - ForceFog：featureData["Fog"] + fogManager(open=true) → 关卡加载时生成迷雾
        /// - CanChooseAll：NewConfig 直接改 featureData（OldConfig 走 getter 注入，此处也顺手兜底）
        /// 注意：老格式 OldLevelInit 会先 ExportToFeatureProcess() 重建 featureData，所以必须同时设字段（fogManager/_packetBankMethod）。</summary>
        static void ApplyForceLevelFeatures(Node root)
        {
            try
            {
                if (_forceLevelApplied) { PvpDiag("本关已经注入过了(_forceLevelApplied=true)"); return; }
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { PvpDiag("拿不到 TowerDefenseManager"); return; }
                object control = null;
                try
                {
                    var cp = _tdmType.GetProperty("CurrentControl", BindingFlags.Public | BindingFlags.Static);
                    if (cp != null) control = cp.GetValue(null);
                }
                catch { }
                if (control == null) { PvpDiag("CurrentControl 为空（战斗还没开始）"); return; }   // 战斗还没开始
                // 关卡切换检测：control 变化（旧 control 销毁/新关卡）→ 重置注入标志
                if (!ReferenceEquals(_forceLvControlRef, control)) { _forceLvControlRef = control; _forceLevelApplied = false; }
                // 场景变化检测（control 可能复用 → 引用重置不可靠）：CurrentScene 类型变化时重置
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
                if (readyF == null) { PvpDiag("找不到 _battleGraphReady 字段"); return; }
                bool ready = (bool)readyF.GetValue(control);
                if (ready) { PvpDiag("battleGraphReady 已为 true —— 注入窗口已经错过了"); return; }   // 已过 feature 窗口
                var lc = FindPropOrFieldVal(control, "levelConfig");
                if (lc == null) { PvpDiag("拿不到 levelConfig"); return; }

                // 到达注入窗口：把阵营与字段情况一次性打出来
                if (NetPvp.Active && !_pvpReachLogged)
                {
                    _pvpReachLogged = true;
                    Bootstrap.Log("对战换卡槽: 已进入注入窗口，阵营=" + NetSession.MyFaction +
                                  "，类型=" + lc.GetType().Name +
                                  "，有 packetBankList=" + (FindFieldInfo(lc, "packetBankList") != null));
                    Bootstrap.FlushLog();
                }

                // ---- 对战：关掉小推车 ----
                //   用户要求"删除小推车以免把标靶压死"。
                //   ★ 游戏关卡本来就带这个开关（docs/level-format-analysis.md 里 27 个关卡样本中
                //     `"MowerUse": false` 反复出现），不用去场景里找小推车节点删。
                if (NetPvp.Active && !_pvpMowerLogged)
                {
                    try
                    {
                        // ★ 用游戏自己的接口，不再去场景里找节点删。
                        //   转储发现 CommandManager 上就有：
                        //     RemoveAllMowers() / RestoreAllMowers()
                        //   还有 TowerDefenseManager.GetMowerFeature()/CreateMower(line)，
                        //   小推车节点类型是 TowerDefenseMowerDefault / TowerDefenseMowerSun 等。
                        string me;
                        if (PvpRemoveAllMowers(out me))
                        {
                            _pvpMowerLogged = true;
                            Bootstrap.Log("对战：已用 CommandManager.RemoveAllMowers() 删除小推车");
                            Bootstrap.FlushLog();
                        }
                        else
                        {
                            _pvpMowerLogged = true;
                            Bootstrap.Log("对战：删小推车失败 —— " + me);
                            Bootstrap.FlushLog();
                        }
                        var mf = FindFieldInfo(lc, "mowerUse");
                        if (mf == null) mf = FindFieldInfo(lc, "MowerUse");
                        if (mf != null && (mf.FieldType == typeof(bool) || mf.FieldType == typeof(Boolean)))
                        {
                            mf.SetValue(lc, false);
                            _pvpMowerLogged = true;
                            Bootstrap.Log("对战：已关闭小推车（MowerUse=false）");
                            Bootstrap.FlushLog();
                        }
                        else if (!_pvpMowerLogged)
                        {
                            _pvpMowerLogged = true;
                            Bootstrap.Log("对战：找不到 mowerUse 字段（类型=" + lc.GetType().Name + "）");
                            Bootstrap.FlushLog();
                        }
                    }
                    catch { }
                }

                // ---- ★ 标靶僵尸：用游戏自己的 PreSpawn 预置 ----
                //   游戏关卡格式本来就有这个（文档里 PreSpawn.Packet 的条目形如
                //   { "Name": "RuneStones", "CharacterOverride": {...} }），
                //   关卡初始化时由游戏自己生成，不用我反射调 config.Plant。
                if (PvpCardExperiment && NetPvp.Active && !_pvpPreSpawnDone)
                {
                    _pvpPreSpawnDone = true;
                    string e1;
                    if (PvpFillEntryArray(lc, "preSpawn", "PreSpawn", "packet", new string[] { NetPvp.TargetZombieKey }, out e1))
                    {
                        NetPvp.TargetPlacedByLevel = true;
                        Bootstrap.Log("对战：已用 PreSpawn 预置标靶僵尸 " + NetPvp.TargetZombieKey);
                    }
                    else Bootstrap.Log("对战：PreSpawn 预置标靶失败 —— " + e1);
                    Bootstrap.FlushLog();
                }

                // ---- ★ 对战模式：僵尸方的卡槽换成僵尸卡 ----
                //   用户要的是"像选植物那样选僵尸"，不要再弄浮窗。
                //
                //   ★ 上一版猜了个 packetBank 字符串字段 —— 那是错的，关卡配置里根本没有这个字段。
                //     （确实有个 get_packetBankMethod 属性，但它是 int 枚举 PRESET/CHOOSE，
                //       决定"卡槽怎么来"，不是卡包名）。所以那次改动安静地什么都没做，
                //       日志里自然也就没有那一行 —— 这次先查清了字段名再写。
                //   真正可用的字段是：
                //     _packetBankMethod : enum   —— PRESET(固定卡槽) / CHOOSE(进关先弹选卡界面)
                //     packetBankList    : 卡的数组 —— **游戏就是拿它填卡槽的**
                //   （"自制关卡"功能已经在用这两个字段往卡槽里塞咖啡豆，是验证过的路径。）
                //   时机：必须在 battleGraphReady 之前（本函数本就在这个窗口），否则卡槽已经建好了。
                if (PvpCardExperiment && NetPvp.Active && NetSession.MyFaction == NetFaction.Zombie
                    && !ReferenceEquals(_pvpBankLcRef, lc))
                {
                    _pvpBankLcRef = lc;
                    try
                    {
                        var listF = FindFieldInfo(lc, "packetBankList");
                        var bmF = FindFieldInfo(lc, "_packetBankMethod");
                        if (listF != null && listF.FieldType.IsArray)
                        {
                            var ids = NetPvp.ZombieTrayIds();
                            var elem = listF.FieldType.GetElementType();
                            var arr = System.Array.CreateInstance(elem, ids.Count);
                            int n = 0;
                            for (int i = 0; i < ids.Count; i++)
                            {
                                var cc = GetConfig(ids[i]);
                                if (cc == null) continue;
                                try { arr.SetValue(cc, n++); } catch { }
                            }
                            if (n > 0)
                            {
                                if (n != arr.Length)
                                {
                                    var trim = System.Array.CreateInstance(elem, n);
                                    System.Array.Copy(arr, trim, n);
                                    arr = trim;
                                }
                                listF.SetValue(lc, arr);
                                // 固定卡槽：不设的话游戏会先弹原版选卡界面（列的是植物卡，与僵尸方无关）
                                if (bmF != null && bmF.FieldType.IsEnum)
                                {
                                    bool ok = false;
                                    try { bmF.SetValue(lc, Enum.Parse(bmF.FieldType, "PRESET", true)); ok = true; } catch { }
                                    if (!ok) { try { bmF.SetValue(lc, System.Enum.ToObject(bmF.FieldType, 2)); } catch { } }
                                }
                                if (!_pvpBankLogged)
                                {
                                    _pvpBankLogged = true;
                                    Bootstrap.Log("对战模式：僵尸方卡槽已换为僵尸卡 " + n + " 张（走原版卡槽）");
                                }
                            }
                            else if (!_pvpBankLogged)
                            {
                                _pvpBankLogged = true;
                                Bootstrap.Log("对战模式：僵尸方卡槽没配上（GetConfig 全为空，类型=" + lc.GetType().Name + "）");
                            }
                        }
                        else if (!_pvpBankLogged)
                        {
                            _pvpBankLogged = true;
                            Bootstrap.Log("对战模式：找不到 packetBankList（类型=" + lc.GetType().Name +
                                          "，字段=" + (listF != null) + "，是数组=" + (listF != null && listF.FieldType.IsArray) + "）");
                        }
                    }
                    catch (Exception ex) { Bootstrap.Log("对战换卡槽异常: " + ex.Message); }
                }

                var fd = FindPropOrFieldVal(lc, "featureData");
                if (!(fd is System.Collections.IDictionary fdDict)) return;
                bool oldStyle = lc.GetType().Name.Contains("TowerDefenseLevelConfig") && !lc.GetType().Name.Contains("New");
                bool isOld = lc.GetType().Name == "TowerDefenseLevelConfig";

                // ---- 强制迷雾 ----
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
                        // 老格式：设 fogManager 字段，ExportToFeatureProcess 会自动生成 featureData["Fog"]
                        if (isOld) TrySetField(lc, "fogManager", fogMgr);
                        // 直接写 featureData（新格式用）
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

                // ---- 强制选卡（CanChooseAll）----
                if (ModSettings.CanChooseAll)
                {
                    // 移除传送带/种子雨模式，改选卡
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

                // ---- 强制手套（GloveMode：注入 featureData["Glove"]，游戏正常初始化加载原生 GloveManager 场景）----
                // 原理：featureData["Glove"] 存在 → 游戏 NewLevelInit 正常 AddFeature + GameInit + GameStart（全程游戏驱动，async 正确 await）
                // → Init 加载 GLOVE_MANAGER 场景 + InitializeManager 初始化按钮 + 创建 GlovePickTool。
                // 注意：不要手动 AddFeature/GameInit/GameStart（与游戏自身流程冲突会重复创建/初始化失败）
                if (ModSettings.GloveMode)
                {
                    if (!fdDict.Contains("Glove"))
                    {
                        fdDict["Glove"] = new Godot.Collections.Dictionary();
                        Bootstrap.Log("强制手套: 已注入 Glove featureData（原生手套）");
                    }
                    // 老格式兜底：写存档标记（游戏读存档路径也能识别手套已开启）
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

        /// <summary>无视红线：红线（警戒线）区域也能种植物/僵尸——把树里的 WarningLine 检测节点 ProcessMode 置 Disabled
        /// （红线区域不再限制/触发），并把 mapFeature.stripeRow 设为 -1（ProcessPacketPick 里 stripeRow==-1 时跳过红线种植限制，
        /// 植物/僵尸在红线两边都能种；红线视觉由 WarningLine 节点负责，不受影响）。</summary>
        static void ApplyIgnoreRedLine(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                RedLineWalk(start);
                // 关键：mapFeature.stripeRow = -1 → 种植时红线判断（stripeRow != -1 才生效）整体跳过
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
                        try { child.Set("process_mode", 3); } catch { }   // Disabled：红线检测区域完全失效
                    }
                }
                catch { }
                RedLineWalk(child);
            }
        }

        /// <summary>沿基类链找字段。</summary>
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

        /// <summary>沿基类链设置字段值。</summary>
        static void TrySetField(object obj, string name, object val)
        {
            try
            {
                var f = FindFieldRec(obj.GetType(), name);
                if (f != null) f.SetValue(obj, val);
            }
            catch { }
        }

        /// <summary>趣味 Q弹模式：植物+僵尸有节奏地向下压扁 / 向上拉伸（只 Y 轴，左右不变）。
        /// 用 Q弹专用缓存（每 30 帧刷新一次），每帧直接设置 Scale——避免每帧全树遍历导致的卡顿/瞬间暂停。</summary>
        static bool _squashDiag;
        static void ApplyPlantSquash(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                // 每 30 帧或缓存空时刷新角色列表（一次遍历，避免每帧遍历卡顿）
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
                // Q弹：Y 压缩（X 保持原值）；果冻：Y 压缩 + X 左右摇摆（更快频率，抽搐感）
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
                        // 果冻：X 也摇摆（左右扭动）+ Y 压缩（更抽搐）
                        float sx = 1f + 0.35f * Mathf.Sin(ph * 2f);
                        n2.Scale = new Vector2(sx, sy);
                    }
                    else
                    {
                        n2.Scale = new Vector2(n2.Scale.X, sy);   // X 保持，只改 Y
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

        /// <summary>炮类无冷却：玉米加农炮/南瓜炮等 CannonComponent 装填清零（restTime/剩余计时/_canFire）。</summary>
        // ── 炮类统一处理（2026-09-24 重写）：换炮弹 / 一次多发 / 无冷却 ──────────
        //
        // ★★ 为什么不再走场景树：旧实现每轮 Node.GetChildren(true) 递归整棵场景树，
        //    炮本身只占其中几个节点，性价比极低（而且频率拉到 5 帧后就明显卡了）。
        //    植物缓存 _cachePlants 里已经有炮节点，直接用它。
        //    代价：新种下的炮最多等一个缓存周期（~1 秒）才被处理，对这三种功能无所谓。
        //
        // ★★ 发射检测与清冷却的先后顺序不能反：
        //    TryProcessCannon 里先读 _restTimerRemaining 判断「是不是刚发射」，再清冷却。
        //    反过来的话刚发射那一下的 restTime 会被当场抹掉，永远检测不到发射。
        static readonly System.Collections.Generic.Dictionary<Type, System.Reflection.FieldInfo[]> _cannonFieldCache = new();
        static readonly System.Collections.Generic.Dictionary<ulong, double> _cannonPrevRemain = new();
        static readonly System.Collections.Generic.List<object> _cannonBurstQueue = new();
        static int _cannonProjLog;
        static int _cannonBurstLog;

        static void ApplyCannonNoCooldown(Node root)
        {
            int count = 0;
            foreach (var n2 in _cachePlants)
            {
                if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                try { if (TryProcessCannon(n2)) count++; } catch { }
            }
            FlushCannonBurst();
            if (++_cannonLogTimer >= 240)
            {
                _cannonLogTimer = 0;
                Bootstrap.Log("炮类: 炮=" + count + " 无冷却=" + ModSettings.CannonNoCooldown
                    + " 多发=" + ModSettings.CannonMultiShot + " 换弹=" + (ModSettings.BulletType ?? ""));
            }
        }

        /// <summary>对一个炮节点做三件事，返回是否命中一个炮。
        /// ① 发射检测（供多发用）② 换炮弹 ③ 无冷却。</summary>
        static bool TryProcessCannon(object obj)
        {
            try
            {
                var cc = FindFieldVal(obj, "_cannonComponent");
                if (cc == null) cc = FindFieldVal(obj, "cannonComponent");   // PumpkinCannon 等是 public cannonComponent
                if (cc == null)
                {
                    // 0.32：组件挂在 ComponentManager 里，植物节点不一定有字段
                    var cm0 = FindFieldVal(obj, "componentManager");
                    if (cm0 != null) cc = FindComponentByTypeName(cm0, "CannonComponent");
                }
                if (cc == null) return false;
                if (cc is GodotObject g0 && !GodotObject.IsInstanceValid(g0)) return false;
                var t = cc.GetType();
                if (!_cannonFieldCache.TryGetValue(t, out var fs))
                {
                    fs = new System.Reflection.FieldInfo[]
                    {
                        t.GetField("_restTimerRunning", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
                        t.GetField("_restTimerRemaining", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
                        t.GetField("restTime", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
                        t.GetField("projectileData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
                    };
                    _cannonFieldCache[t] = fs;
                }
                var runF = fs[0]; var remF = fs[1]; var restF = fs[2]; var pdF = fs[3];
                if (runF == null || remF == null) return false;

                bool running = runF.GetValue(cc) is bool rb && rb;
                double remaining = remF.GetValue(cc) is double rd ? rd : 0.0;
                double restTime = (restF != null && restF.GetValue(cc) is double rt) ? rt : 0.0;
                ulong cid = cc is GodotObject go ? go.GetInstanceId() : 0UL;

                // ① 发射检测：冷却期间 _restTimerRemaining 是单调递减的，突然变大 =
                //    游戏刚调过 StartRestTimer(restTime) = 刚开了一炮。
                bool justFired = false;
                if (cid != 0 && running && restTime > 0.01)
                {
                    if (_cannonPrevRemain.TryGetValue(cid, out var prev)
                        && remaining > prev + 0.02 && remaining >= restTime * 0.8)
                        justFired = true;
                    _cannonPrevRemain[cid] = remaining;
                }

                // ② 换炮弹（用户选了自定义子弹类型时生效）
                TryOverrideCannonProjectile(cc, pdF);

                // ③ 多发：刚开火 → 排队补发 N-1 发（统一在遍历结束后消费，避免边遍历边改状态）
                if (justFired && ModSettings.CannonMultiShot > 1)
                {
                    int extra = ModSettings.CannonMultiShot - 1;
                    for (int i = 0; i < extra; i++) _cannonBurstQueue.Add(cc);
                    if (_cannonBurstLog++ % 20 == 0) Bootstrap.Log("炮类多发: 补发 " + extra + " 发");
                }

                // ④ 无冷却（必须放最后，见上面 ★★）
                if (ModSettings.CannonNoCooldown && running && remaining > 0.0)
                    remF.SetValue(cc, 0.0);

                return true;
            }
            catch { }
            return false;
        }

        /// <summary>把炮自己的炮弹换成用户选的子弹类型。
        ///
        /// ★★ 为什么「子弹类型修改」对炮不生效：那个功能改的是【已经在飞的子弹】的 config
        ///    （BulletField._data 里的活动子弹），而炮的炮弹是开火那一刻才用
        ///    CannonComponent.projectileData 现场 BuildConfig() 出来的 —— 两边根本不是同一个东西。
        ///    这正是「选了寒冰炮弹、炮里还是普通炮弹」的原因。
        ///
        /// 正确入口就是 projectileData：看 ApplyDefinitionOnce 的 IL，它是
        ///     Definition.projectileData.Duplicate()
        /// 即每个炮组件自己一份副本，改它不会波及别的炮（包括僵尸的炮）。
        /// 又因为 BuildConfig() 会把结果缓存进 _cachedConfig，改完 projectileName
        /// 必须调 InvalidateConfigCache()，否则依然用旧炮弹。
        /// 另外 _configured 保证 ApplyDefinitionOnce 只跑一次，不会把我们改的值盖回去。</summary>
        static void TryOverrideCannonProjectile(object cc, System.Reflection.FieldInfo pdF)
        {
            try
            {
                var want = ModSettings.BulletType;
                if (string.IsNullOrEmpty(want)) return;
                if (pdF == null) return;
                var pd = pdF.GetValue(cc);
                if (pd == null) return;
                var pt = pd.GetType();
                var nameF = pt.GetField("projectileName", BindingFlags.Public | BindingFlags.Instance);
                if (nameF == null) return;
                var cur = nameF.GetValue(pd);
                string curS = cur != null ? cur.ToString() : null;
                if (curS == want) return;   // 已经是目标炮弹，不重复设置（省掉 InvalidateConfigCache 的开销）
                nameF.SetValue(pd, new StringName(want));
                var inv = pt.GetMethod("InvalidateConfigCache", Type.EmptyTypes);
                if (inv != null) { try { inv.Invoke(pd, null); } catch { } }
                // ★ 校验：炮弹 id 非法时 BuildConfig() 返回 null → 炮开火打不出任何东西（表现就是"炮不能用"）
                var bc = pt.GetMethod("BuildConfig", Type.EmptyTypes);
                if (bc != null)
                {
                    object built = null;
                    try { built = bc.Invoke(pd, null); } catch { built = null; }
                    if (built == null)
                    {
                        nameF.SetValue(pd, cur);
                        if (inv != null) { try { inv.Invoke(pd, null); } catch { } }
                        if (_cannonProjLog++ % 20 == 0) Bootstrap.Log("炮类换弹: " + want + " 不是合法炮弹，已还原");
                        return;
                    }
                }
                if (_cannonProjLog++ % 20 == 0) Bootstrap.Log("炮类换弹: " + curS + " → " + want);
            }
            catch { }
        }

        /// <summary>消费多发补发队列。每轮最多补 2 发：一帧内连调太多次会让炮的状态机
        /// 来不及走完一次 Fire 流程，反而打不出来。</summary>
        static void FlushCannonBurst()
        {
            if (_cannonBurstQueue.Count == 0) return;
            int n = Math.Min(2, _cannonBurstQueue.Count);
            for (int i = 0; i < n; i++)
            {
                object cc = _cannonBurstQueue[0];
                _cannonBurstQueue.RemoveAt(0);
                try
                {
                    if (cc is GodotObject g && !GodotObject.IsInstanceValid(g)) continue;
                    var t = cc.GetType();
                    var fa = t.GetMethod("FireAt", new Type[] { typeof(Vector2) });
                    if (fa == null) continue;
                    var tp = t.GetField("targetPos", BindingFlags.Public | BindingFlags.Instance);
                    Vector2 pos = (tp != null && tp.GetValue(cc) is Vector2 v) ? v : Vector2.Zero;
                    // 补发前先清冷却：还在 Rest 的话游戏会拒绝这次 FireAt
                    var remF = t.GetField("_restTimerRemaining", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (remF != null) remF.SetValue(cc, 0.0);
                    fa.Invoke(cc, new object[] { pos });
                }
                catch { }
            }
        }

        /// <summary>攻速（独立逻辑）：由 patcher 注入到 AttackComponent.BatchUpdateValidated 开头，每帧直接控制 timer。
        /// timer 到 0 即触发攻击——倍率>1 每帧额外减 timer（加速），倍率<1 额外加（减速），纯倍率生效。</summary>
        public static void AccelerateTimer(object comp, double delta)
        {
            Probe();
            try
            {
                // 诊断：每 120 帧确认 AccelerateTimer 持续被调用
                if (++_accelCallCount >= 120)
                {
                    _accelCallCount = 0;
                    Bootstrap.Log("加速调用: comp=" + (comp != null ? comp.GetType().Name : "null") + " 植物=" + ModSettings.PlantAttackSpeed + " 僵尸=" + ModSettings.ZombieAttackSpeed);
                }
                var parent = FindFieldVal(comp, "parent");
                if (parent is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    // 植物/僵尸攻速都由 AccelerateTimer 每帧直接加速 timer（patcher 已注入 BatchUpdateValidated 开头，每帧触发可靠）。
                    // 僵尸不再跳过：改 attackInterval 的 ApplyZombieAttackSpeed 实测未生效（patcher 注释确认），且会双重加速。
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

        /// <summary>植物射速：由 patcher 注入到 FireComponent.PhysicsProcessValidated 开头。
        /// timer 是射击间隔倒计时（timer&lt;=0 才在 IdleProcessing 开火，Refresh 时重置为 fireInterval）。
        /// 每帧按倍率额外增减 timer —— 与僵尸攻速 AccelerateTimer 同一套思路，纯倍率、不持久改字段。
        /// ★ FireComponent.timer 是 Single：必须按 float 写，SetFieldVal(double) 会类型不匹配抛异常被吞。</summary>
        public static void AccelerateFireTimer(object comp, double delta)
        {
            try
            {
                if (comp == null) return;
                float mult = ModSettings.PlantAttackSpeed;
                if (mult <= 0.01f || Math.Abs(mult - 1.0f) < 0.001f) return;
                var t = comp.GetType();
                var fi = t.GetField("timer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (fi == null) return;
                bool isFloat = fi.FieldType == typeof(float);
                double cur = isFloat ? (float)fi.GetValue(comp) : (double)fi.GetValue(comp);
                if (cur <= 0.0) return;
                double nt = cur - delta * (mult - 1.0);
                fi.SetValue(comp, isFloat ? (object)(float)nt : (object)nt);
            }
            catch { }
        }

        /// <summary>炮类无冷却：由 patcher 注入到 CannonComponent.TickRestTimer 开头。
        /// 只清剩余时间（含暂停态的剩余），保留 _restTimerRunning —— TickRestTimer 会走官方
        /// 「remaining&lt;=0 → running=false → Timeout("Rest") → Charge 状态 → canFire=true」路径，
        /// 绝不会把炮卡在 Rest（旧实现直接改字段，若时机不对就永久不能用）。</summary>
        public static void CannonNoCooldownTick(object comp)
        {
            try
            {
                if (!ModSettings.CannonNoCooldown || comp == null) return;
                var t = comp.GetType();
                var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                var rem = t.GetField("_restTimerRemaining", bf);
                if (rem != null && rem.FieldType == typeof(double)) rem.SetValue(comp, 0.0);
                var prem = t.GetField("_pausedRestTimerRemaining", bf);
                if (prem != null && prem.FieldType == typeof(double)) prem.SetValue(comp, 0.0);
            }
            catch { }
        }

        /// <summary>攻速：由 patcher 以简单 call 模式注入到 AttackComponent.Refresh / BatchUpdateValidated 开头。</summary>
        public static void ApplyAttackSpeedPatch(object comp)
        {
            Probe();
            try
            {
                if (++_attackTick % 3 != 0) return;   // 每 3 帧处理一次（更快生效，仍节流性能）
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

        /// <summary>伤害缩放（实例层）：由 patcher 注入到 TowerDefenseCharacterInstance 的 double 伤害方法开头。
        /// 全关（血量=1 且无无敌）快速返回原值——僵尸受击每颗子弹都走这里，避免反射/日志卡住。</summary>
        public static double ScaleDamageInstance(object inst, double num)
        {
            if (ModSettings.PlantHP == 1.0f && ModSettings.ZombieHP == 1.0f &&
                !ModSettings.PlantInvincible && !ModSettings.ZombieInvincible)
                return num;
            double result = num;
            try
            {
                var character = FindFieldVal(inst, "character");
                if (character is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    // 血量倍率由 hitpointScale 实现（hitpoints 真正翻倍），伤害保持原值——不再除以倍率（否则伤害显示只剩 1~2 点）
                    if (camp == "Plant" && ModSettings.PlantInvincible) result = 0.0;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) result = 0.0;
                    if (++_ilScaleLogTimer >= 6000)
                    {
                        _ilScaleLogTimer = 0;
                        Bootstrap.Log("IL伤害缩放: camp=" + (camp ?? "null") + " 伤=" + num + "->" + result);
                    }
                }
            }
            catch { }
            return result;
        }

        /// <summary>无敌屏蔽（实例层）：由 patcher 注入到 TowerDefenseCharacterInstance 的攻击配置类伤害方法开头。
        /// 无敌全关时快速返回 false（零反射）——僵尸受击热路径。</summary>
        public static bool IsDamageBlockedInstance(object inst)
        {
            if (!ModSettings.PlantInvincible && !ModSettings.ZombieInvincible)
                return false;
            try
            {
                var character = FindFieldVal(inst, "character");
                if (character is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Plant" && ModSettings.PlantInvincible) return true;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) return true;
                    if (++_ilBlockLogTimer >= 6000)
                    {
                        _ilBlockLogTimer = 0;
                        Bootstrap.Log("IL无敌屏蔽: camp=" + (camp ?? "null"));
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
    }
}
