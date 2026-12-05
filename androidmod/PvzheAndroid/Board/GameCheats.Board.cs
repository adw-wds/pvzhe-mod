using System;
using System.Collections.Generic;
using Godot;

namespace PvzheMod
{
    
    
    
    
    
    
    
    
    
    
    
    public static partial class GameCheats
    {
        

        
        static string BoardStrVal(object o, string key)
        {
            try
            {
                var v = FindPropOrFieldVal(o, key);
                if (v == null) return "";
                var s = v as string;
                if (!string.IsNullOrEmpty(s)) return s;
                var sn = v as Godot.StringName;
                if (sn != null) return sn.ToString();
            }
            catch { }
            return "";
        }

        static bool _boardDiagLogged;

        
        
        
        static void BoardDiagNode(Node2D n, string why)
        {
            if (_boardDiagLogged) return;
            _boardDiagLogged = true;
            try
            {
                var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var sb = new System.Text.StringBuilder("布阵探针: ");
                sb.Append(why).Append(" | 节点类型=").Append(n.GetType().FullName);
                
                var t = n.GetType();
                var depth = 0;
                while (t != null && depth < 4)
                {
                    sb.Append(" || 层").Append(depth).Append('(').Append(t.Name).Append("): ");
                    var fs = t.GetFields(flags | System.Reflection.BindingFlags.DeclaredOnly);
                    for (var i = 0; i < fs.Length; i++)
                        sb.Append(fs[i].Name).Append('(').Append(fs[i].FieldType.Name).Append(") ");
                    t = t.BaseType;
                    depth++;
                }
                
                var cands = new string[] { "config", "packetConfig", "_characterConfig", "characterConfig", "packet", "_packet" };
                for (var i = 0; i < cands.Length; i++)
                {
                    var cv = FindPropOrFieldVal(n, cands[i]);
                    if (cv == null) continue;
                    sb.Append(" || ").Append(cands[i]).Append(" 类型=").Append(cv.GetType().FullName).Append(" 字段: ");
                    var cfs = cv.GetType().GetFields(flags);
                    for (var j = 0; j < cfs.Length; j++)
                        sb.Append(cfs[j].Name).Append('(').Append(cfs[j].FieldType.Name).Append(") ");
                }
                Bootstrap.Log(sb.ToString());
            }
            catch (System.Exception ex) { Bootstrap.Log("布阵探针异常 " + ex.GetType().Name + ": " + ex.Message); }
        }

        
        
        
        
        
        
        
        
        
        
        
        
        static string BoardCardId(Node2D n)
        {
            try
            {
                var cfg = FindPropOrFieldVal(n, "config");
                if (cfg == null) cfg = FindPropOrFieldVal(n, "packetConfig");
                if (cfg == null) { BoardDiagNode(n, "无 config/packetConfig"); return ""; }

                
                var keys = new string[] { "saveKey", "SaveKey", "id", "name", "packetId", "originalSaveKey", "originalId" };
                var firstNonEmpty = "";
                for (var i = 0; i < keys.Length; i++)
                {
                    var v = BoardStrVal(cfg, keys[i]);
                    if (string.IsNullOrEmpty(v)) continue;
                    if (string.IsNullOrEmpty(firstNonEmpty)) firstNonEmpty = keys[i] + "=" + v;
                    if (GetConfig(v) != null) return v;      
                }
                BoardDiagNode(n, "cfg 里没有可用的键（首个非空 " + firstNonEmpty + "）");
                return "";
            }
            catch (System.Exception ex)
            {
                Bootstrap.Log("布阵卡id异常 " + ex.GetType().Name + ": " + ex.Message);
                return "";
            }
        }

        static Vector2I BoardGrid(Node2D n)
        {
            try { if (FindPropOrFieldVal(n, "gridPos") is Vector2I g) return g; } catch { }
            return new Vector2I(-1, -1);
        }

        
        static void BoardWalk(Node node, List<Node2D> plants, List<Node2D> zombies)
        {
            if (node == null) return;
            var kids = node.GetChildren(true);
            for (var i = 0; i < kids.Count; i++)
            {
                var child = kids[i];
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Plant") plants.Add(n2);
                    else if (camp == "Zombie") zombies.Add(n2);
                }
                BoardWalk(child, plants, zombies);
            }
        }

        

        
        
        
        
        static void BoardCaptureState(Node2D n, BoardEntity e)
        {
            try
            {
                double v;
                if (ReadEntityReal(n, "hp", out v)) e.Set("hp", v);
                if (ReadEntityReal(n, "hitpointScale", out v)) e.Set("hps", v);
                if (ReadEntityReal(n, "scale", out v)) e.Set("sc", v);
                if (ReadEntityReal(n, "attack", out v)) e.Set("atk", v);
                
                if (BuffHas(n, "Hypnoses")) e.Set("charm", 1);
                
                var die = FindPropOrFieldVal(n, "die");
                if (die is bool db) e.Set("die", db ? 1 : 0);
            }
            catch (System.Exception ex) { Bootstrap.Log("布阵采集: 读状态异常 " + ex.GetType().Name + ": " + ex.Message); }
        }

        static void BoardAppendEntities(List<BoardEntity> dst, List<Node2D> src)
        {
            for (var i = 0; i < src.Count; i++)
            {
                var n = src[i];
                var id = BoardCardId(n);
                if (string.IsNullOrEmpty(id)) continue;          
                var g = BoardGrid(n);
                var e = new BoardEntity { Col = g.X, Row = g.Y, CardId = id };
                BoardCaptureState(n, e);
                dst.Add(e);
            }
        }

        
        public static BoardSnapshot BoardCapture(Node root, string name, string partsCsv)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) { Bootstrap.Log("布阵采集: 节点无效（不在游戏里？）"); return null; }
                var parts = BoardSnapshot.ParseParts(partsCsv);
                var s = new BoardSnapshot { Name = name ?? "", Time = NowStamp() };
                for (var i = 0; i < parts.Count; i++) s.Parts.Add(parts[i]);

                var plants = new List<Node2D>();
                var zombies = new List<Node2D>();
                BoardWalk(root, plants, zombies);

                if (s.HasPart("plant")) BoardAppendEntities(s.Plants, plants);
                if (s.HasPart("zombie")) BoardAppendEntities(s.Zombies, zombies);

                
                if (s.HasPart("sun")) s.Sun = GetSunCount();
                if (s.HasPart("wave")) s.WaveIdx = NetGetWave();
                if (s.HasPart("mower")) s.Mowers = BoardCaptureMowers();
                s.Level = NetGetLevelRef();
                if (string.IsNullOrEmpty(s.Level)) s.Level = NetGetLevelKey() ?? "";

                Bootstrap.Log("布阵采集: 场上植物=" + plants.Count + " 僵尸=" + zombies.Count +
                              " 写入植物=" + s.Plants.Count + " 僵尸=" + s.Zombies.Count +
                              " 阳光=" + s.Sun + " 波次=" + s.WaveIdx +
                              " 部分=" + JoinStr(s.Parts, ","));
                return s;
            }
            catch (System.Exception ex)
            {
                
                Bootstrap.Log("布阵采集异常 " + ex.GetType().Name + ": " + ex.Message);
                return null;
            }
        }

        
        static int[] BoardCaptureMowers()
        {
            try
            {
                var tdm = GetTdmInstance();
                if (tdm == null) return null;
                var ctrl = FindFieldVal(tdm, "currentControl");
                if (ctrl == null) return null;
                var gfm = FindMethodExact(ctrl.GetType(), "GetFeature", new Type[] { typeof(Godot.StringName) });
                if (gfm == null) return null;
                var feat = gfm.Invoke(ctrl, new object[] { new Godot.StringName("Mower") });
                if (feat == null) return null;
                var line = FindPropOrFieldVal(feat, "mowerLine");
                var count = GetCollectionCount(line);
                if (count <= 0) return null;

                var arr = new int[count];
                for (var i = 0; i < count; i++)
                {
                    object item = null;
                    try
                    {
                        var il = line as System.Collections.IList;
                        if (il != null) item = il[i];
                        else
                        {
                            var idxP = line.GetType().GetProperty("Item", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                            if (idxP != null) item = idxP.GetValue(line, new object[] { i });
                        }
                    }
                    catch { }
                    var alive = item is Godot.GodotObject go && GodotObject.IsInstanceValid(go);
                    arr[i] = alive ? 1 : 0;
                }
                return arr;
            }
            catch (System.Exception ex) { Bootstrap.Log("布阵采集小推车异常: " + ex.Message); return null; }
        }

        

        
        public static int BoardClearField(Node root, bool clearPlants, bool clearZombies)
        {
            var n = 0;
            try
            {
                if (root == null) return 0;
                var plants = new List<Node2D>();
                var zombies = new List<Node2D>();
                BoardWalk(root, plants, zombies);
                
                if (clearPlants) { for (var i = 0; i < plants.Count; i++) { try { if (GodotObject.IsInstanceValid(plants[i])) { plants[i].QueueFree(); n++; } } catch { } } }
                if (clearZombies) { for (var i = 0; i < zombies.Count; i++) { try { if (GodotObject.IsInstanceValid(zombies[i])) { zombies[i].QueueFree(); n++; } } catch { } } }
            }
            catch (System.Exception ex) { Bootstrap.Log("布阵清场异常: " + ex.Message); }
            return n;
        }

        

        
        
        
        
        static void BoardWriteState(Node2D n, BoardEntity e, List<string> notRestored)
        {
            for (var i = 0; i < e.StateCount; i++)
            {
                var k = e.KeyAt(i);
                var v = e.ValAt(i);
                var who = e.CardId + "(" + e.Col + "," + e.Row + ")";
                try
                {
                    switch (k)
                    {
                        case "hp":
                            
                            if (IsPlantEntity(n)) { var r = WriteEntityReal(n, "hp", v); if (r != "ok") notRestored.Add(who + ":hp"); }
                            else if (!BoardSetZombieHp(n, v)) notRestored.Add(who + ":hp");
                            break;
                        case "hps":
                            { var r = WriteEntityReal(n, "hitpointScale", v); if (r != "ok") notRestored.Add(who + ":hps"); }
                            break;
                        case "sc":
                            { var r = WriteEntityReal(n, "scale", v); if (r != "ok") notRestored.Add(who + ":sc"); }
                            break;
                        case "atk":
                            if (IsPlantEntity(n)) { var r = WriteEntityReal(n, "attack", v); if (r != "ok") notRestored.Add(who + ":atk"); }
                            else notRestored.Add(who + ":atk");      
                            break;
                        case "charm":
                            {
                                var want = v != 0;
                                var has = BuffHas(n, "Hypnoses");
                                if (want != has) InvokeHypnoses(n);       
                            }
                            break;
                        case "die":
                            
                            break;
                        default:
                            
                            break;
                    }
                }
                catch (System.Exception ex)
                {
                    notRestored.Add(who + ":" + k);
                    Bootstrap.Log("布阵写状态失败 " + who + " " + k + " = " + BoardSnapshot.Fmt(v) + " : " + ex.Message);
                }
            }
        }

        
        static bool BoardSetZombieHp(Node2D n, double v)
        {
            try
            {
                var inst = FindFieldVal(n, "instance");
                if (inst == null) return false;
                var f = FindFieldInfo(inst, "hitpoints");
                if (f == null) return false;
                if (f.FieldType == typeof(int)) f.SetValue(inst, (int)v);
                else if (f.FieldType == typeof(float)) f.SetValue(inst, (float)v);
                else if (f.FieldType == typeof(double)) f.SetValue(inst, v);
                else return false;
                return true;
            }
            catch (System.Exception ex) { Bootstrap.Log("布阵写僵尸血量异常: " + ex.Message); return false; }
        }

        
        
        
        
        
        
        
        static void BoardPlaceEntities(Node root, List<BoardEntity> ents, bool isPlant, string partsCsv,
                                      ref int spawned, ref int failed, List<string> notRestored)
        {
            var parts = BoardSnapshot.ParseParts(partsCsv);
            var writeState = isPlant ? parts.IndexOf("plantst") >= 0 : parts.IndexOf("zombiest") >= 0;
            var pending = new List<BoardEntity>();
            for (var i = 0; i < ents.Count; i++)
            {
                var e = ents[i];
                try
                {
                    if (GetConfig(e.CardId) == null) { failed++; notRestored.Add(e.CardId + "(" + e.Col + "," + e.Row + "):卡不存在"); continue; }
                    if (SpawnPacketAt(e.CardId, e.Row, e.Col)) { spawned++; if (writeState) pending.Add(e); }
                    else { failed++; notRestored.Add(e.CardId + "(" + e.Col + "," + e.Row + "):生成失败"); }
                }
                catch (System.Exception ex) { failed++; Bootstrap.Log("布阵生成异常 " + e.CardId + ": " + ex.Message); }
            }

            if (pending.Count == 0) return;

            
            var plants = new List<Node2D>();
            var zombies = new List<Node2D>();
            BoardWalk(root, plants, zombies);
            var live = isPlant ? plants : zombies;
            for (var i = 0; i < pending.Count; i++)
            {
                var e = pending[i];
                for (var j = 0; j < live.Count; j++)
                {
                    var n = live[j];
                    if (n == null || !GodotObject.IsInstanceValid(n)) continue;
                    var g = BoardGrid(n);
                    if (g.X != e.Col || g.Y != e.Row) continue;
                    if (BoardCardId(n) != e.CardId) continue;
                    BoardWriteState(n, e, notRestored);
                    live[j] = null;          
                    break;
                }
            }
        }

        
        
        
        
        public static string BoardRestoreInPlace(Node root, BoardSnapshot s, string partsCsv)
        {
            try
            {
                if (root == null || s == null) return "err:参数为空";
                var parts = BoardSnapshot.ParseParts(partsCsv);
                var hasPlant = parts.IndexOf("plant") >= 0;
                var hasZombie = parts.IndexOf("zombie") >= 0;
                var notRestored = new List<string>();

                
                
                
                
                var clearPlants = hasPlant && s.Plants.Count > 0;
                var clearZombies = hasZombie && s.Zombies.Count > 0;
                var skippedClear = (hasPlant && s.Plants.Count == 0) || (hasZombie && s.Zombies.Count == 0);
                var cleared = BoardClearField(root, clearPlants, clearZombies);

                
                var sp = 0; var spFail = 0; var zp = 0; var zFail = 0;
                if (hasPlant) BoardPlaceEntities(root, s.Plants, true, partsCsv, ref sp, ref spFail, notRestored);
                if (hasZombie) BoardPlaceEntities(root, s.Zombies, false, partsCsv, ref zp, ref zFail, notRestored);

                
                if (parts.IndexOf("sun") >= 0 && s.Sun >= 0)
                {
                    var cur = GetSunCount();
                    if (cur < 0) notRestored.Add("sun:读不到当前阳光");
                    else if (cur != s.Sun) AddSun(s.Sun - cur);
                }
                if (parts.IndexOf("wave") >= 0 && s.WaveIdx >= 0)
                {
                    if (!NetSetWaveIndex(s.WaveIdx)) notRestored.Add("wave:设置失败");
                }
                if (parts.IndexOf("mower") >= 0 && s.Mowers != null)
                {
                    
                    
                    
                    var used = 0;
                    for (var i = 0; i < s.Mowers.Length; i++) if (s.Mowers[i] == 0) used++;
                    if (used > 0) notRestored.Add("mower:" + used + " 项不在场上（小推车无法凭空还原）");
                }

                var msg = "清场=" + cleared + " 植物=" + sp + " 僵尸=" + zp;
                if (skippedClear) msg += " （快照里该阵营为空，已跳过清场）";
                if (spFail > 0) msg += " 植物失败=" + spFail;
                if (zFail > 0) msg += " 僵尸失败=" + zFail;
                if (notRestored.Count > 0)
                {
                    msg += " 未还原=" + notRestored.Count + "(" + JoinStr(notRestored, " ") + ")";
                }
                Bootstrap.Log("布阵恢复: " + msg);
                return "ok " + msg;
            }
            catch (System.Exception ex)
            {
                Bootstrap.Log("布阵恢复异常 " + ex.GetType().Name + ": " + ex.Message);
                return "err:" + ex.Message;
            }
        }

        

        static string JoinStr(List<string> l, string sep)
        {
            if (l == null || l.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            for (var i = 0; i < l.Count; i++)
            {
                if (i > 0) sb.Append(sep);
                sb.Append(l[i]);
            }
            return sb.ToString();
        }

        
        static string NowStamp()
        {
            try
            {
                var t = System.DateTime.Now;
                return t.Year + "-" + Pad2(t.Month) + "-" + Pad2(t.Day) + " " + Pad2(t.Hour) + ":" + Pad2(t.Minute);
            }
            catch { return ""; }
        }

        static string Pad2(int v) { return v < 10 ? "0" + v : v.ToString(System.Globalization.CultureInfo.InvariantCulture); }

        

        static string BoardReadText(string path)
        {
            try
            {
                using (var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read))
                {
                    if (f == null) { Bootstrap.Log("布阵读文件失败: " + path + " err=" + Godot.FileAccess.GetOpenError()); return null; }
                    return f.GetAsText();
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("布阵读文件异常: " + ex.GetType().Name + ": " + ex.Message); return null; }
        }

        static bool BoardWriteText(string path, string text)
        {
            try
            {
                using (var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write))
                {
                    if (f == null) { Bootstrap.Log("布阵写文件失败: " + path + " err=" + Godot.FileAccess.GetOpenError()); return false; }
                    f.StoreString(text);
                    return true;
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("布阵写文件异常: " + ex.GetType().Name + ": " + ex.Message); return false; }
        }

        
        static string BoardDefValue(string text, string key)
        {
            try
            {
                if (string.IsNullOrEmpty(text)) return "";
                var lines = text.Split('\n');
                var want = key + "=";
                for (var i = 0; i < lines.Length; i++)
                {
                    var ln = lines[i].TrimEnd('\r').Trim();
                    if (ln.StartsWith("BOARD", StringComparison.OrdinalIgnoreCase)) break;   
                    if (!ln.StartsWith(want, StringComparison.OrdinalIgnoreCase)) continue;
                    return ln.Substring(want.Length).Trim();
                }
            }
            catch { }
            return "";
        }

        
        public static string BoardLibraryDir()
        {
            try { return GetLevelsDir() ?? ""; } catch { return ""; }
        }

        
        public static string BoardLibraryPath(string fileName)
        {
            try
            {
                var dir = GetLevelsDir();
                if (string.IsNullOrEmpty(dir)) return "";
                var f = fileName;
                if (f.IndexOf('\\') >= 0 || f.IndexOf('/') >= 0) f = FileNameNoExt(f);   
                if (!f.EndsWith(".pvzlevel", StringComparison.OrdinalIgnoreCase)) f += ".pvzlevel";
                return dir + "\\" + f;
            }
            catch { return ""; }
        }

        

        
        
        
        
        
        public static string BoardSave(Node root, string name, string partsCsv)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) name = "阵型_" + NowStamp().Replace(':', '-').Replace(' ', '_');
                var s = BoardCapture(root, name, partsCsv);
                if (s == null) return "err:采集失败（看 mod_log.txt）";

                
                
                var warn = "";
                if (s.HasPart("plant") && s.Plants.Count == 0) warn += "【植物采到 0 个】";
                if (s.HasPart("zombie") && s.Zombies.Count == 0) warn += "【僵尸采到 0 个】";

                var path = BoardLibraryPath(name);
                if (string.IsNullOrEmpty(path)) return "err:拿不到关卡库目录";

                var text = s.Serialize();
                
                if (!string.IsNullOrEmpty(_lastBoardLevelText))
                    text = _lastBoardLevelText + "\n" + text;

                if (!BoardWriteText(path, text)) return "err:写文件失败 " + path;
                Bootstrap.Log("布阵保存: " + path + " 植物=" + s.Plants.Count + " 僵尸=" + s.Zombies.Count + (warn.Length > 0 ? " 警告=" + warn : ""));
                return "ok 已保存 " + FileNameNoExt(path) + "（植物 " + s.Plants.Count + " 僵尸 " + s.Zombies.Count + "）"
                       + (warn.Length > 0 ? " " + warn + " 详见 mod_log.txt" : "");
            }
            catch (System.Exception ex)
            {
                Bootstrap.Log("布阵保存异常 " + ex.GetType().Name + ": " + ex.Message);
                return "err:" + ex.Message;
            }
        }

        
        public static string BoardListJson()
        {
            try
            {
                var all = ListCustomLevels();
                var sb = new System.Text.StringBuilder();
                sb.Append('[');
                var n = 0;
                for (var i = 0; i < all.Count; i++)
                {
                    var txt = BoardReadText(all[i]);
                    if (string.IsNullOrEmpty(txt)) continue;
                    var s = BoardSnapshot.TryParse(txt);
                    if (s == null) continue;                       
                    if (n > 0) sb.Append(',');
                    
                    sb.Append("{\"file\":\"").Append(JsonEsc(FileNameNoExt(all[i]))).Append('"');
                    sb.Append(",\"name\":\"").Append(JsonEsc(s.Name)).Append('"');
                    sb.Append(",\"time\":\"").Append(JsonEsc(s.Time)).Append('"');
                    sb.Append(",\"parts\":\"").Append(JsonEsc(JoinStr(s.Parts, ","))).Append('"');
                    sb.Append(",\"plants\":").Append(s.Plants.Count);
                    sb.Append(",\"zombies\":").Append(s.Zombies.Count);
                    sb.Append(",\"sun\":").Append(s.Sun >= 0 ? s.Sun.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-1");
                    sb.Append('}');
                    n++;
                }
                sb.Append(']');
                return sb.ToString();
            }
            catch (System.Exception ex) { Bootstrap.Log("布阵列清单异常: " + ex.Message); return "[]"; }
        }

        static string JsonEsc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder();
            for (var i = 0; i < s.Length; i++)
            {
                var c = s[i];
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') { }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        

        
        static string _lastBoardLevelText = "";

        
        
        
        
        
        public static string BoardLoad(Node root, string fileOrName, string partsCsv)
        {
            try
            {
                var path = BoardLibraryPath(fileOrName);
                if (string.IsNullOrEmpty(path)) return "err:拿不到关卡库目录";
                var text = BoardReadText(path);
                if (string.IsNullOrEmpty(text)) return "err:读不到文件 " + path;

                var s = BoardSnapshot.TryParse(text);
                if (s == null) return "err:该文件不含阵型快照（只有关卡定义）";

                var parts = string.IsNullOrEmpty(partsCsv) ? JoinStr(s.Parts, ",") : partsCsv;
                
                var eff = BoardIntersectParts(s, parts);

                if (NetIsInBattleLevel())
                {
                    var r = BoardRestoreInPlace(root, s, eff);
                    return r;
                }

                
                
                
                
                
                
                return "err:请在关卡内使用（布阵器只在关卡中加载，不会替你进关）";
            }
            catch (System.Exception ex)
            {
                Bootstrap.Log("布阵加载异常 " + ex.GetType().Name + ": " + ex.Message);
                return "err:" + ex.Message;
            }
        }

        
        
        
        
        
        static string BoardDefinitionSection(string text)
        {
            try
            {
                if (string.IsNullOrEmpty(text)) return "";
                var i = text.IndexOf("BOARD=", StringComparison.Ordinal);
                if (i < 0) return text.TrimEnd('\r', '\n');
                if (i == 0) return "";
                return text.Substring(0, i).TrimEnd('\r', '\n');
            }
            catch { return ""; }
        }

        
        static string BoardIntersectParts(BoardSnapshot s, string partsCsv)
        {
            var want = BoardSnapshot.ParseParts(partsCsv);
            var outl = new List<string>();
            for (var i = 0; i < want.Count; i++)
                if (s.HasPart(want[i])) outl.Add(want[i]);
            return JoinStr(outl, ",");
        }

        
        public static string BoardDelete(string fileOrName)
        {
            try
            {
                var path = BoardLibraryPath(fileOrName);
                if (string.IsNullOrEmpty(path)) return "err:拿不到路径";
                if (!GodotFileExists(path)) return "err:文件不存在";
                var err = Godot.DirAccess.RemoveAbsolute(path);
                if (err != Godot.Error.Ok) return "err:删除失败 " + err;
                Bootstrap.Log("布阵删除: " + path);
                return "ok";
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        
        public static string BoardExport(string fileOrName)
        {
            try
            {
                var path = BoardLibraryPath(fileOrName);
                if (string.IsNullOrEmpty(path)) return "err:拿不到路径";
                var text = BoardReadText(path);
                if (string.IsNullOrEmpty(text)) return "err:读不到文件";

                var dir = GetExeDir() + "\\board_export";
                Godot.DirAccess.MakeDirAbsolute(dir);
                var dst = dir + "\\" + FileNameNoExt(path) + ".pvzlevel";
                if (!BoardWriteText(dst, text)) return "err:写导出文件失败";
                Bootstrap.Log("布阵导出: " + dst);
                return "ok " + dst;
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }
    }
}
