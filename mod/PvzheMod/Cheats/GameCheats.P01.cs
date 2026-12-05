using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 在线玩家自制关卡：搜关（走游戏 InternetServerManager + 官方 api.pvzhe.com） =====
        static Godot.HttpRequest _osReq;
        static string _onlineResultText = "";
        static long _onlineResultTime;

        /// <summary>确保已订阅 InternetServerManager.OnOnlineLevelGet，把搜索结果缓存为文本。</summary>
        static void EnsureOnlineSubscribed()
        {
            if (_osReq != null) return;
            try
            {
                var root = GetTreeRoot();
                if (root == null) { _osReq = null; return; }
                _osReq = new Godot.HttpRequest();
                _osReq.Name = "PvzheModOnlineSearch";
                _osReq.RequestCompleted += OnOsSearchDone;
                root.AddChild(_osReq);
            }
            catch (System.Exception ex) { Bootstrap.Log("在线搜关: 建请求失败 " + ex.Message); _osReq = null; }
        }

        static void OnOsSearchDone(long result, long responseCode, string[] headers, byte[] body)
        {
            try
            {
                if (result != 0) { _onlineResultText = "请求失败 result=" + result + " code=" + responseCode; return; }
                string txt = System.Text.Encoding.UTF8.GetString(body);
                using (var doc = System.Text.Json.JsonDocument.Parse(txt))
                {
                    var r0 = doc.RootElement;
                    var sb = new System.Text.StringBuilder();
                    if (r0.ValueKind == System.Text.Json.JsonValueKind.Object)
                    {
                        if (r0.TryGetProperty("total", out var tv)) sb.AppendLine("total=" + tv.GetInt32());
                        if (r0.TryGetProperty("page", out var pv)) sb.AppendLine("page=" + pv.GetInt32());
                        if (r0.TryGetProperty("maxPage", out var mv)) sb.AppendLine("maxPage=" + mv.GetInt32());
                        if (r0.TryGetProperty("list", out var lv) && lv.ValueKind == System.Text.Json.JsonValueKind.Array)
                        {
                            foreach (var el in lv.EnumerateArray())
                            {
                                string id = "", name = "", map = "", fm = "";
                                if (el.TryGetProperty("id", out var x)) id = x.GetString() ?? "";
                                if (el.TryGetProperty("name", out var y)) name = y.GetString() ?? "";
                                if (el.TryGetProperty("map", out var z)) map = z.GetString() ?? "";
                                if (el.TryGetProperty("finishMethod", out var q)) fm = q.GetString() ?? "";
                                sb.AppendLine(id + " | " + name + " | map=" + map + " | finish=" + fm);
                            }
                        }
                    }
                    _onlineResultText = sb.Length == 0 ? txt : sb.ToString();
                }
                _onlineResultTime = System.DateTime.UtcNow.Ticks;
            }
            catch (System.Exception ex) { _onlineResultText = "解析异常: " + ex.Message; }
        }

        static string SummarizeOnlineLevels(Godot.Collections.Dictionary data)
        {
            if (data == null || data.Count == 0) return "(请求失败或返回空)";
            var sb = new System.Text.StringBuilder();
            if (data.ContainsKey("total")) sb.AppendLine("total=" + data["total"].AsInt32());
            if (data.ContainsKey("page")) sb.AppendLine("page=" + data["page"].AsInt32());
            if (data.ContainsKey("maxPage")) sb.AppendLine("maxPage=" + data["maxPage"].AsInt32());
            if (data.ContainsKey("list") && data["list"].VariantType == Godot.Variant.Type.Array)
            {
                var list = data["list"].AsGodotArray();
                for (int i = 0; i < list.Count; i++)
                {
                    var it = list[i].AsGodotDictionary();
                    string id = it.ContainsKey("id") ? it["id"].AsString() : "-1";
                    string name = it.ContainsKey("name") ? it["name"].AsString() : "";
                    string map = it.ContainsKey("map") ? it["map"].AsString() : "";
                    string fm = it.ContainsKey("finishMethod") ? it["finishMethod"].AsString() : "";
                    sb.AppendLine(id + " | " + name + " | map=" + map + " | finish=" + fm);
                }
            }
            return sb.ToString();
        }

        /// <summary>发起在线搜关（keyword 为空=全部；page>=1）。结果异步经缓存，用 OnlineSearchResult() 取。</summary>
        public static string OnlineSearch(string keyword, int page)
        {
            try
            {
                EnsureOnlineSubscribed();
                if (_osReq == null) return "err:no-req";
                string url = "https://api.pvzhe.com/workshop/levels?page=" + Math.Max(1, page);
                if (!string.IsNullOrEmpty(keyword)) url += "&search=" + System.Uri.EscapeDataString(keyword);
                _onlineResultText = "";
                var err = _osReq.Request(url, new string[] { });
                if (err != Godot.Error.Ok) return "err:request-" + err;
                return "ok:searching";
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        /// <summary>返回最近一次在线搜关结果的文本（空=还没有结果）。</summary>
        public static string OnlineSearchResult()
        {
            if (_onlineResultTime == 0) return "(还没有发起过搜关)";
            return _onlineResultText;
        }

    }
}
