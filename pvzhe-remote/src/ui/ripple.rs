use egui::{Painter, Stroke};

use crate::motion::ease_out_cubic;
use crate::state::Ripple;
use crate::theme::{with_alpha, Palette};

pub fn underlay(p: &Painter, r: &Ripple, target: &Palette) {
    let t = (r.t / r.dur).clamp(0.0, 1.0);
    let radius = r.max_r * ease_out_cubic(t);
    if radius < 1.0 {
        return;
    }
    p.circle_filled(r.center, radius, target.bg);

    for i in 0..8 {
        let f = i as f32 / 8.0;
        p.circle_stroke(
            r.center,
            radius * (1.0 + f * 0.05),
            Stroke::new(2.0, with_alpha(target.bg, 0.35 * (1.0 - f))),
        );
    }
}

pub fn overlay(p: &Painter, r: &Ripple, pal: &Palette) {
    let t = (r.t / r.dur).clamp(0.0, 1.0);
    let radius = r.max_r * ease_out_cubic(t);
    if radius < 1.0 {
        return;
    }
    let fade = (1.0 - t).powf(2.0);
    p.circle_stroke(
        r.center,
        radius,
        Stroke::new(1.2, with_alpha(pal.invert, 0.18 * fade)),
    );
}
