using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ================= 加载加速：线程化预热（patcher 注入点）=================
        // ★ 此方法必须存在且签名精确为 public static void PrewarmResourceRoots(IReadOnlyList<string>)：
        //   patcher 把它的调用插到 ResourceManager.LoadUniqueResourceRoots 开头（直接传第 1 个参数 paths）。
        //   ⚠️ 不要删、不要改签名 —— 删了注入会静默失败（同 ForceDrawThrottled 的教训）。
        //
        // 背景：0.28 的 LoadUniqueResourceRoots 是「串行 for + 主线程同步 GD.Load」，
        //   563 个角色场景 + 673 个 packet + 各 CoreXxx 合计 1600+ 次 GD.Load，
        //   实测每次约 14.5ms（文件本身只有 1~4KB）→ 全是 Godot 资源管线的固定开销
        //   （路径解析/缓存查找/IO/格式检测/对象构造）。串行累加就是 16+ 秒。
        //
        // 做法：先用 ResourceLoader.LoadThreadedRequest 把这些 root 丢给工作线程并行预处理，
        //   轮询到全部就绪后返回；随后的 GD.Load 直接命中 ResourceCache → 几乎零耗时。
        // 注：这是 Godot 官方的大批量加载方案，与 0.27 崩掉的「游戏自己的后台线程通道」不同。
        static bool _prewarmDisabled;          // 一次出错自动禁用，避免反复拖慢/崩溃
        static ulong _prewarmLastMs;
        // ★★★ 2026-09-13 实测失败：线程化预热会【启动闪退】，已停用 ★★★
        //   原因：① ResourceLoader.LoadThreadedRequest(path, "", useSubThreads:true) 让资源在工作线程加载，
        //   碰到渲染/GPU 相关资源直接 native crash —— 就是 0.27 patcher 注释里写过的「后台并行实测崩溃」；
        //   ② 就算改成 useSubThreads:false，在同步循环里轮询等待会阻塞主循环，
        //   Godot 的 threaded-load pump 本身要靠主循环推进 → 只会死等到超时，反而更慢。
        // 结论：在当前「全主线程同步 GD.Load」架构下无解，保持 no-op。
        // ⚠️ 方法签名务必保留 —— patcher 靠它定位注入点，删了会静默失败。
        public static void PrewarmResourceRoots(System.Collections.Generic.IReadOnlyList<string> paths)
        {
            return;
        }

        /// <summary>快速判断是否处于加载/切场景界面（O(1)，仅看当前场景类型名）。</summary>
        static bool IsSceneLoadingFast(Node root)
        {
            try
            {
                var tree = root.GetTree();
                var cs = tree != null ? tree.CurrentScene : null;
                if (cs != null && GodotObject.IsInstanceValid(cs))
                {
                    var n = cs.GetType().Name;
                    if (n.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (n.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                    if (n.IndexOf("TowerDefense", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                }
            }
            catch { }
            return false;
        }

        static int _projCacheTimer;
        static int _noZombieTimer;
        /// <summary>禁止出僵尸：用共享角色缓存删除所有僵尸节点（每 15 帧，缓存 60 帧刷新）——不再每 15 帧全树遍历。</summary>
        static void RemoveAllZombies(Node root)
        {
            try
            {
                for (int i = 0; i < _cacheZombies.Count; i++)
                {
                    var n2 = _cacheZombies[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    try { n2.QueueFree(); } catch { }
                }
            }
            catch { }
        }

        /// <summary>“禁止出僵尸”的清理入口：联机镜像模式下跳过房主同步来的真僵尸。
        /// 这样客机等价于“不刷自己的怪”，但房主那边的僵尸照样在你场上走。
        /// ★ IsMirroredEntity 现在会把“正在认领中的镜像”也算进去 ——
        ///   否则刚生成还没认领的镜像会被当成自己的怪删掉，还会把 Dead 传给房主（房主真僵尸被删）。</summary>
        static void RemoveZombiesForNoSpawn(Node root)
        {
            try
            {
                if (!NetMirror.FreezeSpawnActive) { RemoveAllZombies(root); return; }
                int n = 0;
                for (int i = 0; i < _cacheZombies.Count; i++)
                {
                    var n2 = _cacheZombies[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    if (NetMirror.IsMirroredEntity(n2)) continue;   // 镜像僵尸（含认领中的）：留着
                    try { n2.QueueFree(); n++; } catch { }
                }
                if (n > 0 && !_netPurgeLogged)
                {
                    _netPurgeLogged = true;
                    Bootstrap.Log("联机镜像: 客机已开始清理本地刷的僵尸（房主同步来的会保留）");
                }
            }
            catch { }
        }

        static bool _netPurgeLogged;

        static System.Random _bulletRand = new System.Random();
        static int _mouseTimer;
        static int _autofireTimer;

        /// <summary>子弹跟随鼠标：把 BulletField._data 数组里活动子弹的 pos 拉向鼠标。
        /// 注意：子弹不是节点，是 BulletData[] 结构数组；改渲染节点位置会被游戏每帧覆盖。
        /// 缓存 BulletField 引用避免每帧遍历全树。</summary>
        static GodotObject _cachedBulletField;
        static int _bfFindTimer;
        static void ApplyBulletMouse(Node root)
        {
            try
            {
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                if (_cachedBulletField == null || !GodotObject.IsInstanceValid(_cachedBulletField))
                {
                    if (++_bfFindTimer % 30 != 0) return;
                    _cachedBulletField = FindBulletField(tree.Root);
                    if (_cachedBulletField == null) return;
                }
                MoveBulletsToMouse(_cachedBulletField);
            }
            catch { }
        }

        static GodotObject FindBulletField(Node node)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child == null || !GodotObject.IsInstanceValid(child)) continue;
                    if (child.GetType().Name == "BulletField") return child;
                    var r = FindBulletField(child);
                    if (r != null) return r;
                }
            }
            catch { }
            return null;
        }

        /// <summary>运行时子弹 mod（Spawn 完全原版——不再注入，规避 readonly ref IL 风险曾致攻击卡/没子弹）。
        /// 每 2 帧遍历活动子弹：追踪开→全部追踪；跟随鼠标开→追踪失效；关闭→保持原版（追踪植物追踪、普通不追踪）。
        /// 随机/自定义 config 每 60 帧重摇一次（避免每帧抖动/弹道异常）。</summary>
        static int _bfRunTimer;
        static int _bfRerollTimer;
        static bool _bfFindDiag, _bfFoundDiag, _bfProcDiag, _bfRandomApiDiag, _bfRandomFailDiag;
        static void ApplyBulletModsRuntime(Node root)
        {
            // ★ 自适应降频：子弹越多，每趟按颗反射越贵。固定「每 2 帧全量遍历」在
            //   6 万子弹时会把帧率压到 3 帧（用户实测），所以按规模拉长间隔：
            //   ≤3000 颗仍是每 2 帧（手感无损）；极端场面退到每 30 帧，保帧率优先。
            int interval = _bfLoopLast > 20000 ? 30
                         : _bfLoopLast > 8000  ? 12
                         : _bfLoopLast > 3000  ? 6 : 2;
            if (++_bfRunTimer % interval != 0) return;
            try
            {
                if (_cachedBulletField == null || !GodotObject.IsInstanceValid(_cachedBulletField))
                {
                    if (++_bfFindTimer % 30 != 0) return;
                    var tree = root != null ? root.GetTree() : null;
                    _cachedBulletField = tree != null && tree.Root != null ? FindBulletField(tree.Root) : null;
                    if (_cachedBulletField == null)
                    {
                        if (!_bfFindDiag) { _bfFindDiag = true; Bootstrap.Log("子弹mod: 未找到 BulletField（随机/追踪不会生效）"); }
                        return;
                    }
                    if (!_bfFoundDiag) { _bfFoundDiag = true; Bootstrap.Log("子弹mod: 找到 BulletField 类型=" + _cachedBulletField.GetType().Name); }
                }
                var bf = _cachedBulletField;
                if (_bfDataField == null)
                {
                    var t = bf.GetType();
                    _bfDataField = t.GetField("_data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfCountField = t.GetField("_activeCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfIdxField = t.GetField("_activeIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (_bfDataField == null) return;
                }
                var arr = _bfDataField.GetValue(bf) as System.Array;
                if (arr == null) return;
                if (_lastAppliedKey == null || _lastAppliedKey.Length != arr.Length)
                    _lastAppliedKey = new string[arr.Length];   // 跟踪每颗子弹是否已随机（基于 config.saveKey，idx 复用也可靠）
                int count = 0;
                if (_bfCountField != null) { try { count = (int)_bfCountField.GetValue(bf); } catch { } }
                var idxs = _bfIdxField != null ? _bfIdxField.GetValue(bf) as int[] : null;
                int loop = (idxs != null) ? Math.Min(count, idxs.Length) : arr.Length;
                _bfLoopLast = loop;    // 自适应降频依据（下一趟按这个规模定间隔）
                _bfRerollCounter++;    // 每个处理周期 +1（随机失败重试的时钟）
                bool reroll = false;   // 随机子弹：新子弹 1 帧内随机一次，随机过的飞行中不再重摇（按需求）
                for (int i = 0; i < loop; i++)
                {
                    int idx = (idxs != null) ? idxs[i] : i;
                    if (idx < 0 || idx >= arr.Length) continue;
                    SetBulletRuntime(arr, idx, reroll);
                }
            }
            catch { }
        }

        /// <summary>设置单颗活动子弹的运行时 mod（反射操作 struct 数组，装箱/写回）。</summary>
        static void SetBulletRuntime(System.Array arr, int idx, bool reroll)
        {
            try
            {
                var boxed = arr.GetValue(idx);
                if (boxed == null) return;
                var bt = boxed.GetType();
                var af = BfField(bt, "active");
                if (af == null) return;
                bool active = (bool)af.GetValue(boxed);
                // 子弹死亡/未激活：重置"已随机"标记，同 idx 复活即视为新子弹（发射出来立即随机种类）
                if (!active)
                {
                    if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length) _lastAppliedKey[idx] = null;
                    return;
                }
                if (!_bfProcDiag)
                {
                    _bfProcDiag = true;
                    Bootstrap.Log("子弹mod: 处理活动子弹 idx=" + idx + " 追踪=" + ModSettings.BulletTrack + " 随机=" + ModSettings.BulletRandom + " 跟随鼠标=" + ModSettings.BulletFollowMouse + " 自定义=" + (ModSettings.BulletType.Length > 0));
                }
                // 随机/自定义种类：基于 config.saveKey 判断是否已随机（idx 复用/子弹池满也可靠）
                // 已随机锁定（当前种类==上次应用种类）→ 跳过；失败 → RETRY@计数 每 REROLL_GAP 周期重试
                bool changed = ApplyTrackRuntime(boxed, bt);                // ★ 早退：随机/自定义种类都没开时，整段 config 逻辑（含最贵的 GetCfgKey
                //   反射链）完全没必要跑 —— 只开「追踪」时这里省掉一大半开销。
                // ★ 个体级 / 种类级子弹：只在有配置时计算（零配置时零开销，行为与原来完全一致）
                string perType = null;
                if (ModSettings.PerEntityBullet.Length > 0 || ModSettings.PerPacketBullet.Length > 0)
                {
                    try
                    {
                        var pfc = BfField(bt, "fireCharacter");
                        var owner = pfc != null ? pfc.GetValue(boxed) as Godot.GodotObject : null;
                        if (owner != null && GodotObject.IsInstanceValid(owner))
                        {
                            if (ModSettings.PerEntityBullet.Length > 0)
                                perType = ModSettings.GetPerEntityBullet((long)owner.GetInstanceId());
                            if (perType == null && ModSettings.PerPacketBullet.Length > 0)
                                perType = ResolvePacketBulletFor(owner);
                        }
                    }
                    catch { }
                }
                bool needCfg = perType != null || ModSettings.BulletRandom || !string.IsNullOrEmpty(ModSettings.BulletType);
                var cf = needCfg ? BfField(bt, "config") : null;
                if (cf != null)
                {
                    object curCfg = cf.GetValue(boxed);
                    string curKey = GetCfgKey(curCfg);
                    string prev = (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length) ? _lastAppliedKey[idx] : null;
                    bool needRandom = true;
                    if (prev != null)
                    {
                        if (prev.StartsWith("RETRY@"))
                        {
                            int t = -1;
                            try { t = int.Parse(prev.Substring(6)); } catch { }
                            needRandom = t < 0 || (_bfRerollCounter - t) >= REROLL_GAP;
                        }
                        else if (curKey == prev) needRandom = false;   // 当前就是上次随机后的种类 → 锁定，不再重摇
                    }
                    if (needRandom)
                    {
                        // 优先用游戏官方 ChangeBulletData 完整换种类（外观+行为+大小+伤害），
                        // 直接改 config 字段只影响大小（hitBoxScale）外观不变（staticAtlasEntryIndex 是 Spawn 时定的）
                        object newCfg;
                        if (perType != null && perType != "*")
                            newCfg = GetProjectileConfigByName(perType);   // 个体级：用户指定的那一种
                        else if (perType == "*")
                            newCfg = RandomAnyProjectileConfig(curCfg);    // 个体级：随机种类（不受全局开关影响）
                        else
                            newCfg = RandomProjectileConfig(curCfg);
                        if (newCfg == null) newCfg = curCfg;
                        if (!ReferenceEquals(newCfg, curCfg))
                        {
                            // 读取发射角色（ChangeBulletData 必须传非 null character，否则直接返回 -1 永不生效）
                            object ch = null;
                            try
                            {
                                var fc = BfField(bt, "fireCharacter");
                                if (fc != null) ch = fc.GetValue(boxed);
                            }
                            catch { }
                            if (TryChangeBulletViaApi(idx, newCfg, cf.FieldType, ch))
                            {
                                if (!_bfRandomApiDiag) { _bfRandomApiDiag = true; Bootstrap.Log("子弹mod: 随机/自定义换种类API成功"); }
                                if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length)
                                    _lastAppliedKey[idx] = GetCfgKey(newCfg) ?? curKey ?? "";
                                // 官方 API 已完整换种类并内部改了 _data[idx]：重新读最新快照，补追踪设置后写回
                                boxed = arr.GetValue(idx);
                                if (boxed == null) return;
                                bt = boxed.GetType();
                                ApplyTrackRuntime(boxed, bt);
                                arr.SetValue(boxed, idx);
                                return;
                            }
                            if (!_bfRandomFailDiag) { _bfRandomFailDiag = true; Bootstrap.Log("子弹mod: 换种类API失败（回退只改大小），每" + REROLL_GAP + "周期重试"); }
                            // API 不可用/被拒：回退直接改 config 字段（保底，至少大小/速度生效）
                            cf.SetValue(boxed, newCfg);
                            changed = true;
                            if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length)
                                _lastAppliedKey[idx] = "RETRY@" + _bfRerollCounter;   // 失败：下个周期重试换种类
                        }
                        else
                        {
                            // RandomProjectileConfig 未换（随机池空/开关关/自定义无资源）→ 锁定避免反复尝试
                            if (_lastAppliedKey != null && idx >= 0 && idx < _lastAppliedKey.Length)
                                _lastAppliedKey[idx] = curKey ?? "";
                        }
                    }
                }
                if (changed) arr.SetValue(boxed, idx);
            }
            catch { }
        }

        /// <summary>取 config 唯一标识：优先 name（TowerDefenseProjectileConfig 有 name 无 saveKey），fallback saveKey。</summary>
        static string GetCfgKey(object cfg)
        {
            try
            {
                if (cfg == null) return null;
                // ★ 用缓存的成员访问器（原来走的 FindPropOrFieldVal 每次都要沿基类链
                //   重新查属性/字段 —— 6 万子弹时这是最大的一笔反射开销）
                var t = cfg.GetType();
                var v = BfMemberGet(BfMember(t, "name"), cfg);
                if (v is string s && !string.IsNullOrEmpty(s)) return s;
                v = BfMemberGet(BfMember(t, "saveKey"), cfg);
                if (v is string s2 && !string.IsNullOrEmpty(s2)) return s2;
                return null;
            }
            catch { return null; }
        }

        /// <summary>应用追踪相关字段（trackOpen / trackSearchInterval），返回是否有改动。</summary>
        static bool ApplyTrackRuntime(object boxed, Type bt)
        {
            bool changed = false;
            try
            {
                // trackOpen：追踪开=全追踪；跟随鼠标开=追踪失效；否则保持原值（关闭恢复原版追踪行为）
                var tof = BfField(bt, "trackOpen");
                if (tof != null && tof.FieldType == typeof(bool))
                {
                    bool cur = (bool)tof.GetValue(boxed);
                    bool target = ModSettings.BulletFollowMouse ? false : (ModSettings.BulletTrack ? true : cur);
                    if (cur != target) { tof.SetValue(boxed, target); changed = true; }
                }
                // trackSearchInterval：只有追踪开才每帧重搜；随机子弹发射时方向/种类已定死，不强制每帧重搜（避免卡顿）
                var tif = BfField(bt, "trackSearchInterval");
                if (tif != null && ModSettings.BulletTrack && (int)tif.GetValue(boxed) != 1)
                { tif.SetValue(boxed, 1); changed = true; }
            }
            catch { }
            return changed;
        }

        static System.Reflection.MethodInfo _bfChangeMethod;   // ChangeBulletData(int, cfg, char, double?)
        static System.Reflection.MethodInfo _bfChangeMethod2;  // 备选 TryChangeBulletDataInPlace(int, cfg)
        static bool _bfChangeDiag;
        static bool _bfInPlaceDiag;
        /// <summary>调用游戏官方 BulletField API 完整换子弹种类（外观+行为+大小+伤害）。成功返回 true。
        /// 关键：①TryChangeBulletDataInPlace 是 internal 非 public 方法，GetMethod 默认找不到 → 必须 FindMethodExact；
        /// ②ChangeBulletData 的 character 参数传 null 会直接返回 -1 永不生效 → 必须传 _data[idx].fireCharacter。</summary>
        static bool TryChangeBulletViaApi(int idx, object newCfg, Type cfgType, object character)
        {
            try
            {
                if (_bfChangeMethod2 == null && _bfChangeMethod == null && _cachedBulletField != null && GodotObject.IsInstanceValid(_cachedBulletField))
                {
                    var bft = _cachedBulletField.GetType();
                    var charType = FindType("TowerDefenseCharacter");
                    // 优先 TryChangeBulletDataInPlace（2 参，不需要 character；返回 BulletChangeInPlaceResult 整数枚举）
                    _bfChangeMethod2 = FindMethodExact(bft, "TryChangeBulletDataInPlace", new Type[] { typeof(int), cfgType });
                    _bfChangeMethod = FindMethodExact(bft, "ChangeBulletData", new Type[] { typeof(int), cfgType, charType, typeof(double?) });
                    if (!_bfChangeDiag)
                    {
                        _bfChangeDiag = true;
                        Bootstrap.Log("随机种类: API=" + (_bfChangeMethod2 != null ? "TryChangeBulletDataInPlace" : "无") + (_bfChangeMethod != null ? "+ChangeBulletData" : "") + " cfgType=" + cfgType.Name);
                    }
                }
                // 1) 优先 TryChangeBulletDataInPlace（无 char 依赖），调用后读回 _data[idx].config 验证是否真换成 newCfg
                //    （返回是整数枚举 BulletChangeInPlaceResult，不能用字符串 "Changed" 判断——那是旧 bug 导致永远失败）
                if (_bfChangeMethod2 != null)
                {
                    try
                    {
                        object ret2 = _bfChangeMethod2.Invoke(_cachedBulletField, new object[] { idx, newCfg });
                        if (!_bfInPlaceDiag)
                        {
                            _bfInPlaceDiag = true;
                            Bootstrap.Log("随机种类: inPlace结果=" + (ret2 != null ? ret2.ToString() : "null"));
                        }
                        // inPlace 返回 Changed 视为成功（不依赖后续 config 验证——内部可能 Duplicate config 导致引用不一致）
                        if (ret2 != null && ret2.ToString() == "Changed") return true;
                        if (IsBulletConfigNow(idx, newCfg)) return true;
                    }
                    catch { }
                }
                // 2) ChangeBulletData（必须传真实 character——传 null 会直接返回 -1 导致永不生效）
                if (_bfChangeMethod != null && character != null)
                {
                    try
                    {
                        var ret = _bfChangeMethod.Invoke(_cachedBulletField, new object[] { idx, newCfg, character, null });
                        if (ret is int ri && ri == idx) return true;
                        if (IsBulletConfigNow(idx, newCfg)) return true;
                    }
                    catch { }
                }
            }
            catch (System.Exception ex)
            {
                if (!_bfChangeDiag) { _bfChangeDiag = true; Bootstrap.Log("随机种类异常: " + ex.Message); }
            }
            return false;
        }

        /// <summary>读回 BulletField._data[idx].config，验证是否已换成 newCfg。
        /// 不要求同一引用（API 可能内部 Duplicate config）——比较 saveKey 内容相同也算成功。</summary>
        static bool IsBulletConfigNow(int idx, object newCfg)
        {
            try
            {
                if (_cachedBulletField == null || !GodotObject.IsInstanceValid(_cachedBulletField) || _bfDataField == null) return false;
                var arr = _bfDataField.GetValue(_cachedBulletField) as System.Array;
                if (arr == null || idx < 0 || idx >= arr.Length) return false;
                var boxed = arr.GetValue(idx);
                if (boxed == null) return false;
                var cf = boxed.GetType().GetField("config", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (cf == null) return false;
                var v = cf.GetValue(boxed);
                if (v == null) return false;
                if (ReferenceEquals(v, newCfg)) return true;
                // API 可能内部 Duplicate config——比较 saveKey 内容相同也算成功
                var sk1 = FindPropOrFieldVal(v, "saveKey") as string;
                var sk2 = FindPropOrFieldVal(newCfg, "saveKey") as string;
                if (!string.IsNullOrEmpty(sk1) && sk1 == sk2) return true;
                return false;
            }
            catch { return false; }
        }

        static string[] _lastAppliedKey;   // 按 idx 记录上次随机应用到的 config.saveKey（已随机锁定）；"RETRY@计数"=上次失败待重试；null=需随机；active=false 时清空
        static int _bfRerollCounter;       // 全局重试计数（每 2 帧 +1），随机失败后据此周期重试
        const int REROLL_GAP = 30;         // 随机失败后每 30 个计数周期重试一次（约 1 秒）
        static System.Reflection.FieldInfo _bfDataField;
        static System.Reflection.FieldInfo _bfCountField;
        static System.Reflection.FieldInfo _bfIdxField;

        // ── ★ 子弹反射缓存 ──────────────────────────────────
        //  ★★ 重大修正（2026-10-16 第二轮）：上一版用 Dictionary<string, X> 且
        //     key = t.FullName + "|" + name —— Type.FullName 每次调用都会【新建字符串】，
        //     所以每颗子弹每次查字段都在分配内存。6 万颗 × 6 次查找 × 每秒 30 趟
        //     ≈ 每秒千万级小字符串 → GC 疯跑、内存涨到 1GB+，帧率反而【比优化前更低】
        //     （用户实测「比以前更卡、满帧都到不了」）。
        //     现在改成 Dictionary<Type, Dictionary<string, ...>>：
        //       外层 key 是 Type（引用比较，零分配）；内层 key 是字段名字面量（驻留字符串，零分配）。
        //     热路径上彻底零分配。
        static readonly System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo>> _bfFieldCache
            = new System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo>>();
        static readonly System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Reflection.MemberInfo>> _bfMemberCache
            = new System.Collections.Generic.Dictionary<Type, System.Collections.Generic.Dictionary<string, System.Reflection.MemberInfo>>();
        static int _bfLoopLast;            // 上次处理的活动子弹数（用于自适应降频）

        const System.Reflection.BindingFlags BF_ALL =
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        /// <summary>取字段（沿基类链），结果永久缓存 —— 子弹热路径专用。【零分配】</summary>
        static System.Reflection.FieldInfo BfField(Type t, string name)
        {
            if (t == null) return null;
            System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo> m;
            if (!_bfFieldCache.TryGetValue(t, out m))
            {
                m = new System.Collections.Generic.Dictionary<string, System.Reflection.FieldInfo>(System.StringComparer.Ordinal);
                _bfFieldCache[t] = m;
            }
            System.Reflection.FieldInfo fi;
            if (m.TryGetValue(name, out fi)) return fi;      // name 是字面量：零分配
            try
            {
                for (var ct = t; ct != null && fi == null; ct = ct.BaseType) fi = ct.GetField(name, BF_ALL);
            }
            catch { }
            m[name] = fi;      // 连「查过、没有」也缓存，避免反复做无用查找
            return fi;
        }

        /// <summary>取属性（优先）或字段（沿基类链），结果永久缓存 —— 子弹热路径专用。【零分配】</summary>
        static System.Reflection.MemberInfo BfMember(Type t, string name)
        {
            if (t == null) return null;
            System.Collections.Generic.Dictionary<string, System.Reflection.MemberInfo> m;
            if (!_bfMemberCache.TryGetValue(t, out m))
            {
                m = new System.Collections.Generic.Dictionary<string, System.Reflection.MemberInfo>(System.StringComparer.Ordinal);
                _bfMemberCache[t] = m;
            }
            System.Reflection.MemberInfo mi;
            if (m.TryGetValue(name, out mi)) return mi;      // name 是字面量：零分配
            try
            {
                for (var ct = t; ct != null && mi == null; ct = ct.BaseType)
                {
                    var p = ct.GetProperty(name, BF_ALL);
                    if (p != null && p.GetIndexParameters().Length == 0) { mi = p; break; }
                    var f = ct.GetField(name, BF_ALL);
                    if (f != null) { mi = f; break; }
                }
            }
            catch { }
            m[name] = mi;
            return mi;
        }

        static object BfMemberGet(System.Reflection.MemberInfo mi, object obj)
        {
            if (mi == null || obj == null) return null;
            try
            {
                var p = mi as System.Reflection.PropertyInfo;
                if (p != null) return p.GetValue(obj);
                var f = mi as System.Reflection.FieldInfo;
                if (f != null) return f.GetValue(obj);
            }
            catch { }
            return null;
        }

        /// <summary>把 BulletField._data 数组里活动子弹的 pos 向鼠标移动（反射操作 struct 数组，装箱/写回）。</summary>
        static void MoveBulletsToMouse(GodotObject bf)
        {
            try
            {
                if (_bfDataField == null)
                {
                    var t = bf.GetType();
                    _bfDataField = t.GetField("_data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfCountField = t.GetField("_activeCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfIdxField = t.GetField("_activeIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (_bfDataField == null) { Bootstrap.Log("跟随鼠标: 找不到 BulletField._data " + t.FullName); return; }
                }
                var arr = _bfDataField.GetValue(bf) as System.Array;
                if (arr == null) return;
                Vector2 mouse;
                try
                {
                    mouse = ((Node2D)bf).GetGlobalMousePosition();
                }
                catch { return; }
                int count = 0;
                if (_bfCountField != null) { try { count = (int)_bfCountField.GetValue(bf); } catch { } }
                var idxs = _bfIdxField != null ? _bfIdxField.GetValue(bf) as int[] : null;
                if (idxs != null)
                {
                    for (int i = 0; i < count && i < idxs.Length; i++)
                    {
                        int idx = idxs[i];
                        if (idx < 0 || idx >= arr.Length) continue;
                        MoveBulletPos(arr, idx, mouse);
                    }
                }
                else
                {
                    for (int i = 0; i < arr.Length; i++)
                    {
                        object v = arr.GetValue(i);
                        if (v == null) continue;
                        try
                        {
                            var af = v.GetType().GetField("active", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (af != null && !(bool)af.GetValue(v)) continue;
                        }
                        catch { continue; }
                        MoveBulletPos(arr, i, mouse);
                    }
                }
            }
            catch { }
        }

        /// <summary>关闭子弹开关时调用：立即把所有场上追踪子弹改成直线（trackOpen=false），
        /// 否则旧追踪子弹会继续追踪直到命中（用户以为"追踪没关掉"）。</summary>
        public static void StopAllTracking()
        {
            try
            {
                var mt = Godot.Engine.GetMainLoop() as SceneTree;
                var root = mt != null ? mt.Root : null;
                if (root == null) return;
                WalkStopTracking(root);
            }
            catch { }
        }

        static void WalkStopTracking(Node node)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    if (child != null && GodotObject.IsInstanceValid(child))
                    {
                        try
                        {
                            if (child.GetType().Name == "BulletField") StopBulletTracking(child);
                        }
                        catch { }
                        WalkStopTracking(child);
                    }
                }
            }
            catch { }
        }

        static void StopBulletTracking(GodotObject bf)
        {
            try
            {
                if (_bfDataField == null)
                {
                    var t = bf.GetType();
                    _bfDataField = t.GetField("_data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfCountField = t.GetField("_activeCount", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _bfIdxField = t.GetField("_activeIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (_bfDataField == null) return;
                }
                var arr = _bfDataField.GetValue(bf) as System.Array;
                if (arr == null) return;
                int count = 0;
                if (_bfCountField != null) { try { count = (int)_bfCountField.GetValue(bf); } catch { } }
                var idxs = _bfIdxField != null ? _bfIdxField.GetValue(bf) as int[] : null;
                if (idxs != null)
                {
                    for (int i = 0; i < count && i < idxs.Length; i++)
                    {
                        int idx = idxs[i];
                        if (idx < 0 || idx >= arr.Length) continue;
                        ClearTrack(arr, idx);
                    }
                }
                else
                {
                    for (int i = 0; i < arr.Length; i++)
                    {
                        object v = arr.GetValue(i);
                        if (v == null) continue;
                        try
                        {
                            var af = v.GetType().GetField("active", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            if (af != null && !(bool)af.GetValue(v)) continue;
                        }
                        catch { continue; }
                        ClearTrack(arr, i);
                    }
                }
            }
            catch { }
        }

        static void ClearTrack(System.Array arr, int idx)
        {
            try
            {
                var boxed = arr.GetValue(idx);
                if (boxed == null) return;
                var bt = boxed.GetType();
                var tof = bt.GetField("trackOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tof != null && tof.FieldType == typeof(bool) && (bool)tof.GetValue(boxed))
                {
                    tof.SetValue(boxed, false);
                    arr.SetValue(boxed, idx);
                }
            }
            catch { }
        }

        static void MoveBulletPos(System.Array arr, int idx, Vector2 mouse)
        {
            try
            {
                var boxed = arr.GetValue(idx);
                if (boxed == null) return;
                var bt = boxed.GetType();
                var pf = bt.GetField("pos", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var vf = bt.GetField("vel", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (pf == null || vf == null || pf.FieldType != typeof(Vector2) || vf.FieldType != typeof(Vector2)) return;
                var pos = (Vector2)pf.GetValue(boxed);
                // 跟随鼠标时：停掉追踪（防边追踪边被拉而抽搐）；不动 pos——vel 朝鼠标，游戏自己移动
                var tof = bt.GetField("trackOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tof != null && tof.FieldType == typeof(bool) && (bool)tof.GetValue(boxed))
                    tof.SetValue(boxed, false);
                var vel = (Vector2)vf.GetValue(boxed);
                float speed = vel.Length();
                if (speed < 1f) speed = 300f;
                var dir = mouse - pos;
                if (dir.LengthSquared() <= 4f) return;   // 已在鼠标附近
                // 把 vel 设为朝鼠标方向（保留原速度大小）→ 游戏 ProcessShooterData 用它移动，平滑无偏移
                var nv = dir.Normalized() * speed;
                if (nv.DistanceSquaredTo(vel) > 1f)
                {
                    vf.SetValue(boxed, nv);
                    arr.SetValue(boxed, idx);
                }
            }
            catch { }
        }

        /// <summary>种植限制开关：由 patcher 注入 CanPacketPlant 开头——PlantOverlap/IgnoreTerrain 开才恒 true（关闭恢复原始逻辑）。</summary>
        public static bool ShouldIgnorePlantLimit()
        {
            return ModSettings.PlantOverlap || ModSettings.IgnoreTerrain;
        }

        /// <summary>无视紫卡开关：由 patcher 注入 Unlock/IsUnlocked/HasRequiredPlantCover 开头——IgnorePurple 开才恒 true。
        /// 注意：图鉴打开时返回 false！图鉴条目解锁 = plantShowAll || TowerDefensePacketConfig.Unlock()，
        /// 若 IgnorePurple 也强制 Unlock=true → "没开全图鉴图鉴却全解锁"（2026-08-21 用户反馈）。
        /// 图鉴全解由 AlmanacAll→plantShowAll 独立控制，不受 IgnorePurple 影响。</summary>
        public static bool ShouldUnlockAll()
        {
            return ModSettings.IgnorePurple && !IsAlmanacOpen();
        }

        static int _almanacOpenTimer;
        static bool _almanacOpenCached;
        /// <summary>图鉴是否打开（缓存：每 30 次调用扫描一次场景树找可见的 Almanac 节点，避免高频遍历卡顿）。</summary>
        static bool IsAlmanacOpen()
        {
            if (++_almanacOpenTimer % 30 != 0) return _almanacOpenCached;
            _almanacOpenCached = false;
            try
            {
                var root = GetTreeRoot();
                if (root != null) _almanacOpenCached = FindAlmanacVisible(root);
            }
            catch { }
            return _almanacOpenCached;
        }

        static bool FindAlmanacVisible(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (GodotObject.IsInstanceValid(child))
                    {
                        var cn = child.GetType().FullName ?? "";
                        if (cn.Contains("Almanac") && !cn.Contains("RuntimeTest"))
                        {
                            if (child is Godot.CanvasItem ci && ci.IsVisibleInTree()) return true;
                        }
                    }
                }
                catch { }
                if (FindAlmanacVisible(child)) return true;
            }
            return false;
        }

        /// <summary>罐子透视开关：由 patcher 注入 CheckShow 开头——VaseESP 开才恒 true。</summary>
        public static bool ShouldVaseESP()
        {
            return ModSettings.VaseESP;
        }

        /// <summary>是否有任何子弹 mod 开启（追踪/随机/跟随鼠标/自定义子弹）。全关时 BulletField.Spawn 注入完全跳过（零干扰）。
        /// 注意：自定义子弹类型（BulletType）也要算——否则只选了自定义子弹时 ApplyBulletModsRuntime 不执行，修改子弹无效。</summary>
        public static bool BulletModsActive() { return ModSettings.BulletFollowMouse || ModSettings.BulletTrack || ModSettings.BulletRandom || ModSettings.BulletType.Length > 0; }

        /// <summary>子弹追踪/随机开关：由 patcher 注入到 BulletField.Spawn 开头（data.trackOpen = 此方法返回值）。
        /// BulletFollowMouse 开 = 追踪失效（直线子弹，由跟随鼠标逻辑拉动）；BulletTrack 开 = 全部追踪；
        /// 全关 = 返回 original（原版追踪植物保持追踪，普通子弹不追踪——用户要求关闭恢复原版）。</summary>
        public static bool ShouldTrackBullets(bool original)
        {
            if (ModSettings.BulletFollowMouse) return false;   // 跟随鼠标开 → 追踪失效，避免子弹边追踪僵尸边被拉向鼠标（抽搐）
            if (ModSettings.BulletTrack) return true;          // 追踪开 = 全追踪
            return original;                                    // 随机/全关 → 保持原版（随机只随机速度/种类，不打乱追踪）
        }

        /// <summary>让所有植物能种地上：玩家种植检查 flag3 = characterConfig.plantGridType.Contains(PLANT)，
        /// 紫卡（如冰焰豌豆）的 plantGridType 不含 PLANT → 只能 PlantOnPlant 合体、不能单独放。
        /// 这里给所有植物卡片的 plantGridType 补上 PLANT。</summary>
        static void AddPlantGridTypeAll()
        {
            try
            {
                var ids = GetPacketIds(true);
                if (ids == null || ids.Count == 0) return;
                int fixedCount = 0, already = 0, fail1 = 0, fail2 = 0, fail3 = 0, fail4 = 0;
                foreach (var id in ids)
                {
                    try
                    {
                        var cfg = GetConfig(id);
                        if (cfg == null) { fail1++; continue; }
                        var cc = GetCharConfig(cfg);
                        if (cc == null) { fail2++; continue; }
                        var pg = FindPropOrFieldVal(cc, "plantGridType");
                        if (pg == null) { fail3++; continue; }
                        bool has = false;
                        if (pg is System.Collections.IEnumerable en)
                            foreach (var e in en) if (e != null && e.ToString() == "PLANT") { has = true; break; }
                        if (has) { already++; continue; }
                        var ga = pg.GetType().GetGenericArguments();
                        object plantEnum = null;
                        if (ga.Length == 1)
                        {
                            try { plantEnum = Enum.Parse(ga[0], "PLANT"); } catch { }
                        }
                        if (plantEnum == null) { fail4++; continue; }
                        var addM = pg.GetType().GetMethod("Add", new Type[] { ga[0] });
                        if (addM != null) { addM.Invoke(pg, new object[] { plantEnum }); fixedCount++; }
                    }
                    catch { fail4++; }
                }
                Bootstrap.Log("紫卡种植: 修复=" + fixedCount + " 已有PLANT=" + already + " 失败(config=" + fail1 + ",cc=" + fail2 + ",pg=" + fail3 + ",add=" + fail4 + ")");
            }
            catch (System.Exception ex) { Bootstrap.Log("紫卡种植异常: " + ex.Message); }
        }

        /// <summary>强制解锁卡牌：战斗中卡牌栏卡片 _lock=false（解除锁定）。
        /// 注意：不再强制 alive=true——alive 由游戏 RefreshRuntimeState 计算（阳光+前置植物），
        /// 强制改 alive 会与游戏打架导致卡牌亮暗闪烁。前置植物限制由 patcher 注入 HasRequiredPlantCover 恒 true 解决。
        /// 卡牌在 tree.Root 的 HUD/CanvasLayer 下，必须从场景树根遍历。</summary>
        static bool _unlockLogged;
        public static void ForceUnlockPackets(Node root)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                int n = 0;
                WalkUnlockPacket(start, ref n);
                if (n > 0 && !_unlockLogged) { _unlockLogged = true; Bootstrap.Log("卡牌解锁: 处理 " + n + " 张"); }
            }
            catch { }
        }

        static void WalkUnlockPacket(Node node, ref int n)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child.GetType().Name == "TowerDefenseInGamePacketShow")
                    {
                        if (FindPropOrFieldVal(child, "_lock") is bool lb && lb)
                            SetPropOrField(child, "_lock", false);
                        n++;
                    }
                }
                catch { }
                WalkUnlockPacket(child, ref n);
            }
        }

        /// <summary>反射获取属性值（优先）或字段值（沿基类链）。</summary>
        static object FindPropOrFieldVal(object obj, string name)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(obj);
                    var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (f != null) return f.GetValue(obj);
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        /// <summary>反射设置属性值（优先）或字段值（沿基类链）。</summary>
        static void SetPropOrField(object obj, string name, object value)
        {
            try
            {
                var t = obj.GetType();
                while (t != null)
                {
                    var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (p != null && p.GetIndexParameters().Length == 0)
                    {
                        var setter = p.GetSetMethod(true);
                        if (setter != null) { setter.Invoke(obj, new object[] { value }); return; }
                    }
                    var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (f != null) { f.SetValue(obj, value); return; }
                    t = t.BaseType;
                }
            }
            catch { }
        }


        /// <summary>获取卡配置的角色配置：0.26 字段是私有 _characterConfig（旧版可能叫 characterConfig），兼容两者。</summary>
        static object GetCharConfig(object cfg)
        {
            if (cfg == null) return null;
            // 优先 characterConfig 属性 getter（触发懒加载，皮肤数据才从 pck 加载）——
            // 直接读 _characterConfig 私有字段可能未初始化（返回 null → 检测不到皮肤）
            var v = FindPropOrFieldVal(cfg, "characterConfig");
            if (v == null) v = FindPropOrFieldVal(cfg, "_characterConfig");
            return v;
        }

        /// <summary>追踪搜索间隔：由 patcher 注入 BulletField.Spawn。
        /// 参数：original=游戏原始间隔；finalTrackOpen=mod 处理后的 trackOpen；originalTrackOpen=游戏原始 trackOpen。
        /// 只有 mod 改变了追踪状态（final != original，如追踪开把直线子弹变追踪）或随机子弹开启时才返回 1（每帧重搜），
        /// 否则保留游戏原始值——原版追踪植物保持原追踪行为，普通子弹完全不受影响（用户要求：关闭时恢复原版）。</summary>
        public static int TrackIntervalOverride(int original, bool finalTrackOpen, bool originalTrackOpen)
        {
            if (finalTrackOpen != originalTrackOpen) return 1;
            return original;
        }

        /// <summary>随机子弹速度倍率（0.7~1.3），由 patcher 注入到 BulletField.Spawn（data.speed）。
        /// 随机开时每颗子弹快慢不一，配合追踪/直线随机，随机感明显。</summary>
        public static float RandomizeSpeed(float speed)
        {
            if (!ModSettings.BulletRandom) return speed;
            return speed * (float)(0.7 + _bulletRand.NextDouble() * 0.6);
        }

        static string[] _projKeys;
        static bool _rpcLogged;
        static bool _rpcCalled;

        /// <summary>子弹配置 key 列表（ModUI 下拉选择用）。
        /// 优先实时缓存；ResourceManager 不可用时读缓存文件（进战斗后自动写入，之后主菜单也能列出）；最后内置保底。</summary>
        public static string[] GetProjectileKeys()
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0)
                {
                    CacheProjectileKeys();
                    if (_projKeys == null || _projKeys.Length == 0)
                        _projKeys = LoadCachedKeys();
                    if (_projKeys == null || _projKeys.Length == 0)
                        _projKeys = _defaultProjKeys;   // 内置保底：主菜单/无缓存也能列出全部种类
                }
                return _projKeys ?? _defaultProjKeys;
            }
            catch { return _defaultProjKeys; }
        }

        /// <summary>追加自定义子弹 key 到子弹清单（_projKeys 数组复制扩容，幂等）。供 CustomBulletManager.RegisterBullet 调用。</summary>
        public static void RegisterProjectileKey(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return;
                if (_projKeys == null || _projKeys.Length == 0) { CacheProjectileKeys(); }
                if (_projKeys == null || _projKeys.Length == 0) { _projKeys = new string[] { name }; return; }
                foreach (var k in _projKeys)
                    if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) return;   // 已存在，幂等
                var nk = new string[_projKeys.Length + 1];
                Array.Copy(_projKeys, nk, _projKeys.Length);
                nk[_projKeys.Length] = name;
                _projKeys = nk;
            }
            catch { }
        }

        /// <summary>从子弹清单移除自定义子弹 key（_projKeys 数组复制缩容）。供 CustomBulletManager.CustomBulletRemove 调用。</summary>
        public static void UnregisterProjectileKey(string name)
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0 || string.IsNullOrEmpty(name)) return;
                int idx = -1;
                for (int i = 0; i < _projKeys.Length; i++)
                    if (string.Equals(_projKeys[i], name, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
                if (idx < 0) return;
                var nk = new string[_projKeys.Length - 1];
                for (int i = 0, j = 0; i < _projKeys.Length; i++)
                    if (i != idx) nk[j++] = _projKeys[i];
                _projKeys = nk;
            }
            catch { }
        }

        static readonly string _bulletCachePath = "user://mod_bullets.txt";   // user:// 两端兼容（手机版无 D: 盘）
        /// <summary>内置保底子弹 key 列表（原 PROJECTILE_CONFIG 全量 136 种）：ResourceManager 未就绪/缓存缺失时也能列出选项。</summary>
        static readonly string[] _defaultProjKeys = new string[]
        {
            "PeaDefault", "PeaTrack", "FirePea", "FirePeaTrack", "FireZombiePea", "SnowPea", "SnowPeaTrack", "SnowPeaCatapult", "SnowPeaFull", "SnowPeaFullBody",
            "GoldPea", "IceFirePea", "IceFirePeaTrack", "WhiteFirePea", "MegaFirePea", "MegaFirePeaTrack", "PeaVase", "PeaArmorDefault", "SnowPeaArmor", "FirePeaArmor",
            "IceFirePeaArmor", "MegaFirePeaArmor", "FirePeaSDefault", "FirePeaUDefault", "ZombiePeaDefault", "SpikeDefault", "SpikeFull", "SpikeTrack", "SpikeTrackMini", "SpikeCatapult",
            "IceSpike", "PuffDefault", "PuffBig", "IcePuff", "HypnoPuff", "ButterDefault", "ButterCatapult", "ButterTrack", "KernalDefault", "KernalCatapult",
            "KernalLine", "KernalTrack", "MelonDefault", "MelonLine", "WinterMelonDefault", "WinterMelonLine", "WinterMelonTrack", "WinterMelonCustomTrack", "WinterMelonXDefault", "NutDefault",
            "GloomDefault", "IceSwordFull", "IceSpearDefault", "SpikeMelonDefault", "FireNoteTrack", "IceFireNoteTrack", "MegaFireNote", "CyberDefault", "FireCyber", "IceFireCyber",
            "MegaFireCyber", "PowDefault", "FirePow", "IceFirePow", "MegaFirePow", "IceBallTrack", "IceBallCatapult", "CabbageLine", "CabbageTrack", "CabbageCatapult",
            "SunshroomDefault", "SunshroomCustom0", "SunshroomBig", "SunshroomBigCustom0", "MagnetDefault", "MagnetDisable", "StarDefault", "StarMedium", "FireStar", "FireStarMedium",
            "SnowStar", "PotatoStar", "BigStarDefault", "BigFireStar", "FireStarF", "StarFull", "ShootingStartsBigStarFull", "StarBigCatGatlingPea", "FireStarBigCatGatlingPea", "SunDefault",
            "SunTrack", "SunTrackExplode", "AxeDefault", "CabbageCobDefault", "CabbageCobButter", "GarlicDefault", "GarlicP", "CatapultDefault", "PotatoCobCannonCob", "PumpkinCannonCob",
            "DoomCobCannonCob", "PeaCobCannonCob", "CupidDefault", "CaskButterDefault", "CaskDefault", "MeteorStar", "MeteorStarS", "JalaCabbageDefault", "JalaDefault", "CoinSilver",
            "CoinGold", "CoinDiamond", "CoinSilverTrack", "CoinGoldTrack", "CoinDiamondTrack", "CoinSilverTrackPlantMarigoldG", "CoinGoldTrackPlantMarigoldG", "CoinDiamondTrackPlantMarigoldG", "CactusKnifeFull", "IcePieceFullBody",
            "CoinTQTrackPlantMarigoldG", "CoinYB1TrackPlantMarigoldG", "CoinYB2TrackPlantMarigoldG", "SnowBulletDefault", "SnowBulletPower", "SmallPotatoDefault", "CobCannonCob", "IceCobCannonCob", "CaskPeaDefault", "PeaBombDefault", "FirePeaBomb",
            "PowShroomDefault", "ChestDefault", "SpikeZTrack", "StarCaltrop", "BossDaveJackMissile", "GoldPeaDefault"
        };
        static void SaveCachedKeys(string[] keys)
        {
            try
            {
                var fa = Godot.FileAccess.Open(_bulletCachePath, Godot.FileAccess.ModeFlags.Write);
                if (fa != null)
                {
                    fa.StoreString(string.Join("\n", keys));
                    fa.Close();
                }
            }
            catch { }
        }
        static string[] LoadCachedKeys()
        {
            try
            {
                if (!Godot.FileAccess.FileExists(_bulletCachePath)) return new string[0];
                var fa = Godot.FileAccess.Open(_bulletCachePath, Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return new string[0];
                string all = fa.GetAsText();
                fa.Close();
                return all.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);
            }
            catch { return new string[0]; }
        }

        /// <summary>子弹 key → 中文名（词根映射 + 驼峰拆分，未命中显示原 key）。</summary>
        static readonly System.Collections.Generic.Dictionary<string, string> _bulletZh = new(System.StringComparer.OrdinalIgnoreCase)
        {
            { "Pea", "豌豆" }, { "Cob", "玉米" }, { "Melon", "西瓜" }, { "WinterMelon", "冰瓜" },
            { "Snow", "寒冰" }, { "Ice", "寒冰" }, { "Fire", "火焰" }, { "Star", "星星" },
            { "Butter", "黄油" }, { "Ball", "弹球" }, { "Spore", "孢子" }, { "Garlic", "大蒜" },
            { "Basketball", "篮球" }, { "Gold", "金" }, { "Zombie", "僵尸" }, { "Plant", "植物" },
            { "Track", "追踪" }, { "Big", "大" }, { "Small", "小" }, { "Fast", "快速" },
            { "Slow", "减速" }, { "Basic", "普通" }, { "Default", "默认" }, { "Normal", "普通" },
            { "Giant", "巨人" }, { "Coin", "金币" }, { "Diamond", "钻石" }, { "Marigold", "金盏花" },
            { "Cannon", "炮" }, { "Medium", "中" }, { "Large", "大" }, { "Sun", "阳光" },
            { "Potato", "土豆" }, { "Mine", "地雷" }, { "Cherry", "樱桃" }, { "Bomb", "炸弹" },
            { "Nut", "坚果" }, { "Wall", "墙" }, { "Kelp", "海草" }, { "Puff", "烟雾" },
            { "Shroom", "蘑菇" }, { "Mushroom", "蘑菇" }, { "Fume", "烟雾" }, { "Cactus", "仙人掌" },
            { "Petal", "花瓣" }, { "Seed", "种子" }, { "Fruit", "果实" }, { "Acid", "酸液" },
            { "Venom", "毒液" }, { "Plasma", "等离子" }, { "Laser", "激光" }, { "Lightning", "闪电" },
            { "Thunder", "雷电" }, { "Wind", "风" }, { "Leaf", "叶子" }, { "Bone", "骨头" },
            { "Note", "音符" }, { "Hammer", "锤子" }, { "Queen", "女王" }, { "Wave", "波" },
            { "Split", "分裂" }, { "Triple", "三连" }, { "Double", "双发" }, { "Twin", "双" },
            { "Chain", "连锁" }, { "Pierce", "穿透" }, { "Homing", "追踪" }, { "Fly", "飞行" },
            { "Magnet", "磁铁" }, { "Shadow", "影" }, { "Blood", "血" }, { "Dark", "暗" },
            { "Light", "光" }, { "Holy", "圣光" }, { "Tangle", "缠绕" }, { "Grape", "葡萄" },
            { "Apple", "苹果" }, { "Egg", "蛋" }, { "Pine", "松果" }, { "Chili", "辣椒" },
            { "Doughnut", "甜甜圈" }, { "Corn", "玉米" }, { "Squash", "南瓜" }, { "Pumpkin", "南瓜" },
            { "Repeater", "连发" }, { "SnowPea", "寒冰豌豆" }, { "FirePea", "火豌豆" }, { "Gatling", "机枪" },
            { "TwinSunflower", "双子向日葵" }, { "Sunflower", "向日葵" }, { "CherryBomb", "樱桃炸弹" },
            { "Doom", "毁灭" }, { "FumeShroom", "烟雾蘑菇" },   // 注意：Shroom 已在上面定义，勿重复（重复 key 会让静态构造抛异常→全部功能失效）
            { "CobCannonCob", "玉米炮炮弹" }, { "IceCobCannonCob", "寒冰玉米炮弹" },
        };
        public static string TranslateBulletName(string key)
        {
            if (string.IsNullOrEmpty(key)) return key;
            // 整 key 精确命中优先
            if (_bulletZh.TryGetValue(key, out var exact)) return exact;
            // 驼峰拆分（Godot 导出裁剪了 Regex.Split(string,string) → Method not found，必须手写拆分）
            var sb = new System.Text.StringBuilder();
            var word = new System.Text.StringBuilder();
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                // 大写字母且前一个不是大写（连续大写不拆，等价于 Regex 的 (?=[A-Z])）
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(key[i - 1]))
                    AppendBulletWord(sb, word);
                word.Append(c);
            }
            AppendBulletWord(sb, word);
            return sb.ToString();
        }
        static void AppendBulletWord(System.Text.StringBuilder sb, System.Text.StringBuilder word)
        {
            if (word.Length == 0) return;
            string p = word.ToString();
            if (_bulletZh.TryGetValue(p, out var zh)) sb.Append(zh);
            else sb.Append(p);
            word.Clear();
        }

        /// <summary>卡价不涨价：patcher 注入 TowerDefensePacketConfig.GetCostRise 开头，开则返回 0（金卡/重复购买不再涨价）。</summary>
        public static bool ShouldNoCostRise() { return ModSettings.NoCostRise; }

        /// <summary>零消费：patcher 注入 TowerDefensePacketConfig.GetCost 开头，开则返回 0（所有卡免费）。</summary>
        public static bool ShouldZeroCost() { return ModSettings.ZeroCost; }

        /// <summary>所有关卡可选卡：patcher 注入 TowerDefenseLevelConfig.get_packetBankMethod 开头，开则返回 CHOOSE(1)。
        /// 这样所有读取卡槽方式的地方（含选卡界面/卡槽构建）都会得到 CHOOSE。</summary>
        public static bool ShouldForceChoose() { return ModSettings.CanChooseAll; }

        /// <summary>僵王不低头：patcher 注入 TowerDefenseZombieBoss.HeadExitedEntered 开头，开则 return（不低头）。</summary>
        public static bool ShouldBossNoBow() { return ModSettings.BossNoBow; }

        /// <summary>巨人禁止投掷小鬼：patcher 注入 ImpThrowerComponent.SpawnImp 开头，开则 return（不投）。</summary>
        public static bool ShouldNoThrowImp() { return ModSettings.NoThrowImp; }

        /// <summary>成长植物秒成熟：patcher 注入 GrowUpComponent.PhysicsProcess 开头，开则计时器拉满→当场到最大形态。</summary>
        public static bool ShouldInstantGrow() { return ModSettings.InstantGrow; }
        static int _rpcHit;
        static void CacheProjectileKeys()
        {
            try
            {
                if (_projKeys != null && _projKeys.Length > 0) return;   // 已缓存
                var rmType = FindType("ResourceManager");
                if (rmType == null) { if (!_rpcLogged) { _rpcLogged = true; Bootstrap.Log("随机子弹: 找不到 ResourceManager"); } }
                string[] keys = null;
                // ① 全量清单 PROJECTILE_RESOURCE.Data（名字→路径，静态 Json 启动即有，主菜单也能拿到全量 136+ 种）
                if (rmType != null)
                {
                    try
                    {
                        var pr = rmType.GetField("PROJECTILE_RESOURCE", BindingFlags.NonPublic | BindingFlags.Static);
                        var json = pr != null ? pr.GetValue(null) : null;
                        if (json != null)
                        {
                            var dataP = json.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            var data = dataP != null ? dataP.GetValue(json) : null;
                            if (data is System.Collections.IDictionary d)
                            {
                                keys = new string[d.Count];
                                int i = 0;
                                foreach (var k in d.Keys) { keys[i++] = k as string; }
                            }
                        }
                    }
                    catch { }
                }
                // ② 回退：PROJECTILE_CONFIG 字典（战斗中已加载）
                if (keys == null || keys.Length == 0)
                {
                    try
                    {
                        var instField = rmType != null ? rmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static) : null;
                        var inst = instField != null ? instField.GetValue(null) : null;
                        var prop = rmType != null ? rmType.GetProperty("PROJECTILE_CONFIG", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) : null;
                        var dict = prop != null ? prop.GetValue(inst) : null;
                        if (dict is System.Collections.Generic.Dictionary<string, Godot.Resource> gd)
                        {
                            keys = new string[gd.Count];
                            int i = 0;
                            foreach (var k in gd.Keys) { keys[i++] = k; }
                        }
                        else if (dict is System.Collections.IDictionary idict)
                        {
                            keys = new string[idict.Count];
                            int i = 0;
                            foreach (var k in idict.Keys) { keys[i++] = k as string; }
                        }
                    }
                    catch { }
                }
                // ③ 内置保底
                if (keys == null || keys.Length == 0) keys = _defaultProjKeys;
                _projKeys = keys;
                if (_projKeys != null && _projKeys.Length > 0)
                {
                    if (!_rpcLogged) { _rpcLogged = true; Bootstrap.Log("随机子弹: 配置池=" + _projKeys.Length + " 全部=" + string.Join(",", _projKeys)); }
                    SaveCachedKeys(_projKeys);
                }
            }
            catch (System.Exception ex) { if (!_rpcLogged) { _rpcLogged = true; Bootstrap.Log("随机子弹异常: " + ex.Message); } }
        }

        /// <summary>随机子弹 = 随机发射不同种类的子弹：由 patcher 注入到 BulletField.Spawn 开头，
        /// 随机把 data.config 换成 ResourceManager.PROJECTILE_CONFIG 里的另一种子弹配置（外观/种类随机变化）。
        /// 例如豌豆射手可能随机打出寒冰豆/火豆/西瓜等不同子弹。</summary>
        static System.Reflection.MethodInfo _rpcGetCfg; // 缓存 GetProjectileConfig，避免每个子弹都反射
        static bool _rpcHitLog;
        static object _projResData;   // 缓存 PROJECTILE_RESOURCE.Data（名字→res 路径）
        static System.Collections.Generic.Dictionary<string, object> _projPathCache = new();   // name→已加载config 缓存：避免每颗子弹重复 ResourceLoader.Load（手机内存膨胀→闪退）
        /// <summary>按 PROJECTILE_RESOURCE 清单的路径直接加载子弹配置（字典 GetProjectileConfig 失败时的兜底）。每个 key 只加载一次并缓存。</summary>
        static object LoadProjectileByPath(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (_projPathCache.TryGetValue(name, out var hit)) return hit;
                if (_projResData == null)
                {
                    var rmType = FindType("ResourceManager");
                    var pr = rmType != null ? rmType.GetField("PROJECTILE_RESOURCE", BindingFlags.NonPublic | BindingFlags.Static) : null;
                    var json = pr != null ? pr.GetValue(null) : null;
                    _projResData = json != null ? json.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(json) : null;
                }
                object result = null;
                if (_projResData is System.Collections.IDictionary d && d.Contains(name))
                {
                    // d[name] 可能是 string 或 Godot Variant（Variant 结构体 `as string` 会得 null）——两种都兼容
                    object v = null;
                    try { v = d[name]; } catch { }
                    string path = v as string;
                    if (string.IsNullOrEmpty(path) && v != null) { try { path = v.ToString(); } catch { } }
                    if (!string.IsNullOrEmpty(path))
                        result = Godot.ResourceLoader.Load(path);
                }
                if (result != null) _projPathCache[name] = result;
                return result;
            }
            catch { return null; }
        }
        static System.Collections.Generic.Dictionary<string, object> _projDictCache = new();   // name→GetProjectileConfig 结果缓存（避免每 60 帧每颗子弹重复反射 Invoke）
        static object GetProjCfgCached(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (_projDictCache.TryGetValue(name, out var c)) return c;
                object r = null;
                if (_rpcGetCfg != null) r = _rpcGetCfg.Invoke(null, new object[] { name });
                _projDictCache[name] = r;
                return r;
            }
            catch { return null; }
        }
        /// <summary>从发射者节点解析「种类级」子弹：依次试 PacketConfig.saveKey / 节点类名。未命中返回 null。</summary>
        static bool _pktBulletMissLogged;
        static string ResolvePacketBulletFor(Godot.GodotObject owner)
        {
            try
            {
                string sk = ReadPacketSaveKeyOf(owner as Godot.Node);
                if (sk != null)
                {
                    var r = ModSettings.GetPerPacketBullet(sk);
                    if (r != null) return r;
                }
                string cls = owner.GetType().Name;
                if (cls.StartsWith("TowerDefense", StringComparison.Ordinal)) cls = cls.Substring("TowerDefense".Length);
                var r2 = ModSettings.GetPerPacketBullet(cls);
                if (r2 != null) return r2;
                if (!_pktBulletMissLogged)
                {
                    _pktBulletMissLogged = true;
                    Bootstrap.Log("种类子弹: 未匹配 类名=" + cls + " saveKey=" + (sk ?? "null"));
                }
            }
            catch { }
            return null;
        }

        /// <summary>反射读节点上 PacketConfig 字段的 saveKey（与 ESP.ReadVaseContent 同一条已实测路径）。</summary>
        static string ReadPacketSaveKeyOf(Godot.Node n)
        {
            try
            {
                if (n == null) return null;
                var t = n.GetType();
                while (t != null)
                {
                    foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    {
                        if (f.FieldType.Name.IndexOf("PacketConfig", StringComparison.Ordinal) < 0) continue;
                        object cfg = null;
                        try { cfg = f.GetValue(n); } catch { }
                        if (cfg == null) continue;
                        var ct = cfg.GetType();
                        var sk = ct.GetField("saveKey", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (sk != null)
                        {
                            var v = sk.GetValue(cfg);
                            if (v != null) return v.ToString();
                        }
                        var sp = ct.GetProperty("saveKey", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (sp != null)
                        {
                            var v = sp.GetValue(cfg, null);
                            if (v != null) return v.ToString();
                        }
                    }
                    t = t.BaseType;
                }
            }
            catch { }
            return null;
        }

        /// <summary>按 key 取子弹配置（个体级子弹用）：字典缓存 → 资源路径回退。找不到返回 null。</summary>
        static object GetProjectileConfigByName(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (_rpcGetCfg == null)
                {
                    var tdmType = FindType("TowerDefenseManager");
                    _rpcGetCfg = tdmType != null ? tdmType.GetMethod("GetProjectileConfig", new Type[] { typeof(string) }) : null;
                }
                string n = name == "IceCobCannonCob" ? "CobCannonCob" : name;
                object c = GetProjCfgCached(n);
                if (c == null) c = LoadProjectileByPath(n);
                return c;
            }
            catch { return null; }
        }

        /// <summary>无视全局开关，随机换一种子弹配置（个体级「随机子弹」用）。</summary>
        public static object RandomAnyProjectileConfig(object currentConfig)
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0)
                {
                    CacheProjectileKeys();
                    if (_projKeys == null || _projKeys.Length == 0) return currentConfig;
                }
                var c = GetProjectileConfigByName(PickRandomProjectileName());
                return c ?? currentConfig;
            }
            catch { return currentConfig; }
        }

        public static object RandomProjectileConfig(object currentConfig)
        {
            if (!_rpcCalled)
            {
                _rpcCalled = true;
                Bootstrap.Log("随机子弹: RandomProjectileConfig 被调用 随机=" + ModSettings.BulletRandom + " 当前config=" + (currentConfig != null ? currentConfig.GetType().Name : "null"));
            }
            try
            {
                // 自定义子弹类型（玩家在面板选了一种子弹）：所有植物子弹替换成该种类，优先于随机
                if (!string.IsNullOrEmpty(ModSettings.BulletType))
                {
                    if (_rpcGetCfg == null)
                    {
                        var tdmType = FindType("TowerDefenseManager");
                        _rpcGetCfg = tdmType != null ? tdmType.GetMethod("GetProjectileConfig", new Type[] { typeof(string) }) : null;
                        if (_rpcGetCfg == null) return currentConfig;
                    }
                    string bt = ModSettings.BulletType;
                    if (bt == "IceCobCannonCob") bt = "CobCannonCob";   // 寒冰玉米炮弹：游戏无独立配置 → 映射到玉米炮弹
                    var fixedCfg = GetProjCfgCached(bt);
                    if (fixedCfg == null)
                        fixedCfg = LoadProjectileByPath(bt);   // 字典没有 → 按 PROJECTILE_RESOURCE 清单路径直接加载
                    if (fixedCfg != null)
                    {
                        _rpcHit++;
                        if (_rpcHit == 1)
                            Bootstrap.Log("自定义子弹: 生效 类型=" + ModSettings.BulletType + " 旧=" + (currentConfig != null ? currentConfig.GetType().Name : "null"));
                        return fixedCfg;
                    }
                    if (!_rpcHitLog) { _rpcHitLog = true; Bootstrap.Log("自定义子弹: 未找到类型=" + ModSettings.BulletType + "（字典+清单路径均失败）"); }
                    return currentConfig;
                }
                if (!ModSettings.BulletRandom) return currentConfig;
                if (_projKeys == null || _projKeys.Length == 0) { CacheProjectileKeys(); if (_projKeys == null || _projKeys.Length == 0) return currentConfig; }
                // 随机池过滤非攻击类（硬币/阳光/宝箱等——随机到会导致"有时失效"）
                string name = PickRandomProjectileName();
                // 缓存 GetProjectileConfig（高频调用，不能每子弹都 FindType+GetMethod）
                if (_rpcGetCfg == null)
                {
                    var tdmType = FindType("TowerDefenseManager");
                    _rpcGetCfg = tdmType != null ? tdmType.GetMethod("GetProjectileConfig", new Type[] { typeof(string) }) : null;
                    if (_rpcGetCfg == null) return currentConfig;
                }
                if (string.IsNullOrEmpty(name)) return currentConfig;
                var cfg = GetProjCfgCached(name);
                if (cfg == null) cfg = LoadProjectileByPath(name);   // 字典没有 → 按清单路径直接加载（保证随机到的都生效）
                if (cfg != null)
                {
                    _rpcHit++;
                    if (_rpcHit == 1)
                        Bootstrap.Log("随机子弹: 换种类生效 新=" + name + " 旧=" + (currentConfig != null ? currentConfig.GetType().Name : "null"));
                }
                return cfg ?? currentConfig;
            }
            catch (System.Exception ex) { Bootstrap.Log("随机子弹换种类异常: " + ex.Message); return currentConfig; }
        }

        /// <summary>随机选一个攻击子弹（避开硬币/阳光/宝箱/磁铁等非攻击类，随机 8 次选不到就任意）。</summary>
        static string PickRandomProjectileName()
        {
            try
            {
                if (_projKeys == null || _projKeys.Length == 0) return "";
                for (int i = 0; i < 8; i++)
                {
                    var n = _projKeys[_bulletRand.Next(_projKeys.Length)];
                    if (string.IsNullOrEmpty(n)) continue;
                    if (n.Contains("Coin") || n.Contains("Sun") || n.Contains("Magnet") ||
                        n.Contains("Chest") || n.Contains("Token") || n.Contains("Silver") || n.Contains("Gold") ||
                        n.Contains("Catapult") || n.Contains("Cannon") || n.Contains("Cob") || n.Contains("Butter") ||
                        n.Contains("Kernal") || n.Contains("Spike") || n.Contains("Puff") ||
                        n.Contains("Squash") || n.Contains("Chomper") || n.Contains("Cabbage") || n.Contains("Doom") ||
                        n.Contains("Grenade") || n.Contains("Bomb") || n.Contains("Mine"))
                        continue;
                    return n;
                }
                return _projKeys[_bulletRand.Next(_projKeys.Length)];
            }
            catch { return _projKeys != null && _projKeys.Length > 0 ? _projKeys[0] : ""; }
        }

        /// <summary>随机子弹方向+速度：由 patcher 注入到 BulletField.Spawn（data.vel）。
        /// 随机开时每颗子弹方向偏转 ±25° + 速度 0.7~1.3 → 子弹乱飞（斜飞/直线/追踪混合），随机效果明显。
        /// 注意：追踪子弹（trackOpen=true）的 vel 会被 ProcessTrackData 覆盖，不受影响。</summary>
        public static Godot.Vector2 RandomizeVel(Godot.Vector2 vel)
        {
            if (!ModSettings.BulletRandom) return vel;
            float len = vel.Length();
            if (len < 1f) return vel;
            float ang = (float)((_bulletRand.NextDouble() * 2.0 - 1.0) * 0.44);   // ±25°
            float nx = vel.X * Mathf.Cos(ang) - vel.Y * Mathf.Sin(ang);
            float ny = vel.X * Mathf.Sin(ang) + vel.Y * Mathf.Cos(ang);
            return new Godot.Vector2(nx, ny).Normalized() * len * (float)(0.7 + _bulletRand.NextDouble() * 0.6);
        }

        static bool _bulkPlanting;
        static System.Reflection.MethodInfo _plantColumnMethod;

    }
}
