using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;

namespace PvzheRemote;


public static class ScriptEngine
{
    static readonly ConcurrentDictionary<string, Script<object>> _cache = new();
    static readonly ScriptApi _api = new();

    
    public static string? Compile(ScriptDef d, string code)
    {
        try
        {
            var key = d.File + "|" + code.GetHashCode();
            if (_cache.ContainsKey(key)) return null;
            var opts = ScriptOptions.Default
                .AddReferences(typeof(ScriptApi).Assembly)
                .AddImports("System", "System.Threading.Tasks", "System.Linq");
            var script = CSharpScript.Create<object>(code, opts, typeof(ScriptApi));
            script.Compile();
            _cache[key] = script;
            
            foreach (var k in _cache.Keys)
                if (k.StartsWith(d.File + "|", StringComparison.Ordinal) && k != key)
                    _cache.TryRemove(k, out _);
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }

    
    public static async Task<string> RunAsync(ScriptDef d, string code)
    {
        try
        {
            var err = Compile(d, code);
            if (err != null) return "编译失败: " + err;
            var key = d.File + "|" + code.GetHashCode();
            if (!_cache.TryGetValue(key, out var script)) return "脚本未编译";
            var state = await script.RunAsync(_api);
            return state.ReturnValue?.ToString() ?? "ok";
        }
        catch (Exception ex) { return "运行失败: " + ex.Message; }
    }
}
