use egui::{Align2, CornerRadius, Pos2, Rect, Sense, Ui};

use crate::state::{CmdSheet, ModSheet, SaveSheet, SheetAct};
use crate::theme::{with_alpha, Palette};
use crate::ui::sheet as sh;

pub fn cmd(ui: &mut Ui, screen: Rect, st: &mut CmdSheet, pal: &Palette) -> Vec<SheetAct> {
    let mut acts = Vec::new();
    let f = sh::begin(
        ui,
        screen,
        st.open,
        "批量指令",
        "一行一条：/cmd?name=… 或 /set?name=…&val=…；# 开头为注释",
        pal,
    );
    if f.close {
        acts.push(SheetAct::Close);
        return acts;
    }

    let p = ui.painter().clone();
    p.rect_filled(f.body, CornerRadius::same(12), pal.surface_hi);
    let edit_rect = f.body.shrink(10.0);
    ui.put(
        edit_rect,
        egui::TextEdit::multiline(&mut st.text)
            .font(crate::regular(12.5))
            .text_color(pal.text)
            .frame(egui::Frame::NONE)
            .desired_width(edit_rect.width())
            .desired_rows(12),
    );

    let foot = Rect::from_min_max(
        Pos2::new(f.card.left() + 26.0, f.card.bottom() - 62.0),
        Pos2::new(f.card.right() - 26.0, f.card.bottom() - 26.0),
    );
    let n = st.lines().len();
    ui.painter().text(
        Pos2::new(foot.left(), foot.center().y),
        Align2::LEFT_CENTER,
        if st.status.is_empty() {
            format!("{n} 条可执行指令")
        } else {
            st.status.clone()
        },
        crate::regular(11.5),
        if st.status.is_empty() { pal.dim } else { pal.text },
    );

    let run = Rect::from_min_size(
        Pos2::new(foot.right() - 208.0, foot.top() + 2.0),
        egui::vec2(108.0, 34.0),
    );
    let close = Rect::from_min_size(
        Pos2::new(foot.right() - 92.0, foot.top() + 2.0),
        egui::vec2(92.0, 34.0),
    );
    if sh::button(ui, run, "执行全部", true, pal) {
        let list = st.lines();
        if list.is_empty() {
            st.status = "没有可执行的行".to_string();
        } else {
            st.status = format!("已发送 {} 条", list.len());
            acts.push(SheetAct::RunCmds(list));
        }
    }
    if sh::button(ui, close, "关闭", false, pal) {
        acts.push(SheetAct::Close);
    }
    acts
}

pub fn mods(ui: &mut Ui, screen: Rect, st: &mut ModSheet, pal: &Palette) -> Vec<SheetAct> {
    let mut acts = Vec::new();
    let f = sh::begin(
        ui,
        screen,
        st.open,
        "导入 MOD 包",
        "把 zip 直接解到游戏 MOD 目录（同名文件会被覆盖）",
        pal,
    );
    if f.close {
        acts.push(SheetAct::Close);
        return acts;
    }
    let p = ui.painter().clone();

    p.text(
        Pos2::new(f.body.left(), f.body.top() + 8.0),
        Align2::LEFT_CENTER,
        "MOD 包路径（.zip）",
        crate::regular(11.5),
        pal.dim,
    );
    let zip = Rect::from_min_size(
        Pos2::new(f.body.left(), f.body.top() + 22.0),
        egui::vec2(f.body.width(), 34.0),
    );
    sh::input(ui, zip, &mut st.zip, "把 zip 拖进来或直接粘贴完整路径", pal);

    p.text(
        Pos2::new(f.body.left(), zip.bottom() + 24.0),
        Align2::LEFT_CENTER,
        "目标目录",
        crate::regular(11.5),
        pal.dim,
    );
    let dest = Rect::from_min_size(
        Pos2::new(f.body.left(), zip.bottom() + 38.0),
        egui::vec2(f.body.width(), 34.0),
    );
    sh::input(ui, dest, &mut st.dest, "解压到哪个目录", pal);

    p.text(
        Pos2::new(f.body.left(), dest.bottom() + 22.0),
        Align2::LEFT_CENTER,
        "提示：游戏 MOD 目录一般在 游戏根目录\\mod；导入后需要重启游戏才会加载。",
        crate::regular(11.0),
        pal.faint,
    );

    let foot = Rect::from_min_max(
        Pos2::new(f.card.left() + 26.0, f.card.bottom() - 62.0),
        Pos2::new(f.card.right() - 26.0, f.card.bottom() - 26.0),
    );
    ui.painter().text(
        Pos2::new(foot.left(), foot.center().y),
        Align2::LEFT_CENTER,
        st.status.as_str(),
        crate::regular(11.5),
        if st.status.is_empty() { pal.dim } else { pal.text },
    );
    let open = Rect::from_min_size(
        Pos2::new(foot.right() - 316.0, foot.top() + 2.0),
        egui::vec2(104.0, 34.0),
    );
    let go = Rect::from_min_size(
        Pos2::new(foot.right() - 200.0, foot.top() + 2.0),
        egui::vec2(104.0, 34.0),
    );
    let close = Rect::from_min_size(
        Pos2::new(foot.right() - 92.0, foot.top() + 2.0),
        egui::vec2(92.0, 34.0),
    );
    if sh::button(ui, open, "打开目录", false, pal) {
        if !st.dest.trim().is_empty() {
            crate::local::open_path(std::path::Path::new(st.dest.trim()));
        }
    }
    if sh::button(ui, go, "导入", true, pal) {
        if st.zip.trim().is_empty() {
            st.status = "先填 zip 路径".to_string();
        } else if st.dest.trim().is_empty() {
            st.status = "先填目标目录".to_string();
        } else {
            match crate::local::mods::import_zip(st.zip.trim(), st.dest.trim()) {
                Ok(n) => st.status = format!("已导入 {n} 个文件"),
                Err(e) => st.status = format!("导入失败：{e}"),
            }
        }
    }
    if sh::button(ui, close, "关闭", false, pal) {
        acts.push(SheetAct::Close);
    }
    let _ = with_alpha(pal.text, 0.1);
    acts
}

pub fn save(ui: &mut Ui, screen: Rect, st: &mut SaveSheet, pal: &Palette) -> Vec<SheetAct> {
    let mut acts = Vec::new();
    let f = sh::begin(
        ui,
        screen,
        st.open,
        "存档备份管理",
        "每个备份都能单独恢复或删除；恢复前会自动再备一次当前存档",
        pal,
    );
    if f.close {
        acts.push(SheetAct::Close);
        return acts;
    }
    let p = ui.painter().clone();

    let list_rect = f.body;
    if st.rows.is_empty() {
        p.text(
            list_rect.center(),
            Align2::CENTER_CENTER,
            "还没有备份 —— 点右下「立即备份」",
            crate::regular(11.5),
            pal.faint,
        );
    } else {
        let mut child = ui.new_child(egui::UiBuilder::new().max_rect(list_rect));
        child.set_clip_rect(list_rect);
        let out = egui::ScrollArea::vertical()
            .id_salt("save_backups")
            .auto_shrink([false, false])
            .scroll_bar_visibility(egui::scroll_area::ScrollBarVisibility::AlwaysHidden)
            .show(&mut child, |ui| {
                let h = st.rows.len() as f32 * 52.0 + 4.0;
                let (_, area) = ui.allocate_space(egui::vec2(ui.available_width(), h));
                let p = ui.painter().clone();
                let mut hits: Vec<(usize, bool)> = Vec::new();
                for (i, (path, label)) in st.rows.iter().enumerate() {
                    let r = Rect::from_min_size(
                        Pos2::new(area.left(), area.top() + i as f32 * 52.0),
                        egui::vec2(area.width(), 46.0),
                    );
                    let hov = ui.ctx().animate_bool_with_time(
                        ui.scope_id().with(("bak", i)),
                        ui.rect_contains_pointer(r),
                        0.12,
                    );
                    if hov > 0.0 {
                        p.rect_filled(r, CornerRadius::same(11), with_alpha(pal.surface_hi, hov));
                    }
                    p.text(
                        Pos2::new(r.left() + 14.0, r.center().y),
                        Align2::LEFT_CENTER,
                        label,
                        crate::regular(12.0),
                        pal.text,
                    );
                    for (k, (txt, prim)) in [("恢复", true), ("删除", false)].iter().enumerate() {
                        let b = Rect::from_min_size(
                            Pos2::new(r.right() - (2 - k) as f32 * 68.0 - 14.0, r.center().y - 13.0),
                            egui::vec2(60.0, 26.0),
                        );
                        if sh::button(ui, b, txt, *prim, pal) {
                            hits.push((i, *prim));
                        }
                    }
                }
                hits
            });
        crate::ui::scrollbar(ui.painter(), list_rect, &out, pal);
        for (i, restore) in out.inner {
            let path = st.rows[i].0.clone();
            acts.push(if restore {
                SheetAct::Restore(path)
            } else {
                SheetAct::DropBackup(path)
            });
        }
    }

    let foot = Rect::from_min_max(
        Pos2::new(f.card.left() + 26.0, f.card.bottom() - 62.0),
        Pos2::new(f.card.right() - 26.0, f.card.bottom() - 26.0),
    );
    ui.painter().text(
        Pos2::new(foot.left(), foot.center().y),
        Align2::LEFT_CENTER,
        if st.status.is_empty() {
            format!("共 {} 份备份", st.rows.len())
        } else {
            st.status.clone()
        },
        crate::regular(11.5),
        if st.status.is_empty() { pal.dim } else { pal.text },
    );
    let bak = Rect::from_min_size(
        Pos2::new(foot.right() - 208.0, foot.top() + 2.0),
        egui::vec2(108.0, 34.0),
    );
    let close = Rect::from_min_size(
        Pos2::new(foot.right() - 92.0, foot.top() + 2.0),
        egui::vec2(92.0, 34.0),
    );
    if sh::button(ui, bak, "立即备份", true, pal) {
        match crate::local::save::backup() {
            Ok(p) => {
                st.status = format!(
                    "已备份 → {}",
                    p.file_name().map(|s| s.to_string_lossy().into_owned()).unwrap_or_default()
                );
                st.reload();
            }
            Err(e) => st.status = format!("备份失败：{e}"),
        }
    }
    if sh::button(ui, close, "关闭", false, pal) {
        acts.push(SheetAct::Close);
    }
    let _ = Sense::hover();
    acts
}
