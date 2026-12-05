#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod app;
mod icons;
mod local;
mod motion;
mod net;
mod spec;
mod state;
mod theme;
mod ui;

use std::sync::Arc;

fn main() -> eframe::Result<()> {
    let viewport = egui::ViewportBuilder::default()
        .with_inner_size([1000.0, 664.0])
        .with_min_inner_size([860.0, 560.0])
        .with_decorations(false)
        .with_transparent(false)
        .with_title("杂交版外置修改器");

    let options = eframe::NativeOptions {
        viewport,
        renderer: eframe::Renderer::Glow,
        centered: true,
        ..Default::default()
    };

    eframe::run_native(
        "pvzhe-remote-rs",
        options,
        Box::new(|cc| {
            install_fonts(&cc.egui_ctx);
            tune_style(&cc.egui_ctx);
            Ok(Box::new(app::RemoteApp::new()))
        }),
    )
}

fn install_fonts(ctx: &egui::Context) {
    let mut fonts = egui::FontDefinitions::default();

    let mut regular: Option<Vec<u8>> = None;
    for path in ["C:\\Windows\\Fonts\\Deng.ttf", "C:\\Windows\\Fonts\\simhei.ttf"] {
        if let Ok(bytes) = std::fs::read(path) {
            regular = Some(bytes);
            break;
        }
    }
    if let Some(bytes) = regular {
        fonts
            .font_data
            .insert("cjk".to_owned(), Arc::new(egui::FontData::from_owned(bytes)));
        for family in [egui::FontFamily::Proportional, egui::FontFamily::Monospace] {
            fonts
                .families
                .entry(family)
                .or_default()
                .push("cjk".to_owned());
        }
    }

    let mut bold: Option<Vec<u8>> = None;
    for path in ["C:\\Windows\\Fonts\\Dengb.ttf", "C:\\Windows\\Fonts\\simhei.ttf"] {
        if let Ok(bytes) = std::fs::read(path) {
            bold = Some(bytes);
            break;
        }
    }
    if let Some(bytes) = bold {
        fonts.font_data.insert(
            "cjk-bold".to_owned(),
            Arc::new(egui::FontData::from_owned(bytes)),
        );
        fonts.families.insert(
            egui::FontFamily::Name("bold".into()),
            vec!["cjk-bold".to_owned(), "cjk".to_owned()],
        );
    } else {
        let proportional = fonts
            .families
            .get(&egui::FontFamily::Proportional)
            .cloned()
            .unwrap_or_default();
        fonts
            .families
            .insert(egui::FontFamily::Name("bold".into()), proportional);
    }

    ctx.set_fonts(fonts);
}

fn tune_style(ctx: &egui::Context) {
    for theme in [egui::Theme::Dark, egui::Theme::Light] {
        let mut style = (*ctx.style_of(theme)).clone();
        style.spacing.item_spacing = egui::vec2(0.0, 0.0);
        style.spacing.window_margin = egui::Margin::ZERO;
        style.animation_time = 0.12;
        style.interaction.selectable_labels = false;
        ctx.set_style_of(theme, style);
    }
}

pub fn bold(size: f32) -> egui::FontId {
    egui::FontId::new(size, egui::FontFamily::Name("bold".into()))
}

pub fn regular(size: f32) -> egui::FontId {
    egui::FontId::proportional(size)
}
