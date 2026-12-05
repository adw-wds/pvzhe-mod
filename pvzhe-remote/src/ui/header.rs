use egui::{Align2, CornerRadius, Pos2, Rect, Sense, Stroke, Ui};

use crate::icons::{self, Icon};
use crate::spec::Page;
use crate::state::HeaderState;
use crate::theme::{lerp_color, with_alpha, Palette, ThemeMode};
use crate::ui;

pub struct HeaderOut {
    pub drag: bool,
    pub maximize: bool,
    pub theme: Option<(ThemeMode, Pos2)>,
    pub minimize: bool,
    pub close: bool,
}

const THEME_BTN_W: f32 = 30.0;

pub fn show(
    ui: &mut Ui,
    rect: Rect,
    page: &Page,
    summary: &str,
    mode: ThemeMode,
    online: bool,
    pal: &Palette,
    st: &mut HeaderState,
    time: f32,
    appear: f32,
    dt: f32,
) -> HeaderOut {
    let mut out = HeaderOut {
        drag: false,
        maximize: false,
        theme: None,
        minimize: false,
        close: false,
    };
    let p = ui.painter().clone();
    let cy = rect.center().y;

    let e = crate::motion::ease_out_cubic(appear);
    let ty = (1.0 - e) * 8.0;
    let ta = 0.12 + 0.88 * e;
    p.text(
        Pos2::new(rect.left(), rect.top() + 27.0 + ty),
        Align2::LEFT_CENTER,
        page.title,
        crate::bold(23.0),
        crate::theme::with_alpha(pal.text, ta),
    );
    p.text(
        Pos2::new(rect.left(), rect.top() + 52.0 + ty),
        Align2::LEFT_CENTER,
        summary,
        crate::regular(12.0),
        crate::theme::with_alpha(pal.dim, ta),
    );

    let btn = 36.0;
    let close = Rect::from_center_size(Pos2::new(rect.right() - btn / 2.0, cy), egui::vec2(btn, btn));
    let min = Rect::from_center_size(
        Pos2::new(close.left() - 4.0 - btn / 2.0, cy),
        egui::vec2(btn, btn),
    );
    let sep_x = min.left() - 14.0;

    let theme_w = THEME_BTN_W * 3.0 + 6.0;
    let theme = Rect::from_center_size(
        Pos2::new(sep_x - 14.0 - theme_w / 2.0, cy),
        egui::vec2(theme_w, 30.0),
    );

    let status_text = if online { "已连接" } else { "未连接" };
    let status_w = ui::text_width(ui, status_text, crate::regular(12.0));
    let status_right = theme.left() - 18.0;

    let dot = Pos2::new(status_right - status_w - 12.0, cy);
    if online {

        let pulse = 0.5 + 0.5 * (time * 2.6).sin();
        p.circle_filled(dot, 6.6 + pulse * 1.8, with_alpha(pal.text, 0.09 + 0.09 * pulse));
        p.circle_filled(dot, 3.5, pal.text);
    } else {
        p.circle_stroke(dot, 3.5, Stroke::new(1.4, pal.faint));
    }
    p.text(
        Pos2::new(status_right, cy),
        Align2::RIGHT_CENTER,
        status_text,
        crate::regular(12.0),
        if online { pal.text } else { pal.dim },
    );

    p.line_segment(
        [Pos2::new(sep_x, cy - 11.0), Pos2::new(sep_x, cy + 11.0)],
        Stroke::new(1.0, pal.line),
    );

    p.rect_filled(theme, CornerRadius::same(9), pal.surface_hi);
    let idx = match mode {
        ThemeMode::Auto => 0.0,
        ThemeMode::Light => 1.0,
        ThemeMode::Dark => 2.0,
    };
    st.seg.to(idx);
    st.seg.step(dt);
    let seg_x = theme.left() + st.seg.x.clamp(0.0, 2.0) * THEME_BTN_W + 3.0;
    let ind = Rect::from_min_size(Pos2::new(seg_x, theme.top() + 3.0), egui::vec2(THEME_BTN_W, 24.0));
    p.rect_filled(ind, CornerRadius::same(7), pal.invert);

    for (i, mode_i) in [ThemeMode::Auto, ThemeMode::Light, ThemeMode::Dark]
        .into_iter()
        .enumerate()
    {
        let hit = Rect::from_min_size(
            Pos2::new(theme.left() + 3.0 + THEME_BTN_W * i as f32, theme.top() + 3.0),
            egui::vec2(THEME_BTN_W, 24.0),
        );
        let resp = ui.allocate_rect(hit, Sense::click());
        let k = (1.0 - (i as f32 - st.seg.x).abs()).clamp(0.0, 1.0);
        let color = lerp_color(pal.dim, pal.on_invert, k);
        let icon_rect = Rect::from_center_size(hit.center(), egui::vec2(16.0, 16.0));
        icons::draw(&p, icon_rect, mode_i.icon(), color, 1.9);
        if resp.clicked() {
            let at = ui
                .ctx()
                .pointer_interact_pos()
                .unwrap_or(hit.center());
            out.theme = Some((mode_i, at));
        }
    }

    for (r, icon, is_close) in [(min, Icon::Minus, false), (close, Icon::Close, true)] {
        let resp = ui.allocate_rect(r, Sense::click());
        if resp.hovered() {
            let bg = if is_close {
                with_alpha(pal.text, 0.10)
            } else {
                pal.surface_hi
            };
            p.rect_filled(r, CornerRadius::same(9), bg);
        }
        let color = if resp.hovered() { pal.text } else { pal.dim };
        icons::draw(&p, Rect::from_center_size(r.center(), egui::vec2(14.0, 14.0)), icon, color, 2.0);
        if resp.clicked() {
            if is_close {
                out.close = true;
            } else {
                out.minimize = true;
            }
        }
    }

    let drag_rect = Rect::from_min_max(
        rect.min,
        Pos2::new(theme.left() - 24.0, rect.bottom()),
    );
    let drag = ui.allocate_rect(drag_rect, Sense::click_and_drag());
    if drag.drag_started() {
        out.drag = true;
    }
    if drag.double_clicked() {
        out.maximize = true;
    }

    ui::hairline(
        &p,
        rect.left(),
        rect.right(),
        rect.bottom() - 1.0,
        with_alpha(pal.line, 0.9),
    );

    out
}
