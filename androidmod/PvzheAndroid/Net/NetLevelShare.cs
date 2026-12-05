using System;
using Godot;
using PvzheMod;



















public static class NetLevelShare
{
    
    const int RepeatMs = 1200;
    
    const int RepeatTimes = 6;
    
    const int WaitTimeoutMs = 20000;
    
    const int AskMs = 2000;
    
    const int MaxTextLen = 60000;

    
    static string _pushKey = "";
    static string _pushText = "";
    static int _pushSent;
    static int _lastPushMs;

    
    static string _waitKey = "";
    static int _waitSinceMs;
    
    static int _askLastMs;
    static int _askCount;
    
    static bool _timeoutNotified;

    public static int SentFiles, RecvFiles;

    public static void Reset()
    {
        _pushKey = "";
        _pushText = "";
        _pushSent = 0;
        _lastPushMs = 0;
        _waitKey = "";
        _waitSinceMs = 0;
        _askLastMs = 0;
        _askCount = 0;
        _timeoutNotified = false;
    }

    
    public static bool IsWaiting { get { return _waitKey.Length > 0; } }

    public static string Describe()
    {
        return "关卡文件: 发出=" + SentFiles + " 收到=" + RecvFiles +
               (IsWaiting ? "（等待 " + _waitKey + "）" : "");
    }

    

    
    public static void StartPush(string key)
    {
        _pushKey = "";
        _pushText = "";
        _pushSent = 0;
        _lastPushMs = 0;
        try
        {
            if (string.IsNullOrEmpty(key)) return;
            if (GameCheats.NetUserLevelDir(key).Length == 0) return;    
            string txt = GameCheats.NetReadUserLevelFile(key);
            if (string.IsNullOrEmpty(txt)) { NetLog.Warn("关卡文件: 本机读不到 " + key + "，无法推送给客机"); return; }
            if (txt.Length > MaxTextLen) { NetLog.Warn("关卡文件: " + key + " 太大（" + txt.Length + " 字符），跳过"); return; }
            _pushKey = key;
            _pushText = txt;
            NetLog.Info("关卡文件: 准备推送 " + key + "（" + txt.Length + " 字符，" + RepeatTimes + " 次）");
        }
        catch { }
    }

    

    
    
    public static bool BeginWait(string key)
    {
        try
        {
            
            
            if (string.IsNullOrEmpty(key))
            {
                NetLog.Warn("关卡文件: BeginWait 跳过 —— key 为空");
                return false;
            }
            if (GameCheats.NetUserLevelDir(key).Length == 0)
            {
                NetLog.Warn("关卡文件: BeginWait 跳过 —— NetUserLevelDir(\"" + key + "\") 为空（判定成不是 user:// 关卡）");
                return false;
            }
            if (GameCheats.NetHasUserLevelFile(key))
            {
                NetLog.Info("关卡文件: BeginWait 跳过 —— 本地已有 " + key + "，不用等房主");
                return false;
            }
            if (_waitKey == key) return true;                                
            _waitKey = key;
            _waitSinceMs = NowMs();
            NetLog.Info("关卡文件: 本地缺少 " + key + "，等房主推送");
            return true;
        }
        catch { return false; }
    }

    

    
    public static void Tick()
    {
        try
        {
            if (!NetSession.InRoom || NetSession.State == NetState.Offline || !NetSession.Started) return;
            int now = NowMs();

            
            if (NetSession.IsHost)
            {
                if (_pushKey.Length == 0) return;
                if (_pushSent >= RepeatTimes) { _pushKey = ""; _pushText = ""; return; }
                if (_lastPushMs != 0 && now - _lastPushMs < RepeatMs) return;
                
                if (!Send(_pushKey, _pushText)) return;
                _lastPushMs = now;
                _pushSent++;
                return;
            }

            
            
            
            
            if (_waitKey.Length == 0)
            {
                string bk = NetBattle.LevelKey ?? "";
                if (bk.Length > 0
                    && GameCheats.NetUserLevelDir(bk).Length > 0
                    && !GameCheats.NetHasUserLevelFile(bk))
                {
                    if (_askCount == 0 || now - _askLastMs >= AskMs)
                    {
                        _askLastMs = now;
                        _askCount++;
                        AskHost(bk);
                        if (_askCount <= 3)
                            NetLog.Info("关卡文件: 本机缺 " + bk + "，向房主索要（第 " + _askCount + " 次）");
                    }
                    _waitKey = bk;          
                    _waitSinceMs = now;
                    _timeoutNotified = false;
                }
                return;
            }
            if (GameCheats.NetHasUserLevelFile(_waitKey))
            {
                string k = _waitKey;
                _waitKey = "";
                _askCount = 0;
                NetLog.Info("关卡文件: 已收到 " + k + "，开始跟随进关");
                NetSession.PostNotice("已收到房主的关卡文件，正在进入…");
                NetBattle.EnterFollowedLevel(k);
            }
            else if (now - _waitSinceMs > WaitTimeoutMs)
            {
                
                _waitSinceMs = now;
                if (!_timeoutNotified)
                {
                    _timeoutNotified = true;
                    NetLog.Warn("关卡文件: 等 " + _waitKey + " 超时，继续重试");
                    NetSession.PostNotice("还在等待房主的关卡文件…");
                }
                AskHost(_waitKey);          
            }
        }
        catch { }
    }

    static int NowMs()
    {
        return (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
    }

    static bool Send(string key, string text)
    {
        if (!NetBudget.TryTake()) return false;
        try
        {
            var w = new BitWriter();
            w.WriteByte(NetProto.SyncLevelFile);
            w.WriteStr(key);
            w.WriteStr(text);
            NetSession.SendSync(w.ToArray());
            SentFiles++;
            return true;
        }
        catch { return true; }
    }

    
    static void AskHost(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        if (!NetSession.InRoom || NetSession.IsHost) return;
        if (!NetBudget.TryTake()) return;
        try
        {
            var w = new BitWriter();
            w.WriteByte(NetProto.SyncLevelAsk);
            w.WriteStr(key);
            NetSession.SendSync(w.ToArray());
        }
        catch { }
    }

    
    public static void OnRemoteAsk(BitReader r)
    {
        try
        {
            if (!NetSession.IsHost) return;
            string key = r.ReadStr();
            if (string.IsNullOrEmpty(key)) return;
            if (GameCheats.NetUserLevelDir(key).Length == 0) return;
            NetLog.Info("关卡文件: 客机索要 " + key + "，重新推送");
            StartPush(key);
        }
        catch { }
    }

    
    public static void OnRemote(BitReader r)
    {
        try
        {
            if (NetSession.IsHost) return;              
            string key = r.ReadStr();
            string text = r.ReadStr();
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(text)) return;
            if (text.Length > MaxTextLen) return;
            
            if (GameCheats.NetUserLevelDir(key).Length == 0) { NetLog.Warn("关卡文件: 拒绝未知 key " + key); return; }
            if (!GameCheats.NetWriteUserLevelFile(key, text)) { NetLog.Warn("关卡文件: 写入失败 " + key); return; }
            RecvFiles++;
            NetLog.Info("关卡文件: 已写入 " + key + "（" + text.Length + " 字符）");
        }
        catch { }
    }
}
