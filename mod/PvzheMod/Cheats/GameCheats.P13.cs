using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static bool _timeStopOn;
        static float _timeStopPrevScale = 1f;

        
        public static bool IsMobilePlatform()
        {
            try { string n = OS.GetName(); return n == "Android" || n == "iOS"; }
            catch { return false; }
        }

        public static bool IsTimeStopOn() { return _timeStopOn; }

        
        
        
        
        
        
        
        
        
        
        public static void SetTimeStop(bool on)
        {
            try
            {
                if (on == _timeStopOn) return;
                if (on)
                {
                    _timeStopPrevScale = (float)Engine.TimeScale;
                    
                    if (_timeStopPrevScale <= 0.01f) _timeStopPrevScale = 1f;
                    Engine.TimeScale = 0.0001;
                    _timeStopOn = true;
                    Bootstrap.Log("时停: 开（原倍率 " + _timeStopPrevScale.ToString("0.##") + "）");
                }
                else
                {
                    Engine.TimeScale = _timeStopPrevScale;
                    _timeStopOn = false;
                    Bootstrap.Log("时停: 关（恢复 " + _timeStopPrevScale.ToString("0.##") + "）");
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("时停异常: " + ex.Message); }
        }

        
        
        
        static void TickTimeStop()
        {
            try
            {
                if (!ModSettings.TimeStopKeyEnabled) { if (_timeStopOn) SetTimeStop(false); return; }
                if (IsMobilePlatform())
                {
                    if (_timeStopOn) SetTimeStop(false);   
                    return;
                }
                bool hold = Input.IsKeyPressed(Key.Shift);
                if (hold != _timeStopOn) SetTimeStop(hold);
            }
            catch { }
        }

    }
}
