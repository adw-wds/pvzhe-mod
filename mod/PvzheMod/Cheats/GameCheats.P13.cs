using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===================== E 组：时停 =====================
        static bool _timeStopOn;
        static float _timeStopPrevScale = 1f;

        /// <summary>是否手机版（Android/iOS）。时停快捷键只在 PC 版绑定。</summary>
        public static bool IsMobilePlatform()
        {
            try { string n = OS.GetName(); return n == "Android" || n == "iOS"; }
            catch { return false; }
        }

        public static bool IsTimeStopOn() { return _timeStopOn; }

        /// <summary>时停开关：把 Engine.TimeScale 压到极小值。
        ///
        /// ★ 为什么是 0.0001 而不是 0：TimeScale=0 会让 Godot 派发的 delta 变成 0，
        ///   游戏里任何对 delta 做倒数/归一化/除法的地方都会除零（表现为报错刷屏、波次计时器
        ///   直接卡死），而且画面会彻底静止到连 MOD 面板都点不动。0.0001 视觉上等同静止，
        ///   但不会触发除零，也不会把 UI 的输入处理一起冻住。
        /// ★ 为什么不每帧强写：游戏侧只有 CommandManager「速度」页的滑块会写 Engine.TimeScale，
        ///   而且只在拖动时写一次、不是每帧写。所以这里设一次就够；每帧强写反而会盖掉
        ///   其它依赖时间倍率的机制（联机同步、GameSpeed 滑块等）。
        /// ★ 记录原倍率再恢复：时停期间用户可能同时拖了速度滑块，这里只还原我们自己改的那一次。</summary>
        public static void SetTimeStop(bool on)
        {
            try
            {
                if (on == _timeStopOn) return;
                if (on)
                {
                    _timeStopPrevScale = (float)Engine.TimeScale;
                    // 已经处于时停状态（倍率极小）时不要把 0.0001 记成"原倍率"，否则永远恢复不回来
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

        /// <summary>每帧检查时停快捷键：PC 版按住 Shift 即停、松开自动恢复（按住式不用记状态）。
        /// 手机版直接不绑定 —— 触屏没有 Shift，而且"按住才生效"这种操作会和拖拽种卡、
        /// 多点触控缩放冲突，误触率极高。</summary>
        static void TickTimeStop()
        {
            try
            {
                if (!ModSettings.TimeStopKeyEnabled) { if (_timeStopOn) SetTimeStop(false); return; }
                if (IsMobilePlatform())
                {
                    if (_timeStopOn) SetTimeStop(false);   // 防跨平台存档带过来的残留状态
                    return;
                }
                bool hold = Input.IsKeyPressed(Key.Shift);
                if (hold != _timeStopOn) SetTimeStop(hold);
            }
            catch { }
        }

    }
}
