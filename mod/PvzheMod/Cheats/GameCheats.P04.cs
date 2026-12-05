using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ================= 角色场景钩子（patcher 注入 GetCharacterScene）=================
        // GetCharacterScene 只查 TOWERDEFENSE_CHARCATERS 字典，查不到就抛 KeyNotFoundException，
        // 本身不做任何加载 ⇒ 在它查表【之前】把玩家自建场景写进字典，种下的就是玩家自己的场景（真二创）。
        // ★ 旧「角色场景懒加载」（LoadUniquePackedSceneRoots 返回占位字典）已于 2026-12-05 删除：
        //   它从 2026-09-13 起就在运行时直接 return null（PacketBank 闭包校验过不了），是死代码。

        /// <summary>反射拿到 ResourceManager 单例。</summary>
        static object GetRmInstance()
        {
            try
            {
                var t = System.Type.GetType("ResourceManager") ?? LazyFindTypeByName("ResourceManager");
                if (t == null) return null;
                var p = t.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (p != null) return p.GetValue(null);
                var f = t.GetField("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                return f?.GetValue(null);
            }
            catch { return null; }
        }

        static System.Type LazyFindTypeByName(string name)
        {
            try
            {
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        var t = asm.GetType(name, false);
                        if (t != null) return t;
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        /// <summary>反射读取 ResourceManager 成员（属性优先，其次字段）。</summary>
        static object RmMember(object rm, string name)
        {
            try
            {
                if (rm == null) return null;
                var t = rm.GetType();
                var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
                if (p != null) return p.GetValue(rm);
                var f = t.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
                return f?.GetValue(rm);
            }
            catch { return null; }
        }

        /// <summary>兼容桩：旧补丁（≤2026-12-03）会在 ResourceManager.LoadUniquePackedSceneRoots
        /// 开头调它。懒加载已删除，恒返回 null ⇒ 走游戏原本的全量加载。
        /// 新补丁不再往这里注入；保留只是为了已经打过旧补丁的 DLL 不抛 MissingMethodException。</summary>
        public static System.Collections.Generic.Dictionary<string, Resource> TryLazyCharacterSceneRoots(
            System.Collections.Generic.IReadOnlyList<string> paths, string category)
        {
            return null;
        }

        /// <summary>注册自定义植物的 packet 配置 + packet→角色名 映射（真二创闭环的第一环）。
        /// 0.28 实测（ResourceManager 成员清单，2026-09-19）：packet 配置字典是属性 TOWERDEFENSE_PACKETS，
        /// packet→角色名映射是字段 _characterNameByPacket；旧候选名 _packetConfigCache 等在本版本**全部不存在**。
        /// ★ 为什么必须有角色名映射：游戏种下植物时先按 packet 取角色名，再用角色名去查
        ///   TOWERDEFENSE_CHARCATERS 拿场景——映射指向自定义名，才能命中我们登记的自建场景。
        /// 探测式，不抛；任一步命中即返回 true。</summary>
        public static bool RegisterCustomPacket(string packetId, object cfg, string characterName)
        {
            try
            {
                if (string.IsNullOrEmpty(packetId) || cfg == null) return false;
                var rm = GetRmInstance();
                if (rm == null) { Bootstrap.Log("自定义植物 注册: ResourceManager 不可用"); return false; }
                bool ok = false;

                // ① packet 配置字典（0.28 新名优先，老名兜底）
                foreach (var nm in new[] { "TOWERDEFENSE_PACKETS", "_packetConfigCache", "packetConfigs", "_packetConfigs", "PacketConfigs" })
                {
                    var d = RmMember(rm, nm) as System.Collections.IDictionary;
                    if (d == null) continue;
                    d[packetId] = cfg;
                    Bootstrap.Log("自定义植物 注册: packet 配置字典命中 " + nm + "（" + packetId + "）");
                    ok = true;
                    break;
                }
                if (!ok) Bootstrap.Log("自定义植物 注册: packet 配置字典未命中（候选 TOWERDEFENSE_PACKETS 等）");

                // ② packet → 角色名：真二创场景的键来源
                if (!string.IsNullOrEmpty(characterName))
                {
                    var map = RmMember(rm, "_characterNameByPacket") as System.Collections.IDictionary;
                    if (map != null)
                    {
                        map[packetId] = characterName;
                        Bootstrap.Log("自定义植物 注册: 角色名映射命中 _characterNameByPacket（" + packetId + " → " + characterName + "）");
                        ok = true;
                    }
                    else Bootstrap.Log("自定义植物 注册: 未找到 _characterNameByPacket，游戏仍会拿模板角色名");
                }
                return ok;
            }
            catch (System.Exception ex) { Bootstrap.Log("自定义植物 注册异常: " + ex.Message); return false; }
        }

        /// <summary>真二创自检：直接调用**游戏真正的** ResourceManager.GetCharacterScene(characterName)，
        /// 看返回的到底是不是我们登记的那份自建场景（同一实例），以及ResourcePath。
        /// 意义：GetCharacterScene 是纯字典查表（见上方注释），所以在注册完毕就能验证，
        /// 不必等玩家进关卡种下植物。走的是游戏自己的代码路径（含已注入的 hook），不是模拟。</summary>
        public static void SelfTestCustomScene(string characterName)
        {
            try
            {
                if (string.IsNullOrEmpty(characterName)) return;
                var rm = GetRmInstance();
                if (rm == null) { Bootstrap.Log("真二创自检: ResourceManager 不可用"); return; }
                var m = rm.GetType().GetMethod("GetCharacterScene", new System.Type[] { typeof(string) });
                if (m == null) { Bootstrap.Log("真二创自检: 找不到 GetCharacterScene(string)"); return; }

                Godot.PackedScene expect;
                bool has = CustomPlantManager.TryGetCustomScene(characterName, out expect);

                object got = null;
                string err = null;
                try { got = m.Invoke(rm, new object[] { characterName }); }
                catch (System.Exception ex)
                {
                    var inner = ex.InnerException ?? ex;
                    err = inner.GetType().Name + ": " + inner.Message;
                }

                var res = got as Godot.Resource;
                Bootstrap.Log("真二创自检: GetCharacterScene(\"" + characterName + "\") → "
                            + (got == null ? "null" : got.GetType().Name)
                            + " | 自建场景=" + (has ? "有" : "无")
                            + " | 同一实例=" + (has && ReferenceEquals(got, expect) ? "是 ★✓" : "否")
                            + " | ResourcePath=" + (res != null && !string.IsNullOrEmpty(res.ResourcePath) ? res.ResourcePath : "(空)")
                            + (err != null ? " | 异常=" + err : ""));
            }
            catch (System.Exception ex) { Bootstrap.Log("真二创自检异常: " + ex.Message); }
        }

        /// <summary>注入点：GetCharacterScene(name) 开头调用——把玩家自建场景写进游戏字典。</summary>
        public static void EnsureCharacterSceneLoaded(string characterName)
        {
            try
            {
                // ★★ 真二创：玩家自建场景优先 ★★
                // GetCharacterScene 只会「查 TOWERDEFENSE_CHARCATERS 字典，查不到抛 KeyNotFoundException」，
                // 本身不做加载。所以只要在它查字典【之前】把玩家的 PackedScene 塞进这个字典，
                // 游戏种下的就是玩家自己的 Godot 场景——改数据、不改流程。
                if (!string.IsNullOrEmpty(characterName) && CustomPlantManager.CustomSceneCount > 0)
                {
                    var rmc = GetRmInstance();
                    var dictc = RmMember(rmc, "TOWERDEFENSE_CHARCATERS") as System.Collections.IDictionary;
                    if (dictc != null)
                    {
                        Godot.PackedScene cs;
                        if (CustomPlantManager.TryGetCustomScene(characterName, out cs))
                        {
                            dictc[characterName] = cs;
                            if (CustomPlantManager.MarkSceneInjected(characterName))
                                Bootstrap.Log("自定义植物 真二创: 自建场景已写入游戏字典 \"" + characterName + "\"");
                        }
                        else if (!dictc.Contains(characterName))
                        {
                            // 游戏要一个它自己字典里都没有的角色名 → 极可能就是我们的植物（名字对不上）
                            CustomPlantManager.ProbeUnknownCharacter(characterName);
                        }
                    }
                }

            }
            catch (System.Exception ex) { Bootstrap.Log("自定义植物 场景写入异常: " + ex.Message); }
        }
        static bool _pwKick, _pwDone;
        static System.Collections.Generic.List<string> _pwPaths;
        static int _pwReqCursor, _pwLoaded, _pwFailed;
        static readonly System.Collections.Generic.List<Resource> _pwKeepAlive = new System.Collections.Generic.List<Resource>(1400);
        static ulong _pwT0;
        const int PwReqPerFrame = 32;      // 每帧发起多少个加载请求（避免一次性挤爆内存）
        // ⚙️ useSubThreads 实测（2026-09-13）：true（工作线程并行）→ 1241 个耗时 30027ms，
        //   比游戏本体同步加载（~17s）还慢！Godot 的 ResourceCache 带锁，多线程争抢反而拖慢。
        //   故改用 false（在 Godot 主循环里分时间片处理，无锁竞争）。

        public static void TickPrewarmGameplayResources()
        {
            try
            {
                if (!_pwKick) { _pwKick = true; PwKickoff(); }
                if (_pwDone || _pwPaths == null || _pwPaths.Count == 0) return;
                PwPump();
            }
            catch (System.Exception ex)
            {
                _pwDone = true;
                Bootstrap.Log("[预加载] 异常，已停止（不影响功能）: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        static void PwKickoff()
        {
            _pwT0 = Time.GetTicksMsec();
            _pwPaths = new System.Collections.Generic.List<string>(1400);
            try
            {
                var fa = FileAccess.Open("res://Asset/Config/Character/FullGameplayResources.json", FileAccess.ModeFlags.Read);
                if (fa == null) { Bootstrap.Log("[预加载] 打不开 manifest，跳过"); _pwDone = true; return; }
                string txt = fa.GetAsText();
                fa.Close();
                var json = new Json();
                if (json.Parse(txt) != Error.Ok) { Bootstrap.Log("[预加载] manifest 解析失败，跳过"); _pwDone = true; return; }
                var d = json.Data.AsGodotDictionary();
                // ★★ 只预加载【角色场景】—— 实测关键结论（2026-09-13）★★
                //   窗口只有 ~23 秒（OnFrame 开始 → 游戏本体开始同步加载），而预加载吞吐有限：
                //   全量 1241 个（角色563+packet673+sprite5）要 20~30 秒，**跑不完** → 白白浪费窗口，
                //   实测 fullWallMs 卡在 17.7s 上不去。而角色场景单项就占 62%（~17s），
                //   集中只加载它 → 563 个约 13~14 秒能在窗口内跑完 → 全部命中缓存，收益最大。
                //   （packet 总共才 1.6~3s，窗口不够时优先级最低，交给游戏本体自己同步加载。）
                var keys = new string[] { "characterSceneRoots" };
                foreach (var key in keys)
                {
                    if (!d.ContainsKey(key)) continue;
                    try
                    {
                        foreach (var v in d[key].AsGodotArray())
                        {
                            string s = v.AsString();
                            if (!string.IsNullOrEmpty(s)) _pwPaths.Add(s);
                        }
                    }
                    catch { }
                }
            }
            catch (System.Exception ex)
            {
                Bootstrap.Log("[预加载] 读取异常，跳过: " + ex.Message);
                _pwDone = true;
                return;
            }
            if (_pwPaths.Count == 0) { _pwDone = true; return; }
            Bootstrap.Log("[预加载] 开始，待处理 root=" + _pwPaths.Count);
        }

        static void PwPump()
        {
            // 阶段 1：分批发起线程化加载请求（立即返回，不阻塞）
            int reqEnd = _pwReqCursor + PwReqPerFrame;
            if (reqEnd > _pwPaths.Count) reqEnd = _pwPaths.Count;
            for (; _pwReqCursor < reqEnd; _pwReqCursor++)
            {
                try { ResourceLoader.LoadThreadedRequest(_pwPaths[_pwReqCursor], "", false); } catch { }
            }
            if (_pwReqCursor < _pwPaths.Count) return;   // 还没发完，先不查状态

            // 阶段 2：全部请求已发出，逐帧检查状态并把完成的资源取回（进 ResourceCache）
            int pending = 0;
            for (int i = _pwPaths.Count - 1; i >= 0; i--)
            {
                ResourceLoader.ThreadLoadStatus st;
                try { st = ResourceLoader.LoadThreadedGetStatus(_pwPaths[i]); }
                catch { _pwPaths.RemoveAt(i); continue; }
                if (st == ResourceLoader.ThreadLoadStatus.InProgress) { pending++; continue; }
                if (st == ResourceLoader.ThreadLoadStatus.Loaded)
                {
                    // ★★ 必须保存引用！Godot 资源是引用计数的：LoadThreadedGet 返回后若无人持有，
                    //   资源会被释放，游戏再 GD.Load 时就又得重新加载一遍（预加载白做）。
                    try
                    {
                        var res = ResourceLoader.LoadThreadedGet(_pwPaths[i]);
                        if (res != null) { _pwKeepAlive.Add(res); _pwLoaded++; }
                    }
                    catch { }
                }
                else _pwFailed++;
                _pwPaths.RemoveAt(i);      // 已处理，移除（列表越跑越小，遍历成本递减）
            }
            if (pending == 0)
            {
                _pwDone = true;
                Bootstrap.Log("[预加载] 完成 成功=" + _pwLoaded + " 失败=" + _pwFailed +
                    " 耗时=" + (Time.GetTicksMsec() - _pwT0) + "ms");
            }
        }

        /// <summary>补全加载界面的步骤文案（patcher 不需要注入，OnFrame 首帧调用一次）。
        /// 背景：Loading.cs 用 TranslationServer.Translate(stepName) 把内部步骤名翻成中文。
        /// 游戏自带的翻译表只覆盖了 LOAD_LEVEL 等早期步骤，**缺 LOAD_CHARACTER_SCENE_ROOTS** ——
        /// 而它正是最耗时的那一步（563 个角色场景 ~17 秒，占整个资源加载的 73%）。
        /// 缺翻译时 Godot 会原样返回 key，界面文案就停在「加载关卡: xxx 7/7」不动，
        /// 看起来完全像卡死（实测用户就是这么反馈的）。这里把缺的文案注册进去。
        /// ⚠️ 不影响性能，纯文案。</summary>
        static bool _loadingTrDone;
        public static void RegisterLoadingTranslations()
        {
            if (_loadingTrDone) return;
            _loadingTrDone = true;
            try
            {
                var t = new Translation();
                t.Locale = "zh_CN";
                void M(string k, string v) { try { t.AddMessage(k, v); } catch { } }
                // 资源加载的各个步骤（step 名来自 ResourceManager 内部常量）
                M("LOAD_STARTUP", "正在启动");
                M("LOAD_MAP", "正在加载地图");
                M("LOAD_BGM", "正在索引背景音乐");
                M("LOAD_PROJECTILE", "正在加载子弹配置");
                M("LOAD_ARMOR", "正在加载护甲配置");
                M("LOAD_AUDIO", "正在加载音频");
                M("LOAD_CHARACTER_INDEX", "正在建立角色索引");
                M("LOAD_TALK", "正在加载对话");
                M("LOAD_TUTORIAL", "正在加载教程");
                M("LOAD_PACKETBANK", "正在加载卡包");
                M("LOAD_COLLECTABLE", "正在加载图鉴");
                M("LOAD_SHOVEL", "正在加载铲子");
                M("LOAD_MOWER", "正在加载小推车");
                M("LOAD_SHOP", "正在加载商店");
                M("LOAD_LEVEL", "正在加载关卡");
                // ★ 最关键的一条：这是耗时最长的一步（563 个角色场景）
                M("LOAD_CHARACTER_SCENE_ROOTS", "正在加载角色资源");
                M("LOADING_FAILED", "加载失败");
                TranslationServer.AddTranslation(t);
                Bootstrap.Log("[加载文案] 已注册缺失的步骤翻译（含 LOAD_CHARACTER_SCENE_ROOTS）");
                // ★ 主动刷新一次界面文案！
                //   因为 Loading 场景在【MOD 还没跑之前】就调了 UpdateLoadingStepText("LOAD_STARTUP")，
                //   那时翻译还没注册（实测截图：开头那 15 秒一直显示英文 LOAD_STARTUP）。
                //   而之后要等 OnLoadPercentage 触发才会重算文案，初始化期间不会触发 → 一直英文。
                //   所以这里注册完翻译后手动再刷一次（反射调 Loading.UpdateLoadingStepText）。
                try
                {
                    var tree = Engine.GetMainLoop() as SceneTree;
                    var cs = tree != null ? tree.CurrentScene : null;
                    if (cs != null && GodotObject.IsInstanceValid(cs))
                    {
                        var mi = cs.GetType().GetMethod("UpdateLoadingStepText",
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (mi != null)
                        {
                            var ps = mi.GetParameters();
                            object[] argv = new object[ps.Length];
                            for (int i = 0; i < ps.Length; i++)
                                argv[i] = (ps[i].ParameterType == typeof(int)) ? (object)0 : (ps[i].ParameterType == typeof(string) ? (object)"LOAD_STARTUP" : null);
                            mi.Invoke(cs, argv);
                        }
                    }
                }
                catch { }
            }
            catch (System.Exception ex) { Bootstrap.Log("[加载文案] 注册失败（不影响功能）: " + ex.Message); }
        }

    }
}
