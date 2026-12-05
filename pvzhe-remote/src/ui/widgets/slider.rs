use egui::{CornerRadius, Rect, Sense, Stroke, Ui};

use crate::motion::lerp;
use crate::state::RowAnim;
use crate::theme::{with_alpha, Palette};

pub fn show(
    ui: &mut Ui,
    rect: Rect,
    value: f32,
    min: f32,
    max: f32,
    step: f32,
    pal: &Palette,
    a: &mut RowAnim,
    dt: f32,
) -> Option<f32> {
    let hit = rect.expand2(egui::vec2(8.0, 6.0));
    let resp = ui.allocate_rect(hit, Sense::click_and_drag());
    let grabbed = resp.is_pointer_button_down_on();

    a.squeeze.to(if grabbed { 1.0 } else { 0.0 });
    a.squeeze.step(dt);

    let span = (max - min).max(0.0001);
    let mut changed = None;

    if resp.dragged() || resp.clicked() {
        if let Some(pos) = ui.ctx().pointer_interact_pos() {
            let t = ((pos.x - rect.left()) / rect.width().max(1.0)).clamp(0.0, 1.0);
            let raw = min + span * t;
            let snapped = if step > 0.0 {
                min + (((raw - min) / step).round() * step)
            } else {
                raw
            };
            let snapped = snapped.clamp(min, max);
            if (snapped - value).abs() > 0.0001 {
                changed = Some(snapped);
                let v_norm = (snapped - value) / span / dt.max(0.004);
                a.drag_vel = lerp(a.drag_vel, v_norm, 0.4);
            }
        }
    }
    if !grabbed {
        a.drag_vel *= 0.82;
    }

    let p = ui.painter();
    let ratio = ((value - min) / span).clamp(0.0, 1.0);

    let track = Rect::from_center_size(rect.center(), egui::vec2(rect.width(), 4.0));
    p.rect_filled(track, CornerRadius::same(2), pal.line);
    let filled = Rect::from_min_size(
        track.min,
        egui::vec2(track.width() * ratio, track.height()),
    );
    p.rect_filled(filled, CornerRadius::same(2), pal.invert);

    let sq = a.squeeze.x.clamp(0.0, 1.0);
    let base = 18.0 + 8.0 * sq;
    let stretch = (a.drag_vel.abs() * 22.0).clamp(0.0, 10.0);
    let w = base + stretch;
    let h = base;
    let cx = lerp(rect.left() + h / 2.0, rect.right() - h / 2.0, ratio);
    let center = egui::pos2(cx, rect.center().y);
    let handle = Rect::from_center_size(center, egui::vec2(w, h));
    let radius = lerp(9.0, 4.0, sq).round() as u8;

    p.rect_filled(
        handle.translate(egui::vec2(0.0, 1.0)),
        CornerRadius::same(radius),
        with_alpha(egui::Color32::BLACK, 0.16),
    );
    p.rect_filled(handle, CornerRadius::same(radius), pal.text);

    if resp.hovered() || grabbed {
        p.rect_stroke(
            handle.expand(3.0),
            CornerRadius::same(radius.saturating_add(3)),
            Stroke::new(1.0, with_alpha(pal.text, 0.16)),
            egui::StrokeKind::Inside,
        );
    }

    changed
}

pub fn moving(a: &RowAnim) -> bool {
    (a.squeeze.x - a.squeeze.target).abs() > 0.0008 || a.squeeze.v.abs() > 0.01
}
