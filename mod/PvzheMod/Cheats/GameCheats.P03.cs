using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ================= 加载界面卡顿修复（patcher 注入点）=================
        // ★ 此方法必须存在且为 public static 无参：
        //   patcher 把它的调用插到 ResourceManager.LoadBuiltInRoot 开头，每 8 个资源强制绘制一帧。
        //   加载内置资源是全主线程同步的，一次 GD.Load 大量资源会占满主循环、界面完全不刷新
        //   （表现就是「每次加载资源都要好久，像卡死」）。
        //   ⚠️ 曾经因为重构时误删此方法，导致注入静默失败、加载界面不再刷新 —— 不要删。
        //   ⚙️ 帧率/开销权衡：加载时主循环被同步 GD.Load 占满，完全不渲染，只能靠 ForceDraw 手动出一帧，
        //   所以【加载期间的帧率 = 本方法的触发频率】。实测 1600 资源 ÷ 间隔8 ≈ 200 帧 ÷ 26 秒 ≈ 7.7 FPS
        //   （用户反馈「刚加载时只有几帧」就是这个）。间隔改小→帧率高但每帧同步绘制有开销→加载变慢。
        //   内部会统计累计开销并打日志，后续调参看日志里的 avgMs 再定。
        static int _forceDrawCounter;
        static long _fdCount, _fdTicks;
        static long _fdLastReportTick = -1;
        const int ForceDrawInterval = 32;  // 每 N 个资源强制绘制一帧★★ 实测调参结论（2026-09-13）★★
        //   单次 RenderingServer.ForceDraw() = 14.4ms（同步等 GPU，约等于一帧）！实测：
        //     间隔4  → 440次 → 额外 6.3s（fullWallMs 26.3→31.4s）
        //     间隔8  → 220次 → 额外 3.2s（7.7 FPS）
        //     间隔16 → 110次 → 额外 1.6s（约 4 FPS）← 当前【用户选择速度优先】
        //   即【加载帧率与加载速度直接冲突】。用户明确「只要速度快」——
        //   且加载界面已有准确文案（RegisterLoadingTranslations），低帧率也不会被当成卡死。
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
                // 每 40 次报一次（加载期间约 10 条），便于评估开销
                if (_fdCount % 40 == 0)
                {
                    long now = System.Diagnostics.Stopwatch.GetTimestamp();
                    // 只在距上次报告超过 300ms 时打，避免日志本身拖慢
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
