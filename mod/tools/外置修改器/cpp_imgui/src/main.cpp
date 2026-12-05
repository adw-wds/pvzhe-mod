// 杂交版外置修改器 · C++ / ImGui 版
// 作者：小晓Air
// 黑底 + 蓝色选择框；协议与 C#/Rust 版一致（127.0.0.1:28999，串行请求）。
#define _CRT_SECURE_NO_WARNINGS
#include <windows.h>
#include <commdlg.h>
#include <shellapi.h>
#include <shlobj.h>
#include <d3d11.h>
#include <tchar.h>

#include <algorithm>
#include <cctype>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <deque>
#include <string>
#include <unordered_map>
#include <vector>

#include "imgui.h"
#include "imgui_impl_dx11.h"
#include "imgui_impl_win32.h"

#include "json.h"
#include "net.h"
#include "spec.h"

#pragma comment(lib, "d3d11.lib")
#pragma comment(lib, "comdlg32.lib")

static const char* APP_VERSION = "26.12.3";

// ---------------------------------------------------------------- 主题
// 直角、无描边、平面色块：顶部蓝 / 分类粉 / 内容深蓝
namespace th {
constexpr ImU32 Text      = IM_COL32(234, 240, 248, 255);
constexpr ImU32 TextDim   = IM_COL32(146, 163, 186, 255);
constexpr ImU32 White     = IM_COL32(255, 255, 255, 255);
constexpr ImU32 White70   = IM_COL32(255, 255, 255, 178);
constexpr ImU32 White45   = IM_COL32(255, 255, 255, 115);
constexpr ImU32 Blue      = IM_COL32(47, 123, 255, 255);
constexpr ImU32 Header    = IM_COL32(38, 111, 235, 255);
constexpr ImU32 Cat       = IM_COL32(41, 92, 150, 255);
constexpr ImU32 CatHover  = IM_COL32(56, 114, 178, 255);
constexpr ImU32 CatIdle   = IM_COL32(32, 70, 112, 255);
constexpr ImU32 Panel     = IM_COL32(15, 33, 61, 255);
constexpr ImU32 RowHover  = IM_COL32(26, 56, 100, 255);
constexpr ImU32 Root      = IM_COL32(8, 16, 30, 255);
constexpr ImU32 Green     = IM_COL32(120, 255, 170, 255);
constexpr ImU32 Grey      = IM_COL32(196, 206, 220, 120);
}  // namespace th

namespace mx {
constexpr float HeaderH   = 60.f;
constexpr float CatH      = 44.f;
constexpr float CatCap    = 340.f;   // 展开区最高，超出滚动
constexpr float RowH      = 56.f;
constexpr float PadX      = 14.f;
constexpr float CtlSwitch = 40.f;
constexpr float CtlSlider = 118.f;
constexpr float CtlCombo  = 118.f;
constexpr float CtlBtn    = 64.f;
constexpr float BtnH      = 28.f;
}  // namespace mx

// ---------------------------------------------------------------- D3D11
static ID3D11Device* g_dev = nullptr;
static ID3D11DeviceContext* g_ctx = nullptr;
static IDXGISwapChain* g_swap = nullptr;
static ID3D11RenderTargetView* g_rtv = nullptr;

static void CreateRT() {
    ID3D11Texture2D* back = nullptr;
    if (g_swap && SUCCEEDED(g_swap->GetBuffer(0, IID_PPV_ARGS(&back))) && back) {
        g_dev->CreateRenderTargetView(back, nullptr, &g_rtv);
        back->Release();
    }
}
static void CleanupRT() {
    if (g_rtv) { g_rtv->Release(); g_rtv = nullptr; }
}

extern IMGUI_IMPL_API LRESULT ImGui_ImplWin32_WndProcHandler(HWND, UINT, WPARAM, LPARAM);

static LRESULT WINAPI WndProc(HWND hWnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    if (ImGui_ImplWin32_WndProcHandler(hWnd, msg, wParam, lParam)) return true;
    switch (msg) {
        case WM_SIZE:
            if (g_dev && wParam != SIZE_MINIMIZED) {
                CleanupRT();
                g_swap->ResizeBuffers(0, (UINT)LOWORD(lParam), (UINT)HIWORD(lParam), DXGI_FORMAT_UNKNOWN, 0);
                CreateRT();
            }
            return 0;
        case WM_GETMINMAXINFO: {
            MINMAXINFO* mmi = (MINMAXINFO*)lParam;
            mmi->ptMinTrackSize.x = 380;
            mmi->ptMinTrackSize.y = 520;
            return 0;
        }
        case WM_SYSCOMMAND:
            if ((wParam & 0xfff0) == SC_KEYMENU) return 0;
            break;
        case WM_DESTROY:
            PostQuitMessage(0);
            return 0;
    }
    return DefWindowProc(hWnd, msg, wParam, lParam);
}

// ---------------------------------------------------------------- 工具
static std::string Utf8(const std::wstring& w) {
    if (w.empty()) return {};
    int n = WideCharToMultiByte(CP_UTF8, 0, w.c_str(), (int)w.size(), nullptr, 0, nullptr, nullptr);
    std::string s((size_t)n, 0);
    WideCharToMultiByte(CP_UTF8, 0, w.c_str(), (int)w.size(), &s[0], n, nullptr, nullptr);
    return s;
}
static std::wstring Widen(const std::string& s) {
    if (s.empty()) return {};
    int n = MultiByteToWideChar(CP_UTF8, 0, s.c_str(), (int)s.size(), nullptr, 0);
    std::wstring w((size_t)n, 0);
    MultiByteToWideChar(CP_UTF8, 0, s.c_str(), (int)s.size(), &w[0], n);
    return w;
}
static std::string ExeDir() {
    wchar_t buf[MAX_PATH];
    GetModuleFileNameW(nullptr, buf, MAX_PATH);
    std::wstring p(buf);
    size_t i = p.find_last_of(L"\\/");
    return Utf8(i == std::wstring::npos ? p : p.substr(0, i));
}
static std::string Hms() {
    SYSTEMTIME t; GetLocalTime(&t);
    char b[32];
    snprintf(b, sizeof b, "%02d:%02d:%02d", t.wHour, t.wMinute, t.wSecond);
    return b;
}
static std::string Stamp() {
    SYSTEMTIME t; GetLocalTime(&t);
    char b[40];
    snprintf(b, sizeof b, "%04d%02d%02d_%02d%02d%02d", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    return b;
}
static bool FileExists(const std::string& p) {
    DWORD a = GetFileAttributesW(Widen(p).c_str());
    return a != INVALID_FILE_ATTRIBUTES && !(a & FILE_ATTRIBUTE_DIRECTORY);
}
static bool DirExists(const std::string& p) {
    DWORD a = GetFileAttributesW(Widen(p).c_str());
    return a != INVALID_FILE_ATTRIBUTES && (a & FILE_ATTRIBUTE_DIRECTORY);
}
static void MakeDirs(const std::string& p) {
    std::wstring w = Widen(p);
    for (size_t i = 3; i <= w.size(); ++i)
        if (i == w.size() || w[i] == L'\\') CreateDirectoryW(w.substr(0, i).c_str(), nullptr);
}
static void ShellOpen(const std::string& target) {
    ShellExecuteW(nullptr, L"open", Widen(target).c_str(), nullptr, nullptr, SW_SHOWNORMAL);
}
static std::vector<std::string> ListDir(const std::string& dir, const wchar_t* suffix) {
    std::vector<std::string> out;
    WIN32_FIND_DATAW fd{};
    HANDLE h = FindFirstFileW(Widen(dir + "\\*").c_str(), &fd);
    if (h == INVALID_HANDLE_VALUE) return out;
    do {
        if (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) continue;
        std::wstring nm = fd.cFileName;
        std::wstring sfx = suffix ? suffix : L"";
        if (!sfx.empty() && (nm.size() < sfx.size() || nm.compare(nm.size() - sfx.size(), sfx.size(), sfx) != 0)) continue;
        out.push_back(dir + "\\" + Utf8(nm));
    } while (FindNextFileW(h, &fd));
    FindClose(h);
    std::sort(out.begin(), out.end());
    return out;
}
static std::string FileName(const std::string& p) {
    size_t i = p.find_last_of("\\/");
    return i == std::string::npos ? p : p.substr(i + 1);
}

// ---------------------------------------------------------------- 状态
struct Val {
    enum T { NIL, BOOL, NUM, STR } t = NIL;
    bool b = false;
    double n = 0;
    std::string s;
};
struct LogRow { std::string time, path, result; bool err; };
struct PropRow { std::string f, ty, grp, val; char buf[256]; };
struct RoomRow { std::string code, host; int players, maxp, ttl; bool started, needPass; };
struct BoardRow { std::string file, name, time; int plants, zombies, sun; };

struct App {
    Net net;
    std::vector<Page> pages;
    int page = 0;

    std::unordered_map<std::string, Val> settings;
    std::unordered_map<std::string, bool> openCat;   // 折叠分类展开状态
    bool online = false;
    int failStreak = 0;
    int inflight = 0;
    double lastStatus = 0, lastSync = 0;

    std::deque<LogRow> logs;
    bool logAutoScroll = true;

    std::string toast;
    double toastAt = -10;

    int sheet = -1;
    std::string sheetStatus;
    char search[128] = "";
    std::vector<std::pair<std::string, std::string>> rows;
    std::vector<std::string> rowMeta;
    std::vector<char> checked;
    std::vector<std::string> picked;

    std::vector<std::pair<std::string, std::string>> kinds;
    std::vector<PropRow> props;
    int selKind = -1;
    std::string entityStatus;

    std::string netStatus;
    std::vector<RoomRow> rooms;
    char nick[64] = "玩家";

    char cmdText[4096] = "/cmd?name=KillAllZombies\n/set?name=GameSpeed&val=2";
    char zipPath[MAX_PATH * 2] = "";
    char destDir[MAX_PATH * 2] = "";

    std::vector<std::pair<std::string, std::string>> backups;

    int spawnKind = 0;
    int spawnRow = 1, spawnCol = 1;
    std::vector<std::pair<std::string, std::string>> spawnItems;
    bool spawnLoaded = false;
    double lastSpawnQuery = -10;

    std::vector<BoardRow> boards;
    bool boardLoaded = false;
    double lastBoard = -10;
    std::string boardStatus;

    int promptMode = 0;   // 1=数字 2=文本 3=阵型名
    const Item* promptItem = nullptr;
    char promptBuf[512] = "";

    bool pendingBullet = false;
    std::string pendingBulletType;
    int pendingBulletZombie = 0;

    void Toast(const std::string& t) { toast = t; toastAt = ImGui::GetTime(); }
    void Log(const std::string& path, const std::string& res, bool err) {
        logs.push_back(LogRow{Hms(), path, res, err});
        if (logs.size() > 400) logs.pop_front();
    }
    void Send(const std::string& p) { ++inflight; net.send(p); }
    void Raw(const std::string& p) { Send(p); }

    bool GetBool(const std::string& k) {
        auto it = settings.find(k);
        if (it == settings.end()) return false;
        if (it->second.t == Val::BOOL) return it->second.b;
        if (it->second.t == Val::NUM) return it->second.n != 0;
        return false;
    }
    double GetNum(const std::string& k, double def) {
        auto it = settings.find(k);
        if (it == settings.end()) return def;
        if (it->second.t == Val::NUM) return it->second.n;
        if (it->second.t == Val::BOOL) return it->second.b ? 1 : 0;
        if (it->second.t == Val::STR) return atof(it->second.s.c_str());
        return def;
    }
    std::string GetStr(const std::string& k) {
        auto it = settings.find(k);
        return (it != settings.end() && it->second.t == Val::STR) ? it->second.s : "";
    }
    void SetBool(const std::string& k, bool v) {
        Val& x = settings[k]; x.t = Val::BOOL; x.b = v;
        net.setBool(k, v);
    }
    void SetNum(const std::string& k, double v) {
        Val& x = settings[k]; x.t = Val::NUM; x.n = v;
        net.setNum(k, v);
    }
    void SetStr(const std::string& k, const std::string& v) {
        Val& x = settings[k]; x.t = Val::STR; x.s = v;
        net.setStr(k, v);
    }
    void ApplySettingsJson(const std::string& body) {
        auto v = jsonParse(body);
        if (!v || v->t != JVal::OBJ) return;
        for (auto& kv : v->obj) {
            if (!kv.second) continue;
            Val& x = settings[kv.first];
            switch (kv.second->t) {
                case JVal::BOOL: x.t = Val::BOOL; x.b = kv.second->b; break;
                case JVal::NUM: x.t = Val::NUM; x.n = kv.second->n; break;
                case JVal::STR: x.t = Val::STR; x.s = kv.second->s; break;
                default: break;
            }
        }
    }
};

static App g;

// ---------------------------------------------------------------- 本地功能
static std::string SaveBase() {
    const char* ad = getenv("APPDATA");
    return std::string(ad ? ad : "") + "\\Godot\\app_userdata\\植物大战僵尸杂交版";
}
static std::string FindSaveFile() {
    std::string direct = SaveBase() + "\\Csharp\\save.res";
    if (FileExists(direct)) return direct;
    std::vector<std::pair<std::string, int>> stack{{SaveBase(), 0}};
    int guard = 0;
    while (!stack.empty() && guard++ < 500) {
        auto cur = stack.back();
        stack.pop_back();
        if (cur.second > 4) continue;
        WIN32_FIND_DATAW fd{};
        HANDLE h = FindFirstFileW(Widen(cur.first + "\\*").c_str(), &fd);
        if (h == INVALID_HANDLE_VALUE) continue;
        do {
            std::wstring nm = fd.cFileName;
            if (nm == L"." || nm == L"..") continue;
            std::string full = cur.first + "\\" + Utf8(nm);
            if (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) stack.push_back({full, cur.second + 1});
            else if (nm == L"save.res") { FindClose(h); return full; }
        } while (FindNextFileW(h, &fd));
        FindClose(h);
    }
    return "";
}
static std::string BackupDir() { return SaveBase() + "\\Csharp\\备份"; }

static std::string BackupSave() {
    std::string src = FindSaveFile();
    if (src.empty()) return "没找到存档文件";
    std::string dir = BackupDir();
    MakeDirs(dir);
    std::string dst = dir + "\\save_" + Stamp() + ".res";
    if (!CopyFileW(Widen(src).c_str(), Widen(dst).c_str(), FALSE)) return "备份失败（复制错误）";
    return "已备份 → " + FileName(dst);
}
static std::vector<std::string> ListBackups() { return ListDir(BackupDir(), L".res"); }
static std::string RestoreFile(const std::string& src) {
    std::string target = FindSaveFile();
    if (target.empty()) return "没找到存档文件";
    if (!FileExists(src)) return "备份文件不存在";
    BackupSave();
    if (!CopyFileW(Widen(src).c_str(), Widen(target).c_str(), FALSE)) return "恢复失败";
    return "已恢复该备份";
}
static void RefreshBackups(App& a) {
    a.backups.clear();
    auto list = ListBackups();
    for (auto it = list.rbegin(); it != list.rend(); ++it) {
        std::string stem = FileName(*it);
        if (stem.size() > 4) stem = stem.substr(0, stem.size() - 4);
        std::string label = stem;
        if (stem.size() >= 19 && stem.compare(0, 5, "save_") == 0) {
            std::string s = stem.substr(5);
            label = s.substr(0, 4) + "-" + s.substr(4, 2) + "-" + s.substr(6, 2) + " " +
                    s.substr(9, 2) + ":" + s.substr(11, 2) + ":" + s.substr(13, 2);
        }
        WIN32_FILE_ATTRIBUTE_DATA fa{};
        ULONGLONG kb = 0;
        if (GetFileAttributesExW(Widen(*it).c_str(), GetFileExInfoStandard, &fa))
            kb = (((ULONGLONG)fa.nFileSizeHigh << 32) | fa.nFileSizeLow) / 1024;
        a.backups.emplace_back(*it, label + " · " + std::to_string(kb) + " KB");
    }
}
static void OpenCategory(App& a, const char* key);

static void RunLocal(App& a, LocalAct act) {
    switch (act) {
        case LA_BACKUP: a.Toast(BackupSave()); break;
        case LA_RESTORE_LATEST: {
            auto list = ListBackups();
            a.Toast(list.empty() ? "还没有任何备份" : RestoreFile(list.back()));
            break;
        }
        case LA_OPEN_SAVEDIR: {
            std::string f = FindSaveFile();
            if (!f.empty()) ShellExecuteW(nullptr, L"explore", L"/select,", Widen(f).c_str(), nullptr, SW_SHOWNORMAL);
            else a.Toast("没找到存档文件");
            break;
        }
        case LA_OPEN_BILI: ShellOpen("https://space.bilibili.com/3546789573561037"); break;
        case LA_OPEN_GITHUB: ShellOpen("https://github.com/adw-wds/pvzhe-mod"); break;
        case LA_OPEN_DOCS: ShellOpen(ExeDir()); break;
        case LA_MODDIR: {
            std::string d = ExeDir() + "\\mod";
            ShellOpen(DirExists(d) ? d : ExeDir());
            break;
        }
        case LA_GOTO_LOG:
            OpenCategory(a, "log");
            break;
        case LA_EXIT: PostQuitMessage(0); break;
    }
}

// ---------------------------------------------------------------- 协议响应
static void ParseObjArray(const std::string& body, const char* k1, const char* k2) {
    g.rows.clear();
    g.rowMeta.clear();
    auto v = jsonParse(body);
    if (!v || v->t != JVal::ARR) return;
    for (auto& e : v->arr) {
        if (!e || e->t != JVal::OBJ) continue;
        std::string id = e->str(k1);
        if (id.empty()) id = e->str("id");
        if (id.empty()) id = e->str("key");   // /bullettypes 的字段名是 key
        if (id.empty() && e->get(k1) && e->get(k1)->t == JVal::NUM) id = std::to_string((int)e->num(k1));
        if (id.empty()) continue;
        std::string name = e->str(k2);
        if (name.empty()) name = id;
        g.rows.emplace_back(id, name);
        g.rowMeta.emplace_back("");
    }
}

static void OpenSheet(App& a, SheetKind k) {
    a.sheet = (int)k;
    a.search[0] = 0;
    a.sheetStatus.clear();
    a.rows.clear();
    a.rowMeta.clear();
    a.checked.clear();
    a.picked.clear();
    a.props.clear();
    a.kinds.clear();
    a.selKind = -1;
    switch (k) {
        case SK_GLOBAL_BULLET:
        case SK_PLANT_BULLET:
        case SK_ZOMBIE_BULLET:
            a.Raw("/bullettypes");
            if (k == SK_GLOBAL_BULLET) a.picked = {a.GetStr("BulletType")};
            break;
        case SK_TRICKPOOL:
            a.Raw("/packets?type=plant");
            a.Raw("/packets?type=zombie");
            a.Raw("/get");
            break;
        case SK_SLOT_POOL:
            a.Raw("/packets?type=plant");
            a.Raw("/packets?type=zombie");
            break;
        case SK_GARDEN_CATALOG: a.Raw("/cmd?name=GardenCatalog"); break;
        case SK_CUSTOM_PLANT: a.Raw("/cmd?name=CustomPlantList"); break;
        case SK_ENTITY:
            a.Raw("/types");
            a.entityStatus = "正在读取类型…";
            break;
        case SK_NET:
            a.Raw("/cmd?name=NetStatus");
            a.Raw("/cmd?name=NetRooms");
            break;
        case SK_SAVE: RefreshBackups(a); break;
        case SK_MODS:
            if (!a.destDir[0]) {
                std::string d = ExeDir() + "\\mod";
                snprintf(a.destDir, sizeof a.destDir, "%s", d.c_str());
            }
            break;
        default: break;
    }
}

static void HandleResponses(App& a) {
    for (auto& r : a.net.poll()) {
        if (a.inflight > 0) --a.inflight;
        const std::string& p = r.path;

        if (p == "/status") {
            if (r.ok) { a.online = true; a.failStreak = 0; }
            else if (++a.failStreak >= 2) a.online = false;
            continue;
        }
        if (p == "/get") {
            if (r.ok) a.ApplySettingsJson(r.body);
            continue;
        }
        if (p == "/bullettypes") {
            if (r.ok) {
                ParseObjArray(r.body, "id", "name");
                if (a.sheet == (int)SK_GLOBAL_BULLET) {
                    a.rows.insert(a.rows.begin(), {"", "不改（清除自定义子弹）"});
                    a.rowMeta.insert(a.rowMeta.begin(), "");
                }
            }
            continue;
        }
        if (p.rfind("/packets?type=", 0) == 0) {
            bool zombie = p.find("zombie") != std::string::npos;
            std::vector<std::pair<std::string, std::string>> list;
            auto v = jsonParse(r.body);
            if (v && v->t == JVal::ARR) {
                for (auto& e : v->arr) {
                    if (!e) continue;
                    if (e->t == JVal::STR) list.emplace_back(e->s, e->s);
                    else if (e->t == JVal::OBJ) {
                        std::string id = e->str("id");
                        std::string name = e->str("name");
                        if (name.empty()) name = id;
                        if (!id.empty()) list.emplace_back(id, name);
                    }
                }
            }
            if (a.sheet == (int)SK_TRICKPOOL || a.sheet == (int)SK_SLOT_POOL) {
                for (auto& kv : list) {
                    a.rows.push_back(kv);
                    a.rowMeta.push_back(zombie ? "僵尸" : "植物");
                    a.checked.push_back(0);
                }
            }
            if (a.pendingBullet && zombie == (a.pendingBulletZombie != 0)) {
                a.pendingBullet = false;
                for (auto& kv : list)
                    a.Raw("/cmd?name=SetPacketBullet&id=" + urlEncode(kv.first) + "&type=" + urlEncode(a.pendingBulletType));
                a.Toast("已给 " + std::to_string(list.size()) + " 张卡换成子弹 " +
                        (a.pendingBulletType.empty() ? "（默认）" : a.pendingBulletType));
            }
            if (a.page >= 0 && a.page < (int)a.pages.size() && a.pages[a.page].key == "spawn" &&
                zombie == (a.spawnKind == 1)) {
                a.spawnItems = list;
                a.spawnLoaded = true;
            }
            continue;
        }
        if (p.rfind("/cmd?name=GardenCatalog", 0) == 0) {
            if (r.ok) ParseObjArray(r.body, "id", "name");
            continue;
        }
        if (p.rfind("/cmd?name=CustomPlantList", 0) == 0) {
            a.rows.clear();
            a.rowMeta.clear();
            auto v = jsonParse(r.body);
            if (v && v->t == JVal::ARR) {
                for (auto& e : v->arr) {
                    if (!e || e->t != JVal::OBJ) continue;
                    std::string n = e->str("name");
                    if (n.empty()) continue;
                    a.rows.emplace_back(n, n);
                    char meta[160];
                    snprintf(meta, sizeof meta, "模板 %s · %d 阳光", e->str("template").c_str(), (int)e->num("cost"));
                    a.rowMeta.emplace_back(meta);
                }
            }
            continue;
        }
        if (p == "/types") {
            a.kinds.clear();
            auto v = jsonParse(r.body);
            if (v && v->t == JVal::ARR) {
                for (auto& e : v->arr) {
                    if (!e || e->t != JVal::OBJ) continue;
                    std::string id = e->str("id");
                    if (id.empty() && e->get("id")) id = std::to_string((int)e->num("id"));
                    if (id.empty()) continue;
                    std::string nm = e->str("name");
                    if (nm.empty()) nm = id;
                    a.kinds.emplace_back(id, nm);
                }
            }
            a.entityStatus = "共 " + std::to_string(a.kinds.size()) + " 个类型";
            continue;
        }
        if (p.rfind("/cfgprops?id=", 0) == 0) {
            a.props.clear();
            auto v = jsonParse(r.body);
            if (v && v->t == JVal::ARR) {
                for (auto& e : v->arr) {
                    if (!e || e->t != JVal::OBJ) continue;
                    PropRow pr{};
                    pr.f = e->str("f");
                    pr.ty = e->str("t");
                    pr.grp = e->str("g");
                    const JVal* vv = e->get("v");
                    if (vv && vv->t == JVal::STR) pr.val = vv->s;
                    else if (vv && vv->t == JVal::NUM) { char b[40]; snprintf(b, sizeof b, "%g", vv->n); pr.val = b; }
                    snprintf(pr.buf, sizeof pr.buf, "%s", pr.val.c_str());
                    a.props.push_back(pr);
                }
            }
            a.entityStatus = std::to_string(a.props.size()) + " 个字段";
            continue;
        }
        if (p.rfind("/cfgset?", 0) == 0) {
            a.entityStatus = (r.body.find("ok") != std::string::npos) ? "已应用" : r.body.substr(0, 60);
            continue;
        }
        if (p.rfind("/cmd?name=NetStatus", 0) == 0) {
            if (r.ok) a.netStatus = r.body;
            continue;
        }
        if (p.rfind("/cmd?name=NetRooms", 0) == 0) {
            a.rooms.clear();
            size_t pos = 0;
            while (pos < r.body.size()) {
                size_t e = r.body.find('\n', pos);
                std::string line = r.body.substr(pos, e == std::string::npos ? std::string::npos : e - pos);
                pos = (e == std::string::npos) ? r.body.size() : e + 1;
                if (line.rfind("room=", 0) != 0) continue;
                std::string rest = line.substr(5);
                std::vector<std::string> parts;
                size_t s = 0;
                for (;;) {
                    size_t c = rest.find(',', s);
                    parts.push_back(rest.substr(s, c == std::string::npos ? std::string::npos : c - s));
                    if (c == std::string::npos) break;
                    s = c + 1;
                }
                if (parts.size() < 8) continue;
                RoomRow rr{};
                rr.code = parts[0];
                rr.players = atoi(parts[1].c_str());
                rr.maxp = atoi(parts[2].c_str());
                rr.started = parts[3] == "1";
                rr.needPass = parts[4] == "1";
                rr.ttl = atoi(parts[5].c_str());
                rr.host = parts[7];
                a.rooms.push_back(rr);
            }
            continue;
        }
        if (p.rfind("/cmd?name=Net", 0) == 0) {
            if (r.ok) a.sheetStatus = r.body.substr(0, 80);
            a.Raw("/cmd?name=NetStatus");
            continue;
        }
        if (p == "/cmd?name=BoardList") {
            a.boards.clear();
            auto v = jsonParse(r.body);
            if (v && v->t == JVal::ARR) {
                for (auto& e : v->arr) {
                    if (!e || e->t != JVal::OBJ) continue;
                    BoardRow b{};
                    b.file = e->str("file");
                    if (b.file.empty()) continue;
                    b.name = e->str("name");
                    b.time = e->str("time");
                    b.plants = (int)e->num("plants");
                    b.zombies = (int)e->num("zombies");
                    b.sun = (int)e->num("sun", -1);
                    a.boards.push_back(b);
                }
            }
            a.boardLoaded = true;
            a.boardStatus.clear();
            continue;
        }
        if (p.rfind("/cmd?name=Board", 0) == 0) {
            a.boardStatus = r.ok ? r.body.substr(0, 80) : "操作失败（未连接游戏）";
            if (p.find("BoardExport") == std::string::npos) {
                a.boardLoaded = false;
                a.lastBoard = 0;
            }
            continue;
        }
        if (p.rfind("/cmd?name=GardenState", 0) == 0) continue;

        std::string brief = r.ok ? r.body : ("失败: " + r.err);
        for (auto& c : brief)
            if (c == '\n' || c == '\r') c = ' ';
        if (brief.size() > 90) brief = brief.substr(0, 90) + "…";
        a.Log(p, brief, !r.ok);
    }
}

// ---------------------------------------------------------------- 绘制小工具
static std::unordered_map<std::string, float> g_anim;
static ImFont* g_bold = nullptr;

static ImFont* Bold() { return g_bold ? g_bold : ImGui::GetFont(); }

static void Txt(ImFont* f, ImVec2 p, ImU32 col, const char* s, float k = 1.f) {
    ImGui::GetWindowDrawList()->AddText(f, f->FontSize * k, p, col, s);
}
static float TxtW(ImFont* f, const char* s, float k = 1.f) {
    return f->CalcTextSizeA(f->FontSize * k, 1e9f, 0.f, s).x;
}
// 按像素宽度截断（UTF-8 安全），放不下就补省略号
static std::string Clip(ImFont* f, float k, const char* s, float maxW) {
    std::string str = s ? s : "";
    if (maxW <= 8.f) return "";
    if (TxtW(f, str.c_str(), k) <= maxW) return str;
    while (!str.empty()) {
        size_t n = str.size();
        while (n > 0 && ((unsigned char)str[n - 1] & 0xC0) == 0x80) --n;
        if (n > 0) --n;
        str.resize(n);
        std::string probe = str + "…";
        if (TxtW(f, probe.c_str(), k) <= maxW) return probe;
    }
    return "…";
}
static void FillRow(ImVec2 p, float w, float h) {
    ImGui::GetWindowDrawList()->AddRectFilled(p, ImVec2(p.x + w, p.y + h), th::RowHover);
}
// 可点击的列表行：铺 hover 底 + 返回点击
static bool ClickRow(const char* id, float h, ImVec2& p, float& w) {
    p = ImGui::GetCursorScreenPos();
    w = ImGui::GetContentRegionAvail().x;
    if (ImGui::IsMouseHoveringRect(p, ImVec2(p.x + w, p.y + h))) FillRow(p, w, h);
    ImGui::InvisibleButton(id, ImVec2(w, h));
    return ImGui::IsItemClicked();
}

// ---------------------------------------------------------------- 控件
static bool DrawSwitch(const char* id, bool on, float w = mx::CtlSwitch, float h = 20.f) {
    ImDrawList* dl = ImGui::GetWindowDrawList();
    ImVec2 p = ImGui::GetCursorScreenPos();
    ImGui::InvisibleButton(id, ImVec2(w, h));
    bool hovered = ImGui::IsItemHovered();
    bool clicked = ImGui::IsItemClicked();
    float& t = g_anim[id];
    float target = on ? 1.f : 0.f;
    t += (target - t) * (std::min)(1.f, ImGui::GetIO().DeltaTime * 14.f);
    if (fabsf(t - target) < 0.002f) t = target;

    ImVec4 off = hovered ? ImVec4(0.16f, 0.24f, 0.38f, 1.f) : ImVec4(0.12f, 0.19f, 0.31f, 1.f);
    ImVec4 onc(0.184f, 0.482f, 1.f, 1.f);
    ImVec4 mix(off.x + (onc.x - off.x) * t, off.y + (onc.y - off.y) * t,
               off.z + (onc.z - off.z) * t, 1.f);
    dl->AddRectFilled(p, ImVec2(p.x + w, p.y + h), ImGui::GetColorU32(mix));
    float k = h - 6.f;
    float x = p.x + 3.f + (w - h) * t;
    dl->AddRectFilled(ImVec2(x, p.y + 3.f), ImVec2(x + k, p.y + h - 3.f), th::White);
    return clicked;
}

static bool Btn(const char* label, ImVec2 size, bool primary = false) {
    if (primary) {
        ImGui::PushStyleColor(ImGuiCol_Button, ImVec4(0.184f, 0.482f, 1.f, 1.f));
        ImGui::PushStyleColor(ImGuiCol_ButtonHovered, ImVec4(0.25f, 0.54f, 1.f, 1.f));
        ImGui::PushStyleColor(ImGuiCol_ButtonActive, ImVec4(0.13f, 0.39f, 0.86f, 1.f));
        ImGui::PushStyleColor(ImGuiCol_Text, ImVec4(1, 1, 1, 1));
    } else {
        ImGui::PushStyleColor(ImGuiCol_Button, ImVec4(0.086f, 0.196f, 0.376f, 1.f));
        ImGui::PushStyleColor(ImGuiCol_ButtonHovered, ImVec4(0.133f, 0.286f, 0.518f, 1.f));
        ImGui::PushStyleColor(ImGuiCol_ButtonActive, ImVec4(0.071f, 0.161f, 0.318f, 1.f));
        ImGui::PushStyleColor(ImGuiCol_Text, ImVec4(0.92f, 0.95f, 1.f, 1.f));
    }
    bool r = ImGui::Button(label, size);
    ImGui::PopStyleColor(4);
    return r;
}

// ---------------------------------------------------------------- 动作
static void OpenPrompt(App& a, const Item& it) {
    a.promptItem = &it;
    if (it.ctl == CTL_NUM) {
        a.promptMode = 1;
        snprintf(a.promptBuf, sizeof a.promptBuf, "%d", it.ndef);
    } else {
        a.promptMode = 2;
        std::string cur = a.GetStr(it.name);
        if (cur.empty()) cur = it.tdef;
        snprintf(a.promptBuf, sizeof a.promptBuf, "%s", cur.c_str());
    }
}

static void DoAction(App& a, const Item& it) {
    switch (it.ctl) {
        case CTL_ACTION:
            a.net.cmd(it.name);
            a.Toast(std::string("已发送：") + it.zh);
            break;
        case CTL_CMDPATH:
            a.Raw(it.path);
            a.Toast(std::string("已发送：") + it.zh);
            break;
        case CTL_LOCAL: RunLocal(a, (LocalAct)it.act); break;
        case CTL_SHEET: OpenSheet(a, (SheetKind)it.act); break;
        case CTL_NUM:
        case CTL_TEXT: OpenPrompt(a, it); break;
        default: break;
    }
}

static void ConfirmPrompt(App& a) {
    if (a.promptMode == 3) {
        std::string nm = a.promptBuf;
        while (!nm.empty() && (nm.back() == ' ' || nm.back() == '\t')) nm.pop_back();
        std::string url = "/cmd?name=BoardSave&parts=";
        if (!nm.empty()) url += "&nm=" + urlEncode(nm);
        a.Raw(url);
        a.boardLoaded = false;
        a.lastBoard = 0;
        a.boardStatus = "正在保存…";
        a.promptMode = 0;
        return;
    }
    if (a.promptMode == 1 && a.promptItem) {
        const Item& it = *a.promptItem;
        int v = atoi(a.promptBuf);
        if (v < it.nmin) v = it.nmin;
        if (v > it.nmax) v = it.nmax;
        if (it.apply == NA_ADD_SUN)
            a.Raw("/cmd?name=AddSun&num=" + std::to_string(v));
        else {
            std::string type = std::string(it.name).substr(5);
            a.Raw("/cmd?name=SpawnCurrency&type=" + type + "&num=" + std::to_string(v));
        }
        a.Toast(std::string(it.zh) + "：" + std::to_string(v));
    } else if (a.promptMode == 2 && a.promptItem) {
        a.SetStr(a.promptItem->name, a.promptBuf);
        a.Toast(std::string("已设置：") + a.promptItem->zh);
    }
    a.promptMode = 0;
}

// ---------------------------------------------------------------- 设置行
static void Row(App& a, const Item& it, int idx) {
    ImGui::PushID(idx);
    ImVec2 p = ImGui::GetCursorScreenPos();
    float w = ImGui::GetContentRegionAvail().x;
    const float h = mx::RowH;
    if (ImGui::IsMouseHoveringRect(p, ImVec2(p.x + w, p.y + h))) FillRow(p, w, h);

    float ctlW = mx::CtlBtn;
    if (it.ctl == CTL_SWITCH) ctlW = mx::CtlSwitch;
    else if (it.ctl == CTL_SLIDER) ctlW = mx::CtlSlider;
    else if (it.ctl == CTL_CHOICE) ctlW = mx::CtlCombo;
    float textW = w - mx::PadX * 2.f - ctlW - 14.f;

    std::string t = Clip(Bold(), 0.82f, it.zh, textW);
    std::string d = Clip(ImGui::GetFont(), 0.8f, it.desc, textW);
    Txt(Bold(), ImVec2(p.x + mx::PadX, p.y + 9.f), th::Text, t.c_str(), 0.82f);
    Txt(ImGui::GetFont(), ImVec2(p.x + mx::PadX, p.y + 29.f), th::TextDim, d.c_str(), 0.8f);

    float cy = p.y + h * 0.5f;
    switch (it.ctl) {
        case CTL_SWITCH: {
            bool on = a.GetBool(it.name);
            ImGui::SetCursorScreenPos(ImVec2(p.x + w - mx::PadX - mx::CtlSwitch, cy - 10.f));
            if (DrawSwitch(it.name, on)) a.SetBool(it.name, !on);
            break;
        }
        case CTL_SLIDER: {
            float val = (float)a.GetNum(it.name, it.fmin);
            ImGui::SetCursorScreenPos(ImVec2(p.x + w - mx::PadX - mx::CtlSlider, cy - 11.f));
            ImGui::SetNextItemWidth(mx::CtlSlider);
            char fmt[32];
            snprintf(fmt, sizeof fmt, "%%.1f%s", it.suffix);
            float nv = val;
            if (ImGui::SliderFloat("##s", &nv, it.fmin, it.fmax, fmt)) {
                Val& v = a.settings[it.name];
                v.t = Val::NUM;
                v.n = nv;
            }
            if (ImGui::IsItemDeactivatedAfterEdit()) a.net.setNum(it.name, nv);
            break;
        }
        case CTL_CHOICE: {
            int cur = (int)a.GetNum(it.name, it.opts && it.nopts ? it.opts[0].val : 0);
            const char* curLabel = (it.opts && it.nopts) ? it.opts[0].label : "";
            for (int i = 0; i < it.nopts; ++i)
                if (it.opts[i].val == cur) curLabel = it.opts[i].label;
            ImGui::SetCursorScreenPos(ImVec2(p.x + w - mx::PadX - mx::CtlCombo, cy - 12.f));
            ImGui::SetNextItemWidth(mx::CtlCombo);
            if (ImGui::BeginCombo("##c", curLabel)) {
                for (int i = 0; i < it.nopts; ++i) {
                    bool sel = it.opts[i].val == cur;
                    if (ImGui::Selectable(it.opts[i].label, sel)) a.SetNum(it.name, it.opts[i].val);
                }
                ImGui::EndCombo();
            }
            break;
        }
        default: {
            ImGui::SetCursorScreenPos(ImVec2(p.x + w - mx::PadX - mx::CtlBtn, cy - mx::BtnH * 0.5f));
            ImGui::PushID(it.name);
            if (Btn("执行", ImVec2(mx::CtlBtn, mx::BtnH))) DoAction(a, it);
            ImGui::PopID();
            break;
        }
    }
    ImGui::SetCursorScreenPos(ImVec2(p.x, p.y + h));
    ImGui::Dummy(ImVec2(1.f, 1.f));
    ImGui::PopID();
}

static void QuerySpawn(App& a, bool force) {
    double now = ImGui::GetTime();
    if (!force && now - a.lastSpawnQuery < 1.5) return;
    a.lastSpawnQuery = now;
    a.spawnLoaded = false;
    a.spawnItems.clear();
    a.Raw(a.spawnKind == 1 ? "/packets?type=zombie" : "/packets?type=plant");
}

static void PageSpawn(App& a) {
    if (!a.spawnLoaded) QuerySpawn(a, false);

    ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(6.f, 6.f));
    if (Btn("植物", ImVec2(56, mx::BtnH), a.spawnKind == 0)) {
        a.spawnKind = 0;
        QuerySpawn(a, true);
    }
    ImGui::SameLine();
    if (Btn("僵尸", ImVec2(56, mx::BtnH), a.spawnKind == 1)) {
        a.spawnKind = 1;
        QuerySpawn(a, true);
    }
    ImGui::SameLine(130.f);
    ImGui::SetNextItemWidth(50.f);
    ImGui::InputInt("##row", &a.spawnRow, 0, 0);
    if (a.spawnRow < 1) a.spawnRow = 1;
    if (a.spawnRow > 5) a.spawnRow = 5;
    ImGui::SameLine();
    ImGui::SetNextItemWidth(50.f);
    ImGui::InputInt("##col", &a.spawnCol, 0, 0);
    if (a.spawnCol < 1) a.spawnCol = 1;
    if (a.spawnCol > 9) a.spawnCol = 9;
    ImGui::SameLine();
    if (Btn("刷新", ImVec2(50, mx::BtnH))) QuerySpawn(a, true);
    ImGui::PopStyleVar();

    ImGui::Dummy(ImVec2(0, 8.f));
    if (!a.spawnLoaded || a.spawnItems.empty()) {
        ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "%s",
                           a.spawnLoaded ? "列表为空：确认游戏已进入关卡" : "正在读取列表…（需要游戏已连接）");
        return;
    }
    for (size_t i = 0; i < a.spawnItems.size(); ++i) {
        ImGui::PushID((int)i);
        ImVec2 p;
        float w;
        bool clicked = ClickRow("##it", 36.f, p, w);
        std::string name = Clip(ImGui::GetFont(), 0.82f, a.spawnItems[i].second.c_str(), w - 130.f);
        std::string id = Clip(ImGui::GetFont(), 0.8f, a.spawnItems[i].first.c_str(), 120.f);
        Txt(ImGui::GetFont(), ImVec2(p.x, p.y + 9.f), th::Text, name.c_str(), 0.82f);
        Txt(ImGui::GetFont(), ImVec2(p.x + w - TxtW(ImGui::GetFont(), id.c_str(), 0.8f), p.y + 10.f),
            th::TextDim, id.c_str(), 0.8f);
        if (clicked) {
            a.Raw("/spawn?id=" + urlEncode(a.spawnItems[i].first) + "&row=" + std::to_string(a.spawnRow) +
                  "&col=" + std::to_string(a.spawnCol));
            a.Toast("已刷出：" + a.spawnItems[i].second);
        }
        ImGui::PopID();
    }
}

static void PageLog(App& a) {
    ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(6.f, 6.f));
    if (Btn("清空", ImVec2(60, mx::BtnH))) a.logs.clear();
    ImGui::SameLine();
    ImGui::Checkbox("自动滚动", &a.logAutoScroll);
    ImGui::PopStyleVar();

    ImGui::Dummy(ImVec2(0, 8.f));
    if (a.logs.empty()) {
        ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "还没有记录");
        return;
    }
    for (size_t i = 0; i < a.logs.size(); ++i) {
        auto& r = a.logs[i];
        ImGui::PushID((int)i);
        ImVec2 p = ImGui::GetCursorScreenPos();
        float w = ImGui::GetContentRegionAvail().x;
        std::string body = Clip(ImGui::GetFont(), 0.78f, r.result.c_str(), w - 62.f);
        Txt(ImGui::GetFont(), ImVec2(p.x, p.y + 2.f), th::TextDim, r.time.c_str(), 0.78f);
        Txt(ImGui::GetFont(), ImVec2(p.x + 62.f, p.y + 2.f),
            r.err ? IM_COL32(255, 118, 118, 255) : IM_COL32(198, 210, 226, 255), body.c_str(), 0.78f);
        ImGui::InvisibleButton("##l", ImVec2(w, 20.f));
        if (ImGui::IsItemHovered()) ImGui::SetTooltip("%s\n%s", r.path.c_str(), r.result.c_str());
        ImGui::PopID();
    }
    if (a.logAutoScroll && ImGui::GetScrollY() >= ImGui::GetScrollMaxY() - 40) ImGui::SetScrollHereY(1.f);
}

static void PageBoard(App& a) {
    if (!a.boardLoaded && ImGui::GetTime() - a.lastBoard > 1.5) {
        a.lastBoard = ImGui::GetTime();
        a.Raw("/cmd?name=BoardList");
    }
    ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(6.f, 6.f));
    if (Btn("刷新列表", ImVec2(84, mx::BtnH))) {
        a.boardLoaded = false;
        a.lastBoard = 0;
    }
    ImGui::SameLine();
    if (Btn("保存当前战场", ImVec2(116, mx::BtnH), true)) {
        a.promptMode = 3;
        a.promptBuf[0] = 0;
    }
    ImGui::PopStyleVar();

    if (!a.boardStatus.empty()) {
        ImGui::Dummy(ImVec2(0, 6.f));
        ImGui::TextColored(ImVec4(0.60f, 0.72f, 0.90f, 1), "%s", a.boardStatus.c_str());
    }
    ImGui::Dummy(ImVec2(0, 8.f));
    if (!a.boardLoaded || a.boards.empty()) {
        ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "%s",
                           a.boardLoaded ? "还没有保存过阵型" : "正在读取阵型列表…");
        return;
    }
    for (size_t i = 0; i < a.boards.size(); ++i) {
        auto& b = a.boards[i];
        ImGui::PushID((int)i);
        ImVec2 p = ImGui::GetCursorScreenPos();
        float w = ImGui::GetContentRegionAvail().x;
        if (ImGui::IsMouseHoveringRect(p, ImVec2(p.x + w, p.y + 52.f))) FillRow(p, w, 52.f);

        std::string nm = Clip(Bold(), 0.82f, b.name.empty() ? b.file.c_str() : b.name.c_str(), w - 176.f);
        char meta[128];
        snprintf(meta, sizeof meta, "植物 %d · 僵尸 %d · %s", b.plants, b.zombies, b.time.c_str());
        std::string mt = Clip(ImGui::GetFont(), 0.76f, meta, w - 176.f);
        Txt(Bold(), ImVec2(p.x, p.y + 8.f), th::Text, nm.c_str(), 0.82f);
        Txt(ImGui::GetFont(), ImVec2(p.x, p.y + 28.f), th::TextDim, mt.c_str(), 0.76f);

        ImGui::SetCursorScreenPos(ImVec2(p.x + w - 164.f, p.y + 13.f));
        if (Btn("加载", ImVec2(52, 26))) a.Raw("/cmd?name=BoardLoad&file=" + urlEncode(b.file) + "&parts=");
        ImGui::SameLine(0.f, 4.f);
        if (Btn("导出", ImVec2(52, 26))) a.Raw("/cmd?name=BoardExport&file=" + urlEncode(b.file));
        ImGui::SameLine(0.f, 4.f);
        if (Btn("删除", ImVec2(52, 26))) a.Raw("/cmd?name=BoardDelete&file=" + urlEncode(b.file));

        ImGui::SetCursorScreenPos(ImVec2(p.x, p.y + 52.f));
        ImGui::Dummy(ImVec2(1.f, 1.f));
        ImGui::PopID();
    }
}

// ---------------------------------------------------------------- 二级面板
static bool MatchFilter(const std::string& text) {
    if (!g.search[0]) return true;
    std::string hay = text, needle = g.search;
    for (auto& c : hay) c = (char)tolower((unsigned char)c);
    for (auto& c : needle) c = (char)tolower((unsigned char)c);
    return hay.find(needle) != std::string::npos;
}

static const char* SheetTitle(int k) {
    switch (k) {
        case SK_GLOBAL_BULLET: return "自定义子弹";
        case SK_PLANT_BULLET: return "植物子弹（全部）";
        case SK_ZOMBIE_BULLET: return "僵尸子弹（全部）";
        case SK_TRICKPOOL: return "选择目标卡池";
        case SK_SLOT_POOL: return "选择出货物品";
        case SK_GARDEN_CATALOG: return "图鉴刷植物";
        case SK_CUSTOM_PLANT: return "自定义植物";
        case SK_ENTITY: return "实体属性表";
        case SK_NET: return "联机房间";
        case SK_CMD: return "批量指令";
        case SK_SAVE: return "备份管理";
        case SK_MODS: return "导入 MOD 包";
        default: return "";
    }
}

static void SheetPicker(App& a) {
    ImGui::SetNextItemWidth(-1);
    ImGui::InputTextWithHint("##search", "搜索…", a.search, sizeof a.search);
    ImGui::Dummy(ImVec2(0, 8.f));

    int shown = 0;
    ImGui::BeginChild("##list", ImVec2(0, -46.f), false);
    for (size_t i = 0; i < a.rows.size(); ++i) {
        const std::string& key = a.rows[i].first;
        const std::string& name = a.rows[i].second;
        if (!MatchFilter(name + " " + key)) continue;
        ++shown;
        ImGui::PushID((int)i);
        ImVec2 p;
        float w;
        bool clicked = ClickRow("##row", 32.f, p, w);
        if ((a.sheet == (int)SK_TRICKPOOL || a.sheet == (int)SK_SLOT_POOL) && i < a.checked.size() && a.checked[i])
            ImGui::GetWindowDrawList()->AddRectFilled(p, ImVec2(p.x + 3.f, p.y + 32.f), th::Blue);

        std::string meta = (i < a.rowMeta.size()) ? a.rowMeta[i] : "";
        float metaW = meta.empty() ? 0.f : TxtW(ImGui::GetFont(), meta.c_str(), 0.76f) + 12.f;
        std::string shownText = Clip(ImGui::GetFont(), 0.82f, name.c_str(), w - 34.f - metaW);
        Txt(ImGui::GetFont(), ImVec2(p.x + 10.f, p.y + 7.f), th::Text, shownText.c_str(), 0.82f);
        if (metaW > 0.f)
            Txt(ImGui::GetFont(), ImVec2(p.x + w - metaW, p.y + 8.f), th::TextDim, meta.c_str(), 0.76f);

        if (clicked) {
            if (a.sheet == (int)SK_TRICKPOOL || a.sheet == (int)SK_SLOT_POOL) {
                if (i < a.checked.size()) a.checked[i] = !a.checked[i];
            } else if (a.sheet == (int)SK_GLOBAL_BULLET) {
                a.net.setStr("BulletType", key);
                a.Toast(key.empty() ? "已清除自定义子弹" : ("自定义子弹 → " + key));
                a.sheet = -1;
            } else if (a.sheet == (int)SK_PLANT_BULLET || a.sheet == (int)SK_ZOMBIE_BULLET) {
                a.pendingBullet = true;
                a.pendingBulletType = key;
                a.pendingBulletZombie = (a.sheet == (int)SK_ZOMBIE_BULLET) ? 1 : 0;
                a.sheetStatus = "正在逐卡应用…";
                a.Raw(a.pendingBulletZombie ? "/packets?type=zombie" : "/packets?type=plant");
            } else if (a.sheet == (int)SK_GARDEN_CATALOG) {
                a.Raw("/cmd?name=GardenSpawn&id=" + urlEncode(key) + "&count=1");
                a.sheetStatus = "已刷出 " + name;
            } else if (a.sheet == (int)SK_CUSTOM_PLANT) {
                a.Raw("/cmd?name=CustomPlantSpawn&name=" + urlEncode(key) + "&row=1&col=1");
                a.sheetStatus = "已种植 " + name;
            }
        }
        ImGui::PopID();
    }
    if (shown == 0)
        ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "%s", a.rows.empty() ? "正在读取…" : "没有匹配项");
    ImGui::EndChild();

    ImGui::Dummy(ImVec2(0, 6.f));
    if (!a.sheetStatus.empty()) {
        ImGui::TextColored(ImVec4(0.62f, 0.72f, 0.88f, 1), "%s", a.sheetStatus.c_str());
        ImGui::SameLine(0.f, 12.f);
    }
    if (a.sheet == (int)SK_SLOT_POOL) {
        if (Btn("应用出货池", ImVec2(110, 30), true)) {
            std::string joined;
            int n = 0;
            for (size_t i = 0; i < a.checked.size() && i < a.rows.size(); ++i) {
                if (!a.checked[i]) continue;
                if (n++) joined += ",";
                joined += a.rows[i].first + "@1";
            }
            if (n == 0) {
                a.Toast("出货池为空，未保存");
            } else {
                a.Raw("/cmd?name=SlotPool&v=" + urlEncode(joined));
                a.Raw("/set?name=SlotMode&val=2");
                a.Toast("出货池已保存 " + std::to_string(n) + " 项");
                a.sheet = -1;
            }
        }
        ImGui::SameLine(0.f, 8.f);
    }
    if (a.sheet == (int)SK_TRICKPOOL) {
        if (Btn("应用卡池", ImVec2(96, 30), true)) {
            std::vector<std::string> ids;
            for (size_t i = 0; i < a.checked.size() && i < a.rows.size(); ++i)
                if (a.checked[i]) ids.push_back(a.rows[i].first);
            if (ids.empty()) {
                a.Toast("卡池为空，没有保存");
            } else {
                std::string joined;
                for (size_t i = 0; i < ids.size(); ++i) {
                    if (i) joined += ",";
                    joined += ids[i];
                }
                std::string path = "D:\\杂交版关卡\\mod\\trickpool.txt";
                bool wrote = false;
                FILE* f = fopen(path.c_str(), "wb");
                if (f) {
                    fwrite(joined.data(), 1, joined.size(), f);
                    fclose(f);
                    wrote = true;
                }
                if (wrote) a.net.setStr("TrickReload", "1");
                else a.net.setStr("TrickPool", joined);
                a.Toast("目标卡池已保存 " + std::to_string(ids.size()) + " 张");
                a.sheet = -1;
            }
        }
        ImGui::SameLine(0.f, 8.f);
    }
    if (Btn("关闭", ImVec2(80, 30))) a.sheet = -1;
}

static void SheetEntity(App& a) {
    const char* cur = (a.selKind >= 0 && a.selKind < (int)a.kinds.size()) ? a.kinds[a.selKind].second.c_str()
                                                                         : "选择类型…";
    ImGui::SetNextItemWidth(-1);
    if (ImGui::BeginCombo("##kind", cur)) {
        for (size_t i = 0; i < a.kinds.size(); ++i) {
            bool sel = (int)i == a.selKind;
            if (ImGui::Selectable(a.kinds[i].second.c_str(), sel)) {
                a.selKind = (int)i;
                a.Raw("/cfgprops?id=" + urlEncode(a.kinds[i].first));
                a.entityStatus = "正在读取字段…";
            }
        }
        ImGui::EndCombo();
    }
    if (!a.entityStatus.empty()) {
        ImGui::Dummy(ImVec2(0, 6.f));
        ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "%s", a.entityStatus.c_str());
    }
    ImGui::Dummy(ImVec2(0, 6.f));
    ImGui::BeginChild("##props", ImVec2(0, 0), false);
    for (size_t i = 0; i < a.props.size(); ++i) {
        auto& pr = a.props[i];
        ImGui::PushID((int)i);
        ImGui::TextColored(ImVec4(0.68f, 0.77f, 0.90f, 1), "%s", pr.f.c_str());
        ImGui::SetNextItemWidth(-70.f);
        ImGui::InputText("##v", pr.buf, sizeof pr.buf);
        ImGui::SameLine(0.f, 6.f);
        if (Btn("应用", ImVec2(62, 26))) {
            if (a.selKind >= 0 && a.selKind < (int)a.kinds.size()) {
                std::string id = a.kinds[a.selKind].first;
                a.Raw("/cfgset?id=" + urlEncode(id) + "&f=" + urlEncode(pr.f) + "&v=" + urlEncode(pr.buf));
                pr.val = pr.buf;
            }
        }
        ImGui::Dummy(ImVec2(0, 4.f));
        ImGui::PopID();
    }
    if (a.props.empty())
        ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "先选一个类型");
    ImGui::EndChild();
}

static void SheetNet(App& a) {
    ImGui::TextWrapped("%s", a.netStatus.empty() ? "（未取到联机状态）" : a.netStatus.c_str());
    ImGui::Dummy(ImVec2(0, 8.f));

    ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(6.f, 6.f));
    ImGui::SetNextItemWidth(92.f);
    ImGui::InputTextWithHint("##nick", "昵称", a.nick, sizeof a.nick);
    ImGui::SameLine();
    if (Btn("刷新", ImVec2(54, mx::BtnH))) a.Raw("/cmd?name=NetRooms");
    ImGui::SameLine();
    if (Btn("开大厅", ImVec2(62, mx::BtnH))) a.Raw("/cmd?name=NetLobby");
    ImGui::SameLine();
    if (Btn("创建", ImVec2(54, mx::BtnH), true)) a.Raw("/cmd?name=NetCreate&nick=" + urlEncode(a.nick));
    ImGui::SameLine();
    if (Btn("离开", ImVec2(54, mx::BtnH))) a.Raw("/cmd?name=NetLeave");
    ImGui::PopStyleVar();

    ImGui::Dummy(ImVec2(0, 8.f));
    ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "大厅房间");
    ImGui::BeginChild("##rooms", ImVec2(0, 0), false);
    for (size_t i = 0; i < a.rooms.size(); ++i) {
        auto& r = a.rooms[i];
        ImGui::PushID((int)i);
        ImVec2 p = ImGui::GetCursorScreenPos();
        float w = ImGui::GetContentRegionAvail().x;
        if (ImGui::IsMouseHoveringRect(p, ImVec2(p.x + w, p.y + 46.f))) FillRow(p, w, 46.f);

        char meta[192];
        snprintf(meta, sizeof meta, "%d/%d · %s%s · 房主 %s", r.players, r.maxp,
                 r.started ? "已开始" : "等待中", r.needPass ? " · 需口令" : "", r.host.c_str());
        std::string mt = Clip(ImGui::GetFont(), 0.76f, meta, w - 76.f);
        Txt(Bold(), ImVec2(p.x, p.y + 7.f), th::Text, r.code.c_str(), 0.82f);
        Txt(ImGui::GetFont(), ImVec2(p.x, p.y + 26.f), th::TextDim, mt.c_str(), 0.76f);

        ImGui::SetCursorScreenPos(ImVec2(p.x + w - 62.f, p.y + 10.f));
        if (Btn("加入", ImVec2(56, 26)))
            a.Raw("/cmd?name=NetJoin&code=" + urlEncode(r.code) + "&nick=" + urlEncode(a.nick));
        ImGui::SetCursorScreenPos(ImVec2(p.x, p.y + 46.f));
        ImGui::Dummy(ImVec2(1.f, 1.f));
        ImGui::PopID();
    }
    if (a.rooms.empty())
        ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "没有房间（需要先开大厅）");
    ImGui::EndChild();
}

static void SheetCmd(App& a) {
    ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "一行一条：/cmd?name=… 或 /set?name=…&val=…；# 开头为注释");
    ImGui::Dummy(ImVec2(0, 6.f));
    ImGui::InputTextMultiline("##cmds", a.cmdText, sizeof a.cmdText, ImVec2(-1, -44.f));
    if (Btn("运行", ImVec2(92, 30), true)) {
        int n = 0;
        std::string s = a.cmdText;
        size_t pos = 0;
        while (pos < s.size()) {
            size_t e = s.find('\n', pos);
            std::string line = s.substr(pos, e == std::string::npos ? std::string::npos : e - pos);
            pos = (e == std::string::npos) ? s.size() : e + 1;
            while (!line.empty() && (line.back() == '\r' || line.back() == ' ')) line.pop_back();
            size_t st = line.find_first_not_of(' ');
            if (st == std::string::npos || line[st] == '#') continue;
            line = line.substr(st);
            if (line[0] != '/') line = "/cmd?name=" + line;
            a.Raw(line);
            ++n;
        }
        a.Toast("已发送 " + std::to_string(n) + " 条指令");
    }
    ImGui::SameLine(0.f, 8.f);
    if (Btn("关闭", ImVec2(80, 30))) a.sheet = -1;
}

static void SheetSave(App& a) {
    ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(6.f, 6.f));
    if (Btn("立即备份", ImVec2(88, mx::BtnH), true)) {
        a.Toast(BackupSave());
        RefreshBackups(a);
    }
    ImGui::SameLine();
    if (Btn("刷新", ImVec2(60, mx::BtnH))) RefreshBackups(a);
    ImGui::PopStyleVar();
    ImGui::Dummy(ImVec2(0, 8.f));
    ImGui::BeginChild("##baks", ImVec2(0, 0), false);
    for (size_t i = 0; i < a.backups.size(); ++i) {
        ImGui::PushID((int)i);
        ImVec2 p = ImGui::GetCursorScreenPos();
        float w = ImGui::GetContentRegionAvail().x;
        if (ImGui::IsMouseHoveringRect(p, ImVec2(p.x + w, p.y + 38.f))) FillRow(p, w, 38.f);
        std::string label = Clip(ImGui::GetFont(), 0.78f, a.backups[i].second.c_str(), w - 140.f);
        Txt(ImGui::GetFont(), ImVec2(p.x, p.y + 10.f), th::Text, label.c_str(), 0.78f);
        ImGui::SetCursorScreenPos(ImVec2(p.x + w - 136.f, p.y + 6.f));
        if (Btn("恢复", ImVec2(60, 26))) {
            a.Toast(RestoreFile(a.backups[i].first));
            RefreshBackups(a);
        }
        ImGui::SameLine(0.f, 6.f);
        if (Btn("删除", ImVec2(60, 26))) {
            DeleteFileW(Widen(a.backups[i].first).c_str());
            a.Toast("已删除备份");
            RefreshBackups(a);
        }
        ImGui::SetCursorScreenPos(ImVec2(p.x, p.y + 38.f));
        ImGui::Dummy(ImVec2(1.f, 1.f));
        ImGui::PopID();
    }
    if (a.backups.empty()) ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "还没有备份");
    ImGui::EndChild();
}

static void SheetMods(App& a) {
    ImGui::TextColored(ImVec4(0.57f, 0.64f, 0.73f, 1), "把 MOD 包 zip 解到游戏 mod 目录");
    ImGui::Dummy(ImVec2(0, 8.f));
    ImGui::SetNextItemWidth(-94.f);
    ImGui::InputText("##zip", a.zipPath, sizeof a.zipPath);
    ImGui::SameLine(0.f, 6.f);
    if (Btn("选择…", ImVec2(88, mx::BtnH))) {
        wchar_t buf[MAX_PATH * 2] = {};
        OPENFILENAMEW ofn{};
        ofn.lStructSize = sizeof ofn;
        ofn.lpstrFilter = L"MOD 包 (*.zip)\0*.zip\0所有文件\0*.*\0";
        ofn.lpstrFile = buf;
        ofn.nMaxFile = MAX_PATH * 2;
        ofn.Flags = OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST;
        if (GetOpenFileNameW(&ofn)) {
            std::string p = Utf8(buf);
            snprintf(a.zipPath, sizeof a.zipPath, "%s", p.c_str());
            if (!a.destDir[0]) {
                std::string d = ExeDir() + "\\mod";
                snprintf(a.destDir, sizeof a.destDir, "%s", d.c_str());
            }
        }
    }
    ImGui::Dummy(ImVec2(0, 8.f));
    ImGui::SetNextItemWidth(-1);
    ImGui::InputText("##dest", a.destDir, sizeof a.destDir);
    ImGui::Dummy(ImVec2(0, 10.f));
    if (Btn("开始导入", ImVec2(100, 30), true)) {
        if (!a.zipPath[0]) {
            a.Toast("先选一个 zip 包");
        } else {
            std::string zip = a.zipPath, dest = a.destDir;
            MakeDirs(dest);
            std::string cmd = "powershell -NoProfile -ExecutionPolicy Bypass -Command \"Expand-Archive -LiteralPath '" +
                              zip + "' -DestinationPath '" + dest + "' -Force\"";
            STARTUPINFOW si{};
            si.cb = sizeof si;
            si.dwFlags = STARTF_USESHOWWINDOW;
            si.wShowWindow = SW_HIDE;
            PROCESS_INFORMATION pi{};
            std::wstring wcmd = Widen(cmd);
            if (CreateProcessW(nullptr, &wcmd[0], nullptr, nullptr, FALSE, CREATE_NO_WINDOW, nullptr, nullptr, &si, &pi)) {
                WaitForSingleObject(pi.hProcess, 60000);
                CloseHandle(pi.hThread);
                CloseHandle(pi.hProcess);
                a.Toast("已导入到 " + dest);
                a.Raw("/cmd?name=ForceRefreshRoleCache");
            } else {
                a.Toast("调用解压失败");
            }
        }
    }
    ImGui::SameLine(0.f, 8.f);
    if (Btn("关闭", ImVec2(80, 30))) a.sheet = -1;
}

static void DrawSheet(App& a) {
    if (a.sheet < 0) return;
    ImGuiViewport* vp = ImGui::GetMainViewport();
    ImGui::SetNextWindowPos(vp->WorkPos, ImGuiCond_Always);
    ImGui::SetNextWindowSize(vp->WorkSize, ImGuiCond_Always);
    ImGui::PushStyleColor(ImGuiCol_WindowBg, ImVec4(0.059f, 0.129f, 0.239f, 1.f));
    ImGui::PushStyleColor(ImGuiCol_TitleBg, ImVec4(0.161f, 0.361f, 0.588f, 1.f));
    ImGui::PushStyleColor(ImGuiCol_TitleBgActive, ImVec4(0.220f, 0.447f, 0.698f, 1.f));
    ImGui::PushStyleColor(ImGuiCol_TitleBgCollapsed, ImVec4(0.161f, 0.361f, 0.588f, 1.f));
    ImGui::PushStyleVar(ImGuiStyleVar_WindowBorderSize, 0.f);
    ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(14.f, 12.f));
    bool open = true;
    ImGui::Begin(SheetTitle(a.sheet), &open,
                 ImGuiWindowFlags_NoCollapse | ImGuiWindowFlags_NoResize |
                     ImGuiWindowFlags_NoMove | ImGuiWindowFlags_NoSavedSettings);
    switch (a.sheet) {
        case SK_ENTITY: SheetEntity(a); break;
        case SK_NET: SheetNet(a); break;
        case SK_CMD: SheetCmd(a); break;
        case SK_SAVE: SheetSave(a); break;
        case SK_MODS: SheetMods(a); break;
        default: SheetPicker(a); break;
    }
    ImGui::End();
    ImGui::PopStyleVar(2);
    ImGui::PopStyleColor(4);
    if (!open) a.sheet = -1;
}

// ---------------------------------------------------------------- 弹窗 / 提示
static void DrawPrompt(App& a) {
    if (!a.promptMode) return;
    const char* title = a.promptMode == 1 ? "输入数值" : (a.promptMode == 2 ? "输入内容" : "保存阵型");
    if (!ImGui::IsPopupOpen(title)) ImGui::OpenPopup(title);
    ImGuiViewport* vp = ImGui::GetMainViewport();
    float pw = (std::min)(vp->WorkSize.x - 60.f, 360.f);
    ImGui::SetNextWindowSize(ImVec2(pw, 0.f), ImGuiCond_Always);
    ImGui::PushStyleColor(ImGuiCol_WindowBg, ImVec4(0.059f, 0.129f, 0.239f, 1.f));
    ImGui::PushStyleColor(ImGuiCol_TitleBg, ImVec4(0.161f, 0.361f, 0.588f, 1.f));
    ImGui::PushStyleColor(ImGuiCol_TitleBgActive, ImVec4(0.220f, 0.447f, 0.698f, 1.f));
    if (ImGui::BeginPopupModal(title, nullptr, ImGuiWindowFlags_NoSavedSettings)) {
        if (a.promptMode != 3 && a.promptItem) ImGui::TextUnformatted(a.promptItem->zh);
        if (a.promptMode == 3)
            ImGui::TextColored(ImVec4(0.66f, 0.76f, 0.90f, 1), "留空 = 按时间自动命名");
        if (a.promptMode != 1 && a.promptItem && a.promptItem->nhint[0])
            ImGui::TextColored(ImVec4(0.66f, 0.76f, 0.90f, 1), "%s", a.promptItem->nhint);
        ImGui::SetNextItemWidth(-1);
        bool enter = ImGui::InputText("##p", a.promptBuf, sizeof a.promptBuf,
                                      ImGuiInputTextFlags_EnterReturnsTrue | ImGuiInputTextFlags_AutoSelectAll);
        ImGui::Dummy(ImVec2(0, 8.f));
        if (Btn("确定", ImVec2(88, 30), true) || enter) {
            ConfirmPrompt(a);
            ImGui::CloseCurrentPopup();
        }
        ImGui::SameLine(0.f, 8.f);
        if (Btn("取消", ImVec2(72, 30))) {
            a.promptMode = 0;
            ImGui::CloseCurrentPopup();
        }
        if (a.promptMode == 0) ImGui::CloseCurrentPopup();
        ImGui::EndPopup();
    } else if (a.promptMode) {
        a.promptMode = 0;
    }
    ImGui::PopStyleColor(3);
}

static void DrawToast(App& a) {
    double age = ImGui::GetTime() - a.toastAt;
    if (a.toast.empty() || age > 2.6 || age < 0) return;
    float alpha = 1.f;
    if (age < 0.15) alpha = (float)(age / 0.15);
    else if (age > 2.2) alpha = (float)((2.6 - age) / 0.4);
    ImVec2 ds = ImGui::GetIO().DisplaySize;
    ImVec2 ts = ImGui::CalcTextSize(a.toast.c_str());
    ImDrawList* dl = ImGui::GetForegroundDrawList();
    ImVec2 p(ds.x * 0.5f - ts.x * 0.5f - 16.f, ds.y - 56.f);
    dl->AddRectFilled(p, ImVec2(p.x + ts.x + 32.f, p.y + 32.f), IM_COL32(41, 92, 150, (int)(243 * alpha)));
    dl->AddText(ImVec2(p.x + 16.f, p.y + 8.f), IM_COL32(255, 255, 255, (int)(255 * alpha)), a.toast.c_str());
}

// ---------------------------------------------------------------- 外壳
// 竖长条：顶部蓝色横幅（拖动 / 最小化 / 隐藏 / 关闭）
// 下方粉色分类条紧挨排列，展开区固定高度、超出滚动。
static HWND g_hwnd = nullptr;
static bool g_winHidden = false;

struct CatAnim { float h = 0.f; };
static std::unordered_map<std::string, CatAnim> g_catAnim;

static void OpenCategory(App& a, const char* key) {
    for (size_t i = 0; i < a.pages.size(); ++i) {
        if (a.pages[i].key == key) {
            a.openCat[key] = true;
            a.page = (int)i;
            a.spawnLoaded = false;
            a.boardLoaded = false;
            a.lastBoard = 0;
            break;
        }
    }
}

// 方形图标按钮：hover 铺白块，不画圆
static bool HeaderIcon(const char* id, float x, float y, int kind) {
    ImGui::SetCursorScreenPos(ImVec2(x, y));
    ImGui::InvisibleButton(id, ImVec2(28.f, 28.f));
    bool clicked = ImGui::IsItemClicked();
    ImDrawList* dl = ImGui::GetWindowDrawList();
    if (ImGui::IsItemHovered())
        dl->AddRectFilled(ImVec2(x, y), ImVec2(x + 28.f, y + 28.f), IM_COL32(255, 255, 255, 40));
    float cx = x + 14.f, cy = y + 14.f;
    ImU32 col = IM_COL32(255, 255, 255, 235);
    if (kind == 0) {                       // 最小化
        dl->AddLine(ImVec2(cx - 5.f, cy), ImVec2(cx + 5.f, cy), col, 1.6f);
    } else if (kind == 1) {                // 隐藏（Shift 显隐）
        dl->AddLine(ImVec2(cx - 6.f, cy - 4.f), ImVec2(cx, cy + 2.f), col, 1.6f);
        dl->AddLine(ImVec2(cx, cy + 2.f), ImVec2(cx + 6.f, cy - 4.f), col, 1.6f);
        dl->AddLine(ImVec2(cx - 6.f, cy + 7.f), ImVec2(cx + 6.f, cy + 7.f), col, 1.6f);
    } else {                               // 关闭
        dl->AddLine(ImVec2(cx - 5.f, cy - 5.f), ImVec2(cx + 5.f, cy + 5.f), col, 1.6f);
        dl->AddLine(ImVec2(cx + 5.f, cy - 5.f), ImVec2(cx - 5.f, cy + 5.f), col, 1.6f);
    }
    return clicked;
}

static void DrawTopBar(App& a) {
    ImDrawList* dl = ImGui::GetWindowDrawList();
    ImVec2 p = ImGui::GetCursorScreenPos();
    float w = ImGui::GetContentRegionAvail().x;
    const float H = mx::HeaderH;
    dl->AddRectFilled(p, ImVec2(p.x + w, p.y + H), th::Header);

    // 拖动区（右侧留出三个按钮）
    // 不用 WM_NCLBUTTONDOWN 让系统接管：系统模态移动循环会吞掉 WM_LBUTTONUP，
    // ImGui 会一直以为左键按着 → 拖完之后点什么都点不动。这里自己算偏移移动。
    static bool dragActive = false;
    static ImVec2 dragOff(0.f, 0.f);
    ImGui::SetCursorScreenPos(p);
    ImGui::InvisibleButton("##dragbar", ImVec2(w - 96.f, H));
    if (ImGui::IsItemActivated()) {
        POINT cur{};
        RECT wr{};
        GetCursorPos(&cur);
        GetWindowRect(g_hwnd, &wr);
        dragOff = ImVec2((float)(cur.x - wr.left), (float)(cur.y - wr.top));
        dragActive = true;
        SetCapture(g_hwnd);   // 保证窗口外松手也能收到
    }
    if (dragActive) {
        if (GetAsyncKeyState(VK_LBUTTON) & 0x8000) {
            POINT cur{};
            GetCursorPos(&cur);
            SetWindowPos(g_hwnd, HWND_TOPMOST, cur.x - (int)dragOff.x, cur.y - (int)dragOff.y, 0, 0,
                         SWP_NOSIZE | SWP_NOACTIVATE);
        } else {
            dragActive = false;
            ReleaseCapture();
        }
    }

    Txt(Bold(), ImVec2(p.x + mx::PadX, p.y + 8.f), th::White, "杂交版外置修改器");
    dl->AddRectFilled(ImVec2(p.x + mx::PadX, p.y + 37.f), ImVec2(p.x + mx::PadX + 8.f, p.y + 45.f),
                      a.online ? th::Green : th::Grey);
    Txt(ImGui::GetFont(), ImVec2(p.x + mx::PadX + 14.f, p.y + 34.f), th::White70,
        a.online ? "已连接游戏" : "未连接游戏", 0.78f);

    char ver[64];
    snprintf(ver, sizeof ver, "v%s", APP_VERSION);
    float vw = TxtW(ImGui::GetFont(), ver, 0.78f);
    Txt(ImGui::GetFont(), ImVec2(p.x + w - 104.f - vw, p.y + 34.f), th::White45, ver, 0.78f);

    float by = p.y + (H - 28.f) * 0.5f;
    if (HeaderIcon("##btnmin", p.x + w - 92.f, by, 0)) ShowWindow(g_hwnd, SW_MINIMIZE);
    if (HeaderIcon("##btnhide", p.x + w - 62.f, by, 1)) {
        g_winHidden = true;
        ShowWindow(g_hwnd, SW_HIDE);
    }
    if (HeaderIcon("##btnclose", p.x + w - 32.f, by, 2)) PostQuitMessage(0);

    ImGui::SetCursorScreenPos(ImVec2(p.x, p.y + H));
    ImGui::Dummy(ImVec2(1.f, 1.f));
}

static float CategoryBodyHeight(Page& pg) {
    if (pg.kind == PK_ROWS) return pg.items.size() * mx::RowH + 16.f;
    return mx::CatCap;
}

static void DrawCategoryBody(App& a, Page& pg) {
    switch (pg.kind) {
        case PK_ROWS:
            for (size_t i = 0; i < pg.items.size(); ++i) Row(a, pg.items[i], (int)i);
            break;
        case PK_LOG: PageLog(a); break;
        case PK_SPAWN: PageSpawn(a); break;
        default: PageBoard(a); break;
    }
}

static void DrawCategory(App& a, Page& pg, int idx) {
    ImGui::PushID(idx);
    bool& open = a.openCat[pg.key];
    float full = CategoryBodyHeight(pg);
    float target = open ? (std::min)(full, mx::CatCap) : 0.f;

    CatAnim& an = g_catAnim[pg.key];
    an.h += (target - an.h) * (std::min)(1.f, ImGui::GetIO().DeltaTime * 16.f);
    if (fabsf(an.h - target) < 0.8f) an.h = target;

    ImDrawList* dl = ImGui::GetWindowDrawList();
    ImVec2 p = ImGui::GetCursorScreenPos();
    float w = ImGui::GetContentRegionAvail().x;
    bool hov = ImGui::IsMouseHoveringRect(p, ImVec2(p.x + w, p.y + mx::CatH));
    dl->AddRectFilled(p, ImVec2(p.x + w, p.y + mx::CatH),
                      hov ? th::CatHover : (open ? th::Cat : th::CatIdle));

    ImGui::SetCursorScreenPos(p);
    ImGui::InvisibleButton("##head", ImVec2(w, mx::CatH));
    if (ImGui::IsItemClicked()) {
        open = !open;
        if (open) {
            a.page = idx;
            a.spawnLoaded = false;
            a.boardLoaded = false;
            a.lastBoard = 0;
        }
    }

    Txt(Bold(), ImVec2(p.x + mx::PadX, p.y + 12.f), th::White, pg.title.c_str());
    float cy = p.y + mx::CatH * 0.5f;
    if (!pg.items.empty()) {
        std::string cnt = std::to_string(pg.items.size());
        Txt(ImGui::GetFont(), ImVec2(p.x + w - 40.f - TxtW(ImGui::GetFont(), cnt.c_str()), p.y + 13.f),
            th::White70, cnt.c_str());
    }
    float ax = p.x + w - 20.f;
    ImU32 ac = IM_COL32(255, 255, 255, 235);
    if (open) {
        dl->AddLine(ImVec2(ax - 5.f, cy + 3.f), ImVec2(ax, cy - 3.f), ac, 1.8f);
        dl->AddLine(ImVec2(ax, cy - 3.f), ImVec2(ax + 5.f, cy + 3.f), ac, 1.8f);
    } else {
        dl->AddLine(ImVec2(ax - 5.f, cy - 3.f), ImVec2(ax, cy + 3.f), ac, 1.8f);
        dl->AddLine(ImVec2(ax, cy + 3.f), ImVec2(ax + 5.f, cy - 3.f), ac, 1.8f);
    }

    float bottom = p.y + mx::CatH;
    if (an.h > 1.f) {
        ImGui::SetCursorScreenPos(ImVec2(p.x, bottom));
        ImGui::PushStyleColor(ImGuiCol_ChildBg, ImVec4(0.059f, 0.129f, 0.239f, 1.f));
        ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(mx::PadX, 8.f));
        ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(0.f, 0.f));
        ImGui::BeginChild("##c", ImVec2(w, an.h), false);
        ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(6.f, 6.f));
        DrawCategoryBody(a, pg);
        ImGui::PopStyleVar();
        ImGui::EndChild();
        ImGui::PopStyleVar(2);
        ImGui::PopStyleColor();
        bottom += an.h;
    }

    ImGui::SetCursorScreenPos(ImVec2(p.x, bottom));
    ImGui::Dummy(ImVec2(1.f, 1.f));
    ImGui::PopID();
}

static void BuildUI(App& a) {
    ImGuiViewport* vp = ImGui::GetMainViewport();
    ImGui::SetNextWindowPos(vp->WorkPos);
    ImGui::SetNextWindowSize(vp->WorkSize);
    ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(0, 0));
    ImGui::Begin("##root", nullptr,
                 ImGuiWindowFlags_NoTitleBar | ImGuiWindowFlags_NoResize | ImGuiWindowFlags_NoMove |
                     ImGuiWindowFlags_NoCollapse | ImGuiWindowFlags_NoBringToFrontOnFocus |
                     ImGuiWindowFlags_NoScrollbar | ImGuiWindowFlags_NoSavedSettings);
    DrawTopBar(a);

    ImGui::PushStyleColor(ImGuiCol_ChildBg, ImVec4(0.031f, 0.063f, 0.118f, 1.f));
    ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(0.f, 0.f));
    ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(0.f, 0.f));
    ImGui::BeginChild("##body", ImVec2(0, 0), false);
    for (size_t i = 0; i < a.pages.size(); ++i) DrawCategory(a, a.pages[i], (int)i);
    ImGui::Dummy(ImVec2(0, 10.f));
    ImGui::SetCursorPosX(mx::PadX);
    ImGui::TextColored(ImVec4(0.45f, 0.54f, 0.68f, 1), "Shift 键：隐藏 / 显示窗口");
    ImGui::Dummy(ImVec2(0, 16.f));
    ImGui::EndChild();
    ImGui::PopStyleVar(2);
    ImGui::PopStyleColor();
    ImGui::End();
    ImGui::PopStyleVar();

    DrawSheet(a);
    DrawPrompt(a);
    DrawToast(a);
}


// ---------------------------------------------------------------- 字体/样式
static float DpiScale(HWND hwnd) {
    HMONITOR mon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
    UINT dpi = 96;
    typedef HRESULT(WINAPI * Fn)(HMONITOR, int, UINT*, UINT*);
    HMODULE shcore = LoadLibraryW(L"shcore.dll");
    if (shcore) {
        auto fn = (Fn)GetProcAddress(shcore, "GetDpiForMonitor");
        if (fn) {
            UINT dx = 96, dy = 96;
            fn(mon, 0, &dx, &dy);
            dpi = dx;
        }
        FreeLibrary(shcore);
    }
    return dpi / 96.0f;
}

static void SetupStyle(float scale) {
    ImGuiStyle& st = ImGui::GetStyle();
    // 直角 + 无描边
    st.WindowRounding = 0;
    st.ChildRounding = 0;
    st.FrameRounding = 0;
    st.GrabRounding = 0;
    st.PopupRounding = 0;
    st.ScrollbarRounding = 0;
    st.TabRounding = 0;
    st.WindowBorderSize = 0;
    st.FrameBorderSize = 0;
    st.ChildBorderSize = 0;
    st.PopupBorderSize = 0;
    st.SeparatorTextBorderSize = 0;
    st.WindowPadding = ImVec2(14.f, 12.f);
    st.FramePadding = ImVec2(8.f, 5.f);
    st.ItemSpacing = ImVec2(8.f, 8.f);
    st.ScrollbarSize = 8.f;

    auto& c = st.Colors;
    c[ImGuiCol_WindowBg] = ImVec4(0.031f, 0.063f, 0.118f, 1);
    c[ImGuiCol_ChildBg] = ImVec4(0, 0, 0, 0);
    c[ImGuiCol_PopupBg] = ImVec4(0.059f, 0.129f, 0.239f, 1);
    c[ImGuiCol_Border] = ImVec4(0, 0, 0, 0);
    c[ImGuiCol_Text] = ImVec4(0.92f, 0.94f, 0.98f, 1);
    c[ImGuiCol_TextDisabled] = ImVec4(0.55f, 0.62f, 0.72f, 1);
    c[ImGuiCol_FrameBg] = ImVec4(0.071f, 0.157f, 0.286f, 1);
    c[ImGuiCol_FrameBgHovered] = ImVec4(0.098f, 0.208f, 0.365f, 1);
    c[ImGuiCol_FrameBgActive] = ImVec4(0.125f, 0.255f, 0.435f, 1);
    c[ImGuiCol_TitleBg] = ImVec4(0.161f, 0.361f, 0.588f, 1);
    c[ImGuiCol_TitleBgActive] = ImVec4(0.220f, 0.447f, 0.698f, 1);
    c[ImGuiCol_Button] = ImVec4(0.086f, 0.196f, 0.376f, 1);
    c[ImGuiCol_ButtonHovered] = ImVec4(0.133f, 0.286f, 0.518f, 1);
    c[ImGuiCol_ButtonActive] = ImVec4(0.071f, 0.161f, 0.318f, 1);
    c[ImGuiCol_Header] = ImVec4(0.184f, 0.482f, 1.f, 0.55f);
    c[ImGuiCol_HeaderHovered] = ImVec4(0.184f, 0.482f, 1.f, 0.35f);
    c[ImGuiCol_HeaderActive] = ImVec4(0.184f, 0.482f, 1.f, 0.75f);
    c[ImGuiCol_SliderGrab] = ImVec4(0.184f, 0.482f, 1.f, 1);
    c[ImGuiCol_SliderGrabActive] = ImVec4(0.32f, 0.58f, 1.f, 1);
    c[ImGuiCol_CheckMark] = ImVec4(0.184f, 0.482f, 1.f, 1);
    c[ImGuiCol_Separator] = ImVec4(0.184f, 0.482f, 1.f, 0.18f);
    c[ImGuiCol_ScrollbarBg] = ImVec4(0, 0, 0, 0);
    c[ImGuiCol_ScrollbarGrab] = ImVec4(0.20f, 0.36f, 0.62f, 1);
    c[ImGuiCol_ScrollbarGrabHovered] = ImVec4(0.28f, 0.46f, 0.76f, 1);
    c[ImGuiCol_ScrollbarGrabActive] = ImVec4(0.36f, 0.54f, 0.88f, 1);
    c[ImGuiCol_ModalWindowDimBg] = ImVec4(0, 0, 0, 0.6f);
    st.ScaleAllSizes(scale);
}

static void SetupFonts(float scale) {
    ImGuiIO& io = ImGui::GetIO();
    io.Fonts->Clear();
    ImFontConfig cfg;
    cfg.OversampleH = 2;
    cfg.OversampleV = 2;
    cfg.PixelSnapH = true;
    // ★ ranges 必须活到 atlas 真正构建（首帧）为止，否则会断言崩溃
    static ImVector<ImWchar> ranges;
    static bool rangesReady = false;
    if (!rangesReady) {
        ImFontGlyphRangesBuilder b;
        b.AddRanges(io.Fonts->GetGlyphRangesChineseFull());
        b.BuildRanges(&ranges);
        rangesReady = true;
    }

    const char* regular = "C:\\Windows\\Fonts\\Deng.ttf";
    const char* boldPath = "C:\\Windows\\Fonts\\Dengb.ttf";
    if (!FileExists(regular)) regular = "C:\\Windows\\Fonts\\msyh.ttc";
    if (!FileExists(boldPath)) boldPath = regular;

    io.Fonts->AddFontFromFileTTF(regular, 16.f * scale, &cfg, ranges.Data);
    ImFontConfig bcfg = cfg;
    g_bold = io.Fonts->AddFontFromFileTTF(boldPath, 17.f * scale, &bcfg, ranges.Data);
    if (io.Fonts->Fonts.Size == 0) io.Fonts->AddFontDefault();
    if (!g_bold) g_bold = io.Fonts->Fonts[0];
}

// ---------------------------------------------------------------- 入口
int WINAPI wWinMain(HINSTANCE hInst, HINSTANCE, LPWSTR, int) {
    // ★ 高 DPI：不声明的话 Windows 会拉伸位图，表现为黑边 + 点击错位
    ImGui_ImplWin32_EnableDpiAwareness();

    WNDCLASSEXW wc{};
    wc.cbSize = sizeof wc;
    wc.style = CS_CLASSDC;
    wc.lpfnWndProc = WndProc;
    wc.hInstance = hInst;
    wc.hCursor = LoadCursor(nullptr, IDC_ARROW);
    // 窗口/任务栏图标（资源 ID 1，来自 app.rc）；不设的话是系统默认图标
    wc.hIcon = (HICON)LoadImageW(hInst, MAKEINTRESOURCEW(1), IMAGE_ICON, 0, 0, LR_DEFAULTSIZE | LR_SHARED);
    wc.hIconSm = (HICON)LoadImageW(hInst, MAKEINTRESOURCEW(1), IMAGE_ICON,
                                   GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CYSMICON), LR_SHARED);
    wc.lpszClassName = L"PvzheImGui";
    RegisterClassExW(&wc);

    // 无外边框 + 置顶，尺寸即客户区尺寸
    HWND hwnd = CreateWindowExW(WS_EX_APPWINDOW | WS_EX_TOPMOST, wc.lpszClassName,
                                L"杂交版外置修改器（ImGui）", WS_POPUP,
                                CW_USEDEFAULT, CW_USEDEFAULT, 500, 880,
                                nullptr, nullptr, wc.hInstance, nullptr);
    if (!hwnd) return 1;
    g_hwnd = hwnd;

    // Win11 默认会给窗口加圆角，这里强制直角
    typedef HRESULT(WINAPI * DwmSetAttrFn)(HWND, DWORD, LPCVOID, DWORD);
    if (HMODULE dwm = LoadLibraryW(L"dwmapi.dll")) {
        auto setAttr = (DwmSetAttrFn)GetProcAddress(dwm, "DwmSetWindowAttribute");
        if (setAttr) {
            DWORD noRound = 1;  // DWMWCP_DONOTROUND
            setAttr(hwnd, 33, &noRound, sizeof noRound);
        }
        FreeLibrary(dwm);
    }

    DXGI_SWAP_CHAIN_DESC sd{};
    sd.BufferCount = 2;
    sd.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    sd.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    sd.OutputWindow = hwnd;
    sd.SampleDesc.Count = 1;
    sd.Windowed = TRUE;
    sd.SwapEffect = DXGI_SWAP_EFFECT_DISCARD;

    D3D_FEATURE_LEVEL lvl;
    const D3D_FEATURE_LEVEL levels[] = {D3D_FEATURE_LEVEL_11_0, D3D_FEATURE_LEVEL_10_0};
    if (D3D11CreateDeviceAndSwapChain(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, 0, levels, 2,
                                      D3D11_SDK_VERSION, &sd, &g_swap, &g_dev, &lvl, &g_ctx) != S_OK) {
        MessageBoxW(hwnd, L"D3D11 初始化失败", L"错误", MB_ICONERROR);
        return 1;
    }
    CreateRT();

    ShowWindow(hwnd, SW_SHOWDEFAULT);
    UpdateWindow(hwnd);

    IMGUI_CHECKVERSION();
    ImGui::CreateContext();
    ImGuiIO& io = ImGui::GetIO();
    io.IniFilename = nullptr;
    float scale = DpiScale(hwnd);
    SetupFonts(scale);
    SetupStyle(scale);
    ImGui_ImplWin32_Init(hwnd);
    ImGui_ImplDX11_Init(g_dev, g_ctx);

    g.pages = BuildPages();
    for (size_t i = 0; i < g.pages.size(); ++i) g.openCat[g.pages[i].key] = (i == 0);
    g.Raw("/status");
    g.Raw("/get");

    bool done = false;
    while (!done) {
        MSG msg;
        while (PeekMessage(&msg, nullptr, 0, 0, PM_REMOVE)) {
            TranslateMessage(&msg);
            DispatchMessage(&msg);
            if (msg.message == WM_QUIT) done = true;
        }
        if (done) break;

        HandleResponses(g);

        // 每秒重申一次置顶，避免被游戏/其它窗口盖住导致点不到
        static double lastTopmost = 0.0;
        double topNow = ImGui::GetTime();
        if (topNow - lastTopmost > 1.0) {
            lastTopmost = topNow;
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        // Shift 键：隐藏 / 再按显示整个悬浮窗
        static bool shiftDown = false;
        bool shiftNow = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
        if (shiftNow && !shiftDown && (g_winHidden || !ImGui::GetIO().WantTextInput)) {
            g_winHidden = !g_winHidden;
            ShowWindow(hwnd, g_winHidden ? SW_HIDE : SW_SHOW);
            if (!g_winHidden) {
                SetForegroundWindow(hwnd);
                SetWindowPos(hwnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);
            }
        }
        shiftDown = shiftNow;

        double now = ImGui::GetTime();
        if (now - g.lastStatus > 0.6 && g.inflight < 2) {
            g.lastStatus = now;
            g.Send("/status");
        }
        if (g.online && now - g.lastSync > 6) {
            g.lastSync = now;
            g.Send("/get");
        }

        ImGui_ImplDX11_NewFrame();
        ImGui_ImplWin32_NewFrame();
        ImGui::NewFrame();
        BuildUI(g);
        ImGui::Render();
        const float clear[4] = {0.031f, 0.063f, 0.118f, 1.0f};
        g_ctx->OMSetRenderTargets(1, &g_rtv, nullptr);
        g_ctx->ClearRenderTargetView(g_rtv, clear);
        ImGui_ImplDX11_RenderDrawData(ImGui::GetDrawData());
        g_swap->Present(1, 0);
        if (g_winHidden) Sleep(12);
    }

    ImGui_ImplDX11_Shutdown();
    ImGui_ImplWin32_Shutdown();
    ImGui::DestroyContext();
    CleanupRT();
    if (g_swap) g_swap->Release();
    if (g_ctx) g_ctx->Release();
    if (g_dev) g_dev->Release();
    DestroyWindow(hwnd);
    UnregisterClassW(wc.lpszClassName, wc.hInstance);
    return 0;
}
