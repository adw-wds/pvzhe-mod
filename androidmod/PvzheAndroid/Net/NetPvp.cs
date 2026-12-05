using System;
using System.Collections.Generic;
using Godot;

namespace PvzheMod
{
    
    
    
    
    
    
    
    
    
    
    public static class NetPvp
    {
        

        
        public const double TargetZombieHp = 6666.0;

        
        public const string TargetZombieKey = "ZombieTarget";

        

        
        
        public const string BanListPath = @"mod\pvp_ban.txt";

        
        
        
        
        
        
        static readonly string[] DefaultBannedPlants = {
            
            "PlantDoomShroom", "PlantDoomShroomF", "PlantDoomShroomGar", "PlantDoomTanglekelp",
            "PlantHypnoDoomShroom", "PlantTabooDoomShroom",
            
            "PlantCherryBomb", "PlantCherryBean", "PlantCherryMine", "PlantCherryPea",
            "PlantDisguiserCherry", "PlantEMPCherry", "PlantJalaCherryBomb",
            
            "PlantJalapeno", "PlantJalapenopepe", "PlantGarlicJalapeno", "PlantJalaVase",
            
            "PlantSquash", "PlantSquashCandy", "PlantSquashKing", "PlantSquashVase",
            "PlantBungiSquash", "PlantGloomSquash", "PlantIceSquash", "PlantPotatoSquash",
            "PlantWallnutSquash", "PlantWallnutSquashBowling",
            
            "PlantPotatoMine", "PlantSunMine", "PlantIceSunMine", "PlantGraveMine", "PlantMagnetMine",
            
            "PlantIceShroom", "PlantIceBomb", "PlantDiceBomb", "PlantJewelBomb",
            "PlantSunBomb", "PlantMagnetBomb", "PlantGarlicBomb", "PlantGravebomber",
        };

        
        static readonly string[] DefaultBannedZombies = {
            "ZombieBalloonBomb", "ZombieDiggerPotatoMine", "ZombieNormalDoomShroom",
            "ZombieNormalDoomShroomBlackHelmet", "ZombieNormalJalapeno", "ZombieNormalSquash",
            "ZombieSnorkleDoomTanglekelp", "ZombieZamboniIceShroom",
        };

        static List<string> _banPlants;
        static List<string> _banZombies;
        static bool _banLoaded;

        
        static void EnsureBanList()
        {
            if (_banLoaded) return;
            _banLoaded = true;
            _banPlants = new List<string>();
            _banZombies = new List<string>();
            bool fromFile = false;
            try
            {
                if (Godot.FileAccess.FileExists(BanListPath))
                {
                    using (var fa = Godot.FileAccess.Open(BanListPath, Godot.FileAccess.ModeFlags.Read))
                    {
                        if (fa != null)
                        {
                            string text = fa.GetAsText();
                            var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                            bool zombie = false;
                            for (int i = 0; i < lines.Length; i++)
                            {
                                string L = lines[i].Trim();
                                if (L.Length == 0 || L[0] == '#') continue;
                                if (L == "[zombie]") { zombie = true; continue; }
                                if (L == "[plant]") { zombie = false; continue; }
                                if (zombie) _banZombies.Add(L); else _banPlants.Add(L);
                            }
                            fromFile = _banPlants.Count > 0 || _banZombies.Count > 0;
                        }
                    }
                }
            }
            catch { fromFile = false; }

            if (!fromFile)
            {
                for (int i = 0; i < DefaultBannedPlants.Length; i++) _banPlants.Add(DefaultBannedPlants[i]);
                for (int i = 0; i < DefaultBannedZombies.Length; i++) _banZombies.Add(DefaultBannedZombies[i]);
            }
            Bootstrap.Log("对战禁卡表已加载（" + (fromFile ? "来自文件" : "内置默认") +
                          "）：植物 " + _banPlants.Count + " 张、僵尸 " + _banZombies.Count + " 张");
        }

        
        
        
        public static readonly string[] DefaultTrayIds = new string[]
        {
            "ZombieNormal", "ZombiePolevaulter", "ZombieFootball", "ZombieGargantuar",
            "ZombieImp", "ZombieBalloon", "ZombieBackup", "ZombieAxe",
            "ZombieAlien", "ZombieSkeletuar",
        };

        
        
        public static List<string> ZombieTrayIds()
        {
            var outIds = new List<string>();
            for (int i = 0; i < DefaultTrayIds.Length; i++)
            {
                string id = DefaultTrayIds[i];
                if (string.IsNullOrEmpty(id)) continue;
                if (IsBannedCard(id, true)) continue;
                outIds.Add(id);
            }
            return outIds;
        }

        
        public static void ReloadBanList() { _banLoaded = false; EnsureBanList(); }

        
        
        
        
        
        
        public static bool IsBannedCard(string packetId, bool zombie)
        {
            if (string.IsNullOrEmpty(packetId)) return false;
            EnsureBanList();
            var list = zombie ? _banZombies : _banPlants;
            string n = StripPrefix(packetId);
            for (int i = 0; i < list.Count; i++)
            {
                string b = list[i];
                if (string.Equals(b, packetId, StringComparison.Ordinal)) return true;
                if (n.Length > 0 && string.Equals(StripPrefix(b), n, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        
        public static string StripPrefix(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.Length > 5 && s.StartsWith("Plant", StringComparison.Ordinal)) return s.Substring(5);
            if (s.Length > 6 && s.StartsWith("Zombie", StringComparison.Ordinal)) return s.Substring(6);
            return s;
        }

        
        public static string BanListText()
        {
            EnsureBanList();
            string s = "plant=" + _banPlants.Count + "|zombie=" + _banZombies.Count + "\n[plant]\n";
            for (int i = 0; i < _banPlants.Count; i++) s += _banPlants[i] + "\n";
            s += "[zombie]\n";
            for (int i = 0; i < _banZombies.Count; i++) s += _banZombies[i] + "\n";
            return s;
        }


        
        public const string SunTombKey = "GraveStoneTargetSun";

        
        
        public static int TargetColumn { get { return MapCols(); } }
        
        public const int TargetRow = 3;

        
        
        public const int ZombieColumns = 3;

        static int _mapColsCache, _mapColsAt;
        
        public static int MapCols()
        {
            try
            {
                int now = System.Environment.TickCount;
                if (_mapColsCache > 0 && unchecked(now - _mapColsAt) < 3000) return _mapColsCache;
                int n = GameCheats.NetMapGridNumX();
                if (n > 0) { _mapColsCache = n; _mapColsAt = now; return n; }
            }
            catch { }
            return _mapColsCache > 0 ? _mapColsCache : 9;
        }

        
        
        public static int PlantMaxColumn
        {
            get { int n = MapCols(); return n > ZombieColumns + 1 ? n - ZombieColumns : 6; }
        }

        
        public static int ZombieMinColumn { get { return PlantMaxColumn + 1; } }

        
        public const int SunPerTomb = 25;
        
        public const int SunIntervalFrames = 360;
        
        public const int ZombieStartSun = 150;

        

        
        
        
        
        
        public static int ZombieSun
        {
            get { EnsureSunInit(); return _zombieSun; }
            private set { _zombieSun = value; _sunInit = true; }
        }
        static int _zombieSun;
        static bool _sunInit;

        
        static void EnsureSunInit()
        {
            if (_sunInit) return;
            if (!Active) return;
            _sunInit = true;
            _zombieSun = ZombieStartSun;
        }
        
        static bool _started, _resolved;
        static int _sunTimer;
        static bool _hadTarget;
        
        static bool _targetSpawned;
        
        static int _targetDiagTimer;
        static bool _targetDiagLogged;
        
        static bool _spawnsZeroed;
        static int _logCount;
        
        static uint _lastBattleId;

        
        public static bool Active { get { return NetSession.InRoom && NetSession.IsBattleMode; } }

        
        public static bool IAmZombie { get { return NetSession.MyFaction == NetFaction.Zombie; } }

        

        
        public static void Reset()
        {
            ZombieSun = ZombieStartSun;
            _started = false;
            _resolved = false;
            _sunTimer = 0;
            _hadTarget = false;
            _targetSpawned = false;
            _targetNode = null;
            _targetRetry = 0;
            _targetRetryTimer = 0;
            _targetDiagTimer = 0;
            _targetDiagLogged = false;
            _scanDiagLogged = 0;
            _spawnsZeroed = false;
            _logCount = 0;
        }

        

        
        public static string LastMsg { get; private set; } = "";
        
        public static string HeldCard { get; private set; } = "";

        
        
        public static int ZombieCardCost(string id)
        {
            int c = GameCheats.PacketCost(id);
            return c < 0 ? 0 : c;
        }

        
        
        
        
        
        
        public static bool TryBuyZombie(string id)
        {
            if (!Active) { LastMsg = "不在对战房间"; return false; }
            if (!IAmZombie) { LastMsg = "只有僵尸方能买僵尸卡"; return false; }
            if (string.IsNullOrEmpty(id)) { LastMsg = "卡 id 为空"; return false; }
            
            if (!GameCheats.IsZombieCardId(id)) { LastMsg = "僵尸方只能选僵尸卡"; return false; }
            if (IsBannedCard(id, true)) { LastMsg = "该卡在对战中被禁用"; return false; }
            int cost = ZombieCardCost(id);
            if (ZombieSun < cost) { LastMsg = "阳光不足：需要 " + cost + "，现有 " + ZombieSun; return false; }
            HeldCard = id;
            LastMsg = "已选中 " + GameCheats.PacketBrief(id) + "，点落点格放置（放置时扣 " + cost + "）";
            return true;
        }

        
        public static void ClearHeldCard()
        {
            HeldCard = "";
            LastMsg = "已取消选中";
        }

        
        
        
        public static bool TryPlaceZombie(string id, int gx, int gy)
        {
            if (!Active) { LastMsg = "不在对战房间"; return false; }
            if (!IAmZombie) { LastMsg = "只有僵尸方能放僵尸"; return false; }
            if (string.IsNullOrEmpty(id)) { LastMsg = "卡 id 为空"; return false; }
            
            if (!GameCheats.IsZombieCardId(id)) { LastMsg = "僵尸方只能放僵尸卡"; return false; }
            if (IsBannedCard(id, true)) { LastMsg = "该卡在对战中被禁用"; return false; }
            if (gx < ZombieMinColumn) { LastMsg = "僵尸只能放在右半场（第 " + ZombieMinColumn + " 列及以右）"; return false; }
            if (gy < 1 || gy > 8) { LastMsg = "行号非法：" + gy; return false; }
            if (IsCellOccupied(gx, gy)) { LastMsg = "该格已有僵尸"; return false; }
            int cost = ZombieCardCost(id);
            if (ZombieSun < cost) { LastMsg = "阳光不足：需要 " + cost + "，现有 " + ZombieSun; return false; }

            var pos = new Vector2I(gx, gy);
            if (!GameCheats.NetSpawnEntity(id, pos, false)) { LastMsg = "放置失败（" + id + "）"; return false; }
            ZombieSun -= cost;
            LastMsg = "已放置 " + GameCheats.PacketBrief(id) + " 于 (" + gx + "," + gy + ")，剩余阳光 " + ZombieSun;
            Log("僵尸方放置 " + id + " @(" + gx + "," + gy + ") 花费 " + cost + " 剩余 " + ZombieSun);
            return true;
        }

        
        public static void AddZombieSun(int v) { if (v != 0) ZombieSun = System.Math.Max(0, ZombieSun + v); }

        
        static bool IsCellOccupied(int gx, int gy)
        {
            try
            {
                var tree = Engine.GetMainLoop() as SceneTree;
                var root = tree != null ? tree.Root : null;
                if (root == null) return false;
                var zombies = new System.Collections.Generic.List<object>();
                var tombs = new System.Collections.Generic.List<object>();
                Collect(root, zombies, tombs);
                for (int i = 0; i < zombies.Count; i++)
                {
                    var n = zombies[i] as Node2D;
                    if (n == null) continue;
                    var p = GameCheats.NetGetNodeGridPos(n);
                    if (p.X == gx && p.Y == gy) return true;
                }
            }
            catch { }
            return false;
        }

        

        
        static string CharKey(object node)
        {
            try
            {
                if (node == null) return null;
                object cfg = GameCheats.PvpReadField(node, "config");
                if (cfg == null) cfg = GameCheats.PvpReadField(node, "characterConfig");
                if (cfg != null)
                {
                    string v = GameCheats.PvpReadField(cfg, "saveKey") as string;
                    if (!string.IsNullOrEmpty(v)) return v;
                    v = GameCheats.PvpReadField(cfg, "name") as string;
                    if (!string.IsNullOrEmpty(v)) return v;
                }
                
                string s = GameCheats.PvpReadField(node, "saveKey") as string;
                if (!string.IsNullOrEmpty(s)) return s;
                var n = node as Node;
                return n != null ? n.GetType().Name : null;
            }
            catch { return null; }
        }

        
        
        
        
        
        
        
        public static bool IsTargetZombie(object node)
        {
            try
            {
                if (node == null) return false;
                if (_targetNode != null && GodotObject.IsInstanceValid(_targetNode))
                {
                    var n = node as Node;
                    if (n != null && ReferenceEquals(n, _targetNode)) return true;
                    if (n != null && _targetNode.IsAncestorOf(n)) return true;
                }
                return IsTargetByKey(node);
            }
            catch { return false; }
        }

        
        static bool IsTargetByKey(object node)
        {
            try
            {
                string k = CharKey(node);
                if (!string.IsNullOrEmpty(k) && k.IndexOf(TargetZombieKey, StringComparison.Ordinal) >= 0) return true;
                string tn = node.GetType().Name;
                return tn.IndexOf(TargetZombieKey, StringComparison.Ordinal) >= 0;
            }
            catch { return false; }
        }

        
        public static bool IsSunTomb(object node)
        {
            try
            {
                string k = CharKey(node);
                return !string.IsNullOrEmpty(k) && k.IndexOf(SunTombKey, StringComparison.Ordinal) >= 0;
            }
            catch { return false; }
        }

        

        
        
        
        
        public static bool ShouldBlockCharm(object node)
        {
            try
            {
                if (!Active) return false;
                if (!IsTargetZombie(node)) return false;
                if (_charmLogged < 2) { _charmLogged++; Log("标靶僵尸免疫魅惑（命中）"); }
                return true;
            }
            catch { return false; }
        }
        static int _charmLogged;

        
        
        
        public static bool ShouldImmuneHardControl(object node)
        {
            try
            {
                if (!Active) return false;
                return IsTargetZombie(node);
            }
            catch { return false; }
        }

        

        
        public static void Tick(Node root)
        {
            if (!Active || root == null) return;
            try
            {
                
                if (NetSession.BattleId != _lastBattleId)
                {
                    _lastBattleId = NetSession.BattleId;
                    Reset();
                }

                if (!_started)
                {
                    _started = true;
                    ZombieSun = ZombieStartSun;
                    Log("对战开始：僵尸方开局阳光 " + ZombieStartSun + "，标靶僵尸血量 " + (int)TargetZombieHp);
                }

                
                
                
                
                
                
                
                
                
                
                
                
                
                
                {
                    bool alive = _targetNode != null && GodotObject.IsInstanceValid(_targetNode) && _targetNode.IsInsideTree();
                    if (!alive && GameCheats.NetIsInBattleLevel())
                    {
                        if (TargetPlacedByLevel)
                        {
                            if (!_targetDiagLogged) { _targetDiagLogged = true; Log("标靶由关卡 PreSpawn 摆放，跳过手动生成"); }
                        }
                        else if (_targetRetry < 20 && ++_targetRetryTimer >= 30)
                        {
                            _targetRetryTimer = 0;
                            _targetRetry++;
                            Log("标靶不在场上，尝试生成第 " + _targetRetry + " 次");
                            SpawnTargetZombie();
                        }
                    }
                }
                
                
                
                
                if (!_targetDiagLogged && _targetRetry >= 20)
                {
                    _targetDiagLogged = true;
                    Log("标靶僵尸未生成：在战斗关=" + GameCheats.NetIsInBattleLevel() +
                        " Active=" + Active + " 阵营=" + NetSession.MyFaction);
                    Bootstrap.FlushLog();
                }

                
                
                
                
                
                
                
                
                
                if (!_spawnsZeroed && GameCheats.NetIsInBattleLevel())
                {
                    if (GameCheats.NetZeroLocalSpawns())
                    {
                        _spawnsZeroed = true;
                        Log("已禁止系统自动出僵尸（对战中僵尸只由玩家放置）");
                    }
                }

                
                if (++_sunTimer % 30 != 0) return;

                
                
                
                
                Node scanRoot = root;
                try { var tr = GameCheats.NetTreeRoot(); if (tr != null) scanRoot = tr; } catch { }
                var zombies = new List<object>();
                var tombs = new List<object>();
                Collect(scanRoot, zombies, tombs);

                
                
                if (_targetNode == null && _scanDiagLogged < 2)
                {
                    _scanDiagLogged++;
                    string d = "";
                    for (int i = 0; i < zombies.Count && i < 4; i++)
                    {
                        try { d += "[" + zombies[i].GetType().Name + " key=" + CharKey(zombies[i]) + "]"; }
                        catch { }
                    }
                    Bootstrap.Log("对战扫描: 僵尸数=" + zombies.Count + " 未认到标靶 " + d);
                    Bootstrap.FlushLog();
                }

                
                
                
                
                for (int i = 0; i < zombies.Count; i++)
                {
                    var z = zombies[i];
                    if (!IsTargetByKey(z)) continue;
                    if (_targetNode == null || !GodotObject.IsInstanceValid(_targetNode)) _targetNode = z as Node2D;
                }

                
                if (IAmZombie && ++_sunTimer % SunIntervalFrames == 0)
                {
                    int gain = tombs.Count * SunPerTomb;
                    if (gain > 0) ZombieSun += gain;
                }

                
                
                
                bool hasTarget = false;
                for (int i = 0; i < zombies.Count; i++) if (IsTargetZombie(zombies[i])) { hasTarget = true; break; }
                if (_hadTarget && !hasTarget && !_resolved)
                {
                    _resolved = true;
                    Log("标靶僵尸被击毁（按当前设定不结算）");
                }
                else if (hasTarget && !_hadTarget)
                {
                    _hadTarget = true;
                }
            }
            catch (Exception ex) { LogErr(ex); }
        }

        
        static void Collect(Node n, List<object> zombies, List<object> tombs)
        {
            if (n == null) return;
            try
            {
                var children = n.GetChildren(true);
                for (int i = 0; i < children.Count; i++)
                {
                    var c = children[i];
                    if (c == null) continue;
                    
                    string tn = c.GetType().Name;
                    if (tn.IndexOf("Zombie", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        zombies.Add(c);
                        if (IsSunTomb(c)) tombs.Add(c);
                    }
                    else if (IsSunTomb(c))
                    {
                        tombs.Add(c);
                    }
                    var cc = c.GetChildren(true);
                    if (cc != null && cc.Count > 0) Collect(c, zombies, tombs);
                }
            }
            catch { }
        }

        
        
        
        
        
        
        
        
        static void SpawnTargetZombie()
        {
            try
            {
                int row = ResolveTargetRow();

                
                
                
                
                
                
                
                var t = GameCheats.NetFindType("TowerDefenseLevelPreSpawnConfig");
                if (t == null) { Log("标靶：找不到 TowerDefenseLevelPreSpawnConfig"); return; }

                object cfg = Activator.CreateInstance(t);
                var dict = new Godot.Collections.Dictionary();
                dict["Name"] = TargetZombieKey;
                dict["GridPos"] = new Godot.Collections.Array { TargetColumn, row };
                dict["CharacterOverride"] = new Godot.Collections.Dictionary();
                var init = t.GetMethod("Init", new Type[] { typeof(Godot.Collections.Dictionary) });
                if (init == null) { Log("标靶：TowerDefenseLevelPreSpawnConfig.Init 签名不符"); return; }
                init.Invoke(cfg, new object[] { dict });

                var sc = t.GetMethod("SpawnCharacter", new Type[] { typeof(Vector2I), typeof(bool) });
                if (sc == null) { Log("标靶：找不到 SpawnCharacter"); return; }
                object ch = sc.Invoke(cfg, new object[] { new Vector2I(TargetColumn, row), false });

                
                
                
                
                if (ch is Node2D nd && GodotObject.IsInstanceValid(nd) && !nd.IsInsideTree())
                {
                    var cn = GameCheats.NetCharacterNode();
                    if (cn != null)
                    {
                        cn.AddChild(nd);
                        Log("标靶补插入 → " + cn.GetType().Name + " 节点类型=" + nd.GetType().Name +
                            "（在树里=" + nd.IsInsideTree() + "）");
                    }
                    else Log("标靶补插入失败：拿不到 GetCharacterNode()");
                }

                
                
                
                
                if (ch is Node2D t2 && GodotObject.IsInstanceValid(t2))
                {
                    _targetNode = t2;
                    EnforceHp(ch);
                    Log("标靶引用已记录（类=" + t2.GetType().Name + "，在树里=" + t2.IsInsideTree() + "）");
                }

                Log(ch != null
                    ? ("标靶僵尸已生成（游戏预置路径） (" + TargetColumn + "," + row + ")")
                    : ("标靶僵尸生成失败：Plant 返回空（" + TargetZombieKey + "）"));
                Bootstrap.FlushLog();
            }
            catch (Exception ex) { LogErr(ex); }
        }

        
        
        
        
        
        
        static int ResolveTargetRow()
        {
            try
            {
                int minR = 99, maxR = 0;
                for (float y = -1000; y <= 2400; y += 20)
                {
                    for (float x = 0; x <= 3600; x += 400)
                    {
                        var g = GameCheats.NetWorldToGrid(new Vector2(x, y));
                        if (g.X <= 0 || g.Y < 1 || g.Y > 8) continue;
                        if (g.Y < minR) minR = g.Y;
                        if (g.Y > maxR) maxR = g.Y;
                    }
                }
                if (maxR >= minR && minR <= 8)
                {
                    int mid = (minR + maxR) / 2;
                    if (mid != TargetRow) Log("标靶行号按草坪调整：行 " + minR + "~" + maxR + " → 取中 " + mid);
                    return mid;
                }
            }
            catch { }
            return TargetRow;
        }

        
        
        
        
        
        
        static void EnforceHp(object z)
        {
            try
            {
                object inst = null;
                try { inst = GameCheats.PvpReadField(z, "instance"); } catch { }
                if (inst == null)
                {
                    if (_hpLogged < 3) { _hpLogged++; Log("标靶血量设置失败：拿不到 instance"); }
                    return;
                }
                bool a = GameCheats.PvpWriteField(inst, "hitpoints", TargetZombieHp);
                bool b = GameCheats.PvpWriteField(inst, "hitpointsBase", TargetZombieHp);
                if ((a || b) && _hpLogged < 3) { _hpLogged++; Log("标靶血量已设为 " + (int)TargetZombieHp + "（inst=" + inst.GetType().Name + "）"); }
                else if (!a && !b && _hpLogged < 3)
                {
                    _hpLogged++;
                    Log("标靶血量字段没找到（inst=" + inst.GetType().Name + "，hitpoints=" + a + " hitpointsBase=" + b + "）");
                }
            }
            catch { }
        }
        static int _hpLogged;
        
        static int _targetRetry, _targetRetryTimer;
        
        static int _scanDiagLogged;

        
        public static bool TargetPlacedByLevel;

        
        
        
        
        static Node2D _targetNode;

        

        
        public static string Describe()
        {
            return "pvp=" + (Active ? 1 : 0)
                 + "|faction=" + (int)NetSession.MyFaction
                 + "|zsun=" + ZombieSun
                 + "|targethp=" + (int)TargetZombieHp
                 + "|resolved=" + (_resolved ? 1 : 0);
        }

        static void Log(string m)
        {
            if (_logCount++ > 40) return;   
            Bootstrap.Log("对战: " + m);
        }

        static void LogErr(Exception ex)
        {
            if (_logCount++ > 40) return;
            Bootstrap.Log("对战异常: " + ex.GetType().Name + " " + ex.Message);
        }
    }
}
