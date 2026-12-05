using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ================= 飞贼 / 小丑 组合技（飞贼偷取、小丑秒炸、吸附鼠标） =================

        static bool _bjBungiLogged, _bjJackLogged, _bjGrabLogged, _bjBombLogged;
        static bool _bungiAutoGrab;   // 全图生成的飞贼自动抓取标志
        static System.Collections.Generic.List<Vector2I> _bungiGridQueue = new();   // 待分散的格子队列
        static int _bungiDiagTimer;   // 飞贼诊断日志节流
        static int _followTimer;
        static int _followDiagTimer;
        static System.Reflection.MethodInfo _setLogPos;   // TowerDefenseCharacter.SetLogicalGlobalPosition（防移动组件覆盖）
        static System.Reflection.MethodInfo _getSprite;   // TowerDefenseCharacter.get_sprite()（模型精灵跟随）
        static System.Reflection.FieldInfo _shadowField;  // TowerDefenseCharacter.shadowSprite（阴影精灵，独立节点）
        /// <summary>飞贼/小丑组合技主入口（每帧，用共享角色缓存，数量少开销小）。
        /// 飞贼秒偷/无视保护伞/偷后生成小丑、小丑秒炸（瞬移+立即炸）、全场僵尸吸附鼠标。</summary>
        static void ApplyBungiJackboxCheats(Node root)
        {
            try
            {
                bool fastGrab = ModSettings.BungiFastGrab;
                bool noUmbrella = ModSettings.BungiIgnoreUmbrella;
                bool fastBomb = ModSettings.JackboxFastBomb;
                bool followMouse = ModSettings.ZombiesFollowMouse;
                bool spawnJack = ModSettings.BungiSpawnJackbox;
                // 吸附（每帧拉——跨行需每帧压过移动组件；双设位置）
                bool doFollow = followMouse;
                if (!(fastGrab || noUmbrella || fastBomb || followMouse || spawnJack)) return;
                Vector2 mouse = default;
                if (followMouse && _cacheZombies.Count > 0)
                {
                    try
                    {
                        mouse = _cacheZombies[0].GetGlobalMousePosition();
                        // 限制在视口内（防僵尸被吸出屏幕掉下去/消失）
                        var vr = root.GetViewport().GetVisibleRect().Size;
                        if (vr.X > 0) mouse.X = Mathf.Clamp(mouse.X, 30f, vr.X - 30f);
                        if (vr.Y > 0) mouse.Y = Mathf.Clamp(mouse.Y, 30f, vr.Y - 30f);
                    }
                    catch { followMouse = false; }
                }
                for (int i = 0; i < _cacheZombies.Count; i++)
                {
                    var n2 = _cacheZombies[i];
                    if (n2 == null || !GodotObject.IsInstanceValid(n2)) continue;
                    var tName = n2.GetType().Name;
                    bool isBungi = tName.IndexOf("Bungi", StringComparison.Ordinal) >= 0;
                    bool isJackbox = tName.IndexOf("Jackbox", StringComparison.Ordinal) >= 0;
                    // 诊断：首次发现飞贼/小丑（确认类型识别 + 缓存收集）
                    if (isBungi && !_bjBungiLogged) { _bjBungiLogged = true; Bootstrap.Log("飞贼小丑: 发现飞贼类型=" + tName + " 总僵尸=" + _cacheZombies.Count); }
                    if (isJackbox && !_bjJackLogged) { _bjJackLogged = true; Bootstrap.Log("飞贼小丑: 发现小丑类型=" + tName + " 总僵尸=" + _cacheZombies.Count); }
                    // 全场僵尸吸附到鼠标（秒炸的小丑除外，它要瞬移到目标面前）
                    if (doFollow && !(isJackbox && fastBomb))
                    {
                        // 原生逻辑位置（防移动组件拉回）+ 直接设全局位置（含 y，强制跨行吸附）
                        if (_setLogPos == null)
                            _setLogPos = n2.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                        var newPos = n2.GlobalPosition.Lerp(mouse, 0.35f);
                        if (_setLogPos != null) _setLogPos.Invoke(n2, new object[] { newPos });
                        n2.GlobalPosition = newPos;
                        // 模型精灵同步跟随（GroundMoveComponent 单独控制 sprite；ShouldZombieNoMove 已暂停它）
                        if (_getSprite == null)
                            _getSprite = n2.GetType().GetMethod("get_sprite", Type.EmptyTypes);
                        if (_getSprite != null)
                        {
                            var sp = _getSprite.Invoke(n2, null);
                            if (sp is Godot.Node2D sp2 && GodotObject.IsInstanceValid(sp2)) sp2.GlobalPosition = newPos;
                        }
                        // 阴影精灵跟随（TowerDefenseCharacter.shadowSprite 独立节点，不设会留在原行）
                        if (_shadowField == null)
                            _shadowField = n2.GetType().GetField("shadowSprite", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (_shadowField != null)
                        {
                            var sh = _shadowField.GetValue(n2);
                            if (sh is Godot.Node2D sh2 && GodotObject.IsInstanceValid(sh2)) sh2.GlobalPosition = newPos;
                        }
                        if (++_followDiagTimer % 60 == 0)
                        {
                            var spy = "sprite=null";
                            if (_getSprite != null)
                            {
                                var sp = _getSprite.Invoke(n2, null);
                                if (sp is Godot.Node2D sp2 && GodotObject.IsInstanceValid(sp2)) spy = "spriteY=" + sp2.GlobalPosition.Y;
                                else spy = "sprite无效";
                            }
                            var shY = "shadow=null";
                            if (_shadowField != null)
                            {
                                var sh = _shadowField.GetValue(n2);
                                if (sh is Godot.Node2D sh2 && GodotObject.IsInstanceValid(sh2)) shY = "shadowY=" + sh2.GlobalPosition.Y;
                            }
                            Bootstrap.Log("吸附: 僵尸=" + _cacheZombies.Count + " mouse=" + mouse + " 本体y=" + n2.GlobalPosition.Y + " " + spy + " " + shY);
                        }
                    }
                    if (isBungi && (fastGrab || noUmbrella || spawnJack))
                    {
                        if (noUmbrella) SetPropOrField(n2, "canBlock", false);
                        if (fastGrab || spawnJack) TryBungiGrab(n2, spawnJack);
                    }
                    if (isJackbox && fastBomb) TryJackboxBomb(n2);
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("飞贼小丑异常: " + ex.Message); }
        }

        /// <summary>全图生成的飞贼自动抓取：分散到不同格子 + 设 waitGrab=true + waitTimer 拉满（立即 ToGrab 抓植物）。
        /// 没有待抓飞贼后自动关闭标志。</summary>
        static void ApplyBungiAutoGrab(Node root)
        {
            try
            {
                if (!_bungiAutoGrab) return;
                bool any = false;
                for (int i = 0; i < _cacheZombies.Count; i++)
                {
                    var z = _cacheZombies[i];
                    if (z == null || !GodotObject.IsInstanceValid(z)) continue;
                    if (z.GetType().Name.IndexOf("Bungi", StringComparison.Ordinal) < 0) continue;
                    var hasPlant = FindFieldVal(z, "hasPlant");
                    if (hasPlant is bool hp && hp) continue;
                    // 分散到不同格子（僵尸默认从右侧入口生成会聚一起）
                    if (_bungiGridQueue.Count > 0)
                    {
                        var g = _bungiGridQueue[0];
                        _bungiGridQueue.RemoveAt(0);
                        SpreadBungiToGrid(z, g);
                    }
                    // 秒偷开关控制：开=立即抓（waitTimer 拉满跳 3 秒等待）；关=不干预（原生 Drop 完成后等 3 秒自然抓取）
                    if (ModSettings.BungiFastGrab)
                    {
                        SetPropOrField(z, "waitGrab", true);
                        SetPropOrField(z, "waitTimer", 3.0);
                    }
                    any = true;
                }
                if (!any && _bungiGridQueue.Count == 0) _bungiAutoGrab = false;
                // 诊断：每 120 帧打印所有在场飞贼状态（确认分散/下落/抓取/升空）
                if (_bungiAutoGrab && ++_bungiDiagTimer % 120 == 0)
                {
                    for (int i = 0; i < _cacheZombies.Count; i++)
                    {
                        var z = _cacheZombies[i];
                        if (z == null || !GodotObject.IsInstanceValid(z)) continue;
                        if (z.GetType().Name.IndexOf("Bungi", StringComparison.Ordinal) < 0) continue;
                        try
                        {
                            Bootstrap.Log("飞贼诊断: " + z.Name + " grid=" + FindPropOrFieldVal(z, "gridPos") +
                                " pos=" + z.GlobalPosition + " z=" + FindPropOrFieldVal(z, "z") +
                                " ground=" + FindPropOrFieldVal(z, "isGround") + " wait=" + FindPropOrFieldVal(z, "waitGrab") +
                                " has=" + FindPropOrFieldVal(z, "hasPlant"));
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        /// <summary>把飞贼定位到指定格子：设 gridPos（→cell，决定抓取目标 + 下落高度），x/y 用格子坐标。
        /// 注意：飞贼高度由 z 属性管理（Drop 状态会 set_z(600) 从天而降），不要改 y。</summary>
        static void SpreadBungiToGrid(Node2D z, Vector2I grid)
        {
            try
            {
                // 设 gridPos → set_gridPos 更新 cell + 渲染层（抓取目标按此格）
                SetPropOrField(z, "gridPos", grid);
                if (_getMapCellPlantPos == null && _tdmType != null)
                    _getMapCellPlantPos = _tdmType.GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                if (_getMapCellPlantPos == null) return;
                var pos = (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { grid });
                var sm = z.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                if (sm != null) sm.Invoke(z, new object[] { pos });
                z.GlobalPosition = pos;
            }
            catch { }
        }

        static string _jackboxId;
        static bool _jackboxIdLogged;
        /// <summary>找小丑僵尸（Jackbox）卡 id，用于"飞贼偷取后生成小丑"。</summary>
        static string FindJackboxId()
        {
            if (_jackboxId != null) return _jackboxId;
            _jackboxId = "";
            try
            {
                var ids = GetPacketIds(false);
                foreach (var id in ids)
                {
                    if (id != null && id.IndexOf("Jackbox", StringComparison.OrdinalIgnoreCase) >= 0) { _jackboxId = id; return id; }
                }
            }
            catch { }
            if (_jackboxId.Length == 0 && !_jackboxIdLogged)
            {
                _jackboxIdLogged = true;
                Bootstrap.Log("小丑: 未找到 Jackbox 卡 id");
            }
            return _jackboxId;
        }

        /// <summary>飞贼偷取：让一个飞贼立即偷走最近植物并飞走（AttachCapturedPayload + hasPlant + ToRise）。
        /// spawnJack=true 时偷完在飞贼位置生成一个快炸小丑。</summary>
        static void TryBungiGrab(Node2D bungi, bool spawnJack)
        {
            try
            {
                var hasPlant = FindFieldVal(bungi, "hasPlant");
                if (hasPlant is bool hp && hp) return;
                Node2D target = null;
                double best = double.MaxValue;
                for (int i = 0; i < _cachePlants.Count; i++)
                {
                    var p = _cachePlants[i];
                    if (p == null || !GodotObject.IsInstanceValid(p)) continue;
                    var tn = p.GetType().Name;
                    if (tn.IndexOf("Mower", StringComparison.OrdinalIgnoreCase) >= 0 || tn.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0) continue;   // 排除小推车/车辆
                    double d = (p.GlobalPosition - bungi.GlobalPosition).LengthSquared();
                    if (d < best) { best = d; target = p; }
                }
                if (target == null) return;
                if (!_bjGrabLogged)
                {
                    _bjGrabLogged = true;
                    Bootstrap.Log("飞贼秒偷: 触发 " + bungi.GetType().Name + " 偷 " + target.GetType().Name + " 植物数=" + _cachePlants.Count);
                }
                // 不再瞬移到最近植物上方（多个飞贼瞬移同一目标会聚到一起）——飞贼抓取目标是自身 gridPos 格的植物，
                // 全图生成时 ApplyBungiAutoGrab 已把各飞贼分散到不同格子，各自抓自己格的植物即可。
                // 触发原生抓取：waitGrab=true + waitTimer 拉满 → Drop 完成后 IdleProcessing 立即 ToGrab → 抓取 → 飞走
                SetPropOrField(bungi, "waitGrab", true);
                SetPropOrField(bungi, "waitTimer", 3.0);
                if (spawnJack) SpawnFastJackboxAt(bungi);
            }
            catch { }
        }

        /// <summary>飞贼偷取后：在飞贼位置生成一个小丑（会立即被秒炸逻辑瞬移+爆炸）。</summary>
        static void SpawnFastJackboxAt(Node2D bungi)
        {
            try
            {
                string id = FindJackboxId();
                if (id.Length == 0) return;
                var grid = FindPropOrFieldVal(bungi, "gridPos");
                if (grid is Vector2I gp && gp.X >= 1)
                {
                    SpawnCharacter(id, gp);
                    Bootstrap.Log("飞贼小丑: 偷后在 " + gp + " 生成 " + id);
                }
            }
            catch { }
        }

        /// <summary>小丑秒炸：瞬移到目标面前立即爆炸。
        /// 敌方小丑（camp=Zombie）→ 瞬移到最近植物面前炸；被魅惑（我方）→ 瞬移到最近僵尸处炸。
        /// 爆炸 = CreateEffect（游戏原版爆炸伤害+特效）+ 销毁。</summary>
        static void TryJackboxBomb(Node2D jack)
        {
            try
            {
                var over = FindFieldVal(jack, "over");
                if (over is bool ov && ov) return;
                string camp = ESP.GetCamp(jack);
                bool friendly = camp != "Zombie";   // 被魅惑后 _camp 不再是 Zombie → 去炸僵尸
                var targets = friendly ? _cacheZombies : _cachePlants;
                Vector2 jp = jack.GlobalPosition;
                Node2D target = null;
                double best = double.MaxValue;
                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t == null || !GodotObject.IsInstanceValid(t) || t == (Node2D)jack) continue;
                    double d = (t.GlobalPosition - jp).LengthSquared();
                    if (d < best) { best = d; target = t; }
                }
                if (!_bjBombLogged)
                {
                    _bjBombLogged = true;
                    var ceM = jack.GetType().GetMethod("CreateEffect", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    Bootstrap.Log("小丑秒炸: 触发 " + jack.GetType().Name + " camp=" + (camp ?? "null") + " 目标=" + (target != null ? target.GetType().Name : "无") + " CreateEffect=" + (ceM != null) + " 植物数=" + _cachePlants.Count + " 僵尸数=" + _cacheZombies.Count);
                }
                if (target != null)
                {
                    // 瞬移到目标面前（贴脸，爆炸范围必中）
                    jack.GlobalPosition = target.GlobalPosition + new Vector2(-20f, 0f);
                }
                try
                {
                    var ce = jack.GetType().GetMethod("CreateEffect", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (ce != null) ce.Invoke(jack, null);
                }
                catch { }
                try { jack.QueueFree(); } catch { }
            }
            catch { }
        }

        /// <summary>飞贼偷取全场（一次性按钮）：让所有在场飞贼各偷走一个最近植物并飞走。</summary>
        public static void BungiGrabAllField()
        {
            int n = 0;
            try
            {
                for (int i = 0; i < _cacheZombies.Count; i++)
                {
                    var z = _cacheZombies[i];
                    if (z == null || !GodotObject.IsInstanceValid(z)) continue;
                    if (z.GetType().Name.IndexOf("Bungi", StringComparison.Ordinal) >= 0)
                    {
                        TryBungiGrab(z, ModSettings.BungiSpawnJackbox);
                        n++;
                    }
                }
                Bootstrap.Log("飞贼偷取全场: 触发 " + n + " 个飞贼");
            }
            catch (System.Exception ex) { Bootstrap.Log("飞贼偷全场异常: " + ex.Message); }
        }

        /// <summary>全图生成飞贼（一次性按钮）：全图刷 Bungi 飞贼（出现后自动抓植物飞走）。返回生成数。</summary>
        public static int SpawnBungiAllField()
        {
            int done = 0;
            try
            {
                var ids = GetPacketIds(false);
                string bungiId = null;
                for (int i = 0; i < ids.Count; i++)
                    if (ids[i] != null && ids[i].IndexOf("Bungi", StringComparison.OrdinalIgnoreCase) >= 0) { bungiId = ids[i]; break; }
                if (bungiId == null) { Bootstrap.Log("全图生成飞贼: 未找到飞贼 id"); return 0; }
                // 全图刷飞贼：行列数按当前地图动态获取（超大地图列/行更多，硬编码 8x5 会漏刷/错位）
                int cols = 8, rows = 5;
                try
                {
                    var tdm = GetTdmInstance();
                    if (tdm != null)
                    {
                        var m = tdm.GetType().GetMethod("GetMapGridNum", Type.EmptyTypes);
                        if (m != null && m.Invoke(tdm, null) is Vector2I gv && gv.X > 0 && gv.X <= 40 && gv.Y > 0 && gv.Y <= 40)
                        { cols = gv.X; rows = gv.Y; }
                    }
                }
                catch { }
                for (int x = 1; x <= cols; x++)
                    for (int y = 1; y <= rows; y++)
                    {
                        var grid = new Vector2I(x, y);
                        if (SpawnCharacter(bungiId, grid)) done++;
                    }
                if (done > 0)
                {
                    _bungiGridQueue.Clear();
                    for (int gx = 1; gx <= cols; gx++)
                        for (int gy = 1; gy <= rows; gy++)
                            _bungiGridQueue.Add(new Vector2I(gx, gy));
                    _bungiAutoGrab = true;   // 标记：让生成的飞贼自动抓取 + 分散
                }
                Bootstrap.Log("全图生成飞贼: " + bungiId + " x" + done + " (地图 " + cols + "x" + rows + ")");
            }
            catch (System.Exception ex) { Bootstrap.Log("全图生成飞贼异常: " + ex.Message); }
            return done;
        }

        /// <summary>清除弹坑：删除 "Crater" 组节点（TowerDefenseCrater 注册在该组）。</summary>
        static void ClearCraters(Node root)
        {
            try
            {
                var tree = root.GetTree();
                if (tree == null) return;
                foreach (var n in tree.GetNodesInGroup("Crater"))
                {
                    try { if (GodotObject.IsInstanceValid(n)) n.QueueFree(); } catch { }
                }
            }
            catch { }
        }

        /// <summary>卡片无冷却：遍历场景树（含 internal），把 TowerDefenseInGamePacketShow 的冷却清除。</summary>
        static void ApplyNoCooldown(Node root)
        {
            int count = 0;
            var tree = root.GetTree();
            Node start = tree != null && tree.Root != null ? tree.Root : root;
            WalkSetCooldown(start, ref count);
            if (++_ncLogTimer >= 120)
            {
                _ncLogTimer = 0;
                Bootstrap.Log("无冷却扫描: 卡牌节点=" + count);
            }
        }

        static void WalkSetCooldown(Node node, ref int count)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (TrySetCooldown(child)) count++;
                WalkSetCooldown(child, ref count);
            }
        }

        /// <summary>杀光当前所有僵尸（跳杀）：遍历 internal 节点找僵尸并移除。</summary>
        public static void KillAllZombies(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                // 刷出的僵尸在 tree.Root 的 internal 节点（characterRegistry）下，必须从场景树根遍历！
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                KillWalk(start);
                Bootstrap.Log("杀光僵尸: 已执行");
            }
            catch { }
        }

        static void KillWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Zombie")
                        n2.QueueFree();
                }
                KillWalk(child);
            }
        }

        /// <summary>一键植物死亡：销毁场上所有植物（camp==Plant 全树遍历）。</summary>
        public static int KillAllPlants()
        {
            int n = 0;
            try
            {
                var root = GetTreeRoot();
                if (root == null || !GodotObject.IsInstanceValid(root)) return 0;
                KillPlantWalk(root, ref n);
                Bootstrap.Log("一键植物死亡: " + n + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("一键植物死亡异常: " + ex.Message); }
            return n;
        }

        static void KillPlantWalk(Node node, ref int n)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    try
                    {
                        var camp = ESP.GetCamp(n2);
                        if (camp == "Plant") { n2.QueueFree(); n++; }
                    }
                    catch { }
                }
                KillPlantWalk(child, ref n);
            }
        }

        static Node GetTreeRoot()
        {
            try
            {
                var tree = Engine.GetMainLoop();
                if (tree is SceneTree st && st.Root != null) return st.Root;
            }
            catch { }
            return null;
        }

    }
}
