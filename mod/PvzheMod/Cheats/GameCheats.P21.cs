using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 共享角色缓存：所有需要遍历植物/僵尸的功能共用（每 60 帧刷新一次，避免各自全树遍历+反射——卡顿根因） =====
        static readonly System.Collections.Generic.List<Node2D> _cachePlants = new();
        static readonly System.Collections.Generic.List<Node2D> _cacheZombies = new();

        /// <summary>供 PlantEditor 等访问共享植物缓存（战斗场景点击命中检测用）。</summary>
        public static System.Collections.Generic.List<Node2D> GetPlantCache() { return _cachePlants; }

        /// <summary>供 EntityTools 等访问共享僵尸缓存。</summary>
        public static System.Collections.Generic.List<Node2D> GetZombieCache() { return _cacheZombies; }

        /// <summary>强制刷新场上角色缓存（不依赖任何功能开关——否则全关时缓存永不更新，实体列表刷不到）。</summary>
        public static void ForceRefreshRoleCache()
        {
            try
            {
                var tree = Godot.Engine.GetMainLoop() as SceneTree;
                var root = tree != null ? tree.Root : null;
                if (root == null) return;
                _cacheDirty = true;
                RefreshRoleCache(root);
            }
            catch { }
        }
        static int _cacheTimer;
        static bool _cacheDirty = true;
        static bool _cacheDiagLogged, _bjFollowLogged, _orbitDiagLogged;

        /// <summary>刷新共享角色缓存（每 60 帧一次，或场景变化时）。战斗树巨大，全树遍历每 60 帧一次可接受。</summary>
        // （旧的一炮多发依赖 fireNum 属性/字段，已确认 0.28 不存在，相关反射缓存一并移除）
        // 现在多发走 _cannonBurstQueue + FireAt 补发，见 TryProcessCannon。
        private static int _fullRangeTimer;
        private static int _crystalTimer;
        private static int _spawnMultTimer;
        static readonly System.Collections.Generic.Dictionary<Type, System.Collections.Generic.List<System.Reflection.PropertyInfo>> _rangeProps = new();

        /// <summary>全植物全图射程：把场上植物的射程属性（名含 Range/range）设为超大值（9999）。</summary>
        static void ApplyPlantFullRange()
        {
            try
            {
                foreach (var n2 in _cachePlants)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    var t = n2.GetType();
                    if (!_rangeProps.TryGetValue(t, out var props))
                    {
                        props = new System.Collections.Generic.List<System.Reflection.PropertyInfo>();
                        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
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
                            if (p.PropertyType == typeof(float)) p.SetValue(n2, 9999f);
                            else if (p.PropertyType == typeof(double)) p.SetValue(n2, 9999.0);
                            else if (p.PropertyType == typeof(int)) p.SetValue(n2, 9999);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        /// <summary>刷全场：所有格子（1-8 列 × 1-5 行）刷满指定类型。
        /// type: plant=植物 / zombie=僵尸 / prop=道具(掉落卡) / grave=墓碑。</summary>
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
                else { ids = GetPacketIds(true); }   // prop：刷掉落道具卡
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

        /// <summary>刷全场自选卡：用指定卡 id 刷满全场。isZombie=true 刷僵尸（SpawnCharacter），false 刷植物（SpawnPacketToScene）。
        /// ★ 行列改为**本关真实值**（原来硬编码 1-8 × 1-5，9 列关卡的最后一列永远刷不到）。</summary>
        public static int SpawnAllFieldWith(string id, bool isZombie, bool charm = false)
            => SpawnRegion(id, isZombie, charm, 1, 1, SpawnScope.Field);

        /// <summary>炮类一次发射多枚：把场上所有发射植物的 fireNum（发射数量）设为用户配置值。
        /// 覆盖玉米投手/卷心菜/西瓜/豌豆/喷菇/仙人掌等（原生支持 fireNum 的植物），反射缓存避免每帧开销。</summary>
        // ── 炮类一次多发（2026-09-24 重写）──────────────────────────────
        // ★★ 旧实现在这里遍历 _cachePlants 去设 "fireNum" 属性/字段。用 Mono.Cecil dump 主程序集
        //    确认过：TowerDefensePlant / TowerDefenseCharacter / AttackComponent / CannonComponent
        //    **全都没有 fireNum**（那是 0.26 时代的名字，0.28 已经不存在）。
        //    所以那个开关从上线起就没生效过 —— 这正是「一炮多发没用」的原因。
        //
        // 真正能用的做法：炮一次开火只产一颗炮弹（CannonComponent.FireAt → TryFireMarkerProjectile），
        // 天生没有「一次多颗」的开关，想多发只能【让它再开火几次】。所以：
        //   ① 轮询检测「刚发射」：炮发射时会 StartRestTimer(restTime)，把 _restTimerRemaining
        //      设回 restTime；它在冷却期间是单调递减的，所以「突然变大」就是刚开了一炮的信号。
        //   ② 把这个炮排进补发队列，随后每帧补一发 FireAt(targetPos)，直到补足 N 发。
        //   ③ 补发前把 _restTimerRemaining 清 0，否则游戏因为还在 Rest 而拒绝发射。
        // 发射检测必须发生在清冷却之前（TryProcessCannon 里的顺序就是这样）。

        static void RefreshRoleCache(Node root)
        {
            if (!_cacheDirty && ++_cacheTimer < 60) return;
            _cacheTimer = 0; _cacheDirty = false;
            _cachePlants.Clear(); _cacheZombies.Clear();
            try
            {
                var tree = root != null ? root.GetTree() : null;
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                WalkRoleCache(start);
            }
            catch { }
            // ★★ 掉落检测必须挂在这里：缓存刚刷新的那一瞬是唯一能可靠对比
            //   “上一轮见过 vs 这一轮还在”的时机。放到主循环里按帧调是没用的 ——
            //   缓存本身 60 帧才重建一次，中间那些帧看到的还是同一份快照。
            try { ApplyDrops(); } catch { }
            if (!_cacheDiagLogged) { _cacheDiagLogged = true; Bootstrap.Log("角色缓存: 植物=" + _cachePlants.Count + " 僵尸=" + _cacheZombies.Count); }
        }

        // ═══════════════ 掉落卡牌（2026-09-24 B 组） ═══════════════
        //
        // 判据是“从角色缓存消失”。
        // ★★ 为什么不挂 Die 而是用差分：PvzheMod 用的是 patcher 的**内置补丁表**，
        //   临时加一个 IL 钩子要改 patcher 并重新验证整套注入，风险和工作量大得多；
        //   而“实体从缓存里没了”这个信号现有代码本来就在用
        //   （ApplyCombatMods 靠它清理 _zombieLockPos），说明它足够可靠。
        //   代价：最坏有 1 秒延迟（缓存 60 帧重建一次），对掉落来说完全可以接受。
        static readonly System.Collections.Generic.Dictionary<ulong, Vector2> _dropSeenZombie = new();
        static readonly System.Collections.Generic.Dictionary<ulong, Vector2> _dropSeenPlant = new();
        static int _dropLogged;

        static void ApplyDrops()
        {
            DiffDrops(_cacheZombies, _dropSeenZombie, ModSettings.ZombieDropCard,
                      ModSettings.ZombieDropId, ModSettings.ZombieDropCount, "僵尸");
            DiffDrops(_cachePlants, _dropSeenPlant, ModSettings.PlantDropCard,
                      ModSettings.PlantDropId, ModSettings.PlantDropCount, "植物");
        }

        static void DiffDrops(System.Collections.Generic.List<Node2D> alive,
                              System.Collections.Generic.Dictionary<ulong, Vector2> seen,
                              bool on, string cfgId, int count, string what)
        {
            try
            {
                var now = new System.Collections.Generic.Dictionary<ulong, Vector2>();
                for (int i = 0; i < alive.Count; i++)
                {
                    var n = alive[i];
                    if (n == null || !GodotObject.IsInstanceValid(n)) continue;
                    try { now[n.GetInstanceId()] = n.GlobalPosition; } catch { }
                }

                // 只在开关打开时掉落；关闭时仍然要维护 seen，
                // 否则“关掉又打开”会把关闭期间死掉的一批一次性全补掉落。
                if (on && count > 0)
                {
                    foreach (var kv in seen)
                    {
                        if (now.ContainsKey(kv.Key)) continue;   // 还活着
                        DropCardsAt(kv.Value, cfgId, count, what);
                    }
                }
                seen.Clear();
                foreach (var kv in now) seen[kv.Key] = kv.Value;
            }
            catch (System.Exception ex) { Bootstrap.Log("掉落差分异常(" + what + "): " + ex.Message); }
        }

        /// <summary>在世界坐标处掉 count 张卡（cfgId 空则每张都随机）。</summary>
        static void DropCardsAt(Vector2 world, string cfgId, int count, string what)
        {
            try
            {
                var grid = WorldToNearGrid(world);
                if (grid.X < 1 || grid.Y < 1) return;
                int done = 0;
                for (int i = 0; i < count; i++)
                {
                    string id = string.IsNullOrWhiteSpace(cfgId) ? RandomPacketId() : cfgId;
                    if (string.IsNullOrEmpty(id)) continue;
                    if (SpawnPacketToScene(id, grid, false)) done++;
                }
                if (_dropLogged < 20)
                {
                    _dropLogged++;
                    Bootstrap.Log("掉落(" + what + "): 位置=" + grid + " 要=" + count + " 实=" + done
                                  + " 卡=" + (string.IsNullOrWhiteSpace(cfgId) ? "随机" : cfgId));
                }
            }
            catch { }
        }

        /// <summary>世界坐标 → 最近的合法格子。
        /// ★ 遍历本关所有格子取最近，而不是“扫世界坐标反推”——反推要扫一大片且谓词不单调
        ///   （见 NetGridToWorld 的注释），本作最多也就几十个格子，遍历一次很便宜。
        /// ★ 只在掉落时调用（不是每帧），所以不用担心反射开销。</summary>
        static Vector2I WorldToNearGrid(Vector2 world)
        {
            try
            {
                int cols = GetMapColCount(), rows = GetMapRowCount();
                int bx = 1, by = 1;
                float bd = float.MaxValue;
                bool found = false;
                for (int x = 1; x <= cols; x++)
                    for (int y = 1; y <= rows; y++)
                    {
                        var w = NetGridToWorld(new Vector2I(x, y));
                        if (w.X < -1e6f) continue;          // 非法格子
                        float d = (w - world).LengthSquared();
                        if (d < bd) { bd = d; bx = x; by = y; found = true; }
                    }
                return found ? new Vector2I(bx, by) : new Vector2I(0, 0);
            }
            catch { return new Vector2I(0, 0); }
        }

        /// <summary>从当前分类的卡牌列表里随机取一个 ID（掉落留空时用）。</summary>
        static string RandomPacketId()
        {
            try
            {
                // 掉落默认随机植物卡（僵尸卡刷成“实物”容易把场面搞爆）
                var ids = GetPacketIds(true);
                if (ids == null || ids.Count == 0) return null;
                return ids[GD.RandRange(0, ids.Count - 1)];
            }
            catch { return null; }
        }

        static void WalkRoleCache(Node node)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    try
                    {
                        if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                        {
                            var camp = ESP.GetCamp(n2);
                            if (camp == "Plant") _cachePlants.Add(n2);
                            else if (camp == "Zombie") _cacheZombies.Add(n2);
                        }
                    }
                    catch { }
                    WalkRoleCache(child);
                }
            }
            catch { }
        }

        static void ApplyCombatMods(Node root)
        {
            try
            {
                // 僵尸无法移动关闭时：清空位置锁定（让僵尸恢复自由移动）
                if (!ModSettings.ZombieNoMove && _zombieLockPos.Count > 0)
                    _zombieLockPos.Clear();
                // 用共享缓存（60 帧刷新）——不再每 5 帧全树遍历+反射
                _seenZombiesThisPass.Clear();
                foreach (var n2 in _cacheZombies)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    _seenZombiesThisPass.Add(n2.GetInstanceId());
                    // 僵尸攻速：由 AccelerateTimer（注入 AttackComponent.BatchUpdateValidated 开头）每帧直接加速 timer。
                    // ApplyZombieAttackSpeed 改 attackInterval 实测未生效且与 AccelerateTimer 双重加速 → 移除（2026-08-23）
                    if (ModSettings.ZombieHP != 1.0f || ModSettings.ZombieInvincible) ApplyHP(n2, ModSettings.ZombieHP, ModSettings.ZombieInvincible);
                    if (ModSettings.ZombieNoMove) ApplyZombieNoMovePos(n2);
                }
                foreach (var n2 in _cachePlants)
                {
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    // 植物射速：无条件调用（内部处理 mult=1 时恢复原值——关闭后必须还原，否则持久改过的 fireInterval 保持高射速）
                    ApplyAttackSpeed(n2, ModSettings.PlantAttackSpeed);
                    if (ModSettings.PlantHP != 1.0f || ModSettings.PlantInvincible) ApplyHP(n2, ModSettings.PlantHP, ModSettings.PlantInvincible);
                    if (ModSettings.ChomperFastSwallow) ApplyChomperFastSwallow(n2);   // 大嘴花秒吞咽
                }
                // 清理已消失僵尸的锁定记录（防内存泄漏）
                if (_zombieLockPos.Count > _seenZombiesThisPass.Count)
                {
                    foreach (var id in new System.Collections.Generic.List<ulong>(_zombieLockPos.Keys))
                        if (!_seenZombiesThisPass.Contains(id)) _zombieLockPos.Remove(id);
                }
            }
            catch { }
        }

        static readonly System.Collections.Generic.HashSet<ulong> _seenZombiesThisPass = new();

        /// <summary>僵尸无法移动：每帧把僵尸位置锁回初始（GroundMoveComponent 注入在 0.26 可能不触发，用位置锁定兜底）。
        /// 首次见到记录 X/Y，之后每帧强制恢复；开关关闭时清空锁定。
        /// 用 GlobalPosition 锁定（巨人/车等不走 GroundMove 的也生效）+ 同步 SetLogicalGlobalPosition 防物理帧缓存覆盖。</summary>
        static System.Collections.Generic.Dictionary<ulong, Vector2> _zombieLockPos = new();
        static void ApplyZombieNoMovePos(Node2D z)
        {
            try
            {
                ulong id = z.GetInstanceId();
                Vector2 cur = z.GlobalPosition;
                if (!_zombieLockPos.TryGetValue(id, out Vector2 lockPos))
                {
                    _zombieLockPos[id] = cur;
                    return;
                }
                if (cur != lockPos)
                {
                    z.GlobalPosition = lockPos;
                    try
                    {
                        var setM = z.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                        if (setM != null) setM.Invoke(z, new object[] { lockPos });
                    }
                    catch { }
                }
            }
            catch { }
        }

    }
}
