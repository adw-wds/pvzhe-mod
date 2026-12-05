pub mod garden;
pub mod mods;
pub mod save;

use std::path::{Path, PathBuf};

pub fn trick_pool_path() -> PathBuf {
    std::env::current_exe()
        .ok()
        .and_then(|p| p.parent().map(|d| d.join("trickpool.txt")))
        .unwrap_or_else(|| PathBuf::from("trickpool.txt"))
}

pub fn write_trick_pool(ids: &[String]) -> bool {
    let p = trick_pool_path();
    if let Some(dir) = p.parent() {
        if !dir.is_dir() {
            return false;
        }
    }
    let body = ids.join(",");
    std::fs::write(&p, body).is_ok()
}

pub fn open_target(target: &str) {
    let _ = std::process::Command::new("cmd")
        .args(["/c", "start", "", target])
        .spawn();
}

pub fn open_path(p: &Path) {
    open_target(&p.to_string_lossy());
}


#[repr(C)]
#[derive(Default)]
struct SystemTime {
    year: u16,
    month: u16,
    day_of_week: u16,
    day: u16,
    hour: u16,
    minute: u16,
    second: u16,
    millis: u16,
}

extern "system" {
    fn GetLocalTime(out: *mut SystemTime);
}

fn local_time() -> SystemTime {
    let mut t = SystemTime::default();

    unsafe { GetLocalTime(&mut t) };
    t
}

pub fn now_stamp() -> String {
    let t = local_time();
    format!(
        "{:04}{:02}{:02}_{:02}{:02}{:02}",
        t.year, t.month, t.day, t.hour, t.minute, t.second
    )
}

pub fn now_hms() -> String {
    let t = local_time();
    format!("{:02}:{:02}:{:02}", t.hour, t.minute, t.second)
}
