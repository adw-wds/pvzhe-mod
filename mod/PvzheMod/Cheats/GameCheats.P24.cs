using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

        static MethodInfo _getBankData;
        static MethodInfo _getPlantList;
        static MethodInfo _getZombieList;
        static MethodInfo _getPacketConfig;
        static MethodInfo _addPacket;
        static MethodInfo _spawnPacket;
        static MethodInfo _getMapCellPlantPos;
        static MethodInfo _plant;
        
        
        
        
        static Node _lastSpawned;

        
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
                    
                    if (_rmType == null) _rmType = FindType("ResourceManager");
                    object rmInst = null;
                    if (_rmType != null)
                    {
                        try
                        {
                            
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

        
        public static string[] GetBulletTypeKeys()
        {
            try
            {
                return _projKeys ?? _defaultProjKeys;
            }
            catch { return _defaultProjKeys; }
        }

        
        
        
        public static bool AddPacketToInventory(string id, bool charm = false)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return false;
                if (_addPacket == null)
                    _addPacket = tdm.GetType().GetMethod("AddPacket");   
                if (_addPacket == null) return false;
                if (charm)
                {
                    var cfg = GetConfig(id);
                    if (cfg != null)
                    {
                        SetConfigHypnoses(cfg, true);
                        _addPacket.Invoke(tdm, new object[] { id, null });
                        SetConfigHypnoses(cfg, false);   
                        return true;
                    }
                }
                _addPacket.Invoke(tdm, new object[] { id, null });
                return true;
            }
            catch { return false; }
        }

        
        
        
        public static bool SpawnPacketToScene(string id, Vector2I gridPos, bool charm = false)
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null || _tdmType == null) { Bootstrap.Log("刷卡牌失败: 无 TDM 实例"); return false; }
                var cfg = GetConfig(id);
                if (cfg == null) { Bootstrap.Log("刷卡牌失败: GetConfig(" + id + ") 为空"); return false; }
                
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

        
        static void SetConfigHypnoses(object cfg, bool val)
        {
            try
            {
                var f = cfg.GetType().GetField("overrideHypnoses", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(bool)) f.SetValue(cfg, val);
            }
            catch { }
        }

        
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

        
        
        
        
        public static bool SpawnCharacter(string id, Vector2I gridPos, bool charm = false)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) { Bootstrap.Log("刷实物失败: GetConfig(" + id + ") 为空"); return false; }
                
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
                
                
                
                return ret != null;
            }
            catch (System.Exception ex) { Bootstrap.Log("刷实物异常: " + ex.Message); return false; }
        }

        static bool _cfgDiagLogged;
        
        static int _spawnErrLogged, _spawnNullLogged, _spawnDiagLogged;

        
        
        
        
        public static Node NetBattleControlNode()
        {
            try
            {
                
                
                
                
                var root = GetTreeRoot();
                if (root == null) return null;
                return FindNodeByTypeName(root, "TowerDefenseControlNew");
            }
            catch { return null; }
        }

        
        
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
                        continue;   
                    }
                    n += KillMowerWalk(c, depth + 1);
                }
            }
            catch { }
            return n;
        }


        
        public static Node NetTreeRoot() { try { return GetTreeRoot(); } catch { return null; } }
        
        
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
        
        static string FindCherryId()
        {
            if (_cherryId != null) return _cherryId;
            _cherryId = "CherryBomb";   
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

        
        
        
        static System.Reflection.MethodInfo FindMethodExact(Type t, string name, Type[] paramTypes)
        {
            try
            {
                foreach (var mi in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static))
                {
                    if (mi.Name != name) continue;
                    if (mi.IsGenericMethodDefinition) continue;   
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
