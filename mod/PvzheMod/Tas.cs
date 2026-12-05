using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;

namespace PvzheMod
{
    /// <summary>
    /// TAS（仅电脑端）：暂停 / 单帧步进 / 变速 / 帧号 / 帧级命令录制回放。
    ///
    /// 为什么能暂停整个游戏：FrameDriver 的 Tick 挂在 SceneTree.ProcessFrame 上（暂停也照常触发），
    /// 所以本类每帧都能跑；暂停用 SceneTree.Paused（游戏节点默认 Inherit → 全部停住），
    /// 单帧则「解除暂停 → 放过 1 个 ProcessFrame → 立刻再暂停」，等价推进约 1 个物理帧。
    ///
    /// 边界（如实说明）：
    ///   · 变速走 Engine.TimeScale，和「游戏速度」相乘；暂停时 TimeScale 不动（靠 Paused 停）。
    ///   · 存档 = 复用布阵快照（战场单位 + 阳光 + 波次由 BoardSave 覆盖），不含 RNG 内部状态。
    ///   · 录制的是「发进来的指令流」（/cmd、/set 等），不是原始键鼠；回放按帧号重放。
    /// </summary>
    public static class Tas
    {
        const string TAG = "[TAS]";

        /// <summary>仅电脑端开放（手机版同一份 DLL，用系统名判）。</summary>
        public static bool Supported
        {
            get
            {
                try { return OS.GetName() != "Android"; } catch { return false; }
            }
        }

        public static long Frame { get { return _frame; } }
        public static bool Paused { get { return _paused; } }
        public static bool Recording { get { return _recording; } }
        public static bool Replaying { get { return _replaying; } }

        static bool _paused;
        static int _stepLeft;          // >0 = 还要放行几个 ProcessFrame
        static long _frame;
        static SceneTree _tree;

        // 热键边沿检测（F7 单帧 / F8 暂停 / F9 录制 / F10 回放）
        static bool _pF7, _pF8, _pF9, _pF10;

        // 命令流录制：每条 "帧号\t指令"
        static readonly List<string> _rec = new List<string>();
        static bool _recording;
        static bool _replaying;
        static int _replayCursor;

        /// <summary>由 FrameDriver 每帧调用（ProcessFrame，暂停也会触发）。</summary>
        public static void Tick(Node root)
        {
            if (!Supported) return;
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                if (tree == null) return;
                _tree = tree;
                _frame++;

                PollHotkeys(tree);
                ApplyTimeScale();

                // 单帧：放行期间不重复暂停
                if (_stepLeft > 0)
                {
                    if (tree.Paused) tree.Paused = false;
                    _stepLeft--;
                    if (_stepLeft == 0) tree.Paused = true;
                }
                else if (_paused && !tree.Paused)
                {
                    tree.Paused = true;
                }

                if (_replaying) PumpReplay();
            }
            catch (Exception ex) { Bootstrap.Log(TAG + " Tick 异常: " + ex.GetType().Name + ": " + ex.Message); }
        }

        static void ApplyTimeScale()
        {
            float s = ModSettings.TasSpeed;
            if (s < 0.1f) s = 0.1f;
            if (s > 8f) s = 8f;
            float baseSpeed = ModSettings.GameSpeed <= 0f ? 1f : ModSettings.GameSpeed;
            float want = baseSpeed * s;
            if (Math.Abs(Engine.TimeScale - want) > 0.001f) Engine.TimeScale = want;
        }

        static bool KeyEdge(Key k, ref bool prev)
        {
            bool down;
            try { down = Input.IsKeyPressed(k); } catch { down = false; }
            bool edge = down && !prev;
            prev = down;
            return edge;
        }

        static void PollHotkeys(SceneTree tree)
        {
            if (KeyEdge(Key.F8, ref _pF8)) TogglePause();
            if (KeyEdge(Key.F7, ref _pF7)) Step(1);
            if (KeyEdge(Key.F9, ref _pF9)) { if (_recording) StopRecord(); else StartRecord(); }
            if (KeyEdge(Key.F10, ref _pF10)) { if (_replaying) StopReplay(); else StartReplay(); }
        }

        // ---------------- 暂停 / 步进 ----------------
        public static bool TogglePause()
        {
            _paused = !_paused;
            _stepLeft = 0;
            if (_tree != null) _tree.Paused = _paused;
            Bootstrap.Log(TAG + (_paused ? " 已暂停（F7 单帧 / F8 继续）" : " 已继续"));
            return _paused;
        }

        public static void SetPaused(bool on)
        {
            if (_paused != on) TogglePause();
        }

        /// <summary>推进 n 帧（会自动先暂停）。</summary>
        public static void Step(int n)
        {
            if (!Supported) return;
            if (n < 1) n = 1;
            if (n > 600) n = 600;
            _paused = true;
            _stepLeft = n;
            if (_tree != null) _tree.Paused = false;   // 先放行，Tick 里倒数
        }

        // ---------------- 变速 ----------------
        public static void SetSpeed(float s)
        {
            if (s < 0.1f) s = 0.1f;
            if (s > 8f) s = 8f;
            ModSettings.TasSpeed = s;
            try { ModSettings.Save(); } catch { }
        }

        // ---------------- 存档 / 读档（复用布阵快照） ----------------
        public static string SaveSlot(int slot)
        {
            if (slot < 1 || slot > 9) return "err:slot";
            string file = "tas" + slot.ToString(CultureInfo.InvariantCulture);
            string r = RemoteServer.ExecPath("/cmd?name=BoardSave&parts=&nm=" + file);
            Bootstrap.Log(TAG + " 存档槽 " + slot + " → " + r);
            return r;
        }

        public static string LoadSlot(int slot)
        {
            if (slot < 1 || slot > 9) return "err:slot";
            string file = "tas" + slot.ToString(CultureInfo.InvariantCulture);
            string r = RemoteServer.ExecPath("/cmd?name=BoardLoad&file=" + file + "&parts=");
            Bootstrap.Log(TAG + " 读档槽 " + slot + " → " + r);
            return r;
        }

        // ---------------- 命令流录制 / 回放 ----------------
        public static void StartRecord()
        {
            _rec.Clear();
            _recording = true;
            _replaying = false;
            Bootstrap.Log(TAG + " 开始录制（F9 停止）");
        }

        public static void StopRecord()
        {
            _recording = false;
            Bootstrap.Log(TAG + " 录制结束，共 " + _rec.Count + " 条（F10 回放）");
        }

        public static void StartReplay()
        {
            if (_rec.Count == 0) { Bootstrap.Log(TAG + " 没有可回放的录制"); return; }
            _recording = false;
            _replaying = true;
            _replayCursor = 0;
            Bootstrap.Log(TAG + " 开始回放，共 " + _rec.Count + " 条");
        }

        public static void StopReplay()
        {
            _replaying = false;
            Bootstrap.Log(TAG + " 回放停止");
        }

        /// <summary>录制钩子：RemoteServer 处理完一条指令后调用（回放期间不重复录）。</summary>
        public static void NoteCommand(string path)
        {
            if (!Supported || !_recording || _replaying) return;
            if (string.IsNullOrEmpty(path)) return;
            _rec.Add(_frame.ToString(CultureInfo.InvariantCulture) + "\t" + path);
        }

        static void PumpReplay()
        {
            int guard = 0;
            while (_replayCursor < _rec.Count && guard++ < 20)
            {
                string row = _rec[_replayCursor];
                int tab = row.IndexOf('\t');
                if (tab <= 0) { _replayCursor++; continue; }
                long at;
                if (!long.TryParse(row.Substring(0, tab), NumberStyles.Integer, CultureInfo.InvariantCulture, out at)) { _replayCursor++; continue; }
                if (at > _frame) break;
                string path = row.Substring(tab + 1);
                _replayCursor++;
                try { RemoteServer.ExecPath(path); } catch { }
            }
            if (_replayCursor >= _rec.Count)
            {
                _replaying = false;
                Bootstrap.Log(TAG + " 回放结束");
            }
        }

        // ---------------- 状态 ----------------
        public static string StatusText()
        {
            if (!Supported) return "pc-only";
            var sb = new StringBuilder();
            sb.Append("frame=").Append(_frame);
            sb.Append("|paused=").Append(_paused ? "1" : "0");
            sb.Append("|speed=").Append(ModSettings.TasSpeed.ToString("0.0#", CultureInfo.InvariantCulture));
            sb.Append("|rec=").Append(_recording ? "1" : "0").Append('|').Append(_rec.Count);
            sb.Append("|replay=").Append(_replaying ? "1" : "0").Append('|').Append(_replayCursor);
            return sb.ToString();
        }
    }
}
