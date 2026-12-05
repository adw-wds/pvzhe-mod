using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

class Program
{
    static int Main(string[] args)
    {
        // 默认路径
        string gameDir = @"<你的游戏目录>";
        string dllPath = Path.Combine(gameDir, "PlantsVsZombies.dll");
        string backupPath = dllPath + ".bak";
        string modDir = args.Length > 0 ? args[0] : gameDir;

        if (args.Length > 0 && args[0] == "verify")
        {
            string target = args.Length > 1 ? args[1] : dllPath;
            return Verify(target);
        }

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(gameDir);
        var rp = new ReaderParameters { AssemblyResolver = resolver, ReadWrite = false };

        // 测试模式：从 .bak 恢复干净主程序集，注入 SceneManager._Ready -> TestMod.TestBootstrap::Init
        if (args.Length > 0 && args[0] == "test")
        {
            if (File.Exists(backupPath))
            {
                File.Copy(backupPath, dllPath, true);
                Console.WriteLine("已从 .bak 恢复干净主程序集");
            }
            using (var module = ModuleDefinition.ReadModule(dllPath, rp))
            {
                var modAsm = new AssemblyNameReference("TestMod", new Version(1, 0, 0, 0));
                var bootType = new TypeReference("TestMod", "TestBootstrap", module, modAsm, false);
                var initRef = new MethodReference("Init", module.TypeSystem.Void, bootType) { HasThis = false };
                InjectMethodStart(module, "SceneManager", "_Ready", initRef);
                string tmp = dllPath + ".tmp";
                module.Write(tmp);
                Console.WriteLine("TestMod 注入完成: " + tmp);
            }
            if (File.Exists(dllPath + ".tmp"))
            {
                File.Delete(dllPath);
                File.Move(dllPath + ".tmp", dllPath);
                Console.WriteLine("已替换主程序集");
            }
            return 0;
        }

        if (!File.Exists(dllPath)) { Console.WriteLine("找不到主程序集: " + dllPath); return 1; }

        // 1) 备份
        if (!File.Exists(backupPath))
        {
            File.Copy(dllPath, backupPath);
            Console.WriteLine("已备份原程序集 -> " + backupPath);
        }
        else
        {
            Console.WriteLine("备份已存在: " + backupPath);
        }

        // 2) 读取
        using (var module = ModuleDefinition.ReadModule(dllPath, rp))
        {
            // 所有注入点都注入过才整体跳过
            var targets = new (string type, string method)[] {
                ("SceneManager", "_PhysicsProcess"),
                ("MainMenu", "_PhysicsProcess"),
                ("BroadCastManager", "_PhysicsProcess"),
                ("TowerDefenseManager", "_Ready"),
            };
            bool allInjected = true;
            foreach (var t in targets)
                if (!MethodInjected(module, t.type, t.method)) { allInjected = false; break; }
            if (allInjected)
            {
                Console.WriteLine("主程序集已注入全部注入点，跳过");
                return 0;
            }

            // 3) 添加 PvzheMod 程序集引用（幂等）
            var modAsmRef = new AssemblyNameReference("PvzheMod", new Version(1, 0, 0, 0));
            if (!module.AssemblyReferences.Any(r => r.Name == "PvzheMod"))
                module.AssemblyReferences.Add(modAsmRef);

            // 4) 获取 <Module> 类型（不存在则创建）
            TypeDefinition moduleClass = module.GetType("<Module>");
            if (moduleClass == null)
            {
                moduleClass = new TypeDefinition("", "<Module>",
                    Mono.Cecil.TypeAttributes.NotPublic | Mono.Cecil.TypeAttributes.Class |
                    Mono.Cecil.TypeAttributes.Abstract | Mono.Cecil.TypeAttributes.Sealed |
                    Mono.Cecil.TypeAttributes.BeforeFieldInit);
                module.Types.Add(moduleClass);
            }

            // 5) 创建 ModuleInitializer 方法（保险：部分宿主不触发，但加上无害）——幂等
            var modAsm = new AssemblyNameReference("PvzheMod", new Version(1, 0, 0, 0));
            var bootType = new TypeReference("PvzheMod", "Bootstrap", module, modAsm, false);
            var initMethodRef = new MethodReference("Init", module.TypeSystem.Void, bootType) { HasThis = false };
            if (!AlreadyInjected(module))
            {
                var method = new MethodDefinition("PvzheModInit",
                    Mono.Cecil.MethodAttributes.Private | Mono.Cecil.MethodAttributes.Static |
                    Mono.Cecil.MethodAttributes.HideBySig | Mono.Cecil.MethodAttributes.Assembly,
                    module.TypeSystem.Void);

                var attrCtor = module.ImportReference(
                    typeof(System.Runtime.CompilerServices.ModuleInitializerAttribute).GetConstructor(Type.EmptyTypes));
                method.CustomAttributes.Add(new CustomAttribute(attrCtor));

                var il = method.Body.GetILProcessor();
                il.Append(il.Create(OpCodes.Call, initMethodRef));
                il.Append(il.Create(OpCodes.Ret));

                moduleClass.Methods.Add(method);
                Console.WriteLine("已创建 ModuleInitializer PvzheModInit");
            }
            else
            {
                Console.WriteLine("ModuleInitializer PvzheModInit 已存在，跳过");
            }

            // 6) 注入点（均幂等）：
            //    SceneManager._PhysicsProcess —— 全局场景管理器，主菜单即每帧触发（最可靠）
            //    MainMenu._PhysicsProcess    —— 主菜单场景根节点，每帧触发
            //    BroadCastManager._PhysicsProcess —— 广播提示单例（战斗场景）
            //    TowerDefenseManager._Ready  —— 进入战斗场景时触发（保险）
            foreach (var t in targets)
                InjectMethodStart(module, t.type, t.method, initMethodRef);

            // 7) 保存到临时文件（避免读流自锁）
            string tmpPath = dllPath + ".tmp";
            module.Write(tmpPath);
            Console.WriteLine("注入完成（临时文件）: " + tmpPath);
        }

        // 8) 释放读流后替换原文件
        if (File.Exists(dllPath + ".tmp"))
        {
            File.Delete(dllPath);
            File.Move(dllPath + ".tmp", dllPath);
            Console.WriteLine("已替换主程序集: " + dllPath);
        }
        return 0;
    }

    static bool AlreadyInjected(ModuleDefinition module)
    {
        var mc = module.GetType("<Module>");
        if (mc != null)
        {
            foreach (var m in mc.Methods)
            {
                if (m.Name == "PvzheModInit") return true;
            }
        }
        return false;
    }

    static bool MethodInjected(ModuleDefinition module, string typeName, string methodName)
    {
        var t = module.GetType(typeName);
        if (t == null) return false;
        var m = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (m == null || m.Body == null || m.Body.Instructions.Count == 0) return false;
        var first = m.Body.Instructions[0];
        return first.OpCode == OpCodes.Call && first.Operand is MethodReference mr && mr.Name == "Init";
    }

    static bool ReadyInjected(ModuleDefinition module) => MethodInjected(module, "TowerDefenseManager", "_Ready");
    static bool PhysicsInjected(ModuleDefinition module) => MethodInjected(module, "BroadCastManager", "_PhysicsProcess");

    // 在指定类型的方法开头注入 call Bootstrap.Init()
    static void InjectMethodStart(ModuleDefinition module, string typeName, string methodName, MethodReference initMethodRef)
    {
        var t = module.GetType(typeName);
        if (t == null) { Console.WriteLine($"警告: 找不到类型 {typeName}"); return; }
        var m = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (m == null || m.Body == null) { Console.WriteLine($"警告: 找不到 {typeName}.{methodName}"); return; }

        // 若已注入过（方法第一指令就是 call Bootstrap.Init）则跳过
        var first = m.Body.Instructions[0];
        if (first.OpCode == OpCodes.Call && first.Operand is MethodReference mr && mr.Name == "Init")
        { Console.WriteLine($"{typeName}.{methodName} 已注入过，跳过"); return; }

        var il = m.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Call, initMethodRef));
        Console.WriteLine($"已注入 {typeName}.{methodName}() 开头 call Bootstrap.Init()");
    }

    // 用法: injector verify [dll路径]  —— 检查注入状态
    static int Verify(string dllPath)
    {
        if (!File.Exists(dllPath)) { Console.WriteLine("找不到文件: " + dllPath); return 1; }
        var rp = new ReaderParameters { AssemblyResolver = new DefaultAssemblyResolver() };
        using (var module = ModuleDefinition.ReadModule(dllPath, rp))
        {
            Console.WriteLine("程序集: " + module.Assembly.FullName);
            Console.WriteLine("引用 PvzheMod: " + module.AssemblyReferences.Any(r => r.Name == "PvzheMod"));
            var mc = module.GetType("<Module>");
            if (mc == null) { Console.WriteLine("<Module> 不存在"); return 1; }
            foreach (var m in mc.Methods)
            {
                if (m.Name == "PvzheModInit")
                {
                    Console.WriteLine("找到 PvzheModInit, 特性:");
                    foreach (var ca in m.CustomAttributes)
                        Console.WriteLine("  " + ca.AttributeType.FullName);
                    Console.WriteLine("IL:");
                    foreach (var ins in m.Body.Instructions)
                        Console.WriteLine("  " + ins.OpCode + " " + (ins.Operand ?? ""));
                }
            }
            // 打印 TowerDefenseManager._Ready 开头
            var tdm = module.GetType("TowerDefenseManager");
            if (tdm != null)
            {
                var ready = tdm.Methods.FirstOrDefault(x => x.Name == "_Ready");
                if (ready != null && ready.Body != null)
                {
                    Console.WriteLine("TowerDefenseManager._Ready 开头指令:");
                    foreach (var ins in ready.Body.Instructions.Take(3))
                        Console.WriteLine("  " + ins.OpCode + " " + (ins.Operand ?? ""));
                }
            }
            // 打印 BroadCastManager._PhysicsProcess 开头
            var bcm = module.GetType("BroadCastManager");
            if (bcm != null)
            {
                var pp = bcm.Methods.FirstOrDefault(x => x.Name == "_PhysicsProcess");
                if (pp != null && pp.Body != null)
                {
                    Console.WriteLine("BroadCastManager._PhysicsProcess 开头指令:");
                    foreach (var ins in pp.Body.Instructions.Take(3))
                        Console.WriteLine("  " + ins.OpCode + " " + (ins.Operand ?? ""));
                }
                else Console.WriteLine("BroadCastManager._PhysicsProcess 未找到或为空");
            }
        }
        return 0;
    }
}
