use egui::{Align2, CornerRadius, Pos2, Rect, Ui};

use crate::state::Toast;
use crate::theme::{with_alpha, Palette};

pub fn show(ui: &Ui, main: Rect, toast: &Toast, pal: &Palette) {
    let t = toast.t;
    let alpha = if t < 0.18 {
        t / 0.18
    } else if t > 2.2 {
        ((2.6 - t) / 0.4).clamp(0.0, 1.0)
    } else {
        1.0
    };
    if alpha <= 0.0 {
        return;
    }

    let tw = ui
        .painter()
        .layout_no_wrap(toast.text.clone(), crate::regular(12.5), pal.on_invert)
        .size()
        .x;
    let w = tw + 34.0;
    let h = 34.0;
    let pill = Rect::from_center_size(
        Pos2::new(main.center().x, main.bottom() - 34.0 + (1.0 - alpha) * 6.0),
        egui::vec2(w, h),
    );

    let p = ui.painter();
    p.rect_filled(
        pill,
        CornerRadius::same(17),
        with_alpha(pal.invert, 0.94 * alpha),
    );
    p.text(
        pill.center(),
        Align2::CENTER_CENTER,
        &toast.text,
        crate::regular(12.5),
        with_alpha(pal.on_invert, alpha),
    );
}
