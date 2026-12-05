using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static int _waveJumpTarget = -1;
        static int _waveJumpTimer;

        
        public static int GetCurrentWaveNo()
        {
            try
            {
                var wave = FindWaveFeature();
                if (wave == null) return 0;
                var cw = FindFieldVal(wave, "currentWave");
                if (cw is int i) return i;
                if (cw is double d) return (int)d;
                if (cw is long l) return (int)l;
            }
            catch { }
            return 0;
        }

        
        public static void JumpToWaveTarget(int target)
        {
            if (target < 1) target = 1;
            _waveJumpTarget = target;
            Bootstrap.Log("无尽跳轮: 目标第 " + target + " 轮（当前 " + GetCurrentWaveNo() + "）");
        }

        public static int GetWaveJumpTarget() { return _waveJumpTarget; }
        public static void CancelWaveJump() { _waveJumpTarget = -1; }

        
        
        static void TickWaveJump()
        {
            if (_waveJumpTarget <= 0) return;
            if (++_waveJumpTimer % 12 != 0) return;
            try
            {
                int cur = GetCurrentWaveNo();
                if (cur <= 0) return;                     
                if (cur >= _waveJumpTarget)
                {
                    Bootstrap.Log("无尽跳轮: 已到第 " + cur + " 轮，结束");
                    _waveJumpTarget = -1;
                    return;
                }
                SkipWave();                               
            }
            catch { }
        }

    }
}
