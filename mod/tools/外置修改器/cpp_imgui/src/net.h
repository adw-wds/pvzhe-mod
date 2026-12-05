// MOD 端 HTTP 协议客户端：单工作线程串行发请求（MOD 端单连接、响应即断）
#pragma once

#include <winsock2.h>
#include <ws2tcpip.h>

#include <atomic>
#include <condition_variable>
#include <deque>
#include <mutex>
#include <string>
#include <thread>
#include <vector>

struct NetResp {
    std::string path;
    std::string body;
    bool ok = false;
    std::string err;
};

inline std::string urlEncode(const std::string& s) {
    static const char* hex = "0123456789ABCDEF";
    std::string out;
    for (unsigned char c : s) {
        if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ||
            c == '-' || c == '_' || c == '.' || c == '~') {
            out += (char)c;
        } else {
            out += '%';
            out += hex[c >> 4];
            out += hex[c & 15];
        }
    }
    return out;
}

class Net {
public:
    static constexpr const char* HOST = "127.0.0.1";
    static constexpr int PORT = 28999;

    Net() { worker_ = std::thread([this] { run(); }); }
    ~Net() {
        stop_ = true;
        cv_.notify_all();
        if (worker_.joinable()) worker_.join();
    }

    void send(const std::string& path) {
        {
            std::lock_guard<std::mutex> lk(m_);
            jobs_.push_back(path);
        }
        cv_.notify_one();
    }

    std::vector<NetResp> poll() {
        std::vector<NetResp> out;
        std::lock_guard<std::mutex> lk(rm_);
        while (!results_.empty()) {
            out.push_back(std::move(results_.front()));
            results_.pop_front();
        }
        return out;
    }

    // ---- 语义化封装
    void status() { send("/status"); }
    void syncAll() { send("/get"); }
    void setBool(const std::string& n, bool v) { send("/set?name=" + urlEncode(n) + "&val=" + (v ? "1" : "0")); }
    void setNum(const std::string& n, double v) {
        char buf[64];
        snprintf(buf, sizeof buf, "%g", v);
        send("/set?name=" + urlEncode(n) + "&val=" + buf);
    }
    void setStr(const std::string& n, const std::string& v) { send("/set?name=" + urlEncode(n) + "&val=" + urlEncode(v)); }
    void cmd(const std::string& n) { send("/cmd?name=" + urlEncode(n)); }
    void raw(const std::string& p) { send(p); }

private:
    void run();
    NetResp fetch(const std::string& path);

    std::deque<std::string> jobs_;
    std::deque<NetResp> results_;
    std::mutex m_, rm_;
    std::condition_variable cv_;
    std::thread worker_;
    std::atomic<bool> stop_{false};
    bool wsa_ = false;
};

inline void Net::run() {
    WSADATA wd{};
    wsa_ = (WSAStartup(MAKEWORD(2, 2), &wd) == 0);
    for (;;) {
        std::string path;
        {
            std::unique_lock<std::mutex> lk(m_);
            cv_.wait(lk, [this] { return stop_ || !jobs_.empty(); });
            if (stop_ && jobs_.empty()) break;
            path = std::move(jobs_.front());
            jobs_.pop_front();
        }
        NetResp r = fetch(path);
        {
            std::lock_guard<std::mutex> lk(rm_);
            results_.push_back(std::move(r));
            if (results_.size() > 400) results_.pop_front();
        }
    }
    if (wsa_) WSACleanup();
}

inline NetResp Net::fetch(const std::string& path) {
    NetResp r;
    r.path = path;
    if (!wsa_) {
        r.err = "Winsock 初始化失败";
        return r;
    }
    SOCKET s = socket(AF_INET, SOCK_STREAM, IPPROTO_TCP);
    if (s == INVALID_SOCKET) {
        r.err = "socket 创建失败";
        return r;
    }
    DWORD tv = 2000;
    setsockopt(s, SOL_SOCKET, SO_RCVTIMEO, (const char*)&tv, sizeof tv);
    setsockopt(s, SOL_SOCKET, SO_SNDTIMEO, (const char*)&tv, sizeof tv);

    sockaddr_in addr{};
    addr.sin_family = AF_INET;
    addr.sin_port = htons((unsigned short)PORT);
    inet_pton(AF_INET, HOST, &addr.sin_addr);
    if (connect(s, (sockaddr*)&addr, sizeof addr) != 0) {
        closesocket(s);
        r.err = "连接 127.0.0.1:28999 失败";
        return r;
    }
    std::string req = "GET " + path + " HTTP/1.1\r\nHost: 127.0.0.1\r\nConnection: close\r\n\r\n";
    if (::send(s, req.data(), (int)req.size(), 0) == SOCKET_ERROR) {
        closesocket(s);
        r.err = "发送失败";
        return r;
    }
    std::string raw;
    char buf[8192];
    for (;;) {
        int n = recv(s, buf, sizeof buf, 0);
        if (n > 0) {
            raw.append(buf, (size_t)n);
            if (raw.size() > 4 * 1024 * 1024) break;
        } else {
            break;
        }
    }
    closesocket(s);
    if (raw.empty()) {
        r.err = "无响应";
        return r;
    }
    size_t p = raw.find("\r\n\r\n");
    if (p == std::string::npos) {
        r.err = "响应格式异常";
        return r;
    }
    int code = 0;
    size_t sp = raw.find(' ');
    if (sp != std::string::npos) code = atoi(raw.c_str() + sp + 1);
    r.body = raw.substr(p + 4);
    r.ok = (code >= 200 && code < 400);
    if (!r.ok) r.err = "HTTP " + std::to_string(code);
    return r;
}
