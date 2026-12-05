using System;
using System.IO;

namespace PvzheMod
{
    
    
    
    
    public static class Bootstrap
    {
        private static string LogPath = @"mod\mod_log.txt";
        private static readonly System.Text.StringBuilder _logBuf = new System.Text.StringBuilder();
        private static int _logCount;
        private static readonly object _logLock = new object();

        
        public static void Log(string msg)
        {
            try
            {
                lock (_logLock)
                {
                    _logBuf.Append(msg).Append("\r\n");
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
                    if (_logBuf.Length == 0) return;
                    
                    File.AppendAllText(LogPath, _logBuf.ToString());
                    _logBuf.Clear();
                    _logCount = 0;
                }
            }
            catch { }
        }

        public static void Init()
        {
            
            ChangeLog.Prime();
            ModSettings.Load();
            Log("===== PvzheMod Init 被调用 ==== Settings已加载");
        }

        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        

        private static readonly System.Collections.Generic.List<string> _swallowOnce =
            new System.Collections.Generic.List<string>();

        
        public static void LogSwallowed(string tag, Exception ex)
        {
            try
            {
                lock (_logLock)
                {
                    if (_swallowOnce.Contains(tag)) return;
                    if (_swallowOnce.Count >= 300) return;   
                    _swallowOnce.Add(tag);
                }
                Log("[吞掉] " + tag + ": " + (ex == null ? "<null>" : ex.Message));
                Log("[吞掉] st: " + (ex == null ? "" : ex.StackTrace));
            }
            catch { }
        }

        
        private static string FirstStackFrame(string st)
        {
            try
            {
                int i = st.IndexOf("\n");
                if (i < 0 || i + 1 >= st.Length) return st;
                var rest = st.Substring(i + 1);
                int j = rest.IndexOf("\n");
                var line = (j < 0 ? rest : rest.Substring(0, j)).Trim();
                if (line.Length > 160) line = line.Substring(0, 160);
                return line;
            }
            catch { return "<st>"; }
        }
    }
}
