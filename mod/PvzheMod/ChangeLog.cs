using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace PvzheMod
{
    
    
    
    
    
    
    
    
    
    
    
    public static class ChangeLog
    {
        public struct Evt
        {
            public int Seq;
            public string Name;   
            public bool On;
            public string Val;    
        }

        const int MaxEvents = 200;      
        const int DiffEveryTicks = 4;   
        const int BulkThreshold = 3;    

        static readonly List<Evt> _events = new List<Evt>();
        static FieldInfo[] _fields;
        static object[] _snap;
        static int _seq;
        static int _ticks;
        static bool _primed;

        
        public static int LastSeq { get { return _seq; } }

        
        
        public static void Prime()
        {
            try
            {
                var list = new List<FieldInfo>();
                foreach (FieldInfo f in typeof(ModSettings).GetFields(BindingFlags.Public | BindingFlags.Static))
                {
                    if (f.FieldType == typeof(bool) || f.FieldType == typeof(int) ||
                        f.FieldType == typeof(float) || f.FieldType == typeof(string))
                        list.Add(f);
                }
                _fields = list.ToArray();
                _snap = new object[_fields.Length];
                for (int i = 0; i < _fields.Length; i++) _snap[i] = _fields[i].GetValue(null);
                _primed = true;
                Bootstrap.Log("ChangeLog: 基线快照 " + _fields.Length + " 个字段");
            }
            catch (Exception ex) { Bootstrap.Log("ChangeLog.Prime 异常: " + ex.Message); }
        }

        
        public static void Tick()
        {
            if (!_primed) { Prime(); return; }   
            if (++_ticks < DiffEveryTicks) return;
            _ticks = 0;
            try
            {
                List<Evt> changed = null;
                for (int i = 0; i < _fields.Length; i++)
                {
                    object cur;
                    try { cur = _fields[i].GetValue(null); }
                    catch { continue; }
                    if (Equals(cur, _snap[i])) continue;
                    _snap[i] = cur;
                    if (changed == null) changed = new List<Evt>(4);
                    changed.Add(Make(_fields[i], cur));
                }
                if (changed == null) return;
                if (changed.Count > BulkThreshold)
                {
                    
                    var bulk = new Evt { Name = "*", On = true, Val = changed.Count.ToString(CultureInfo.InvariantCulture) };
                    Push(bulk);
                    Bootstrap.Log("ChangeLog: 批量变化 " + changed.Count + " 项 → 已合并为一条汇总");
                }
                else
                {
                    foreach (var e in changed) Push(e);
                }
            }
            catch (Exception ex) { Bootstrap.Log("ChangeLog.Tick 异常: " + ex.Message); }
        }

        static Evt Make(FieldInfo f, object v)
        {
            var e = new Evt { Name = f.Name, On = true, Val = null };
            if (f.FieldType == typeof(bool))
            {
                e.On = (bool)v;
            }
            else
            {
                e.Val = v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
                
                e.On = !(string.IsNullOrEmpty(e.Val) || e.Val == "0" || e.Val == "0.0");
            }
            return e;
        }

        static void Push(Evt e)
        {
            e.Seq = ++_seq;
            _events.Add(e);
            if (_events.Count > MaxEvents) _events.RemoveRange(0, _events.Count - MaxEvents);
        }

        
        
        public static string BuildEventsBody(int since)
        {
            var sb = new StringBuilder(256);
            sb.Append("{\"ok\":true,\"seq\":").Append(_seq).Append(",\"events\":[");
            if (since >= 0)
            {
                bool first = true;
                int lo = since + 1;
                foreach (var e in _events)
                {
                    if (e.Seq < lo) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"seq\":").Append(e.Seq)
                      .Append(",\"name\":\"").Append(Esc(e.Name)).Append('"')
                      .Append(",\"on\":").Append(e.On ? "true" : "false")
                      .Append(",\"val\":");
                    if (e.Val == null) sb.Append("null");
                    else sb.Append('"').Append(Esc(e.Val)).Append('"');
                    sb.Append('}');
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }

        static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < ' ') sb.Append(' ');
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
