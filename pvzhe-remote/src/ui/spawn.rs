use egui::{Align2, CornerRadius, Pos2, Rect, Sense, Stroke, StrokeKind, Ui};

use crate::state::{Ev, SpawnState};
use crate::theme::{with_alpha, Palette};

const CHIP_W: f32 = 92.0;
const CHIP_H: f32 = 32.0;
const CHIP_GAP: f32 = 8.0;

pub fn show(ui: &mut Ui, st: &mut SpawnState, pal: &Palette, dt: f32) -> Vec<Ev> {
    let mut evs = Vec::new();
    let width = ui.available_width().max(360.0);
    let (_, bar) = ui.allocate_space(egui::vec2(width, 46.0));
    let p = ui.painter().clone();

    let seg = Rect::from_min_size(bar.min, egui::vec2(148.0, 32.0));
    p.rect_filled(seg, CornerRadius::same(10), pal.surface_hi);
    st.seg.to(st.kind as f32);
    st.seg.step(dt);
    let ind = Rect::from_min_size(
        Pos2::new(seg.left() + 2.0 + 71.0 * st.seg.x.clamp(0.0, 1.0), seg.top() + 2.0),
        egui::vec2(71.0, 28.0),
    );
    p.rect_filled(ind, CornerRadius::same(8), pal.invert);
    for (i, label) in ["植物", "僵尸"].iter().enumerate() {
        let r = Rect::from_min_size(
            Pos2::new(seg.left() + 2.0 + 71.0 * i as f32, seg.top() + 2.0),
            egui::vec2(71.0, 28.0),
        );
        let d = (i as f32 - st.seg.x).abs();
        p.text(
            r.center(),
            Align2::CENTER_CENTER,
            *label,
            crate::regular(12.5),
            if d < 0.5 { pal.on_invert } else { pal.dim },
        );
        if ui.allocate_rect(r, Sense::click()).clicked() && st.kind != i as u8 {
            st.kind = i as u8;
            st.loaded_kind = None;
            st.items.clear();
        }
    }

    let mut x = seg.right() + 18.0;
    for is_row in [true, false] {
        let label = if is_row { "行" } else { "列" };
        p.text(
            Pos2::new(x, bar.center().y),
            Align2::LEFT_CENTER,
            label,
            crate::regular(12.0),
            pal.dim,
        );
        x += 22.0;
        let minus = Rect::from_min_size(Pos2::new(x, bar.center().y - 15.0), egui::vec2(28.0, 30.0));
        let value = if is_row { st.row } else { st.col };
        let plus = minus.translate(egui::vec2(60.0, 0.0));
        for (rect, delta, txt) in [(minus, -1, "－"), (plus, 1, "＋")] {
            let resp = ui.allocate_rect(rect, Sense::click());
            if resp.hovered() {
                p.rect_filled(rect, CornerRadius::same(8), pal.surface_hi);
            }
            p.text(
                rect.center(),
                Align2::CENTER_CENTER,
                txt,
                crate::regular(13.0),
                if resp.hovered() { pal.text } else { pal.dim },
            );
            if resp.clicked() {
                let v = (value + delta).clamp(1, if is_row { 5 } else { 9 });
                if is_row {
                    st.row = v;
                } else {
                    st.col = v;
                }
            }
        }
        p.text(
            Pos2::new(minus.right() + 16.0, bar.center().y),
            Align2::CENTER_CENTER,
            value.to_string(),
            crate::bold(13.0),
            pal.text,
        );
        x = plus.right() + 18.0;
    }

    let search_w = 220.0f32;
    let search = Rect::from_min_size(
        Pos2::new(bar.right() - search_w, bar.center().y - 15.0),
        egui::vec2(search_w, 30.0),
    );
    p.rect_filled(search, CornerRadius::same(9), pal.surface_hi);
    p.rect_stroke(
        search,
        CornerRadius::same(9),
        Stroke::new(1.0, with_alpha(pal.text, 0.10)),
        StrokeKind::Inside,
    );
    if st.filter.is_empty() {
        p.text(
            Pos2::new(search.left() + 12.0, search.center().y),
            Align2::LEFT_CENTER,
            "搜索名称 / id",
            crate::regular(11.5),
            pal.faint,
        );
    }
    let edit_rect = Rect::from_center_size(search.center(), egui::vec2(search.width() - 20.0, 18.0));
    ui.put(
        edit_rect,
        egui::TextEdit::singleline(&mut st.filter)
            .font(crate::regular(12.0))
            .text_color(pal.text)
            .frame(egui::Frame::NONE)
            .desired_width(edit_rect.width()),
    );

    let cols = ((width + CHIP_GAP) / (CHIP_W + CHIP_GAP)).floor().max(1.0) as usize;
    let filter = st.filter.trim().to_lowercase();
    let shown: Vec<&(String, String)> = st
        .items
        .iter()
        .filter(|(id, name)| {
            filter.is_empty()
                || name.to_lowercase().contains(&filter)
                || id.to_lowercase().contains(&filter)
        })
        .collect();

    let rows = shown.len().div_ceil(cols);
    let (_, grid) = ui.allocate_space(egui::vec2(width, rows as f32 * (CHIP_H + CHIP_GAP) + 12.0));

    if st.items.is_empty() {
        p.text(
            grid.center(),
            Align2::CENTER_CENTER,
            "正在从游戏读取列表…（游戏没开则为空）",
            crate::regular(12.0),
            pal.faint,
        );
        return evs;
    }
    if shown.is_empty() {
        p.text(
            grid.center(),
            Align2::CENTER_CENTER,
            "没有匹配项",
            crate::regular(12.0),
            pal.faint,
        );
        return evs;
    }

    for (i, (id, name)) in shown.iter().enumerate() {
        let r = i / cols;
        let c = i % cols;
        let rect = Rect::from_min_size(
            Pos2::new(
                grid.left() + c as f32 * (CHIP_W + CHIP_GAP),
                grid.top() + r as f32 * (CHIP_H + CHIP_GAP),
            ),
            egui::vec2(CHIP_W, CHIP_H),
        );
        let resp = ui.allocate_rect(rect, Sense::click());

        let breathe = if resp.is_pointer_button_down_on() { 0.94 } else { 1.0 };
        let rr = Rect::from_center_size(rect.center(), rect.size() * breathe);
        let bg = if resp.hovered() { pal.invert } else { pal.surface_hi };
        let fg = if resp.hovered() { pal.on_invert } else { pal.text };
        p.rect_filled(rr, CornerRadius::same(10), bg);
        if !resp.hovered() {
            p.rect_stroke(
                rr,
                CornerRadius::same(10),
                Stroke::new(1.0, with_alpha(pal.text, 0.07)),
                StrokeKind::Inside,
            );
        }

        let shown_name: String = name.chars().take(6).collect();
        p.text(
            rr.center(),
            Align2::CENTER_CENTER,
            shown_name,
            crate::regular(12.0),
            fg,
        );
        if resp.clicked() {
            evs.push(Ev::Spawn(id.clone(), st.row, st.col));
        }
    }

    evs
}
