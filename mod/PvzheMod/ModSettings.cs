namespace PvzheMod
{
    /// <summary>mod 全局设置（由主界面面板调节）。</summary>
    public static class ModSettings
    {
        public static bool Enabled = false;    // 是否启用彩色（默认关，降低渲染开销；需要彩虹再开）
        public static float Speed = 0.4f;     // 渐变速度（慢，清晰）
        public static int Style = 0;          // 0=彩虹 1=红金 2=蓝紫 3=霓虹
        public static bool FunEnabled = true;  // 趣味弹幕
        public static bool BGEnabled = true;   // 背景彩虹氛围
        public static float GameSpeed = 1.0f;  // 游戏速度（0.5~2.0）
        public static string CustomMessages = "";  // 自定义弹幕（逗号/换行分隔）
        public static bool InfiniteSun = false; // 无限阳光
        public static bool InfiniteCoin = false; // 无限金币
        public static bool ESPEnabled = false;   // 透视框总开关
        public static bool ESPZombie = true;     // 僵尸透视
        public static bool ESPPlant = false;     // 植物透视
        public static float ZombieScale = 1.0f;  // 僵尸大小
        public static float PlantScale = 1.0f;   // 植物大小
        public static bool VaseESP = true;       // 透视罐子
        public static float DanmakuSpeed = 1.0f; // 弹幕速度
        public static bool NoCooldown = false;    // 卡片无冷却
        public static bool AlmanacAll = false;     // 图鉴全解（持续设置 plantShowAll）
        public static bool PlantOverlap = true;    // 植物重叠（patcher 已补丁 CanPacketPlant）
        public static bool IgnoreTerrain = true;   // 无视地形（同 CanPacketPlant 补丁）
        public static bool IgnorePurple = false;   // 无视紫卡限制（持续 GlobalFeatureManager.Unlock）
        public static float PlantAttackSpeed = 1.0f;   // 植物攻速倍率（1=正常，2=两倍）
        public static float ZombieAttackSpeed = 1.0f;  // 僵尸攻速倍率
        public static float PlantHP = 1.0f;            // 植物血量倍率
        public static float ZombieHP = 1.0f;           // 僵尸血量倍率
        public static bool PlantInvincible = false;    // 植物无敌
        public static bool ZombieInvincible = false;   // 僵尸无敌
        public static bool CharmPlant = false;         // 魅惑植物（反转攻击）
        public static bool CharmZombie = false;        // 魅惑僵尸
        public static bool BossCharmAura = false;      // 魅惑 boss 光环：被魅惑的僵王把身边僵尸一起拉成魅惑
        public static float BossCharmRadius = 3.0f;    // 光环半径（格，1 格≈80px）
        public static bool BulletTrack = false;         // 子弹追踪（patcher 注入 BulletField.Spawn 强制 trackOpen）
        public static bool BulletFollowMouse = false;    // 子弹跟随鼠标
        public static bool BulletRandom = false;         // 随机子弹（随机追踪）
        public static bool PlantAutoFire = false;        // 自动开火（全图锁敌，独立于子弹追踪）
        public static bool FogESP = false;              // 迷雾透视（隐藏 TowerDefenseFog.canVisible）
        public static bool PlantColumn = false;         // 种一个出一列（patcher 注入 Plant 开头批量种植）
        public static bool NoSleep = false;             // 蘑菇白天不睡觉（patcher 注入 SleepComponent.CanSleep）
        public static bool ChomperFastSwallow = false;   // 大嘴花秒吞咽（咬住立即吞掉，不咀嚼）
        public static bool InstantGrow = false;          // 成长植物秒成熟（阳光菇家族计时器拉满直接到最大形态）
        public static bool ClearCrater = false;         // 清除弹坑（持续删除 Crater 组节点）
        public static bool ConveyorFast = false;          // 传送带加速送卡（缩短 spawn interval）
        public static bool RainFast = false;               // 种子雨加速掉落（缩短 rain interval）
        public static bool VaseRandom = false;             // 罐子内物品随机（自动，进罐子关卡随机并显示内容）
        public static bool SeedBankRandom = false;         // 卡槽卡牌随机（自动，进关卡把卡槽里的卡随机成随机植物）
        public static bool ZombieColor = false;         // 僵尸变色（趣味）
        public static bool ZombieDance = false;         // 僵尸跳舞（趣味）
        public static bool PlantNoAttack = false;        // 植物无法攻击
        public static bool ZombieNoAttack = false;       // 僵尸无法攻击
        public static bool ZombieNoMove = false;         // 僵尸无法移动
        public static bool GloveMode = false;             // 手套挪动（局中点击植物拿起、点空地放置）
        public static bool MiddlePickup = true;           // 中键提取植物（手机长按 2 秒）：复制一张卡进卡槽
        public static bool PickupToHand = false;          // 保留字段（已不自动拿在手上）
        public static bool PlantTriple = false;           // 三倍种植（种一个，同列相邻两行也种）
        public static bool NoCostRise = false;            // 卡价不涨价（金卡/重复购买 costRise=0）
        public static bool ZeroCost = false;              // 零消费（所有卡免费，GetCost=0）
        public static string BulletType = "";            // 自定义子弹类型（PROJECTILE_CONFIG key，空=不生效）
        public static float TasSpeed = 1f;               // TAS 变速（仅电脑端），与 GameSpeed 相乘
        public static int SlotMode = 0;                  // 老虎机：0=不接管 1=全阳光 2=自定义
        public static bool SlotInstant = false;          // 老虎机：秒出（跳过转盘动画）
        public static int SlotSunMin = 50;               // 全阳光：最小数量
        public static int SlotSunMax = 50;               // 全阳光：最大数量（==最小 即固定值）
        public static int SlotCount = 1;                 // 自定义：每次出几个
        public static string SlotPool = "";              // 自定义池："id@权重,id@权重"
        // ★ 个体级子弹：只对指定实体（Godot instanceId）生效，形如 "123456:Pea;7890:*"，* = 随机种类
        // 空字符串 = 不启用（此时代码路径与原来完全一致，不会影响全局子弹逻辑）
        public static string PerEntityBullet = "";
        // ★★ 种类级子弹（用户要的「植物/僵尸各自的随机和自定义子弹」）：按卡片 packet id 存。
        //   形如 "PeaShooter:Pea;ZombieNormal:*"，* = 随机种类。空串 = 不启用（零配置时不影响任何行为）。
        public static string PerPacketBullet = "";

        /// <summary>key 归一化：只留字母数字并转小写（容错 PeaShooter / peashooter / Pea_Shooter 这类差异）。</summary>
        static string NormKey(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var c in s)
            {
                if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
                    sb.Append((c >= 'A' && c <= 'Z') ? (char)(c + 32) : c);
            }
            return sb.ToString();
        }

        /// <summary>取某个种类的子弹配置（key 可以是 packet id / 类名 / saveKey）；没配过返回 null。</summary>
        public static string GetPerPacketBullet(string key)
        {
            try
            {
                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(PerPacketBullet)) return null;
                string nk = NormKey(key);
                if (nk.Length == 0) return null;
                int i = 0;
                while (i < PerPacketBullet.Length)
                {
                    int j = PerPacketBullet.IndexOf(';', i);
                    if (j < 0) j = PerPacketBullet.Length;
                    int c = PerPacketBullet.IndexOf(':', i);
                    if (c > i && c < j)
                    {
                        string k = NormKey(PerPacketBullet.Substring(i, c - i));
                        if (k == nk) return PerPacketBullet.Substring(c + 1, j - c - 1);
                    }
                    i = j + 1;
                }
            }
            catch { }
            return null;
        }

        /// <summary>设置 / 清除某个种类的子弹。type 传空 = 清除。key 原样保存（不归一化，方便回看）。</summary>
        public static void SetPerPacketBullet(string key, string type)
        {
            try
            {
                if (string.IsNullOrEmpty(key)) return;
                string nk = NormKey(key);
                var parts = new System.Collections.Generic.List<string>();
                if (!string.IsNullOrEmpty(PerPacketBullet))
                {
                    foreach (var s in PerPacketBullet.Split(';'))
                    {
                        if (s.Length == 0) continue;
                        int c = s.IndexOf(':');
                        string k = c > 0 ? s.Substring(0, c) : s;
                        if (NormKey(k) == nk) continue;   // 旧配置剔除
                        parts.Add(s);
                    }
                }
                if (!string.IsNullOrEmpty(type)) parts.Add(key + ":" + type);
                PerPacketBullet = string.Join(";", parts.ToArray());
            }
            catch { }
        }

        /// <summary>取某个实体的个体级子弹配置；没配过返回 null。type="*" 表示随机种类。</summary>
        public static string GetPerEntityBullet(long id)
        {
            try
            {
                if (string.IsNullOrEmpty(PerEntityBullet)) return null;
                string k = id.ToString() + ":";
                int i = 0;
                while (i < PerEntityBullet.Length)
                {
                    int j = PerEntityBullet.IndexOf(';', i);
                    if (j < 0) j = PerEntityBullet.Length;
                    if (j - i > k.Length && string.CompareOrdinal(PerEntityBullet, i, k, 0, k.Length) == 0)
                        return PerEntityBullet.Substring(i + k.Length, j - i - k.Length);
                    i = j + 1;
                }
            }
            catch { }
            return null;
        }

        /// <summary>设置 / 清除某个实体的个体级子弹。type 传空 = 清除。</summary>
        public static void SetPerEntityBullet(long id, string type)
        {
            try
            {
                string prefix = id.ToString() + ":";
                var parts = new System.Collections.Generic.List<string>();
                if (!string.IsNullOrEmpty(PerEntityBullet))
                {
                    foreach (var s in PerEntityBullet.Split(';'))
                        if (s.Length > 0 && !s.StartsWith(prefix)) parts.Add(s);
                }
                if (!string.IsNullOrEmpty(type)) parts.Add(prefix + type);
                PerEntityBullet = string.Join(";", parts.ToArray());
            }
            catch { }
        }
        public static bool CanChooseAll = false;          // 所有关卡可选卡（强制 packetBankMethod=CHOOSE）
        public static bool UnlockPackets = false;          // 清除锁定卡牌（战斗中卡牌 _lock=false，独立开关）
        public static bool NoZombieSpawn = false;         // 禁止出僵尸（每帧删除场上僵尸）
        public static bool CustomLevelActive = false;     // 自制关卡模式（阳光豆赌博：卡槽只剩阳光豆、种下随机生成、3波僵尸）
        public static bool BossNoBow = false;             // 僵王不低头（HeadExited 拦截）
        public static bool NoThrowImp = false;            // 巨人禁止投掷小鬼（ImpThrower.SpawnImp 拦截）
        public static bool PerfMode = false;              // 性能优化模式（降低渲染/遍历开销，进游戏卡时开）
        public static int TextColorMode = 0;              // 文字颜色：0=彩虹律动 1=纯白 2=纯黑
        public static bool CannonNoCooldown = false;       // 炮类无冷却（玉米加农炮等 CannonComponent）
        public static bool IgnoreHouse = false;            // 无视僵尸进家（进家不失败）
        public static bool IgnoreWarningLine = false;      // 僵尸碰到警戒线不失败
        public static bool PlantSquash = false;            // 趣味：植物有节奏地被压扁/拉扁
        public static bool JellyMode = false;               // 果冻模式：Q弹基础上加左右摇摆抽搐
        public static bool ForceRain = false;              // 强制种子雨（任何关卡都有种子雨掉落植物卡）
        public static bool ForceFog = false;               // 强制迷雾（任何关卡都开启迷雾）
        public static bool IgnoreRedLine = false;          // 无视红线：警戒线（红线）区域也能种植物/僵尸
        public static bool SeedBankRandomZombie = false;   // 卡槽卡牌随机成僵尸（false=随机成植物）

        // ── 掉落卡牌（2026-09-24 B 组）──
        // ★ 这里存的是**卡牌本身**（不是改属性），所以三个值是一组：
        //   开不开、掉什么、掉几张。DropId 留空 = 每张都随机。
        public static bool ZombieDropCard = false;         // 僵尸死亡掉落卡牌
        public static string ZombieDropId = "";           // 掉的卡（留空=随机）
        public static int ZombieDropCount = 1;            // 掉几张
        public static bool PlantDropCard = false;          // 植物死亡掉落卡牌
        public static string PlantDropId = "";            // 掉的卡（留空=随机）
        public static int PlantDropCount = 1;             // 掉几张
        public static bool ShovelCherry = false;           // 铲子铲植物：随机在僵尸脚下生成樱桃炸弹
        public static bool BloverClearAll = false;          // 三叶草吹飞所有僵尸（种 Blover 时清空场上僵尸）
        public static int CannonMultiShot = 1;              // 炮类/投手一次发射数量（1=原版，2+ = 一次发射多枚）
        public static bool PlantFullRange = false;           // 全植物全图射程（任何位置都能攻击全图）
        public static bool CrystalInfinite = false;           // 无限水晶：CrystalNum=10亿（在线关卡兑换货币）
        public static bool WavePaused = false;                // 波次暂停（官方 CommandManager.debugWavePaused，波次不推进）
        public static int SpawnMultiplier = 1;                 // 刷怪倍数（1=原版，2+ = 每波僵尸数量翻倍）
        public static bool BungiFastGrab = false;              // 飞贼秒偷：飞贼一出现立即偷走最近植物并飞走
        public static bool BungiIgnoreUmbrella = false;        // 飞贼无视保护伞：保护伞挡不住飞贼偷取
        public static bool JackboxFastBomb = false;            // 小丑秒炸：小丑瞬移到目标面前立即爆炸（敌方炸植物/被魅惑炸僵尸）
        public static bool ZombiesFollowMouse = false;         // 全场僵尸吸附到鼠标（僵尸被拉向鼠标位置）
        public static bool BungiSpawnJackbox = false;          // 飞贼偷取后原地生成一个快要爆炸的小丑
        public static bool GlobalOverridesEnabled = false;     // 全局植物属性覆盖（plant_overrides.txt 所有关卡生效）
        public static bool ConsoleEnabled = true;              // 游戏原生作弊控制台（CommandManager，官方 debug=false 隐藏，MOD 强制开启）
        // ===== 刷出物篡改（锁定老虎机盲盒 / 种子雨 / 传送带 自动刷出的植物/僵尸内容） =====
        public static bool TrickEnabled = false;       // 总开关：按下方目标卡池锁定三类自动刷出内容
        public static bool TrickBox = false;           // 篡改老虎机(盲盒)转盘：转盘图案 + 中奖掉卡 = 目标池
        public static bool TrickRain = false;          // 篡改种子雨：天上掉的卡 = 目标池（仅掉卡型雨，掉阳光型不适用）
        public static bool TrickConveyor = false;      // 篡改传送带：传送带送的卡 = 目标池
        public static bool TrickFixedOnly = false;     // true=只固定第一张目标卡；false=在目标池内随机
        public static string TrickPool = "";          // 目标卡池（逗号/空格/换行分隔的植物或僵尸 ID；留空=不篡改）
        public static bool SeedBankEveryFrame = true;  // 卡槽卡牌随机：true=1帧1刷（极速闪换）；false=约每秒6次
        // ★ D 组：旧版固定跳过「正拿在手上/正在拖」的卡，导致手上那张永远不变。
        //   开这个开关后连手上的卡也一起随机（用户要求「手上也随机变」）。
        public static bool SeedBankHandRandom = true;
        // ★ D 组：罐子内容。默认 false = 罐子【生成时】就抽好了，罐内内容全程固定
        //   （隔着罐子/透视看到的就是砸出来那张，玩家可以据此选罐）。
        //   开 true = 恢复旧行为：每次砸开的瞬间再重抽一次。
        public static bool VaseRerollOnBreak = false;
        // ★ E 组：时停。PC 版按住 Shift 即停（松开恢复）；手机版不绑快捷键。
        public static bool TimeStopKeyEnabled = true;
        public static bool EngineLowRes = false;       // 低配渲染：把窗口渲染分辨率降到 1280 宽（stretch 等比缩放，帧率显著提升）
        // ★ 性能优化总开关：渲染(MSAA/屏幕空间AA/去色带) + 调度(物理tick/限帧/低处理器占用) + 音频(旁路总线效果器) + 内存(托管堆回收)
        //   全部由一个开关统一接管，避免子开关被「全关」逻辑清成 false 后主开关空转。
        public static bool PerfBoost = false;
        /// <summary>是否手动保存过（存档文件带 #manual 标记）。启动时未手动保存过 → 全部功能默认关闭。</summary>
        public static bool ManualSaved;
        private static readonly string SavePath = @"mod\modsettings.txt";
        public static readonly string SaveDir = @"mod\";   // 其他存档文件目录（plantmods.json 等）

        /// <summary>保存设置到文件（攻速/血量/魅惑等持久化，重进游戏不丢）。</summary>
        public static void Save()
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("#manual");   // 手动保存标记：下次启动恢复该配置（否则默认全部关闭）
                sb.AppendLine("PlantAttackSpeed=" + PlantAttackSpeed.ToString("0.###"));
                sb.AppendLine("ZombieAttackSpeed=" + ZombieAttackSpeed.ToString("0.###"));
                sb.AppendLine("PlantHP=" + PlantHP.ToString("0.###"));
                sb.AppendLine("ZombieHP=" + ZombieHP.ToString("0.###"));
                sb.AppendLine("PlantInvincible=" + PlantInvincible);
                sb.AppendLine("ZombieInvincible=" + ZombieInvincible);
                sb.AppendLine("CharmPlant=" + CharmPlant);
                sb.AppendLine("CharmZombie=" + CharmZombie);
                sb.AppendLine("BossCharmAura=" + BossCharmAura);
                sb.AppendLine("BossCharmRadius=" + BossCharmRadius);
                sb.AppendLine("BulletTrack=" + BulletTrack);
                sb.AppendLine("BulletFollowMouse=" + BulletFollowMouse);
                sb.AppendLine("BulletRandom=" + BulletRandom);
                sb.AppendLine("PlantAutoFire=" + PlantAutoFire);
                sb.AppendLine("PlantColumn=" + PlantColumn);
                sb.AppendLine("NoSleep=" + NoSleep);
                sb.AppendLine("ClearCrater=" + ClearCrater);
                sb.AppendLine("ConveyorFast=" + ConveyorFast);
                sb.AppendLine("RainFast=" + RainFast);
                sb.AppendLine("VaseRandom=" + VaseRandom);
                sb.AppendLine("SeedBankRandom=" + SeedBankRandom);
                sb.AppendLine("ZombieDropCard=" + ZombieDropCard);
                sb.AppendLine("ZombieDropId=" + ZombieDropId);
                sb.AppendLine("ZombieDropCount=" + ZombieDropCount);
                sb.AppendLine("PlantDropCard=" + PlantDropCard);
                sb.AppendLine("PlantDropId=" + PlantDropId);
                sb.AppendLine("PlantDropCount=" + PlantDropCount);
                sb.AppendLine("PlantOverlap=" + PlantOverlap);
                sb.AppendLine("IgnoreTerrain=" + IgnoreTerrain);
                sb.AppendLine("IgnorePurple=" + IgnorePurple);
                sb.AppendLine("FogESP=" + FogESP);
                sb.AppendLine("ZombieColor=" + ZombieColor);
                sb.AppendLine("ZombieDance=" + ZombieDance);
                sb.AppendLine("PlantNoAttack=" + PlantNoAttack);
                sb.AppendLine("ZombieNoAttack=" + ZombieNoAttack);
                sb.AppendLine("ZombieNoMove=" + ZombieNoMove);
                sb.AppendLine("GloveMode=" + GloveMode);
                sb.AppendLine("MiddlePickup=" + MiddlePickup);
                sb.AppendLine("PickupToHand=" + PickupToHand);
                sb.AppendLine("PlantTriple=" + PlantTriple);
                sb.AppendLine("NoCostRise=" + NoCostRise);
                sb.AppendLine("ZeroCost=" + ZeroCost);
                sb.AppendLine("BulletType=" + BulletType);
                sb.AppendLine("TasSpeed=" + TasSpeed.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("SlotMode=" + SlotMode);
                sb.AppendLine("SlotInstant=" + SlotInstant);
                sb.AppendLine("SlotSunMin=" + SlotSunMin);
                sb.AppendLine("SlotSunMax=" + SlotSunMax);
                sb.AppendLine("SlotCount=" + SlotCount);
                sb.AppendLine("SlotPool=" + SlotPool);
                sb.AppendLine("PerEntityBullet=" + PerEntityBullet);
                sb.AppendLine("PerPacketBullet=" + PerPacketBullet);
                sb.AppendLine("CanChooseAll=" + CanChooseAll);
                sb.AppendLine("UnlockPackets=" + UnlockPackets);
                sb.AppendLine("NoZombieSpawn=" + NoZombieSpawn);
                sb.AppendLine("BossNoBow=" + BossNoBow);
                sb.AppendLine("NoThrowImp=" + NoThrowImp);
                sb.AppendLine("PerfMode=" + PerfMode);
                sb.AppendLine("TextColorMode=" + TextColorMode);
                sb.AppendLine("GameSpeed=" + GameSpeed.ToString("0.###"));
                sb.AppendLine("NoCooldown=" + NoCooldown);
                sb.AppendLine("AlmanacAll=" + AlmanacAll);
                sb.AppendLine("CannonNoCooldown=" + CannonNoCooldown);
                sb.AppendLine("IgnoreHouse=" + IgnoreHouse);
                sb.AppendLine("IgnoreWarningLine=" + IgnoreWarningLine);
                sb.AppendLine("PlantSquash=" + PlantSquash);
                sb.AppendLine("JellyMode=" + JellyMode);
                sb.AppendLine("ForceRain=" + ForceRain);
                sb.AppendLine("ForceFog=" + ForceFog);
                sb.AppendLine("IgnoreRedLine=" + IgnoreRedLine);
                sb.AppendLine("SeedBankRandomZombie=" + SeedBankRandomZombie);
                sb.AppendLine("ShovelCherry=" + ShovelCherry);
                sb.AppendLine("BloverClearAll=" + BloverClearAll);
                sb.AppendLine("CannonMultiShot=" + CannonMultiShot);
                sb.AppendLine("PlantFullRange=" + PlantFullRange);
                sb.AppendLine("CrystalInfinite=" + CrystalInfinite);
                sb.AppendLine("WavePaused=" + WavePaused);
                sb.AppendLine("SpawnMultiplier=" + SpawnMultiplier);
                sb.AppendLine("BungiFastGrab=" + BungiFastGrab);
                sb.AppendLine("BungiIgnoreUmbrella=" + BungiIgnoreUmbrella);
                sb.AppendLine("JackboxFastBomb=" + JackboxFastBomb);
                sb.AppendLine("ZombiesFollowMouse=" + ZombiesFollowMouse);
                sb.AppendLine("BungiSpawnJackbox=" + BungiSpawnJackbox);
                sb.AppendLine("GlobalOverridesEnabled=" + GlobalOverridesEnabled);
                sb.AppendLine("ConsoleEnabled=" + ConsoleEnabled);
                sb.AppendLine("TrickEnabled=" + TrickEnabled);
                sb.AppendLine("TrickBox=" + TrickBox);
                sb.AppendLine("TrickRain=" + TrickRain);
                sb.AppendLine("TrickConveyor=" + TrickConveyor);
                sb.AppendLine("TrickFixedOnly=" + TrickFixedOnly);
                sb.AppendLine("TrickPool=" + TrickPool);
                sb.AppendLine("SeedBankEveryFrame=" + SeedBankEveryFrame);
                sb.AppendLine("SeedBankHandRandom=" + SeedBankHandRandom);
                sb.AppendLine("VaseRerollOnBreak=" + VaseRerollOnBreak);
                sb.AppendLine("TimeStopKeyEnabled=" + TimeStopKeyEnabled);
                sb.AppendLine("EngineLowRes=" + EngineLowRes);
                sb.AppendLine("PerfBoost=" + PerfBoost);
                // ===== 补全：主开关/无限资源/ESP/趣味 等持久化（重进游戏保持开启状态） =====
                sb.AppendLine("Enabled=" + Enabled);
                sb.AppendLine("FunEnabled=" + FunEnabled);
                sb.AppendLine("BGEnabled=" + BGEnabled);
                sb.AppendLine("InfiniteSun=" + InfiniteSun);
                sb.AppendLine("InfiniteCoin=" + InfiniteCoin);
                sb.AppendLine("ESPEnabled=" + ESPEnabled);
                sb.AppendLine("ESPZombie=" + ESPZombie);
                sb.AppendLine("ESPPlant=" + ESPPlant);
                sb.AppendLine("VaseESP=" + VaseESP);
                sb.AppendLine("ChomperFastSwallow=" + ChomperFastSwallow);
                sb.AppendLine("Speed=" + Speed.ToString("0.###"));
                sb.AppendLine("Style=" + Style);
                sb.AppendLine("ZombieScale=" + ZombieScale.ToString("0.###"));
                sb.AppendLine("PlantScale=" + PlantScale.ToString("0.###"));
                sb.AppendLine("DanmakuSpeed=" + DanmakuSpeed.ToString("0.###"));
                sb.AppendLine("CustomMessages=" + CustomMessages);
                // 注意：Godot 导出裁剪了 System.IO.File 部分方法（ReadAllLines MissingMethod），改用 Godot.FileAccess
                var fa = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Write);
                if (fa != null)
                {
                    fa.StoreString(sb.ToString());
                    fa.Close();
                }
            }
            catch { }
        }

        /// <summary>从文件加载设置（Bootstrap.Init 时调用）。</summary>
        public static void Load()
        {
            ManualSaved = false;
            try
            {
                if (!Godot.FileAccess.FileExists(SavePath)) return;
                var fa = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return;
                string all = fa.GetAsText();
                fa.Close();
                if (all.IndexOf("#manual", System.StringComparison.Ordinal) >= 0) ManualSaved = true;
                foreach (var line in all.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.None))
                {
                    var idx = line.IndexOf('=');
                    if (idx <= 0) continue;
                    string k = line.Substring(0, idx).Trim();
                    string v = line.Substring(idx + 1).Trim();
                    bool b; float f;
                    switch (k)
                    {
                        case "PlantAttackSpeed": if (float.TryParse(v, out f)) PlantAttackSpeed = f; break;
                        case "ZombieAttackSpeed": if (float.TryParse(v, out f)) ZombieAttackSpeed = f; break;
                        case "PlantHP": if (float.TryParse(v, out f)) PlantHP = f; break;
                        case "ZombieHP": if (float.TryParse(v, out f)) ZombieHP = f; break;
                        case "PlantInvincible": if (bool.TryParse(v, out b)) PlantInvincible = b; break;
                        case "ZombieInvincible": if (bool.TryParse(v, out b)) ZombieInvincible = b; break;
                        case "CharmPlant": if (bool.TryParse(v, out b)) CharmPlant = b; break;
                        case "CharmZombie": if (bool.TryParse(v, out b)) CharmZombie = b; break;
                        case "BossCharmAura": if (bool.TryParse(v, out b)) BossCharmAura = b; break;
                        case "BossCharmRadius": if (float.TryParse(v, out f)) BossCharmRadius = f; break;
                        case "BulletTrack": if (bool.TryParse(v, out b)) BulletTrack = b; break;
                        case "BulletFollowMouse": if (bool.TryParse(v, out b)) BulletFollowMouse = b; break;
                        case "BulletRandom": if (bool.TryParse(v, out b)) BulletRandom = b; break;
                        case "PlantAutoFire": if (bool.TryParse(v, out b)) PlantAutoFire = b; break;
                        case "PlantColumn": if (bool.TryParse(v, out b)) PlantColumn = b; break;
                        case "NoSleep": if (bool.TryParse(v, out b)) NoSleep = b; break;
                        case "ClearCrater": if (bool.TryParse(v, out b)) ClearCrater = b; break;
                        case "ConveyorFast": if (bool.TryParse(v, out b)) ConveyorFast = b; break;
                        case "RainFast": if (bool.TryParse(v, out b)) RainFast = b; break;
                        case "VaseRandom": if (bool.TryParse(v, out b)) VaseRandom = b; break;
                        case "SeedBankRandom": if (bool.TryParse(v, out b)) SeedBankRandom = b; break;
                        case "ZombieDropCard": if (bool.TryParse(v, out b)) ZombieDropCard = b; break;
                        case "ZombieDropId": ZombieDropId = v; break;
                        case "ZombieDropCount": { int n; if (int.TryParse(v, out n)) ZombieDropCount = n; break; }
                        case "PlantDropCard": if (bool.TryParse(v, out b)) PlantDropCard = b; break;
                        case "PlantDropId": PlantDropId = v; break;
                        case "PlantDropCount": { int n; if (int.TryParse(v, out n)) PlantDropCount = n; break; }
                        case "PlantOverlap": if (bool.TryParse(v, out b)) PlantOverlap = b; break;
                        case "IgnoreTerrain": if (bool.TryParse(v, out b)) IgnoreTerrain = b; break;
                        case "IgnorePurple": if (bool.TryParse(v, out b)) IgnorePurple = b; break;
                        case "FogESP": if (bool.TryParse(v, out b)) FogESP = b; break;
                        case "ZombieColor": if (bool.TryParse(v, out b)) ZombieColor = b; break;
                        case "ZombieDance": if (bool.TryParse(v, out b)) ZombieDance = b; break;
                        case "PlantNoAttack": if (bool.TryParse(v, out b)) PlantNoAttack = b; break;
                        case "ZombieNoAttack": if (bool.TryParse(v, out b)) ZombieNoAttack = b; break;
                        case "ZombieNoMove": if (bool.TryParse(v, out b)) ZombieNoMove = b; break;
                        case "GloveMode": if (bool.TryParse(v, out b)) GloveMode = b; break;
                        case "MiddlePickup": if (bool.TryParse(v, out b)) MiddlePickup = b; break;
                        case "PickupToHand": if (bool.TryParse(v, out b)) PickupToHand = b; break;
                        case "PlantTriple": if (bool.TryParse(v, out b)) PlantTriple = b; break;
                        case "NoCostRise": if (bool.TryParse(v, out b)) NoCostRise = b; break;
                        case "ZeroCost": if (bool.TryParse(v, out b)) ZeroCost = b; break;
                        case "BulletType": BulletType = v; break;
                        case "TasSpeed": if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tf)) TasSpeed = tf; break;
                        case "SlotMode": if (int.TryParse(v, out var slm)) SlotMode = slm; break;
                        case "SlotInstant": if (bool.TryParse(v, out var sli)) SlotInstant = sli; break;
                        case "SlotSunMin": if (int.TryParse(v, out var sl1)) SlotSunMin = sl1; break;
                        case "SlotSunMax": if (int.TryParse(v, out var sl2)) SlotSunMax = sl2; break;
                        case "SlotCount": if (int.TryParse(v, out var sl3)) SlotCount = sl3; break;
                        case "SlotPool": { SlotPool = v; Slot.SetPool(v); break; }
                        case "PerEntityBullet": PerEntityBullet = v; break;
                        case "PerPacketBullet": PerPacketBullet = v; break;
                        case "CanChooseAll": if (bool.TryParse(v, out b)) CanChooseAll = b; break;
                        case "UnlockPackets": if (bool.TryParse(v, out b)) UnlockPackets = b; break;
                        case "NoZombieSpawn": if (bool.TryParse(v, out b)) NoZombieSpawn = b; break;
                        case "BossNoBow": if (bool.TryParse(v, out b)) BossNoBow = b; break;
                        case "NoThrowImp": if (bool.TryParse(v, out b)) NoThrowImp = b; break;
                        case "PerfMode": if (bool.TryParse(v, out b)) PerfMode = b; break;
                        case "TextColorMode": if (int.TryParse(v, out var iv)) TextColorMode = iv; break;
                        case "GameSpeed": if (float.TryParse(v, out f)) GameSpeed = f; break;
                        case "NoCooldown": if (bool.TryParse(v, out b)) NoCooldown = b; break;
                        case "AlmanacAll": if (bool.TryParse(v, out b)) AlmanacAll = b; break;
                        case "CannonNoCooldown": if (bool.TryParse(v, out b)) CannonNoCooldown = b; break;
                        case "IgnoreHouse": if (bool.TryParse(v, out b)) IgnoreHouse = b; break;
                        case "IgnoreWarningLine": if (bool.TryParse(v, out b)) IgnoreWarningLine = b; break;
                        case "PlantSquash": if (bool.TryParse(v, out b)) PlantSquash = b; break;
                        case "JellyMode": if (bool.TryParse(v, out b)) JellyMode = b; break;
                        case "ForceRain": if (bool.TryParse(v, out b)) ForceRain = b; break;
                        case "ForceFog": if (bool.TryParse(v, out b)) ForceFog = b; break;
                        case "IgnoreRedLine": if (bool.TryParse(v, out b)) IgnoreRedLine = b; break;
                        case "SeedBankRandomZombie": if (bool.TryParse(v, out b)) SeedBankRandomZombie = b; break;
                        case "ShovelCherry": if (bool.TryParse(v, out b)) ShovelCherry = b; break;
                        case "BloverClearAll": if (bool.TryParse(v, out b)) BloverClearAll = b; break;
                        case "CannonMultiShot": if (int.TryParse(v, out var cm)) CannonMultiShot = cm; break;
                        case "PlantFullRange": if (bool.TryParse(v, out b)) PlantFullRange = b; break;
                        case "CrystalInfinite": if (bool.TryParse(v, out b)) CrystalInfinite = b; break;
                        case "WavePaused": if (bool.TryParse(v, out b)) WavePaused = b; break;
                        case "SpawnMultiplier": if (int.TryParse(v, out var sm)) SpawnMultiplier = sm; break;
                        case "BungiFastGrab": if (bool.TryParse(v, out b)) BungiFastGrab = b; break;
                        case "BungiIgnoreUmbrella": if (bool.TryParse(v, out b)) BungiIgnoreUmbrella = b; break;
                        case "JackboxFastBomb": if (bool.TryParse(v, out b)) JackboxFastBomb = b; break;
                        case "ZombiesFollowMouse": if (bool.TryParse(v, out b)) ZombiesFollowMouse = b; break;
                        case "BungiSpawnJackbox": if (bool.TryParse(v, out b)) BungiSpawnJackbox = b; break;
                        case "GlobalOverridesEnabled": if (bool.TryParse(v, out b)) GlobalOverridesEnabled = b; break;
                        case "ConsoleEnabled": if (bool.TryParse(v, out b)) ConsoleEnabled = b; break;
                        case "TrickEnabled": if (bool.TryParse(v, out b)) TrickEnabled = b; break;
                        case "TrickBox": if (bool.TryParse(v, out b)) TrickBox = b; break;
                        case "TrickRain": if (bool.TryParse(v, out b)) TrickRain = b; break;
                        case "TrickConveyor": if (bool.TryParse(v, out b)) TrickConveyor = b; break;
                        case "TrickFixedOnly": if (bool.TryParse(v, out b)) TrickFixedOnly = b; break;
                        case "TrickPool": TrickPool = v; break;
                        case "SeedBankEveryFrame": if (bool.TryParse(v, out b)) SeedBankEveryFrame = b; break;
                        case "SeedBankHandRandom": if (bool.TryParse(v, out b)) SeedBankHandRandom = b; break;
                        case "VaseRerollOnBreak": if (bool.TryParse(v, out b)) VaseRerollOnBreak = b; break;
                        case "TimeStopKeyEnabled": if (bool.TryParse(v, out b)) TimeStopKeyEnabled = b; break;
                        case "EngineLowRes": if (bool.TryParse(v, out b)) EngineLowRes = b; break;
                        case "PerfBoost": if (bool.TryParse(v, out b)) PerfBoost = b; break;
                        case "Enabled": if (bool.TryParse(v, out b)) Enabled = b; break;
                        case "FunEnabled": if (bool.TryParse(v, out b)) FunEnabled = b; break;
                        case "BGEnabled": if (bool.TryParse(v, out b)) BGEnabled = b; break;
                        case "InfiniteSun": if (bool.TryParse(v, out b)) InfiniteSun = b; break;
                        case "InfiniteCoin": if (bool.TryParse(v, out b)) InfiniteCoin = b; break;
                        case "ESPEnabled": if (bool.TryParse(v, out b)) ESPEnabled = b; break;
                        case "ESPZombie": if (bool.TryParse(v, out b)) ESPZombie = b; break;
                        case "ESPPlant": if (bool.TryParse(v, out b)) ESPPlant = b; break;
                        case "VaseESP": if (bool.TryParse(v, out b)) VaseESP = b; break;
                        case "ChomperFastSwallow": if (bool.TryParse(v, out b)) ChomperFastSwallow = b; break;
                        case "Speed": if (float.TryParse(v, out f)) Speed = f; break;
                        case "Style": if (int.TryParse(v, out var st)) Style = st; break;
                        case "ZombieScale": if (float.TryParse(v, out f)) ZombieScale = f; break;
                        case "PlantScale": if (float.TryParse(v, out f)) PlantScale = f; break;
                        case "DanmakuSpeed": if (float.TryParse(v, out f)) DanmakuSpeed = f; break;
                        case "CustomMessages": CustomMessages = v; break;
                    }
                }
            }
            catch { }
        }

        /// <summary>恢复全部字段为默认值（"一键全部关闭"用）。</summary>
        public static void ResetAll()
        {
            Enabled = false; Speed = 0.4f; Style = 0;
            FunEnabled = true; BGEnabled = true; GameSpeed = 1.0f;
            CustomMessages = "";
            InfiniteSun = false; InfiniteCoin = false;
            ESPEnabled = false; ESPZombie = true; ESPPlant = false;
            ZombieScale = 1.0f; PlantScale = 1.0f; VaseESP = true;
            DanmakuSpeed = 1.0f;
            NoCooldown = false; AlmanacAll = false;
            PlantOverlap = true; IgnoreTerrain = true; IgnorePurple = false;
            PlantAttackSpeed = 1.0f; ZombieAttackSpeed = 1.0f;
            PlantHP = 1.0f; ZombieHP = 1.0f;
            PlantInvincible = false; ZombieInvincible = false;
            CharmPlant = false; CharmZombie = false;
            BossCharmAura = false; BossCharmRadius = 3.0f;
            BulletTrack = false; BulletFollowMouse = false; BulletRandom = false;
            PlantAutoFire = false; FogESP = false; PlantColumn = false;
            NoSleep = false; ClearCrater = false; ConveyorFast = false; RainFast = false;
            VaseRandom = false; SeedBankRandom = false;
            SeedBankHandRandom = true; VaseRerollOnBreak = false;
            TimeStopKeyEnabled = true;
            ShovelCherry = false; BloverClearAll = false; CannonMultiShot = 1;
            ZombieColor = false; ZombieDance = false;
            PlantNoAttack = false; ZombieNoAttack = false; ZombieNoMove = false;
            GloveMode = false; PlantTriple = false; NoCostRise = false; ZeroCost = false;
            BulletType = ""; CanChooseAll = false; NoZombieSpawn = false;
            BossNoBow = false; NoThrowImp = false;
            PerfMode = false; TextColorMode = 0;
            CannonNoCooldown = false; IgnoreHouse = false;
            IgnoreWarningLine = false; PlantSquash = false; JellyMode = false;
            ForceRain = false; ForceFog = false; IgnoreRedLine = false; SeedBankRandomZombie = false;
            ShovelCherry = false;
            BungiFastGrab = false; BungiIgnoreUmbrella = false;
            JackboxFastBomb = false; ZombiesFollowMouse = false; BungiSpawnJackbox = false;
            ChomperFastSwallow = false;
            GlobalOverridesEnabled = false;
            TrickEnabled = false; TrickBox = false; TrickRain = false; TrickConveyor = false;
            TrickFixedOnly = false; TrickPool = ""; SeedBankEveryFrame = true; EngineLowRes = false;
            PerfBoost = false;
        }

        /// <summary>彻底全关：所有功能开关（含默认开的美化项）复位 + 数值复位。启动时调用，默认全部关闭。</summary>
        public static void ForceAllOff()
        {
            foreach (var f in typeof(ModSettings).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                if (!f.IsLiteral && f.FieldType == typeof(bool))
                    f.SetValue(null, false);
            GameSpeed = 1f; PlantAttackSpeed = 1f; ZombieAttackSpeed = 1f;
            PlantHP = 1f; ZombieHP = 1f; ZombieScale = 1f; PlantScale = 1f;
            CannonMultiShot = 1; SpawnMultiplier = 1; BulletType = ""; CustomMessages = "";
        }

        /// <summary>是否有任何战斗/功能开关开启（GameCheats.OnFrame 总开关快速路径用）。
        /// 全关时每帧零遍历零反射直接退出——战斗场景最受益。
        /// 不含 Enabled(律动)/PerfMode/TextColorMode/GameSpeed/ESP/Fun/BG——那些由 GlobalColor 层处理。</summary>
        public static bool AnyModActive()
        {
            return InfiniteSun || InfiniteCoin || NoCooldown || AlmanacAll || IgnorePurple ||
                   FogESP || ClearCrater || ConveyorFast || RainFast || VaseRandom || SeedBankRandom ||
                   ZombieColor || ZombieDance || BulletFollowMouse || PlantAutoFire ||
                   BulletTrack || BulletRandom ||
                   PlantAttackSpeed != 1f || ZombieAttackSpeed != 1f || PlantHP != 1f || ZombieHP != 1f ||
                   PlantInvincible || ZombieInvincible || CharmPlant || CharmZombie ||
                   PlantNoAttack || ZombieNoAttack || ZombieNoMove || GloveMode || MiddlePickup || PlantTriple ||
                   NoCostRise || ZeroCost || BulletType.Length > 0 || CanChooseAll ||
                   NoZombieSpawn || BossNoBow || NoThrowImp || CannonNoCooldown || IgnoreHouse ||
                   IgnoreWarningLine || PlantSquash || JellyMode || ForceRain || ForceFog || IgnoreRedLine ||
                   SeedBankRandomZombie || ShovelCherry || BloverClearAll || CannonMultiShot > 1 ||
                   PlantFullRange || CrystalInfinite || WavePaused || SpawnMultiplier > 1 ||
                   BungiFastGrab || BungiIgnoreUmbrella || JackboxFastBomb || ZombiesFollowMouse || BungiSpawnJackbox ||
                   GlobalOverridesEnabled || ConsoleEnabled || TrickEnabled || TrickBox || TrickRain || TrickConveyor;
        }

        public const string Version = "26.12.5";    // mod 版本号（当天日期 yy.M.d）
    }
}
