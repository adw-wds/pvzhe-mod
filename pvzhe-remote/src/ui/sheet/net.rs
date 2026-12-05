use egui::{Align2, CornerRadius, Pos2, Rect, Sense, Stroke, StrokeKind, Ui};

use crate::net::url_encode;
use crate::state::{NetSheet, SheetAct};
use crate::theme::{with_alpha, Palette};
use crate::ui::sheet as sh;

const RROW: f32 = 46.0;

pub fn show(ui: &mut Ui, screen: Rect, st: &mut NetSheet, pal: &Palette) -> Vec<SheetAct> {
    let mut acts = Vec::new();
    let f = sh::begin(ui, screen, st.open, "联机房间", "开房 / 加入 / 查看大厅", pal);
    if f.close {
        acts.push(SheetAct::Close);
        return acts;
    }
    let p = ui.painter().clone();

    let pairs = st.status_pairs();
    let mut chips: Vec<(String, String)> = Vec::new();
    let get = |k: &str| {
        pairs
            .iter()
            .find(|(kk, _)| kk == k)
            .map(|(_, v)| v.clone())
            .unwrap_or_default()
    };
    let state = get("state");
    let role = get("role");
    let room = get("room");
    let count = get("count");
    let max = get("max");
    let nick = get("myname");
    if !state.is_empty() {
        chips.push(("状态".into(), state));
    }
    if !role.is_empty() {
        chips.push(("身份".into(), role));
    }
    if !room.is_empty() {
        chips.push(("房间".into(), room));
    }
    if !count.is_empty() {
        chips.push(("人数".into(), format!("{count}/{max}")));
    }
    if !nick.is_empty() {
        chips.push(("昵称".into(), nick));
    }

    let strip = Rect::from_min_size(f.body.min, egui::vec2(f.body.width(), 40.0));
    p.rect_filled(strip, CornerRadius::same(12), pal.surface_hi);
    if chips.is_empty() {
        p.text(
            Pos2::new(strip.left() + 14.0, strip.center().y),
            Align2::LEFT_CENTER,
            if st.loaded {
                "未连接大厅（点右下「开大厅」）"
            } else {
                "正在读取联机状态…"
            },
            crate::regular(11.5),
            pal.faint,
        );
    } else {
        let mut x = strip.left() + 14.0;
        for (k, v) in &chips {
            let label = format!("{k} {v}");
            let w = crate::ui::text_width(ui, &label, crate::regular(11.5)) + 16.0;
            if x + w > strip.right() - 10.0 {
                break;
            }
            p.text(
                Pos2::new(x, strip.center().y),
                Align2::LEFT_CENTER,
                &label,
                crate::regular(11.5),
                pal.text,
            );
            x += w + 6.0;
        }
    }

    let list_rect = Rect::from_min_max(
        Pos2::new(f.body.left(), strip.bottom() + 12.0),
        Pos2::new(f.body.right(), f.body.bottom() - 50.0),
    );
    if st.rooms.is_empty() {
        p.text(
            list_rect.center(),
            Align2::CENTER_CENTER,
            "暂无房间 —— 先「开大厅」，或自己「建房」",
            crate::regular(11.5),
            pal.faint,
        );
    } else {
        let mut child = ui.new_child(egui::UiBuilder::new().max_rect(list_rect));
        child.set_clip_rect(list_rect);
        let out = egui::ScrollArea::vertical()
            .id_salt("net_rooms")
            .auto_shrink([false, false])
            .scroll_bar_visibility(egui::scroll_area::ScrollBarVisibility::AlwaysHidden)
            .show(&mut child, |ui| {
                let h = st.rooms.len() as f32 * (RROW + 6.0) + 4.0;
                let (_, area) = ui.allocate_space(egui::vec2(ui.available_width(), h));
                let p = ui.painter().clone();
                let mut hit = None;
                for (i, room) in st.rooms.iter().enumerate() {
                    let r = Rect::from_min_size(
                        Pos2::new(area.left(), area.top() + i as f32 * (RROW + 6.0)),
                        egui::vec2(area.width(), RROW),
                    );
                    let hov = ui.ctx().animate_bool_with_time(
                        ui.scope_id().with(("room", i)),
                        ui.rect_contains_pointer(r),
                        0.12,
                    );
                    if hov > 0.0 {
                        p.rect_filled(r, CornerRadius::same(11), with_alpha(pal.surface_hi, hov));
                    }
                    p.text(
                        Pos2::new(r.left() + 14.0, r.center().y - 7.0),
                        Align2::LEFT_CENTER,
                        format!("房间 {}", room.code),
                        crate::bold(12.5),
                        pal.text,
                    );
                    let mut meta = format!("{}/{} 人 · 房主 {}", room.players, room.max, room.host);
                    if room.started {
                        meta.push_str(" · 已开始");
                    }
                    if room.need_pass {
                        meta.push_str(" · 需口令");
                    }
                    if room.ttl >= 0 {
                        meta.push_str(&format!(" · 剩 {} 分", room.ttl));
                    }
                    p.text(
                        Pos2::new(r.left() + 14.0, r.center().y + 9.0),
                        Align2::LEFT_CENTER,
                        meta,
                        crate::regular(10.5),
                        pal.dim,
                    );

                    let b = Rect::from_min_size(
                        Pos2::new(r.right() - 74.0, r.center().y - 13.0),
                        egui::vec2(60.0, 26.0),
                    );
                    let br = ui.allocate_rect(b, Sense::click());
                    if br.hovered() {
                        p.rect_filled(b, CornerRadius::same(8), with_alpha(pal.text, 0.10));
                    }
                    p.rect_stroke(
                        b,
                        CornerRadius::same(8),
                        Stroke::new(1.0, with_alpha(pal.text, 0.16)),
                        StrokeKind::Inside,
                    );
                    p.text(
                        b.center(),
                        Align2::CENTER_CENTER,
                        "加入",
                        crate::regular(11.5),
                        pal.text,
                    );
                    if br.clicked() && ui.rect_contains_pointer(b) {
                        hit = Some(i);
                    }
                }
                hit
            });
        crate::ui::scrollbar(ui.painter(), list_rect, &out, pal);
        if let Some(i) = out.inner {
            st.code = st.rooms[i].code.clone();
            acts.push(SheetAct::Raw(join_path(st)));
        }
    }

    let row = Rect::from_min_size(
        Pos2::new(f.body.left(), f.body.bottom() - 40.0),
        egui::vec2(f.body.width(), 32.0),
    );
    let w = (row.width() - 24.0) / 3.0;
    let nick = Rect::from_min_size(row.min, egui::vec2(w, row.height()));
    let code = Rect::from_min_size(Pos2::new(row.left() + w + 12.0, row.top()), egui::vec2(w, row.height()));
    let pass = Rect::from_min_size(Pos2::new(row.left() + (w + 12.0) * 2.0, row.top()), egui::vec2(w, row.height()));
    sh::input(ui, nick, &mut st.nick, "昵称（可空）", pal);
    sh::input(ui, code, &mut st.code, "房间码", pal);
    sh::input(ui, pass, &mut st.pass, "口令（可空）", pal);

    let foot = Rect::from_min_max(
        Pos2::new(f.card.left() + 26.0, f.card.bottom() - 62.0),
        Pos2::new(f.card.right() - 26.0, f.card.bottom() - 26.0),
    );
    let labels = ["开大厅", "刷新", "建房", "加入", "离开"];
    let bw = 78.0;
    for (i, label) in labels.iter().enumerate() {
        let b = Rect::from_min_size(
            Pos2::new(foot.right() - (labels.len() - i) as f32 * (bw + 8.0) + 8.0, foot.top() + 2.0),
            egui::vec2(bw, 34.0),
        );
        let primary = *label == "建房" || *label == "加入";
        if sh::button(ui, b, label, primary, pal) {
            let path = match *label {
                "开大厅" => "/cmd?name=NetLobby".to_string(),
                "刷新" => "/cmd?name=NetRooms".to_string(),
                "建房" => {
                    let mut s = format!("/cmd?name=NetCreate&nick={}", url_encode(st.nick.trim()));
                    if !st.pass.trim().is_empty() {
                        s.push_str(&format!("&pass={}", url_encode(st.pass.trim())));
                    }
                    s
                }
                "加入" => join_path(st),
                _ => "/cmd?name=NetLeave".to_string(),
            };
            acts.push(SheetAct::Raw(path));
        }
    }

    acts
}

fn join_path(st: &NetSheet) -> String {
    let mut s = format!(
        "/cmd?name=NetJoin&code={}&nick={}",
        url_encode(st.code.trim()),
        url_encode(st.nick.trim())
    );
    if !st.pass.trim().is_empty() {
        s.push_str(&format!("&pass={}", url_encode(st.pass.trim())));
    }
    s
}
