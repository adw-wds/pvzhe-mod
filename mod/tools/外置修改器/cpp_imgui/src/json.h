// 极简 JSON 解析（够用即可：/get 的扁平对象、/packets 的数组等）
#pragma once
#include <string>
#include <vector>
#include <memory>
#include <utility>
#include <cstdlib>

struct JVal;
using JValPtr = std::shared_ptr<JVal>;

struct JVal {
    enum T { NUL, BOOL, NUM, STR, ARR, OBJ } t = NUL;
    bool b = false;
    double n = 0;
    std::string s;
    std::vector<JValPtr> arr;
    std::vector<std::pair<std::string, JValPtr>> obj;

    const JVal* get(const char* k) const {
        if (t != OBJ) return nullptr;
        for (auto& kv : obj) if (kv.first == k) return kv.second.get();
        return nullptr;
    }
    std::string str(const char* k, const std::string& def = "") const {
        const JVal* v = get(k);
        return (v && v->t == STR) ? v->s : def;
    }
    double num(const char* k, double def = 0) const {
        const JVal* v = get(k);
        return (v && v->t == NUM) ? v->n : def;
    }
    bool boolean(const char* k, bool def = false) const {
        const JVal* v = get(k);
        if (!v) return def;
        if (v->t == BOOL) return v->b;
        if (v->t == NUM) return v->n != 0;
        return def;
    }
};

namespace json_detail {
struct P {
    const std::string& s;
    size_t i = 0;
    explicit P(const std::string& src) : s(src) {}
    void ws() { while (i < s.size() && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) ++i; }
    bool eat(char c) { ws(); if (i < s.size() && s[i] == c) { ++i; return true; } return false; }

    static void utf8(std::string& out, unsigned cp) {
        if (cp < 0x80) out += (char)cp;
        else if (cp < 0x800) { out += (char)(0xC0 | (cp >> 6)); out += (char)(0x80 | (cp & 0x3F)); }
        else if (cp < 0x10000) {
            out += (char)(0xE0 | (cp >> 12));
            out += (char)(0x80 | ((cp >> 6) & 0x3F));
            out += (char)(0x80 | (cp & 0x3F));
        } else {
            out += (char)(0xF0 | (cp >> 18));
            out += (char)(0x80 | ((cp >> 12) & 0x3F));
            out += (char)(0x80 | ((cp >> 6) & 0x3F));
            out += (char)(0x80 | (cp & 0x3F));
        }
    }

    std::string parseStr() {
        std::string out;
        if (i >= s.size() || s[i] != '"') return out;
        ++i;
        while (i < s.size() && s[i] != '"') {
            char c = s[i++];
            if (c == '\\' && i < s.size()) {
                char e = s[i++];
                switch (e) {
                    case 'n': out += '\n'; break;
                    case 'r': out += '\r'; break;
                    case 't': out += '\t'; break;
                    case 'b': out += '\b'; break;
                    case 'f': out += '\f'; break;
                    case 'u': {
                        unsigned cp = 0;
                        for (int k = 0; k < 4 && i < s.size(); ++k) {
                            char h = s[i++];
                            cp <<= 4;
                            if (h >= '0' && h <= '9') cp |= (unsigned)(h - '0');
                            else if (h >= 'a' && h <= 'f') cp |= (unsigned)(h - 'a' + 10);
                            else if (h >= 'A' && h <= 'F') cp |= (unsigned)(h - 'A' + 10);
                        }
                        utf8(out, cp);
                        break;
                    }
                    default: out += e; break;
                }
            } else out += c;
        }
        if (i < s.size()) ++i;
        return out;
    }

    JValPtr parse() {
        ws();
        if (i >= s.size()) return nullptr;
        auto v = std::make_shared<JVal>();
        char c = s[i];
        if (c == '{') {
            v->t = JVal::OBJ; ++i;
            while (true) {
                ws();
                if (eat('}')) break;
                std::string k = parseStr();
                ws();
                if (!eat(':')) break;
                auto val = parse();
                v->obj.emplace_back(k, val);
                if (!eat(',')) { eat('}'); break; }
            }
        } else if (c == '[') {
            v->t = JVal::ARR; ++i;
            while (true) {
                ws();
                if (eat(']')) break;
                v->arr.push_back(parse());
                if (!eat(',')) { eat(']'); break; }
            }
        } else if (c == '"') {
            v->t = JVal::STR; v->s = parseStr();
        } else if (c == 't' || c == 'f') {
            v->t = JVal::BOOL;
            v->b = (s.compare(i, 4, "true") == 0);
            i += v->b ? 4 : 5;
        } else if (c == 'n') {
            v->t = JVal::NUL; i += 4;
        } else {
            size_t st = i;
            while (i < s.size() && (isdigit((unsigned char)s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) ++i;
            if (i == st) { ++i; return nullptr; }
            v->t = JVal::NUM;
            v->n = atof(s.substr(st, i - st).c_str());
        }
        return v;
    }
};
} // namespace json_detail

inline JValPtr jsonParse(const std::string& in) {
    json_detail::P p(in);
    auto v = p.parse();
    return v;
}
