use egui::{Align2, CornerRadius, Pos2, Rect, Sense, Stroke, StrokeKind, Ui};

use crate::state::{EntitySheet, SheetAct};
use crate::theme::{with_alpha, Palette};
use crate::ui::sheet as sh;

const LROW: f32 = 34.0;
const PPROW: f32 = 44.0;

pub fn show(ui: &mut Ui, screen: Rect, st: &mut EntitySheet, pal: &Palette) -> Vec<SheetAct> {
    let mut acts = Vec::new();
    let f = sh::begin(ui, screen, st.open, "实体属性表", "改的是卡牌配置层，对之后生成的实体生效", pal);
    if f.close {
        acts.push(SheetAct::Close);
        return acts;
    }

    let left_w = 218.0f32;
    let left = Rect::from_min_max(
        Pos2::new(f.body.left(), f.body.top()),
        Pos2::new(f.body.left() + left_w, f.body.max.y),
    );
    let right = Rect::from_min_max(
        Pos2::new(left.right() + 18.0, f.body.top()),
        f.body.max,
    );

    let search = Rect::from_min_size(left.min, egui::vec2(left.width(), 32.0));
    sh::search_box(ui, search, &mut st.filter, "搜索类型", pal);

    let list_rect = Rect::from_min_max(Pos2::new(left.left(), search.bottom() + 10.0), left.max);
    let filter = st.filter.trim().to_lowercase();
    let shown: Vec<usize> = st
        .kinds
        .iter()
        .enumerate()
        .filter(|(_, (id, name))| {
            filter.is_empty()
                || name.to_lowercase().contains(&filter)
                || id.to_lowercase().contains(&filter)
        })
        .map(|(i, _)| i)
        .collect();

    if st.kinds.is_empty() {
        ui.painter().text(
            list_rect.center(),
            Align2::CENTER_CENTER,
            if st.loaded {
                "没有可用类型"
            } else {
                "正在读取类型表…（游戏没开则为空）"
            },
            crate::regular(11.5),
            pal.faint,
        );
    } else {
        let mut child = ui.new_child(egui::UiBuilder::new().max_rect(list_rect));
        child.set_clip_rect(list_rect);
        let out = egui::ScrollArea::vertical()
            .id_salt("entity_types")
            .auto_shrink([false, false])
            .scroll_bar_visibility(egui::scroll_area::ScrollBarVisibility::AlwaysHidden)
            .show(&mut child, |ui| {
                let h = shown.len() as f32 * (LROW + 3.0) + 4.0;
                let (_, area) = ui.allocate_space(egui::vec2(ui.available_width(), h));
                let p = ui.painter().clone();
                let mut hit = None;
                for (k, &i) in shown.iter().enumerate() {
                    let r = Rect::from_min_size(
                        Pos2::new(area.left(), area.top() + k as f32 * (LROW + 3.0)),
                        egui::vec2(area.width(), LROW),
                    );
                    let resp = ui.allocate_rect(r, Sense::click());
                    let sel = st.sel == Some(i);
                    let hov = ui.ctx().animate_bool_with_time(
                        ui.scope_id().with(("etype", i)),
                        resp.hovered(),
                        0.12,
                    );
                    if sel {
                        p.rect_filled(r, CornerRadius::same(9), with_alpha(pal.text, 0.12));
                    } else if hov > 0.0 {
                        p.rect_filled(r, CornerRadius::same(9), with_alpha(pal.surface_hi, hov));
                    }
                    p.text(
                        Pos2::new(r.left() + 12.0, r.center().y),
                        Align2::LEFT_CENTER,
                        &st.kinds[i].1,
                        crate::regular(12.0),
                        if sel { pal.text } else { pal.dim },
                    );
                    if resp.clicked() && ui.rect_contains_pointer(r) {
                        hit = Some(i);
                    }
                }
                hit
            });
        crate::ui::scrollbar(ui.painter(), list_rect, &out, pal);
        if let Some(i) = out.inner {
            st.sel = Some(i);
            st.props.clear();
            st.loading = true;
            st.status = "读取字段…".to_string();
            acts.push(SheetAct::SelectType(st.kinds[i].0.clone()));
        }
    }

    let p = ui.painter().clone();
    let head = Rect::from_min_size(right.min, egui::vec2(right.width(), 26.0));
    match st.sel {
        Some(i) => {
            p.text(
                Pos2::new(head.left(), head.center().y),
                Align2::LEFT_CENTER,
                format!("{}  ·  {} 个字段", st.kinds[i].1, st.props.len()),
                crate::bold(13.0),
                pal.text,
            );
            p.text(
                Pos2::new(head.right(), head.center().y),
                Align2::RIGHT_CENTER,
                "改完点「应用」",
                crate::regular(11.0),
                pal.faint,
            );
        }
        None => {
            p.text(
                Pos2::new(head.left(), head.center().y),
                Align2::LEFT_CENTER,
                "← 先在左边选一个类型",
                crate::regular(12.0),
                pal.faint,
            );
        }
    }

    let props_rect = Rect::from_min_max(Pos2::new(right.left(), head.bottom() + 8.0), right.max);
    if st.sel.is_some() && st.props.is_empty() && !st.loading {
        p.text(
            props_rect.center(),
            Align2::CENTER_CENTER,
            "这个类型没有可改的简单字段",
            crate::regular(11.5),
            pal.faint,
        );
    } else if !st.props.is_empty() {
        let mut child = ui.new_child(egui::UiBuilder::new().max_rect(props_rect));
        child.set_clip_rect(props_rect);
        let out = egui::ScrollArea::vertical()
            .id_salt("entity_props")
            .auto_shrink([false, false])
            .scroll_bar_visibility(egui::scroll_area::ScrollBarVisibility::AlwaysHidden)
            .show(&mut child, |ui| {
                let h = st.props.len() as f32 * (PPROW + 4.0) + 4.0;
                let (_, area) = ui.allocate_space(egui::vec2(ui.available_width(), h));
                let p = ui.painter().clone();
                let mut hits: Vec<(usize, bool)> = Vec::new();
                for (i, row) in st.props.iter_mut().enumerate() {
                    let r = Rect::from_min_size(
                        Pos2::new(area.left(), area.top() + i as f32 * (PPROW + 4.0)),
                        egui::vec2(area.width(), PPROW),
                    );
                    let hov = ui
                        .ctx()
                        .animate_bool_with_time(ui.scope_id().with(("eprop", i)), ui.rect_contains_pointer(r), 0.12);
                    if hov > 0.0 {
                        p.rect_filled(r, CornerRadius::same(10), with_alpha(pal.surface_hi, hov * 0.9));
                    }
                    p.text(
                        Pos2::new(r.left() + 12.0, r.center().y - 7.0),
                        Align2::LEFT_CENTER,
                        &row.field,
                        crate::regular(12.0),
                        pal.text,
                    );
                    p.text(
                        Pos2::new(r.left() + 12.0, r.center().y + 9.0),
                        Align2::LEFT_CENTER,
                        format!("{} · {}", row.group, row.ty),
                        crate::regular(10.0),
                        pal.faint,
                    );

                    let apply = Rect::from_min_size(
                        Pos2::new(r.right() - 58.0, r.center().y - 14.0),
                        egui::vec2(50.0, 28.0),
                    );
                    let edit = Rect::from_min_size(
                        Pos2::new(apply.left() - 116.0, r.center().y - 14.0),
                        egui::vec2(108.0, 28.0),
                    );
                    p.rect_filled(edit, CornerRadius::same(8), pal.surface_hi);
                    p.rect_stroke(
                        edit,
                        CornerRadius::same(8),
                        Stroke::new(1.0, with_alpha(pal.text, 0.10)),
                        StrokeKind::Inside,
                    );
                    let inner =
                        Rect::from_center_size(edit.center(), egui::vec2(edit.width() - 16.0, 18.0));
                    ui.put(
                        inner,
                        egui::TextEdit::singleline(&mut row.buf)
                            .font(crate::regular(11.5))
                            .text_color(pal.text)
                            .frame(egui::Frame::NONE)
                            .desired_width(inner.width()),
                    );
                    let ar = ui.allocate_rect(apply, Sense::click());
                    if ar.hovered() {
                        p.rect_filled(apply, CornerRadius::same(8), with_alpha(pal.text, 0.10));
                    }
                    p.text(
                        apply.center(),
                        Align2::CENTER_CENTER,
                        "应用",
                        crate::regular(11.5),
                        pal.text,
                    );
                    if ar.clicked() && ui.rect_contains_pointer(apply) {
                        hits.push((i, true));
                    }
                }
                hits
            });
        crate::ui::scrollbar(ui.painter(), props_rect, &out, pal);
        for (i, _) in out.inner {
            let row = &st.props[i];
            acts.push(SheetAct::SetProp(row.field.clone(), row.buf.clone()));
        }
    }

    let foot = Rect::from_min_max(
        Pos2::new(f.card.left() + 26.0, f.card.bottom() - 62.0),
        Pos2::new(f.card.right() - 26.0, f.card.bottom() - 26.0),
    );
    ui.painter().text(
        Pos2::new(foot.left(), foot.center().y),
        Align2::LEFT_CENTER,
        if st.status.is_empty() { "选择类型后即可改字段" } else { st.status.as_str() },
        crate::regular(11.5),
        pal.dim,
    );
    let close = Rect::from_min_size(
        Pos2::new(foot.right() - 96.0, foot.top() + 2.0),
        egui::vec2(96.0, 34.0),
    );
    if sh::button(ui, close, "关闭", false, pal) {
        acts.push(SheetAct::Close);
    }

    acts
}
