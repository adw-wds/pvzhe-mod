using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;









class Program
{
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    static string gameDir = Environment.GetEnvironmentVariable("PVZHE_GAME_DIR") is { Length: > 0 } envDir
        ? envDir
        : @"CHANGE_ME_ANDROID_APK_DIR\assets\.godot\mono\publish\arm64";
    static string mainPath = Path.Combine(gameDir, "PlantsVsZombies.dll");
    static string backupPath = mainPath + ".clean";   
    static string modPath = @"androidmod\PvzheAndroid\bin\Release\net8.0\PvzheMod.dll";

    static int Main(string[] args)
    {
        
        if (args.Length > 0 && args[0] == "check")
        {
            var cr = new DefaultAssemblyResolver();
            cr.AddSearchDirectory(gameDir);
            using (var m = ModuleDefinition.ReadModule(mainPath, new ReaderParameters { AssemblyResolver = cr }))
            {
                Console.WriteLine("== 所有 PvzheMod 类型中的 PvzheMod 残留引用（全量） ==");
                foreach (var t in m.Types)
                {
                    if (t.Namespace != "PvzheMod") continue;
                    ScanTypeRefs(t);
                }
                Console.WriteLine("== 非 PvzheMod 类型中的 PvzheMod 残留引用（合并的注入代码/属性等） ==");
                foreach (var t in m.Types)
                {
                    if (t.Namespace == "PvzheMod") continue;
                    ScanTypeRefs(t);
                }
            }
            return 0;
        }

        static void ScanTypeRefs(TypeDefinition t)
        {
            try
            {
                foreach (var f in t.Fields) CheckRef(f.FieldType, t.FullName + ".field:" + f.Name);
                foreach (var p in t.Properties) CheckRef(p.PropertyType, t.FullName + ".property:" + p.Name);
                foreach (var e in t.Events) CheckRef(e.EventType, t.FullName + ".event:" + e.Name);
                foreach (var meth in t.Methods)
                {
                    CheckRef(meth.ReturnType, t.FullName + "." + meth.Name + ".ret");
                    foreach (var p in meth.Parameters) CheckRef(p.ParameterType, t.FullName + "." + meth.Name + ".param:" + p.Name);
                    foreach (var gp in meth.GenericParameters)
                        foreach (var c in gp.Constraints) CheckRef(c.ConstraintType, t.FullName + "." + meth.Name + ".gpc:" + gp.Name);
                    if (meth.HasBody)
                    {
                        foreach (var v in meth.Body.Variables) CheckRef(v.VariableType, t.FullName + "." + meth.Name + ".var:" + v.Index);
                        foreach (var ins in meth.Body.Instructions)
                        {
                            if (ins.Operand is MethodReference mr) CheckRef(mr.DeclaringType, t.FullName + "." + meth.Name + ".ins:mr");
                            else if (ins.Operand is FieldReference fr) CheckRef(fr.DeclaringType, t.FullName + "." + meth.Name + ".ins:fr");
                            else if (ins.Operand is TypeReference tr) CheckRef(tr, t.FullName + "." + meth.Name + ".ins:tr");
                        }
                        foreach (var eh in meth.Body.ExceptionHandlers)
                            if (eh.CatchType != null) CheckRef(eh.CatchType, t.FullName + "." + meth.Name + ".catch");
                    }
                }
                foreach (var ca in t.CustomAttributes) CheckRef(ca.AttributeType, t.FullName + ".attr");
                foreach (var nt in t.NestedTypes) ScanTypeRefs(nt);
            }
            catch { }
        }

        static void CheckRef(TypeReference tr, string where)
        {
            while (tr != null)
            {
                if (tr.Scope is AssemblyNameReference anr && anr.Name == "PvzheMod")
                    Console.WriteLine("  残留 " + where + " : " + tr.FullName);
                if (tr is GenericInstanceType git)
                {
                    foreach (var ga in git.GenericArguments) CheckRef(ga, where + "<arg>");
                }
                else if (tr is ArrayType at) { tr = at.ElementType; continue; }
                else if (tr is ByReferenceType brt) { tr = brt.ElementType; continue; }
                else if (tr is PointerType pt) { tr = pt.ElementType; continue; }
                tr = tr.DeclaringType;
            }
        }

        
        if (!File.Exists(backupPath) && File.Exists(mainPath))
        {
            File.Copy(mainPath, backupPath, true);
            Console.WriteLine("首次运行：已备份干净原版 -> " + backupPath);
        }
        if (File.Exists(backupPath))
        {
            File.Copy(backupPath, mainPath, true);
            Console.WriteLine("已从 .clean 恢复干净主程序集");
        }

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(gameDir);
        var rp = new ReaderParameters { AssemblyResolver = resolver, ReadWrite = false };

        using (var main = ModuleDefinition.ReadModule(mainPath, rp))
        using (var mod = ModuleDefinition.ReadModule(modPath, rp))
        {
            
            
            
            
            
            
            
            
            

            
            InjectFrame(main, mod, "SceneManager", "_PhysicsProcess");
            InjectFrame(main, mod, "MainMenu", "_PhysicsProcess");

            
            InjectReturnTrueIf(main, mod, "TowerDefenseCellInstance", "CanPacketPlant", "ShouldIgnorePlantLimit");

            
            InjectReturnTrueIf(main, mod, "LightDetectionComponent", "CheckShow", "ShouldVaseESP");

            
            InjectReturnTrueIf(main, mod, "TowerDefensePacketConfig", "Unlock", "ShouldUnlockAll");
            InjectReturnTrueIf(main, mod, "GlobalFeatureManager", "IsUnlocked", "ShouldUnlockAll");
            
            InjectReturnTrueIf(main, mod, "TowerDefenseInGamePacketShow", "HasRequiredPlantCover", "ShouldUnlockAll");

            
            InjectReturnFalse(main, mod, "TowerDefensePacketConfig", "IsLimitGridNum");

            
            
            InjectReturnZeroIf(main, mod, "TowerDefensePacketConfig", "GetCostRise", "ShouldNoCostRise");
            InjectReturnZeroIf(main, mod, "TowerDefensePacketConfig", "GetCost", "ShouldZeroCost");
            InjectReturnZeroIf(main, mod, "TowerDefensePacketConfig", "GetCostBeforeModifiers", "ShouldZeroCost");
            InjectReturnZeroIf(main, mod, "TowerDefensePacketConfig", "GetWavePointCost", "ShouldZeroCost");

            
            InjectReturnValueIf(main, mod, "TowerDefenseLevelConfig", "get_packetBankMethod", "ShouldForceChoose", 1);

            
            
            

            
            InjectPlantColumn(main, mod);

            
            
            
            
            InjectPvpPlantBan(main, mod);
            InjectPvpImmunity(main, mod);

            
            
            
            
            InjectAttackSpeedPatch(main, mod);

            
            
            InjectFireSpeedPatch(main, mod);

            
            
            InjectCannonNoCooldownPatch(main, mod);

            
            InjectInstanceDamageScaling(main, mod);

            
            InjectNoCooldown(main, mod);
            InjectForceUsable(main, mod);

            
            InjectShovel(main, mod);

            
            
            

            
            InjectCharmImmuneBypass(main);

            
            
            
            
            

            
            InjectNoSleep(main, mod);

            
            InjectFogHide(main, mod);

            
            InjectVaseBreakRandom(main, mod);

            
            
            InjectPacketPlantRandom(main, mod);

            
            InjectNoAttackAndNoMove(main, mod);

            
            var gcB = mod.GetType("PvzheMod.GameCheats");
            if (gcB != null)
            {
                InjectVoidReturnIf(main, mod, gcB, "TowerDefenseZombieBoss", "HeadExitedEntered", "ShouldBossNoBow");
                InjectVoidReturnIf(main, mod, gcB, "ImpThrowerComponent", "SpawnImp", "ShouldNoThrowImp");
                
                foreach (var awardType in new[] { "TowerDefenseControlNew", "TowerDefenseLevelControl", "TowerDefenseControl" })
                    InjectVoidReturnIf(main, mod, gcB, awardType, "AwardCreate", "ShouldBlockClientAward");
                
                InjectInstantGrow(main, mod, gcB);
                
                InjectPresentBoxTrick(main, mod);
                InjectRandomPacketPlantTrick(main, mod);
            }

            
            InjectResourceLoadThrottle(main);
            
            InjectForceDrawThrottle(main, mod);
            
            

            
            
            
            InjectCharacterLoadThrottle(main);

            
            
            
            InjectLazyCharacterScene(main, mod);

            
            
            string tmp = mainPath + ".tmp";
            main.Write(tmp);
            Console.WriteLine("patched -> " + tmp);
        }

        if (File.Exists(mainPath + ".tmp"))
        {
            File.Delete(mainPath);
            File.Move(mainPath + ".tmp", mainPath);
            Console.WriteLine("已替换主程序集");
        }
        return 0;
    }

    
    static void MergeTypes(ModuleDefinition target, ModuleDefinition source)
    {
        var typeMap = new System.Collections.Generic.Dictionary<string, TypeDefinition>();
        
        foreach (var type in source.Types.ToList())
            CreateTypeRec(target, type, null, typeMap);
        
        foreach (var type in source.Types.ToList())
            FillBodiesRec(target, type, typeMap);
    }

    
    static void RedirectModRefs(ModuleDefinition target)
    {
        int fixedCount = 0;
        foreach (var t in target.Types.ToList())
            RedirectType(t, target, ref fixedCount);
        Console.WriteLine("重定向残留引用: " + fixedCount + " 处");
    }

    static void RedirectType(TypeDefinition t, ModuleDefinition target, ref int fixedCount)
    {
        try
        {
            foreach (var f in t.Fields)
            {
                var nr = RedirectRef(f.FieldType, target, ref fixedCount);
                if (nr != null) f.FieldType = nr;
            }
            foreach (var p in t.Properties)
            {
                var nr = RedirectRef(p.PropertyType, target, ref fixedCount);
                if (nr != null) p.PropertyType = nr;
            }
            foreach (var e in t.Events)
            {
                var nr = RedirectRef(e.EventType, target, ref fixedCount);
                if (nr != null) e.EventType = nr;
            }
            foreach (var m in t.Methods)
            {
                var nr = RedirectRef(m.ReturnType, target, ref fixedCount);
                if (nr != null) m.ReturnType = nr;
                foreach (var p in m.Parameters)
                {
                    var pnr = RedirectRef(p.ParameterType, target, ref fixedCount);
                    if (pnr != null) p.ParameterType = pnr;
                }
                foreach (var gp in m.GenericParameters)
                {
                    if (gp.Constraints.Count == 0) continue;
                    var cons = gp.Constraints.Select(c => c.ConstraintType).ToList();
                    gp.Constraints.Clear();
                    foreach (var c in cons)
                    {
                        var cnr = RedirectRef(c, target, ref fixedCount);
                        gp.Constraints.Add(new GenericParameterConstraint(cnr ?? c));
                    }
                }
                if (m.HasBody)
                {
                    for (int i = 0; i < m.Body.Variables.Count; i++)
                    {
                        var vnr = RedirectRef(m.Body.Variables[i].VariableType, target, ref fixedCount);
                        if (vnr != null) m.Body.Variables[i] = new VariableDefinition(vnr);
                    }
                    foreach (var eh in m.Body.ExceptionHandlers)
                    {
                        if (eh.CatchType == null) continue;
                        var cnr = RedirectRef(eh.CatchType, target, ref fixedCount);
                        if (cnr != null) eh.CatchType = cnr;
                    }
                }
            }
        }
        catch { }
        foreach (var nt in t.NestedTypes)
            RedirectType(nt, target, ref fixedCount);
    }

    
    static TypeReference RedirectRef(TypeReference tr, ModuleDefinition target, ref int fixedCount)
    {
        try
        {
            if (tr is GenericInstanceType git)
            {
                var el = RedirectRef(git.ElementType, target, ref fixedCount);
                var n = new GenericInstanceType(el ?? git.ElementType);
                foreach (var a in git.GenericArguments)
                {
                    var ar = RedirectRef(a, target, ref fixedCount);
                    n.GenericArguments.Add(ar ?? a);
                }
                return n;
            }
            if (tr is ArrayType at)
            {
                var el = RedirectRef(at.ElementType, target, ref fixedCount);
                return el != null ? new ArrayType(el, at.Rank) : null;
            }
            if (tr is ByReferenceType brt)
            {
                var el = RedirectRef(brt.ElementType, target, ref fixedCount);
                return el != null ? new ByReferenceType(el) : null;
            }
            if (tr is PointerType pt)
            {
                var el = RedirectRef(pt.ElementType, target, ref fixedCount);
                return el != null ? new PointerType(el) : null;
            }
            if (tr.Scope is AssemblyNameReference anr && anr.Name == "PvzheMod")
            {
                var lt = target.GetType(tr.FullName);
                if (lt != null)
                {
                    fixedCount++;
                    return lt;
                }
            }
        }
        catch { }
        return null;
    }

    static void CreateTypeRec(ModuleDefinition target, TypeDefinition src, TypeDefinition parent,
        System.Collections.Generic.Dictionary<string, TypeDefinition> typeMap)
    {
        if (src.FullName == "<Module>") return;
        if (target.GetType(src.FullName) != null) { Console.WriteLine("类型已存在，跳过: " + src.FullName); return; }

        TypeReference baseRef = src.BaseType != null ? target.ImportReference(src.BaseType) : null;
        var nt = new TypeDefinition(src.Namespace, src.Name, src.Attributes, baseRef);
        if (parent != null) nt.DeclaringType = parent;
        nt.IsAbstract = src.IsAbstract;
        nt.IsSealed = src.IsSealed;

        foreach (var f in src.Fields)
        {
            var nf = new FieldDefinition(f.Name, f.Attributes, target.ImportReference(f.FieldType));
            if (f.HasConstant) nf.Constant = f.Constant;
            if (f.InitialValue != null) nf.InitialValue = f.InitialValue;
            nt.Fields.Add(nf);
        }

        foreach (var m in src.Methods)
        {
            var nm = new MethodDefinition(m.Name, m.Attributes, target.ImportReference(m.ReturnType));
            foreach (var p in m.Parameters)
                nm.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, target.ImportReference(p.ParameterType)));
            foreach (var gp in m.GenericParameters)
                nm.GenericParameters.Add(new GenericParameter(gp.Name, nm));
            if (m.HasBody) nm.Body.InitLocals = m.Body.InitLocals;
            nt.Methods.Add(nm);
        }

        if (parent != null) parent.NestedTypes.Add(nt);
        else target.Types.Add(nt);
        typeMap[src.FullName] = nt;
        Console.WriteLine("合并类型: " + src.FullName);

        foreach (var nested in src.NestedTypes)
            CreateTypeRec(target, nested, nt, typeMap);
    }

    static void FillBodiesRec(ModuleDefinition target, TypeDefinition src,
        System.Collections.Generic.Dictionary<string, TypeDefinition> typeMap)
    {
        if (typeMap.TryGetValue(src.FullName, out var nt))
        {
            foreach (var m in src.Methods)
            {
                if (!m.HasBody) continue;
                var nm = nt.Methods.FirstOrDefault(x => x.Name == m.Name && x.Parameters.Count == m.Parameters.Count);
                if (nm == null || nm.Body == null) continue;
                CopyBody(nm.Body, m.Body, target);
            }
        }
        foreach (var nested in src.NestedTypes)
            FillBodiesRec(target, nested, typeMap);
    }

    static void CopyBody(MethodBody dest, MethodBody src, ModuleDefinition target)
    {
        
        foreach (var v in src.Variables)
            dest.Variables.Add(new VariableDefinition(target.ImportReference(v.VariableType)));

        
        
        var ctor = typeof(Instruction).GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .First(c => c.GetParameters().Length == 2 && c.GetParameters()[0].ParameterType == typeof(OpCode));
        var map = new System.Collections.Generic.Dictionary<Instruction, Instruction>();
        foreach (var ins in src.Instructions)
        {
            var newIns = (Instruction)ctor.Invoke(new object[] { ins.OpCode, null });
            map[ins] = newIns;
            dest.Instructions.Add(newIns);
        }

        
        for (int i = 0; i < src.Instructions.Count; i++)
        {
            var srcIns = src.Instructions[i];
            var newIns = dest.Instructions[i];
            var op = srcIns.Operand;
            if (op is Instruction targetIns)
                newIns.Operand = map[targetIns];
            else if (op is Instruction[] targets)
                newIns.Operand = targets.Select(t => map[t]).ToArray();
            else
                newIns.Operand = ImportOperand(op, target);
        }

        
        foreach (var eh in src.ExceptionHandlers)
        {
            var neh = new ExceptionHandler(eh.HandlerType)
            {
                TryStart = map[eh.TryStart],
                TryEnd = map[eh.TryEnd],
                HandlerStart = map[eh.HandlerStart],
                HandlerEnd = map[eh.HandlerEnd],
            };
            if (eh.CatchType != null) neh.CatchType = target.ImportReference(eh.CatchType);
            dest.ExceptionHandlers.Add(neh);
        }
    }

    static object ImportOperand(object operand, ModuleDefinition target)
    {
        if (operand == null) return null;
        if (operand is MethodReference mr)
        {
            if (IsModScope(mr.DeclaringType))
            {
                var lt = target.GetType(mr.DeclaringType.FullName);
                if (lt != null)
                {
                    var lm = lt.Methods.FirstOrDefault(x => x.FullName == mr.FullName);
                    if (lm != null) return lm;
                }
            }
            return target.ImportReference(mr);
        }
        if (operand is TypeReference tr)
        {
            if (IsModScope(tr))
            {
                var lt = target.GetType(tr.FullName);
                if (lt != null) return lt;
            }
            return target.ImportReference(tr);
        }
        if (operand is FieldReference fr)
        {
            if (IsModScope(fr.DeclaringType))
            {
                var lt = target.GetType(fr.DeclaringType.FullName);
                if (lt != null)
                {
                    var lf = lt.Fields.FirstOrDefault(x => x.Name == fr.Name);
                    if (lf != null) return lf;
                }
            }
            return target.ImportReference(fr);
        }
        if (operand is string || operand is int || operand is long || operand is float ||
            operand is double || operand is byte || operand is short || operand is bool)
            return operand;
        return operand;
    }

    
    
    static bool IsModScope(TypeReference tr)
    {
        if (tr == null) return false;
        if (tr.Scope is AssemblyNameReference anr) return anr.Name == "PvzheMod";
        if (tr.Scope is ModuleDefinition md) return md.Name == "PvzheMod.dll";
        return false;
    }

    static string ScopeName(TypeReference tr)
    {
        if (tr == null) return "null";
        if (tr.Scope is AssemblyNameReference anr) return "asm:" + anr.Name;
        if (tr.Scope is ModuleDefinition md) return "mod:" + md.Name;
        return "other:" + tr.Scope;
    }

    
    static void InjectFrame(ModuleDefinition main, ModuleDefinition mod, string typeName, string methodName)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (method == null || method.Body == null) { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName); return; }

        var first = method.Body.Instructions[0];
        if (first.OpCode == OpCodes.Call && first.Operand is MethodReference mr0 && mr0.Name == "OnFrame")
        {
            Console.WriteLine(typeName + "." + methodName + " 已注入过，跳过");
            return;
        }

        var il = method.Body.GetILProcessor();
        
        var modGc = mod.GetType("PvzheMod.GlobalColor");
        if (modGc == null) { Console.WriteLine("警告: mod 里找不到 PvzheMod.GlobalColor"); return; }
        var onFrame = modGc.Methods.FirstOrDefault(x => x.Name == "OnFrame");
        if (onFrame == null) { Console.WriteLine("警告: 找不到 GlobalColor.OnFrame"); return; }
        var onFrameRef = main.ImportReference(onFrame);

        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(onFrameRef)));
        Console.WriteLine("已注入 " + typeName + "." + methodName + " 开头 -> [PvzheMod]GlobalColor.OnFrame");
    }

    
    
    static void InjectForceDrawThrottle(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("ResourceManager");
        if (t == null) { Console.WriteLine("警告: 找不到 ResourceManager"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "LoadBuiltInRoot" && x.HasBody);
        if (method == null) { Console.WriteLine("警告: 找不到 ResourceManager.LoadBuiltInRoot"); return; }
        if (HasInjectedCall(method, "ForceDrawThrottled")) { Console.WriteLine("LoadBuiltInRoot 强制绘制已注入，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var fd = gc.Methods.FirstOrDefault(x => x.Name == "ForceDrawThrottled" && x.IsStatic);
        if (fd == null) { Console.WriteLine("警告: 找不到 ForceDrawThrottled"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(fd)));
        Console.WriteLine("已注入 ResourceManager.LoadBuiltInRoot -> 强制绘制节流(每8资源)");
    }

    
    
    
    
    
    
    
    static void InjectLazyCharacterScene(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("ResourceManager");
        if (t == null) { Console.WriteLine("警告: 找不到 ResourceManager"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }

        
        var m1 = t.Methods.FirstOrDefault(x => x.Name == "LoadUniquePackedSceneRoots" && x.HasBody);
        var f1 = gc.Methods.FirstOrDefault(x => x.Name == "TryLazyCharacterSceneRoots" && x.IsStatic);
        if (m1 == null || f1 == null)
        {
            Console.WriteLine(m1 == null ? "跳过懒加载①（无 LoadUniquePackedSceneRoots）" : "警告: 找不到 TryLazyCharacterSceneRoots");
        }
        else if (HasInjectedCall(m1, "TryLazyCharacterSceneRoots")) Console.WriteLine("懒加载①已注入，跳过");
        else if (f1.Parameters.Count != 2)
        {
            Console.WriteLine("警告: TryLazyCharacterSceneRoots 签名不符（应为 2 参），跳过①");
        }
        else
        {
            var f1Ref = main.ImportReference(f1);
            var il1 = m1.Body.GetILProcessor();
            var first1 = m1.Body.Instructions[0];
            var popAndOrig = il1.Create(OpCodes.Pop);
            il1.InsertBefore(first1, il1.Create(OpCodes.Ldarg_1));   
            il1.InsertBefore(first1, il1.Create(OpCodes.Ldarg_2));   
            il1.InsertBefore(first1, il1.Create(OpCodes.Call, f1Ref));
            il1.InsertBefore(first1, il1.Create(OpCodes.Dup));
            il1.InsertBefore(first1, il1.Create(OpCodes.Brfalse_S, popAndOrig));
            il1.InsertBefore(first1, il1.Create(OpCodes.Ret));
            il1.InsertBefore(first1, popAndOrig);
            Console.WriteLine("已注入 LoadUniquePackedSceneRoots -> 角色场景懒加载(占位替代)");
        }

        
        var m2 = t.Methods.FirstOrDefault(x => x.Name == "GetCharacterScene" && x.HasBody);
        var f2 = gc.Methods.FirstOrDefault(x => x.Name == "EnsureCharacterSceneLoaded" && x.IsStatic);
        if (m2 == null || f2 == null)
        {
            Console.WriteLine(m2 == null ? "跳过懒加载②（无 GetCharacterScene）" : "警告: 找不到 EnsureCharacterSceneLoaded");
        }
        else if (HasInjectedCall(m2, "EnsureCharacterSceneLoaded")) Console.WriteLine("懒加载②已注入，跳过");
        else if (f2.Parameters.Count != 1)
        {
            Console.WriteLine("警告: EnsureCharacterSceneLoaded 签名不符（应为 1 参），跳过②");
        }
        else
        {
            var f2Ref = main.ImportReference(f2);
            var il2 = m2.Body.GetILProcessor();
            var first2 = m2.Body.Instructions[0];
            il2.InsertBefore(first2, il2.Create(OpCodes.Ldarg_1));   
            il2.InsertBefore(first2, il2.Create(OpCodes.Call, f2Ref));
            Console.WriteLine("已注入 GetCharacterScene -> 用到时才加载角色资源");
        }
    }

    
    
    
    
    static void InjectPrewarmResourceRoots(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("ResourceManager");
        if (t == null) { Console.WriteLine("警告: 找不到 ResourceManager"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "LoadUniqueResourceRoots" && x.HasBody);
        if (method == null)
        {
            Console.WriteLine(t.Methods.Any(x => x.Name == "LoadCoreResourcesOnMainThread")
                ? "警告: 0.28 架构但找不到 LoadUniqueResourceRoots（注入点变了，需重新核对）"
                : "跳过 LoadUniqueResourceRoots 预热（0.27 及更早无此方法）");
            return;
        }
        if (HasInjectedCall(method, "PrewarmResourceRoots")) { Console.WriteLine("LoadUniqueResourceRoots 预热已注入，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var pw = gc.Methods.FirstOrDefault(x => x.Name == "PrewarmResourceRoots" && x.IsStatic);
        if (pw == null) { Console.WriteLine("警告: 找不到 PrewarmResourceRoots（mod 里被删了？）"); return; }
        
        if (pw.Parameters.Count != 1 || pw.Parameters[0].ParameterType.Name != "IReadOnlyList`1")
        {
            Console.WriteLine("警告: PrewarmResourceRoots 签名不符（应为 1 个 IReadOnlyList<string> 参数），跳过注入");
            return;
        }
        var pwRef = main.ImportReference(pw);
        var il = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));   
        il.InsertBefore(first, il.Create(OpCodes.Call, pwRef));
        Console.WriteLine("已注入 ResourceManager.LoadUniqueResourceRoots -> 线程化预热");
    }

    
    
    
    static void InjectResourceLoadThrottle(ModuleDefinition main)
    {
        var t = main.GetType("ResourceManager");
        if (t == null) { Console.WriteLine("警告: 找不到 ResourceManager"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "RunResourceLoadOnMainThread" && x.HasBody);
        if (method == null)
        {
            
            
            
            Console.WriteLine(t.Methods.Any(x => x.Name == "LoadCoreResourcesOnMainThread")
                ? "跳过 RunResourceLoadOnMainThread 节流（0.28+ 新加载架构已废弃此后台通道）"
                : "警告: 找不到 RunResourceLoadOnMainThread");
            return;
        }
        if (HasInjectedCall(method, "Sleep")) { Console.WriteLine("节流已注入过，跳过"); return; }
        Instruction branchTarget = null;
        var insns = method.Body.Instructions;
        for (int i = 0; i < insns.Count; i++)
        {
            if (insns[i].OpCode == OpCodes.Call && insns[i].Operand is MethodReference mr && mr.Name == "get_CurrentManagedThreadId")
            {
                for (int j = i + 1; j < insns.Count; j++)
                {
                    if (insns[j].OpCode == OpCodes.Bne_Un || insns[j].OpCode == OpCodes.Bne_Un_S)
                    {
                        branchTarget = insns[j].Operand as Instruction;
                        break;
                    }
                }
                break;
            }
        }
        if (branchTarget == null) { Console.WriteLine("警告: 未找到非主线程分支起点"); return; }
        var threadSleep = main.ImportReference(typeof(System.Threading.Thread).GetMethod("Sleep", new[] { typeof(int) }));
        if (threadSleep == null) { Console.WriteLine("警告: 找不到 Thread.Sleep"); return; }
        var il = method.Body.GetILProcessor();
        
        il.InsertBefore(branchTarget, il.Create(OpCodes.Ldc_I4, 3));
        il.InsertBefore(branchTarget, il.Create(OpCodes.Call, threadSleep));
        Console.WriteLine("已注入 RunResourceLoadOnMainThread 节流(3ms)");
    }

    
    
    
    
    
    
    
    static void InjectCharacterLoadThrottle(ModuleDefinition main)
    {
        var t = main.GetType("ResourceManager");
        if (t == null) { Console.WriteLine("警告: 找不到 ResourceManager"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "RunCharacterBackgroundWorkerLane" && x.HasBody);
        if (method == null)
        {
            
            
            Console.WriteLine(t.Methods.Any(x => x.Name == "LoadUniquePackedSceneRoots")
                ? "跳过 RunCharacterBackgroundWorkerLane 节流（0.28+ 角色资源已改主线程加载，无后台 worker）"
                : "警告: 找不到 RunCharacterBackgroundWorkerLane");
            return;
        }
        
        Instruction target = null;
        foreach (var ins in method.Body.Instructions)
        {
            if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr && mr.Name == "TryLoadCharacterTaskContinuously")
            {
                target = ins;
                break;
            }
        }
        if (target == null) { Console.WriteLine("警告: 未找到 TryLoadCharacterTaskContinuously 调用"); return; }
        var threadSleep = main.ImportReference(typeof(System.Threading.Thread).GetMethod("Sleep", new[] { typeof(int) }));
        if (threadSleep == null) { Console.WriteLine("警告: 找不到 Thread.Sleep"); return; }
        var il = method.Body.GetILProcessor();
        
        il.InsertBefore(target, il.Create(OpCodes.Ldc_I4, 10));
        il.InsertBefore(target, il.Create(OpCodes.Call, threadSleep));
        Console.WriteLine("已注入 RunCharacterBackgroundWorkerLane 角色节流(10ms/任务, worker线程)");
    }

    
    static void InjectCharm(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("TowerDefenseCharacter");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseCharacter"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "BatchProcessUpdate" && !x.IsStatic && x.HasBody);
        if (method == null) { Console.WriteLine("警告: 找不到 TowerDefenseCharacter.BatchProcessUpdate"); return; }
        if (HasInjectedCall(method, "ApplyCharmPatch")) { Console.WriteLine("BatchProcessUpdate 魅惑已注入，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var charm = gc.Methods.FirstOrDefault(x => x.Name == "ApplyCharmPatch");
        if (charm == null) { Console.WriteLine("警告: 找不到 ApplyCharmPatch"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(charm)));
        Console.WriteLine("已注入 BatchProcessUpdate 魅惑");
    }

    
    
    
    static void InjectCharmImmuneBypass(ModuleDefinition main)
    {
        int total = 0;
        var targets = new (string type, string method)[]
        {
            ("HypnosesComponent", "Hypnoses"),
            ("TowerDefenseCharacterBuffHypnoses", "Enter"),
            ("TowerDefenseZombie", "Hypnoses"),
        };
        foreach (var (tn, mn) in targets)
        {
            var t = main.GetType(tn);
            if (t == null) { Console.WriteLine("警告: 找不到 " + tn); continue; }
            var m = t.Methods.FirstOrDefault(x => x.HasBody && x.Name == mn);
            if (m == null) { Console.WriteLine("警告: 找不到 " + tn + "." + mn); continue; }
            var il = m.Body.Instructions.ToList();
            bool hit = false;
            for (int i = 0; i < il.Count; i++)
            {
                
                bool is8 = il[i].OpCode == OpCodes.Ldc_I4_8
                        || (il[i].OpCode == OpCodes.Ldc_I4 && il[i].Operand is int vv && vv == 8);
                if (is8 && i + 1 < il.Count && il[i + 1].OpCode == OpCodes.And)
                {
                    
                    bool ok = false;
                    for (int j = i - 1; j >= 0 && j >= i - 6; j--)
                    {
                        if (il[j].OpCode == OpCodes.Ldfld && il[j].Operand is Mono.Cecil.FieldReference fr && fr.Name == "unUseBuffFlags") { ok = true; break; }
                        if (il[j].OpCode == OpCodes.Ldloc || il[j].OpCode == OpCodes.Stloc || il[j].OpCode == OpCodes.Stfld) break;
                    }
                    if (ok) { il[i].OpCode = OpCodes.Ldc_I4_0; hit = true; total++; }
                }
            }
            Console.WriteLine(hit ? ("已去除 " + tn + "." + mn + " 魅惑免疫检查") : (tn + "." + mn + " 未找到免疫位"));
        }
        Console.WriteLine("魅惑免疫检查处理 " + total + " 处");
    }

    
    
    static void InjectShovel(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("TowerDefenseCellInstance");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseCellInstance"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "Shovel" && !x.IsStatic && x.HasBody);
        if (method == null) { Console.WriteLine("警告: 找不到 TowerDefenseCellInstance.Shovel"); return; }
        if (HasInjectedCall(method, "OnCellShovel")) { Console.WriteLine("Shovel 铲子已注入，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var hook = gc.Methods.FirstOrDefault(x => x.Name == "OnCellShovel");
        if (hook == null) { Console.WriteLine("警告: 找不到 OnCellShovel"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(hook)));
        Console.WriteLine("已注入 Shovel -> OnCellShovel");
    }

    
    
    
    static void InjectBulletTrack(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("BulletField");
        if (t == null) { Console.WriteLine("警告: 找不到 BulletField"); return; }
        var spawn = t.Methods.FirstOrDefault(x => x.Name == "Spawn" && !x.IsStatic && x.HasBody && x.Parameters.Count == 1);
        if (spawn == null) { Console.WriteLine("警告: 找不到 BulletField.Spawn"); return; }
        if (HasInjectedCall(spawn, "ShouldTrackBullets")) { Console.WriteLine("BulletField.Spawn 子弹追踪/随机已注入，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var should = gc.Methods.FirstOrDefault(x => x.Name == "ShouldTrackBullets");
        if (should == null) { Console.WriteLine("警告: 找不到 ShouldTrackBullets"); return; }
        var dataType = main.GetType("BulletData");
        if (dataType == null) { Console.WriteLine("警告: 找不到 BulletData"); return; }
        var trackOpen = dataType.Fields.FirstOrDefault(x => x.Name == "trackOpen");
        if (trackOpen == null) { Console.WriteLine("警告: 找不到 BulletData.trackOpen"); return; }
        var first = spawn.Body.Instructions[0];
        var il = spawn.Body.GetILProcessor();
        
        
        
        
        
        
        var skip = il.Create(OpCodes.Nop);
        var bma = gc.Methods.FirstOrDefault(x => x.Name == "BulletModsActive");
        if (bma == null) { Console.WriteLine("警告: 找不到 BulletModsActive"); return; }
        
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(bma)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse, skip));
        
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Ldfld, trackOpen));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(should)));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Stfld, trackOpen));
        Console.WriteLine("已注入 BulletField.Spawn 子弹追踪");
        
        var tsiField = dataType.Fields.FirstOrDefault(x => x.Name == "trackSearchInterval");
        var tsi = gc.Methods.FirstOrDefault(x => x.Name == "TrackIntervalOverride");
        if (tsiField != null && tsi != null)
        {
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Ldfld, tsiField));
            il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(tsi)));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Stfld, tsiField));
            Console.WriteLine("已注入 BulletField.Spawn 追踪间隔(每帧重搜)");
        }
        
        var speedField = dataType.Fields.FirstOrDefault(x => x.Name == "speed" && x.FieldType.FullName == "System.Single");
        var rs = gc.Methods.FirstOrDefault(x => x.Name == "RandomizeSpeed");
        if (speedField != null && rs != null)
        {
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Ldfld, speedField));
            il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(rs)));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Stfld, speedField));
            Console.WriteLine("已注入 BulletField.Spawn 子弹速度随机");
        }
        
        
        var configField = dataType.Fields.FirstOrDefault(x => x.Name == "config");
        var rpc = gc.Methods.FirstOrDefault(x => x.Name == "RandomProjectileConfig");
        if (configField != null && rpc != null)
        {
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Ldfld, configField));
            il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(rpc)));
            il.InsertBefore(first, il.Create(OpCodes.Castclass, configField.FieldType));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Stfld, configField));
            Console.WriteLine("已注入 BulletField.Spawn 随机子弹种类");
        }
        
        
        il.InsertBefore(first, skip);
    }

    
    
    
    
    
    
    
    
    static void InjectPvpPlantBan(ModuleDefinition main, ModuleDefinition mod)
    {
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        int n = 0;
        var chkAt = gc.Methods.FirstOrDefault(x => x.Name == "ShouldBlockPlantAt");
        if (chkAt != null) n += InjectNullIfBlockedAt(main, mod, chkAt);
        else Console.WriteLine("警告: 找不到 ShouldBlockPlantAt");
        var chk = gc.Methods.FirstOrDefault(x => x.Name == "ShouldBlockThisPlant");
        if (chk != null) n += InjectNullIfBlockedPlain(main, "TowerDefensePacketConfig", "Plant", chk);
        else Console.WriteLine("警告: 找不到 ShouldBlockThisPlant");
        Console.WriteLine("已注入 对战禁卡/分区拦截 " + n + " 处");
    }

    
    
    
    
    static void InjectPvpImmunity(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("TowerDefenseCharacter");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseCharacter"); return; }
        var np = mod.GetType("PvzheMod.NetPvp");
        if (np == null) { Console.WriteLine("警告: 找不到 PvzheMod.NetPvp"); return; }
        int n = 0;

        var charm = np.Methods.FirstOrDefault(x => x.Name == "ShouldBlockCharm");
        if (charm != null)
        {
            foreach (var m in t.Methods.Where(x => x.Name == "Hypnoses" && !x.IsStatic && x.HasBody && x.Parameters.Count >= 1).ToList())
            {
                if (HasInjectedCall(m, "ShouldBlockCharm")) continue;
                var il = m.Body.GetILProcessor();
                var first = m.Body.Instructions[0];
                il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(charm)));
                il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                il.InsertBefore(first, il.Create(OpCodes.Ret));
                n++;
            }
        }
        else Console.WriteLine("警告: 找不到 NetPvp.ShouldBlockCharm");

        var hard = np.Methods.FirstOrDefault(x => x.Name == "ShouldImmuneHardControl");
        if (hard != null)
        {
            foreach (var m in t.Methods.Where(x => x.Name == "get_IsHardControlImmune" && !x.IsStatic && x.HasBody && x.Parameters.Count == 0).ToList())
            {
                if (HasInjectedCall(m, "ShouldImmuneHardControl")) continue;
                var il = m.Body.GetILProcessor();
                var first = m.Body.Instructions[0];
                il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(hard)));
                il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_1));
                il.InsertBefore(first, il.Create(OpCodes.Ret));
                n++;
            }
        }
        else Console.WriteLine("警告: 找不到 NetPvp.ShouldImmuneHardControl");

        Console.WriteLine("已注入 对战免疫（魅惑/硬控）" + n + " 处");
    }

    
    
    static int InjectNullIfBlockedAt(ModuleDefinition main, ModuleDefinition mod, MethodReference chk)
    {
        var t = main.GetType("TowerDefenseInGamePacketShow");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow"); return 0; }
        int n = 0;
        foreach (var m in t.Methods.Where(x => x.Name == "Plant" && !x.IsStatic && x.HasBody &&
                 x.Parameters.Count >= 1 && x.Parameters[0].ParameterType.FullName == "Godot.Vector2I").ToList())
        {
            if (HasInjectedCall(m, "ShouldBlockPlantAt")) continue;
            var il = m.Body.GetILProcessor();
            var first = m.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(chk)));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
            il.InsertBefore(first, il.Create(OpCodes.Ldnull));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            n++;
        }
        return n;
    }

    
    
    static int InjectNullIfBlockedPlain(ModuleDefinition main, string typeName, string methodName, MethodReference chk)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return 0; }
        int n = 0;
        foreach (var m in t.Methods.Where(x => x.Name == methodName && !x.IsStatic && x.HasBody).ToList())
        {
            if (HasInjectedCall(m, "ShouldBlockThisPlant")) continue;
            var il = m.Body.GetILProcessor();
            var first = m.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(chk)));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
            il.InsertBefore(first, il.Create(OpCodes.Ldnull));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            n++;
        }
        return n;
    }

    
    
    
    
    static void InjectPlantColumn(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("TowerDefenseInGamePacketShow");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow"); return; }
        var plant = t.Methods.FirstOrDefault(x => x.Name == "Plant" && !x.IsStatic && x.HasBody &&
            x.Parameters.Count >= 1 && x.Parameters[0].ParameterType.FullName == "Godot.Vector2I");
        if (plant == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow.Plant(Vector2I,...)"); return; }
        if (HasInjectedCall(plant, "OnPlantPlaced")) { Console.WriteLine("TowerDefenseInGamePacketShow.Plant 种列已注入，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var op = gc.Methods.FirstOrDefault(x => x.Name == "OnPlantPlaced");
        if (op == null) { Console.WriteLine("警告: 找不到 OnPlantPlaced"); return; }
        var first = plant.Body.Instructions[0];
        var il = plant.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(op)));
        Console.WriteLine("已注入 TowerDefenseInGamePacketShow.Plant 种列");
    }

    
    
    
    static void InjectPacketPlantRandom(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("TowerDefenseInGamePacketShow");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var cb = gc.Methods.FirstOrDefault(x => x.Name == "OnPacketAboutToPlant");
        if (cb == null) { Console.WriteLine("警告: 找不到 OnPacketAboutToPlant"); return; }
        var plant = t.Methods.FirstOrDefault(x => x.Name == "Plant" && !x.IsStatic && x.HasBody &&
            x.Parameters.Count >= 1 && x.Parameters[0].ParameterType.FullName == "Godot.Vector2I");
        if (plant == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow.Plant"); return; }
        if (HasInjectedCall(plant, "OnPacketAboutToPlant")) { Console.WriteLine("TowerDefenseInGamePacketShow.Plant 卡牌随机已注入，跳过"); return; }
        var first = plant.Body.Instructions[0];
        var il = plant.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(cb)));
        Console.WriteLine("已注入 TowerDefenseInGamePacketShow.Plant 卡牌砸前随机");
    }

    
    
    static void InjectExplodeTrick(ModuleDefinition main, ModuleDefinition mod, string hookName, string label, string[] typeNames)
    {
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 GameCheats"); return; }
        var hook = gc.Methods.FirstOrDefault(x => x.Name == hookName);
        if (hook == null) { Console.WriteLine("警告: 找不到 " + hookName); return; }
        foreach (var tn in typeNames)
        {
            var t = main.GetType(tn);
            if (t == null) { Console.WriteLine("警告: 找不到 " + tn); continue; }
            var ex = t.Methods.FirstOrDefault(x => x.Name == "Explode" && !x.IsStatic && x.HasBody && x.Parameters.Count == 0);
            if (ex == null) { Console.WriteLine("警告: 找不到 " + tn + ".Explode"); continue; }
            if (HasInjectedCall(ex, hookName)) { Console.WriteLine(tn + ".Explode 已注入，跳过"); continue; }
            var first = ex.Body.Instructions[0];
            var il = ex.Body.GetILProcessor();
            
            
            var skip = il.Create(OpCodes.Nop);
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(hook)));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            il.InsertBefore(first, skip);
            Console.WriteLine("已注入 " + tn + ".Explode " + label);
        }
    }

    
    static void InjectPresentBoxTrick(ModuleDefinition main, ModuleDefinition mod)
    {
        InjectExplodeTrick(main, mod, "OnPresentBoxExplode", "礼盒篡改",
            new string[] { "TowerDefensePlantPresentBox", "TowerDefensePlantPresentBoxGreen" });
    }

    
    
    
    static void InjectRandomPacketPlantTrick(ModuleDefinition main, ModuleDefinition mod)
    {
        InjectExplodeTrick(main, mod, "OnRandomPacketPlantExplode", "抽卡植物篡改",
            new string[] { "TowerDefensePlantBYWZ", "TowerDefensePlantLuckyBlover", "TowerDefensePlantGardenSet",
                           "TowerDefensePlantUpgradebean", "TowerDefensePlantLampShroom", "TowerDefensePlantMagicBean" });
    }

    
    
    
    static void InjectVaseBreakRandom(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("VaseContentComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 VaseContentComponent"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var cb = gc.Methods.FirstOrDefault(x => x.Name == "OnVaseAboutToBreak");
        if (cb == null) { Console.WriteLine("警告: 找不到 OnVaseAboutToBreak"); return; }
        var ds = t.Methods.FirstOrDefault(x => x.Name == "DestroySet" && !x.IsStatic && x.HasBody);
        if (ds == null) { Console.WriteLine("警告: 找不到 VaseContentComponent.DestroySet"); return; }
        if (HasInjectedCall(ds, "OnVaseAboutToBreak")) { Console.WriteLine("VaseContentComponent.DestroySet 罐子随机已注入，跳过"); return; }
        var first = ds.Body.Instructions[0];
        var il = ds.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(cb)));
        Console.WriteLine("已注入 VaseContentComponent.DestroySet 罐子砸前随机");
    }

    
    
    
    static void InjectNoAttackAndNoMove(ModuleDefinition main, ModuleDefinition mod)
    {
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }

        
        
        InjectVoidReturnIf(main, mod, gc, "FireComponent", "IdleProcessing", "ShouldPlantNoAttack");

        
        
        var ac = main.GetType("AttackComponent");
        if (ac != null)
        {
            var canAttackNoArg = ac.Methods.FirstOrDefault(x => x.Name == "CanAttack" && !x.IsStatic && x.HasBody && x.Parameters.Count == 0);
            if (canAttackNoArg == null || canAttackNoArg.ReturnType.MetadataType != Mono.Cecil.MetadataType.Boolean)
                Console.WriteLine("警告: 找不到 AttackComponent.CanAttack() 无参");
            else
                InjectReturnFalseIfInstance2(main, gc, ac, canAttackNoArg, "ShouldZombieNoAttack!this");
            
            var canAttackArg = ac.Methods.FirstOrDefault(x => x.Name == "CanAttack" && !x.IsStatic && x.HasBody && x.Parameters.Count == 1 && x.Parameters[0].ParameterType.MetadataType == Mono.Cecil.MetadataType.Boolean);
            if (canAttackArg == null || canAttackArg.ReturnType.MetadataType != Mono.Cecil.MetadataType.Boolean)
                Console.WriteLine("警告: 找不到 AttackComponent.CanAttack(bool) 带参");
            else
                InjectReturnFalseIfInstance2(main, gc, ac, canAttackArg, "ShouldZombieNoAttack!this");
        }
        else Console.WriteLine("警告: 找不到 AttackComponent");

        
        
        
        
        InjectVoidReturnIf(main, mod, gc, "TowerDefenseZombie", "BatchUpdate", "ShouldZombieNoMove!this");
        InjectVoidReturnIf(main, mod, gc, "TowerDefenseZombie", "BatchUpdateValidated", "ShouldZombieNoMove!this");
        InjectVoidReturnIf(main, mod, gc, "GroundMoveComponent", "BatchUpdate", "ShouldZombieNoMove!this");
        InjectVoidReturnIf(main, mod, gc, "GroundMoveComponent", "BatchUpdateValidated", "ShouldZombieNoMove!this");
        InjectVoidReturnIf(main, mod, gc, "TowerDefenseZombieBalloon", "FlyProcessing", "ShouldZombieNoMove!this");
    }

    
    
    static void InjectReturnFalseIfInstance2(ModuleDefinition main, TypeDefinition gc, TypeDefinition t, MethodDefinition method, string checkMethodName)
    {
        if (method == null || method.ReturnType.MetadataType != Mono.Cecil.MetadataType.Boolean) return;
        bool passThis = checkMethodName.EndsWith("!this");
        string checkName = passThis ? checkMethodName.Substring(0, checkMethodName.Length - 5) : checkMethodName;
        if (HasInjectedCall(method, checkName)) { Console.WriteLine(t.Name + "." + method.Name + " 已注入，跳过"); return; }
        var check = gc.Methods.FirstOrDefault(x => x.Name == checkName);
        if (check == null) { Console.WriteLine("警告: 找不到 " + checkName); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        var skip = il.Create(OpCodes.Nop);
        if (passThis) il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(check)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 " + t.Name + "." + method.Name + " (" + checkName + ")");
    }

    
    
    static void InjectReturnFalseIfInstance(ModuleDefinition main, ModuleDefinition mod, TypeDefinition gc, string typeName, string methodName, string checkMethodName)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName && !x.IsStatic && x.HasBody);
        if (method == null || method.ReturnType.MetadataType != Mono.Cecil.MetadataType.Boolean)
        { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName + " (bool)"); return; }
        bool passThis = checkMethodName.EndsWith("!this");
        string checkName = passThis ? checkMethodName.Substring(0, checkMethodName.Length - 5) : checkMethodName;
        if (HasInjectedCall(method, checkName)) { Console.WriteLine(typeName + "." + methodName + " 已注入，跳过"); return; }
        var check = gc.Methods.FirstOrDefault(x => x.Name == checkName);
        if (check == null) { Console.WriteLine("警告: 找不到 " + checkName); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        var skip = il.Create(OpCodes.Nop);
        if (passThis) il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(check)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 " + typeName + "." + methodName + " (" + checkName + ")");
    }

    
    
    static void InjectVoidReturnIf(ModuleDefinition main, ModuleDefinition mod, TypeDefinition gc, string typeName, string methodName, string checkMethodName)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName && !x.IsStatic && x.HasBody);
        if (method == null || method.ReturnType.MetadataType != Mono.Cecil.MetadataType.Void)
        { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName + " (void)"); return; }
        bool passThis = checkMethodName.EndsWith("!this");
        string checkName = passThis ? checkMethodName.Substring(0, checkMethodName.Length - 5) : checkMethodName;
        if (HasInjectedCall(method, checkName)) { Console.WriteLine(typeName + "." + methodName + " 已注入，跳过"); return; }
        var check = gc.Methods.FirstOrDefault(x => x.Name == checkName);
        if (check == null) { Console.WriteLine("警告: 找不到 " + checkName); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        var skip = il.Create(OpCodes.Nop);
        if (passThis)
        {
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0)); 
        }
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(check)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 " + typeName + "." + methodName + " (" + checkName + ")");
    }

    
    
    
    static void InjectInstantGrow(ModuleDefinition main, ModuleDefinition mod, TypeDefinition gc)
    {
        var check = gc.Methods.FirstOrDefault(x => x.Name == "ShouldInstantGrow");
        if (check == null) { Console.WriteLine("警告: 找不到 ShouldInstantGrow"); return; }
        var t = main.GetType("GrowUpComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 GrowUpComponent"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "PhysicsProcess" && !x.IsStatic && x.HasBody);
        if (method == null) { Console.WriteLine("警告: 找不到 GrowUpComponent.PhysicsProcess"); return; }
        if (HasInjectedCall(method, "ShouldInstantGrow")) { Console.WriteLine("GrowUpComponent.PhysicsProcess 秒成长已注入，跳过"); return; }
        var timerField = t.Fields.FirstOrDefault(f => f.Name == "timer");
        if (timerField == null) { Console.WriteLine("警告: 找不到 GrowUpComponent.timer 字段"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        var skip = il.Create(OpCodes.Nop);
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(check)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_R4, float.MaxValue));
        il.InsertBefore(first, il.Create(OpCodes.Stfld, timerField));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 GrowUpComponent.PhysicsProcess 秒成长");
    }

    
    
    static void InjectNoSleep(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("SleepComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 SleepComponent"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "CanSleep" && !x.IsStatic && x.HasBody);
        if (method == null) { Console.WriteLine("警告: 找不到 SleepComponent.CanSleep"); return; }
        if (HasInjectedCall(method, "ShouldPreventSleep")) { Console.WriteLine("SleepComponent.CanSleep 已注入，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var sp = gc.Methods.FirstOrDefault(x => x.Name == "ShouldPreventSleep");
        if (sp == null) { Console.WriteLine("警告: 找不到 ShouldPreventSleep"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        var skip = il.Create(OpCodes.Nop);
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(sp)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 SleepComponent.CanSleep 蘑菇不睡");
    }

    
    
    static void InjectFogHide(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("TowerDefenseFog");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseFog"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "SetCanVisible" && !x.IsStatic && x.HasBody && x.Parameters.Count == 1);
        if (method == null) { Console.WriteLine("警告: 找不到 TowerDefenseFog.SetCanVisible"); return; }
        if (HasInjectedCall(method, "ShouldBlockFogVisible")) { Console.WriteLine("TowerDefenseFog.SetCanVisible 迷雾拦截已注入，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var sbf = gc.Methods.FirstOrDefault(x => x.Name == "ShouldBlockFogVisible");
        if (sbf == null) { Console.WriteLine("警告: 找不到 ShouldBlockFogVisible"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        var skip = il.Create(OpCodes.Nop);
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(sbf)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 TowerDefenseFog.SetCanVisible 迷雾拦截(强制隐藏)");
    }

    
    
    static void InjectForceUsable(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("TowerDefenseInGamePacketShow");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var force = gc.Methods.FirstOrDefault(x => x.Name == "ForcePacketUsable");
        if (force == null) { Console.WriteLine("警告: 找不到 ForcePacketUsable"); return; }
        foreach (var mn in new string[] { "_PhysicsProcess", "ApplyCachedRuntimeAvailability" })
        {
            var method = t.Methods.FirstOrDefault(x => x.Name == mn && !x.IsStatic && x.HasBody);
            if (method == null) { Console.WriteLine("警告: 找不到 " + mn); continue; }
            if (HasInjectedCall(method, "ForcePacketUsable")) { Console.WriteLine(mn + " 已注入，跳过"); continue; }
            var first = method.Body.Instructions[0];
            var il = method.Body.GetILProcessor();
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(force)));
            Console.WriteLine("已注入 " + mn + " 无冷却强制清除");
        }
    }

    
    static void InjectNoCooldown(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("TowerDefenseInGamePacketShow");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "set_coldDownOpen" && !x.IsStatic && x.HasBody &&
            x.Parameters.Count == 1 && x.Parameters[0].ParameterType.FullName == "System.Boolean");
        if (method == null) { Console.WriteLine("警告: 找不到 set_coldDownOpen"); return; }
        if (method.Body.Instructions[0].OpCode == OpCodes.Ldarg_1)
        {
            Console.WriteLine("set_coldDownOpen 已注入，跳过");
            return;
        }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var skip = gc.Methods.FirstOrDefault(x => x.Name == "ShouldSkipCooldownSet");
        if (skip == null) { Console.WriteLine("警告: 找不到 ShouldSkipCooldownSet"); return; }
        var first = method.Body.Instructions[0];
        var last = method.Body.Instructions[method.Body.Instructions.Count - 1];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(skip)));
        il.InsertBefore(first, il.Create(OpCodes.Brtrue_S, last));
        Console.WriteLine("已注入 set_coldDownOpen 无冷却");
    }

    
    static void InjectReturnZeroIf(ModuleDefinition main, ModuleDefinition mod, string typeName, string methodName, string checkMethodName)
    {
        InjectReturnValueIf(main, mod, typeName, methodName, checkMethodName, 0);
    }

    
    
    static void InjectReturnValueIf(ModuleDefinition main, ModuleDefinition mod, string typeName, string methodName, string checkMethodName, int value)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (method == null || method.Body == null) { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName); return; }
        if (HasInjectedCall(method, checkMethodName)) { Console.WriteLine(typeName + "." + methodName + " 已注入开关，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var check = gc.Methods.FirstOrDefault(x => x.Name == checkMethodName);
        if (check == null) { Console.WriteLine("警告: 找不到 " + checkMethodName); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(check)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4, value));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        Console.WriteLine("已注入 " + typeName + "." + methodName + " 开关(开则返回" + value + ")");
    }

    
    
    static void InjectReturnTrueIf(ModuleDefinition main, ModuleDefinition mod, string typeName, string methodName, string checkMethodName)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (method == null || method.Body == null) { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName); return; }
        if (HasInjectedCall(method, checkMethodName)) { Console.WriteLine(typeName + "." + methodName + " 已注入开关，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var check = gc.Methods.FirstOrDefault(x => x.Name == checkMethodName);
        if (check == null) { Console.WriteLine("警告: 找不到 " + checkMethodName); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(check)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_1));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        Console.WriteLine("已注入 " + typeName + "." + methodName + " 开关(开则 true)");
    }

    
    static void InjectReturnFalseIf(ModuleDefinition main, ModuleDefinition mod, string typeName, string methodName, string checkMethodName)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (method == null || method.Body == null) { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName); return; }
        if (HasInjectedCall(method, checkMethodName)) { Console.WriteLine(typeName + "." + methodName + " 已注入开关，跳过"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var check = gc.Methods.FirstOrDefault(x => x.Name == checkMethodName);
        if (check == null) { Console.WriteLine("警告: 找不到 " + checkMethodName); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(check)));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        Console.WriteLine("已注入 " + typeName + "." + methodName + " 开关(开则 false)");
    }

    
    static void InjectReturnTrue(ModuleDefinition main, ModuleDefinition mod, string typeName, string methodName)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (method == null || method.Body == null) { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName); return; }
        var first = method.Body.Instructions[0];
        if (first.OpCode == OpCodes.Ldc_I4_1 && first.Next != null && first.Next.OpCode == OpCodes.Ret)
        {
            Console.WriteLine(typeName + "." + methodName + " 已打补丁，跳过");
            return;
        }
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_1));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        Console.WriteLine("已补丁 " + typeName + "." + methodName + " 恒返回 true");
    }

    
    static void InjectReturnFalse(ModuleDefinition main, ModuleDefinition mod, string typeName, string methodName)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (method == null || method.Body == null) { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName); return; }
        var first = method.Body.Instructions[0];
        if (first.OpCode == OpCodes.Ldc_I4_0 && first.Next != null && first.Next.OpCode == OpCodes.Ret)
        {
            Console.WriteLine(typeName + "." + methodName + " 已打补丁，跳过");
            return;
        }
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        Console.WriteLine("已补丁 " + typeName + "." + methodName + " 恒返回 false");
    }

    
    static bool HasInjectedCall(MethodDefinition method, string methodName)
    {
        int n = 0;
        foreach (var ins in method.Body.Instructions)
        {
            if (n++ > 8) break;
            if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference mr && mr.Name == methodName)
                return true;
        }
        return false;
    }

    
    
    static void InjectAttackSpeedPatch(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("AttackComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 AttackComponent"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var accel = gc.Methods.FirstOrDefault(x => x.Name == "AccelerateTimer");
        if (accel == null) { Console.WriteLine("警告: 找不到 AccelerateTimer"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "BatchUpdateValidated" && !x.IsStatic && x.HasBody && x.Parameters.Count >= 1);
        if (method == null) { Console.WriteLine("警告: 找不到 BatchUpdateValidated"); return; }
        if (HasInjectedCall(method, "AccelerateTimer")) { Console.WriteLine("BatchUpdateValidated 攻速加速已注入，跳过"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(accel)));
        Console.WriteLine("已注入 BatchUpdateValidated 攻速加速(独立timer)");
    }

    
    static void InjectFireSpeedPatch(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("FireComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 FireComponent"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var accel = gc.Methods.FirstOrDefault(x => x.Name == "AccelerateFireTimer");
        if (accel == null) { Console.WriteLine("警告: 找不到 AccelerateFireTimer"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "PhysicsProcessValidated" && !x.IsStatic && x.HasBody && x.Parameters.Count >= 1);
        if (method == null) { Console.WriteLine("警告: 找不到 FireComponent.PhysicsProcessValidated"); return; }
        if (HasInjectedCall(method, "AccelerateFireTimer")) { Console.WriteLine("FireComponent 射速加速已注入，跳过"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(accel)));
        Console.WriteLine("已注入 FireComponent.PhysicsProcessValidated 射速加速(独立timer)");
    }

    
    static void InjectCannonNoCooldownPatch(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("CannonComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 CannonComponent"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var tick = gc.Methods.FirstOrDefault(x => x.Name == "CannonNoCooldownTick");
        if (tick == null) { Console.WriteLine("警告: 找不到 CannonNoCooldownTick"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "TickRestTimer" && !x.IsStatic && x.HasBody && x.Parameters.Count >= 1);
        if (method == null) { Console.WriteLine("警告: 找不到 CannonComponent.TickRestTimer"); return; }
        if (HasInjectedCall(method, "CannonNoCooldownTick")) { Console.WriteLine("炮类无冷却已注入，跳过"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(tick)));
        Console.WriteLine("已注入 CannonComponent.TickRestTimer 炮类无冷却");
    }

    
    
    static void InjectInstanceDamageScaling(ModuleDefinition main, ModuleDefinition mod)
    {
        var t = main.GetType("TowerDefenseCharacterInstance");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseCharacterInstance"); return; }
        var gc = mod.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var scaleD = gc.Methods.FirstOrDefault(x => x.Name == "ScaleDamageInstance");
        var blocked = gc.Methods.FirstOrDefault(x => x.Name == "IsDamageBlockedInstance");
        if (scaleD == null || blocked == null) { Console.WriteLine("警告: 找不到 ScaleDamageInstance/IsDamageBlockedInstance"); return; }

        foreach (var method in t.Methods)
        {
            if (!method.HasBody || method.IsStatic || method.Parameters.Count < 1) continue;
            if (method.Name == "Health") continue;   
            if (method.Name.StartsWith("set_") || method.Name.StartsWith("get_")) continue;  
            var p0 = method.Parameters[0];
            var pt = p0.ParameterType.FullName;
            if (pt == "System.Double")
            {
                
                if (method.ReturnType.MetadataType != Mono.Cecil.MetadataType.Double) continue;
                
                if (HasInjectedCall(method, "ScaleDamageInstance")) { Console.WriteLine(method.Name + " 已注入缩放，跳过"); continue; }
                var first = method.Body.Instructions[0];
                var il = method.Body.GetILProcessor();
                il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
                il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(scaleD)));
                il.InsertBefore(first, il.Create(OpCodes.Starg_S, p0));
                Console.WriteLine("已注入 " + method.Name + " 伤害缩放");
            }
            else if (pt != null && (pt.Contains("AttackConfig") || pt.Contains("ProjectileHitInfo") || pt.Contains("TowerDefenseProjectile")))
            {
                
                if (method.ReturnType.MetadataType != Mono.Cecil.MetadataType.Double) continue;
                
                if (HasInjectedCall(method, "IsDamageBlockedInstance")) { Console.WriteLine(method.Name + " 已注入屏蔽，跳过"); continue; }
                var first = method.Body.Instructions[0];
                var il = method.Body.GetILProcessor();
                il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                il.InsertBefore(first, il.Create(OpCodes.Call, main.ImportReference(blocked)));
                il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                il.InsertBefore(first, il.Create(OpCodes.Ldc_R8, 0.0));
                il.InsertBefore(first, il.Create(OpCodes.Ret));
                Console.WriteLine("已注入 " + method.Name + " 无敌屏蔽");
            }
        }
    }
}
