using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 实体属性「真实落点」读写（供 EntityTools / 外置修改器复用，2026-09-09）=====
        // 背景：实体节点的裸字段多为配置缓存/初始化值；真实玩法数值在
        //   instance（血量 hitpoints/hitpointsBase + hitpointScale 属性）、
        //   FireComponent（攻速 fireInterval）、transformPoint（大小 Scale）、
        //   config（阳光 overrideCost / 冷却 overridePacketCooldown）。
        // 原 EntityTools 反射直改节点裸字段 → 改了不生效/被还原。这里提供语义键→真实对象路由。
        internal static bool IsPlantEntity(Node2D n)
        {
            try { return n.GetType().Name.StartsWith("TowerDefensePlant", StringComparison.Ordinal); }
            catch { return false; }
        }

        /// <summary>读取实体语义字段当前真实值（hp/hitpointScale/scale/attack/cost/cooldown）。命中返回 true 并 out 数值。</summary>
        internal static bool ReadEntityReal(Node2D n, string prop, out double v)
        {
            v = 0;
            try
            {
                switch (prop)
                {
                    case "hp":
                    {
                        var inst = FindFieldVal(n, "instance");
                        var f = inst == null ? null : FindFieldInfo(inst, "hitpoints");
                        if (f == null) return false;
                        v = Convert.ToDouble(f.GetValue(inst), System.Globalization.CultureInfo.InvariantCulture);
                        return true;
                    }
                    case "hitpointScale":
                    {
                        var inst = FindFieldVal(n, "instance");
                        if (inst == null) return false;
                        var sp = inst.GetType().GetProperty("hitpointScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (sp != null && sp.PropertyType == typeof(double)) { v = (double)sp.GetValue(inst); return true; }
                        var f = FindFieldInfo(inst, "hitpointScale");
                        if (f != null) { v = Convert.ToDouble(f.GetValue(inst), System.Globalization.CultureInfo.InvariantCulture); return true; }
                        return false;
                    }
                    case "scale":
                    {
                        var tp = FindFieldVal(n, "transformPoint");
                        if (tp is Node2D nd && GodotObject.IsInstanceValid(nd)) { v = nd.Scale.X; return true; }
                        v = n.Scale.X; return true;
                    }
                    case "attack":
                    {
                        if (!IsPlantEntity(n)) return false;
                        var comp = FindPlantFireComponent(n);
                        if (comp == null) return false;
                        var t = comp.GetType();
                        var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                        var f = t.GetField("fireInterval", bf);
                        if (f != null && f.FieldType == typeof(float)) { v = (double)(float)f.GetValue(comp); return true; }
                        var nfp = n.GetType().GetProperty("fireInterval", bf);
                        if (nfp != null && nfp.PropertyType == typeof(double)) { v = (double)nfp.GetValue(n); return true; }
                        return false;
                    }
                    case "cost":
                    {
                        if (!IsPlantEntity(n)) return false;
                        var cfg = FindPropOrFieldVal(n, "config");
                        var f = cfg == null ? null : FindFieldInfo(cfg, "overrideCost");
                        if (f == null) return false;
                        v = Convert.ToDouble(f.GetValue(cfg), System.Globalization.CultureInfo.InvariantCulture);
                        return true;
                    }
                    case "cooldown":
                    {
                        if (!IsPlantEntity(n)) return false;
                        var cfg = FindPropOrFieldVal(n, "config");
                        var f = cfg == null ? null : FindFieldInfo(cfg, "overridePacketCooldown");
                        if (f == null) return false;
                        v = Convert.ToDouble(f.GetValue(cfg), System.Globalization.CultureInfo.InvariantCulture);
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>写入实体语义字段到真实对象。返回 "ok" 或 "err:原因"。</summary>
        internal static string WriteEntityReal(Node2D n, string prop, double v)
        {
            try
            {
                switch (prop)
                {
                    case "hp": ApplyPlantHpDirect(n, v); return "ok";
                    case "hitpointScale":
                    {
                        var inst = FindFieldVal(n, "instance");
                        if (inst == null) return "err:无 instance";
                        var t = inst.GetType();
                        var sp = t.GetProperty("hitpointScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (sp != null && sp.PropertyType == typeof(double))
                        {
                            var setter = sp.GetSetMethod(true);
                            if (setter != null) { setter.Invoke(inst, new object[] { v }); return "ok"; }
                            return "err:hitpointScale 无 setter";
                        }
                        var f = FindFieldInfo(inst, "hitpointScale");
                        if (f != null && (f.FieldType == typeof(double) || f.FieldType == typeof(float)))
                        {
                            if (f.FieldType == typeof(double)) f.SetValue(inst, (double)v);
                            else f.SetValue(inst, (float)v);
                            return "ok";
                        }
                        return "err:hitpointScale 无控制点";
                    }
                    case "scale":
                    {
                        var s = (float)v;
                        var tp = FindFieldVal(n, "transformPoint");
                        if (tp is Node2D nd && GodotObject.IsInstanceValid(nd)) { nd.Scale = new Vector2(s, s); return "ok"; }
                        n.Scale = new Vector2(s, s); return "ok";
                    }
                    case "attack":
                        if (!IsPlantEntity(n)) return "err:仅植物有攻速";
                        ApplyPlantFireIntervalDirect(n, v); return "ok";
                    case "cost":
                        if (!IsPlantEntity(n)) return "err:仅植物有价格";
                        ApplyPlantCostDirect(n, v); return "ok";
                    case "cooldown":
                        if (!IsPlantEntity(n)) return "err:仅植物有冷却";
                        ApplyPlantCooldownDirect(n, v); return "ok";
                }
            }
            catch (Exception ex) { return "err:" + ex.Message; }
            return "err:未知字段 " + prop;
        }

        /// <summary>自制关卡每帧逻辑：卡槽改造（只留咖啡豆）+ 波次控制 + 波次完判胜。</summary>
        static void CustomLevelTick(Node root)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null)
                {
                    // 不在对局（回主菜单/加载中）→ 延迟后退出自制关卡模式并恢复 NoZombieSpawn
                    if (++_customExitTimer > 60)
                    {
                        ModSettings.CustomLevelActive = false;
                        if (_customNoSpawnTouched) { ModSettings.NoZombieSpawn = _customNoSpawnSaved; _customNoSpawnTouched = false; }
                        _coffeeGamble = false;
                    }
                    return;
                }
                _customExitTimer = 0;
                // 禁止原生出怪（自制关卡波次由 MOD 控制）
                if (!_customNoSpawnTouched) { ModSettings.NoZombieSpawn = true; _customNoSpawnTouched = true; }
                // 一次性卡槽改造
                if (!_customLevelInit)
                {
                    _customLevelInit = SetupCustomSeedBank(root);
                    if (_customLevelInit) Bootstrap.Log("自制关卡: 卡槽已改造（咖啡豆 x6）");
                }
                // 初始布局：进对局后生成文件里的 PREPLANT/PREZOMBIE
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
                // 属性覆盖：对场上植物按 id 应用（fireInterval/hp/cost）
                if (_importedOverrides != null && _importedOverrides.Count > 0 && ++_overrideApplyTimer % 5 == 0) ApplyImportedOverrides();
                // 波次：按 _customWaves（导入关卡用文件波次，否则默认 3 波）延迟刷怪；全部刷完判胜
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

        /// <summary>卡槽改造：清空所有卡，加入 6 张阳光豆（TowerDefenseInGameSeedBank.DeleteAllPacket + AddPacket）。</summary>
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
                // 找咖啡豆卡配置
                var cfg = GetCoffeeBeanConfig();
                if (cfg == null) { Bootstrap.Log("自制关卡: 咖啡豆配置为空"); return false; }
                // AddPacket(TowerDefensePacketConfig, bool)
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

        /// <summary>真正清空卡槽（TowerDefenseInGameSeedBank.DeleteAllPacket）。</summary>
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

        /// <summary>判断卡配置是否为咖啡豆（id/saveKey/name 含 Coffeebean/CoffeeBean）。</summary>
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

        /// <summary>在指定格子随机生成一个植物或僵尸（plantChance 为植物概率）。</summary>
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

        /// <summary>种一列出列：由 patcher 注入到 TowerDefenseInGamePacketShow.Plant(Vector2I,...) 开头。
        /// 只对玩家种植生效（罐子内容/僵尸生成走 TowerDefensePacketConfig.Plant，不经过这里，
        /// 所以不会整列复制罐子/僵尸）。内部从 packetShow.config 拿配置，对同列其他行调 config.Plant。
        /// 自制关卡模式下：种咖啡豆 → 原地随机生成植物/僵尸（占用格子让原生咖啡豆种不下 → 相当于替换）。</summary>
        public static void OnPlantPlaced(object packetShow, Vector2I gridPos)
        {
            try
            {
                if (!ModSettings.PlantColumn && !ModSettings.PlantTriple && !ModSettings.CustomLevelActive) return;
                if (_bulkPlanting) return;
                if (packetShow == null) return;
                var config = FindPropOrFieldVal(packetShow, "config");
                if (config == null) return;
                // 咖啡豆赌博模式：种下咖啡豆 → 原地随机生成植物/僵尸（导入关卡不触发）
                if (ModSettings.CustomLevelActive && _coffeeGamble && IsCoffeeBeanConfig(config))
                {
                    RandomSpawnAt(gridPos, 0.5);
                    return;   // 不执行种列/三倍
                }
                _bulkPlanting = true;
                try
                {
                    if (_plantColumnMethod == null)
                        _plantColumnMethod = FindMethodByPrefix(config.GetType(), "Plant", new Type[] { typeof(Vector2I), typeof(bool), typeof(bool) });
                    if (_plantColumnMethod == null) return;
                    int rows = GetMapRowCount();
                    // 种一列：地图行索引从 1 开始（GetMapGridPos 返回 gridPos + (1,1)）！所以遍历 1..rows，避免错位/少一个
                    if (ModSettings.PlantColumn)
                    {
                        for (int row = 1; row <= rows; row++)
                        {
                            if (row == gridPos.Y) continue;
                            try { _plantColumnMethod.Invoke(config, FillArgs(_plantColumnMethod, new object[] { new Vector2I(gridPos.X, row), true, true })); } catch { }
                        }
                    }
                    // 三倍种植：种到同一个格子（堆叠 3 个，不分开到相邻行）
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

        /// <summary>外置刷物：在指定格子生成指定卡牌（植物/僵尸，复用原生 TowerDefensePacketConfig.Plant 流程）。</summary>
        public static bool SpawnPacketAt(string id, int row, int col)
        {
            try
            {
                if (string.IsNullOrEmpty(id)) return false;
                var config = GetConfig(id);
                if (config == null) return false;
                var m = FindMethodByPrefix(config.GetType(), "Plant", new Type[] { typeof(Vector2I), typeof(bool), typeof(bool) });
                if (m == null) return false;
                m.Invoke(config, FillArgs(m, new object[] { new Vector2I(col, row), true, true }));
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("外置刷物: " + id + " 异常 " + ex.Message); return false; }
        }

        /// <summary>获取地图实际行数（GetMapGridNum().Y），失败默认 5。public：游戏内面板随机种植格用。</summary>
        public static int GetMapRowCount()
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

        /// <summary>
        /// 获取地图实际列数（GetMapGridNum().X），失败默认 9。
        ///
        /// ★★ 为什么必须有它：刷全场的代码原来把列硬编码成 1..8，
        ///   而实际关卡有 9 列 —— 最后一列永远刷不到；
        ///   换到列数不同的自制关卡时偏差更大。行数早就有 GetMapRowCount 了，列数一直缺。
        ///
        /// 上限放到 60 是因为自制关卡可能比官方宽得多；
        /// 超过这个值基本可以断定是反射拿到脏数据，此时退回默认值比乱刷安全。
        /// </summary>
        public static int GetMapColCount()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    var m = tdm.GetType().GetMethod("GetMapGridNum", Type.EmptyTypes);
                    if (m != null && m.Invoke(tdm, null) is Vector2I v && v.X > 0 && v.X <= 60)
                        return v.X;
                }
            }
            catch { }
            return 9;
        }

        /// <summary>刷物范围：单个格子 / 整行 / 整列 / 全屏。</summary>
        public enum SpawnScope { Cell = 0, Row = 1, Column = 2, Field = 3 }

        /// <summary>
        /// 在指定范围刷指定卡。row/col 从 1 开始（与 GetMapGridPos 的约定一致）；
        /// scope=Field 时忽略 row/col，用本关真实行列铺满。
        ///
        /// ★ 返回值是**成功生成的个数**：批量刷时部分格子被占/越界是常事，
        ///   不应当成失败，所以让调用方拿到计数自己决定怎么提示。
        /// ★ charm 必须一路传到 SpawnCharacter / SpawnPacketToScene ——
        ///   原来的全场填充就是漏了这一层，导致「开了反水全场填充却不魅惑」。
        /// </summary>
        public static int SpawnRegion(string id, bool isZombie, bool charm,
                                      int row, int col, SpawnScope scope)
        {
            int done = 0;
            try
            {
                if (string.IsNullOrEmpty(id)) return 0;
                int rows = GetMapRowCount();
                int cols = GetMapColCount();
                if (row < 1) row = 1;
                if (col < 1) col = 1;
                if (row > rows) row = rows;
                if (col > cols) col = cols;

                int x0, x1, y0, y1;
                switch (scope)
                {
                    case SpawnScope.Row:    x0 = 1;        x1 = cols;    y0 = row;     y1 = row;      break;
                    case SpawnScope.Column: x0 = col;      x1 = col;     y0 = 1;       y1 = rows;     break;
                    case SpawnScope.Field:  x0 = 1;        x1 = cols;    y0 = 1;       y1 = rows;     break;
                    default:                x0 = col;      x1 = col;     y0 = row;     y1 = row;      break;
                }

                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                    {
                        var grid = new Vector2I(x, y);
                        // ★★ 植物和僵尸都走 SpawnCharacter（内部是 TowerDefensePacketConfig.Plant）——
                        //    它才是「真的把角色种/放进场地」的那条路，而且对植物卡和僵尸卡都适用。
                        //
                        //    原来 isZombie=false 走的是 SpawnPacketToScene → TDM.SpawnPacket，
                        //    那是【生成一张掉落卡牌】，不是实体 —— 所以选植物「刷实体」看起来
                        //    永远没反应。用户反馈的「只有入槽/刷出能用、刷不出实体」就是这个。
                        //    SpawnPacketToScene 保留不删（可能还有别的调用方），只是这里不再用它。
                        bool ok = SpawnCharacter(id, grid, charm);
                        if (ok) done++;
                    }
                Bootstrap.Log("刷区域: " + id + " scope=" + scope + " 行" + row + " 列" + col
                              + " 地图" + cols + "x" + rows + " 魅力=" + charm
                              + " 僵尸=" + isZombie + " 成功=" + done);
            }
            catch (System.Exception ex) { Bootstrap.Log("刷区域异常: " + ex.Message); }
            return done;
        }

        /// <summary>迷雾透视：隐藏 fogNode / FogBatch 节点（战斗迷雾）。</summary>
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
                    // 迷雾渲染由 TowerDefenseFog.canVisible 控制（不是节点 Visible）！
                    if (child.GetType().Name == "TowerDefenseFog")
                    {
                        count++;
                        // 三重保险：SetCanVisible(false) + canVisible=false + sprite 透明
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

        /// <summary>反射设置节点 Visible（兼容 Node / Node2D；Godot 4 的 Node 也有 Visible）。</summary>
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

        /// <summary>蘑菇不睡觉：由 patcher 注入到 SleepComponent.CanSleep 开头，返回 true 时直接返回 false（禁止睡眠）。</summary>
        public static bool ShouldPreventSleep(object sleepComp)
        {
            return ModSettings.NoSleep;
        }

        /// <summary>迷雾透视：由 patcher 注入到 TowerDefenseFog.SetCanVisible 开头。
        /// FogESP 开且 visible=true 时：强制 this.canVisible=false + sprite 透明，并拦截（GameEntry 会重设迷雾可见）。</summary>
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
                        // 直接让 sprite 透明（lightOverlapEnabled=false 的雾不走 UpdateFogState，必须直接设）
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
                return true;   // 拦截，跳过原 SetCanVisible(true)
            }
            return false;
        }

        static int _craterTimer;

        static int _zombieFunTimer;
        /// <summary>趣味：僵尸变色（彩虹循环）+ 跳舞（左右摇摆）。用共享角色缓存（60 帧刷新），不再每帧/每 30 帧全树遍历。</summary>
        static void ApplyZombieFun(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                ulong frame = Engine.GetProcessFrames();
                for (int i = 0; i < _cacheZombies.Count; i++)
                {
                    var n2 = _cacheZombies[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    if (ModSettings.ZombieColor)
                        n2.Modulate = Color.FromHsv((float)((frame * 0.01) % 1.0), 0.9f, 1f);
                    if (ModSettings.ZombieDance)
                        n2.Rotation = Mathf.Sin((float)((frame % 720) * 0.01745f * 3f)) * 0.25f;
                }
            }
            catch { }
        }

    }
}
