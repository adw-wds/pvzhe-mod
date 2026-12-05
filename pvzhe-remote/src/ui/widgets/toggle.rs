use egui::{Color32, CornerRadius, Rect, Sense, Stroke, StrokeKind, Ui};

use crate::state::RowAnim;
use crate::theme::{lerp_color, with_alpha, Palette};

pub fn show(
    ui: &mut Ui,
    rect: Rect,
    on: bool,
    pal: &Palette,
    a: &mut RowAnim,
    dt: f32,
) -> Option<bool> {
    let resp = ui.allocate_rect(rect, Sense::click());
    let pressed = resp.is_pointer_button_down_on();

    a.toggle.to(if on { 1.0 } else { 0.0 });
    a.morph.to(if pressed { 1.0 } else { 0.0 });

    if resp.clicked() {
        a.morph.jump(1.0);
    }
    a.toggle.step(dt);
    a.morph.step(dt);

    let p = ui.painter();
    let t = a.toggle.x.clamp(0.0, 1.0);

    let off_track = lerp_color(pal.line, pal.text, 0.07);
    let track = lerp_color(off_track, pal.invert, t);
    p.rect_filled(rect, CornerRadius::same(12), track);
    if resp.hovered() {
        p.rect_stroke(
            rect,
            CornerRadius::same(12),
            Stroke::new(1.0, with_alpha(pal.text, 0.10)),
            StrokeKind::Inside,
        );
    }

    let h = 20.0f32;
    let stretch = (a.toggle.v.abs() * 0.55).clamp(0.0, 7.0);
    let w = (18.0 + 8.0 * a.morph.x + stretch).min(rect.width() - 4.0);
    let travel = rect.width() - 4.0 - w;
    let x = rect.left() + 2.0 + travel * a.toggle.x.clamp(-0.04, 1.04);
    let knob = Rect::from_min_size(egui::pos2(x, rect.center().y - h / 2.0), egui::vec2(w, h));

    let off_color = if pal.dark { pal.text } else { Color32::WHITE };
    let knob_color = lerp_color(off_color, pal.on_invert, t);
    let shadow_alpha = if pal.dark { 0.55 } else { 0.14 };

    p.rect_filled(
        knob.translate(egui::vec2(0.0, 1.0)),
        CornerRadius::same(10),
        with_alpha(Color32::BLACK, shadow_alpha),
    );
    p.rect_filled(knob, CornerRadius::same(10), knob_color);

    if resp.clicked() {
        Some(!on)
    } else {
        None
    }
}

pub fn moving(a: &RowAnim) -> bool {
    let f = |s: &crate::motion::Spring| (s.x - s.target).abs() > 0.0008 || s.v.abs() > 0.01;
    f(&a.toggle) || f(&a.morph)
}
