use egui::{Color32, Painter, Pos2, Rect, Stroke};

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Icon {
    Home,
    Coin,
    Shield,
    Sprout,
    Skull,
    Eye,
    Spark,
    Flag,
    Sliders,
    Wand,
    Log,
    Sun,
    Moon,
    Monitor,
    Minus,
    Close,
    Check,
    Flower,
    Archive,
    Spawn,
    Link,
    Code,
    Cube,
    Grid,
    PlusCircle,
    User,
}

type P = (f32, f32);

fn quad(p0: P, c: P, p1: P, n: usize) -> Vec<P> {
    (0..=n)
        .map(|i| {
            let t = i as f32 / n as f32;
            let u = 1.0 - t;
            (
                u * u * p0.0 + 2.0 * u * t * c.0 + t * t * p1.0,
                u * u * p0.1 + 2.0 * u * t * c.1 + t * t * p1.1,
            )
        })
        .collect()
}

fn arc(cx: f32, cy: f32, r: f32, a0: f32, a1: f32, n: usize) -> Vec<P> {
    (0..=n)
        .map(|i| {
            let t = i as f32 / n as f32;
            let a = (a0 + (a1 - a0) * t).to_radians();
            (cx + r * a.cos(), cy + r * a.sin())
        })
        .collect()
}

pub fn draw(painter: &Painter, rect: Rect, icon: Icon, color: Color32, weight: f32) {
    let size = rect.width().min(rect.height());
    let s = size / 24.0;
    let origin = rect.center() - egui::vec2(12.0 * s, 12.0 * s);
    let m = |p: P| Pos2::new(origin.x + p.0 * s, origin.y + p.1 * s);
    let w = (weight * s).max(0.75);

    let poly = |pts: &[P], closed: bool| {
        if pts.len() < 2 {
            return;
        }
        let v: Vec<Pos2> = pts.iter().map(|&p| m(p)).collect();
        painter.add(egui::Shape::line(v, Stroke::new(w, color)));
        if closed {

            let v = vec![m(pts[pts.len() - 1]), m(pts[0])];
            painter.add(egui::Shape::line(v, Stroke::new(w, color)));
        }
    };
    let circle = |c: P, r: f32| {
        painter.circle_stroke(m(c), r * s, Stroke::new(w, color));
    };
    let dot = |c: P, r: f32| {
        painter.circle_filled(m(c), r * s, color);
    };

    match icon {
        Icon::Home => {
            poly(&[(3.0, 11.2), (12.0, 3.4), (21.0, 11.2)], false);
            poly(&[(5.6, 9.4), (5.6, 20.4), (18.4, 20.4), (18.4, 9.4)], false);
            poly(&[(9.8, 20.4), (9.8, 14.2), (14.2, 14.2), (14.2, 20.4)], false);
        }
        Icon::Coin => {
            circle((12.0, 12.0), 8.1);
            poly(&[(9.1, 8.6), (12.0, 12.0), (14.9, 8.6)], false);
            poly(&[(12.0, 12.0), (12.0, 16.4)], false);
            poly(&[(9.2, 13.2), (14.8, 13.2)], false);
            poly(&[(9.2, 15.4), (14.8, 15.4)], false);
        }
        Icon::Shield => {
            poly(
                &[
                    (12.0, 3.4),
                    (19.4, 6.1),
                    (19.4, 11.6),
                    (12.0, 20.6),
                    (4.6, 11.6),
                    (4.6, 6.1),
                ],
                true,
            );
            poly(&[(12.0, 8.2), (12.0, 15.0)], false);
            poly(&[(8.7, 11.6), (15.3, 11.6)], false);
        }
        Icon::Sprout => {
            poly(&[(12.0, 20.6), (12.0, 9.6)], false);
            let mut left = quad((12.0, 14.0), (6.4, 14.2), (4.8, 8.6), 10);
            left.extend(quad((4.8, 8.6), (9.4, 7.2), (12.0, 9.8), 10).into_iter().skip(1));
            poly(&left, false);
            let mut right = quad((12.0, 11.8), (17.6, 11.4), (19.2, 6.2), 10);
            right.extend(quad((19.2, 6.2), (14.6, 4.9), (12.0, 7.6), 10).into_iter().skip(1));
            poly(&right, false);
        }
        Icon::Skull => {
            let mut outline = arc(12.0, 11.0, 7.2, 180.0, 360.0, 18);
            outline.extend(vec![
                (17.4, 16.6),
                (15.2, 16.6),
                (15.2, 19.6),
                (8.8, 19.6),
                (8.8, 16.6),
                (6.6, 16.6),
            ]);
            poly(&outline, true);
            dot((9.4, 11.0), 1.5);
            dot((14.6, 11.0), 1.5);
            poly(&[(12.0, 13.2), (12.0, 15.4)], false);
            poly(&[(10.1, 16.6), (10.1, 19.6)], false);
            poly(&[(13.9, 16.6), (13.9, 19.6)], false);
        }
        Icon::Eye => {
            let mut o = quad((3.2, 12.0), (12.0, 5.4), (20.8, 12.0), 14);
            o.extend(quad((20.8, 12.0), (12.0, 18.6), (3.2, 12.0), 14).into_iter().skip(1));
            poly(&o, false);
            circle((12.0, 12.0), 3.0);
            dot((12.0, 12.0), 1.0);
        }
        Icon::Spark => {
            poly(
                &[
                    (12.0, 2.8),
                    (13.9, 10.1),
                    (21.2, 12.0),
                    (13.9, 13.9),
                    (12.0, 21.2),
                    (10.1, 13.9),
                    (2.8, 12.0),
                    (10.1, 10.1),
                ],
                true,
            );
        }
        Icon::Flag => {
            poly(&[(6.4, 3.4), (6.4, 20.6)], false);
            poly(&[(6.4, 4.2), (18.8, 7.2), (6.4, 10.6)], true);
        }
        Icon::Sliders => {
            for (y, kx) in [(7.0, 9.0), (12.0, 16.0), (17.0, 11.0)] {
                poly(&[(4.2, y), (19.8, y)], false);
                painter.circle_filled(m((kx, y)), 2.4 * s, color);
                painter.circle_filled(m((kx, y)), 1.1 * s, Color32::TRANSPARENT);
                circle((kx, y), 2.4);
            }
        }
        Icon::Wand => {
            poly(&[(4.6, 19.8), (14.4, 10.0)], false);
            poly(
                &[
                    (17.6, 3.4),
                    (18.9, 6.1),
                    (21.6, 7.4),
                    (18.9, 8.7),
                    (17.6, 11.4),
                    (16.3, 8.7),
                    (13.6, 7.4),
                    (16.3, 6.1),
                ],
                true,
            );
        }
        Icon::Log => {
            poly(&[(5.0, 7.2), (19.0, 7.2)], false);
            poly(&[(5.0, 12.0), (19.0, 12.0)], false);
            poly(&[(5.0, 16.8), (14.0, 16.8)], false);
        }
        Icon::Sun => {
            circle((12.0, 12.0), 4.2);
            for i in 0..8 {
                let a = (i as f32) * 45.0_f32.to_radians();
                let (c, s2) = (a.cos(), a.sin());
                poly(
                    &[
                        (12.0 + c * 6.6, 12.0 + s2 * 6.6),
                        (12.0 + c * 8.8, 12.0 + s2 * 8.8),
                    ],
                    false,
                );
            }
        }
        Icon::Moon => {
            let mut o = arc(12.0, 12.0, 7.4, 60.0, 300.0, 20);
            o.extend(quad((16.1, 18.4), (20.2, 12.0), (16.1, 5.6), 14).into_iter().skip(1));
            poly(&o, false);
        }
        Icon::Monitor => {
            poly(
                &[(3.6, 5.0), (20.4, 5.0), (20.4, 16.4), (3.6, 16.4)],
                true,
            );
            poly(&[(12.0, 16.4), (12.0, 20.2)], false);
            poly(&[(8.6, 20.2), (15.4, 20.2)], false);
        }
        Icon::Minus => poly(&[(5.6, 12.0), (18.4, 12.0)], false),
        Icon::Close => {
            poly(&[(6.2, 6.2), (17.8, 17.8)], false);
            poly(&[(17.8, 6.2), (6.2, 17.8)], false);
        }
        Icon::Check => poly(&[(5.2, 12.6), (10.0, 17.2), (18.8, 6.8)], false),
        Icon::Flower => {

            poly(
                &[(6.8, 12.6), (17.2, 12.6), (15.6, 20.2), (8.4, 20.2)],
                true,
            );
            poly(&[(12.0, 12.6), (12.0, 7.4)], false);
            let mut leaf = quad((12.0, 10.4), (8.4, 10.0), (7.2, 6.8), 8);
            leaf.extend(quad((7.2, 6.8), (10.6, 6.0), (12.0, 8.4), 8).into_iter().skip(1));
            poly(&leaf, false);
        }
        Icon::Archive => {
            poly(
                &[(3.8, 6.0), (20.2, 6.0), (20.2, 19.4), (3.8, 19.4)],
                true,
            );
            poly(&[(3.8, 10.2), (20.2, 10.2)], false);
            poly(&[(9.6, 13.6), (14.4, 13.6)], false);
        }
        Icon::Spawn => {
            poly(
                &[(4.0, 6.6), (20.0, 6.6), (20.0, 19.4), (4.0, 19.4)],
                true,
            );
            poly(&[(12.0, 10.2), (12.0, 16.0)], false);
            poly(&[(9.1, 13.1), (14.9, 13.1)], false);
        }
        Icon::Link => {
            circle((8.6, 12.0), 4.3);
            circle((15.4, 12.0), 4.3);
            poly(&[(9.8, 12.0), (14.2, 12.0)], false);
        }
        Icon::Code => {
            poly(&[(9.2, 6.8), (4.2, 12.0), (9.2, 17.2)], false);
            poly(&[(14.8, 6.8), (19.8, 12.0), (14.8, 17.2)], false);
        }
        Icon::Cube => {
            poly(
                &[
                    (12.0, 3.2),
                    (20.0, 7.6),
                    (20.0, 16.4),
                    (12.0, 20.8),
                    (4.0, 16.4),
                    (4.0, 7.6),
                ],
                true,
            );
            poly(&[(4.0, 7.6), (12.0, 12.0), (20.0, 7.6)], false);
            poly(&[(12.0, 12.0), (12.0, 20.8)], false);
        }
        Icon::Grid => {
            for (x, y) in [(4.2f32, 4.2f32), (13.4, 4.2), (4.2, 13.4), (13.4, 13.4)] {
                poly(
                    &[(x, y), (x + 6.4, y), (x + 6.4, y + 6.4), (x, y + 6.4)],
                    true,
                );
            }
        }
        Icon::PlusCircle => {
            circle((12.0, 12.0), 8.2);
            poly(&[(12.0, 8.0), (12.0, 16.0)], false);
            poly(&[(8.0, 12.0), (16.0, 12.0)], false);
        }
        Icon::User => {
            circle((12.0, 8.6), 3.7);
            poly(
                &[
                    (4.6, 20.2),
                    (5.6, 16.4),
                    (9.0, 14.8),
                    (15.0, 14.8),
                    (18.4, 16.4),
                    (19.4, 20.2),
                ],
                false,
            );
        }
    }
}
