using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    public static class PvpOverlay
    {
        static int _timer;
        static bool _calibrated;
        static bool _noLineLogged;
        static bool _tookOverLogged;
        static bool _stopLogged;
        static bool _calFailLogged;
        static int _calTries;
        
        static float _lawnY0, _lawnY1;
        
        
        
        static Node2D _fallback;
        static bool _fbLogged;
        static bool _containerLogged;
        
        static bool _addedByGame;
        static int _warnTries;
        static bool _warnFailLogged;

        
        static float _lineX;

        
        static Node2D _line;
        
        static float _origX;
        static bool _origXValid;

        
        public static void Tick(Node root)
        {
            try
            {
                if (root == null) return;
                if (!NetPvp.Active) { if (_line != null) Restore(); return; }

                
                if (++_timer % 30 != 0) return;

                if (!_calibrated && !Calibrate()) return;   
                Apply(root);
            }
            catch { }
        }

        

        
        
        
        
        
        static bool Calibrate()
        {
            _calTries++;

            
            float bx, by0, by1;
            bool scanOk = ScanBoundary(out bx, out by0, out by1);

            
            var a = GameCheats.NetGridToWorld(new Vector2I(NetPvp.PlantMaxColumn, 4));
            var b = GameCheats.NetGridToWorld(new Vector2I(NetPvp.PlantMaxColumn + 1, 4));
            string g2w = (a.X < -1e6f || b.X < -1e6f)
                ? "不可用"
                : ("中点=" + (int)((a.X + b.X) * 0.5f) + " 左=" + (int)a.X + " 右=" + (int)b.X);

            if (scanOk)
            {
                _lineX = bx;
                _lawnY0 = by0;
                _lawnY1 = by1;
                _calibrated = true;
                Bootstrap.Log("对战：分界线已标定 x=" + (int)bx + "（扫描法；格子→世界 " + g2w + "）");
                Bootstrap.FlushLog();
                return true;
            }

            if (!_calFailLogged && _calTries >= 40)
            {
                _calFailLogged = true;
                Bootstrap.Log("对战：分界线标定失败 —— 扫描扫不到草坪；格子→世界 " + g2w +
                              "；在战斗关=" + GameCheats.NetIsInBattleLevel() +
                              " 阵营=" + NetSession.MyFaction);
                Bootstrap.FlushLog();
            }
            return false;
        }

        
        
        
        
        
        
        
        static bool ScanBoundary(out float bx, out float y0, out float y1)
        {
            bx = 0f; y0 = 0f; y1 = 0f;
            try
            {
                float probeY = float.NaN;
                for (float y = -800; y <= 2200; y += 20)
                {
                    var g = GameCheats.NetWorldToGrid(new Vector2(400, y));
                    if (g.X > 0 && g.Y >= 1 && g.Y <= 8) { probeY = y; break; }
                }
                if (float.IsNaN(probeY)) return false;

                float col5MaxX = float.MinValue, col6MinX = float.MaxValue;
                for (float x = -1200; x <= 4200; x += 10)
                {
                    var g = GameCheats.NetWorldToGrid(new Vector2(x, probeY));
                    if (g.X <= 0) continue;
                    if (g.X == NetPvp.PlantMaxColumn + 1) { if (x > col5MaxX) col5MaxX = x; }
                    else if (g.X == NetPvp.PlantMaxColumn + 2) { if (x < col6MinX) col6MinX = x; }
                }
                if (col5MaxX == float.MinValue || col6MinX == float.MaxValue) return false;

                float sampleX = col5MaxX - 20f;
                float yy0 = float.MaxValue, yy1 = float.MinValue;
                for (float y = -1000; y <= 2400; y += 10)
                {
                    var g = GameCheats.NetWorldToGrid(new Vector2(sampleX, y));
                    if (g.X > 0 && g.Y >= 1 && g.Y <= 8)
                    {
                        if (y < yy0) yy0 = y;
                        if (y > yy1) yy1 = y;
                    }
                }
                if (yy0 > yy1) return false;

                bx = (col5MaxX + col6MinX) * 0.5f;
                y0 = yy0;
                y1 = yy1;
                return true;
            }
            catch { return false; }
        }

        

        static void Apply(Node root)
        {
            try
            {
                if (_addedByGame) { GameCheats.PvpKeepWarningLineInert(); return; }
                
                
                if (++_warnTries % 120 != 0) return;
                string e1;
                
                
                
                int warnCol = NetPvp.PlantMaxColumn + 1;
                if (GameCheats.PvpAddWarningColumn(warnCol, out e1))
                {
                    _addedByGame = true;
                    Bootstrap.Log("对战：已用游戏接口 AddWarningColumn(" + warnCol + ") 建分界线" +
                                  "（总列=" + NetPvp.MapCols() + " 植物1.." + NetPvp.PlantMaxColumn +
                                  " 僵尸" + NetPvp.ZombieMinColumn + ".." + NetPvp.MapCols() + "）");
                    Bootstrap.FlushLog();
                    return;
                }
                if (!_warnFailLogged)
                {
                    _warnFailLogged = true;
                    Bootstrap.Log("对战：AddWarningColumn 不可用（" + e1 + "）—— 改为自绘（每 2 秒重试）");
                    Bootstrap.FlushLog();
                }
                BuildFallback(root);
            }
            catch { }
        }

        static void ApplyLegacy(Node root)
        {
            try
            {
                if (_line == null || !GodotObject.IsInstanceValid(_line))
                {
                    _line = FindWarningLine(root, 0);
                    _origXValid = false;
                    if (_line == null)
                    {
                        
                        BuildFallback(root);
                        return;
                    }
                }

                if (!_origXValid) { _origX = _line.GlobalPosition.X; _origXValid = true; }

                var p = _line.GlobalPosition;
                if (Math.Abs(p.X - _lineX) > 0.5f)
                {
                    _line.GlobalPosition = new Vector2(_lineX, p.Y);
                    if (!_tookOverLogged)
                    {
                        _tookOverLogged = true;
                        Bootstrap.Log("对战：已把游戏自带警戒线挪到分界处（原 x=" + (int)_origX +
                                      " → " + (int)_lineX + "），分界线上方不再判负");
                        Bootstrap.FlushLog();
                    }
                }

                
                
                NeutralizeTrigger(_line);
            }
            catch { }
        }

        
        
        static void NeutralizeTrigger(Node line)
        {
            try
            {
                var ff = line.GetType().GetField("feature", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var feat = ff != null ? ff.GetValue(line) : null;
                if (feat == null) return;
                var f = feat.GetType().GetField("_triggered", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(bool) && !(bool)f.GetValue(feat)) f.SetValue(feat, true);
            }
            catch { }
        }

        
        static void BuildFallback(Node root)
        {
            try
            {
                if (_fallback != null && GodotObject.IsInstanceValid(_fallback)) return;

                
                
                
                
                
                var cn = GameCheats.NetCharacterNode();
                if (cn == null) return;                    
                var basePos = GameCheats.NetMapCellPos(new Vector2I(NetPvp.PlantMaxColumn + 1, 1));
                if (basePos.X < -1e6f) return;             
                float len = GameCheats.NetLawnLength();
                if (len <= 0f) len = 900f;

                var pos = basePos + new Vector2(-10f, 0f);
                _fallback = new Node2D { Name = "PvpDividerFallback" };
                cn.AddChild(_fallback);
                _fallback.AddChild(new ColorRect
                {
                    Color = new Color(1f, 0.25f, 0.25f, 0.65f),
                    Position = new Vector2(pos.X - 2f, pos.Y),
                    Size = new Vector2(4f, len),
                });
                Bootstrap.Log("对战：已自绘分界线 x=" + (int)pos.X + " 长=" + (int)len + "（容器=" + cn.GetType().Name + "）");
                Bootstrap.FlushLog();
            }
            catch { }
        }

        
        
        
        
        
        
        static Node FindLineContainer(Node root)
        {
            try
            {
                var lawn = FindByTypeKeyword(root, 0, "Lawn");
                if (lawn == null) lawn = FindByTypeKeyword(root, 0, "TowerDefenseMap");
                if (lawn == null) lawn = FindByTypeKeyword(root, 0, "MapPiece");
                if (lawn != null)
                {
                    if (!_containerLogged) { _containerLogged = true; Bootstrap.Log("对战分界: 容器=" + lawn.GetType().Name + "(草坪)"); }
                    return lawn;
                }
                var found = FindFirstChar(root, 0);
                if (found != null && found.GetParent() != null)
                {
                    var p = found.GetParent();
                    if (!_containerLogged) { _containerLogged = true; Bootstrap.Log("对战分界: 容器=" + p.GetType().Name + "(角色父节点)"); }
                    return p;
                }
                
                
                var ctrl = GameCheats.NetBattleControlNode();
                if (ctrl != null)
                {
                    if (!_containerLogged) { _containerLogged = true; Bootstrap.Log("对战分界: 容器=" + ctrl.GetType().Name + "(战斗control)"); }
                    return ctrl;
                }
            }
            catch { }
            if (!_containerLogged) { _containerLogged = true; Bootstrap.Log("对战分界: 容器=root（没找到草坪节点也没找到control）"); }
            return root;
        }

        static Node FindByTypeKeyword(Node n, int depth, string kw)
        {
            if (n == null || depth > 12) return null;
            try
            {
                var kids = n.GetChildren(true);
                for (int i = 0; i < kids.Count; i++)
                {
                    var c = kids[i];
                    if (c == null) continue;
                    if (c.GetType().Name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) return c;
                    var r = FindByTypeKeyword(c, depth + 1, kw);
                    if (r != null) return r;
                }
            }
            catch { }
            return null;
        }

        
        static Node FindCharacterParent(Node root)
        {
            try
            {
                var found = FindFirstChar(root, 0);
                if (found != null && found.GetParent() != null) return found.GetParent();
            }
            catch { }
            return null;
        }

        static Node FindFirstChar(Node n, int depth)
        {
            if (n == null || depth > 12) return null;
            try
            {
                var kids = n.GetChildren(true);
                for (int i = 0; i < kids.Count; i++)
                {
                    var c = kids[i];
                    if (c == null) continue;
                    string tn = c.GetType().Name;
                    if (tn.IndexOf("TowerDefensePlant", StringComparison.Ordinal) >= 0 ||
                        tn.IndexOf("TowerDefenseZombie", StringComparison.Ordinal) >= 0)
                        return c;
                    var r = FindFirstChar(c, depth + 1);
                    if (r != null) return r;
                }
            }
            catch { }
            return null;
        }

        static Node2D FindWarningLine(Node n, int depth)
        {
            if (n == null || depth > 14) return null;
            try
            {
                if (n.GetType().Name == "WarningLine") return n as Node2D;
                var kids = n.GetChildren(true);
                for (int i = 0; i < kids.Count; i++)
                {
                    var r = FindWarningLine(kids[i], depth + 1);
                    if (r != null) return r;
                }
            }
            catch { }
            return null;
        }

        
        static void Restore()
        {
            try
            {
                if (_line != null && GodotObject.IsInstanceValid(_line) && _origXValid)
                {
                    var p = _line.GlobalPosition;
                    _line.GlobalPosition = new Vector2(_origX, p.Y);
                    if (!_stopLogged)
                    {
                        _stopLogged = true;
                        Bootstrap.Log("对战：已把警戒线还原到 x=" + (int)_origX);
                    }
                }
            }
            catch { }
            _line = null;
            _origXValid = false;
            _calibrated = false;
            _tookOverLogged = false;
            _noLineLogged = false;
            _stopLogged = false;            _calFailLogged = false;
            _calTries = 0;
            _fbLogged = false;
            _containerLogged = false;
            _addedByGame = false;
            _warnTries = 0;
            _warnFailLogged = false;
            try { if (_fallback != null && GodotObject.IsInstanceValid(_fallback)) _fallback.QueueFree(); } catch { }
            _fallback = null;
        }
    }
}
