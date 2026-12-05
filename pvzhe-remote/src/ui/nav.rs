use egui::{Align2, CornerRadius, Pos2, Rect, Sense, Stroke, StrokeKind, Ui};

use crate::spec::Page;
use crate::state::NavState;
use crate::theme::{with_alpha, Palette};
use crate::ui::NAV_ITEM_H;

pub struct NavOut {
    pub page: Option<usize>,
    pub tooltip: Option<usize>,
}

pub fn show(
    ui: &mut Ui,
    rect: Rect,
    pages: &[Page],
    current: usize,
    st: &mut NavState,
    pal: &Palette,
    dt: f32,
) -> NavOut {
    let p = ui.painter().clone();
    let radius = (rect.width() / 2.0).round() as u8;
    crate::ui::shadow(&p, rect, radius, pal);
    p.rect_filled(rect, CornerRadius::same(radius), pal.surface);
    p.rect_stroke(
        rect,
        CornerRadius::same(radius),
        Stroke::new(1.0, with_alpha(pal.text, 0.06)),
        StrokeKind::Inside,
    );

    let view_h = (rect.height() - 20.0).max(1.0);
    let content_h = pages.len() as f32 * NAV_ITEM_H;
    let max_off = (content_h - view_h).max(0.0);

    if max_off > 0.0 && ui.rect_contains_pointer(rect) {
        let d = ui.ctx().input(|i| i.smooth_scroll_delta.y);
        if d != 0.0 {
            st.scroll -= d;
        }
    }

    {
        let item_top = current as f32 * NAV_ITEM_H;
        let pad = 8.0;
        if item_top - pad < st.scroll {
            st.scroll = item_top - pad;
        }
        if item_top + NAV_ITEM_H + pad > st.scroll + view_h {
            st.scroll = item_top + NAV_ITEM_H + pad - view_h;
        }
        st.last_page = current;
    }
    st.scroll = st.scroll.clamp(0.0, max_off);

    if !st.ready {
        st.indicator.jump(current as f32);
        st.morph.jump(0.0);
        st.ready = true;
    }
    st.indicator.to(current as f32);
    st.indicator.step(dt);
    st.morph.to(0.0);
    st.morph.step(dt);

    let top = rect.top() + 10.0 - st.scroll;
    let center_of = |index: f32| top + NAV_ITEM_H * (index + 0.5);
    let max_idx = (pages.len().saturating_sub(1)) as f32;
    let idx = st.indicator.x.clamp(0.0, max_idx);
    let sel_y = center_of(idx);

    let m = st.morph.x.clamp(0.0, 1.2);
    let stretch = (st.indicator.v.abs() * 2.2).clamp(0.0, 10.0);
    let pill_h = 34.0 + 22.0 * m + stretch;
    let pill_w = 46.0 - 10.0 * m;
    let pill = Rect::from_center_size(
        Pos2::new(rect.center().x, sel_y),
        egui::vec2(pill_w, pill_h),
    );

    let pc = p.with_clip_rect(rect.shrink(3.0));

    let mut out = NavOut {
        page: None,
        tooltip: None,
    };
    let mut closest: (f32, usize) = (f32::MAX, 0);

    for (i, page) in pages.iter().enumerate() {
        let cy = center_of(i as f32);
        let hit = Rect::from_center_size(Pos2::new(rect.center().x, cy), egui::vec2(52.0, NAV_ITEM_H - 2.0));
        if !rect.shrink(4.0).intersects(hit) {
            continue;
        }
        let resp = ui.allocate_rect(hit, Sense::click());

        if resp.hovered() && i != current {
            pc.rect_filled(hit, CornerRadius::same(12), pal.surface_hi);
        }

        let hov = ui.ctx().animate_bool_with_time(
            ui.scope_id().with(("navhov", i)),
            resp.hovered(),
            0.18,
        );
        let size = 23.0 * (1.0 + 0.14 * hov);
        let icon_rect =
            Rect::from_center_size(Pos2::new(rect.center().x, cy), egui::vec2(size, size));
        let color = if resp.hovered() { pal.text } else { pal.dim };
        crate::icons::draw(&pc, icon_rect, page.icon, color, 1.85);

        let d = (cy - sel_y).abs();
        if d < closest.0 {
            closest = (d, i);
        }

        if resp.clicked() {
            st.morph.jump(1.0);
            out.page = Some(i);
        }
        if resp.hovered() {
            out.tooltip = Some(i);
        }
    }

    let pill_radius =
        crate::motion::lerp(11.0, pill_h.min(pill_w) / 2.0, m.min(1.0)).round() as u8;
    pc.rect_filled(pill, CornerRadius::same(pill_radius), pal.invert);
    if closest.0 < 20.0 {
        let cy = center_of(closest.1 as f32);
        let icon_rect =
            Rect::from_center_size(Pos2::new(rect.center().x, cy), egui::vec2(22.0, 22.0));
        crate::icons::draw(&pc, icon_rect, pages[closest.1].icon, pal.on_invert, 1.85);
    }

    if let Some(i) = out.tooltip {
        let text = pages[i].title;
        let tw = crate::ui::text_width(ui, text, crate::regular(12.5));
        let cy = center_of(i as f32);
        let tip = Rect::from_min_size(
            Pos2::new(rect.right() + 10.0, cy - 14.0),
            egui::vec2(tw + 22.0, 28.0),
        );
        p.rect_filled(tip, CornerRadius::same(9), pal.invert);
        p.text(
            tip.center(),
            Align2::CENTER_CENTER,
            text,
            crate::regular(12.5),
            pal.on_invert,
        );
    }

    out
}
