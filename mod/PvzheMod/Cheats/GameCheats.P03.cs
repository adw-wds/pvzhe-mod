using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        
        
        
        
        
        
        
        
        static int _forceDrawCounter;
        static long _fdCount, _fdTicks;
        static long _fdLastReportTick = -1;
        const int ForceDrawInterval = 32;  
        
        
        
        
        
        
        public static void ForceDrawThrottled()
        {
            try
            {
                if (++_forceDrawCounter % ForceDrawInterval != 0) return;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                try { RenderingServer.ForceDraw(); } catch { }
                long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
                _fdTicks += dt;
                _fdCount++;
                
                if (_fdCount % 40 == 0)
                {
                    long now = System.Diagnostics.Stopwatch.GetTimestamp();
                    
                    if (_fdLastReportTick < 0 || (now - _fdLastReportTick) * 1000 / System.Diagnostics.Stopwatch.Frequency > 300)
                    {
                        _fdLastReportTick = now;
                        double avgMs = _fdTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / _fdCount;
                        Bootstrap.Log("[加载绘制] 次数=" + _fdCount + " 平均单次=" + avgMs.ToString("F2") + "ms 累计=" +
                            (_fdTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("F0") + "ms");
                    }
                }
            }
            catch { }
        }

    }
}
