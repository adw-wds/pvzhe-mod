use egui::{CornerRadius, Pos2, Rect, Sense, Ui};

use crate::state::{Picker, SheetAct, SheetKind};
use crate::theme::{with_alpha, Palette};
use crate::ui::sheet as sh;

pub fn show(ui: &mut Ui, screen: Rect, st: &mut Picker, pal: &Palette) -> Vec<SheetAct> {
    let mut acts = Vec::new();
    let f = sh::begin(
        ui,
        screen,
        st.open,
        st.kind.title(),
        st.kind.sub(),
        pal,
    );
    if f.close {
        acts.push(SheetAct::Close);
        return acts;
    }

    let multi = st.kind.multi();
    let mut top = f.body.top();

    if matches!(st.kind, SheetKind::TrickPool) {
        let seg = Rect::from_min_size(Pos2::new(f.body.left(), top), egui::vec2(168.0, 30.0));
        let p = ui.painter().clone();
        p.rect_filled(seg, CornerRadius::same(10), pal.surface_hi);
        let one = (seg.width() - 4.0) / 2.0;
        for (i, label) in ["植物", "僵尸"].iter().enumerate() {
            let r = Rect::from_min_size(
                Pos2::new(seg.left() + 2.0 + one * i as f32, seg.top() + 2.0),
                egui::vec2(one, seg.height() - 4.0),
            );
            if st.tab == i {
                p.rect_filled(r, CornerRadius::same(8), pal.invert);
            }
            p.text(
                r.center(),
                egui::Align2::CENTER_CENTER,
                *label,
                crate::regular(12.0),
                if st.tab == i { pal.on_invert } else { pal.dim },
            );
            if ui.allocate_rect(r, Sense::click()).clicked() {
                st.tab = i;
            }
        }

        p.text(
            Pos2::new(f.body.right(), seg.center().y),
            egui::Align2::RIGHT_CENTER,
            format!("已选 {} 张", st.picked.len()),
            crate::regular(11.5),
            pal.dim,
        );
        top += 38.0;
    }

    let search = Rect::from_min_size(
        Pos2::new(f.body.left(), top),
        egui::vec2(f.body.width(), 34.0),
    );
    sh::search_box(ui, search, &mut st.filter, "搜索名称 / id", pal);
    top += 44.0;

    let filter = st.filter.trim().to_lowercase();
    let shown: Vec<usize> = st
        .rows
        .iter()
        .enumerate()
        .filter(|(_, r)| {
            let tab_ok = if matches!(st.kind, SheetKind::TrickPool) {
                (st.tab == 0) == (r.meta != "僵尸")
            } else {
                true
            };
            tab_ok
                && (filter.is_empty()
                    || r.name.to_lowercase().contains(&filter)
                    || r.key.to_lowercase().contains(&filter))
        })
        .map(|(i, _)| i)
        .collect();

    let list = Rect::from_min_max(Pos2::new(f.body.left(), top), f.body.max);
    if st.rows.is_empty() {
        ui.painter().text(
            list.center(),
            egui::Align2::CENTER_CENTER,
            if st.loaded {
                "列表为空（游戏里没有可用数据）"
            } else {
                "正在从游戏读取…（游戏没开则为空）"
            },
            crate::regular(12.0),
            pal.faint,
        );
    } else if shown.is_empty() {
        ui.painter().text(
            list.center(),
            egui::Align2::CENTER_CENTER,
            "没有匹配项",
            crate::regular(12.0),
            pal.faint,
        );
    } else {
        let mut child = ui.new_child(egui::UiBuilder::new().max_rect(list));
        child.set_clip_rect(list);
        let out = egui::ScrollArea::vertical()
            .id_salt(("pick", st.kind as u8))
            .auto_shrink([false, false])
            .scroll_bar_visibility(egui::scroll_area::ScrollBarVisibility::AlwaysHidden)
            .show(&mut child, |ui| {
                let items: Vec<(String, String, bool, bool)> = shown
                    .iter()
                    .map(|&i| {
                        let r = &st.rows[i];
                        let sel = st.picked.iter().any(|k| k == &r.key);
                        (r.name.clone(), r.meta.clone(), sel, false)
                    })
                    .collect();
                let h = sh::list_height(items.len()) + 4.0;
                let (_, area) = ui.allocate_space(egui::vec2(ui.available_width(), h));
                sh::rows(ui, area, &items, pal).map(|k| shown[k])
            });
        crate::ui::scrollbar(ui.painter(), list, &out, pal);
        if let Some(idx) = out.inner {
            let key = st.rows[idx].key.clone();
            if multi {
                if let Some(pos) = st.picked.iter().position(|k| k == &key) {
                    st.picked.remove(pos);
                } else {
                    st.picked.push(key);
                }
            } else {
                st.picked = vec![key.clone()];
                acts.push(SheetAct::Pick(key));
            }
        }
    }

    let foot = Rect::from_min_max(
        Pos2::new(f.card.left() + 26.0, f.card.bottom() - 62.0),
        Pos2::new(f.card.right() - 26.0, f.card.bottom() - 26.0),
    );
    ui.painter().text(
        Pos2::new(foot.left(), foot.center().y),
        egui::Align2::LEFT_CENTER,
        if st.status.is_empty() {
            format!("共 {} 项", st.rows.len())
        } else {
            st.status.clone()
        },
        crate::regular(11.5),
        if st.status.is_empty() { pal.dim } else { pal.text },
    );

    if multi {
        let clear = Rect::from_min_size(
            Pos2::new(foot.right() - 236.0, foot.top() + 2.0),
            egui::vec2(96.0, 34.0),
        );
        let apply = Rect::from_min_size(
            Pos2::new(foot.right() - 130.0, foot.top() + 2.0),
            egui::vec2(130.0, 34.0),
        );
        if sh::button(ui, clear, "清空", false, pal) {
            st.picked.clear();
        }
        if sh::button(ui, apply, "保存并应用", true, pal) {
            acts.push(SheetAct::Apply(st.picked.clone()));
        }
    } else {
        let close = Rect::from_min_size(
            Pos2::new(foot.right() - 96.0, foot.top() + 2.0),
            egui::vec2(96.0, 34.0),
        );
        if sh::button(ui, close, "关闭", false, pal) {
            acts.push(SheetAct::Close);
        }

        ui.painter().text(
            Pos2::new(foot.right() - 112.0, foot.center().y),
            egui::Align2::RIGHT_CENTER,
            "点一下即生效",
            crate::regular(11.0),
            with_alpha(pal.dim, 0.9),
        );
    }

    acts
}
