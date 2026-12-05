using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        
        
        static long _pfPre, _pfNet, _pfFeat;
        static int _pfFrames;
        static ulong _pfWindowMs;

        static void PerfAcc(ulong start, ulong net0, ulong net1, ulong end)
        {
            try
            {
                if (net0 > start) _pfPre += (long)(net0 - start);
                if (net1 > net0) _pfNet += (long)(net1 - net0);
                if (end > net1) _pfFeat += (long)(end - net1);
                _pfFrames++;
                ulong now = Time.GetTicksMsec();
                if (_pfWindowMs == 0) { _pfWindowMs = now; Bootstrap.Log("性能诊断已启用（10 秒后输出均值）"); return; }
                if (now - _pfWindowMs < 10_000 || _pfFrames <= 0) return;

                long tot = _pfPre + _pfNet + _pfFeat;
                Bootstrap.Log("性能(均值us): 准备=" + (_pfPre / _pfFrames) + " 联机=" + (_pfNet / _pfFrames) +
                              " 功能=" + (_pfFeat / _pfFrames) + " 合计=" + (tot / _pfFrames) + "  帧数=" + _pfFrames);
                _pfPre = _pfNet = _pfFeat = 0;
                _pfFrames = 0;
                _pfWindowMs = now;
            }
            catch { }
        }

    }
}
