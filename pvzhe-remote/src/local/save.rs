use std::fs;
use std::path::{Path, PathBuf};

use super::now_stamp;

const GAME_DIR: &str = "植物大战僵尸杂交版";

pub fn base_dir() -> PathBuf {
    let appdata = std::env::var_os("APPDATA")
        .map(PathBuf::from)
        .unwrap_or_default();
    appdata.join("Godot").join("app_userdata").join(GAME_DIR)
}

pub fn find_save() -> Option<PathBuf> {
    let default = base_dir().join("Csharp").join("save.res");
    if default.is_file() {
        return Some(default);
    }
    let mut stack = vec![base_dir()];
    let mut guard = 0;
    while let Some(dir) = stack.pop() {
        guard += 1;
        if guard > 500 {
            break;
        }
        let Ok(entries) = fs::read_dir(&dir) else {
            continue;
        };
        for entry in entries.flatten() {
            let p = entry.path();
            if p.is_dir() {
                stack.push(p);
            } else if p.file_name().map(|s| s == "save.res").unwrap_or(false) {
                return Some(p);
            }
        }
    }
    None
}

pub fn backup_dir() -> PathBuf {
    base_dir().join("Csharp").join("备份")
}

pub fn backup() -> Result<PathBuf, String> {
    let src = find_save().ok_or("没找到存档文件")?;
    let dir = backup_dir();
    fs::create_dir_all(&dir).map_err(|e| format!("创建备份目录失败：{e}"))?;
    let dst = dir.join(format!("save_{}.res", now_stamp()));
    fs::copy(&src, &dst).map_err(|e| format!("备份失败：{e}"))?;
    Ok(dst)
}

pub fn list_backups() -> Vec<PathBuf> {
    let mut list: Vec<PathBuf> = fs::read_dir(backup_dir())
        .map(|it| {
            it.flatten()
                .map(|e| e.path())
                .filter(|p| p.extension().map(|x| x == "res").unwrap_or(false))
                .collect()
        })
        .unwrap_or_default();
    list.sort();
    list
}

pub fn restore_latest() -> Result<PathBuf, String> {
    let target = find_save().ok_or("没找到存档文件")?;
    let latest = list_backups().pop().ok_or("还没有任何备份")?;

    let _ = backup();
    fs::copy(&latest, &target).map_err(|e| format!("恢复失败：{e}"))?;
    Ok(latest)
}

pub fn restore_file(path: &str) -> Result<(), String> {
    let target = find_save().ok_or("没找到存档文件")?;
    let src = Path::new(path);
    if !src.is_file() {
        return Err("备份文件不存在".to_string());
    }
    let _ = backup();
    fs::copy(src, &target).map_err(|e| format!("恢复失败：{e}"))?;
    Ok(())
}

pub fn drop_backup(path: &str) -> Result<(), String> {
    fs::remove_file(path).map_err(|e| format!("删除失败：{e}"))
}

pub fn backup_rows() -> Vec<(String, String)> {
    let mut rows: Vec<(String, String)> = list_backups()
        .into_iter()
        .rev()
        .map(|p| {
            let stem = p
                .file_stem()
                .map(|s| s.to_string_lossy().into_owned())
                .unwrap_or_else(|| "save".to_string());

            let label = if stem.len() >= 19 && stem.starts_with("save_") {
                let s = &stem[5..];
                format!(
                    "{}-{}-{} {}:{}:{}",
                    &s[0..4],
                    &s[4..6],
                    &s[6..8],
                    &s[9..11],
                    &s[11..13],
                    &s[13..15]
                )
            } else {
                stem
            };
            let kb = fs::metadata(&p).map(|m| m.len() / 1024).unwrap_or(0);
            (p.display().to_string(), format!("{label}   ·   {kb} KB"))
        })
        .collect();
    rows.sort();
    rows
}

pub fn open_dir() {
    let dir = find_save()
        .and_then(|p| p.parent().map(Path::to_path_buf))
        .unwrap_or_else(|| base_dir().join("Csharp"));
    let _ = std::process::Command::new("explorer").arg(dir).spawn();
}

pub fn info() -> String {
    let Some(save) = find_save() else {
        return "未找到存档（先启动一次游戏生成存档）".to_string();
    };
    let size = fs::metadata(&save).map(|m| m.len()).unwrap_or(0);
    let backups = list_backups().len();
    format!(
        "存档 save.res · {} KB · 已备份 {} 份\n使用「打开存档目录」可直接定位文件",
        size / 1024,
        backups
    )
}
