pub mod entity;
pub mod misc;
pub mod net;
pub mod picker;

use egui::{Align2, Color32, CornerRadius, Pos2, Rect, Sense, Stroke, StrokeKind, Ui};

use crate::theme::{with_alpha, Palette};

pub const ROW_H: f32 = 48.0;
const ROW_GAP: f32 = 6.0;

pub struct Frame {
    pub card: Rect,
    pub body: Rect,
    pub close: bool,
}

pub fn begin(ui: &mut Ui, screen: Rect, open: f32, title: &str, sub: &str, pal: &Palette) -> Frame {
    let t = crate::motion::ease_out_cubic(open.clamp(0.0, 1.0));

    let mask = ui.allocate_rect(screen, Sense::click());
    let p = ui.painter().clone();
    p.rect_filled(
        screen,
        CornerRadius::ZERO,
        with_alpha(
            Color32::BLACK,
            (if pal.dark { 0.66 } else { 0.32 }) * t,
        ),
    );

    let size = egui::vec2(
        (screen.width() - 120.0).clamp(520.0, 780.0),
        (screen.height() - 110.0).clamp(380.0, 660.0),
    );
    let card = Rect::from_center_size(screen.center(), size * (0.975 + 0.025 * t))
        .translate(egui::vec2(0.0, (1.0 - t) * 16.0));

    p.rect_filled(
        card.translate(egui::vec2(0.0, 14.0)),
        CornerRadius::same(20),
        with_alpha(Color32::BLACK, 0.24),
    );
    p.rect_filled(card, CornerRadius::same(20), pal.surface);
    p.rect_stroke(
        card,
        CornerRadius::same(20),
        Stroke::new(1.0, with_alpha(pal.text, 0.08)),
        StrokeKind::Inside,
    );

    p.text(
        Pos2::new(card.left() + 26.0, card.top() + 30.0),
        Align2::LEFT_CENTER,
        title,
        crate::bold(17.0),
        pal.text,
    );
    if !sub.is_empty() {
        p.text(
            Pos2::new(card.left() + 26.0, card.top() + 54.0),
            Align2::LEFT_CENTER,
            sub,
            crate::regular(11.5),
            pal.dim,
        );
    }

    let close_r = Rect::from_center_size(
        Pos2::new(card.right() - 32.0, card.top() + 32.0),
        egui::vec2(32.0, 32.0),
    );
    let cr = ui.allocate_rect(close_r, Sense::click());
    if cr.hovered() {
        p.rect_filled(close_r, CornerRadius::same(9), pal.surface_hi);
    }
    let c = close_r.center();
    let s = 5.5;
    let col = if cr.hovered() { pal.text } else { pal.dim };
    p.line_segment(
        [Pos2::new(c.x - s, c.y - s), Pos2::new(c.x + s, c.y + s)],
        Stroke::new(1.6, col),
    );
    p.line_segment(
        [Pos2::new(c.x - s, c.y + s), Pos2::new(c.x + s, c.y - s)],
        Stroke::new(1.6, col),
    );

    let body = Rect::from_min_max(
        Pos2::new(card.left() + 26.0, card.top() + 72.0),
        Pos2::new(card.right() - 26.0, card.bottom() - 74.0),
    );

    Frame {
        card,
        body,
        close: cr.clicked()
            || (mask.clicked()
                && ui
                    .ctx()
                    .pointer_interact_pos()
                    .map(|q| !card.contains(q))
                    .unwrap_or(false)),
    }
}

pub fn search_box(ui: &mut Ui, rect: Rect, text: &mut String, hint: &str, pal: &Palette) {
    let p = ui.painter().clone();
    p.rect_filled(rect, CornerRadius::same(10), pal.surface_hi);
    p.rect_stroke(
        rect,
        CornerRadius::same(10),
        Stroke::new(1.0, with_alpha(pal.text, 0.10)),
        StrokeKind::Inside,
    );
    if text.is_empty() {
        p.text(
            Pos2::new(rect.left() + 12.0, rect.center().y),
            Align2::LEFT_CENTER,
            hint,
            crate::regular(11.5),
            pal.faint,
        );
    }
    let inner = Rect::from_center_size(rect.center(), egui::vec2(rect.width() - 22.0, 18.0));
    ui.put(
        inner,
        egui::TextEdit::singleline(text)
            .font(crate::regular(12.0))
            .text_color(pal.text)
            .frame(egui::Frame::NONE)
            .desired_width(inner.width()),
    );
}

pub fn input(ui: &mut Ui, rect: Rect, text: &mut String, hint: &str, pal: &Palette) {
    let p = ui.painter().clone();
    p.rect_filled(rect, CornerRadius::same(9), pal.surface_hi);
    p.rect_stroke(
        rect,
        CornerRadius::same(9),
        Stroke::new(1.0, with_alpha(pal.text, 0.10)),
        StrokeKind::Inside,
    );
    if text.is_empty() {
        p.text(
            Pos2::new(rect.left() + 10.0, rect.center().y),
            Align2::LEFT_CENTER,
            hint,
            crate::regular(11.5),
            pal.faint,
        );
    }
    let inner = Rect::from_center_size(rect.center(), egui::vec2(rect.width() - 18.0, 18.0));
    ui.put(
        inner,
        egui::TextEdit::singleline(text)
            .font(crate::regular(12.0))
            .text_color(pal.text)
            .frame(egui::Frame::NONE)
            .desired_width(inner.width()),
    );
}

pub fn button(ui: &mut Ui, rect: Rect, label: &str, primary: bool, pal: &Palette) -> bool {
    let p = ui.painter().clone();
    let resp = ui.allocate_rect(rect, Sense::click());
    let hov = ui.ctx().animate_bool_with_time(
        ui.scope_id().with(("sheetbtn", rect.left() as i32, rect.top() as i32)),
        resp.hovered(),
        0.12,
    );
    if primary {
        p.rect_filled(rect, CornerRadius::same(10), pal.invert);
    } else if hov > 0.0 {
        p.rect_filled(
            rect,
            CornerRadius::same(10),
            with_alpha(pal.surface_hi, hov),
        );
    }
    if !primary {
        p.rect_stroke(
            rect,
            CornerRadius::same(10),
            Stroke::new(1.0, with_alpha(pal.text, 0.16)),
            StrokeKind::Inside,
        );
    }
    let (fg, scale) = if primary {
        (pal.on_invert, 1.0 + 0.02 * hov)
    } else {
        (pal.text, 1.0)
    };
    p.text(
        rect.center(),
        Align2::CENTER_CENTER,
        label,
        crate::regular(12.5 * scale),
        fg,
    );
    resp.clicked()
}

pub fn rows(
    ui: &mut Ui,
    area: Rect,
    items: &[(String, String, bool, bool)],
    pal: &Palette,
) -> Option<usize> {
    let p = ui.painter().clone();
    let mut clicked = None;
    let mut y = area.top();
    for (i, (title, meta, sel, dim)) in items.iter().enumerate() {
        let r = Rect::from_min_size(
            Pos2::new(area.left(), y),
            egui::vec2(area.width(), ROW_H),
        );
        y += ROW_H + ROW_GAP;
        if r.top() > area.bottom() + ROW_H {
            break;
        }
        let resp = ui.allocate_rect(r, Sense::click());
        let hov = ui.ctx().animate_bool_with_time(
            ui.scope_id().with(("srow", i)),
            resp.hovered(),
            0.14,
        );
        if *sel {
            p.rect_filled(r, CornerRadius::same(12), with_alpha(pal.text, 0.10));
            p.rect_stroke(
                r,
                CornerRadius::same(12),
                Stroke::new(1.0, with_alpha(pal.text, 0.28)),
                StrokeKind::Inside,
            );
        } else if hov > 0.0 {
            p.rect_filled(
                r,
                CornerRadius::same(12),
                with_alpha(pal.surface_hi, hov),
            );
        }

        if *sel {
            p.rect_filled(
                Rect::from_min_size(
                    Pos2::new(r.left() + 6.0, r.top() + 12.0),
                    egui::vec2(3.0, r.height() - 24.0),
                ),
                CornerRadius::same(2),
                pal.text,
            );
        }

        let title_c = if *dim { pal.dim } else { pal.text };
        p.text(
            Pos2::new(r.left() + 18.0, r.center().y - if meta.is_empty() { 0.0 } else { 8.0 }),
            Align2::LEFT_CENTER,
            title,
            crate::bold(13.0),
            title_c,
        );
        if !meta.is_empty() {
            p.text(
                Pos2::new(r.left() + 18.0, r.center().y + 10.0),
                Align2::LEFT_CENTER,
                meta,
                crate::regular(10.5),
                pal.dim,
            );
        }
        if resp.clicked() && ui.rect_contains_pointer(r) {
            clicked = Some(i);
        }
    }
    clicked
}

pub fn list_height(n: usize) -> f32 {
    n as f32 * (ROW_H + ROW_GAP)
}
