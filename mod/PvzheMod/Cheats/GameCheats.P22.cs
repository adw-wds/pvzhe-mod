using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 无法攻击 / 无法移动（由 patcher 注入，开关开时游戏方法直接 return） =====
        /// <summary>植物无法攻击开关（patcher 注入 FireComponent.IdleProcessing 开头调用，true 时 return）。</summary>
        public static bool ShouldPlantNoAttack() { return ModSettings.PlantNoAttack; }
        /// <summary>僵尸无法攻击开关（patcher 注入 AttackComponent.TryCommitContactTarget 开头调用，true 时 return false）。
        /// 僵尸攻击通过接触提交目标触发（不走 IdleProcessing），拦这里才能阻止僵尸咬人。
        /// 带 AttackComponent 实例，判断父角色是僵尸才拦（近战植物也用 AttackComponent）。</summary>
        public static bool ShouldZombieNoAttack(GodotObject comp)
        {
            if (!ModSettings.ZombieNoAttack) return false;   // 全关快速返回（CanAttack 是每帧热路径，零反射）
            try
            {
                if (comp == null) return false;
                var p = FindFieldVal(comp, "parent");
                if (p == null) return false;
                bool zombie = ESP.GetCamp((Node2D)p) == "Zombie";
                // 诊断：仅开关开启时打印一次调用情况，确认注入是否生效
                if (!_zNoAtkLogged)
                {
                    _zNoAtkLogged = true;
                    Bootstrap.Log("僵尸无法攻击: 注入生效 父=" + p.GetType().Name + " zombie=" + zombie);
                }
                return zombie;
            }
            catch { return false; }
        }
        static bool _zNoAtkLogged;
        /// <summary>僵尸无法移动开关（patcher 注入 GroundMoveComponent.BatchUpdate / TowerDefenseZombieBalloon.FlyProcessing 开头调用，true 时 return）。
        /// comp 可能是 GroundMoveComponent（有 parent 字段）或僵尸节点本身（气球 FlyProcessing 的 this），两者都判断父/自身是僵尸才拦。</summary>
        public static bool ShouldZombieNoMove(GodotObject comp)
        {
            try
            {
                if (comp == null) return false;
                var p = FindFieldVal(comp, "parent");
                if (p == null) p = comp; // 僵尸节点本身（气球 FlyProcessing 的 this）
                if (p == null) return false;

                // ★ 对战标靶必须**站住不动**（用户要求：掉没掉都得停住不动）。
                //   这句特意放在开关判定**之前**：联机时 CheatPolicy 会把所有修改器开关强制关掉，
                //   写成“开关开着才拦”的话，标靶在对战里永远不会停。
                if (NetPvp.Active && NetPvp.IsTargetZombie(p)) return true;

                if (!(ModSettings.ZombieNoMove || ModSettings.ZombiesFollowMouse)) return false;
                bool zombie = ESP.GetCamp((Node2D)p) == "Zombie";
                if (!_zNoMoveLogged)
                {
                    _zNoMoveLogged = true;
                    Bootstrap.Log("僵尸无法移动: 注入生效 comp=" + comp.GetType().Name + " parent=" + (p != null ? p.GetType().Name : "null") + " zombie=" + zombie);
                }
                return zombie;
            }
            catch (Exception ex)
            {
                if (!_zNoMoveLogged) { _zNoMoveLogged = true; Bootstrap.Log("僵尸无法移动: 异常 " + ex.GetType().Name + ": " + ex.Message); }
                return false;
            }
        }
        static bool _zNoMoveLogged;

        /// <summary>自动开火（全图锁敌）：让所有植物自动朝全图僵尸开火。
        /// 方法：放宽每棵植物的 FireComponent 检测配置（射程全图 SetCheckLength + checkAllLine + checkHeight=false + 冷却清零），
        /// 让游戏原生 IdleProcessing 检测并发射；同时**有僵尸时每 30 帧直接调 Fire() 强制开火**（兜底，不依赖检测）。</summary>
        static System.Collections.Generic.HashSet<ulong> _fireConfigured = new();
        static int _fireCfgTimer;
        static bool _fireDiagNoZombie, _fireDiagFired, _fireDiagErr;
        static void ApplyPlantAutoFire(Node root)
        {
            if (!ModSettings.PlantAutoFire) return;
            try
            {
                if (_fireCompType == null) _fireCompType = FindType("FireComponent");
                if (_fireCompType == null) return;
                // 用共享缓存：有僵尸才强制开火（避免空场刷子弹）；植物遍历缓存列表（不再每 30 帧全树遍历）
                bool hasZombie = _cacheZombies.Count > 0;
                // 每 30 秒清空缓存，让新出现的植物重新配置射程
                if (++_fireCfgTimer >= 1800) { _fireCfgTimer = 0; _fireConfigured.Clear(); }
                for (int i = 0; i < _cachePlants.Count; i++)
                {
                    var n2 = _cachePlants[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    EnablePlantFullFire(n2, hasZombie);
                }
            }
            catch { }
        }

        /// <summary>放宽单棵植物的射击组件（FireComponent）+ 有僵尸时每 30 帧强制开火。</summary>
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
                    // 诊断：一次性打印为什么找不到 FireComponent（定位自动开火失效）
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
                    return;   // 近战/无射击组件植物跳过
                }
                var ct = comp.GetType();
                // 无视行限制（checkAllLine = true）
                var clf = ct.GetField("checkAllLine", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (clf != null && clf.FieldType == typeof(bool) && !(bool)clf.GetValue(comp)) clf.SetValue(comp, true);
                // 无视高度限制（checkHeight = false，对空/对地都能打）
                var chf = ct.GetField("checkHeight", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (chf != null && chf.FieldType == typeof(bool) && (bool)chf.GetValue(comp)) chf.SetValue(comp, false);
                // 冷却清零（timer = 0，让 IdleProcessing 每帧都能检测）
                var tf = ct.GetField("timer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tf != null && tf.FieldType == typeof(float))
                {
                    float v = (float)tf.GetValue(comp);
                    if (v > 0f) tf.SetValue(comp, 0f);
                }
                // 新出现的植物：射程拉满全图（SetCheckLength，一次即可）
                ulong id = plant.GetInstanceId();
                if (_fireConfigured.Add(id))
                {
                    var sl = ct.GetMethod("SetCheckLength", new Type[] { typeof(float) });
                    if (sl != null) sl.Invoke(comp, new object[] { 2000f });   // 200→2000 真·全图（地图宽远超200）
                    Bootstrap.Log("全图开火已配置: " + plant.GetType().Name);
                }
                // 强制开火（兜底）：有僵尸时直接调 Fire() 生成子弹，不依赖游戏检测（保证"开了就开火"）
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
                    Bootstrap.Log("全图开火: 缓存无僵尸(_cacheZombies=" + _cacheZombies.Count + ") 植物=" + plant.GetType().Name + " — 有僵尸在场才会强制开火");
                }
            }
            catch { }
        }

        /// <summary>传送带加速送卡：找传送带功能，把 config.interval 缩短（更快送卡）。
        /// 开=压缩到 0.3，关=恢复记录的原值（config 是新关卡共享对象，否则关闭后仍生效）。
        /// 传送带 Process 每帧 timer+=delta，达到 interval 就 Spawn 一张卡。</summary>
        static void ApplyConveyorFast(Node root)
        {
            try
            {
                if (!ModSettings.ConveyorFast && !_convOrigSet) return;   // 全关且未改过：零反射快速返回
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
                // config 对象变化（新关卡）→ 重置原值记录
                if (!ReferenceEquals(_convCfgRef, cfg)) { _convCfgRef = cfg; _convOrigSet = false; }
                if (ModSettings.ConveyorFast)
                {
                    if (!_convOrigSet) { _convOrigVal = f.GetValue(cfg); _convOrigSet = true; }
                    if (f.FieldType == typeof(double))
                    {
                        double cur = (double)f.GetValue(cfg);
                        if (cur > 0.3) f.SetValue(cfg, 0.3);   // 送卡间隔缩到 0.3 秒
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
                    f.SetValue(cfg, _convOrigVal);   // 恢复原始间隔
                    _convOrigSet = false;
                    Bootstrap.Log("传送带加速已关闭，恢复 interval=" + _convOrigVal);
                }
            }
            catch { }
        }

        /// <summary>自动卡槽随机 / 篡改：进关卡后把底部种子卡槽（seed bank）里的卡替换成目标。
        /// 两种模式：
        /// ① 篡改模式（TrickEnabled 且目标卡池非空）：卡槽里凡是"不在目标池"的卡都替换成目标池卡
        ///    （每帧尝试，已符合目标的卡不再重复刷 → 不闪不卡）。传送带送卡 / 种子雨掉卡 / 老虎机掉卡
        ///    进入卡槽后也会立即变成目标卡。目标池可含僵尸卡（点了种出僵尸）。
        /// ② 纯随机模式（无目标池）：整槽随机成植物/僵尸（SeedBankRandomZombie）。
        ///    SeedBankEveryFrame=true → 1 帧 1 刷（极速闪换）；false → 约每秒 6 次。</summary>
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
                if (count > _lastSbCount) { _lastSbCount = count; _sbDone = false; _sbCursor = 0; }   // 新卡出现 → 重新处理
                // 篡改模式（有目标池）优先：用用户指定的植物/僵尸池；否则纯随机（植物或僵尸全池）
                var target = TrickPoolIds();
                bool useTrick = target.Count > 0;
                if (!useTrick)
                {
                    target = ModSettings.SeedBankRandomZombie ? GetPacketIds(false) : GetPacketIds(true);
                    if (target.Count == 0) { Bootstrap.Log("卡槽随机: 无卡池（" + (ModSettings.SeedBankRandomZombie ? "僵尸" : "植物") + "）"); return; }
                }
                // 收集场景里的卡（引用列表）。每帧重建，但只是装箱引用，远比下面那串反射便宜。
                var list = new System.Collections.Generic.List<object>();
                foreach (var p in en) list.Add(p);
                if (list.Count == 0) return;

                // ★ D 组优化：纯随机模式每帧只刷 1 张（轮转指针），把每帧开销从 O(N) 降到 O(1)。
                //   旧写法是「每 10 帧把整排卡全刷一遍」：那一帧内要做 N 次 Duplicate+Init+重建贴图
                //   （N≈10 时就是一帧 40+ 次反射调用）→ 明显掉帧；而且整排卡同时跳变，看着像闪屏。
                //   轮转后每帧只动一张，视觉上是连续流动的，也不再掉帧。
                //   篡改模式仍必须全刷：要保证每一张卡都落在目标池里，不能漏。
                System.Collections.Generic.List<object> batch;
                if (useTrick) batch = list;
                else
                {
                    if (_sbCursor >= list.Count) _sbCursor = 0;
                    batch = new System.Collections.Generic.List<object> { list[_sbCursor] };
                    _sbCursor = (_sbCursor + 1) % list.Count;
                }

                int changed = 0;
                int failed = 0;
                foreach (var packetShow in batch)
                {
                    if (packetShow == null || !GodotObject.IsInstanceValid((GodotObject)packetShow)) { failed++; continue; }
                    // 跳过正在选中/使用的卡（select=true，玩家正在拖/拿的卡不刷新 → 种下的是卡上显示的那张）
                    // D 组：SeedBankHandRandom 开则连手上拿着的卡也一起变（用户要求「手上也随机变」）
                    if (!ModSettings.SeedBankHandRandom)
                    {
                        try
                        {
                            var sel = FindPropOrFieldVal(packetShow, "select");
                            if (sel is bool sl && sl) continue;
                        }
                        catch { }
                    }
                    // 篡改模式：已符合目标池的卡不重复刷（避免每帧闪）
                    if (useTrick)
                    {
                        var ck = FindPropOrFieldVal(packetShow, "config");
                        var curKey = ck != null ? FindPropOrFieldVal(ck, "saveKey") as string : null;
                        if (curKey != null && target.Contains(curKey)) continue;
                    }
                    // 抽一张目标卡：固定模式=第 1 张；随机模式=池内随机
                    string id = (ModSettings.TrickFixedOnly && useTrick) ? target[0] : target[_rndSb.Next(target.Count)];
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
                    // 强制刷新显示：重建卡牌贴图 + 刷新预览（Init 的 CreateSprite 可能因 preview 未就绪跳过）
                    var rp = FindMethodByPrefix(packetShow.GetType(), "RefreshPreview", Type.EmptyTypes);
                    if (rp != null) { try { rp.Invoke(packetShow, null); } catch { } }
                    var ub = FindMethodByPrefix(packetShow.GetType(), "UpdateBackgroundTexture", Type.EmptyTypes);
                    if (ub != null) { try { ub.Invoke(packetShow, null); } catch { } }
                    // 验证：读回 config.saveKey 确认随机生效
                    var cfg2 = FindPropOrFieldVal(packetShow, "config");
                    var key = cfg2 != null ? FindPropOrFieldVal(cfg2, "saveKey") as string : null;
                    if (key == id) changed++;
                    else { failed++; Bootstrap.Log("卡槽随机: 卡未生效 期望=" + id + " 实际=" + key); }
                }
                // 日志不再每帧打：轮转模式累计到走完一轮（指针回到 0）时报一次
                if (useTrick)
                {
                    _sbDone = true;
                    if (changed > 0) Bootstrap.Log("卡槽随机: 成功 " + changed + " 失败 " + failed + " 张(目标池)");
                }
                else
                {
                    _sbDone = true;
                    _sbRoundChanged += changed;
                    if (_sbCursor == 0)
                    {
                        if (_sbRoundChanged > 0) Bootstrap.Log("卡槽随机: 一轮 " + list.Count + " 张，成功 " + _sbRoundChanged + " 失败 " + failed);
                        _sbRoundChanged = 0;
                    }
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("卡槽随机异常: " + ex.Message); }
        }

    }
}
