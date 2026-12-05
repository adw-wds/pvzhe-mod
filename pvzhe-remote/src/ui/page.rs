use egui::{Align2, Pos2, Rect, Sense, Ui, UiBuilder};

use crate::motion::ease_out_cubic;
use crate::spec::{Ctl, Page};
use crate::state::{Ev, RowAnim, Settings};
use crate::theme::{with_alpha, Palette};
use crate::ui::widgets::{button, segmented, slider, toggle};
use crate::ui::{text_width, ROW_H};

const ROW_GAP: f32 = 8.0;
const SLIDE_IN: f32 = 26.0;

pub fn show(
    ui: &mut Ui,
    page: &Page,
    anims: &mut Vec<RowAnim>,
    settings: &Settings,
    pal: &Palette,
    dt: f32,
    appear: f32,
    status: Option<&str>,
) -> Vec<Ev> {
    if anims.len() != page.items.len() {
        anims.resize_with(page.items.len(), RowAnim::default);
    }

    let mut evs = Vec::new();
    let width = ui.available_width().max(360.0);
    let status_h = if status.is_some() { 74.0 } else { 0.0 };
    let total_h = status_h + page.items.len() as f32 * (ROW_H + ROW_GAP) + 14.0;
    let (_, area) = ui.allocate_space(egui::vec2(width, total_h));

    let mut y = area.top() + 4.0;

    if let Some(text) = status {
        let e = ease_out_cubic(appear);
        let r = Rect::from_min_size(
            Pos2::new(area.left(), y),
            egui::vec2(area.width(), status_h - 12.0),
        )
        .translate(egui::vec2(-(1.0 - e) * SLIDE_IN, 0.0));
        let mut sui = ui.new_child(UiBuilder::new().max_rect(r));
        sui.set_clip_rect(ui.clip_rect());
        sui.set_opacity(0.12 + 0.88 * e);

        let p = sui.painter().clone();
        p.rect_filled(
            r,
            egui::CornerRadius::same(14),
            with_alpha(pal.surface_hi, 0.9),
        );
        let mut line_y = r.center().y - 9.0;
        for line in text.lines().take(2) {
            p.text(
                Pos2::new(r.left() + 18.0, line_y),
                Align2::LEFT_CENTER,
                line,
                crate::regular(11.5),
                pal.dim,
            );
            line_y += 19.0;
        }
        y += status_h;
    }

    for (i, item) in page.items.iter().enumerate() {
        let row = Rect::from_min_size(
            Pos2::new(area.left(), y),
            egui::vec2(area.width(), ROW_H),
        );
        y += ROW_H + ROW_GAP;

        let delay = (i as f32 * 0.016).min(0.18);
        let local = ((appear - delay) / (1.0 - delay).max(0.001)).clamp(0.0, 1.0);
        let e = ease_out_cubic(local);
        let dx = -(1.0 - e) * SLIDE_IN;

        let clip = ui.clip_rect();
        let mut rui = ui.new_child(UiBuilder::new().max_rect(row.translate(egui::vec2(dx, 0.0))));
        rui.set_clip_rect(clip);
        rui.set_opacity(0.10 + 0.90 * e);

        let r = rui.max_rect();
        let hover = rui.allocate_rect(r, Sense::hover());
        let hov = rui.ctx().animate_bool_with_time(
            rui.scope_id().with(("row", i)),
            hover.hovered(),
            0.16,
        );

        let p = rui.painter().clone();
        if hov > 0.0 {
            p.rect_filled(
                r,
                egui::CornerRadius::same(14),
                with_alpha(pal.surface_hi, hov * 0.92),
            );
        }

        let dim_row = false;
        let title_color = if dim_row { pal.faint } else { pal.text };
        let indent = 20.0 + 3.0 * hov;
        p.text(
            Pos2::new(r.left() + indent, r.center().y - 10.0),
            Align2::LEFT_CENTER,
            item.zh,
            crate::bold(14.0),
            title_color,
        );
        p.text(
            Pos2::new(r.left() + indent, r.center().y + 12.0),
            Align2::LEFT_CENTER,
            item.desc,
            crate::regular(11.5),
            pal.dim,
        );

        let right = r.right() - 20.0;
        let cy = r.center().y;

        match &item.ctl {
            Ctl::Switch => {
                let on = settings.get_bool(item.name);
                let sw = Rect::from_center_size(Pos2::new(right - 22.0, cy), egui::vec2(44.0, 24.0));
                if let Some(v) = toggle::show(&mut rui, sw, on, pal, &mut anims[i], dt) {
                    evs.push(Ev::SetBool(item.name, v));
                }
            }
            Ctl::Slider { min, max, step, suffix } => {
                let value = settings.get_f32(item.name, *min);
                let text = format!("{}{}", fmt_value(value, *step), suffix);
                let tw = text_width(&rui, &text, crate::regular(12.0));
                let track_w = 160.0f32;
                let track_right = right - tw - 20.0;
                let track = Rect::from_min_size(
                    Pos2::new(track_right - track_w, cy - 13.0),
                    egui::vec2(track_w, 26.0),
                );
                p.text(
                    Pos2::new(right, cy),
                    Align2::RIGHT_CENTER,
                    &text,
                    crate::regular(12.0),
                    pal.dim,
                );
                if let Some(v) =
                    slider::show(&mut rui, track, value, *min, *max, *step, pal, &mut anims[i], dt)
                {
                    evs.push(Ev::SetNum(item.name, v));
                }
            }
            Ctl::Choice { opts } => {
                let current = settings.get_i32(item.name, opts.first().map(|o| o.1).unwrap_or(0));
                let sel = opts.iter().position(|o| o.1 == current).unwrap_or(0);
                let w = 64.0 * opts.len() as f32;
                let seg = Rect::from_center_size(Pos2::new(right - w / 2.0, cy), egui::vec2(w, 30.0));
                if let Some(clicked) =
                    segmented::show(&mut rui, seg, opts, sel, pal, &mut anims[i], dt)
                {
                    evs.push(Ev::SetNum(item.name, opts[clicked].1 as f32));
                }
            }
            Ctl::Action => {
                let b = Rect::from_center_size(Pos2::new(right - 44.0, cy), egui::vec2(88.0, 32.0));
                if button::show(&mut rui, b, "执行", pal, &mut anims[i], dt, false) {
                    evs.push(Ev::Cmd(item.name));
                }
            }
            Ctl::CmdPath(path) => {
                let b = Rect::from_center_size(Pos2::new(right - 44.0, cy), egui::vec2(88.0, 32.0));
                if button::show(&mut rui, b, "执行", pal, &mut anims[i], dt, false) {
                    evs.push(Ev::Path(path));
                }
            }
            Ctl::Local(action) => {
                let b = Rect::from_center_size(Pos2::new(right - 44.0, cy), egui::vec2(88.0, 32.0));
                if button::show(&mut rui, b, "执行", pal, &mut anims[i], dt, false) {
                    evs.push(Ev::Local(*action));
                }
            }
            Ctl::Prompt(prompt) => {
                let b = Rect::from_center_size(Pos2::new(right - 44.0, cy), egui::vec2(88.0, 32.0));
                if button::show(&mut rui, b, "设置", pal, &mut anims[i], dt, false) {
                    evs.push(Ev::Prompt(*prompt));
                }
            }
            Ctl::Sheet(kind) => {
                let b = Rect::from_center_size(Pos2::new(right - 32.0, cy), egui::vec2(64.0, 30.0));
                if button::show(&mut rui, b, "打开", pal, &mut anims[i], dt, false) {
                    evs.push(Ev::Sheet(*kind));
                }
            }
        }
    }

    evs
}

fn fmt_value(v: f32, step: f32) -> String {
    if step >= 1.0 {
        format!("{v:.0}")
    } else if step >= 0.1 {
        format!("{v:.1}")
    } else {
        format!("{v:.2}")
    }
}
