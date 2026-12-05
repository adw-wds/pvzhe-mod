use egui::{Align2, CornerRadius, Pos2, Rect, Sense, Ui};

use crate::state::RowAnim;
use crate::theme::{lerp_color, Palette};

pub fn show(
    ui: &mut Ui,
    rect: Rect,
    opts: &[(&str, i32)],
    selected: usize,
    pal: &Palette,
    a: &mut RowAnim,
    dt: f32,
) -> Option<usize> {
    if opts.is_empty() {
        return None;
    }
    let n = opts.len();
    let seg_w = rect.width() / n as f32;

    a.seg.to(selected as f32);
    a.seg.step(dt);

    let p = ui.painter().clone();
    p.rect_filled(rect, CornerRadius::same(10), pal.surface_hi);

    let idx = a.seg.x.clamp(0.0, (n - 1) as f32);
    let ind = Rect::from_min_size(
        Pos2::new(rect.left() + seg_w * idx + 2.0, rect.top() + 2.0),
        egui::vec2(seg_w - 4.0, rect.height() - 4.0),
    );
    p.rect_filled(ind, CornerRadius::same(8), pal.invert);

    for (i, (label, _)) in opts.iter().enumerate() {
        let cx = rect.left() + seg_w * (i as f32 + 0.5);
        let k = (1.0 - (i as f32 - a.seg.x).abs()).clamp(0.0, 1.0);
        p.text(
            Pos2::new(cx, rect.center().y - 0.5),
            Align2::CENTER_CENTER,
            *label,
            crate::regular(12.5),
            lerp_color(pal.dim, pal.on_invert, k),
        );
    }

    let mut clicked = None;
    for (i, _) in opts.iter().enumerate() {
        let r = Rect::from_min_size(
            Pos2::new(rect.left() + seg_w * i as f32, rect.top()),
            egui::vec2(seg_w, rect.height()),
        );
        if ui.allocate_rect(r, Sense::click()).clicked() {
            clicked = Some(i);
        }
    }
    clicked
}
