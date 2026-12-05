using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 刷怪/刷卡：枚举所有植物/僵尸 ID + 三种刷出方式 =====

        static MethodInfo _getBankData;
        static MethodInfo _getPlantList;
        static MethodInfo _getZombieList;
        static MethodInfo _getPacketConfig;
        static MethodInfo _addPacket;
        static MethodInfo _spawnPacket;
        static MethodInfo _getMapCellPlantPos;
        static MethodInfo _plant;
        /// <summary>最近一次 SpawnCharacter 造出来的节点。
        /// ★ 实测 config.Plant **只构造、不插入场景树**（诊断原话：
        ///   “返回=TowerDefenseZombieTarget 不在场景树”），所以生成的实体永远不会出现，
        ///   后续每 30 帧的场景扫描恒为“僵尸数=0”。这里把节点交出去让 NetSpawnEntity 补插。</summary>
        static Node _lastSpawned;

        /// <summary>枚举所有植物或僵尸 ID（TowerDefensePacketBankData.GetPlantList/GetZombieList）。</summary>
        public static System.Collections.Generic.List<string> GetPacketIds(bool plant)
        {
            var list = new System.Collections.Generic.List<string>();
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) return list;
                if (_getBankData == null)
                    _getBankData = _tdmType.GetMethod("GetPacketBankData", new Type[] { typeof(string) });
                if (_getBankData == null) return list;
                var bank = _getBankData.Invoke(null, new object[] { plant ? "GeneralPlant" : "GeneralZombie" });
                if (bank == null) { Bootstrap.Log("获取卡包ID失败: GetPacketBankData 返回 null"); return list; }
                object result = null;
                if (plant)
                {
                    if (_getPlantList == null) _getPlantList = bank.GetType().GetMethod("GetPlantList", Type.EmptyTypes);
                    if (_getPlantList == null) return list;
                    result = _getPlantList.Invoke(bank, null);
                }
                else
                {
                    // 僵尸：遍历所有卡包收集 GetZombieList()（不依赖固定卡包名，"GeneralZombie" 可能不是卡包 key 导致返回 null）
                    if (_rmType == null) _rmType = FindType("ResourceManager");
                    object rmInst = null;
                    if (_rmType != null)
                    {
                        try
                        {
                            // 坑：Instance 是 public static 字段（不是属性）——GetProperty 会返回 null 导致僵尸列表为 0
                            var fld = _rmType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                            if (fld != null) rmInst = fld.GetValue(null);
                            if (rmInst == null)
                            {
                                var p = _rmType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                                if (p != null) rmInst = p.GetValue(null);
                            }
                        }
                        catch { }
                    }
                    if (rmInst == null) { Bootstrap.Log("获取卡包ID: ResourceManager.Instance 为空"); return list; }
                    var banksProp = rmInst.GetType().GetProperty("TOWERDEFENSE_PACKETBANKS", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (banksProp == null) { Bootstrap.Log("获取卡包ID: 找不到 TOWERDEFENSE_PACKETBANKS"); return list; }
                    var banks = banksProp.GetValue(rmInst);
                    if (banks is System.Collections.IDictionary bdict)
                    {
                        foreach (var bk in bdict.Keys)
                        {
                            try
                            {
                                if (bk == null) continue;
                                var bank2 = _getBankData.Invoke(null, new object[] { bk });
                                if (bank2 == null) continue;
                                var zl = bank2.GetType().GetMethod("GetZombieList", Type.EmptyTypes);
                                if (zl == null) continue;
                                var r = zl.Invoke(bank2, null);
                                if (r is System.Collections.IEnumerable en2)
                                {
                                    foreach (var item in en2)
                                    {
                                        if (item == null) continue;
                                        string s = item is string str ? str : item.ToString();
                                        if (s.Length > 0 && !list.Contains(s)) list.Add(s);
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
                // 用 IEnumerable 遍历（合并后 Godot.Collections.Array<string> 类型用 as 转换会失败，导致列表为 0）
                if (result is System.Collections.IEnumerable en)
                {
                    foreach (var item in en)
                    {
                        if (item == null) continue;
                        string s = item is string str ? str : item.ToString();
                        if (s.Length > 0) list.Add(s);
                    }
                }
                Bootstrap.Log("获取卡包ID: " + (plant ? "植物" : "僵尸") + " 数量=" + list.Count);
            }
            catch { }
            return list;
        }

        /// <summary>枚举全部子弹类型 key（PROJECTILE_RESOURCE 清单，供外置修改器选择自定义子弹）。</summary>
        public static string[] GetBulletTypeKeys()
        {
            try
            {
                return _projKeys ?? _defaultProjKeys;
            }
            catch { return _defaultProjKeys; }
        }

        /// <summary>添加到物品栏：TowerDefenseManager.AddPacket(packetName)。
        /// charm=true 时卡槽里的卡带魅惑（种下自动反转阵营）：AddPacket 内部会 Duplicate config（复制 overrideHypnoses），
        /// 所以临时设共享 config.overrideHypnoses=true → AddPacket → 恢复即可（卡槽副本已持有 true）。</summary>
        public static bool AddPacketToInventory(string id, bool charm = false)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                if (_addPacket == null)
                    _addPacket = tdm.GetType().GetMethod("AddPacket");   // AddPacket 只有 1 个重载（可选参），GetMethod 按名即可
                if (_addPacket == null) return false;
                if (charm)
                {
                    var cfg = GetConfig(id);
                    if (cfg != null)
                    {
                        SetConfigHypnoses(cfg, true);
                        _addPacket.Invoke(tdm, new object[] { id, null });
                        SetConfigHypnoses(cfg, false);   // 恢复共享 config；卡槽里的 Duplicate 副本已复制 true
                        return true;
                    }
                }
                _addPacket.Invoke(tdm, new object[] { id, null });
                return true;
            }
            catch { return false; }
        }

        /// <summary>刷出卡牌掉落：SpawnPacket(config, 格子世界坐标, aliveTime, isFall)。
        /// charm=true 时掉落的卡带魅惑：SpawnPacket 里掉落卡牌持有传入的 config 引用（不 Duplicate），
        /// 所以用一份 Duplicate 副本（overrideHypnoses=true）传给 SpawnPacket，不影响共享 config。</summary>
        public static bool SpawnPacketToScene(string id, Vector2I gridPos, bool charm = false)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { Bootstrap.Log("刷卡牌失败: 无 TDM 实例"); return false; }
                var cfg = GetConfig(id);
                if (cfg == null) { Bootstrap.Log("刷卡牌失败: GetConfig(" + id + ") 为空"); return false; }
                // 每次生成用独立 config 副本（共享 config 内部状态可能导致"刷全场只刷一个"）
                try
                {
                    var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                    if (dm != null) { var dup = dm.Invoke(cfg, new object[] { true }); if (dup != null) cfg = dup; }
                }
                catch { }
                if (charm)
                {
                    var dup = DuplicateConfig(cfg);
                    if (dup != null)
                    {
                        SetConfigHypnoses(dup, true);
                        cfg = dup;
                    }
                }
                if (_getMapCellPlantPos == null)
                    _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                if (_getMapCellPlantPos == null) { Bootstrap.Log("刷卡牌失败: 找不到 GetMapCellPlantPos"); return false; }
                var pos = (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { gridPos });
                if (_spawnPacket == null)
                    _spawnPacket = FindMethodByPrefix(tdm.GetType(), "SpawnPacket", new Type[] { cfg.GetType(), typeof(Vector2), typeof(double), typeof(bool) });
                if (_spawnPacket == null) { Bootstrap.Log("刷卡牌失败: 找不到 SpawnPacket 方法"); return false; }
                _spawnPacket.Invoke(tdm, FillArgs(_spawnPacket, new object[] { cfg, pos, 30.0, false }));
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("刷卡牌异常: " + ex.Message); return false; }
        }

        /// <summary>设置 config.overrideHypnoses（魅惑标记，GetHypnoses() 返回它）。</summary>
        static void SetConfigHypnoses(object cfg, bool val)
        {
            try
            {
                var f = cfg.GetType().GetField("overrideHypnoses", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(bool)) f.SetValue(cfg, val);
            }
            catch { }
        }

        /// <summary>Duplicate 一份 config（Resource.Duplicate(true)），失败返回 null。</summary>
        static object DuplicateConfig(object cfg)
        {
            try
            {
                var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                if (dm != null) return dm.Invoke(cfg, new object[] { true });
            }
            catch { }
            return null;
        }

        /// <summary>刷出实物：TowerDefensePacketConfig.Plant(gridPos, playAudio, noLimit, ...)。
        /// charm=true 时刷出魅惑阵营：设置 config.overrideHypnoses=true 后 Plant——Plant 的 deferred 初始化
        /// （&lt;Plant&gt;b__0）里 if(GetHypnoses()) 会自动调用 character.Hypnoses() 做完整的魅惑处理
        /// （反转 camp + 转向 + 清 target），比手动改 camp 可靠（手动改在角色未初始化时拿不到正确 camp）。</summary>
        public static bool SpawnCharacter(string id, Vector2I gridPos, bool charm = false)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) { Bootstrap.Log("刷实物失败: GetConfig(" + id + ") 为空"); return false; }
                // 每次种植用独立 config 副本（共享 config 内部状态会导致"刷全场自选只刷一个"——Plant 可能记录已种位置/状态）
                try
                {
                    var dm = cfg.GetType().GetMethod("Duplicate", new Type[] { typeof(bool) });
                    if (dm != null) { var dup = dm.Invoke(cfg, new object[] { true }); if (dup != null) cfg = dup; }
                }
                catch { }
                if (_plant == null || _plant.DeclaringType == null
                    || !_plant.DeclaringType.IsInstanceOfType(cfg))
                    _plant = FindMethodByPrefix(cfg.GetType(), "Plant", new Type[] { typeof(Vector2I), typeof(bool), typeof(bool) });
                if (_plant == null) { Bootstrap.Log("刷实物失败: 找不到 Plant 方法"); return false; }
                // 魅惑：临时设 overrideHypnoses=true，让原生 Plant 流程自动 Hypnoses（正确处理初始化时序）
                object origHypnoses = null;
                bool hypnosesSet = false;
                if (charm)
                {
                    try
                    {
                        var hf = cfg.GetType().GetField("overrideHypnoses", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (hf != null && hf.FieldType == typeof(bool))
                        {
                            origHypnoses = hf.GetValue(cfg);
                            hf.SetValue(cfg, true);
                            hypnosesSet = true;
                        }
                    }
                    catch { }
                }
                object ret = null;
                // ★ 这里原来是空 catch —— 后果是“刷失败也返回 true”，调用方无法区分。
                //   对战标靶僵尸就这么假成功过（日志写着“已生成”，场上其实什么都没有）。
                //   现在把真实异常打出来（前几次），不动返回值语义以免影响既有调用方。
                try { ret = _plant.Invoke(cfg, FillArgs(_plant, new object[] { gridPos, true, true })); }
                catch (Exception ex)
                {
                    if (_spawnErrLogged < 3)
                    {
                        _spawnErrLogged++;
                        Bootstrap.Log("刷实物异常 " + id + " @(" + gridPos.X + "," + gridPos.Y + "): " +
                                      ex.GetType().Name + " " + ex.Message);
                    }
                }
                _lastSpawned = ret as Node;
                if (ret == null && !charm && _spawnNullLogged < 3)
                {
                    _spawnNullLogged++;
                    Bootstrap.Log("刷实物返回 null: " + id + " @(" + gridPos.X + "," + gridPos.Y +
                                  ") 方法=" + _plant.DeclaringType.Name + "." + _plant.Name);
                }
                // ★ 关键诊断：返回值非 null ≠ 真的生成。
                //   场景扫描一直是“僵尸数=0”，说明这条路径返回了东西但**没落到场景树里**，
                //   所以标靶僵尸实际上从来没生成过（日志里的“已生成”是假的）。
                //   这里把真正调用的方法、返回类型、是否在树里一次打出来。
                if (_spawnDiagLogged < 3)
                {
                    _spawnDiagLogged++;
                    string rt = ret == null ? "null" : ret.GetType().Name;
                    string inTree = "不是Node";
                    try { if (ret is Node rn) inTree = rn.IsInsideTree() ? "已在场景树" : "不在场景树"; } catch { }
                    Bootstrap.Log("刷实物诊断: " + id + " 方法=" + _plant.DeclaringType.Name + "." + _plant.Name +
                                  " 返回=" + rt + " " + inTree);
                    Bootstrap.FlushLog();
                }
                if (hypnosesSet)
                {
                    try
                    {
                        var hf = cfg.GetType().GetField("overrideHypnoses", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (hf != null) hf.SetValue(cfg, origHypnoses ?? false);
                    }
                    catch { }
                }
                if (charm)
                {
                    Bootstrap.Log("刷实物魅惑: " + id + " overrideHypnoses=" + hypnosesSet + " ret=" + (ret != null ? ret.GetType().Name : "null"));
                    // 兜底：若角色已就绪（非 deferred 场景），直接调 Hypnoses 补一次
                    if (ret is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    {
                        try
                        {
                            var hm = n2.GetType().GetMethod("Hypnoses", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (hm != null)
                            {
                                var ps = hm.GetParameters();
                                hm.Invoke(n2, FillArgs(hm, new object[] { -1.0, true }));
                            }
                        }
                        catch { }
                    }
                }
                // ★ 返回真实结果：Plant 返回 null 就是没种下去（格子被占/越界/放置检查不过）。
                //   旧代码无条件 return true，导致刷区域计数偏大 —— UI 上写着「成功 5」
                //   而场上只多了 2 个，反而更难排查。
                return ret != null;
            }
            catch (System.Exception ex) { Bootstrap.Log("刷实物异常: " + ex.Message); return false; }
        }

        static bool _cfgDiagLogged;
        /// <summary>刷实物诊断计数（只打前几次，避免刷屏）。</summary>
        static int _spawnErrLogged, _spawnNullLogged, _spawnDiagLogged;

        /// <summary>当前战斗 control 节点（找不到返回 null）。
        /// 自绘分界线用它当容器 —— 它就在草坪的坐标系里。
        /// 上一版找不到草坪节点就回退成 root，而 root 是屏幕坐标系，
        /// 拿草坪坐标去画就在屏幕外，所以日志里那条“容器=root（可能看不见）”就是看不见的原因。</summary>
        public static Node NetBattleControlNode()
        {
            try
            {
                // ★ 用本项目里**已经在用**的写法：
                //     var root = GetTreeRoot(); FindNodeByTypeName(root, "TowerDefenseControlNew")
                //   （ForceWinAll / 诊断那几处都是这么拿 control 的，一直好用。）
                //   我之前试的 CurrentControl 属性返回 null、GetBattleControl 也不对，白折腾。
                var root = GetTreeRoot();
                if (root == null) return null;
                return FindNodeByTypeName(root, "TowerDefenseControlNew");
            }
            catch { return null; }
        }

        /// <summary>角色节点容器（TowerDefenseManager.GetCharacterNode，静态）。
        /// 源码依据：AddWarningColumn 就是把新建的 WarningLine 挂到这下面并用它的坐标系定位。</summary>
        public static Node NetCharacterNode()
        {
            try
            {
                if (_tdmType == null) return null;
                var m = _tdmType.GetMethod("GetCharacterNode", Type.EmptyTypes);
                return m != null ? m.Invoke(null, null) as Node : null;
            }
            catch { return null; }
        }

        /// <summary>格子 → 世界坐标。★ 用 TowerDefenseManager.GetMapCellPos ——
        /// 源码里 AddWarningColumn 就是这么定位的：
        ///   wl.GlobalPosition = instance.GetMapCellPos(new Vector2I(column + 1, 1)) + new Vector2(-10f, 0f);
        /// （之前试的 GetMapCellPlantPos 恒返回 0，是另一个方法。）</summary>
        public static Vector2 NetMapCellPos(Vector2I grid)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return new Vector2(-1e7f, -1e7f);
                var m = tdm.GetType().GetMethod("GetMapCellPos", new Type[] { typeof(Vector2I) });
                if (m == null) return new Vector2(-1e7f, -1e7f);
                if (m.Invoke(tdm, new object[] { grid }) is Vector2 v) return v;
            }
            catch { }
            return new Vector2(-1e7f, -1e7f);
        }

        /// <summary>草坪尺寸：格子尺寸 × 列数（源码里警戒线 sprite 的长度就是这么算的：
        /// GetMapGridSize().X * GetMapGridNum().X - 20f）。</summary>
        public static float NetLawnLength()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return 0f;
                var t = tdm.GetType();
                float cell = 0f;
                var ms = t.GetMethod("GetMapGridSize", Type.EmptyTypes);
                if (ms != null && ms.Invoke(tdm, null) is Vector2 sz) cell = sz.X;
                int cols = 0;
                var mn = t.GetMethod("GetMapGridNum", Type.EmptyTypes);
                if (mn != null && mn.Invoke(tdm, null) is Vector2I n) cols = n.X;
                if (cell > 0f && cols > 0) return cell * cols - 20f;
            }
            catch { }
            return 0f;
        }

        /// <summary>本关地图列数（TowerDefenseManager.GetMapGridNum().X）。拿不到返回 0。</summary>
        public static int NetMapGridNumX()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return 0;
                var m = tdm.GetType().GetMethod("GetMapGridNum", Type.EmptyTypes);
                if (m != null && m.Invoke(tdm, null) is Vector2I n) return n.X;
            }
            catch { }
            return 0;
        }

        /// <summary>按节点类型名删掉场景里的所有小推车（兑底方案）。
        /// CommandManager.RemoveAllMowers() 在某些时候不生效，这里直接把
        /// TowerDefenseMowerDefault / TowerDefenseMowerSun 等节点 QueueFree。</summary>
        public static int NetKillMowerNodes()
        {
            int n = 0;
            try
            {
                var root = GetTreeRoot();
                if (root == null) return 0;
                n = KillMowerWalk(root, 0);
            }
            catch { }
            return n;
        }

        static int KillMowerWalk(Node node, int depth)
        {
            int n = 0;
            if (node == null || depth > 14) return 0;
            try
            {
                var kids = node.GetChildren(true);
                for (int i = 0; i < kids.Count; i++)
                {
                    var c = kids[i];
                    if (c == null) continue;
                    string tn = c.GetType().Name;
                    if (tn.StartsWith("TowerDefenseMower", StringComparison.Ordinal))
                    {
                        try { c.QueueFree(); n++; } catch { }
                        continue;   // 整个子树一起掉
                    }
                    n += KillMowerWalk(c, depth + 1);
                }
            }
            catch { }
            return n;
        }


        /// <summary>场景树根（给 NetPvp 的扫描用）。</summary>
        public static Node NetTreeRoot() { try { return GetTreeRoot(); } catch { return null; } }
        /// <summary>铲子铲植物 hook：由 patcher 注入到 TowerDefenseCellInstance.Shovel 开头。
        /// ShovelCherry 开时，在随机一个僵尸脚下生成樱桃炸弹（每次铲植物触发）。</summary>
        public static void OnCellShovel(object cell)
        {
            try
            {
                if (!ModSettings.ShovelCherry) return;
                var cid = FindCherryId();
                if (cid.Length == 0) { if (!_cherryIdLogged) { _cherryIdLogged = true; Bootstrap.Log("铲子樱桃: 未找到樱桃卡ID"); } return; }
                Node2D zombie = PickRandomZombie();
                if (zombie == null)
                {
                    // 兜底：临时从场景树里找一个僵尸
                    try
                    {
                        if (cell is Node co)
                        {
                            var tree = co.GetTree();
                            if (tree != null && tree.Root != null) zombie = FindAnyZombie(tree.Root);
                        }
                    }
                    catch { }
                }
                if (zombie == null || !GodotObject.IsInstanceValid(zombie)) return;
                var grid = FindPropOrFieldVal(zombie, "gridPos");
                if (grid is Vector2I gp && gp.X >= 1)
                {
                    SpawnCharacter(cid, gp);
                    Bootstrap.Log("铲子樱桃: 在僵尸脚下 " + gp + " 生成 " + cid);
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("铲子樱桃异常: " + ex.Message); }
        }

        static string _cherryId;
        static bool _cherryIdLogged;
        /// <summary>从植物列表里找樱桃炸弹卡 ID（CherryBomb / 各种樱桃）；找不到就硬编码用 "CherryBomb"。</summary>
        static string FindCherryId()
        {
            if (_cherryId != null) return _cherryId;
            _cherryId = "CherryBomb";   // 默认樱桃炸弹（游戏目录 res://Asset/.../CherryBomb/）
            try
            {
                var ids = GetPacketIds(true);
                foreach (var id in ids)
                {
                    if (id.IndexOf("Cherry", System.StringComparison.OrdinalIgnoreCase) >= 0) { _cherryId = id; return id; }
                }
            }
            catch { }
            return _cherryId;
        }

        /// <summary>从共享僵尸缓存随机挑一个活着的僵尸（缓存 60 帧刷新）。</summary>
        static Node2D PickRandomZombie()
        {
            try
            {
                if (_cacheZombies.Count == 0) return null;
                for (int i = 0; i < 30; i++)
                {
                    var z = _cacheZombies[_bulletRand.Next(_cacheZombies.Count)];
                    if (z != null && GodotObject.IsInstanceValid(z)) return z;
                }
            }
            catch { }
            return null;
        }

        /// <summary>遍历树找一个僵尸（兜底）。</summary>
        static Node2D FindAnyZombie(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Node2D n2 && GodotObject.IsInstanceValid(n2) && ESP.GetCamp(n2) == "Zombie")
                        return n2;
                }
                catch { }
                var r = FindAnyZombie(child);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>供 EntityTools 等访问卡牌配置对象（TowerDefensePacketConfig）。</summary>
        public static object GetConfigPublic(string id) { return GetConfig(id); }

        static object GetConfig(string id)
        {
            try
            {
                if (_tdmType == null) { GetTdmInstance(); if (_tdmType == null) { if (!_cfgDiagLogged) { _cfgDiagLogged = true; Bootstrap.Log("GetConfig: 无 TDM 类型"); } return null; } }
                if (_getPacketConfig == null)
                    _getPacketConfig = _tdmType.GetMethod("GetPacketConfig", new Type[] { typeof(string) });
                if (_getPacketConfig == null) { if (!_cfgDiagLogged) { _cfgDiagLogged = true; Bootstrap.Log("GetConfig: 找不到 GetPacketConfig(string)"); } return null; }
                var r = _getPacketConfig.Invoke(null, new object[] { id });
                if (r == null && !_cfgDiagLogged) { _cfgDiagLogged = true; Bootstrap.Log("GetConfig(" + id + ") 返回 null"); }
                return r;
            }
            catch (System.Exception ex) { if (!_cfgDiagLogged) { _cfgDiagLogged = true; Bootstrap.Log("GetConfig 异常: " + ex.Message); } return null; }
        }

        /// <summary>按方法名 + 参数前缀匹配查找方法（处理可选参数导致 GetMethod 精确匹配失败）。</summary>
        static System.Reflection.MethodInfo FindMethodByPrefix(Type t, string name, Type[] prefixTypes)
        {
            try
            {
                foreach (var mi in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static))
                {
                    if (mi.Name != name) continue;
                    var ps = mi.GetParameters();
                    if (ps.Length < prefixTypes.Length) continue;
                    bool ok = true;
                    for (int i = 0; i < prefixTypes.Length; i++)
                        if (ps[i].ParameterType != prefixTypes[i]) { ok = false; break; }
                    if (ok) return mi;
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("FindMethodByPrefix(" + name + ") 异常: " + ex.Message); }
            return null;
        }

        /// <summary>精确匹配方法（参数个数+类型完全一致，跳过泛型重载，含非 public）。
        /// 用途：GetMethod(name, types) 在泛型+非泛型重载并存时抛 AmbiguousMatchException（如 GetFeature(StringName) vs GetFeature&lt;T&gt;(StringName)），
        /// 且默认 BindingFlags 找不到 internal 方法（如 BulletField.TryChangeBulletDataInPlace）。</summary>
        static System.Reflection.MethodInfo FindMethodExact(Type t, string name, Type[] paramTypes)
        {
            try
            {
                foreach (var mi in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static))
                {
                    if (mi.Name != name) continue;
                    if (mi.IsGenericMethodDefinition) continue;   // 跳过泛型重载（GetFeature<T> 等）
                    var ps = mi.GetParameters();
                    if (ps.Length != paramTypes.Length) continue;
                    bool ok = true;
                    for (int i = 0; i < ps.Length; i++)
                        if (ps[i].ParameterType != paramTypes[i]) { ok = false; break; }
                    if (ok) return mi;
                }
            }
            catch { }
            return null;
        }

        /// <summary>用头部实参填充完整参数列表（可选参数用默认值）。</summary>
        static object[] FillArgs(System.Reflection.MethodInfo mi, object[] head)
        {
            var ps = mi.GetParameters();
            var args = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                if (i < head.Length) args[i] = head[i];
                else args[i] = ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null;
            }
            return args;
        }

    }
}
