using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===================== E 组：无尽跳轮 =====================
        static int _waveJumpTarget = -1;
        static int _waveJumpTimer;

        /// <summary>读游戏当前波次号（拿不到返回 0）。字段名 currentWave 已在刷怪倍数里实测可用。</summary>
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

        /// <summary>无尽模式：推进到指定轮数（用户在面板里自己输入目标轮数）。</summary>
        public static void JumpToWaveTarget(int target)
        {
            if (target < 1) target = 1;
            _waveJumpTarget = target;
            Bootstrap.Log("无尽跳轮: 目标第 " + target + " 轮（当前 " + GetCurrentWaveNo() + "）");
        }

        public static int GetWaveJumpTarget() { return _waveJumpTarget; }
        public static void CancelWaveJump() { _waveJumpTarget = -1; }

        /// <summary>逐帧推进跳轮。每 12 帧（≈0.2 秒）推一波，而不是一帧内连跳十几波 ——
        /// 一帧连跳会让波次配置来不及初始化，实测症状是刷怪表错位、甚至直接卡死。</summary>
        static void TickWaveJump()
        {
            if (_waveJumpTarget <= 0) return;
            if (++_waveJumpTimer % 12 != 0) return;
            try
            {
                int cur = GetCurrentWaveNo();
                if (cur <= 0) return;                     // 还没进战斗，等下一轮
                if (cur >= _waveJumpTarget)
                {
                    Bootstrap.Log("无尽跳轮: 已到第 " + cur + " 轮，结束");
                    _waveJumpTarget = -1;
                    return;
                }
                SkipWave();                               // 官方 SkipToWave 命令：推进一波
            }
            catch { }
        }

    }
}
