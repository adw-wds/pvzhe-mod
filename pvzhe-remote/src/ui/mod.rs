pub mod board;
pub mod header;
pub mod log;
pub mod modal;
pub mod nav;
pub mod page;
pub mod ripple;
pub mod sheet;
pub mod spawn;
pub mod toast;
pub mod widgets;

use egui::{Align2, Color32, CornerRadius, FontId, Painter, Pos2, Rect, Stroke, StrokeKind};

pub const PAD: f32 = 18.0;
pub const GAP: f32 = 22.0;
pub const NAV_W: f32 = 62.0;
pub const NAV_ITEM_H: f32 = 42.0;
pub const HEADER_H: f32 = 74.0;
pub const ROW_H: f32 = 64.0;

pub struct Layout {
    pub nav: Rect,
    pub main: Rect,
    pub header: Rect,
    pub content: Rect,
}

pub fn layout(screen: Rect, nav_count: usize) -> Layout {
    let nav_h = (nav_count as f32 * NAV_ITEM_H + 20.0).min(screen.height() - PAD * 2.0);
    let nav = Rect::from_center_size(
        Pos2::new(screen.left() + PAD + NAV_W / 2.0, screen.center().y),
        egui::vec2(NAV_W, nav_h),
    );
    let main = Rect::from_min_max(
        Pos2::new(nav.right() + GAP, screen.top() + PAD),
        Pos2::new(screen.right() - PAD, screen.bottom() - PAD),
    );
    let header = Rect::from_min_size(
        Pos2::new(main.left() + 28.0, main.top()),
        egui::vec2(main.width() - 56.0, HEADER_H),
    );
    let content = Rect::from_min_max(
        Pos2::new(main.left() + 14.0, main.top() + HEADER_H),
        Pos2::new(main.right() - 14.0, main.bottom() - 14.0),
    );
    Layout {
        nav,
        main,
        header,
        content,
    }
}

pub fn fill(p: &Painter, r: Rect, radius: u8, c: Color32) {
    p.rect_filled(r, CornerRadius::same(radius), c);
}

pub fn shadow(p: &Painter, r: Rect, radius: u8, pal: &crate::theme::Palette) {
    use crate::theme::with_alpha;
    if pal.dark {

        p.rect_filled(
            r.expand(1.0),
            CornerRadius::same(radius.saturating_add(1)),
            with_alpha(Color32::WHITE, 0.012),
        );
        return;
    }
    for (dy, alpha) in [(3.0f32, 0.030f32), (8.0, 0.016), (14.0, 0.008)] {
        let rr = Rect::from_min_max(
            r.min + egui::vec2(0.0, dy * 0.25),
            r.max + egui::vec2(0.0, dy),
        );
        p.rect_filled(rr, CornerRadius::same(radius), with_alpha(Color32::BLACK, alpha));
    }
}

pub fn outline(p: &Painter, r: Rect, radius: u8, w: f32, c: Color32) {
    p.rect_stroke(r, CornerRadius::same(radius), Stroke::new(w, c), StrokeKind::Inside);
}

pub fn hairline(p: &Painter, x0: f32, x1: f32, y: f32, c: Color32) {
    p.line_segment([Pos2::new(x0, y), Pos2::new(x1, y)], Stroke::new(1.0, c));
}

pub fn label(p: &Painter, pos: Pos2, align: Align2, text: &str, font: FontId, c: Color32) {
    p.text(pos, align, text, font, c);
}

pub fn text_width(ui: &egui::Ui, text: &str, font: FontId) -> f32 {
    ui.painter()
        .layout_no_wrap(text.to_owned(), font, Color32::WHITE)
        .size()
        .x
}

pub fn scrollbar<T>(
    p: &Painter,
    view: Rect,
    out: &egui::scroll_area::ScrollAreaOutput<T>,
    pal: &crate::theme::Palette,
) {
    let view_h = out.inner_rect.height();
    let content_h = out.content_size.y;
    if content_h <= view_h + 1.0 {
        return;
    }
    let max_off = (content_h - view_h).max(1.0);
    let bar_h = (view_h * view_h / content_h).max(28.0).min(view_h);
    let t = (out.state.clamped_offset().y / max_off).clamp(0.0, 1.0);
    let bar = Rect::from_min_size(
        Pos2::new(view.right() + 3.0, view.top() + (view_h - bar_h) * t),
        egui::vec2(3.0, bar_h),
    );
    p.rect_filled(
        bar,
        CornerRadius::same(2),
        crate::theme::with_alpha(pal.text, 0.18),
    );
}
