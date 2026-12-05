




















using Godot;
using System;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        static bool _perfBoostOn;

        
        public static string PerfBoost(bool on)
        {
            var sb = new System.Text.StringBuilder();
            _perfBoostOn = on;

            var vp = GetRootViewport();

            
            try
            {
                if (vp != null)
                {
                    try
                    {
                        vp.Msaa2D = on ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X;
                        sb.Append("渲染: MSAA2D=").Append(vp.Msaa2D).Append("  ");
                    }
                    catch (Exception e) { sb.Append("MSAA2D 设置失败(").Append(e.Message).Append(")  "); }

                    try
                    {
                        vp.ScreenSpaceAA = on ? Viewport.ScreenSpaceAAEnum.Disabled : Viewport.ScreenSpaceAAEnum.Fxaa;
                        sb.Append("ScreenSpaceAA=").Append(vp.ScreenSpaceAA).Append("  ");
                    }
                    catch (Exception e) { sb.Append("SSAA 设置失败(").Append(e.Message).Append(")  "); }

                    try { vp.UseDebanding = !on; sb.Append("Debanding=").Append(vp.UseDebanding); }
                    catch { }
                    sb.Append('\n');
                }
                else sb.Append("渲染: 拿不到 Viewport（可能还没起场景）\n");
            }
            catch (Exception e) { sb.Append("渲染: ").Append(e.Message).Append('\n'); }

            
            
            
            
            
            
            
            try
            {
                sb.Append("调度: 未改动（帧率上限 ").Append(Engine.MaxFps <= 0 ? "无" : Engine.MaxFps.ToString())
                  .Append("，物理tick ").Append(Engine.PhysicsTicksPerSecond)
                  .Append("，垂直同步/低功耗不碰）").Append('\n');
            }
            catch (Exception e) { sb.Append("调度: ").Append(e.Message).Append('\n'); }

            
            
            
            
            try
            {
                int n = AudioServer.BusCount;
                for (int i = 0; i < n; i++)
                {
                    try { AudioServer.SetBusBypassEffects(i, on); } catch { }
                }
                sb.Append("音频: ").Append(n).Append(" 条总线的效果器旁路=").Append(on).Append('\n');
            }
            catch (Exception e) { sb.Append("音频: ").Append(e.Message).Append('\n'); }

            
            
            
            
            

            
            sb.Append(RenderThreadReport());
            
            
            
            
            
            Bootstrap.Log("性能优化: " + (on ? "开" : "关") + " | " + sb.ToString().Replace('\n', ' ').Replace('\r', ' '));
            return sb.ToString();
        }

        
        static Viewport GetRootViewport()
        {
            try
            {
                var tree = Engine.GetMainLoop() as SceneTree;
                return tree != null ? tree.Root.GetViewport() : null;
            }
            catch { return null; }
        }

        
        
        
        public static string GcOnce()
        {
            try
            {
                long before = GC.GetTotalMemory(false);
                
                
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                long after = GC.GetTotalMemory(false);
                long freedKb = (before - after) / 1024;
                string s = "资源: GC 回收 " + freedKb + " KB（" + (before / 1024) + " -> " + (after / 1024) + " KB）\n";
                return s;
            }
            catch (Exception e) { return "资源: " + e.Message + "\n"; }
        }

        
        public static string RenderThreadReport()
        {
            try
            {
                var v = ProjectSettings.GetSetting("rendering/driver/threads/thread_model");
                
                
                int mode = v.AsInt32();
                string name = mode == 0 ? "Single-Safe" : mode == 1 ? "Single-Unsafe"
                            : mode == 2 ? "Multi-Threaded" : ("未知(" + mode + ")");
                return "渲染线程: " + name
                     + "\n  （该项是启动期项目设置，运行时改不了。要换请改 project.godot 的"
                     + " rendering/driver/threads/thread_model = 2）\n";
            }
            catch (Exception e) { return "渲染线程: 读取失败(" + e.Message + ")\n"; }
        }

        
        
        public static void PerfTick(Node root, bool loading)
        {
            
            
            
            if (ModSettings.PerfBoost != _perfBoostOn)
            {
                try { PerfBoost(ModSettings.PerfBoost); } catch { }
            }
            
            
            
        }

        
        public static string PerfReport()
        {
            try
            {
                double fps = Performance.GetMonitor(Performance.Monitor.TimeFps);
                double proc = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
                double phys = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0;
                long mem = GC.GetTotalMemory(false);
                int nodes = 0;
                try { nodes = (int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount); } catch { }
                int drawCalls = 0;
                try { drawCalls = (int)Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame); } catch { }

                var sb = new System.Text.StringBuilder();
                sb.Append("FPS ").Append(fps.ToString("F0"));
                sb.Append("  主线程 ").Append(proc.ToString("F1")).Append("ms");
                sb.Append("  物理 ").Append(phys.ToString("F1")).Append("ms");
                sb.Append("  节点 ").Append(nodes);
                sb.Append("  绘制 ").Append(drawCalls);
                sb.Append("  托管内存 ").Append(mem / 1024 / 1024).Append(" MB");
                sb.Append("  性能优化=").Append(_perfBoostOn ? "开" : "关");

                
                
                
                int interval = _bfLoopLast > 20000 ? 30
                             : _bfLoopLast > 8000  ? 12
                             : _bfLoopLast > 3000  ? 6 : 2;
                sb.Append("\n活动子弹 ").Append(_bfLoopLast).Append(" 颗  MOD子弹处理间隔 ").Append(interval).Append(" 帧");
                sb.Append("  帧率上限 ").Append(Engine.MaxFps <= 0 ? "无(不限)" : Engine.MaxFps.ToString());
                sb.Append("  物理tick ").Append(Engine.PhysicsTicksPerSecond);
                try { sb.Append("  低功耗 ").Append(OS.LowProcessorUsageMode ? "开" : "关"); } catch { }
                try
                {
                    var rvp = GetRootViewport();
                    sb.Append("  MSAA ").Append(rvp != null ? rvp.Msaa2D.ToString() : "-");
                }
                catch { }
                return sb.ToString();
            }
            catch (Exception e) { return "读取失败: " + e.Message; }
        }
    }
}
