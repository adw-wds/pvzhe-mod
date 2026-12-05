use egui::{Align2, CornerRadius, Rect, Sense, Stroke, StrokeKind, Ui};

use crate::state::RowAnim;
use crate::theme::{with_alpha, Palette};

pub fn show(
    ui: &mut Ui,
    rect: Rect,
    label: &str,
    pal: &Palette,
    a: &mut RowAnim,
    dt: f32,
    solid: bool,
) -> bool {
    let resp = ui.allocate_rect(rect, Sense::click());
    let down = resp.is_pointer_button_down_on();

    a.scale.to(if down { 0.94 } else { 1.0 });
    if resp.clicked() {

        a.scale.impulse(2.4);
    }
    a.scale.step(dt);

    let s = a.scale.x.clamp(0.6, 1.3);
    let r = Rect::from_center_size(rect.center(), rect.size() * s);

    let p = ui.painter();
    if solid {
        p.rect_filled(r, CornerRadius::same(10), pal.invert);
        p.text(
            r.center(),
            Align2::CENTER_CENTER,
            label,
            crate::regular(13.0),
            pal.on_invert,
        );
    } else {
        if resp.hovered() {
            p.rect_filled(r, CornerRadius::same(10), pal.surface_hi);
        }
        p.rect_stroke(
            r,
            CornerRadius::same(10),
            Stroke::new(1.0, with_alpha(pal.text, 0.18)),
            StrokeKind::Inside,
        );
        p.text(
            r.center(),
            Align2::CENTER_CENTER,
            label,
            crate::regular(13.0),
            pal.text,
        );
    }

    resp.clicked()
}
