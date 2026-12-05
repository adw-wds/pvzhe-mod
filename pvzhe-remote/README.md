# pvzhe-remote

植物大战僵尸杂交版「外置修改器」的界面层重写版：Rust + egui，单文件、无运行时依赖。

游戏本体通过 MOD 在内网端口 `127.0.0.1:28999` 暴露一个极简 HTTP 接口，
本程序只做界面与协议对接，不读写游戏内存、不注入进程。

## 特性

- 单文件 exe（约 6 MB），不需要 .NET / WebView，无外部 dll
- 左侧竖向胶囊导航（全矢量图标），右侧独立主面板
- 黑白两套主题 + 跟随系统；切换时新主题底色从点击位置向外铺开
- 自绘控件：弹簧过冲开关（点击时内部先变胶囊再滑到另一侧）、按压回弹按钮、
  按下变圆角方块并带惯性的滑块、分段选择器
- 二级面板：子弹选择器、目标卡池多选、图鉴刷物、实体属性表、联机房间、
  MOD 包导入、批量指令、存档备份管理
- 支持 `PVZHE_PAGE`（启动页）、`PVZHE_THEME`（`dark` / `light` / 跟随系统）、
  `PVZHE_SHEET`（启动直接打开某个二级面板）三个环境变量，方便调试

## 构建

需要 Rust 1.75+。

```bash
cargo build --release
```

Windows + MinGW 工具链时，若工程路径含非 ASCII 字符，请把构建产物放到纯 ASCII 路径：

```bat
set CARGO_TARGET_DIR=D:\rsbuild\pvzhe-remote
cargo +stable-x86_64-pc-windows-gnu build --release
```

也可直接用 `build.bat`（读取上面的环境变量）。

## 协议

MOD 端每个请求一条 HTTP GET，响应 `text/plain`。常用端点：

| 路径 | 说明 |
| --- | --- |
| `/status` | 连通性探测，返回 JSON |
| `/get` | 全部设置项（字段名 → 标量） |
| `/set?name=&val=` | 写一个设置项（操作后 MOD 自动持久化） |
| `/cmd?name=&...` | 一次性命令（刷币、通关、花园、联机、自定义植物…） |
| `/packets?type=plant\|zombie` | 卡牌列表 `[{id,name,type,desc}]` |
| `/bullettypes` | 子弹类型列表 `[{key,name}]` |
| `/types` | 实体类型列表 `[{id,name}]` |
| `/cfgprops?id=` | 卡牌配置字段 `[{f,t,g,v}]` |
| `/cfgset?id=&f=&v=` | 改一个卡牌配置字段 |
| `/spawn?id=&row=&col=` | 在指定格子生成 |
| `/entities`、`/eprops`、`/eset` | 场上实体与其字段 |

## 目录结构

```
src/
  main.rs        入口、字体与样式
  app.rs         定时器、请求分发、一帧的绘制顺序
  state.rs       状态模型（设置镜像、动效、二级面板）
  spec.rs        功能表（纯数据）
  theme.rs       黑白主题 token 与插值
  motion.rs      弹簧 / 缓动 / 帧间隔
  icons.rs       矢量图标
  net/           串行工作线程 + HTTP
  local/         存档备份、MOD 导入、系统调用
  ui/            布局、导航、顶栏、页面、控件、二级面板
```

## 许可

Apache License 2.0，见 [LICENSE](LICENSE)。

## 免责声明

本项目仅用于单机/本地环境的界面研究，不含游戏本体代码，不得用于商业用途或线上对战。
使用前请自行确认符合游戏的用户协议与当地法律法规。
