// 功能表（纯数据）：页面 + 每项的名称/描述/控件类型
// 字段名必须与 MOD 端 ModSettings 完全一致
#pragma once
#include <string>
#include <vector>

enum Ctl {
    CTL_SWITCH,
    CTL_SLIDER,
    CTL_CHOICE,
    CTL_ACTION,   // /cmd?name=<字段名>
    CTL_CMDPATH,  // 固定 /cmd 路径
    CTL_NUM,      // 弹窗输入数字
    CTL_TEXT,     // 弹窗输入文本
    CTL_LOCAL,    // 本地动作
    CTL_SHEET,    // 二级面板
};

enum LocalAct {
    LA_BACKUP,
    LA_RESTORE_LATEST,
    LA_OPEN_SAVEDIR,
    LA_OPEN_BILI,
    LA_OPEN_GITHUB,
    LA_OPEN_DOCS,
    LA_MODDIR,
    LA_GOTO_LOG,
    LA_EXIT,
};

enum SheetKind {
    SK_GLOBAL_BULLET,
    SK_PLANT_BULLET,
    SK_ZOMBIE_BULLET,
    SK_TRICKPOOL,
    SK_SLOT_POOL,
    SK_GARDEN_CATALOG,
    SK_CUSTOM_PLANT,
    SK_ENTITY,
    SK_NET,
    SK_CMD,
    SK_SAVE,
    SK_MODS,
};

enum NumApply { NA_ADD_SUN, NA_CURRENCY };

enum PageKind { PK_ROWS, PK_LOG, PK_SPAWN, PK_BOARD };

struct Opt {
    const char* label;
    int val;
};

struct Item {
    const char* name = "";
    const char* zh = "";
    const char* desc = "";
    Ctl ctl = CTL_ACTION;
    // slider
    float fmin = 0, fmax = 1, fstep = 1;
    const char* suffix = "";
    // choice
    const Opt* opts = nullptr;
    int nopts = 0;
    // cmd path / 文本默认值
    const char* path = "";
    const char* tdef = "";
    // number prompt
    int ndef = 0, nmin = 0, nmax = 0;
    const char* nhint = "";
    int apply = NA_ADD_SUN;
    // local / sheet
    int act = 0;
};

struct Page {
    std::string key, title, sub;
    PageKind kind = PK_ROWS;
    std::vector<Item> items;
};

// ---------------- 构造辅助 ----------------
inline Item SW(const char* n, const char* z, const char* d) {
    Item i; i.name = n; i.zh = z; i.desc = d; i.ctl = CTL_SWITCH; return i;
}
inline Item ACT(const char* n, const char* z, const char* d) {
    Item i; i.name = n; i.zh = z; i.desc = d; i.ctl = CTL_ACTION; return i;
}
inline Item CMD(const char* n, const char* z, const char* d, const char* p) {
    Item i; i.name = n; i.zh = z; i.desc = d; i.ctl = CTL_CMDPATH; i.path = p; return i;
}
inline Item SLD(const char* n, const char* z, const char* d, float mn, float mx, float st, const char* suf) {
    Item i; i.name = n; i.zh = z; i.desc = d; i.ctl = CTL_SLIDER;
    i.fmin = mn; i.fmax = mx; i.fstep = st; i.suffix = suf; return i;
}
inline Item NUM(const char* n, const char* z, const char* d, int apply, const char* hint, int def, int mn, int mx) {
    Item i; i.name = n; i.zh = z; i.desc = d; i.ctl = CTL_NUM;
    i.apply = apply; i.nhint = hint; i.ndef = def; i.nmin = mn; i.nmax = mx; return i;
}
inline Item CH(const char* n, const char* z, const char* d, const Opt* o, int cnt) {
    Item i; i.name = n; i.zh = z; i.desc = d; i.ctl = CTL_CHOICE; i.opts = o; i.nopts = cnt; return i;
}
inline Item TXT(const char* n, const char* z, const char* d, const char* def) {
    Item i; i.name = n; i.zh = z; i.desc = d; i.ctl = CTL_TEXT; i.tdef = def; return i;
}
inline Item LOC(const char* n, const char* z, const char* d, LocalAct a) {
    Item i; i.name = n; i.zh = z; i.desc = d; i.ctl = CTL_LOCAL; i.act = a; return i;
}
inline Item SHT(const char* n, const char* z, const char* d, SheetKind k) {
    Item i; i.name = n; i.zh = z; i.desc = d; i.ctl = CTL_SHEET; i.act = k; return i;
}

inline std::vector<Page> BuildPages() {
    std::vector<Page> pages;

    // ---- 首页
    Page home{"home", "首页", "连接状态与快捷操作", PK_ROWS, {}};
    home.items = {
        SW("PerfBoost", "性能优化", "降低游戏资源占用"),
        CMD("SaveSettings", "保存设置", "把当前配置写入磁盘", "/cmd?name=SaveSettings"),
        CMD("PerfGc", "回收内存", "手动触发一次 GC", "/cmd?name=PerfGc"),
        NUM("AddSunCustom", "自定义加阳光", "可填负数，最少减到 0", NA_ADD_SUN, "增加多少阳光（可为负）", 500, -999999, 999999),
        SLD("GameSpeed", "游戏速度", "整体时间倍率", 0.5f, 20.f, 0.5f, "x"),
    };
    pages.push_back(home);

    // ---- 经济
    Page money{"money", "经济", "阳光、金币与掉落", PK_ROWS, {}};
    money.items = {
        SW("InfiniteSun", "无限阳光", "阳光数量不再减少"),
        SW("InfiniteCoin", "无限金币", "金币数量不再减少"),
        SW("ZeroCost", "零消费", "种植物不扣阳光"),
        SW("NoCostRise", "卡价不涨价", "卡片价格保持初始值"),
        SW("CrystalInfinite", "无限水晶", "水晶数量不再减少"),
        NUM("AddSunCustom", "自定义加阳光", "可填负数，最少减到 0", NA_ADD_SUN, "增加多少阳光（可为负）", 500, -999999, 999999),
        NUM("SpawnSilver", "刷银币", "直接生成到背包", NA_CURRENCY, "数量（1-200）", 10, 1, 200),
        NUM("SpawnGold", "刷金币", "直接生成到背包", NA_CURRENCY, "数量（1-200）", 10, 1, 200),
        NUM("SpawnDiamond", "刷钻石", "直接生成到背包", NA_CURRENCY, "数量（1-200）", 10, 1, 200),
        CMD("SpawnPurse", "掉钱袋", "掉在场地中间，走过去吃", "/cmd?name=SpawnAward&tag=Purse"),
        CMD("SpawnTrophy", "掉奖杯", "掉在场地中间，走过去吃", "/cmd?name=SpawnAward&tag=Trophy"),
    };
    pages.push_back(money);

    // ---- 战斗
    Page battle{"battle", "战斗", "攻防数值与自动开火", PK_ROWS, {}};
    battle.items = {
        SW("PlantInvincible", "植物无敌", "植物不再受到伤害"),
        SW("ZombieInvincible", "僵尸无敌", "僵尸不再受到伤害"),
        SW("PlantNoAttack", "植物无法攻击", "植物停止开火"),
        SW("ZombieNoAttack", "僵尸无法攻击", "僵尸停止啃咬"),
        SW("ZombieNoMove", "僵尸无法移动", "僵尸原地不动"),
        SW("CharmPlant", "魅惑植物", "植物转为己方"),
        SW("CharmZombie", "魅惑僵尸", "僵尸转为己方"),
        SW("PlantAutoFire", "自动开火", "植物无需目标即开火"),
        SW("PlantFullRange", "全图射程", "射程覆盖整行"),
        SW("BulletTrack", "子弹追踪", "子弹自动跟踪目标"),
        SW("BulletFollowMouse", "子弹跟随鼠标", "子弹飞向鼠标位置"),
        SW("BulletRandom", "随机子弹", "每次发射随机子弹"),
        SLD("PlantAttackSpeed", "植物攻速", "按倍率缩放攻击间隔", 1.f, 1000.f, 0.5f, "×"),
        SLD("ZombieAttackSpeed", "僵尸攻速", "按倍率缩放啃咬间隔", 1.f, 1000.f, 0.5f, "×"),
        SLD("PlantHP", "植物血量", "倍数放大植物生命", 1.f, 100.f, 1.f, "×"),
        SLD("ZombieHP", "僵尸血量", "倍数放大僵尸生命", 1.f, 100.f, 1.f, "×"),
        SW("CannonNoCooldown", "炮类无冷却", "玉米炮等不再冷却"),
        SLD("CannonMultiShot", "炮类多弹", "每发炮弹数量", 1.f, 100.f, 1.f, "×"),
        SW("ShovelCherry", "铲子铲出樱桃", "铲掉植物时触发爆炸"),
        SW("BloverClearAll", "三叶草吹飞", "三叶草吹飞全屏"),
        ACT("KillAllZombies", "秒杀全部僵尸", "清空当前场上僵尸"),
        ACT("KillAllPlants", "秒杀全部植物", "清空当前场上植物"),
    };
    pages.push_back(battle);

    // ---- 种植
    Page plant{"plant", "种植", "种卡规则与放置方式", PK_ROWS, {}};
    plant.items = {
        SW("NoCooldown", "卡片无冷却", "种子卡不再冷却"),
        SW("PlantOverlap", "植物重叠", "同一格可叠多个植物"),
        SW("IgnoreTerrain", "无视地形", "任意地形都能种"),
        SW("IgnorePurple", "无视紫卡", "紫卡限制失效"),
        SW("PlantColumn", "一列种植", "种一次铺满整列"),
        SW("PlantTriple", "三倍种植", "一次放置三株"),
        SW("NoSleep", "蘑菇不睡觉", "白天蘑菇也生效"),
        SW("CanChooseAll", "全关可选卡", "选卡不限当前关卡"),
        SW("UnlockPackets", "清除锁定卡", "解锁被锁住的卡"),
        SW("IgnoreRedLine", "无视红线", "可以种到红线左侧"),
        SW("GloveMode", "手套挪动", "随时挪动已种植物"),
        SW("MiddlePickup", "中键复制到卡槽", "鼠标中键复制植物到卡槽"),
    };
    pages.push_back(plant);

    // ---- 僵尸
    Page zombie{"zombie", "僵尸", "刷怪行为与特殊僵尸", PK_ROWS, {}};
    zombie.items = {
        SW("NoZombieSpawn", "禁止出僵尸", "关卡不再刷怪"),
        SW("BossNoBow", "僵王不低头", "僵王不再释放技能"),
        SW("NoThrowImp", "巨人不投小鬼", "巨人不再投掷"),
        SW("IgnoreHouse", "无视进家", "僵尸进屋不判负"),
        SW("IgnoreWarningLine", "无视警戒线", "越过警戒线不判负"),
        SW("WavePaused", "波次暂停", "暂停刷怪计时"),
        SLD("SpawnMultiplier", "刷怪倍数", "每波生成数量倍数", 1.f, 10.f, 1.f, "×"),
        SW("BungiFastGrab", "飞贼秒偷", "蹦极贼瞬间抓走"),
        SW("BungiIgnoreUmbrella", "无视保护伞", "保护伞不再阻挡"),
        SW("JackboxFastBomb", "小丑秒炸", "玩偶匣立即爆炸"),
        SW("BungiSpawnJackbox", "飞贼生小丑", "蹦极贼抓取后留小丑"),
        SW("ZombiesFollowMouse", "僵尸吸附鼠标", "僵尸走向鼠标位置"),
    };
    pages.push_back(zombie);

    // ---- 花园
    Page garden{"garden", "花园", "禅境花园与智慧树", PK_ROWS, {}};
    garden.items = {
        CMD("GardenUnlockAll", "解锁全部花园", "蘑菇园 / 水族馆 / 手推车 / 智慧树等", "/cmd?name=GardenUnlockAll"),
        CMD("GardenSupplies", "肥料等补给 10 亿", "肥料 / 杀虫剂 / 巧克力 / 树食 全部拉满", "/cmd?name=GardenSupplies&n=1000000000"),
        CMD("GardenMaxPlants", "植物一键满级", "当前花园盆栽 → 成年 + 开心", "/cmd?name=GardenMaxPlants"),
        CMD("GardenTreeHeight", "智慧树 10 亿米", "高度直接拉满并补满树食", "/cmd?name=GardenTreeHeight&n=1000000000"),
        CMD("GardenFill", "一键填满花园", "所有空位刷满随机花园植物", "/cmd?name=GardenFill"),
        CMD("GardenOpen", "进入花园", "从主界面切到禅境花园场景", "/cmd?name=GardenOpen"),
        SHT("GardenCatalog", "图鉴刷植物", "从图鉴里挑一个刷进花园", SK_GARDEN_CATALOG),
    };
    pages.push_back(garden);

    // ---- 透视
    Page esp{"esp", "透视", "显示增强与图鉴解锁", PK_ROWS, {}};
    esp.items = {
        SW("ESPEnabled", "透视总开关", "关闭后所有透视失效"),
        SW("ESPZombie", "僵尸透视", "高亮显示僵尸"),
        SW("ESPPlant", "植物透视", "高亮显示植物"),
        SW("VaseESP", "罐子透视", "提前看到罐子内容"),
        SW("FogESP", "迷雾透视", "迷雾中仍可见"),
        SW("AlmanacAll", "图鉴全解", "解锁全部图鉴"),
        ACT("UnlockAllSkins", "皮肤全解", "解锁全部皮肤"),
        SLD("ZombieScale", "僵尸大小", "缩放僵尸贴图", 0.5f, 3.f, 0.1f, "×"),
        SLD("PlantScale", "植物大小", "缩放植物贴图", 0.5f, 3.f, 0.1f, "×"),
    };
    pages.push_back(esp);

    // ---- 特效
    static const Opt fxStyle[] = {{"彩虹", 0}, {"红金", 1}, {"蓝紫", 2}, {"霓虹", 3}};
    static const Opt fxTextColor[] = {{"律动", 0}, {"纯白", 1}, {"纯黑", 2}};
    Page fx{"fx", "特效", "画面表现与弹幕", PK_ROWS, {}};
    fx.items = {
        SW("Enabled", "彩虹渐变", "顶部文字彩虹律动"),
        CH("Style", "彩虹风格", "渐变配色方案", fxStyle, 4),
        SLD("Speed", "渐变速度", "颜色流动的快慢", 0.1f, 1.f, 0.05f, ""),
        CH("TextColorMode", "文字颜色", "标题文字配色模式", fxTextColor, 3),
        SW("FunEnabled", "趣味弹幕", "屏幕飘出弹幕"),
        SW("BGEnabled", "背景氛围", "背景添加氛围层"),
        SLD("DanmakuSpeed", "弹幕速度", "弹幕飞行速度", 0.5f, 3.f, 0.1f, "×"),
        SW("ZombieColor", "僵尸变色", "僵尸随机染色"),
        SW("ZombieDance", "僵尸跳舞", "僵尸摆动身体"),
        SW("PlantSquash", "植物压扁", "植物带弹性挤压"),
        SW("JellyMode", "果冻模式", "整体果冻形变"),
        TXT("CustomMessages", "自定义弹幕", "多条用逗号分隔", ""),
    };
    pages.push_back(fx);

    // ---- 关卡
    Page level{"level", "关卡", "关卡规则与通关", PK_ROWS, {}};
    level.items = {
        SW("ForceRain", "强制种子雨", "当前关卡改为种子雨"),
        SW("ForceFog", "强制迷雾", "当前关卡开启迷雾"),
        SW("RainFast", "种子雨加速", "种子下落更快"),
        SW("ConveyorFast", "传送带加速", "传送带出卡更快"),
        SW("ClearCrater", "清除弹坑", "消除弹坑限制"),
        SW("VaseRandom", "罐子随机", "罐子内容随机化"),
        SW("SeedBankRandom", "卡槽随机", "卡槽内容随机"),
        SW("SeedBankEveryFrame", "卡槽1帧1刷", "每帧刷新卡槽"),
        SW("SeedBankRandomZombie", "卡槽随机成僵尸", "卡槽随机出僵尸卡"),
        SW("ChomperFastSwallow", "大嘴花秒吞", "大嘴花瞬间吞咽"),
        SW("CustomLevelActive", "自制关卡", "启用自制关卡数据"),
        SW("PerfMode", "性能模式", "降低特效开销"),
        SW("GlobalOverridesEnabled", "全局属性覆盖", "按下方设置覆盖属性"),
        SHT("BulletType", "自定义子弹", "所有子弹都换成这一种", SK_GLOBAL_BULLET),
        SHT("BulletForPlant", "植物子弹(全部)", "逐张植物卡指定子弹", SK_PLANT_BULLET),
        SHT("BulletForZombie", "僵尸子弹(全部)", "逐张僵尸卡指定子弹", SK_ZOMBIE_BULLET),
        ACT("InstantWinAll", "当前关卡通关", "直接判定胜利"),
        ACT("CompleteAllLevels", "一键通关全部", "解锁并通关全部关卡"),
        ACT("CompleteAllDailyLevels", "一键通关每日挑战", "清空每日挑战"),
        SW("InstantGrow", "成长植物秒熟", "成长类植物瞬间成熟"),
    };
    pages.push_back(level);

    // ---- 系统
    Page system{"system", "系统", "性能与游戏内控制台", PK_ROWS, {}};
    system.items = {
        SW("PerfBoost", "性能优化", "降低资源占用"),
        ACT("PerfGc", "回收内存", "手动触发一次 GC"),
        SW("EngineLowRes", "低配渲染", "以 1280 宽渲染"),
        ACT("ApplyEnginePerf", "立即应用渲染优化", "让渲染设置马上生效"),
        SLD("GameSpeed", "游戏速度", "整体时间倍率", 0.5f, 20.f, 0.5f, "x"),
        ACT("LaunchMowers", "启动全部小推车", "立即放出所有小推车"),
        ACT("RestoreMowers", "恢复小推车", "把推车放回原位"),
        SW("ConsoleEnabled", "游戏控制台", "允许打开控制台"),
        ACT("OpenConsole", "打开控制台", "立即打开控制台"),
        ACT("SaveSettings", "保存设置", "把当前配置写入磁盘"),
        LOC("DebugMode", "调试终端", "查看每条请求与返回", LA_GOTO_LOG),
        SHT("CmdRunner", "批量指令", "一次发多条指令给游戏", SK_CMD),
    };
    pages.push_back(system);

    // ---- 篡改
    Page trick{"trick", "篡改", "改写随机内容来源", PK_ROWS, {}};
    trick.items = {
        SW("TrickEnabled", "篡改总开关", "关闭后下列篡改全部失效"),
        SW("TrickBox", "篡改礼盒盲盒", "改写礼盒掉落内容"),
        SW("TrickRain", "篡改种子雨", "改写种子雨内容"),
        SW("TrickConveyor", "篡改传送带", "改写传送带出卡"),
        SW("TrickFixedOnly", "固定第1张卡", "只固定第一张卡"),
        SHT("TrickPoolEditor", "选择目标卡池", "勾选要刷出的植物 / 僵尸", SK_TRICKPOOL),
    };
    pages.push_back(trick);

    // ---- 存档
    Page save{"save", "存档", "备份、恢复与存档目录", PK_ROWS, {}};
    save.items = {
        LOC("SaveBackup", "备份存档", "复制当前存档到备份目录（带时间戳）", LA_BACKUP),
        LOC("SaveRestore", "恢复最近备份", "覆盖前会先自动备份一次", LA_RESTORE_LATEST),
        LOC("SaveOpenDir", "打开存档目录", "在资源管理器里定位 save.res", LA_OPEN_SAVEDIR),
        SHT("SaveDeepEdit", "备份管理", "逐个恢复 / 删除历史备份", SK_SAVE),
    };
    pages.push_back(save);

    // ---- 刷物（专用页）
    pages.push_back(Page{"spawn", "刷物", "按植物/僵尸逐个刷出", PK_SPAWN, {}});
    // ---- 日志（专用页）
    pages.push_back(Page{"log", "日志", "与游戏之间的请求记录", PK_LOG, {}});
    // ---- 布阵器（专用页）
    pages.push_back(Page{"board", "布阵器", "保存 / 加载 / 导出 当前阵型", PK_BOARD, {}});

    // ---- 实体属性
    Page entity{"entity", "实体属性", "按类型修改属性", PK_ROWS, {}};
    entity.items = {
        SHT("EntityProps", "实体属性表", "按类型改血量 / 速度 / 伤害", SK_ENTITY),
        CMD("ClearOverrides", "清空全局覆盖", "恢复正常数值（保留开关状态）", "/cmd?name=ClearGlobalOverrides"),
        CMD("OverrideCount", "已覆盖字段数", "查看当前生效的覆盖条数", "/cmd?name=GetGlobalOverrideCount"),
    };
    pages.push_back(entity);

    // ---- 自定义
    Page custom{"custom", "自定义", "自定义植物设计器", PK_ROWS, {}};
    custom.items = {
        SHT("CustomPlant", "自定义植物", "选一个生成到当前对局", SK_CUSTOM_PLANT),
        CMD("CustomPlantPanel", "游戏内设计面板", "在游戏里开 / 关自定义工程面板", "/cmd?name=OpenProjectPanel"),
        CMD("CustomBulletPanel", "自定义子弹列表", "查看已加载的自定义子弹", "/cmd?name=CustomBulletList"),
    };
    pages.push_back(custom);

    // ---- 脚本
    Page scripts{"scripts", "脚本", "脚本引擎与脚本库", PK_ROWS, {}};
    scripts.items = {
        SHT("CmdRunner", "批量指令", "一行一条，按顺序执行", SK_CMD),
        CMD("OpenConsole", "游戏控制台", "打开游戏原生控制台", "/cmd?name=OpenConsole"),
        CMD("DescribeScreen", "当前界面信息", "读取游戏现在停在哪个界面", "/cmd?name=DescribeScreen"),
    };
    pages.push_back(scripts);

    // ---- MOD 管理
    Page mods{"mods", "MOD 管理", "导入与管理 MOD 包", PK_ROWS, {}};
    mods.items = {
        SHT("ModImport", "导入 MOD 包", "把 zip 解到游戏 mod 目录", SK_MODS),
        LOC("OpenModDir", "打开 MOD 目录", "在资源管理器里定位 mod 文件夹", LA_MODDIR),
        CMD("ReloadMods", "重新加载 MOD", "导完之后让游戏重新扫描", "/cmd?name=ForceRefreshRoleCache"),
    };
    pages.push_back(mods);

    // ---- 联机
    Page netp{"net", "联机", "开房 / 加入 / 大厅列表", PK_ROWS, {}};
    netp.items = {
        SHT("Multiplayer", "联机房间", "开房 / 加入 / 大厅列表", SK_NET),
        CMD("NetStatusRaw", "联机详情", "角色 / 人数 / 关卡 / 延迟", "/cmd?name=NetStatus"),
        CMD("NetLeaveLobby", "离开房间", "回到单机状态", "/cmd?name=NetLeave"),
    };
    pages.push_back(netp);

    // ---- 老虎机（盲盒）----
    static const Opt slotModeOpts[] = {{"不接管", 0}, {"全阳光", 1}, {"自定义", 2}};
    Page slot{"slot", "老虎机", "盲盒出货：全阳光 / 自定义权重池 / 秒出", PK_ROWS, {}};
    slot.items = {
        CH("SlotMode", "出货模式", "全阳光 或 自定义权重池", slotModeOpts, 3),
        SW("SlotInstant", "秒出物品", "跳过转盘动画，直接给结果"),
        SLD("SlotSunMin", "阳光 最少", "全阳光模式的最小数量", 1.f, 5000.f, 10.f, ""),
        SLD("SlotSunMax", "阳光 最多", "与最小值相同 = 固定值", 1.f, 5000.f, 10.f, ""),
        SLD("SlotCount", "自定义 数量", "自定义模式每次出几个", 1.f, 99.f, 1.f, ""),
        SHT("SlotPool", "选择出货物品", "勾选要出的植物 / 僵尸，权重默认 1", SK_SLOT_POOL),
        SHT("SlotPool", "选择出货物品", "勾选要出库的物品，应用后写入权重池", SK_SLOT_POOL),
        CMD("SlotStatus", "出货状态", "模式 / 秒出 / 阳光区间 / 池内条目数", "/cmd?name=SlotStatus"),
    };
    pages.push_back(slot);

    // ---- TAS（仅电脑端）----
    Page tas{"tas", "TAS", "逐帧调试 / 变速 / 录制回放（仅电脑端）", PK_ROWS, {}};
    tas.items = {
        ACT("TasToggle", "暂停 / 继续", "F8；暂停后整个游戏静止"),
        ACT("TasStep", "单帧推进", "F7；先暂停再按，前进约 1 帧"),
        SLD("TasSpeed", "TAS 变速", "与游戏速度相乘", 0.1f, 8.f, 0.1f, "x"),
        ACT("TasRecord", "录制 开/关", "F9；记录期间发出的每条指令带帧号"),
        ACT("TasReplay", "回放 开/关", "F10；按帧号重放已录制的指令"),
        CMD("TasStatus", "TAS 状态", "帧号 / 暂停 / 变速 / 录制条数", "/cmd?name=TasStatus"),
        CMD("TasSave1", "存到槽 1", "战场快照：单位 + 阳光 + 波次", "/cmd?name=TasSave&slot=1"),
        CMD("TasLoad1", "读取槽 1", "读档前会先自动备份当前存档", "/cmd?name=TasLoad&slot=1"),
    };
    pages.push_back(tas);

    // ---- 用户中心
    Page user{"user", "用户中心", "版本信息与链接", PK_ROWS, {}};
    user.items = {
        LOC("OpenBili", "B 站主页", "作者空间", LA_OPEN_BILI),
        LOC("OpenGithub", "GitHub 仓库", "源码与更新日志", LA_OPEN_GITHUB),
        LOC("OpenDocs", "使用说明", "打开修改器所在目录的说明", LA_OPEN_DOCS),
        LOC("ExitApp", "退出修改器", "关闭窗口（不影响游戏）", LA_EXIT),
    };
    pages.push_back(user);

    return pages;
}
