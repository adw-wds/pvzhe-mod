use egui::Color32;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum ThemeMode {
    Auto,
    Light,
    Dark,
}

impl ThemeMode {
    pub fn icon(self) -> crate::icons::Icon {
        match self {
            ThemeMode::Auto => crate::icons::Icon::Monitor,
            ThemeMode::Light => crate::icons::Icon::Sun,
            ThemeMode::Dark => crate::icons::Icon::Moon,
        }
    }
}

#[derive(Clone, Copy, Debug)]
pub struct Palette {
    pub bg: Color32,
    pub surface: Color32,
    pub surface_hi: Color32,
    pub line: Color32,
    pub text: Color32,
    pub dim: Color32,
    pub faint: Color32,
    pub invert: Color32,
    pub on_invert: Color32,
    pub dark: bool,
}

const fn rgb(hex: u32) -> Color32 {
    Color32::from_rgb(
        ((hex >> 16) & 0xFF) as u8,
        ((hex >> 8) & 0xFF) as u8,
        (hex & 0xFF) as u8,
    )
}

impl Palette {
    pub const LIGHT: Palette = Palette {
        bg: rgb(0xDDDDDD),
        surface: rgb(0xFFFFFF),
        surface_hi: rgb(0xF3F3F3),
        line: rgb(0xE6E6E6),
        text: rgb(0x0D0D0D),
        dim: rgb(0x787878),
        faint: rgb(0xADADAD),
        invert: rgb(0x0D0D0D),
        on_invert: rgb(0xFFFFFF),
        dark: false,
    };

    pub const DARK: Palette = Palette {
        bg: rgb(0x050505),
        surface: rgb(0x141414),
        surface_hi: rgb(0x1F1F1F),
        line: rgb(0x272727),
        text: rgb(0xF5F5F5),
        dim: rgb(0x8A8A8A),
        faint: rgb(0x5A5A5A),
        invert: rgb(0xF5F5F5),
        on_invert: rgb(0x0A0A0A),
        dark: true,
    };

    pub fn mix(&self, other: &Palette, t: f32) -> Palette {
        let t = t.clamp(0.0, 1.0);
        Palette {
            bg: lerp_color(self.bg, other.bg, t),
            surface: lerp_color(self.surface, other.surface, t),
            surface_hi: lerp_color(self.surface_hi, other.surface_hi, t),
            line: lerp_color(self.line, other.line, t),
            text: lerp_color(self.text, other.text, t),
            dim: lerp_color(self.dim, other.dim, t),
            faint: lerp_color(self.faint, other.faint, t),
            invert: lerp_color(self.invert, other.invert, t),
            on_invert: lerp_color(self.on_invert, other.on_invert, t),
            dark: if t < 0.5 { self.dark } else { other.dark },
        }
    }

    pub fn tint(&self, base: Color32, t: f32) -> Color32 {
        lerp_color(base, self.text, t)
    }
}

pub fn lerp_color(a: Color32, b: Color32, t: f32) -> Color32 {
    let t = t.clamp(0.0, 1.0);
    let f = |x: u8, y: u8| (x as f32 + (y as f32 - x as f32) * t).round().clamp(0.0, 255.0) as u8;
    Color32::from_rgba_unmultiplied(f(a.r(), b.r()), f(a.g(), b.g()), f(a.b(), b.b()), f(a.a(), b.a()))
}

pub fn with_alpha(c: Color32, a: f32) -> Color32 {
    Color32::from_rgba_unmultiplied(c.r(), c.g(), c.b(), (a.clamp(0.0, 1.0) * 255.0) as u8)
}

pub fn system_is_dark() -> bool {
    #[cfg(windows)]
    {
        use std::os::windows::process::CommandExt;
        let out = std::process::Command::new("reg")
            .args([
                "query",
                r"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "/v",
                "AppsUseLightTheme",
            ])
            .creation_flags(0x0800_0000)
            .output();
        if let Ok(o) = out {
            let s = String::from_utf8_lossy(&o.stdout);
            if let Some(rest) = s.split("0x").nth(1) {
                let v = rest.trim_start().chars().next().unwrap_or('1');
                return v == '0';
            }
        }
        false
    }
    #[cfg(not(windows))]
    {
        false
    }
}
