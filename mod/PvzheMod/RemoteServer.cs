using Godot;
using System;
using System.Text;
using System.Globalization;
using System.Reflection;

namespace PvzheMod
{
    
    
    
    
    
    
    
    
    
    public static class RemoteServer
    {
        
        static readonly int PORT = ResolvePort();

        static int ResolvePort()
        {
            try
            {
                string s = System.Environment.GetEnvironmentVariable("PVZHE_PORT");
                int p;
                if (!string.IsNullOrEmpty(s) && int.TryParse(s, out p) && p > 0 && p < 65536) return p;
            }
            catch { }
            return 28999;
        }

        static TcpServer _server;
        static StreamPeerTcp _client;
        static ulong _clientSinceMs;
        
        
        const ulong ClientTimeoutMs = 4000;
        static readonly StringBuilder _req = new StringBuilder();

        public static bool Started { get; private set; }

        
        static readonly System.Collections.Generic.List<string> _netChat = new System.Collections.Generic.List<string>();
        static bool _chatHooked;

        
        public static void Start()
        {
            if (Started) return;
            _server = new TcpServer();
            Error err = _server.Listen((ushort)PORT, "127.0.0.1");
            Started = (err == Error.Ok);
            Bootstrap.Log("外置修改器: 监听 127.0.0.1:" + PORT + " -> " + err);
            HookChat();
        }

        static void HookChat()
        {
            if (_chatHooked) return;
            _chatHooked = true;
            try
            {
                NetSession.OnChat += s =>
                {
                    try
                    {
                        _netChat.Add(s ?? "");
                        if (_netChat.Count > 20) _netChat.RemoveAt(0);
                    }
                    catch { }
                };
            }
            catch { }
        }

        
        public static void Poll()
        {
            if (!Started || _server == null) return;
            try
            {
                if (_client == null)
                {
                    StreamPeerTcp c = _server.TakeConnection();
                    if (c == null) return;
                    _client = c;
                    _clientSinceMs = Time.GetTicksMsec();
                    _req.Clear();
                }
                
                if (Time.GetTicksMsec() - _clientSinceMs > ClientTimeoutMs)
                {
                    Bootstrap.Log("外置修改器: 连接超时丢弃（请求不完整）");
                    try { _client.DisconnectFromHost(); } catch { }
                    _client = null;
                    _req.Clear();
                    return;
                }
                _client.Poll();
                if (_client.GetStatus() != StreamPeerSocket.Status.Connected)
                {
                    if (_client.GetStatus() == StreamPeerSocket.Status.Error || _client.GetStatus() == StreamPeerSocket.Status.None)
                    {
                        try { _client.DisconnectFromHost(); } catch { }
                        _client = null;
                    }
                    return;   
                }
                int avail = _client.GetAvailableBytes();
                while (avail > 0)
                {
                    var arr = _client.GetData(Math.Min(avail, 4096));
                    if (arr == null || arr.Count < 2) break;
                    if (arr[0].AsInt64() != (long)Error.Ok) break;
                    byte[] data = arr[1].AsByteArray();
                    if (data == null) break;
                    _req.Append(Encoding.UTF8.GetString(data));
                    avail = _client.GetAvailableBytes();
                }
                string s = _req.ToString();
                int idx = s.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (idx < 0) idx = s.IndexOf("\n\n", StringComparison.Ordinal);
                if (idx < 0) return;   
                string line = s.Substring(0, idx).Trim();
                _req.Clear();
                string body = Handle(line);
                byte[] resp = Encoding.UTF8.GetBytes(
                    "HTTP/1.1 200 OK\r\nContent-Type: text/plain; charset=utf-8\r\nConnection: close\r\n\r\n" + body);
                _client.PutData(resp);
                
                
                _client.DisconnectFromHost();
                _client = null;
            }
            catch (Exception ex)
            {
                Bootstrap.Log("外置修改器: Poll 异常 " + ex.Message);
                
                try { _client?.DisconnectFromHost(); } catch { }
                _client = null;
                _req.Clear();
            }
        }

        
        static string LevelListText(string type)
        {
            try
            {
                if (string.IsNullOrEmpty(type)) type = "adv";
                var list = GameCheats.ListLevels(type);
                string s = "type=" + type + "|count=" + list.Count + "|error=" + NetOneLine(NetSession.LastError);
                for (int i = 0; i < list.Count; i++)
                {
                    var it = list[i];
                    s += "\nlv=" + NetOneLine(it[0]) + "|" + NetOneLine(it[1]) + "|" + NetOneLine(it.Length > 2 ? it[2] : "");
                }
                return s;
            }
            catch (Exception ex) { return "err:" + ex.Message; }
        }

        
        static string NetNamesText()
        {
            try
            {
                string diag;
                string final = GameCheats.NetGetSaveNameEx(out diag);
                return "final=" + NetOneLine(final)
                    + "\nmy=" + NetOneLine(NetSession.MyNick)
                    + "\ndiag=" + NetOneLine(diag);
            }
            catch (Exception ex) { return "err:" + ex.Message; }
        }

        
        
        static string RoomListText()
        {
            try
            {
                string s = "state=" + NetSession.State
                    + "|count=" + NetSession.RoomList.Count
                    + "|inRoom=" + (NetSession.InRoom ? 1 : 0)
                    + "|auth=" + (NetSession.Authenticated ? 1 : 0)
                    + "|region=" + CurrentRegionName()
                    + "|error=" + NetOneLine(NetSession.LastError);

                for (int i = 0; i < NetSession.RoomList.Count; i++)
                {
                    var r = NetSession.RoomList[i];
                    s += "\nroom=" + (r.Code ?? "")
                       + "," + (int)r.Players
                       + "," + (int)r.Max
                       + "," + (r.Started ? 1 : 0)
                       + "," + (r.NeedPass ? 1 : 0)
                       + "," + (r.TtlMinutesLeft == RoomListCodec.TtlUnlimited ? -1 : (int)r.TtlMinutesLeft)
                       + "," + (r.AllowCheats ? 1 : 0)
                       + "," + NetOneLine(r.HostNick);
                }
                return s;
            }
            catch (Exception ex) { return "err:" + ex.Message; }
        }

        
        static string NetOneLine(string s)
        {
            return (s ?? "").Replace("\r", " ").Replace("\n", " ").Replace("|", "/").Replace(",", " / ").Trim();
        }

        
        static RoomSettings BuildNetSettings(System.Collections.Generic.Dictionary<string, string> qs)
        {
            var cur = NetSession.Settings ?? new RoomSettings();
            var s = cur.Clone();
            string v;
            int iv;
            if (qs.TryGetValue("max", out v) && int.TryParse(v, out iv)) s.MaxPlayers = ClampByte(iv, 2, NetConstants.MaxPlayers);
            if (qs.TryGetValue("ttl", out v) && int.TryParse(v, out iv)) s.TtlMinutes = ClampByte(iv, 0, 240);
            if (qs.TryGetValue("allowCheats", out v)) s.AllowCheats = (v == "1" || v == "true");
            
            
            s.AllowCheats = false;
            if (qs.TryGetValue("late", out v)) s.AllowLateJoin = (v == "1" || v == "true");
            
            if (qs.TryGetValue("battle", out v)) s.BattleMode = (v == "1" || v == "true");
            if (qs.TryGetValue("balance", out v)) s.BalanceTeams = (v == "1" || v == "true");
            
            
            string pv;
            if (qs.TryGetValue("password", out pv) || qs.TryGetValue("pass", out pv)) s.Password = pv ?? "";
            if (qs.TryGetValue("mask", out v) && !string.IsNullOrEmpty(v))
            {
                
                string hv = v.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? v.Substring(2) : v;
                long m = 0;
                bool ok = hv.Length > 0 && hv.Length <= 8;
                for (int i = 0; ok && i < hv.Length; i++)
                {
                    int d = HexVal(hv[i]);
                    if (d < 0) { ok = false; break; }
                    m = (m << 4) | (uint)d;
                }
                if (ok) s.CheatMask = (uint)m;
            }
            return s;
        }

        
        
        static string HexU32(uint v)
        {
            const string hex = "0123456789ABCDEF";
            string s = "";
            for (int i = 28; i >= 0; i -= 4) s += hex[(int)((v >> i) & 0xF)];
            return s;
        }

        static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        
        static byte ClampByte(int v, int min, int max)
        {
            if (v < min) v = min;
            if (v > max) v = max;
            return (byte)v;
        }

        
        
        static string NetStatusText()
        {
            try
            {
                var st = NetSession.Settings ?? new RoomSettings();
                
                string s = "state=" + NetSession.State
                    + "|channel=" + NetSession.ChannelName()
                    + "|role=" + (NetSession.IsHost ? "房主" : (NetSession.State == NetState.Offline ? "-" : "客机"))
                    + "|room=" + (NetSession.RoomCode ?? "")
                    + "|myId=" + (int)NetSession.MyPlayerId
                    + "|myname=" + NetOneLine(NetSession.MyNick)
                    + "|savename=" + NetOneLine(GameCheats.NetGetSaveName())
                    + "|count=" + NetSession.PeerCount
                    + "|max=" + (int)st.MaxPlayers
                    + "|auth=" + (NetSession.Authenticated ? 1 : 0)
                    + "|started=" + (NetSession.Started ? 1 : 0)
                    + "|battleId=" + (int)NetSession.BattleId
                    + "|level=" + NetOneLine(NetSession.HostLevelKey)
                    + "|levelkey=" + NetOneLine(NetSession.LevelOverrideKey)
                    + "|levelname=" + NetOneLine(NetSession.LevelOverrideName)
                    + "|ttl=" + NetSession.TtlMinutesLeft
                    + "|allowCheats=" + (st.AllowCheats ? 1 : 0)
                    + "|late=" + (st.AllowLateJoin ? 1 : 0)
                    + "|mask=0x" + HexU32(st.CheatMask)
                    + "|haspass=" + (string.IsNullOrEmpty(st.Password) ? "0" : "1")
                    + "|inRoom=" + (NetSession.InRoom ? 1 : 0)
                    
                    + "|battleMode=" + (NetSession.IsBattleMode ? 1 : 0)
                    + "|balance=" + (NetSession.IsBalanceTeams ? 1 : 0)
                    + "|myFaction=" + (int)NetSession.MyFaction
                    + "|plantCount=" + NetSession.CountFaction(NetFaction.Plant)
                    + "|zombieCount=" + NetSession.CountFaction(NetFaction.Zombie)
                    
                    + "|" + NetPvp.Describe()
                    + "|region=" + CurrentRegionName()
                    + "|regions=" + RegionListText()
                    + "|server=" + (NetSession.RelayAddr ?? "")
                    + "|ping=" + NetSession.PingMs
                    
                    + "|live=" + NetSession.LiveCount
                    + "|today=" + NetSession.TodayCount
                    + "|roomfp=" + NetOneLine(NetSession.RoomKeyFingerprint)
                    + "|e2e=" + (NetSession.E2eReady ? 1 : 0)
                    + "|notice=" + NetOneLine(NetSession.LastNotice)
                    + "|error=" + NetOneLine(NetSession.LastError);

                string peers = "";
                for (int i = 0; i < NetSession.Players.Count; i++)
                {
                    var p = NetSession.Players[i];
                    if (i > 0) peers += ";";
                    peers += (int)p.Id + "," + (int)p.Color + "," + (p.IsHost ? 1 : 0) + "," + NetOneLine(p.Nick);
                }

                string chat = "";
                for (int i = 0; i < _netChat.Count; i++)
                {
                    if (i > 0) chat += "\u001f";
                    chat += NetOneLine(_netChat[i]);
                }

                return s + "\npeers=" + peers + "\nbattle=" + NetOneLine(NetBattle.Describe()) + "\nchat=" + chat;
            }
            catch (Exception ex) { return "err:" + ex.Message; }
        }

        
        

        
        static string ResolveRegion(string nameOrAddr)
        {
            if (string.IsNullOrEmpty(nameOrAddr)) return NetSession.RelayAddr;
            string s = nameOrAddr.Trim();
            for (int i = 0; i < NetSession.RegionNames.Length; i++)
                if (NetSession.RegionNames[i] == s) return NetSession.RegionAddrs[i];
            return s;
        }

        
        static string CurrentRegionName() { return NetSession.CurrentRegionName(); }

        
        static string RegionListText() { return NetSession.RegionListText(); }

        static string _curCmd = "";

        
        internal static string ExecPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "err:empty";
            return Handle("GET " + path + " HTTP/1.1");
        }

        static string Handle(string line)
        {
            try
            {
                string[] parts = line.Split(' ');
                string path = (parts.Length >= 2) ? parts[1] : "/";
                
                if (path.StartsWith("/cmd") || path.StartsWith("/set") || path.StartsWith("/spawn")) Tas.NoteCommand(path);
                if (path.StartsWith("/ping")) return "ok";
                if (path.StartsWith("/status")) return BuildStatusBody();
                if (path.StartsWith("/get")) return BuildGetBody();
                
                if (path.StartsWith("/events"))
                {
                    var qe = ParseQuery(path);
                    string since; qe.TryGetValue("since", out since);
                    int n; int.TryParse(since, out n);
                    return ChangeLog.BuildEventsBody(n);
                }
                if (path.StartsWith("/cmd"))
                {
                    var qs = ParseQuery(path);
                    string name;
                    qs.TryGetValue("name", out name);
                    _curCmd = name ?? "";
                    if (name == "OpenConsole") { GameCheats.ToggleConsoleIfIdle(); return "ok"; }
                    if (name == "OpenProjectPanel") { CustomProjectPanel.Toggle(); return "ok"; }
                    if (name == "SaveSettings") { ModSettings.Save(); return "ok"; }
            if (name == "StartIconExport") { GameCheats.StartIconExport(); return "ok"; }
                    if (name == "ApplyEnginePerf") { GameCheats.ApplyEnginePerfNow(); return "ok"; }
                    
                    if (name == "PerfBoost")
                    {
                        string want; qs.TryGetValue("on", out want);
                        bool on = !(want == "0" || want == "false" || want == "off");
                        return GameCheats.PerfBoost(on);
                    }
                    
                    if (name == "PerfReport") { return GameCheats.PerfReport(); }
                    
                    
                    if (name == "PerfGc") { return GameCheats.GcOnce(); }
                    if (name == "RenderThreadReport") { return GameCheats.RenderThreadReport(); }
                    if (name == "LaunchMowers") { GameCheats.LaunchAllMowers(); return "ok"; }
                    if (name == "RestoreMowers") { GameCheats.RestoreAllMowers(); return "ok"; }
                    if (name == "InstantWinAll") { GameCheats.InstantWinAll(); return "ok"; }
                    if (name == "CompleteAllLevels") { GameCheats.CompleteAllLevels(); return "ok"; }
                    if (name == "CompleteAllDailyLevels") { int n = GameCheats.CompleteAllDailyLevels(); return n + ""; }
                    
                    
                    
                    if (name == "BoardList") return GameCheats.BoardListJson();
                    if (name == "BoardSave")
                    {
                        
                        
                        string nm; string pt;
                        qs.TryGetValue("nm", out nm); qs.TryGetValue("parts", out pt);
                        return GameCheats.BoardSave(MainRoot(), nm, pt);
                    }
                    if (name == "BoardLoad")
                    {
                        string bf; string pt;
                        qs.TryGetValue("file", out bf); qs.TryGetValue("parts", out pt);
                        if (string.IsNullOrEmpty(bf)) return "err:no-file";
                        return GameCheats.BoardLoad(MainRoot(), bf, pt);
                    }
                    if (name == "BoardDelete")
                    {
                        string bf; qs.TryGetValue("file", out bf);
                        if (string.IsNullOrEmpty(bf)) return "err:no-file";
                        return GameCheats.BoardDelete(bf);
                    }
                    if (name == "BoardExport")
                    {
                        string bf; qs.TryGetValue("file", out bf);
                        if (string.IsNullOrEmpty(bf)) return "err:no-file";
                        return GameCheats.BoardExport(bf);
                    }
                    if (name == "BoardLibraryDir") return GameCheats.BoardLibraryDir();
                    
                    if (name.StartsWith("Slot"))
                    {
                        if (name == "SlotStatus") return Slot.StatusText();
                        if (name == "SlotPool")
                        {
                            string pv; qs.TryGetValue("v", out pv);
                            Slot.SetPool(pv ?? "");
                            return "ok:" + Slot.PoolCount;
                        }
                        if (name == "SlotSun")
                        {
                            string amin, amax; qs.TryGetValue("min", out amin); qs.TryGetValue("max", out amax);
                            int lo = ModSettings.SlotSunMin, hi = ModSettings.SlotSunMax;
                            if (!string.IsNullOrEmpty(amin)) int.TryParse(amin, out lo);
                            if (!string.IsNullOrEmpty(amax)) int.TryParse(amax, out hi);
                            if (lo < 1) lo = 1;
                            if (hi < lo) hi = lo;
                            ModSettings.SlotSunMin = lo; ModSettings.SlotSunMax = hi;
                            try { ModSettings.Save(); } catch { }
                            return "ok";
                        }
                        if (name == "SlotCount")
                        {
                            string cv; qs.TryGetValue("v", out cv);
                            int n = 1; int.TryParse(cv, out n);
                            if (n < 1) n = 1;
                            if (n > 99) n = 99;
                            ModSettings.SlotCount = n;
                            try { ModSettings.Save(); } catch { }
                            return "ok";
                        }
                        return "err:no-cmd";
                    }
                    
                    if (name.StartsWith("Tas"))
                    {
                        if (!Tas.Supported) return "err:pc-only";
                        if (name == "TasStatus") return Tas.StatusText();
                        if (name == "TasToggle") return Tas.TogglePause() ? "paused" : "running";
                        if (name == "TasPause") { Tas.SetPaused(true); return "paused"; }
                        if (name == "TasResume") { Tas.SetPaused(false); return "running"; }
                        if (name == "TasStep")
                        {
                            string ns; qs.TryGetValue("n", out ns);
                            int nn = 1; if (!string.IsNullOrEmpty(ns)) int.TryParse(ns, out nn);
                            Tas.Step(nn); return "ok";
                        }
                        if (name == "TasSpeed")
                        {
                            string vs; qs.TryGetValue("v", out vs); float fv;
                            if (!string.IsNullOrEmpty(vs) && float.TryParse(vs, System.Globalization.NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) { Tas.SetSpeed(fv); return "ok"; }
                            return "err:arg";
                        }
                        if (name == "TasSave") { string sl; qs.TryGetValue("slot", out sl); int nn = 1; int.TryParse(sl, out nn); return Tas.SaveSlot(nn); }
                        if (name == "TasLoad") { string sl; qs.TryGetValue("slot", out sl); int nn = 1; int.TryParse(sl, out nn); return Tas.LoadSlot(nn); }
                        if (name == "TasRecord") { if (Tas.Recording) { Tas.StopRecord(); return "stopped"; } Tas.StartRecord(); return "recording"; }
                        if (name == "TasReplay") { if (Tas.Replaying) { Tas.StopReplay(); return "stopped"; } Tas.StartReplay(); return "replaying"; }
                        return "err:no-cmd";
                    }
                    
                    if (name == "SkipWave") { GameCheats.SkipWave(); return "ok"; }
                    if (name == "SkipFinalWave") { GameCheats.SkipFinalWave(); return "ok"; }
                    if (name == "SkipWaveWait") { GameCheats.SkipWaveWait(); return "ok"; }
                    if (name == "LaunchTestLevel") { GameCheats.LaunchTestLevel(); return "ok"; }
                    if (name == "LaunchCustomLevel") { GameCheats.LaunchCustomLevel(); return "ok"; }
                    if (name == "UnlockAllFeatures") { GameCheats.UnlockAllFeatures(); return "ok"; }
                    if (name == "KillAllZombies") { GameCheats.KillAllZombies(MainRoot()); return "ok"; }
                    if (name == "KillAllPlants") { int n = GameCheats.KillAllPlants(); return n + ""; }
                    if (name == "CompleteMode") { string mode; qs.TryGetValue("mode", out mode); if (string.IsNullOrEmpty(mode)) return "err:no-mode"; GameCheats.CompleteMode(mode); return "ok"; }
                    if (name == "AwardDiamondOnWin") { string num; qs.TryGetValue("num", out num); int n = 10; int.TryParse(num, out n); GameCheats.AwardDiamondOnWin(n); return "ok"; }
                    
                    if (name == "SpawnCurrency") { string ct; qs.TryGetValue("type", out ct); string cn; qs.TryGetValue("num", out cn); int cnum = 1; int.TryParse(cn, out cnum); if (cnum < 1) cnum = 1; if (cnum > 200) cnum = 200; if (string.IsNullOrEmpty(ct)) ct = "Gold"; GameCheats.CreateCurrency(ct, cnum); return "ok"; }
                    
                    if (name == "SpawnAward") { string tg; qs.TryGetValue("tag", out tg); if (string.IsNullOrEmpty(tg)) tg = "Purse"; string gter = (tg == "Trophy") ? "get_TOWER_DEFENSE_AWARD_TROPHY" : "get_TOWER_DEFENSE_AWARD_PURSE"; GameCheats.SpawnAward(gter, tg); return "ok"; }
                    
                    if (name == "SetEntityBullet")
                    {
                        string eid, etp;
                        qs.TryGetValue("id", out eid);
                        qs.TryGetValue("type", out etp);
                        long eidv;
                        if (!long.TryParse(eid, out eidv) || eidv == 0) return "err:bad-id";
                        ModSettings.SetPerEntityBullet(eidv, etp ?? "");
                        ModSettings.Save();
                        return "ok:" + ModSettings.PerEntityBullet;
                    }
                    
                    if (name == "SetPacketBullet")
                    {
                        string pid, ptp;
                        qs.TryGetValue("id", out pid);
                        qs.TryGetValue("type", out ptp);
                        if (string.IsNullOrEmpty(pid)) return "err:bad-id";
                        ModSettings.SetPerPacketBullet(pid, ptp ?? "");
                        ModSettings.Save();
                        return "ok:" + ModSettings.PerPacketBullet;
                    }
                    if (name == "ImportLevelFile") { string filePath; qs.TryGetValue("path", out filePath); if (string.IsNullOrEmpty(filePath)) return "err:no-path"; GameCheats.ImportLevelFile(filePath); return "ok"; }
                    if (name == "ExportPvzData") return GameCheats.ExportPvzData();
                    if (name == "ExportLevelMakerAssets") return GameCheats.ExportLevelMakerAssets();
                    if (name == "ExportOfficialLevelList") return GameCheats.ExportOfficialLevelList();
                    if (name == "CharmAll") { string camp; qs.TryGetValue("camp", out camp); GameCheats.CharmAll(MainRoot(), camp ?? ""); return "ok"; }
                    if (name == "UncharmAll") { GameCheats.UncharmAll(MainRoot()); return "ok"; }
                    if (name == "BungiGrabAllField") { GameCheats.BungiGrabAllField(); return "ok"; }
                    if (name == "SpawnBungiAllField") { int n = GameCheats.SpawnBungiAllField(); return n + ""; }
                    if (name == "ResetAllBrains") { GameCheats.ResetAllBrains(); return "ok"; }
                    if (name == "ForceRefreshRoleCache") { GameCheats.ForceRefreshRoleCache(); return "ok"; }
                    if (name == "ClearSeedBankAll") { GameCheats.ClearSeedBankAll(MainRoot()); return "ok"; }
                    if (name == "RandomizeVases") { GameCheats.RandomizeVases(MainRoot(), true); return "ok"; }
                    if (name == "AddSun") { string num; qs.TryGetValue("num", out num); long n = 100; long.TryParse(num, out n); long nsun = GameCheats.AddSun(n); return (nsun < 0) ? "err:no-level" : ("ok:" + nsun); }
                    if (name == "GetSunCount") return GameCheats.GetSunCount() + "";
                    if (name == "ToggleScreenEffect") { string fx; string add; qs.TryGetValue("fx", out fx); qs.TryGetValue("add", out add); if (string.IsNullOrEmpty(fx)) return "err:no-fx"; bool on = add == "1" || add == "true"; GameCheats.ToggleScreenEffect(fx, on); return "ok"; }
                    if (name == "ClearGlobalOverrides") { GameCheats.ClearGlobalOverrides(); return "ok"; }
                    if (name == "GetGlobalOverrideCount") return GameCheats.GetGlobalOverrideCount() + "";
                    if (name == "UnlockAllSkins") { int n = GameCheats.UnlockAllSkins(); return n + ""; }
                    if (name == "FailGame") { GameCheats.FailGameNow(); return "ok"; }
                    if (name == "DescribeScreen") return GameCheats.DescribeScreenText();
                    if (name == "FeatureDiag") return GameCheats.DescribeFeatureState();
                    if (name == "ForceWin") return GameCheats.ForceWinAll();
                    if (name == "OpenScreen") { string screen; qs.TryGetValue("screen", out screen); if (string.IsNullOrEmpty(screen)) return "err:no-screen"; GameCheats.OpenScreen(screen); return "ok:" + screen; }
                    if (name == "OnlineSearch") { string q; qs.TryGetValue("q", out q); string pg; qs.TryGetValue("page", out pg); int n = 1; int.TryParse(pg, out n); return GameCheats.OnlineSearch(q ?? "", n); }
                    if (name == "OnlineSearchResult") return GameCheats.OnlineSearchResult();
                    if (name == "OnlinePlay") { string id; qs.TryGetValue("id", out id); if (string.IsNullOrEmpty(id)) return "err:no-id"; return GameCheats.OnlinePlay(id); }
                    if (name == "OnlinePlayStatus") return GameCheats.OnlinePlayStatus();
                    if (name == "OnlinePlayFile") { string fp; string lid; qs.TryGetValue("path", out fp); qs.TryGetValue("id", out lid); if (string.IsNullOrEmpty(fp)) return "err:no-path"; return GameCheats.OnlinePlayFile(fp, lid); }
                    
                    if (name == "NetStatus") return NetStatusText();
                    if (name == "NetNames") return NetNamesText();
                    if (name == "NetLobby") { NetSession.EnsureLobby(); NetSession.RequestRoomList(); return "ok"; }
                    if (name == "NetRooms") { NetSession.RequestRoomList(); return RoomListText(); }
                    if (name == "NetLobbyClose") { NetSession.CloseLobby(); return "ok"; }
                    if (name == "NetServer") { string addr; qs.TryGetValue("addr", out addr); string real = ResolveRegion(addr); if (!string.IsNullOrEmpty(real)) NetSession.RelayAddr = real; return "ok:" + CurrentRegionName(); }
                    if (name == "NetRegions") return RegionListText();
                    if (name == "NetCreate") { string nick; qs.TryGetValue("nick", out nick); var ns = BuildNetSettings(qs); return NetSession.CreateRoom(nick, ns) ? "ok" : "err:" + NetOneLine(NetSession.LastError); }
                    if (name == "NetJoin") { string code, nick, pass; qs.TryGetValue("code", out code); qs.TryGetValue("nick", out nick); if (!qs.TryGetValue("pass", out pass)) qs.TryGetValue("password", out pass); return NetSession.JoinRoom(code, nick, pass) ? "ok" : "err:" + NetOneLine(NetSession.LastError); }
                    if (name == "NetLeave") { NetSession.Leave(); return "ok"; }
                    
                    if (name == "NetFaction")
                    {
                        string fv; qs.TryGetValue("f", out fv);
                        int fi;
                        if (!int.TryParse(fv, out fi) || fi < 0 || fi > 2) return "err:bad-faction";
                        return NetSession.SetFaction((byte)fi) ? "ok" : "err:" + NetOneLine(NetSession.LastError);
                    }
                    
                    if (name == "NetPvpBanList") return NetPvp.BanListText();
                    if (name == "NetPvpReload") { NetPvp.ReloadBanList(); return "ok"; }
                    
                    if (name == "PvpCardId")
                    {
                        string cid; qs.TryGetValue("id", out cid);
                        return GameCheats.PvpCardIdInfo(cid);
                    }
                    
                    
                    if (name == "PvpShop") return GameCheats.ZombieShopJson();
                    
                    if (name == "PvpBuy")
                    {
                        string id; qs.TryGetValue("id", out id);
                        return NetPvp.TryBuyZombie(id) ? "ok:" + NetOneLine(NetPvp.LastMsg) : "err:" + NetOneLine(NetPvp.LastMsg);
                    }
                    
                    if (name == "PvpPlace")
                    {
                        string id, xs, ys;
                        qs.TryGetValue("id", out id);
                        if (string.IsNullOrEmpty(id)) id = NetPvp.HeldCard;
                        qs.TryGetValue("x", out xs);
                        qs.TryGetValue("y", out ys);
                        int gx, gy;
                        if (!int.TryParse(xs, out gx) || !int.TryParse(ys, out gy)) return "err:bad-pos";
                        return NetPvp.TryPlaceZombie(id, gx, gy) ? "ok:" + NetOneLine(NetPvp.LastMsg) : "err:" + NetOneLine(NetPvp.LastMsg);
                    }
                    
                    if (name == "PvpSun")
                    {
                        string vs; qs.TryGetValue("v", out vs);
                        int v;
                        if (!int.TryParse(vs, out v)) return "err:bad-v";
                        NetPvp.AddZombieSun(v);
                        return "ok:" + NetPvp.ZombieSun;
                    }
                    if (name == "NetLevels") { string lt; qs.TryGetValue("type", out lt); return LevelListText(lt); }
                    if (name == "NetSetLevel")
                    {
                        
                        string lk, ln;
                        qs.TryGetValue("key", out lk);
                        qs.TryGetValue("lvname", out ln);
                        if (string.IsNullOrEmpty(lk))
                        {
                            NetSession.LevelOverrideKey = "";
                            NetSession.LevelOverrideName = "";
                            return "ok:cleared（改为跟随房主当前所在关卡）";
                        }
                        NetSession.LevelOverrideKey = lk;
                        NetSession.LevelOverrideName = ln ?? "";
                        return "ok|key=" + NetOneLine(lk) + "|name=" + NetOneLine(ln);
                    }
                    if (name == "NetStart")
                    {
                        
                        string lv = NetSession.LevelOverrideKey;
                        if (string.IsNullOrEmpty(lv)) lv = GameCheats.NetGetLevelRef();
                        if (string.IsNullOrEmpty(lv)) return "err:请先选择关卡（或进入一个关卡）后再开始对局";
                        if (!NetSession.StartBattle(lv)) return "err:" + NetOneLine(NetSession.LastNotice);
                        
                        
                        if (!string.IsNullOrEmpty(NetSession.LevelOverrideKey))
                            GameCheats.EnterLevelByAnyKey(NetSession.LevelOverrideKey);
                        return "ok|level=" + NetOneLine(lv) + "|name=" + NetOneLine(NetSession.LevelOverrideName);
                    }
                    if (name == "NetEnd") { NetSession.EndBattle(); return "ok"; }
                    if (name == "NetClose") { NetSession.RequestCloseRoom(); return "ok"; }
                    if (name == "NetKick") { string kid; qs.TryGetValue("id", out kid); int kv; if (!int.TryParse(kid, out kv) || kv <= 0 || kv > 65535) return "err:bad-id"; NetSession.KickPlayer((ushort)kv); return "ok"; }
                    if (name == "NetChat") { string text; qs.TryGetValue("text", out text); NetSession.SendChat(text); return "ok"; }
                    if (name == "NetSet")
                    {
                        if (!NetSession.IsHost) return "err:not-host";
                        NetSession.SendRoomSettings(BuildNetSettings(qs));
                        return "ok";
                    }
                    if (name == "NetCheatNames")
                    {
                        
                        
                        
                        
                        
                        var order = CheatNames.Order;
                        string names = "";
                        for (int i = 0; i < order.Length; i++)
                        {
                            if (i > 0) names += ";";
                            names += order[i].ToString() + ":" + CheatNames.Of(order[i]);
                        }
                        return "ok|names=" + names;
                    }
                    if (name == "BattleStart") return GameCheats.StartBattleNow();
                    if (name == "Stage") return GameCheats.DescribeBattleStage();
                    if (name == "CustomPlantLoad")
                    {
                        string file; qs.TryGetValue("file", out file);
                        return string.IsNullOrEmpty(file) ? "err:no-file" : CustomPlantManager.Load(file);
                    }
                    if (name == "CustomPlantRemove")
                    {
                        string pn; qs.TryGetValue("name", out pn);
                        return string.IsNullOrEmpty(pn) ? "err:no-name" : CustomPlantManager.Remove(pn);
                    }
                    if (name == "CustomPlantList") return CustomPlantManager.ListJson();
                    if (name == "CustomPlantSpawn")
                    {
                        string pn, rs, cs;
                        qs.TryGetValue("name", out pn);
                        qs.TryGetValue("row", out rs);
                        qs.TryGetValue("col", out cs);
                        int row = 0, col = 0;
                        int.TryParse(rs, out row);
                        int.TryParse(cs, out col);
                        if (string.IsNullOrEmpty(pn)) return "err:no-name";
                        return CustomPlantManager.Spawn(pn, new Vector2I(col, row)) ? "ok" : "err:spawn-fail";
                    }
                    if (name == "CustomBulletLoad")
                    {
                        string file; qs.TryGetValue("file", out file);
                        return string.IsNullOrEmpty(file) ? "err:no-file" : CustomBulletManager.CustomBulletLoad(file);
                    }
                    if (name == "CustomBulletRemove")
                    {
                        string bn; qs.TryGetValue("name", out bn);
                        return string.IsNullOrEmpty(bn) ? "err:no-name" : CustomBulletManager.CustomBulletRemove(bn);
                    }
                    if (name == "CustomBulletList") return CustomBulletManager.CustomBulletList();
                    if (name == "CustomProjectLoad")
                    {
                        string tp, file;
                        qs.TryGetValue("type", out tp);
                        qs.TryGetValue("file", out file);
                        return string.IsNullOrEmpty(tp) || string.IsNullOrEmpty(file) ? "err:bad-param" : CustomProjectManager.Load(tp, file);
                    }
                    if (name == "CustomProjectList")
                    {
                        string tp; qs.TryGetValue("type", out tp);
                        return CustomProjectManager.List(tp ?? "");
                    }
                    if (name == "CustomProjectRemove")
                    {
                        string tp, pn;
                        qs.TryGetValue("type", out tp);
                        qs.TryGetValue("name", out pn);
                        return CustomProjectManager.Remove(tp ?? "", pn ?? "");
                    }
                    if (name == "AutoLoadAll") return CustomProjectManager.AutoLoadAll();
                    
                    if (name == "ModProbe")
                    {
                        string fp; qs.TryGetValue("file", out fp);
                        return Mod.ModZipProbe.Run(fp ?? "");
                    }
                    
                    if (name == "ModAsmProbe")
                    {
                        string fp; qs.TryGetValue("file", out fp);
                        return Mod.ModAsmProbe.Run(fp ?? "");
                    }
                    if (name == "CustomZombieLoad")
                    {
                        string file; qs.TryGetValue("file", out file);
                        return string.IsNullOrEmpty(file) ? "err:no-file" : CustomZombieManager.Load(file);
                    }
                    if (name == "CustomZombieList") return CustomZombieManager.List();
                    if (name == "ZombieTemplates") return CustomZombieManager.ZombieTemplates();
                    if (name == "PlantTemplates") return CustomPlantManager.PlantTemplates();
                    if (name == "CustomZombieRemove")
                    {
                        string pn; qs.TryGetValue("name", out pn);
                        return string.IsNullOrEmpty(pn) ? "err:no-name" : CustomZombieManager.Remove(pn);
                    }
                    if (name == "CustomZombieSpawn")
                    {
                        string pn, rs, cs;
                        qs.TryGetValue("name", out pn);
                        qs.TryGetValue("row", out rs);
                        qs.TryGetValue("col", out cs);
                        int row = 0, col = 0;
                        int.TryParse(rs, out row);
                        int.TryParse(cs, out col);
                        if (string.IsNullOrEmpty(pn)) return "err:no-name";
                        return CustomZombieManager.Spawn(pn, new Godot.Vector2I(col, row)) ? "ok" : "err:spawn-fail";
                    }
                    if (name == "CustomCardLoad")
                    {
                        string file; qs.TryGetValue("file", out file);
                        return string.IsNullOrEmpty(file) ? "err:no-file" : CustomCardManager.Load(file);
                    }
                    if (name == "CustomCardList") return CustomCardManager.List();
                    if (name == "CustomCardRemove")
                    {
                        string pn; qs.TryGetValue("name", out pn);
                        return string.IsNullOrEmpty(pn) ? "err:no-name" : CustomCardManager.Remove(pn);
                    }
                    
                    
                    if (name == "GardenState") return GameCheats.GardenStateJson();
                    if (name == "GardenCatalog") return GameCheats.GardenCatalogJson();
                    if (name == "GardenStatus") return GameCheats.GardenQuickStatus();
                    if (name == "GardenOpen") return GameCheats.GardenOpen();
                    if (name == "GardenUnlockAll") return GameCheats.GardenUnlockAll();
                    if (name == "GardenSupplies")
                    {
                        string ns; qs.TryGetValue("n", out ns);
                        int n = 1000000000;
                        if (!string.IsNullOrEmpty(ns)) int.TryParse(ns, out n);
                        return GameCheats.GardenSupplies(n);
                    }
                    if (name == "GardenMaxPlants") return GameCheats.GardenMaxPlants();
                    if (name == "GardenTreeHeight")
                    {
                        string hs; qs.TryGetValue("n", out hs);
                        int h = 1000000000;
                        if (!string.IsNullOrEmpty(hs) && int.TryParse(hs, out int hv)) h = hv;
                        return GameCheats.GardenTreeHeight(h);
                    }
                    if (name == "GardenFill")
                    {
                        string pid, cs; qs.TryGetValue("id", out pid); qs.TryGetValue("count", out cs);
                        int count = 0;
                        if (!string.IsNullOrEmpty(cs)) int.TryParse(cs, out count);
                        return GameCheats.GardenFill(pid ?? "", count);
                    }
                    if (name == "GardenSpawn")
                    {
                        string pid, cs; qs.TryGetValue("id", out pid); qs.TryGetValue("count", out cs);
                        int count = 1;
                        if (!string.IsNullOrEmpty(cs)) int.TryParse(cs, out count);
                        return GameCheats.GardenFill(pid ?? "", count);
                    }
                    if (name == "GardenSetAge")
                    {
                        string pid, ags; qs.TryGetValue("id", out pid); qs.TryGetValue("age", out ags);
                        int age = 3;
                        if (!string.IsNullOrEmpty(ags)) int.TryParse(ags, out age);
                        return GameCheats.GardenSetPlantAge(pid ?? "", age);
                    }
                    if (name == "GardenHappy")
                    {
                        string pid; qs.TryGetValue("id", out pid);
                        return GameCheats.GardenMakeHappy(pid ?? "");
                    }
                    if (name == "GardenRemove")
                    {
                        string pid; qs.TryGetValue("id", out pid);
                        return GameCheats.GardenRemovePlant(pid ?? "");
                    }
                    return "err:no-cmd";
                }
                if (path.StartsWith("/spawn"))
                {
                    var qs = ParseQuery(path);
                    string id, rs, cs;
                    qs.TryGetValue("id", out id);
                    qs.TryGetValue("row", out rs);
                    qs.TryGetValue("col", out cs);
                    int row = 0, col = 0;
                    int.TryParse(rs, out row);
                    int.TryParse(cs, out col);
                    if (!string.IsNullOrEmpty(id) && GameCheats.SpawnPacketToScene(id, new Vector2I(col, row), false))
                        return "ok";
                    return "err:spawn-fail";
                }
                if (path.StartsWith("/addpacket"))
                {
                    var qs = ParseQuery(path);
                    string id;
                    qs.TryGetValue("id", out id);
                    if (!string.IsNullOrEmpty(id) && GameCheats.AddPacketToInventory(id))
                        return "ok";
                    return "err:add-fail";
                }
                if (path.StartsWith("/iconinfo")) return GameCheats.GetIconInfoJson();
                if (path.StartsWith("/setskin"))
                {
                    var qsS = ParseQuery(path);
                    string sid, skey;
                    qsS.TryGetValue("id", out sid);
                    qsS.TryGetValue("skin", out skey);
                    if (string.IsNullOrEmpty(sid) || string.IsNullOrEmpty(skey)) return "err:arg";
                    
                    if (skey == "__default__") skey = "";
                    return GameCheats.UnlockSkin(sid, skey) ? "ok" : "err:skin";
                }
                if (path.StartsWith("/skinlist"))
                {
                    var qs0 = ParseQuery(path);
                    string card0;
                    qs0.TryGetValue("card", out card0);
                    if (string.IsNullOrEmpty(card0)) return "[]";
                    var skins0 = GameCheats.GetPacketSkins(card0);
                    StringBuilder sb0 = new StringBuilder("[");
                    for (int i = 0; i < skins0.Length; i++)
                    {
                        if (i > 0) sb0.Append(',');
                        sb0.Append('"').Append(skins0[i].Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');
                    }
                    sb0.Append(']');
                    return sb0.ToString();
                }
                if (path.StartsWith("/packets"))
                {
                    var qs = ParseQuery(path);
                    string type;
                    qs.TryGetValue("type", out type);
                    bool plant = (type != "zombie");
                    var ids = GameCheats.GetPacketIds(plant);
                    StringBuilder sb = new StringBuilder("[");
                    for (int i = 0; i < ids.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append("{\"id\":\"")
                          .Append(ids[i].Replace("\\", "\\\\").Replace("\"", "\\\""))
                          .Append("\",\"name\":\"")
                          .Append(GameCheats.GetPacketDisplayNameZh(ids[i]).Replace("\\", "\\\\").Replace("\"", "\\\""))
                          .Append("\",\"type\":\"")
                          .Append(GameCheats.GetPacketType(ids[i]).Replace("\\", "\\\\").Replace("\"", "\\\""))
                          .Append("\",\"desc\":\"")
                          .Append(GameCheats.GetPacketDescriptionZh(ids[i]).Replace("\\", "\\\\").Replace("\"", "\\\""))
                          .Append("\"}");
                    }
                    sb.Append(']');
                    return sb.ToString();
                }
                if (path.StartsWith("/bullettypes"))
                {
                    var keys = GameCheats.GetBulletTypeKeys();
                    StringBuilder sb = new StringBuilder("[");
                    for (int i = 0; i < keys.Length; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append("{\"key\":\"")
                          .Append(keys[i].Replace("\\", "\\\\").Replace("\"", "\\\""))
                          .Append("\",\"name\":\"")
                          .Append(GameCheats.TranslateBulletName(keys[i]).Replace("\\", "\\\\").Replace("\"", "\\\""))
                          .Append("\"}");
                    }
                    sb.Append(']');
                    return sb.ToString();
                }
                if (path.StartsWith("/types")) return EntityTools.GetTypeListJson();
                if (path.StartsWith("/entities")) return EntityTools.EnumerateJson();
                if (path.StartsWith("/eprops"))
                {
                    var qs = ParseQuery(path);
                    string id;
                    qs.TryGetValue("id", out id);
                    ulong uid;
                    return ulong.TryParse(id, out uid) ? EntityTools.GetPropsJson(uid) : "{\"err\":\"bad-id\"}";
                }
                if (path.StartsWith("/eset"))
                {
                    var qs = ParseQuery(path);
                    string id, f, v;
                    qs.TryGetValue("id", out id);
                    qs.TryGetValue("f", out f);
                    qs.TryGetValue("v", out v);
                    ulong uid;
                    if (ulong.TryParse(id, out uid))
                        return EntityTools.SetProp(uid, f ?? "", v ?? "");   
                    return "err:bad-id";
                }
                if (path.StartsWith("/gset"))
                {
                    var qs = ParseQuery(path);
                    string type, prop, val;
                    qs.TryGetValue("type", out type);
                    qs.TryGetValue("prop", out prop);
                    qs.TryGetValue("val", out val);
                    double dv;
                    if (!string.IsNullOrEmpty(type) && !string.IsNullOrEmpty(prop) && double.TryParse(val, System.Globalization.NumberStyles.Float, CultureInfo.InvariantCulture, out dv))
                        return EntityTools.SetGlobalOverride(type, prop, dv);
                    return "err";
                }
                if (path.StartsWith("/gremove"))
                {
                    var qs = ParseQuery(path);
                    string type, prop;
                    qs.TryGetValue("type", out type);
                    qs.TryGetValue("prop", out prop);
                    if (!string.IsNullOrEmpty(type) && !string.IsNullOrEmpty(prop))
                        return EntityTools.RemoveGlobalOverride(type, prop);
                    return "err";
                }
                if (path.StartsWith("/cfgprops"))
                {
                    var qs = ParseQuery(path);
                    string id;
                    qs.TryGetValue("id", out id);
                    return EntityTools.GetPacketConfigPropsJson(id ?? "");
                }
                if (path.StartsWith("/cfgset"))
                {
                    var qs = ParseQuery(path);
                    string id, f, v;
                    qs.TryGetValue("id", out id);
                    qs.TryGetValue("f", out f);
                    qs.TryGetValue("v", out v);
                    if (EntityTools.SetPacketConfigProp(id ?? "", f ?? "", v ?? "")) return "ok";
                    return "err";
                }
                if (path.StartsWith("/gget")) return EntityTools.GetGlobalOverridesJson();
                if (path.StartsWith("/tprops"))
                {
                    var qs = ParseQuery(path);
                    string type;
                    qs.TryGetValue("type", out type);
                    return EntityTools.GetTypePropsJson(type ?? "");
                }
                if (path.StartsWith("/set"))
                {
                    var qs = ParseQuery(path);
                    string name, val;
                    qs.TryGetValue("name", out name);
                    qs.TryGetValue("val", out val);
                    if (!string.IsNullOrEmpty(name))
                    {
                        if (ApplySetting(name, val ?? "")) return "queued";
                        return "err:no-field";
                    }
                    return "err:no-name";
                }
                return "404";
            }
            catch (Exception ex) { Bootstrap.Log("外置修改器: 处理异常 [" + _curCmd + "] " + ex.Message); return "err:" + ex.Message; }
        }

        
        static Node MainRoot()
        {
            try
            {
                if (Engine.GetMainLoop() is SceneTree st && st.Root != null) return st.Root;
            }
            catch { }
            return null;
        }

        static bool ApplySetting(string name, string val)
        {
            
            if (name == "TrickReload")
            {
                try { return GameCheats.TrickReloadFile(); } catch { return false; }
            }
            FieldInfo f = typeof(ModSettings).GetField(name, BindingFlags.Public | BindingFlags.Static);
            if (f == null) return false;
            if (f.FieldType == typeof(bool))
            {
                bool on = val == "1" || val == "true" || val == "on" || val == "True";
                f.SetValue(null, on);
            }
            else if (f.FieldType == typeof(int))
                f.SetValue(null, int.Parse(val, CultureInfo.InvariantCulture));
            else if (f.FieldType == typeof(float))
                f.SetValue(null, float.Parse(val, CultureInfo.InvariantCulture));
            else if (f.FieldType == typeof(string))
                f.SetValue(null, val);
            else return false;
            Bootstrap.Log("外置修改器: " + name + " = " + val);
            
            try { ModSettings.Save(); } catch { }
            return true;
        }

        static System.Collections.Generic.Dictionary<string, string> ParseQuery(string path)
        {
            var d = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int q = path.IndexOf('?');
            if (q < 0) return d;
            foreach (string kv in path.Substring(q + 1).Split('&'))
            {
                if (string.IsNullOrEmpty(kv)) continue;
                int eq = kv.IndexOf('=');
                if (eq < 0) d[kv] = "";
                else d[Uri.UnescapeDataString(kv.Substring(0, eq))] = Uri.UnescapeDataString(kv.Substring(eq + 1));
            }
            return d;
        }

        static string BuildGetBody()
        {
            StringBuilder sb = new StringBuilder("{");
            bool first = true;
            foreach (FieldInfo f in typeof(ModSettings).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (f.IsLiteral) continue; 
                object v = f.GetValue(null);
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(f.Name).Append("\":");
                sb.Append(JsonValue(v));
            }
            sb.Append('}');
            return sb.ToString();
        }

        
        static string BuildStatusBody()
        {
            int on = 0;
            foreach (FieldInfo f in typeof(ModSettings).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (f.IsLiteral || f.FieldType != typeof(bool)) continue;
                if (f.GetValue(null) is bool b && b) on++;
            }
            return "{\"scene\":\"game\",\"on\":" + on.ToString(CultureInfo.InvariantCulture) +
                   ",\"speed\":" + ModSettings.GameSpeed.ToString("R", CultureInfo.InvariantCulture) + "}";
        }

        static string JsonValue(object v)
        {
            if (v == null) return "null";
            if (v is bool) return (bool)v ? "true" : "false";
            if (v is int) return ((int)v).ToString(CultureInfo.InvariantCulture);
            if (v is float) return ((float)v).ToString("R", CultureInfo.InvariantCulture);
            if (v is string s)
                return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            return "\"" + Convert.ToString(v, CultureInfo.InvariantCulture).Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
