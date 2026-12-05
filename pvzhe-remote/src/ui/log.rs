use egui::{Align2, Pos2, Rect, Ui};

use crate::motion::ease_out_cubic;
use crate::theme::{with_alpha, Palette};

pub fn show(ui: &mut Ui, logs: &[(String, bool)], appear: f32, pal: &Palette) {
    let width = ui.available_width().max(360.0);
    let line_h = 26.0;
    let (_, area) = ui.allocate_space(egui::vec2(width, logs.len() as f32 * line_h + 24.0));

    if logs.is_empty() {
        ui.painter().text(
            area.center(),
            Align2::CENTER_CENTER,
            "还没有记录 —— 操作一下任意功能就会出现",
            crate::regular(12.0),
            pal.faint,
        );
        return;
    }

    let p = ui.painter();
    let mut y = area.top() + 10.0;

    for (i, (line, is_err)) in logs.iter().rev().enumerate() {
        let start = i as f32 * 0.004;
        let e = ease_out_cubic(((appear - start).max(0.0) / 0.55).clamp(0.0, 1.0));
        let row = Rect::from_min_size(Pos2::new(area.left(), y), egui::vec2(area.width(), line_h));
        if row.bottom() > area.bottom() {
            break;
        }
        let dx = -(1.0 - e) * 22.0;
        let alpha = 0.25 + 0.75 * e;

        if *is_err {

            p.rect_filled(
                Rect::from_min_size(
                    Pos2::new(row.left() + 12.0, row.center().y - 7.0),
                    egui::vec2(2.0, 14.0),
                ),
                egui::CornerRadius::same(1),
                with_alpha(pal.text, alpha),
            );
        }

        p.text(
            Pos2::new(row.left() + 22.0 + dx, row.center().y),
            Align2::LEFT_CENTER,
            line,
            crate::regular(11.5),
            with_alpha(if *is_err { pal.text } else { pal.dim }, alpha),
        );
        y += line_h;
    }
}
