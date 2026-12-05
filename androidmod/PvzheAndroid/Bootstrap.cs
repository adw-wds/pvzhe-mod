using System;
using System.IO;

namespace PvzheMod
{
    
    
    
    
    public static class Bootstrap
    {
        private static string _logPath;   
        private static readonly System.Text.StringBuilder _logBuf = new System.Text.StringBuilder();
        private static int _logCount;
        private static readonly object _logLock = new object();

        
        public static void Log(string msg)
        {
            try
            {
                if (_logPath == null)
                {
                    string dir = null;
                    try { dir = Godot.OS.GetUserDataDir(); } catch { }
                    if (string.IsNullOrEmpty(dir)) dir = @"CHANGE_ME_PROJECT_DIR\mod";
                    _logPath = dir + "/mod_log.txt";
                }
                lock (_logLock)
                {
                    _logBuf.Append(msg).Append("\r\n");
                    
                    
                    try { Godot.GD.Print("[PvzheMod] " + msg); } catch { }
                    if (++_logCount >= 50 || _logBuf.Length >= 4096) FlushLog();
                }
            }
            catch { }
        }

        
        public static void FlushLog()
        {
            try
            {
                lock (_logLock)
                {
                    if (_logPath == null || _logBuf.Length == 0) return;
                    File.AppendAllText(_logPath, _logBuf.ToString());
                    _logBuf.Clear();
                    _logCount = 0;
                }
            }
            catch { }
        }

        public static void Init()
        {
            ModSettings.Load();
            Log("===== PvzheMod Init 被调用 ==== Settings已加载");
        }
    }
}
