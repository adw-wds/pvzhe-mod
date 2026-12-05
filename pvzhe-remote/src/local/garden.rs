pub fn status_text(json: &str) -> String {
    let Ok(v) = serde_json::from_str::<serde_json::Value>(json) else {
        return "花园状态读取失败".to_string();
    };
    if let Some(err) = v.get("err") {
        return format!("花园状态：{}", err.as_str().unwrap_or("未知错误"));
    }

    let in_garden = v.get("inGarden").and_then(|x| x.as_bool()).unwrap_or(false);
    let current = v.get("current").and_then(|x| x.as_str()).unwrap_or("");
    let plants = v
        .get("plants")
        .and_then(|x| x.as_array())
        .map(|a| a.len())
        .unwrap_or(0);
    let unlocked = v
        .get("unlocked")
        .and_then(|x| x.as_array())
        .map(|a| a.len())
        .unwrap_or(0);
    let num = |k: &str| v.get(k).and_then(|x| x.as_i64()).unwrap_or(0);

    format!(
        "{} · {} · 已解锁 {}/4 · 盆栽 {}\n肥料 {} · 杀虫剂 {} · 巧克力 {} · 树食 {} · 智慧树 {} 米",
        if in_garden {
            "当前在花园（改动即时生效）"
        } else {
            "未进入花园（改动下次进花园生效）"
        },
        kind_zh(current),
        unlocked,
        plants,
        big(num("fertilizer")),
        big(num("spray")),
        big(num("chocolate")),
        big(num("treeFood")),
        big(num("treeHeight")),
    )
}

fn kind_zh(key: &str) -> String {
    match key {
        "Greenhouse" => "温室".into(),
        "Mushroom" => "蘑菇园".into(),
        "Aquarium" => "水族馆".into(),
        "Wheelbarrow" => "手推车".into(),
        "WisdomTree" => "智慧树".into(),
        "" => "未知花园".into(),
        other => other.to_string(),
    }
}

fn big(n: i64) -> String {
    if n >= 1_000_000_000 {
        "10亿".to_string()
    } else {
        n.to_string()
    }
}
