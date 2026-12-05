using System;
using Godot;

namespace PvzheMod
{
    
    
    
    public static partial class GameCheats
    {
        static bool _pkDown;          
        static bool _pkHeld;          
        static Node2D _pkPlant;       
        static Vector2 _pkOffset;     
        static string _pkWantId;      
        static int _pkTries;          
        static float _pkHoldMs;       
        static Vector2 _pkHoldPos;
        const float PK_HOLD_MS = 2000f;    
        const float PK_MOVE_TOL = 30f;     

        public static void ApplyMiddlePickup(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;

                
                if (_pkWantId != null)
                {
                    if (TryHoldPacket(root, _pkWantId)) { Bootstrap.Log("[提取] 已拿在手上: " + _pkWantId); _pkWantId = null; _pkTries = 0; }
                    else if (++_pkTries > 90) { Bootstrap.Log("[提取] 自动拿卡超时: " + _pkWantId); _pkWantId = null; _pkTries = 0; }
                }

                bool mid = Input.IsMouseButtonPressed(MouseButton.Middle);
                bool left = Input.IsMouseButtonPressed(MouseButton.Left);

                
                bool holdFire = false;
                if (!mid && left)
                {
                    Vector2 sp = MouseScreen(root);
                    if (_pkHoldMs <= 0f) { _pkHoldPos = sp; _pkHoldMs = 0.001f; }
                    else
                    {
                        _pkHoldMs += (float)root.GetProcessDeltaTime() * 1000f;
                        if (sp.DistanceTo(_pkHoldPos) > PK_MOVE_TOL) { _pkHoldMs = 0.001f; _pkHoldPos = sp; }
                        holdFire = _pkHoldMs >= PK_HOLD_MS;
                    }
                }
                else _pkHoldMs = 0f;

                bool down = mid || holdFire;
                if (down && !_pkDown)
                {
                    var p = FindPlantAtMouse(root);
                    if (p != null && GodotObject.IsInstanceValid(p))
                    {
                        string id = ReadPacketSaveKeyOf(p);
                        if (!string.IsNullOrEmpty(id))
                        {
                            bool ok = AddPacketToInventory(id);      
                            _pkWantId = null;                        
                            _pkTries = 0;
                            Bootstrap.Log("[提取] " + (ok ? "已复制卡牌 " : "加卡失败 ") + id + "（来源 " + p.GetType().Name + "）");
                        }
                        else Bootstrap.Log("[提取] 取不到卡牌 id: " + p.GetType().Name);
                    }
                }
                _pkDown = down;
            }
            catch { }
        }

        
        static bool TryHoldPacket(Node root, string id)
        {
            try
            {
                var tree = root.GetTree();
                Node start = tree != null && tree.Root != null ? tree.Root : root;
                return WalkHold(start, id);
            }
            catch { return false; }
        }

        static bool WalkHold(Node node, string id)
        {
            try
            {
                foreach (var child in node.GetChildren(true))
                {
                    try
                    {
                        if (child.GetType().Name == "TowerDefenseInGamePacketShow")
                        {
                            string cid = PacketShowId(child);
                            if (!string.IsNullOrEmpty(cid) && cid == id && SelectPacketShow(child)) return true;
                        }
                    }
                    catch { }
                    if (WalkHold(child, id)) return true;
                }
            }
            catch { }
            return false;
        }

        
        static bool SelectPacketShow(Node ps)
        {
            try
            {
                var t = ps.GetType();
                foreach (var mn in new[] { "SetSelect", "Select", "SetSelected", "OnSelect" })
                {
                    var m = t.GetMethod(mn, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (m == null) continue;
                    var pars = m.GetParameters();
                    if (pars.Length == 0) { m.Invoke(ps, null); return true; }
                    if (pars.Length == 1 && pars[0].ParameterType == typeof(bool)) { m.Invoke(ps, new object[] { true }); return true; }
                }
                var f = t.GetField("select", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(bool)) { f.SetValue(ps, true); return true; }
                var pr = t.GetProperty("select", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (pr != null && pr.CanWrite && pr.PropertyType == typeof(bool)) { pr.SetValue(ps, true, null); return true; }
                
                return ClickPacketShow(ps);
            }
            catch { }
            return false;
        }

        
        static bool ClickPacketShow(Node ps)
        {
            try
            {
                if (!(ps is Control c)) return false;
                var vp = c.GetViewport();
                if (vp == null) return false;
                Vector2 center = c.GetGlobalRect().GetCenter();
                Vector2 old = vp.GetMousePosition();
                try { Input.WarpMouse(center); } catch { }
                Input.ParseInputEvent(new InputEventMouseMotion { Position = center, GlobalPosition = center });
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = center, GlobalPosition = center });
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = center, GlobalPosition = center });
                try { Input.WarpMouse(old); } catch { }
                return true;
            }
            catch { return false; }
        }

        static Vector2 MouseScreen(Node root)
        {
            try
            {
                var vp = root.GetViewport();
                if (vp != null) return vp.GetMousePosition();
            }
            catch { }
            return Vector2.Zero;
        }

        
        static void FollowMouse(Node2D plant, Vector2 offset)
        {
            try
            {
                Vector2 np = plant.GetGlobalMousePosition() + offset;
                plant.GlobalPosition = np;
                var setM = plant.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                if (setM != null) setM.Invoke(plant, new object[] { np });
            }
            catch { }
        }

        
        static void DropPickedPlant()
        {
            var plant = _pkPlant;
            _pkHeld = false;
            _pkPlant = null;
            try
            {
                if (plant == null || !GodotObject.IsInstanceValid(plant)) return;
                Vector2 pos = plant.GetGlobalMousePosition();
                var tdm = GetTdmInstance();
                if (tdm != null)
                {
                    if (_gloveMapGridPos == null)
                        _gloveMapGridPos = tdm.GetType().GetMethod("GetMapGridPos", new Type[] { typeof(Vector2) });
                    if (_gloveMapGridPos != null && _gloveMapGridPos.Invoke(tdm, new object[] { pos }) is Vector2I gp)
                    {
                        if (_getMapCellPlantPos == null)
                            _getMapCellPlantPos = tdm.GetType().GetMethod("GetMapCellPlantPos", new Type[] { typeof(Vector2I) });
                        if (_getMapCellPlantPos != null)
                            pos = (Vector2)_getMapCellPlantPos.Invoke(null, new object[] { gp });
                        TrySetPlantGrid(plant, gp);
                    }
                }
                plant.GlobalPosition = pos;
                var setM = plant.GetType().GetMethod("SetLogicalGlobalPosition", new Type[] { typeof(Vector2) });
                if (setM != null) setM.Invoke(plant, new object[] { pos });
                Bootstrap.Log("[提取植物] 放下 " + plant.GetType().Name);
            }
            catch { }
        }
    }
}
