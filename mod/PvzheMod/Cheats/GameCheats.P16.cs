using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== 联机（M2）：对局状态读写（供 NetBattle 使用）=====
        static bool _netErrLogged;

        /// <summary>联机子系统首次异常记录：只记一次，且绝不让异常中断 OnFrame。</summary>
        static int _netErrCount;

        /// <summary>
        /// ★ 联机异常日志。
        /// 原来“只记第一次”（if (_netErrLogged) return;），结果一次 NRE 之后整个联机永久静默：
        /// 后续几百次异常一条都不留，日志里只剩“密钥未就绪”刷屏，完全无从排查。
        /// 改成记前 30 次 + 每次带完整堆栈（含行号）+ 内部异常。
        /// </summary>
        static void LogNetOnce(string tag, Exception ex)
        {
            _netErrCount++;
            if (_netErrCount > 30) return;
            try
            {
                Bootstrap.Log(tag + ": 第 " + _netErrCount + " 次异常 " + ex.GetType().Name + " " + ex.Message);
                Bootstrap.Log(tag + ": 堆栈 " + (ex.StackTrace ?? "(无)"));
                if (ex.InnerException != null)
                    Bootstrap.Log(tag + ": 内部 " + ex.InnerException.GetType().Name + " " + ex.InnerException.Message);
            }
            catch { }
        }

        /// <summary>联机镜像：节点类型名（供幽灵实体标签显示）。</summary>
        public static string NetGetNodeKind(Node2D n)
        {
            try { return n != null ? n.GetType().Name : ""; } catch { return ""; }
        }

        /// <summary>对战模块（NetPvp）用的反射读取桥：FindPropOrFieldVal 是私有的，
        /// 跨类访问要开个口子，避免把整个对战逻辑塞进本文件（已经 8000+ 行）。</summary>
        public static object PvpReadField(object obj, string name)
        {
            return FindPropOrFieldVal(obj, name);
        }

        /// <summary>取一张卡的官方阳光价格（-1 = 读不到）。
        /// 与 DumpCardJson 同一套取值顺序：卡层 overrideCost → 兜底角色层 characterConfig.cost。
        /// 僵尸卡在原版里不是"买"来的，价格可能是 0 或缺失，所以调用方要能接受 -1/0。</summary>
        public static int PacketCost(string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) return -1;
                var v = FindPropOrFieldVal(cfg, "overrideCost");
                if (v is int ci && ci >= 0) return ci;
                if (v is double cd && cd >= 0) return (int)cd;
                if (v is float cf && cf >= 0) return (int)cf;
                var cc = FindPropOrFieldVal(cfg, "characterConfig");
                if (cc != null)
                {
                    var cv = FindPropOrFieldVal(cc, "cost");
                    if (cv is int ci2) return ci2;
                    if (cv is double dd2) return (int)dd2;
                    if (cv is float ff2) return (int)ff2;
                }
                return -1;
            }
            catch { return -1; }
        }

        /// <summary>僵尸卡商店数据（对战模式用）：[{id,name,cost}]。
        /// 已经过对战禁卡表过滤（灰烬僵尸不出现）。cost = 官方价格，读不到时回退为 0
        /// —— 0 表示"游戏数据里没给价"，UI 仍会列出，由玩家/房主按需调整。</summary>
        public static string ZombieShopJson()
        {
            var sb = new System.Text.StringBuilder("[");
            bool first = true;
            try
            {
                var ids = GetPacketIds(false);
                for (int i = 0; i < ids.Count; i++)
                {
                    string id = ids[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    if (NetPvp.IsBannedCard(id, true)) continue;
                    int cost = PacketCost(id);
                    if (cost < 0) cost = 0;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"id\":\"").Append(EscapeJson(id))
                      .Append("\",\"name\":\"").Append(EscapeJson(GetPacketDisplayNameZh(id)))
                      .Append("\",\"cost\":").Append(cost).Append('}');
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("僵尸商店枚举异常: " + ex.Message); }
            sb.Append(']');
            return sb.ToString();
        }

        /// <summary>中文名与价格速查（日志/诊断用单行）。</summary>
        public static string PacketBrief(string id)
        {
            return (GetPacketDisplayNameZh(id) ?? id) + "(" + PacketCost(id) + ")";
        }

        /// <summary>对战卡槽面板用：僵尸卡 id 列表（已过滤对战禁卡表）。
        /// 不走 JSON —— AOT 环境下解析 JSON 反而麻烦，UI 直接用数组更简单。</summary>
        public static System.Collections.Generic.List<string> PvpZombieCardIds()
        {
            var outIds = new System.Collections.Generic.List<string>();
            try
            {
                var ids = GetPacketIds(false);
                for (int i = 0; i < ids.Count; i++)
                {
                    string id = ids[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    if (NetPvp.IsBannedCard(id, true)) continue;
                    outIds.Add(id);
                }
            }
            catch { }
            return outIds;
        }

        /// <summary>缓存：僵尸卡 id 集合（阵营锁定用，只建一次）。</summary>
        static System.Collections.Generic.HashSet<string> _pvpZombieIdSet;

        /// <summary>这张卡是不是僵尸卡。对战模式「植物方只能选植物、僵尸方只能选僵尸」的判据。
        ///
        /// 为什么要硬拦而不是只在选卡界面隐藏：隐藏挡不住「已经带在卡槽里的卡」
        /// 和中途换阵营的情况，真正公平的做法是让这张卡无论怎么来的都用不了。</summary>
        public static bool IsZombieCardId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            try
            {
                var set = _pvpZombieIdSet;
                if (set == null)
                {
                    set = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                    var ids = GetPacketIds(false);   // false = 僵尸卡包
                    for (int i = 0; i < ids.Count; i++)
                    {
                        string s = ids[i];
                        if (string.IsNullOrEmpty(s)) continue;
                        set.Add(s);
                        set.Add(NetPvp.StripPrefix(s));
                    }
                    _pvpZombieIdSet = set;
                }
                if (set.Contains(id)) return true;
                if (set.Contains(NetPvp.StripPrefix(id))) return true;
                return false;
            }
            catch { }
            // 兜底：卡包表读不到时按前缀判（本作僵尸卡 id 都是 Zombie 开头）
            return id.StartsWith("Zombie", StringComparison.Ordinal);
        }

        /// <summary>对战卡槽面板用：卡的官方价格（读不到返回 0）。</summary>
        public static int PvpCardCost(string id)
        {
            int c = PacketCost(id);
            return c < 0 ? 0 : c;
        }

        /// <summary>对战卡槽面板用：卡的中文名。</summary>
        public static string PvpCardName(string id)
        {
            return GetPacketDisplayNameZh(id) ?? id;
        }

        /// <summary>诊断：某张卡的配置里各候选 id 字段实际是什么。
        /// 禁卡匹配依赖这个口径 —— 卡包 id（PlantDoomShroom）与 config.saveKey 未必一致，
        /// 拿不准时用它确认，别靠猜。</summary>
        public static string PvpCardIdInfo(string id)
        {
            try
            {
                var cfg = GetConfig(id);
                if (cfg == null) return "err:no-config(" + id + ")";
                string[] names = { "saveKey", "packetSaveKey", "id", "packetId", "characterId", "name", "key" };
                string s = "id=" + id;
                for (int i = 0; i < names.Length; i++)
                {
                    var v = FindPropOrFieldVal(cfg, names[i]) as string;
                    s += "|cfg." + names[i] + "=" + (string.IsNullOrEmpty(v) ? "(空)" : v);
                }
                s += "|banned=" + (NetPvp.IsBannedCard(id, false) ? 1 : 0);
                return s;
            }
            catch (System.Exception ex) { return "err:" + ex.Message; }
        }

        /// <summary>对战模块用的字段写入桥（探测式：命中即写，未命中返回 false，不抛）。</summary>
        public static bool PvpWriteField(object obj, string name, object value)
        {
            try
            {
                if (obj == null) return false;
                var t = obj.GetType();
                var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null && !f.IsInitOnly) { f.SetValue(obj, value); return true; }
                var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (p != null && p.CanWrite) { p.SetValue(obj, value); return true; }
            }
            catch { }
            return false;
        }

        /// <summary>联机镜像：实体稳定 id（Godot 实例 id 低 32 位）。</summary>
        public static uint NetGetNodeId(Node2D n)
        {
            try { return n != null ? (uint)(n.GetInstanceId() & 0xFFFFFFFFUL) : 0u; } catch { return 0u; }
        }

        /// <summary>联机镜像：血量百分比（0-100；读不到时返回 100）。</summary>
        public static int NetGetNodeHpPercent(Node2D n)
        {
            try
            {
                if (n == null) return 100;
                double cur = -1, max = -1;
                string[] curNames = { "hp", "HP", "health", "Health", "currentHealth", "CurrentHealth", "bodyHp" };
                string[] maxNames = { "maxHp", "MaxHp", "maxHealth", "MaxHealth", "totalHp", "TotalHp" };
                for (int i = 0; i < curNames.Length && cur < 0; i++) cur = NetToDouble(FindPropOrFieldVal(n, curNames[i]));
                for (int i = 0; i < maxNames.Length && max < 0; i++) max = NetToDouble(FindPropOrFieldVal(n, maxNames[i]));
                if (cur >= 0 && max > 0) return (int)System.Math.Max(1, System.Math.Min(100, cur * 100.0 / max));
            }
            catch { }
            return 100;
        }

    }
}
