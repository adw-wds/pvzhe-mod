use egui::{Align2, CornerRadius, Pos2, Rect, Sense, Stroke, StrokeKind, Ui};

use crate::state::{BoardState, Ev};
use crate::theme::{with_alpha, Palette};

const ROW_H: f32 = 58.0;

pub fn show(ui: &mut Ui, st: &mut BoardState, pal: &Palette) -> Vec<Ev> {
    let mut evs = Vec::new();
    let width = ui.available_width().max(360.0);
    let (_, bar) = ui.allocate_space(egui::vec2(width, 50.0));
    let p = ui.painter().clone();

    let save = Rect::from_min_size(bar.min, egui::vec2(136.0, 34.0));
    let sr = ui.allocate_rect(save, Sense::click());
    let save_bg = if sr.hovered() { pal.text } else { pal.invert };
    p.rect_filled(save, CornerRadius::same(10), save_bg);
    p.text(
        save.center(),
        Align2::CENTER_CENTER,
        "保存当前战场",
        crate::regular(12.5),
        pal.on_invert,
    );
    if sr.clicked() {
        evs.push(Ev::BoardSave);
    }

    let refresh = save.translate(egui::vec2(148.0, 0.0));
    let rr = ui.allocate_rect(refresh, Sense::click());
    if rr.hovered() {
        p.rect_filled(refresh, CornerRadius::same(10), pal.surface_hi);
    }
    p.rect_stroke(
        refresh,
        CornerRadius::same(10),
        Stroke::new(1.0, with_alpha(pal.text, 0.18)),
        StrokeKind::Inside,
    );
    p.text(
        refresh.center(),
        Align2::CENTER_CENTER,
        "刷新",
        crate::regular(12.5),
        pal.text,
    );
    if rr.clicked() {
        evs.push(Ev::BoardRefresh);
    }

    let text = if st.status.is_empty() {
        format!("共 {} 个阵型", st.rows.len())
    } else {
        st.status.clone()
    };
    p.text(
        Pos2::new(bar.right(), bar.center().y),
        Align2::RIGHT_CENTER,
        text,
        crate::regular(11.5),
        pal.dim,
    );

    let list_h = (st.rows.len() as f32 * (ROW_H + 6.0)).max(160.0) + 12.0;
    let (_, list) = ui.allocate_space(egui::vec2(width, list_h));
    if st.rows.is_empty() {
        ui.painter().text(
            Pos2::new(list.left(), list.top() + 70.0),
            Align2::LEFT_CENTER,
            if st.loaded {
                "还没有保存过阵型 —— 进游戏摆好阵，点左上「保存当前战场」"
            } else {
                "正在读取阵型列表…（游戏没开则为空）"
            },
            crate::regular(12.0),
            pal.faint,
        );
        return evs;
    }

    let mut y = list.top();
    for (i, row) in st.rows.iter().enumerate() {
        let r = Rect::from_min_size(Pos2::new(list.left(), y), egui::vec2(list.width(), ROW_H));
        y += ROW_H + 6.0;

        let hov = ui.ctx().animate_bool_with_time(
            ui.scope_id().with(("board", i)),
            ui.rect_contains_pointer(r),
            0.14,
        );
        if hov > 0.0 {
            p.rect_filled(
                r,
                CornerRadius::same(12),
                with_alpha(pal.surface_hi, hov * 0.9),
            );
        }

        let title = if row.name.is_empty() {
            row.file.as_str()
        } else {
            row.name.as_str()
        };
        p.text(
            Pos2::new(r.left() + 18.0, r.center().y - 9.0),
            Align2::LEFT_CENTER,
            title,
            crate::bold(13.5),
            pal.text,
        );
        let mut meta = format!("植物 {} · 僵尸 {}", row.plants, row.zombies);
        if row.sun >= 0 {
            meta.push_str(&format!(" · 阳光 {}", row.sun));
        }
        if !row.time.is_empty() {
            meta.push_str(&format!(" · {}", row.time));
        }
        p.text(
            Pos2::new(r.left() + 18.0, r.center().y + 11.0),
            Align2::LEFT_CENTER,
            meta,
            crate::regular(11.0),
            pal.dim,
        );

        for (k, (label, ev)) in [
            ("加载", Ev::BoardLoad(row.file.clone())),
            ("导出", Ev::BoardExport(row.file.clone())),
            ("删除", Ev::BoardDelete(row.file.clone())),
        ]
        .into_iter()
        .enumerate()
        {
            let b = Rect::from_min_size(
                Pos2::new(r.right() - 18.0 - (3 - k) as f32 * 62.0, r.center().y - 14.0),
                egui::vec2(54.0, 28.0),
            );
            let br = ui.allocate_rect(b, Sense::click());
            let danger = label == "删除";
            if br.hovered() {
                p.rect_filled(
                    b,
                    CornerRadius::same(9),
                    if danger {
                        with_alpha(pal.text, 0.10)
                    } else {
                        pal.surface_hi
                    },
                );
            }
            p.rect_stroke(
                b,
                CornerRadius::same(9),
                Stroke::new(1.0, with_alpha(pal.text, 0.16)),
                StrokeKind::Inside,
            );
            p.text(
                b.center(),
                Align2::CENTER_CENTER,
                label,
                crate::regular(11.5),
                if br.hovered() { pal.text } else { pal.dim },
            );
            if br.clicked() {
                evs.push(ev);
            }
        }
    }

    evs
}
