#[derive(Clone, Copy, Debug)]
pub struct Spring {
    pub x: f32,
    pub v: f32,
    pub target: f32,
    pub stiffness: f32,
    pub damping: f32,
}

impl Spring {
    pub fn new(x: f32) -> Self {
        Self {
            x,
            v: 0.0,
            target: x,
            stiffness: 460.0,
            damping: 30.0,
        }
    }

    pub fn stiff(x: f32, stiffness: f32, damping: f32) -> Self {
        Self {
            x,
            v: 0.0,
            target: x,
            stiffness,
            damping,
        }
    }

    pub fn to(&mut self, target: f32) {
        self.target = target;
    }

    pub fn jump(&mut self, x: f32) {
        self.x = x;
        self.target = x;
        self.v = 0.0;
    }

    pub fn impulse(&mut self, dv: f32) {
        self.v += dv;
    }

    pub fn step(&mut self, dt: f32) -> bool {
        let dt = dt.clamp(0.0, 0.05);
        let mut left = dt;
        const H: f32 = 1.0 / 240.0;
        while left > 0.0 {
            let h = left.min(H);
            let accel = (self.target - self.x) * self.stiffness - self.v * self.damping;
            self.v += accel * h;
            self.x += self.v * h;
            left -= h;
        }
        if (self.target - self.x).abs() < 0.0008 && self.v.abs() < 0.01 {
            self.x = self.target;
            self.v = 0.0;
            false
        } else {
            true
        }
    }
}

#[derive(Clone, Copy)]
pub struct Tween {
    pub t: f32,
    pub dur: f32,
}

impl Tween {
    pub fn new(dur: f32) -> Self {
        Self { t: dur, dur }
    }
    pub fn start(&mut self) {
        self.t = 0.0;
    }
    pub fn step(&mut self, dt: f32) -> bool {
        self.t = (self.t + dt).min(self.dur);
        self.t < self.dur
    }
    pub fn p(&self) -> f32 {
        if self.dur <= 0.0 {
            1.0
        } else {
            (self.t / self.dur).clamp(0.0, 1.0)
        }
    }
}

pub fn ease_out_cubic(t: f32) -> f32 {
    let t = t.clamp(0.0, 1.0) - 1.0;
    t * t * t + 1.0
}

pub fn ease_out_expo(t: f32) -> f32 {
    let t = t.clamp(0.0, 1.0);
    if t >= 1.0 {
        1.0
    } else {
        1.0 - 2f32.powf(-9.0 * t)
    }
}

pub fn ease_in_out(t: f32) -> f32 {
    let t = t.clamp(0.0, 1.0);
    t * t * (3.0 - 2.0 * t)
}

pub fn lerp(a: f32, b: f32, t: f32) -> f32 {
    a + (b - a) * t
}

pub fn frame_dt(ctx: &egui::Context) -> f32 {
    ctx.input(|i| i.stable_dt).clamp(1.0 / 240.0, 1.0 / 30.0)
}
