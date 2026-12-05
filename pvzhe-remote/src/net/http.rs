use std::io::{Read, Write};
use std::net::{SocketAddr, TcpStream};
use std::time::Duration;

const HOST: &str = "127.0.0.1:28999";

pub fn get(path: &str) -> Result<String, String> {
    let addr: SocketAddr = HOST.parse().map_err(|e| format!("地址解析失败：{e}"))?;
    let mut stream = TcpStream::connect_timeout(&addr, Duration::from_millis(700))
        .map_err(|e| format!("连接失败（游戏没开？）：{e}"))?;
    let _ = stream.set_read_timeout(Some(Duration::from_millis(1400)));
    let _ = stream.set_write_timeout(Some(Duration::from_millis(700)));
    let _ = stream.set_nodelay(true);

    let req = format!(
        "GET {path} HTTP/1.1\r\nHost: {HOST}\r\nConnection: close\r\nAccept: */*\r\n\r\n"
    );
    stream
        .write_all(req.as_bytes())
        .map_err(|e| format!("发送失败：{e}"))?;

    let mut buf: Vec<u8> = Vec::with_capacity(4096);
    let mut chunk = [0u8; 8192];
    let mut read_err: Option<String> = None;
    loop {
        match stream.read(&mut chunk) {
            Ok(0) => break,
            Ok(n) => {
                buf.extend_from_slice(&chunk[..n]);
                if buf.len() > 8 * 1024 * 1024 {
                    break;
                }
            }
            Err(e) => {
                read_err = Some(e.to_string());
                break;
            }
        }
    }

    if buf.is_empty() {
        return Err(match read_err {
            Some(e) => format!("无响应（{e}）"),
            None => "无响应".to_string(),
        });
    }
    parse_response(&buf)
}

fn parse_response(buf: &[u8]) -> Result<String, String> {
    let text = String::from_utf8_lossy(buf).into_owned();
    let (head, body) = match text.find("\r\n\r\n") {
        Some(i) => (&text[..i], &text[i + 4..]),
        None => return Ok(text),
    };

    let status_line = head.split("\r\n").next().unwrap_or("");
    if !status_line.contains(" 200") {
        return Err(format!("HTTP 异常：{}", status_line.trim()));
    }

    if head.to_ascii_lowercase().contains("transfer-encoding: chunked") {
        Ok(dechunk(body))
    } else {
        Ok(body.to_string())
    }
}

fn dechunk(s: &str) -> String {
    let bytes = s.as_bytes();
    let mut out = String::new();
    let mut i = 0usize;
    while i < bytes.len() {
        let line_end = match s[i..].find("\r\n") {
            Some(p) => i + p,
            None => break,
        };
        let size = match usize::from_str_radix(s[i..line_end].trim(), 16) {
            Ok(v) => v,
            Err(_) => break,
        };
        if size == 0 {
            break;
        }
        let start = line_end + 2;
        let end = (start + size).min(bytes.len());
        out.push_str(&s[start..end]);
        i = end + 2;
    }
    out
}
