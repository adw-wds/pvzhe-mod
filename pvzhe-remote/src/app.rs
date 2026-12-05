use std::time::{Duration, Instant};

use egui::Context;

use crate::motion::{frame_dt, Tween};
use crate::net::Net;
use crate::spec::{page_kind, page_status, Ctl, PageKind, PageStatus, PAGES};
use crate::state::{
    BoardState, CmdSheet, EntitySheet, Ev, HeaderState, LocalAction, ModSheet, Modal, NavState,
    NetRoom, NetSheet, NumApply, PickRow, Picker, PromptKind, PropRow, RowAnim, SaveSheet,
    Settings, SheetAct, SheetKind, SpawnState, Status, ThemeCtl, Toast,
};
use crate::ui;

enum Sheet {
    Picker(Picker),
    Entity(EntitySheet),
    Net(NetSheet),
    Cmd(CmdSheet),
    Mods(ModSheet),
    Save(SaveSheet),
}

pub struct RemoteApp {
    net: Net,
    settings: Settings,
    status: Status,
    theme: ThemeCtl,

    page: usize,
    anims: Vec<RowAnim>,
    nav: NavState,
    header: HeaderState,
    content: Tween,

    modal: Option<Modal>,
    toast: Option<Toast>,
    sheet: Option<Sheet>,

    pending_bullet: Option<(bool, String)>,

    last_status: Instant,
    last_sync: Instant,
    last_set: Instant,
    last_garden: Instant,
    last_save_info: Instant,
    last_packets: Instant,
    garden_json: Option<String>,
    save_info: String,
    logs: Vec<(String, bool)>,
    spawn: SpawnState,
    board: BoardState,
    started: Instant,
    last_status_log: Instant,
    last_board: Instant,
    flash_at: Option<Instant>,
}

impl RemoteApp {
    pub fn new() -> Self {
        let mut app = Self {
            net: Net::new(),
            settings: Settings::default(),
            status: Status::new(),
            theme: ThemeCtl::new(),

            page: std::env::var("PVZHE_PAGE")
                .ok()
                .and_then(|k| PAGES.iter().position(|p| p.key == k))
                .unwrap_or(0),
            anims: Vec::new(),
            nav: NavState::default(),
            header: HeaderState::default(),
            content: Tween::new(0.46),

            modal: None,
            toast: None,
            sheet: None,
            pending_bullet: None,

            last_status: Instant::now(),
            last_sync: Instant::now() - Duration::from_secs(60),
            last_set: Instant::now() - Duration::from_secs(60),
            last_garden: Instant::now() - Duration::from_secs(60),
            last_save_info: Instant::now() - Duration::from_secs(60),
            last_packets: Instant::now() - Duration::from_secs(60),
            garden_json: None,
            save_info: String::new(),
            logs: Vec::new(),
            spawn: SpawnState::default(),
            board: BoardState::default(),
            started: Instant::now(),
            last_status_log: Instant::now() - Duration::from_secs(10),
            last_board: Instant::now() - Duration::from_secs(10),
            flash_at: if std::env::var("PVZHE_FLASH").is_ok() {
                Some(Instant::now() + Duration::from_millis(700))
            } else {
                None
            },
        };

        if let Ok(v) = std::env::var("PVZHE_SHEET") {
            if let Some(k) = sheet_from_name(&v) {
                app.open_sheet(k);
            }
        }
        app
    }

    fn push_log(&mut self, line: String, is_err: bool) {
        if self.logs.len() >= 300 {
            self.logs.remove(0);
        }
        self.logs
            .push((format!("{}  {}", crate::local::now_hms(), line), is_err));
    }

    fn tick(&mut self) {
        if self.last_status.elapsed() >= Duration::from_millis(600) {
            self.last_status = Instant::now();
            self.net.poll_status();
        }
        if self.status.online && self.last_sync.elapsed() >= Duration::from_secs(6) {
            self.last_sync = Instant::now();
            self.net.sync_all();
        }

        if self.status.online
            && PAGES[self.page].key == "garden"
            && self.last_garden.elapsed() >= Duration::from_millis(1500)
        {
            self.last_garden = Instant::now();
            self.net.raw("/cmd?name=GardenState".to_string());
        }
        if PAGES[self.page].key == "save" && self.last_save_info.elapsed() >= Duration::from_secs(2)
        {
            self.last_save_info = Instant::now();
            self.save_info = crate::local::save::info();
        }

        if PAGES[self.page].key == "board"
            && !self.board.loaded
            && self.last_board.elapsed() >= Duration::from_secs(2)
        {
            self.last_board = Instant::now();
            self.net.raw("/cmd?name=BoardList".to_string());
        }

        if self.status.online
            && PAGES[self.page].key == "spawn"
            && self.spawn.items.is_empty()
            && self.last_packets.elapsed() >= Duration::from_secs(3)
        {
            self.last_packets = Instant::now();
            let kind = if self.spawn.kind == 0 { "plant" } else { "zombie" };
            self.net.raw(format!("/packets?type={kind}"));
        }
    }

    fn pump(&mut self) {
        for r in self.net.poll() {
            let path = r.path.as_str();
            let is_err = r.err.is_some();
            let detail = match (&r.body, &r.err) {
                (Some(b), _) => brief(b),
                (None, Some(e)) => format!("[失败] {e}"),
                (None, None) => "[失败] 无响应".to_string(),
            };

            let noisy = path.starts_with("/status")
                && is_err
                && self.last_status_log.elapsed() < Duration::from_millis(3000);
            if !noisy {
                if is_err {
                    self.last_status_log = Instant::now();
                }
                self.push_log(format!("{path}  {detail}"), is_err);
            }

            if path.starts_with("/status") {
                let ok = r
                    .body
                    .as_deref()
                    .map(|b| b.trim_start().starts_with('{'))
                    .unwrap_or(false);
                if ok {
                    self.status.ok();
                    if !self.status.synced {
                        self.status.synced = true;
                        self.net.sync_all();
                    }
                } else {
                    self.status.fail();
                }
                continue;
            }

            if path.starts_with("/get") {
                if let Some(body) = r.body {

                    if self.last_set.elapsed().as_millis() > 400 {
                        self.settings.apply_json(&body);
                    }
                    self.status.ok();

                    if let Some(Sheet::Picker(p)) = self.sheet.as_mut() {
                        if matches!(p.kind, SheetKind::TrickPool) && !p.preset {
                            p.preset = true;
                            let cur = self.settings.get_str("TrickPool");
                            p.picked = cur
                                .split([',', ' ', '\n', ';'])
                                .map(|s| s.trim())
                                .filter(|s| !s.is_empty())
                                .map(|s| s.to_string())
                                .collect();
                        }
                    }
                }
                continue;
            }

            if path == "/bullettypes" {
                if let Some(body) = &r.body {
                    if let Some(Sheet::Picker(p)) = self.sheet.as_mut() {
                        let mut rows: Vec<PickRow> =
                            parse_key_name(body, "key", "name")
                                .into_iter()
                                .map(|(k, n)| PickRow {
                                    key: k,
                                    name: n,
                                    meta: String::new(),
                                })
                                .collect();
                        if matches!(p.kind, SheetKind::GlobalBullet) {
                            rows.insert(
                                0,
                                PickRow {
                                    key: String::new(),
                                    name: "不改（清除自定义子弹）".to_string(),
                                    meta: String::new(),
                                },
                            );
                        }
                        p.set_rows(rows);
                    }
                }
                continue;
            }
            if path.starts_with("/cmd?name=GardenCatalog") {
                if let Some(body) = &r.body {
                    if let Some(Sheet::Picker(p)) = self.sheet.as_mut() {
                        p.set_rows(
                            parse_key_name(body, "id", "name")
                                .into_iter()
                                .map(|(k, n)| PickRow {
                                    key: k,
                                    name: n,
                                    meta: String::new(),
                                })
                                .collect(),
                        );
                    }
                }
                continue;
            }
            if path.starts_with("/cmd?name=CustomPlantList") {
                if let Some(body) = &r.body {
                    if let Some(Sheet::Picker(p)) = self.sheet.as_mut() {
                        p.set_rows(parse_custom_plants(body));
                    }
                }
                continue;
            }
            if path == "/types" {
                if let Some(body) = &r.body {
                    if let Some(Sheet::Entity(e)) = self.sheet.as_mut() {
                        e.kinds = parse_key_name(body, "id", "name");
                        e.loaded = true;
                        e.status = format!("共 {} 个类型", e.kinds.len());
                    }
                }
                continue;
            }
            if path.starts_with("/cfgprops?id=") {
                if let Some(Sheet::Entity(e)) = self.sheet.as_mut() {
                    e.loading = false;
                    match &r.body {
                        Some(body) => {
                            e.props = parse_props(body);
                            e.status = format!("{} 个字段", e.props.len());
                        }
                        None => e.status = "读取失败（游戏未连接）".to_string(),
                    }
                }
                continue;
            }
            if path.starts_with("/cfgset?") {
                if let Some(Sheet::Entity(e)) = self.sheet.as_mut() {
                    e.status = match &r.body {
                        Some(b) if b.trim() == "ok" => "已应用".to_string(),
                        Some(b) => brief(b),
                        None => "应用失败（游戏未连接）".to_string(),
                    };
                }
                continue;
            }
            if path.starts_with("/cmd?name=NetStatus") {
                if let Some(Sheet::Net(n)) = self.sheet.as_mut() {
                    if let Some(body) = &r.body {
                        n.status = body.clone();
                        n.loaded = true;
                    }
                }
                continue;
            }
            if path.starts_with("/cmd?name=NetRooms") {
                if let Some(Sheet::Net(n)) = self.sheet.as_mut() {
                    if let Some(body) = &r.body {
                        n.status = body.clone();
                        n.rooms = parse_rooms(body);
                        n.loaded = true;
                    }
                }
                continue;
            }
            if path.starts_with("/cmd?name=Net") {
                if let Some(Sheet::Net(n)) = self.sheet.as_mut() {
                    n.status = match &r.body {
                        Some(b) => brief(b),
                        None => "请求失败（游戏未连接）".to_string(),
                    };
                }
                continue;
            }

            if path.starts_with("/cmd?name=GardenState") {
                if let Some(body) = r.body {
                    self.garden_json = Some(body);
                }
                continue;
            }

            if path == "/cmd?name=BoardList" {
                if let Some(body) = &r.body {
                    self.board.rows = parse_boards(body);
                    self.board.loaded = true;
                    self.board.status = String::new();
                }
                continue;
            }
            if path.starts_with("/cmd?name=BoardSave")
                || path.starts_with("/cmd?name=BoardLoad")
                || path.starts_with("/cmd?name=BoardDelete")
                || path.starts_with("/cmd?name=BoardExport")
            {
                self.board.status = match &r.body {
                    Some(b) => brief(b),
                    None => "操作失败（未连接游戏）".to_string(),
                };
                if !path.contains("BoardExport") {
                    self.board.loaded = false;
                    self.last_board = Instant::now() - Duration::from_secs(10);
                }
                continue;
            }

            if path.starts_with("/packets?type=") {
                let zombie = path.contains("zombie");

                if let Some(Sheet::Picker(p)) = self.sheet.as_mut() {
                    if matches!(p.kind, SheetKind::TrickPool) {
                        if let Some(body) = &r.body {
                            for (id, name) in parse_packets(body) {
                                p.rows.push(PickRow {
                                    key: id,
                                    name,
                                    meta: if zombie { "僵尸" } else { "植物" }.to_string(),
                                });
                            }
                            p.loaded = true;
                        }
                    }
                }

                if let Some((z, bullet)) = self.pending_bullet.clone() {
                    if z == zombie {
                        self.pending_bullet = None;
                        let ids = r
                            .body
                            .as_deref()
                            .map(parse_packets)
                            .unwrap_or_default();
                        for (id, _) in &ids {
                            self.net.raw(format!(
                                "/cmd?name=SetPacketBullet&id={}&type={}",
                                crate::net::url_encode(id),
                                crate::net::url_encode(&bullet)
                            ));
                        }
                        self.toast = Some(Toast::show(format!(
                            "已给 {} 张{}卡换成子弹 {}",
                            ids.len(),
                            if z { "僵尸" } else { "植物" },
                            if bullet.is_empty() { "（默认）" } else { &bullet }
                        )));
                    }
                }

                if zombie == (self.spawn.kind == 1) {
                    if let Some(body) = &r.body {
                        self.spawn.items = parse_packets(body);
                    }
                }
                continue;
            }

            if path.starts_with("/set") || path.starts_with("/cmd") {
                match r.body.as_deref() {
                    Some("queued") | Some("ok") => self.status.ok(),
                    Some(b) if b.starts_with("ok:") => {
                        self.status.ok();
                        self.toast = Some(Toast::show(b));
                    }
                    Some(_) => {}
                    None => self.status.fail(),
                }
            }
        }
    }

    fn handle(&mut self, ev: Ev) {
        match ev {
            Ev::SetBool(name, v) => {
                self.settings.set_bool(name, v);
                self.net.set_bool(name, v);
                self.last_set = Instant::now();
            }
            Ev::SetNum(name, v) => {
                self.settings.set_num(name, v);
                self.net.set_num(name, v);
                self.last_set = Instant::now();
            }
            Ev::SetStr(name, v) => {
                self.net.set_str(name, &v);
                self.settings.set_str(name, v);
                self.last_set = Instant::now();
            }
            Ev::Cmd(name) => self.net.cmd(name),
            Ev::Path(p) => self.net.raw(p.to_string()),
            Ev::Spawn(id, row, col) => self.net.raw(format!(
                "/spawn?id={}&row={}&col={}",
                crate::net::url_encode(&id),
                row,
                col
            )),
            Ev::Local(action) => {
                let msg = match action {
                    LocalAction::BackupSave => match crate::local::save::backup() {
                        Ok(p) => format!("已备份 → {}", file_name(&p)),
                        Err(e) => format!("备份失败：{e}"),
                    },
                    LocalAction::OpenSaveDir => {
                        crate::local::save::open_dir();
                        "已打开存档目录".to_string()
                    }
                    LocalAction::RestoreLatest => match crate::local::save::restore_latest() {
                        Ok(p) => format!("已恢复 {}", file_name(&p)),
                        Err(e) => format!("恢复失败：{e}"),
                    },
                    LocalAction::OpenBili => {
                        crate::local::open_target("https://space.bilibili.com/");
                        "已打开 B 站主页".to_string()
                    }
                    LocalAction::OpenGithub => {
                        crate::local::open_target("https://github.com/");
                        "已打开 GitHub".to_string()
                    }
                    LocalAction::OpenDocs => {
                        if let Ok(exe) = std::env::current_exe() {
                            if let Some(dir) = exe.parent() {
                                let doc = dir.join("使用说明.txt");
                                if doc.is_file() {
                                    crate::local::open_path(&doc);
                                } else {
                                    crate::local::open_path(dir);
                                }
                            }
                        }
                        "已打开说明/目录".to_string()
                    }
                    LocalAction::OpenModDir => {
                        let dir = std::env::current_exe()
                            .ok()
                            .and_then(|p| p.parent().map(|d| d.join("mod")))
                            .filter(|p| p.is_dir());
                        match dir {
                            Some(d) => crate::local::open_path(&d),
                            None => {
                                if let Ok(exe) = std::env::current_exe() {
                                    if let Some(d) = exe.parent() {
                                        crate::local::open_path(d);
                                    }
                                }
                            }
                        }
                        "已打开 MOD 目录".to_string()
                    }
                    LocalAction::GotoLog => {
                        if let Some(i) = PAGES.iter().position(|p| p.key == "log") {
                            self.switch_page(i);
                        }
                        "已切到日志".to_string()
                    }
                    LocalAction::ExitApp => std::process::exit(0),
                };
                self.save_info = crate::local::save::info();
                self.toast = Some(Toast::show(msg));
            }
            Ev::BoardRefresh => {
                self.board.loaded = false;
                self.last_board = Instant::now() - Duration::from_secs(10);
            }
            Ev::BoardSave => {
                self.modal = Some(Modal::new(PromptKind::BoardName {
                    title: "保存当前战场",
                    hint: "留空 = 按时间自动命名",
                    def: "",
                }));
            }
            Ev::BoardLoad(f) => self.net.raw(format!(
                "/cmd?name=BoardLoad&file={}&parts=",
                crate::net::url_encode(&f)
            )),
            Ev::BoardExport(f) => self.net.raw(format!(
                "/cmd?name=BoardExport&file={}",
                crate::net::url_encode(&f)
            )),
            Ev::BoardDelete(f) => self.net.raw(format!(
                "/cmd?name=BoardDelete&file={}",
                crate::net::url_encode(&f)
            )),

            Ev::Prompt(p) => self.modal = Some(Modal::new(p)),
            Ev::Sheet(kind) => self.open_sheet(kind),
        }
    }

    fn open_sheet(&mut self, kind: SheetKind) {
        self.modal = None;
        match kind {
            SheetKind::Entity => {
                self.net.raw("/types".to_string());
                self.sheet = Some(Sheet::Entity(EntitySheet::new()));
            }
            SheetKind::Net => {
                self.net.raw("/cmd?name=NetStatus".to_string());
                self.net.raw("/cmd?name=NetRooms".to_string());
                self.sheet = Some(Sheet::Net(NetSheet::new()));
            }
            SheetKind::Cmd => self.sheet = Some(Sheet::Cmd(CmdSheet::new())),
            SheetKind::ModImport => self.sheet = Some(Sheet::Mods(ModSheet::new())),
            SheetKind::SaveTools => {
                let mut s = SaveSheet::new();
                s.reload();
                self.sheet = Some(Sheet::Save(s));
            }
            other => {
                if let Some(path) = crate::state::sheet_list_path(other) {
                    self.net.raw(path);
                }
                if matches!(other, SheetKind::TrickPool) {
                    self.net.raw("/packets?type=zombie".to_string());
                    self.net.raw("/get".to_string());
                }
                let mut p = Picker::new(other);

                if matches!(other, SheetKind::GlobalBullet) {
                    let cur = self.settings.get_str("BulletType");
                    p.picked = vec![cur];
                }
                self.sheet = Some(Sheet::Picker(p));
            }
        }
    }

    fn run_act(&mut self, act: SheetAct) {
        match act {
            SheetAct::Close => self.sheet = None,
            SheetAct::Pick(key) => {
                let kind = match self.sheet.as_ref() {
                    Some(Sheet::Picker(p)) => p.kind,
                    _ => return,
                };
                match kind {
                    SheetKind::GlobalBullet => {
                        self.net.set_str("BulletType", &key);
                        self.last_set = Instant::now();
                        self.toast = Some(Toast::show(if key.is_empty() {
                            "已清除自定义子弹".to_string()
                        } else {
                            format!("自定义子弹 → {key}")
                        }));
                        self.sheet = None;
                    }
                    SheetKind::PlantBullet | SheetKind::ZombieBullet => {
                        let zombie = matches!(kind, SheetKind::ZombieBullet);
                        self.pending_bullet = Some((zombie, key.clone()));
                        self.net.raw(format!(
                            "/packets?type={}",
                            if zombie { "zombie" } else { "plant" }
                        ));
                        if let Some(Sheet::Picker(p)) = self.sheet.as_mut() {
                            p.status = "正在逐卡应用…".to_string();
                        }
                    }
                    SheetKind::GardenCatalog => {
                        self.net.raw(format!(
                            "/cmd?name=GardenSpawn&id={}&count=1",
                            crate::net::url_encode(&key)
                        ));
                        if let Some(Sheet::Picker(p)) = self.sheet.as_mut() {
                            p.status = format!("已刷出 {key}");
                        }
                    }
                    SheetKind::CustomPlant => {
                        self.net.raw(format!(
                            "/cmd?name=CustomPlantSpawn&name={}&row=1&col=1",
                            crate::net::url_encode(&key)
                        ));
                        if let Some(Sheet::Picker(p)) = self.sheet.as_mut() {
                            p.status = format!("已种植 {key}");
                        }
                    }
                    _ => {}
                }
            }
            SheetAct::Apply(ids) => {
                if ids.is_empty() {
                    self.toast = Some(Toast::show("卡池为空，没有保存"));
                    return;
                }
                let wrote = crate::local::write_trick_pool(&ids);
                if wrote {
                    self.net.set_str("TrickReload", "1");
                } else {
                    self.net.set_str("TrickPool", &ids.join(","));
                }
                self.last_set = Instant::now();
                self.toast = Some(Toast::show(format!("目标卡池已保存 {} 张", ids.len())));
                self.sheet = None;
            }
            SheetAct::SelectType(id) => {
                self.net.raw(format!(
                    "/cfgprops?id={}",
                    crate::net::url_encode(&id)
                ));
            }
            SheetAct::SetProp(field, val) => {
                let Some(Sheet::Entity(e)) = self.sheet.as_ref() else {
                    return;
                };
                let Some(i) = e.sel else { return };
                let id = e.kinds[i].0.clone();
                self.net.raw(format!(
                    "/cfgset?id={}&f={}&v={}",
                    crate::net::url_encode(&id),
                    crate::net::url_encode(&field),
                    crate::net::url_encode(&val)
                ));
                if let Some(Sheet::Entity(e)) = self.sheet.as_mut() {
                    e.status = format!("{field} → {val}");
                    if let Some(row) = e.props.iter_mut().find(|r| r.field == field) {
                        row.value = val;
                    }
                }
            }
            SheetAct::Raw(path) => {
                self.net.raw(path);

                self.net.raw("/cmd?name=NetStatus".to_string());
            }
            SheetAct::Restore(p) => {
                let msg = match crate::local::save::restore_file(&p) {
                    Ok(_) => "已恢复该备份".to_string(),
                    Err(e) => e,
                };
                if let Some(Sheet::Save(s)) = self.sheet.as_mut() {
                    s.status = msg;
                    s.reload();
                }
                self.save_info = crate::local::save::info();
            }
            SheetAct::DropBackup(p) => {
                let msg = match crate::local::save::drop_backup(&p) {
                    Ok(_) => "已删除备份".to_string(),
                    Err(e) => e,
                };
                if let Some(Sheet::Save(s)) = self.sheet.as_mut() {
                    s.status = msg;
                    s.reload();
                }
            }
            SheetAct::RunCmds(list) => {
                for path in list {
                    self.net.raw(path);
                }
            }
        }
    }

    fn confirm_modal(&mut self) {
        let Some(mut modal) = self.modal.take() else {
            return;
        };
        match modal.prompt {
            PromptKind::Number { min, max, apply, .. } => match modal.text.trim().parse::<i32>() {
                Ok(v) => {
                    let v = v.clamp(min, max);
                    match apply {
                        NumApply::AddSun => self.net.raw(format!("/cmd?name=AddSun&num={v}")),
                        NumApply::Currency(t) => {
                            self.net.raw(format!("/cmd?name=SpawnCurrency&type={t}&num={v}"))
                        }
                    }
                    self.last_set = Instant::now();
                }
                Err(_) => {
                    modal.shake = 0.35;
                    self.modal = Some(modal);
                }
            },
            PromptKind::Text { field, .. } => {
                self.handle(Ev::SetStr(field, modal.text));
            }
            PromptKind::BoardName { .. } => {
                let nm = modal.text.trim().to_string();
                let mut url = String::from("/cmd?name=BoardSave&parts=");
                if !nm.is_empty() {
                    url.push_str("&nm=");
                    url.push_str(&crate::net::url_encode(&nm));
                }
                self.net.raw(url);
                self.board.loaded = false;
                self.last_board = Instant::now() - Duration::from_secs(10);
            }
        }
    }

    fn switch_page(&mut self, index: usize) {
        if index == self.page {
            return;
        }
        self.page = index;
        self.anims.clear();
        self.content.start();
        if PAGES[index].key == "save" {
            self.save_info = crate::local::save::info();
        }
    }

    fn status_text(&self) -> Option<String> {
        match page_status(PAGES[self.page].key) {
            Some(PageStatus::Home) => Some(format!(
                "{} · 已同步 {} 项设置\n服务地址 127.0.0.1:28999 · 版本 {}",
                if self.status.online {
                    "已连接游戏"
                } else {
                    "未连接游戏"
                },
                self.settings.len(),
                env!("CARGO_PKG_VERSION")
            )),
            Some(PageStatus::Garden) => Some(match &self.garden_json {
                Some(j) => crate::local::garden::status_text(j),
                None => "正在读取花园状态…".to_string(),
            }),
            Some(PageStatus::Save) => Some(self.save_info.clone()),
            Some(PageStatus::User) => Some(format!(
                "版本 {} · 运行 {} 分钟 · {}\n作者 小晓Air · 服务地址 127.0.0.1:28999",
                env!("CARGO_PKG_VERSION"),
                self.started.elapsed().as_secs() / 60,
                if self.status.online {
                    "已连接游戏"
                } else {
                    "未连接游戏"
                }
            )),
            None => None,
        }
    }

    fn summary(&self) -> String {
        let page = &PAGES[self.page];
        let on = page
            .items
            .iter()
            .filter(|it| matches!(it.ctl, Ctl::Switch) && self.settings.get_bool(it.name))
            .count();
        format!("{} · {} 项 · {} 项已开启", page.sub, page.items.len(), on)
    }
}

fn file_name(p: &std::path::Path) -> String {
    p.file_name()
        .map(|s| s.to_string_lossy().into_owned())
        .unwrap_or_else(|| p.display().to_string())
}

fn brief(b: &str) -> String {
    let t = b.trim().replace('\n', " ");
    if t.chars().count() > 60 {
        format!("{}…", t.chars().take(60).collect::<String>())
    } else {
        t
    }
}

fn parse_packets(body: &str) -> Vec<(String, String)> {
    let Ok(v) = serde_json::from_str::<serde_json::Value>(body) else {
        return Vec::new();
    };
    let Some(arr) = v.as_array() else {
        return Vec::new();
    };
    let mut out = Vec::new();
    for item in arr {
        match item {
            serde_json::Value::String(s) => out.push((s.clone(), s.clone())),
            serde_json::Value::Object(o) => {
                let id = o.get("id").and_then(|x| x.as_str()).unwrap_or("");
                let name = o.get("name").and_then(|x| x.as_str()).unwrap_or(id);
                if !id.is_empty() {
                    out.push((id.to_string(), name.to_string()));
                }
            }
            _ => {}
        }
    }
    out
}

fn parse_boards(body: &str) -> Vec<crate::state::BoardRow> {
    let Ok(v) = serde_json::from_str::<serde_json::Value>(body) else {
        return Vec::new();
    };
    let Some(arr) = v.as_array() else {
        return Vec::new();
    };
    arr.iter()
        .filter_map(|e| {
            let file = e.get("file").and_then(|x| x.as_str())?.to_string();
            Some(crate::state::BoardRow {
                file,
                name: e
                    .get("name")
                    .and_then(|x| x.as_str())
                    .unwrap_or("")
                    .to_string(),
                time: e
                    .get("time")
                    .and_then(|x| x.as_str())
                    .unwrap_or("")
                    .to_string(),
                plants: e.get("plants").and_then(|x| x.as_i64()).unwrap_or(0),
                zombies: e.get("zombies").and_then(|x| x.as_i64()).unwrap_or(0),
                sun: e.get("sun").and_then(|x| x.as_i64()).unwrap_or(-1),
            })
        })
        .collect()
}

fn sheet_from_name(s: &str) -> Option<SheetKind> {
    Some(match s {
        "bullet" | "bullets" => SheetKind::GlobalBullet,
        "plantbullet" => SheetKind::PlantBullet,
        "zombiebullet" => SheetKind::ZombieBullet,
        "trick" | "trickpool" => SheetKind::TrickPool,
        "garden" => SheetKind::GardenCatalog,
        "custom" => SheetKind::CustomPlant,
        "entity" | "types" => SheetKind::Entity,
        "net" => SheetKind::Net,
        "mods" | "mod" => SheetKind::ModImport,
        "cmd" => SheetKind::Cmd,
        "save" => SheetKind::SaveTools,
        _ => return None,
    })
}

fn parse_key_name(body: &str, k1: &str, k2: &str) -> Vec<(String, String)> {
    let Ok(v) = serde_json::from_str::<serde_json::Value>(body) else {
        return Vec::new();
    };
    let Some(arr) = v.as_array() else {
        return Vec::new();
    };
    arr.iter()
        .filter_map(|e| {
            let a = e.get(k1).and_then(|x| x.as_str())?.to_string();
            let b = e.get(k2).and_then(|x| x.as_str()).unwrap_or(&a).to_string();
            Some((a, b))
        })
        .collect()
}

fn parse_custom_plants(body: &str) -> Vec<PickRow> {
    let Ok(v) = serde_json::from_str::<serde_json::Value>(body) else {
        return Vec::new();
    };
    let Some(arr) = v.as_array() else {
        return Vec::new();
    };
    arr.iter()
        .filter_map(|e| {
            let name = e.get("name").and_then(|x| x.as_str())?.to_string();
            let tpl = e.get("template").and_then(|x| x.as_str()).unwrap_or("");
            let cost = e.get("cost").and_then(|x| x.as_i64()).unwrap_or(0);
            Some(PickRow {
                key: name.clone(),
                name,
                meta: format!("模板 {tpl} · {cost} 阳光"),
            })
        })
        .collect()
}

fn parse_props(body: &str) -> Vec<PropRow> {
    let Ok(v) = serde_json::from_str::<serde_json::Value>(body) else {
        return Vec::new();
    };
    let Some(arr) = v.as_array() else {
        return Vec::new();
    };
    arr.iter()
        .filter_map(|e| {
            let f = e.get("f").and_then(|x| x.as_str())?.to_string();
            let t = e.get("t").and_then(|x| x.as_str()).unwrap_or("").to_string();
            let g = e.get("g").and_then(|x| x.as_str()).unwrap_or("").to_string();
            let val = match e.get("v") {
                Some(serde_json::Value::String(s)) => s.clone(),
                Some(serde_json::Value::Null) | None => String::new(),
                Some(other) => other.to_string(),
            };
            Some(PropRow {
                field: f,
                ty: t,
                group: g,
                value: val.clone(),
                buf: val,
            })
        })
        .collect()
}

fn parse_rooms(body: &str) -> Vec<NetRoom> {
    let mut out = Vec::new();
    for line in body.lines().skip(1) {
        let Some(rest) = line.strip_prefix("room=") else {
            continue;
        };
        let parts: Vec<&str> = rest.split(',').collect();
        if parts.len() < 8 {
            continue;
        }
        out.push(NetRoom {
            code: parts[0].to_string(),
            players: parts[1].parse().unwrap_or(0),
            max: parts[2].parse().unwrap_or(0),
            started: parts[3] == "1",
            need_pass: parts[4] == "1",
            ttl: parts[5].parse().unwrap_or(-1),
            host: parts[7].to_string(),
        });
    }
    out
}

impl eframe::App for RemoteApp {
    fn clear_color(&self, _visuals: &egui::Visuals) -> [f32; 4] {
        let p = self.theme.palette();
        [
            p.bg.r() as f32 / 255.0,
            p.bg.g() as f32 / 255.0,
            p.bg.b() as f32 / 255.0,
            1.0,
        ]
    }

    fn logic(&mut self, _ctx: &Context, _frame: &mut eframe::Frame) {
        self.tick();
        self.pump();
    }

    fn ui(&mut self, ui: &mut egui::Ui, _frame: &mut eframe::Frame) {
        let ctx = ui.ctx().clone();
        let dt = frame_dt(&ctx);
        let time = ctx.input(|i| i.time) as f32;
        let mut animating = self.theme.update(dt);
        if self.content.step(dt) {
            animating = true;
        }
        if let Some(t) = self.flash_at {
            if Instant::now() >= t {
                self.flash_at = None;
                let next = if self.theme.dark() {
                    crate::theme::ThemeMode::Light
                } else {
                    crate::theme::ThemeMode::Dark
                };
                let screen = ui.max_rect();
                self.theme.set_mode(next, screen.center(), screen);
                animating = true;
            }
        }

        let mut clear_toast = false;
        if let Some(t) = &mut self.toast {
            t.t += dt;
            if !t.alive() {
                clear_toast = true;
            }
            animating = true;
        }
        if clear_toast {
            self.toast = None;
        }
        if let Some(m) = &mut self.modal {
            if m.open < 1.0 {
                m.open = (m.open + dt / 0.22).min(1.0);
                animating = true;
            }
            if m.shake > 0.0 {
                m.shake = (m.shake - dt).max(0.0);
                animating = true;
            }
        }

        {
            let screen = ui.max_rect();
                let pal = self.theme.palette();

                ui.painter()
                    .rect_filled(screen.expand(600.0), egui::CornerRadius::ZERO, pal.bg);

                if let Some(ripple) = &self.theme.ripple {
                    let target = self.theme.target_palette();
                    ui::ripple::underlay(ui.painter(), ripple, &target);
                }
                let layout = ui::layout(screen, PAGES.len());
                let page = &PAGES[self.page];

                ui::shadow(ui.painter(), layout.main, 18, &pal);
                ui::fill(ui.painter(), layout.main, 18, pal.surface);
                ui::outline(
                    ui.painter(),
                    layout.main,
                    18,
                    1.0,
                    crate::theme::with_alpha(pal.text, 0.06),
                );

                let summary = self.summary();
                let head = ui::header::show(
                    ui,
                    layout.header,
                    page,
                    &summary,
                    self.theme.mode,
                    self.status.online,
                    &pal,
                    &mut self.header,
                    time,
                    self.content.p(),
                    dt,
                );
                if head.drag {
                    ctx.send_viewport_cmd(egui::ViewportCommand::StartDrag);
                }
                if head.minimize {
                    ctx.send_viewport_cmd(egui::ViewportCommand::Minimized(true));
                }
                if head.close {
                    ctx.send_viewport_cmd(egui::ViewportCommand::Close);
                }
                if head.maximize {
                    let now = ctx.input(|i| i.viewport().maximized.unwrap_or(false));
                    ctx.send_viewport_cmd(egui::ViewportCommand::Maximized(!now));
                }
                if let Some((mode, at)) = head.theme {
                    self.theme.set_mode(mode, at, screen);
                }

                let nav = ui::nav::show(ui, layout.nav, PAGES, self.page, &mut self.nav, &pal, dt);
                if let Some(i) = nav.page {
                    self.switch_page(i);
                }

                let status_text = self.status_text();
                let appear = self.content.p();
                let kind = page_kind(page.key);
                let mut content = ui.new_child(egui::UiBuilder::new().max_rect(layout.content));
                let scroll = egui::ScrollArea::vertical()
                    .id_salt(("page", self.page))
                    .auto_shrink([false, false])
                    .scroll_bar_visibility(
                        egui::scroll_area::ScrollBarVisibility::AlwaysHidden,
                    )
                    .show(&mut content, |ui| {
                        let evs = match kind {
                            PageKind::Log => {
                                ui::log::show(ui, &self.logs, appear, &pal);
                                Vec::new()
                            }
                            PageKind::Spawn => ui::spawn::show(ui, &mut self.spawn, &pal, dt),
                            PageKind::Board => ui::board::show(ui, &mut self.board, &pal),
                            PageKind::Rows => ui::page::show(
                                ui,
                                page,
                                &mut self.anims,
                                &self.settings,
                                &pal,
                                dt,
                                appear,
                                status_text.as_deref(),
                            ),
                        };
                        for ev in evs {
                            self.handle(ev);
                        }
                    });
                ui::scrollbar(ui.painter(), layout.content, &scroll, &pal);

                if let Some(toast) = &self.toast {
                    ui::toast::show(ui, layout.main, toast, &pal);
                }

                let mut sheet_acts: Vec<SheetAct> = Vec::new();
                let mut sheet_moving = false;
                if let Some(sheet) = &mut self.sheet {
                    let step = |o: &mut f32| {
                        *o = (*o + dt / 0.20).min(1.0);
                        *o < 1.0
                    };
                    match sheet {
                        Sheet::Picker(p) => {
                            sheet_moving = step(&mut p.open);
                            sheet_acts = ui::sheet::picker::show(ui, screen, p, &pal);
                        }
                        Sheet::Entity(e) => {
                            sheet_moving = step(&mut e.open);
                            sheet_acts = ui::sheet::entity::show(ui, screen, e, &pal);
                        }
                        Sheet::Net(n) => {
                            sheet_moving = step(&mut n.open);
                            sheet_acts = ui::sheet::net::show(ui, screen, n, &pal);
                        }
                        Sheet::Cmd(c) => {
                            sheet_moving = step(&mut c.open);
                            sheet_acts = ui::sheet::misc::cmd(ui, screen, c, &pal);
                        }
                        Sheet::Mods(m) => {
                            sheet_moving = step(&mut m.open);
                            sheet_acts = ui::sheet::misc::mods(ui, screen, m, &pal);
                        }
                        Sheet::Save(s) => {
                            sheet_moving = step(&mut s.open);
                            sheet_acts = ui::sheet::misc::save(ui, screen, s, &pal);
                        }
                    }
                }
                if sheet_moving {
                    animating = true;
                }
                for act in sheet_acts {
                    self.run_act(act);
                }

                let mut modal_action: Option<bool> = None;
                if let Some(modal) = &mut self.modal {
                    let out = ui::modal::show(ui, screen, modal, &pal);
                    if out.confirm {
                        modal_action = Some(true);
                    } else if out.cancel {
                        modal_action = Some(false);
                    }
                }
                match modal_action {
                    Some(true) => self.confirm_modal(),
                    Some(false) => self.modal = None,
                    None => {}
                }

                if let Some(ripple) = &self.theme.ripple {
                    ui::ripple::overlay(ui.painter(), ripple, &pal);
                }
        }

        if animating || self.anims.iter().any(|a| a.moving()) {
            ctx.request_repaint_after(Duration::from_millis(8));
        } else {

            ctx.request_repaint_after(Duration::from_millis(200));
        }
    }
}
