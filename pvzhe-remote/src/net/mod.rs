mod http;

use std::sync::mpsc::{channel, Receiver, Sender};
use std::thread;

pub struct Resp {
    pub path: String,
    pub body: Option<String>,

    pub err: Option<String>,
}

pub struct Net {
    tx: Sender<String>,
    rx: Receiver<Resp>,
}

impl Net {
    pub fn new() -> Self {
        let (tx, jobs) = channel::<String>();
        let (events, rx) = channel::<Resp>();
        thread::spawn(move || {
            while let Ok(path) = jobs.recv() {
                let (body, err) = match http::get(&path) {
                    Ok(b) => (Some(b), None),
                    Err(e) => (None, Some(e)),
                };
                if events.send(Resp { path, body, err }).is_err() {
                    break;
                }
            }
        });
        Self { tx, rx }
    }

    fn send(&self, path: String) {
        let _ = self.tx.send(path);
    }

    pub fn poll_status(&self) {
        self.send("/status".to_string());
    }

    pub fn sync_all(&self) {
        self.send("/get".to_string());
    }

    pub fn set_bool(&self, name: &str, on: bool) {
        self.send(format!("/set?name={name}&val={}", if on { 1 } else { 0 }));
    }

    pub fn set_num(&self, name: &str, v: f32) {
        self.send(format!("/set?name={name}&val={}", fmt_num(v)));
    }

    pub fn set_str(&self, name: &str, v: &str) {
        self.send(format!("/set?name={name}&val={}", url_encode(v)));
    }

    pub fn cmd(&self, name: &str) {
        self.send(format!("/cmd?name={name}"));
    }

    pub fn raw(&self, path: String) {
        self.send(path);
    }

    pub fn poll(&self) -> Vec<Resp> {
        let mut out = Vec::new();
        while let Ok(r) = self.rx.try_recv() {
            out.push(r);
        }
        out
    }
}

pub fn fmt_num(v: f32) -> String {
    let mut s = format!("{v:.2}");
    if s.contains('.') {
        s = s.trim_end_matches('0').trim_end_matches('.').to_string();
    }
    s
}

pub fn url_encode(s: &str) -> String {
    let mut out = String::new();
    for b in s.as_bytes() {
        match b {
            b'A'..=b'Z' | b'a'..=b'z' | b'0'..=b'9' | b'-' | b'_' | b'.' | b'~' => {
                out.push(*b as char)
            }
            _ => out.push_str(&format!("%{b:02X}")),
        }
    }
    out
}
