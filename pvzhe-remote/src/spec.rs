use crate::icons::Icon;
use crate::state::{LocalAction, NumApply, PromptKind, SheetKind};

pub enum Ctl {
    Switch,
    Slider {
        min: f32,
        max: f32,
        step: f32,
        suffix: &'static str,
    },
    Choice {
        opts: &'static [(&'static str, i32)],
    },

    Action,

    CmdPath(&'static str),

    Prompt(PromptKind),

    Local(LocalAction),

    Sheet(SheetKind),
}

pub struct Item {
    pub name: &'static str,
    pub zh: &'static str,
    pub desc: &'static str,
    pub ctl: Ctl,
}

pub struct Page {
    pub key: &'static str,
    pub title: &'static str,
    pub sub: &'static str,
    pub icon: Icon,
    pub items: &'static [Item],
}

#[derive(Clone, Copy, PartialEq, Eq)]
pub enum PageStatus {
    Home,
    Garden,
    Save,
    User,
}

pub fn page_status(key: &str) -> Option<PageStatus> {
    match key {
        "home" => Some(PageStatus::Home),
        "garden" => Some(PageStatus::Garden),
        "save" => Some(PageStatus::Save),
        "user" => Some(PageStatus::User),
        _ => None,
    }
}

#[derive(Clone, Copy, PartialEq, Eq)]
pub enum PageKind {
    Rows,
    Log,
    Spawn,
    Board,
}

pub fn page_kind(key: &str) -> PageKind {
    match key {
        "log" => PageKind::Log,
        "spawn" => PageKind::Spawn,
        "board" => PageKind::Board,
        _ => PageKind::Rows,
    }
}

macro_rules! sw {
    ($name:literal, $zh:literal, $desc:literal) => {
        Item {
            name: $name,
            zh: $zh,
            desc: $desc,
            ctl: Ctl::Switch,
        }
    };
}

macro_rules! act {
    ($name:literal, $zh:literal, $desc:literal) => {
        Item {
            name: $name,
            zh: $zh,
            desc: $desc,
            ctl: Ctl::Action,
        }
    };
}

const fn slider(name: &'static str, zh: &'static str, desc: &'static str, min: f32, max: f32, step: f32, suffix: &'static str) -> Item {
    Item {
        name,
        zh,
        desc,
        ctl: Ctl::Slider { min, max, step, suffix },
    }
}

const fn num(name: &'static str, zh: &'static str, desc: &'static str, apply: NumApply, hint: &'static str, def: &'static str, min: i32, max: i32) -> Item {
    Item {
        name,
        zh,
        desc,
        ctl: Ctl::Prompt(PromptKind::Number {
            title: zh,
            hint,
            def,
            min,
            max,
            apply,
        }),
    }
}

static MONEY: &[Item] = &[
    sw!("InfiniteSun", "无限阳光", "阳光数量不再减少"),
    sw!("InfiniteCoin", "无限金币", "金币数量不再减少"),
    sw!("ZeroCost", "零消费", "种植物不扣阳光"),
    sw!("NoCostRise", "卡价不涨价", "卡片价格保持初始值"),
    sw!("CrystalInfinite", "无限水晶", "水晶数量不再减少"),
    num("AddSunCustom", "自定义加阳光", "可填负数，最少减到 0", NumApply::AddSun, "增加多少阳光（可为负）", "500", -999_999, 999_999),
    num("SpawnSilver", "刷银币", "直接生成到背包", NumApply::Currency("Silver"), "数量（1-200）", "10", 1, 200),
    num("SpawnGold", "刷金币", "直接生成到背包", NumApply::Currency("Gold"), "数量（1-200）", "10", 1, 200),
    num("SpawnDiamond", "刷钻石", "直接生成到背包", NumApply::Currency("Diamond"), "数量（1-200）", "10", 1, 200),
    Item {
        name: "SpawnPurse",
        zh: "掉钱袋",
        desc: "掉在场地中间，走过去吃",
        ctl: Ctl::CmdPath("/cmd?name=SpawnAward&tag=Purse"),
    },
    Item {
        name: "SpawnTrophy",
        zh: "掉奖杯",
        desc: "掉在场地中间，走过去吃",
        ctl: Ctl::CmdPath("/cmd?name=SpawnAward&tag=Trophy"),
    },
];

static BATTLE: &[Item] = &[
    sw!("PlantInvincible", "植物无敌", "植物不再受到伤害"),
    sw!("ZombieInvincible", "僵尸无敌", "僵尸不再受到伤害"),
    sw!("PlantNoAttack", "植物无法攻击", "植物停止开火"),
    sw!("ZombieNoAttack", "僵尸无法攻击", "僵尸停止啃咬"),
    sw!("ZombieNoMove", "僵尸无法移动", "僵尸原地不动"),
    sw!("CharmPlant", "魅惑植物", "植物转为己方"),
    sw!("CharmZombie", "魅惑僵尸", "僵尸转为己方"),
    sw!("PlantAutoFire", "自动开火", "植物无需目标即开火"),
    sw!("PlantFullRange", "全图射程", "射程覆盖整行"),
    sw!("BulletTrack", "子弹追踪", "子弹自动跟踪目标"),
    sw!("BulletFollowMouse", "子弹跟随鼠标", "子弹飞向鼠标位置"),
    sw!("BulletRandom", "随机子弹", "每次发射随机子弹"),
    slider("PlantAttackSpeed", "植物攻速", "按倍率缩放攻击间隔", 1.0, 1000.0, 0.5, "×"),
    slider("ZombieAttackSpeed", "僵尸攻速", "按倍率缩放啃咬间隔", 1.0, 1000.0, 0.5, "×"),
    slider("PlantHP", "植物血量", "倍数放大植物生命", 1.0, 100.0, 1.0, "×"),
    slider("ZombieHP", "僵尸血量", "倍数放大僵尸生命", 1.0, 100.0, 1.0, "×"),
    sw!("CannonNoCooldown", "炮类无冷却", "玉米炮等不再冷却"),
    slider("CannonMultiShot", "炮类多弹", "每发炮弹数量", 1.0, 100.0, 1.0, "×"),
    sw!("ShovelCherry", "铲子铲出樱桃", "铲掉植物时触发爆炸"),
    sw!("BloverClearAll", "三叶草吹飞", "三叶草吹飞全屏"),
    act!("KillAllZombies", "秒杀全部僵尸", "清空当前场上僵尸"),
    act!("KillAllPlants", "秒杀全部植物", "清空当前场上植物"),
];

static PLANT: &[Item] = &[
    sw!("NoCooldown", "卡片无冷却", "种子卡不再冷却"),
    sw!("PlantOverlap", "植物重叠", "同一格可叠多个植物"),
    sw!("IgnoreTerrain", "无视地形", "任意地形都能种"),
    sw!("IgnorePurple", "无视紫卡", "紫卡限制失效"),
    sw!("PlantColumn", "一列种植", "种一次铺满整列"),
    sw!("PlantTriple", "三倍种植", "一次放置三株"),
    sw!("NoSleep", "蘑菇不睡觉", "白天蘑菇也生效"),
    sw!("CanChooseAll", "全关可选卡", "选卡不限当前关卡"),
    sw!("UnlockPackets", "清除锁定卡", "解锁被锁住的卡"),
    sw!("IgnoreRedLine", "无视红线", "可以种到红线左侧"),
    sw!("GloveMode", "手套挪动", "随时挪动已种植物"),
    sw!("MiddlePickup", "中键复制到卡槽", "鼠标中键复制植物到卡槽"),
];

static ZOMBIE: &[Item] = &[
    sw!("NoZombieSpawn", "禁止出僵尸", "关卡不再刷怪"),
    sw!("BossNoBow", "僵王不低头", "僵王不再释放技能"),
    sw!("NoThrowImp", "巨人不投小鬼", "巨人不再投掷"),
    sw!("IgnoreHouse", "无视进家", "僵尸进屋不判负"),
    sw!("IgnoreWarningLine", "无视警戒线", "越过警戒线不判负"),
    sw!("WavePaused", "波次暂停", "暂停刷怪计时"),
    slider("SpawnMultiplier", "刷怪倍数", "每波生成数量倍数", 1.0, 10.0, 1.0, "×"),
    sw!("BungiFastGrab", "飞贼秒偷", "蹦极贼瞬间抓走"),
    sw!("BungiIgnoreUmbrella", "无视保护伞", "保护伞不再阻挡"),
    sw!("JackboxFastBomb", "小丑秒炸", "玩偶匣立即爆炸"),
    sw!("BungiSpawnJackbox", "飞贼生小丑", "蹦极贼抓取后留小丑"),
    sw!("ZombiesFollowMouse", "僵尸吸附鼠标", "僵尸走向鼠标位置"),
];

static ESP: &[Item] = &[
    sw!("ESPEnabled", "透视总开关", "关闭后所有透视失效"),
    sw!("ESPZombie", "僵尸透视", "高亮显示僵尸"),
    sw!("ESPPlant", "植物透视", "高亮显示植物"),
    sw!("VaseESP", "罐子透视", "提前看到罐子内容"),
    sw!("FogESP", "迷雾透视", "迷雾中仍可见"),
    sw!("AlmanacAll", "图鉴全解", "解锁全部图鉴"),
    act!("UnlockAllSkins", "皮肤全解", "解锁全部皮肤"),
    slider("ZombieScale", "僵尸大小", "缩放僵尸贴图", 0.5, 3.0, 0.1, "×"),
    slider("PlantScale", "植物大小", "缩放植物贴图", 0.5, 3.0, 0.1, "×"),
];

static FX: &[Item] = &[
    sw!("Enabled", "彩虹渐变", "顶部文字彩虹律动"),
    Item {
        name: "Style",
        zh: "彩虹风格",
        desc: "渐变配色方案",
        ctl: Ctl::Choice {
            opts: &[("彩虹", 0), ("红金", 1), ("蓝紫", 2), ("霓虹", 3)],
        },
    },
    slider("Speed", "渐变速度", "颜色流动的快慢", 0.1, 1.0, 0.05, ""),
    Item {
        name: "TextColorMode",
        zh: "文字颜色",
        desc: "标题文字配色模式",
        ctl: Ctl::Choice {
            opts: &[("律动", 0), ("纯白", 1), ("纯黑", 2)],
        },
    },
    sw!("FunEnabled", "趣味弹幕", "屏幕飘出弹幕"),
    sw!("BGEnabled", "背景氛围", "背景添加氛围层"),
    slider("DanmakuSpeed", "弹幕速度", "弹幕飞行速度", 0.5, 3.0, 0.1, "×"),
    sw!("ZombieColor", "僵尸变色", "僵尸随机染色"),
    sw!("ZombieDance", "僵尸跳舞", "僵尸摆动身体"),
    sw!("PlantSquash", "植物压扁", "植物带弹性挤压"),
    sw!("JellyMode", "果冻模式", "整体果冻形变"),
    Item {
        name: "CustomMessages",
        zh: "自定义弹幕",
        desc: "多条用逗号分隔",
        ctl: Ctl::Prompt(PromptKind::Text {
            title: "自定义弹幕",
            hint: "多条内容用逗号分隔",
            def: "",
            field: "CustomMessages",
        }),
    },
];

static LEVEL: &[Item] = &[
    sw!("ForceRain", "强制种子雨", "当前关卡改为种子雨"),
    sw!("ForceFog", "强制迷雾", "当前关卡开启迷雾"),
    sw!("RainFast", "种子雨加速", "种子下落更快"),
    sw!("ConveyorFast", "传送带加速", "传送带出卡更快"),
    sw!("ClearCrater", "清除弹坑", "消除弹坑限制"),
    sw!("VaseRandom", "罐子随机", "罐子内容随机化"),
    sw!("SeedBankRandom", "卡槽随机", "卡槽内容随机"),
    sw!("SeedBankEveryFrame", "卡槽1帧1刷", "每帧刷新卡槽"),
    sw!("SeedBankRandomZombie", "卡槽随机成僵尸", "卡槽随机出僵尸卡"),
    sw!("ChomperFastSwallow", "大嘴花秒吞", "大嘴花瞬间吞咽"),
    sw!("CustomLevelActive", "自制关卡", "启用自制关卡数据"),
    sw!("PerfMode", "性能模式", "降低特效开销"),
    sw!("GlobalOverridesEnabled", "全局属性覆盖", "按下方设置覆盖属性"),
    Item {
        name: "BulletType",
        zh: "自定义子弹",
        desc: "所有子弹都换成这一种",
        ctl: Ctl::Sheet(SheetKind::GlobalBullet),
    },
    Item {
        name: "BulletForPlant",
        zh: "植物子弹(全部)",
        desc: "逐张植物卡指定子弹",
        ctl: Ctl::Sheet(SheetKind::PlantBullet),
    },
    Item {
        name: "BulletForZombie",
        zh: "僵尸子弹(全部)",
        desc: "逐张僵尸卡指定子弹",
        ctl: Ctl::Sheet(SheetKind::ZombieBullet),
    },
    act!("InstantWinAll", "当前关卡通关", "直接判定胜利"),
    act!("CompleteAllLevels", "一键通关全部", "解锁并通关全部关卡"),
    act!("CompleteAllDailyLevels", "一键通关每日挑战", "清空每日挑战"),
    sw!("InstantGrow", "成长植物秒熟", "成长类植物瞬间成熟"),
];

static SYSTEM: &[Item] = &[
    sw!("PerfBoost", "性能优化", "降低资源占用"),
    act!("PerfGc", "回收内存", "手动触发一次 GC"),
    sw!("EngineLowRes", "低配渲染", "以 1280 宽渲染"),
    act!("ApplyEnginePerf", "立即应用渲染优化", "让渲染设置马上生效"),
    slider("GameSpeed", "游戏速度", "整体时间倍率", 0.5, 20.0, 0.5, "x"),
    act!("LaunchMowers", "启动全部小推车", "立即放出所有小推车"),
    act!("RestoreMowers", "恢复小推车", "把推车放回原位"),
    sw!("ConsoleEnabled", "游戏控制台", "允许打开控制台"),
    act!("OpenConsole", "打开控制台", "立即打开控制台"),
    act!("SaveSettings", "保存设置", "把当前配置写入磁盘"),
    Item {
        name: "DebugMode",
        zh: "调试终端",
        desc: "查看每条请求与返回",
        ctl: Ctl::Local(LocalAction::GotoLog),
    },
    Item {
        name: "CmdRunner",
        zh: "批量指令",
        desc: "一次发多条指令给游戏",
        ctl: Ctl::Sheet(SheetKind::Cmd),
    },
];

static TRICK: &[Item] = &[
    sw!("TrickEnabled", "篡改总开关", "关闭后下列篡改全部失效"),
    sw!("TrickBox", "篡改礼盒盲盒", "改写礼盒掉落内容"),
    sw!("TrickRain", "篡改种子雨", "改写种子雨内容"),
    sw!("TrickConveyor", "篡改传送带", "改写传送带出卡"),
    sw!("TrickFixedOnly", "固定第1张卡", "只固定第一张卡"),
    Item {
        name: "TrickPoolEditor",
        zh: "选择目标卡池",
        desc: "勾选要刷出的植物 / 僵尸",
        ctl: Ctl::Sheet(SheetKind::TrickPool),
    },
];

static HOME: &[Item] = &[
    sw!("PerfBoost", "性能优化", "降低游戏资源占用"),
    Item {
        name: "SaveSettings",
        zh: "保存设置",
        desc: "把当前配置写入磁盘",
        ctl: Ctl::CmdPath("/cmd?name=SaveSettings"),
    },
    Item {
        name: "PerfGc",
        zh: "回收内存",
        desc: "手动触发一次 GC",
        ctl: Ctl::CmdPath("/cmd?name=PerfGc"),
    },
    num(
        "AddSunCustom",
        "自定义加阳光",
        "可填负数，最少减到 0",
        NumApply::AddSun,
        "增加多少阳光（可为负）",
        "500",
        -999_999,
        999_999,
    ),
    slider("GameSpeed", "游戏速度", "整体时间倍率", 0.5, 20.0, 0.5, "x"),
];

static GARDEN: &[Item] = &[
    Item {
        name: "GardenUnlockAll",
        zh: "解锁全部花园",
        desc: "蘑菇园 / 水族馆 / 手推车 / 智慧树等",
        ctl: Ctl::CmdPath("/cmd?name=GardenUnlockAll"),
    },
    Item {
        name: "GardenSupplies",
        zh: "肥料等补给 10 亿",
        desc: "肥料 / 杀虫剂 / 巧克力 / 树食 全部拉满",
        ctl: Ctl::CmdPath("/cmd?name=GardenSupplies&n=1000000000"),
    },
    Item {
        name: "GardenMaxPlants",
        zh: "植物一键满级",
        desc: "当前花园盆栽 → 成年 + 开心",
        ctl: Ctl::CmdPath("/cmd?name=GardenMaxPlants"),
    },
    Item {
        name: "GardenTreeHeight",
        zh: "智慧树 10 亿米",
        desc: "高度直接拉满并补满树食",
        ctl: Ctl::CmdPath("/cmd?name=GardenTreeHeight&n=1000000000"),
    },
    Item {
        name: "GardenFill",
        zh: "一键填满花园",
        desc: "所有空位刷满随机花园植物",
        ctl: Ctl::CmdPath("/cmd?name=GardenFill"),
    },
    Item {
        name: "GardenOpen",
        zh: "进入花园",
        desc: "从主界面切到禅境花园场景",
        ctl: Ctl::CmdPath("/cmd?name=GardenOpen"),
    },
    Item {
        name: "GardenCatalog",
        zh: "图鉴刷植物",
        desc: "从图鉴里挑一个刷进花园",
        ctl: Ctl::Sheet(SheetKind::GardenCatalog),
    },
];

static SAVE: &[Item] = &[
    Item {
        name: "SaveBackup",
        zh: "备份存档",
        desc: "复制当前存档到备份目录（带时间戳）",
        ctl: Ctl::Local(LocalAction::BackupSave),
    },
    Item {
        name: "SaveRestore",
        zh: "恢复最近备份",
        desc: "覆盖前会先自动备份一次",
        ctl: Ctl::Local(LocalAction::RestoreLatest),
    },
    Item {
        name: "SaveOpenDir",
        zh: "打开存档目录",
        desc: "在资源管理器里定位 save.res",
        ctl: Ctl::Local(LocalAction::OpenSaveDir),
    },
    Item {
        name: "SaveDeepEdit",
        zh: "备份管理",
        desc: "逐个恢复 / 删除历史备份",
        ctl: Ctl::Sheet(SheetKind::SaveTools),
    },
];

static ENTITY: &[Item] = &[
    Item {
        name: "EntityProps",
        zh: "实体属性表",
        desc: "按类型改血量 / 速度 / 伤害",
        ctl: Ctl::Sheet(SheetKind::Entity),
    },
    Item {
        name: "ClearOverrides",
        zh: "清空全局覆盖",
        desc: "恢复正常数值（保留开关状态）",
        ctl: Ctl::CmdPath("/cmd?name=ClearGlobalOverrides"),
    },
    Item {
        name: "OverrideCount",
        zh: "已覆盖字段数",
        desc: "查看当前生效的覆盖条数",
        ctl: Ctl::CmdPath("/cmd?name=GetGlobalOverrideCount"),
    },
];

static CUSTOM: &[Item] = &[
    Item {
        name: "CustomPlant",
        zh: "自定义植物",
        desc: "选一个生成到当前对局",
        ctl: Ctl::Sheet(SheetKind::CustomPlant),
    },
    Item {
        name: "CustomPlantPanel",
        zh: "游戏内设计面板",
        desc: "在游戏里开 / 关自定义工程面板",
        ctl: Ctl::CmdPath("/cmd?name=OpenProjectPanel"),
    },
    Item {
        name: "CustomBulletPanel",
        zh: "自定义子弹列表",
        desc: "查看已加载的自定义子弹",
        ctl: Ctl::CmdPath("/cmd?name=CustomBulletList"),
    },
];

static SCRIPTS: &[Item] = &[
    Item {
        name: "CmdRunner",
        zh: "批量指令",
        desc: "一行一条，按顺序执行",
        ctl: Ctl::Sheet(SheetKind::Cmd),
    },
    Item {
        name: "OpenConsole",
        zh: "游戏控制台",
        desc: "打开游戏原生控制台",
        ctl: Ctl::CmdPath("/cmd?name=OpenConsole"),
    },
    Item {
        name: "DescribeScreen",
        zh: "当前界面信息",
        desc: "读取游戏现在停在哪个界面",
        ctl: Ctl::CmdPath("/cmd?name=DescribeScreen"),
    },
];

static MODS: &[Item] = &[
    Item {
        name: "ModImport",
        zh: "导入 MOD 包",
        desc: "把 zip 解到游戏 mod 目录",
        ctl: Ctl::Sheet(SheetKind::ModImport),
    },
    Item {
        name: "OpenModDir",
        zh: "打开 MOD 目录",
        desc: "在资源管理器里定位 mod 文件夹",
        ctl: Ctl::Local(LocalAction::OpenModDir),
    },
    Item {
        name: "ReloadMods",
        zh: "重新加载 MOD",
        desc: "导完之后让游戏重新扫描",
        ctl: Ctl::CmdPath("/cmd?name=ForceRefreshRoleCache"),
    },
];

static NET: &[Item] = &[
    Item {
        name: "Multiplayer",
        zh: "联机房间",
        desc: "开房 / 加入 / 大厅列表",
        ctl: Ctl::Sheet(SheetKind::Net),
    },
    Item {
        name: "NetStatusRaw",
        zh: "联机详情",
        desc: "角色 / 人数 / 关卡 / 延迟",
        ctl: Ctl::CmdPath("/cmd?name=NetStatus"),
    },
    Item {
        name: "NetLeaveLobby",
        zh: "离开房间",
        desc: "回到单机状态",
        ctl: Ctl::CmdPath("/cmd?name=NetLeave"),
    },
];

static USER: &[Item] = &[
    Item {
        name: "OpenBili",
        zh: "B 站主页",
        desc: "作者空间",
        ctl: Ctl::Local(LocalAction::OpenBili),
    },
    Item {
        name: "OpenGithub",
        zh: "GitHub 仓库",
        desc: "源码与更新日志",
        ctl: Ctl::Local(LocalAction::OpenGithub),
    },
    Item {
        name: "OpenDocs",
        zh: "使用说明",
        desc: "打开修改器所在目录的说明",
        ctl: Ctl::Local(LocalAction::OpenDocs),
    },
    Item {
        name: "ExitApp",
        zh: "退出修改器",
        desc: "关闭窗口（不影响游戏）",
        ctl: Ctl::Local(LocalAction::ExitApp),
    },
];

pub static PAGES: &[Page] = &[
    Page {
        key: "home",
        title: "首页",
        sub: "连接状态与快捷操作",
        icon: Icon::Home,
        items: HOME,
    },
    Page {
        key: "money",
        title: "经济",
        sub: "阳光、金币与掉落",
        icon: Icon::Coin,
        items: MONEY,
    },
    Page {
        key: "battle",
        title: "战斗",
        sub: "攻防数值与自动开火",
        icon: Icon::Shield,
        items: BATTLE,
    },
    Page {
        key: "plant",
        title: "种植",
        sub: "种卡规则与放置方式",
        icon: Icon::Sprout,
        items: PLANT,
    },
    Page {
        key: "zombie",
        title: "僵尸",
        sub: "刷怪行为与特殊僵尸",
        icon: Icon::Skull,
        items: ZOMBIE,
    },
    Page {
        key: "garden",
        title: "花园",
        sub: "禅境花园与智慧树",
        icon: Icon::Flower,
        items: GARDEN,
    },
    Page {
        key: "esp",
        title: "透视",
        sub: "显示增强与图鉴解锁",
        icon: Icon::Eye,
        items: ESP,
    },
    Page {
        key: "fx",
        title: "特效",
        sub: "画面表现与弹幕",
        icon: Icon::Spark,
        items: FX,
    },
    Page {
        key: "level",
        title: "关卡",
        sub: "关卡规则与通关",
        icon: Icon::Flag,
        items: LEVEL,
    },
    Page {
        key: "system",
        title: "系统",
        sub: "性能与游戏内控制台",
        icon: Icon::Sliders,
        items: SYSTEM,
    },
    Page {
        key: "trick",
        title: "篡改",
        sub: "改写随机内容来源",
        icon: Icon::Wand,
        items: TRICK,
    },
    Page {
        key: "save",
        title: "存档",
        sub: "备份、恢复与存档目录",
        icon: Icon::Archive,
        items: SAVE,
    },
    Page {
        key: "spawn",
        title: "刷物",
        sub: "按植物/僵尸逐个刷出",
        icon: Icon::Spawn,
        items: &[],
    },
    Page {
        key: "log",
        title: "日志",
        sub: "与游戏之间的请求记录",
        icon: Icon::Log,
        items: &[],
    },
    Page {
        key: "board",
        title: "布阵器",
        sub: "保存 / 加载 / 导出 当前阵型",
        icon: Icon::Grid,
        items: &[],
    },
    Page {
        key: "entity",
        title: "实体属性",
        sub: "按类型修改属性",
        icon: Icon::Cube,
        items: ENTITY,
    },
    Page {
        key: "custom",
        title: "自定义",
        sub: "自定义植物设计器",
        icon: Icon::PlusCircle,
        items: CUSTOM,
    },
    Page {
        key: "scripts",
        title: "脚本",
        sub: "脚本引擎与脚本库",
        icon: Icon::Code,
        items: SCRIPTS,
    },
    Page {
        key: "mods",
        title: "MOD 管理",
        sub: "导入与管理 MOD 包",
        icon: Icon::Archive,
        items: MODS,
    },
    Page {
        key: "net",
        title: "联机",
        sub: "房间与中继服务器",
        icon: Icon::Link,
        items: NET,
    },
    Page {
        key: "user",
        title: "用户中心",
        sub: "版本信息与链接",
        icon: Icon::User,
        items: USER,
    },
];
