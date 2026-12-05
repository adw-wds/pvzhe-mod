use std::collections::HashMap;
use std::time::Instant;

use egui::{Pos2, Rect};

use crate::motion::Spring;
use crate::theme::{self, Palette, ThemeMode};

#[derive(Clone, Debug)]
pub enum Val {
    Bool(bool),
    Num(f64),
    Str(String),
}

#[derive(Default)]
pub struct Settings {
    map: HashMap<String, Val>,
}

impl Settings {
    pub fn len(&self) -> usize {
        self.map.len()
    }

    pub fn get_bool(&self, name: &str) -> bool {
        match self.map.get(name) {
            Some(Val::Bool(b)) => *b,
            Some(Val::Num(n)) => *n != 0.0,
            Some(Val::Str(s)) => s == "1" || s.eq_ignore_ascii_case("true"),
            None => false,
        }
    }

    pub fn get_f32(&self, name: &str, def: f32) -> f32 {
        match self.map.get(name) {
            Some(Val::Num(n)) => *n as f32,
            Some(Val::Bool(b)) => {
                if *b {
                    1.0
                } else {
                    0.0
                }
            }
            Some(Val::Str(s)) => s.parse().unwrap_or(def),
            None => def,
        }
    }

    pub fn get_i32(&self, name: &str, def: i32) -> i32 {
        match self.map.get(name) {
            Some(Val::Num(n)) => *n as i32,
            Some(Val::Bool(b)) => {
                if *b {
                    1
                } else {
                    0
                }
            }
            Some(Val::Str(s)) => s.trim().parse().unwrap_or(def),
            None => def,
        }
    }

    pub fn get_str(&self, name: &str) -> String {
        match self.map.get(name) {
            Some(Val::Str(s)) => s.clone(),
            Some(Val::Num(n)) => n.to_string(),
            Some(Val::Bool(b)) => b.to_string(),
            None => String::new(),
        }
    }

    pub fn set_bool(&mut self, name: &str, v: bool) {
        self.map.insert(name.to_string(), Val::Bool(v));
    }

    pub fn set_num(&mut self, name: &str, v: f32) {
        self.map.insert(name.to_string(), Val::Num(v as f64));
    }

    pub fn set_str(&mut self, name: &str, v: String) {
        self.map.insert(name.to_string(), Val::Str(v));
    }

    pub fn apply_json(&mut self, body: &str) {
        let Ok(v) = serde_json::from_str::<serde_json::Value>(body) else {
            return;
        };
        let Some(obj) = v.as_object() else { return };
        for (k, val) in obj {
            let parsed = match val {
                serde_json::Value::Bool(b) => Val::Bool(*b),
                serde_json::Value::Number(n) => Val::Num(n.as_f64().unwrap_or(0.0)),
                serde_json::Value::String(s) => Val::Str(s.clone()),
                _ => continue,
            };
            self.map.insert(k.clone(), parsed);
        }
    }
}

pub struct Status {
    pub online: bool,
    fail_streak: u32,
    pub synced: bool,
    pub last_ok: Option<Instant>,
}

impl Status {
    pub fn new() -> Self {
        Self {
            online: false,
            fail_streak: 0,
            synced: false,
            last_ok: None,
        }
    }

    pub fn ok(&mut self) {
        self.fail_streak = 0;
        self.online = true;
        self.last_ok = Some(Instant::now());
    }

    pub fn fail(&mut self) {
        self.fail_streak += 1;
        if self.fail_streak >= 2 {
            self.online = false;
        }
    }
}

pub struct RowAnim {
    pub toggle: Spring,
    pub morph: Spring,
    pub squeeze: Spring,
    pub seg: Spring,
    pub scale: Spring,
    pub drag_vel: f32,
}

impl Default for RowAnim {
    fn default() -> Self {
        Self {
            toggle: Spring::new(0.0),
            morph: Spring::new(0.0),
            squeeze: Spring::new(0.0),
            seg: Spring::new(0.0),
            scale: Spring::new(1.0),
            drag_vel: 0.0,
        }
    }
}

impl RowAnim {
    pub fn moving(&self) -> bool {
        let s = |x: &Spring| (x.x - x.target).abs() > 0.0008 || x.v.abs() > 0.01;
        s(&self.toggle) || s(&self.morph) || s(&self.squeeze) || s(&self.seg) || s(&self.scale)
    }
}

pub struct NavState {
    pub indicator: Spring,
    pub morph: Spring,
    pub scroll: f32,
    pub last_page: usize,
    pub ready: bool,
}

impl Default for NavState {
    fn default() -> Self {
        Self {
            indicator: Spring::new(0.0),
            morph: Spring::new(0.0),
            scroll: 0.0,
            last_page: 0,
            ready: false,
        }
    }
}

pub struct HeaderState {
    pub seg: Spring,
}
impl Default for HeaderState {
    fn default() -> Self {
        Self {
            seg: Spring::new(0.0),
        }
    }
}

pub struct Ripple {
    pub center: Pos2,
    pub t: f32,
    pub dur: f32,
    pub max_r: f32,
}

pub struct ThemeCtl {
    pub mode: ThemeMode,
    sys_dark: bool,
    last_probe: Instant,
    from: Palette,
    to: Palette,
    t: f32,
    dur: f32,
    pub ripple: Option<Ripple>,
}

impl ThemeCtl {
    pub fn new() -> Self {
        let sys_dark = theme::system_is_dark();
        let mode = match std::env::var("PVZHE_THEME").as_deref() {
            Ok("dark") => ThemeMode::Dark,
            Ok("light") => ThemeMode::Light,
            _ => ThemeMode::Auto,
        };
        let dark = match mode {
            ThemeMode::Dark => true,
            ThemeMode::Light => false,
            ThemeMode::Auto => sys_dark,
        };
        let pal = if dark {
            Palette::DARK
        } else {
            Palette::LIGHT
        };
        Self {
            mode,
            sys_dark,
            last_probe: Instant::now(),
            from: pal,
            to: pal,
            t: 1.0,
            dur: 0.30,
            ripple: None,
        }
    }

    pub fn dark(&self) -> bool {
        match self.mode {
            ThemeMode::Light => false,
            ThemeMode::Dark => true,
            ThemeMode::Auto => self.sys_dark,
        }
    }

    pub fn palette(&self) -> Palette {
        self.from.mix(&self.to, crate::motion::ease_out_cubic(self.t))
    }

    fn target(&self) -> Palette {
        if self.dark() {
            Palette::DARK
        } else {
            Palette::LIGHT
        }
    }

    pub fn target_palette(&self) -> Palette {
        self.target()
    }

    pub fn set_mode(&mut self, mode: ThemeMode, at: Pos2, screen: Rect) {
        self.mode = mode;
        self.begin_transition();
        let max_r = {
            let dx = (at.x - screen.left()).max(screen.right() - at.x);
            let dy = (at.y - screen.top()).max(screen.bottom() - at.y);
            (dx * dx + dy * dy).sqrt()
        };
        self.ripple = Some(Ripple {
            center: at,
            t: 0.0,
            dur: 0.62,
            max_r,
        });
    }

    fn begin_transition(&mut self) {
        let cur = self.palette();
        let next = self.target();
        if cur.dark == next.dark && self.t >= 1.0 {
            return;
        }
        self.from = cur;
        self.to = next;
        self.t = 0.0;
    }

    pub fn update(&mut self, dt: f32) -> bool {

        if self.mode == ThemeMode::Auto && self.last_probe.elapsed().as_millis() > 2000 {
            self.last_probe = Instant::now();
            let now_dark = theme::system_is_dark();
            if now_dark != self.sys_dark {
                self.sys_dark = now_dark;
                self.begin_transition();
            }
        }

        let mut moving = false;
        if self.t < 1.0 {
            self.t = (self.t + dt / self.dur).min(1.0);
            moving = true;
        }
        if let Some(r) = &mut self.ripple {
            r.t += dt;
            if r.t >= r.dur {
                self.ripple = None;
            }
            moving = true;
        }
        moving
    }
}

#[derive(Clone, Copy)]
pub enum NumApply {
    AddSun,
    Currency(&'static str),
}

#[derive(Clone, Copy)]
pub enum PromptKind {
    Number {
        title: &'static str,
        hint: &'static str,
        def: &'static str,
        min: i32,
        max: i32,
        apply: NumApply,
    },
    Text {
        title: &'static str,
        hint: &'static str,
        def: &'static str,
        field: &'static str,
    },

    BoardName {
        title: &'static str,
        hint: &'static str,
        def: &'static str,
    },
}

impl PromptKind {
    pub fn title(&self) -> &'static str {
        match self {
            PromptKind::Number { title, .. }
            | PromptKind::Text { title, .. }
            | PromptKind::BoardName { title, .. } => title,
        }
    }
    pub fn hint(&self) -> &'static str {
        match self {
            PromptKind::Number { hint, .. }
            | PromptKind::Text { hint, .. }
            | PromptKind::BoardName { hint, .. } => hint,
        }
    }
    pub fn def(&self) -> &'static str {
        match self {
            PromptKind::Number { def, .. }
            | PromptKind::Text { def, .. }
            | PromptKind::BoardName { def, .. } => def,
        }
    }
}

pub struct Modal {
    pub prompt: PromptKind,
    pub text: String,
    pub focus: bool,
    pub shake: f32,
    pub open: f32,
}

impl Modal {
    pub fn new(prompt: PromptKind) -> Self {
        let text = prompt.def().to_string();
        Self {
            prompt,
            text,
            focus: false,
            shake: 0.0,
            open: 0.0,
        }
    }
}

pub struct Toast {
    pub text: String,
    pub t: f32,
}

impl Toast {
    pub fn show(text: impl Into<String>) -> Self {
        Self {
            text: text.into(),
            t: 0.0,
        }
    }
    pub fn alive(&self) -> bool {
        self.t < 2.6
    }
}

#[derive(Clone, Copy)]
pub enum LocalAction {
    BackupSave,
    OpenSaveDir,
    RestoreLatest,
    OpenBili,
    OpenGithub,
    OpenDocs,

    OpenModDir,

    GotoLog,
    ExitApp,
}

pub enum Ev {
    SetBool(&'static str, bool),
    SetNum(&'static str, f32),
    SetStr(&'static str, String),
    Cmd(&'static str),
    Path(&'static str),
    Local(LocalAction),
    Prompt(PromptKind),

    Sheet(SheetKind),
    Spawn(String, i32, i32),
    BoardRefresh,
    BoardSave,
    BoardLoad(String),
    BoardExport(String),
    BoardDelete(String),
}

pub struct BoardRow {
    pub file: String,
    pub name: String,
    pub time: String,
    pub plants: i64,
    pub zombies: i64,
    pub sun: i64,
}

pub struct BoardState {
    pub rows: Vec<BoardRow>,
    pub loaded: bool,
    pub status: String,
}

impl Default for BoardState {
    fn default() -> Self {
        Self {
            rows: Vec::new(),
            loaded: false,
            status: String::new(),
        }
    }
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum SheetKind {

    GlobalBullet,

    PlantBullet,

    ZombieBullet,

    TrickPool,

    GardenCatalog,

    CustomPlant,

    Entity,

    Net,

    ModImport,

    Cmd,

    SaveTools,
}

impl SheetKind {
    pub fn title(self) -> &'static str {
        match self {
            SheetKind::GlobalBullet => "自定义子弹",
            SheetKind::PlantBullet => "植物子弹（全部）",
            SheetKind::ZombieBullet => "僵尸子弹（全部）",
            SheetKind::TrickPool => "篡改 · 目标卡池",
            SheetKind::GardenCatalog => "花园图鉴",
            SheetKind::CustomPlant => "自定义植物",
            SheetKind::Entity => "实体属性表",
            SheetKind::Net => "联机房间",
            SheetKind::ModImport => "导入 MOD 包",
            SheetKind::Cmd => "批量指令",
            SheetKind::SaveTools => "存档备份管理",
        }
    }

    pub fn sub(self) -> &'static str {
        match self {
            SheetKind::GlobalBullet => "所有植物的子弹都换成这一种（空 = 不改）",
            SheetKind::PlantBullet => "给每一张植物卡单独指定子弹",
            SheetKind::ZombieBullet => "给每一张僵尸卡单独指定子弹",
            SheetKind::TrickPool => "勾选要刷出的卡：老虎机 / 种子雨 / 传送带都会改成它们",
            SheetKind::GardenCatalog => "点一下直接刷进花园（需先进花园场景）",
            SheetKind::CustomPlant => "选中后种到当前行/列（需在对局中）",
            SheetKind::Entity => "左边选类型，右边改字段；改完立即对之后生成的实体生效",
            SheetKind::Net => "开房 / 加入房间 / 查看大厅列表",
            SheetKind::ModImport => "把 zip 解到游戏 MOD 目录",
            SheetKind::Cmd => "一行一条指令，按顺序发给游戏",
            SheetKind::SaveTools => "查看 / 恢复 / 删除历史备份",
        }
    }

    pub fn multi(self) -> bool {
        matches!(self, SheetKind::TrickPool)
    }
}

pub fn sheet_list_path(kind: SheetKind) -> Option<String> {
    Some(match kind {
        SheetKind::GlobalBullet | SheetKind::PlantBullet | SheetKind::ZombieBullet => {
            "/bullettypes".to_string()
        }
        SheetKind::TrickPool => "/packets?type=plant".to_string(),
        SheetKind::GardenCatalog => "/cmd?name=GardenCatalog".to_string(),
        SheetKind::CustomPlant => "/cmd?name=CustomPlantList".to_string(),
        SheetKind::Entity => "/types".to_string(),
        _ => return None,
    })
}

pub struct Picker {
    pub kind: SheetKind,
    pub open: f32,
    pub rows: Vec<PickRow>,
    pub filter: String,
    pub picked: Vec<String>,
    pub loaded: bool,
    pub status: String,

    pub tab: usize,

    pub preset: bool,
}

pub struct PickRow {
    pub key: String,
    pub name: String,
    pub meta: String,
}

impl Picker {
    pub fn new(kind: SheetKind) -> Self {
        Self {
            kind,
            open: 0.0,
            rows: Vec::new(),
            filter: String::new(),
            picked: Vec::new(),
            loaded: false,
            status: String::new(),
            tab: 0,
            preset: false,
        }
    }

    pub fn set_rows(&mut self, rows: Vec<PickRow>) {
        self.rows = rows;
        self.loaded = true;
        self.status = String::new();
    }
}

pub struct EntitySheet {
    pub open: f32,
    pub kinds: Vec<(String, String)>,
    pub filter: String,
    pub sel: Option<usize>,
    pub props: Vec<PropRow>,
    pub loaded: bool,
    pub loading: bool,
    pub status: String,
}

pub struct PropRow {
    pub field: String,
    pub ty: String,
    pub group: String,
    pub value: String,
    pub buf: String,
}

impl EntitySheet {
    pub fn new() -> Self {
        Self {
            open: 0.0,
            kinds: Vec::new(),
            filter: String::new(),
            sel: None,
            props: Vec::new(),
            loaded: false,
            loading: false,
            status: String::new(),
        }
    }
}

pub struct NetSheet {
    pub open: f32,
    pub status: String,
    pub rooms: Vec<NetRoom>,
    pub nick: String,
    pub code: String,
    pub pass: String,
    pub loaded: bool,
}

pub struct NetRoom {
    pub code: String,
    pub players: i32,
    pub max: i32,
    pub started: bool,
    pub need_pass: bool,
    pub ttl: i32,
    pub host: String,
}

impl NetSheet {
    pub fn new() -> Self {
        Self {
            open: 0.0,
            status: String::new(),
            rooms: Vec::new(),
            nick: String::new(),
            code: String::new(),
            pass: String::new(),
            loaded: false,
        }
    }

    pub fn status_pairs(&self) -> Vec<(String, String)> {
        let mut out = Vec::new();
        for part in self.status.lines().next().unwrap_or("").split('|') {
            if let Some((k, v)) = part.split_once('=') {
                out.push((k.trim().to_string(), v.trim().to_string()));
            }
        }
        out
    }
}

pub struct CmdSheet {
    pub open: f32,
    pub text: String,
    pub status: String,
}

impl CmdSheet {
    pub fn new() -> Self {
        Self {
            open: 0.0,
            text: "/cmd?name=AddSun&num=1000\n/cmd?name=KillAllZombies\n/set?name=GameSpeed&val=2"
                .to_string(),
            status: String::new(),
        }
    }

    pub fn lines(&self) -> Vec<String> {
        self.text
            .lines()
            .map(|s| s.trim())
            .filter(|s| !s.is_empty() && !s.starts_with('#'))
            .filter(|s| s.starts_with('/') || s.starts_with("cmd?") || s.starts_with("set?"))
            .map(|s| {
                if s.starts_with('/') {
                    s.to_string()
                } else {
                    format!("/{s}")
                }
            })
            .collect()
    }
}

pub struct ModSheet {
    pub open: f32,
    pub zip: String,
    pub dest: String,
    pub status: String,
}

impl ModSheet {
    pub fn new() -> Self {
        let dest = std::env::current_exe()
            .ok()
            .and_then(|p| p.parent().map(|d| d.join("mod")))
            .map(|p| p.display().to_string())
            .unwrap_or_default();
        Self {
            open: 0.0,
            zip: String::new(),
            dest,
            status: String::new(),
        }
    }
}

pub struct SaveSheet {
    pub open: f32,
    pub rows: Vec<(String, String)>,
    pub status: String,
}

impl SaveSheet {
    pub fn new() -> Self {
        Self {
            open: 0.0,
            rows: Vec::new(),
            status: String::new(),
        }
    }

    pub fn reload(&mut self) {
        self.rows = crate::local::save::backup_rows();
        self.status = String::new();
    }
}

pub enum SheetAct {
    Close,

    Pick(String),

    Apply(Vec<String>),

    SelectType(String),

    SetProp(String, String),

    Raw(String),

    Restore(String),
    DropBackup(String),

    RunCmds(Vec<String>),
}

pub struct SpawnState {
    pub kind: u8,
    pub loaded_kind: Option<u8>,
    pub filter: String,
    pub row: i32,
    pub col: i32,
    pub items: Vec<(String, String)>,
    pub seg: Spring,
    pub focus: bool,
}

impl Default for SpawnState {
    fn default() -> Self {
        Self {
            kind: 0,
            loaded_kind: None,
            filter: String::new(),
            row: 1,
            col: 1,
            items: Vec::new(),
            seg: Spring::new(0.0),
            focus: false,
        }
    }
}
