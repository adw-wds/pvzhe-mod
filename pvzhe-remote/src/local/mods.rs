use std::path::Path;
use std::process::Command;

#[cfg(windows)]
use std::os::windows::process::CommandExt;

const CREATE_NO_WINDOW: u32 = 0x0800_0000;

pub fn import_zip(zip: &str, dest: &str) -> Result<usize, String> {
    let zip_p = Path::new(zip);
    if !zip_p.is_file() {
        return Err(format!("找不到 {zip}", ));
    }
    let dest_p = Path::new(dest);
    std::fs::create_dir_all(dest_p).map_err(|e| format!("创建目录失败：{e}"))?;

    let before = count_files(dest_p);
    let script = format!(
        "Expand-Archive -LiteralPath '{}' -DestinationPath '{}' -Force",
        esc(zip),
        esc(dest)
    );
    let mut cmd = Command::new("powershell");
    cmd.args(["-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", &script]);
    #[cfg(windows)]
    cmd.creation_flags(CREATE_NO_WINDOW);
    let out = cmd.output().map_err(|e| format!("调用解压失败：{e}"))?;
    if !out.status.success() {
        let err = String::from_utf8_lossy(&out.stderr);
        let msg = err.trim().lines().last().unwrap_or("解压失败").to_string();
        return Err(msg);
    }
    Ok(count_files(dest_p).saturating_sub(before))
}

fn esc(p: &str) -> String {
    p.replace('\'', "''")
}

fn count_files(dir: &Path) -> usize {
    let mut n = 0;
    let mut stack = vec![dir.to_path_buf()];
    let mut guard = 0;
    while let Some(d) = stack.pop() {
        guard += 1;
        if guard > 2000 {
            break;
        }
        let Ok(rd) = std::fs::read_dir(&d) else {
            continue;
        };
        for e in rd.flatten() {
            let p = e.path();
            if p.is_dir() {
                stack.push(p);
            } else {
                n += 1;
            }
        }
    }
    n
}
