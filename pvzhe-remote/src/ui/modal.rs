use egui::{Align2, Color32, CornerRadius, Key, Pos2, Rect, Sense, Stroke, StrokeKind, Ui};

use crate::state::Modal;
use crate::theme::{with_alpha, Palette};

pub struct ModalOut {
    pub confirm: bool,
    pub cancel: bool,
}

pub fn show(ui: &mut Ui, screen: Rect, modal: &mut Modal, pal: &Palette) -> ModalOut {
    let mut out = ModalOut {
        confirm: false,
        cancel: false,
    };

    ui.allocate_rect(screen, Sense::click());
    let p = ui.painter().clone();
    p.rect_filled(
        screen,
        CornerRadius::ZERO,
        with_alpha(
            Color32::BLACK,
            (if pal.dark { 0.62 } else { 0.34 }) * crate::motion::ease_out_cubic(modal.open),
        ),
    );

    let amp = (modal.shake / 0.35).clamp(0.0, 1.0);
    let ox = if modal.shake > 0.0 {
        (modal.shake * 52.0).sin() * 7.0 * amp
    } else {
        0.0
    };

    let appear = crate::motion::ease_out_cubic(modal.open);
    let card = Rect::from_center_size(
        screen.center(),
        egui::vec2(392.0, 214.0) * (0.97 + 0.03 * appear),
    )
    .translate(egui::vec2(ox, (1.0 - appear) * 12.0));

    p.rect_filled(
        card.translate(egui::vec2(0.0, 10.0)),
        CornerRadius::same(18),
        with_alpha(Color32::BLACK, 0.28),
    );
    p.rect_filled(card, CornerRadius::same(18), pal.surface);
    p.rect_stroke(
        card,
        CornerRadius::same(18),
        Stroke::new(1.0, with_alpha(pal.text, 0.08)),
        StrokeKind::Inside,
    );

    p.text(
        Pos2::new(card.left() + 24.0, card.top() + 28.0),
        Align2::LEFT_CENTER,
        modal.prompt.title(),
        crate::bold(16.0),
        pal.text,
    );
    p.text(
        Pos2::new(card.left() + 24.0, card.top() + 52.0),
        Align2::LEFT_CENTER,
        modal.prompt.hint(),
        crate::regular(12.0),
        pal.dim,
    );

    let input = Rect::from_min_size(
        Pos2::new(card.left() + 24.0, card.top() + 70.0),
        egui::vec2(card.width() - 48.0, 42.0),
    );
    p.rect_filled(input, CornerRadius::same(10), pal.surface_hi);
    p.rect_stroke(
        input,
        CornerRadius::same(10),
        Stroke::new(1.0, with_alpha(pal.text, 0.12)),
        StrokeKind::Inside,
    );

    let text_rect = Rect::from_center_size(
        input.center(),
        egui::vec2(input.width() - 24.0, 20.0),
    );
    let edit = egui::TextEdit::singleline(&mut modal.text)
        .font(crate::regular(15.0))
        .text_color(pal.text)
        .frame(egui::Frame::NONE)
        .desired_width(text_rect.width());
    let edit_resp = ui.put(text_rect, edit);
    if !modal.focus {
        edit_resp.request_focus();
        modal.focus = true;
    }

    let btn_w = 88.0;
    let btn_h = 34.0;
    let ok = Rect::from_min_size(
        Pos2::new(card.right() - 24.0 - btn_w, card.bottom() - 24.0 - btn_h),
        egui::vec2(btn_w, btn_h),
    );
    let cancel = ok.translate(egui::vec2(-btn_w - 10.0, 0.0));

    let cancel_resp = ui.allocate_rect(cancel, Sense::click());
    p.rect_stroke(
        cancel,
        CornerRadius::same(10),
        Stroke::new(1.0, with_alpha(pal.text, 0.18)),
        StrokeKind::Inside,
    );
    if cancel_resp.hovered() {
        p.rect_filled(cancel, CornerRadius::same(10), pal.surface_hi);
    }
    p.text(
        cancel.center(),
        Align2::CENTER_CENTER,
        "取消",
        crate::regular(13.0),
        pal.text,
    );

    let ok_resp = ui.allocate_rect(ok, Sense::click());
    p.rect_filled(ok, CornerRadius::same(10), pal.invert);
    p.text(
        ok.center(),
        Align2::CENTER_CENTER,
        "确定",
        crate::regular(13.0),
        pal.on_invert,
    );

    if ok_resp.clicked() {
        out.confirm = true;
    }
    if cancel_resp.clicked() {
        out.cancel = true;
    }
    let keys = ui.input(|i| (i.key_pressed(Key::Enter), i.key_pressed(Key::Escape)));
    if keys.0 && !out.cancel {
        out.confirm = true;
    }
    if keys.1 {
        out.cancel = true;
    }

    out
}
