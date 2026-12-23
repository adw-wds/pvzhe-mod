using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;









class Program
{
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    
    static string gameDir = Environment.GetEnvironmentVariable("PVZHE_GAME_DIR") is { Length: > 0 } envDir
        ? envDir
        : @"PATH_TO_GAME_DATA";
    static string mainPath = Path.Combine(gameDir, "PlantsVsZombies.dll");
    static string backupPath = mainPath + ".bak";
    static string modPath = @"mod\PvzheMod\bin\Release\net8.0\PvzheMod.dll";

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

        
        if (args.Length > 1 && args[0] == "dump")
        {
            var rx = new System.Text.RegularExpressions.Regex(args[1], System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var dr2 = new DefaultAssemblyResolver();
            dr2.AddSearchDirectory(gameDir);
            using (var m = ModuleDefinition.ReadModule(mainPath, new ReaderParameters { AssemblyResolver = dr2 }))
            {
                int n = 0;
                foreach (var t in m.Types) DumpType(t, rx, ref n);
                Console.WriteLine("== 共 " + n + " 个 ==");
            }
            return 0;
        }

        static void DumpType(TypeDefinition t, System.Text.RegularExpressions.Regex rx, ref int n)
        {
            try
            {
                foreach (var meth in t.Methods)
                {
                    if (!rx.IsMatch(t.Name + "." + meth.Name)) continue;
                    var ps = string.Join(", ", meth.Parameters.Select(p => p.ParameterType.Name + " " + p.Name));
                    Console.WriteLine(t.FullName + "::" + meth.Name + "(" + ps + ") -> " + meth.ReturnType.Name +
                                      (meth.IsStatic ? "  [static]" : "") + (meth.HasBody ? "" : "  [无body]"));
                    n++;
                }
                foreach (var nt in t.NestedTypes) DumpType(nt, rx, ref n);
            }
            catch { }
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

        
        if (File.Exists(backupPath))
        {
            File.Copy(backupPath, mainPath, true);
            Console.WriteLine("已从 .bak 恢复干净主程序集");
        }

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(gameDir);
        var rp = new ReaderParameters { AssemblyResolver = resolver, ReadWrite = false };

        using (var main = ModuleDefinition.ReadModule(mainPath, rp))
        using (var mod = ModuleDefinition.ReadModule(modPath, rp))
        {
            
            MergeTypes(main, mod);

            
            
            
            
            RedirectModRefs(main);

            
            ScanBadIL(main);

            
            InjectFrame(main, "SceneManager", "_PhysicsProcess");
            InjectFrame(main, "MainMenu", "_PhysicsProcess");

            
            InjectReturnTrueIf(main, "TowerDefenseCellInstance", "CanPacketPlant", "ShouldIgnorePlantLimit");

            
            InjectReturnTrueIf(main, "LightDetectionComponent", "CheckShow", "ShouldVaseESP");

            
            InjectReturnTrueIf(main, "TowerDefensePacketConfig", "Unlock", "ShouldUnlockAll");
            InjectReturnTrueIf(main, "GlobalFeatureManager", "IsUnlocked", "ShouldUnlockAll");
            
            InjectReturnTrueIf(main, "TowerDefenseInGamePacketShow", "HasRequiredPlantCover", "ShouldUnlockAll");

            
            InjectReturnFalse(main, "TowerDefensePacketConfig", "IsLimitGridNum");

            
            InjectPlantColumn(main);

            
            
            
            InjectPvpPlantBan(main);

            
            InjectPvpImmunity(main);

            
            
            InjectReturnZeroIf(main, "TowerDefensePacketConfig", "GetCostRise", "ShouldNoCostRise");
            InjectReturnZeroIf(main, "TowerDefensePacketConfig", "GetCost", "ShouldZeroCost");
            InjectReturnZeroIf(main, "TowerDefensePacketConfig", "GetCostBeforeModifiers", "ShouldZeroCost");
            InjectReturnZeroIf(main, "TowerDefensePacketConfig", "GetWavePointCost", "ShouldZeroCost");

            
            InjectReturnValueIf(main, "TowerDefenseLevelConfig", "get_packetBankMethod", "ShouldForceChoose", 1);

            
            
            
            
            
            

            
            
            
            
            InjectAttackSpeedPatch(main);

            
            
            
            
            InjectFireSpeedPatch(main);

            
            
            
            InjectCannonNoCooldownPatch(main);

            
            InjectInstanceDamageScaling(main);

            
            InjectNoCooldown(main);
            InjectForceUsable(main);

            
            InjectShovel(main);

            
            
            
            InjectCharm(main);

            
            InjectCharmImmuneBypass(main);

            
            
            
            
            

            
            InjectNoSleep(main);

            
            InjectFogHide(main);

            
            InjectVaseBreakRandom(main);

            
            
            InjectPacketPlantRandom(main);

            
            
            InjectNoAttackAndNoMove(main);

            
            InjectInstantGrow(main);

            
            
            InjectPresentBoxTrick(main);
            InjectRandomPacketPlantTrick(main);

            
            
            
            
            InjectResourceLoadThrottle(main);
            
            InjectForceDrawThrottle(main);
            
            
            
            

            
            
            
            InjectCharacterLoadThrottle(main);

            
            
            
            InjectCharacterSceneHook(main);

            
            ScanBadIL(main);

            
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

    
    
    static void ScanBadIL(ModuleDefinition m)
    {
        Console.WriteLine("== ScanBadIL START ==");
        int bad = 0;
        foreach (var t in m.Types)
            ScanBadType(t, ref bad);
        Console.WriteLine("== ScanBadIL DONE, bad=" + bad + " ==");
    }

    static void ScanBadType(TypeDefinition t, ref int bad)
    {
        try
        {
            foreach (var meth in t.Methods)
            {
                if (!meth.HasBody) continue;
                foreach (var ins in meth.Body.Instructions)
                {
                    var op = ins.OpCode;
                    if (op == OpCodes.Call || op == OpCodes.Callvirt || op == OpCodes.Newobj ||
                        op == OpCodes.Ldftn || op == OpCodes.Ldvirtftn || op == OpCodes.Jmp)
                    {
                        if (!(ins.Operand is MethodReference))
                        {
                            Console.WriteLine("  坏指令[" + t.FullName + "." + meth.Name + "] " + op + " 操作数=" +
                                (ins.Operand != null ? ins.Operand.GetType().Name + " " + ins.Operand.ToString() : "null"));
                            bad++;
                        }
                    }
                }
            }
            foreach (var nt in t.NestedTypes) ScanBadType(nt, ref bad);
        }
        catch { }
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
        
        int remain = 0;
        foreach (var t in target.Types.ToList())
            ScanRemainingRefs(t, target, ref remain);
        Console.WriteLine("扫描剩余 PvzheMod 引用: " + remain + " 处");
        
        
        foreach (var ar in target.AssemblyReferences.ToList())
            if (ar.Name == "PvzheMod")
            {
                target.AssemblyReferences.Remove(ar);
                Console.WriteLine("已移除 PvzheMod AssemblyRef");
            }
        foreach (var mr in target.ModuleReferences.ToList())
            if (mr.Name == "PvzheMod.dll")
            {
                target.ModuleReferences.Remove(mr);
                Console.WriteLine("已移除 PvzheMod ModuleRef");
            }
    }

    
    static void ScanRemainingRefs(TypeDefinition t, ModuleDefinition target, ref int remain)
    {
        try
        {
            int tmp = 0;
            if (t.BaseType != null && RedirectRef(t.BaseType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[BaseType]: " + t.FullName + " -> " + t.BaseType.FullName); }
            foreach (var intf in t.Interfaces)
                if (RedirectRef(intf.InterfaceType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[接口]: " + t.FullName + " -> " + intf.InterfaceType.FullName); }
            foreach (var gp in t.GenericParameters)
                foreach (var c in gp.Constraints)
                    if (RedirectRef(c.ConstraintType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[类型泛型约束]: " + t.FullName); }
            foreach (var ca in t.CustomAttributes)
                if (RedirectRef(ca.AttributeType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[类型特性]: " + t.FullName + " -> " + ca.AttributeType.FullName); }
            foreach (var f in t.Fields)
                if (RedirectRef(f.FieldType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[字段]: " + t.FullName + " -> " + f.FieldType.FullName); }
            foreach (var p in t.Properties)
                if (RedirectRef(p.PropertyType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[属性]: " + t.FullName + " -> " + p.PropertyType.FullName); }
            foreach (var e in t.Events)
                if (RedirectRef(e.EventType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[事件]: " + t.FullName + " -> " + e.EventType.FullName); }
            foreach (var m in t.Methods)
            {
                if (RedirectRef(m.ReturnType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[返回]: " + t.FullName + "." + m.Name); }
                foreach (var p in m.Parameters)
                    if (RedirectRef(p.ParameterType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[参数]: " + t.FullName + "." + m.Name + " p=" + p.ParameterType.FullName); }
                foreach (var gp in m.GenericParameters)
                    foreach (var c in gp.Constraints)
                        if (RedirectRef(c.ConstraintType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[方法泛型约束]: " + t.FullName + "." + m.Name); }
                foreach (var ca in m.CustomAttributes)
                    if (RedirectRef(ca.AttributeType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[方法特性]: " + t.FullName + "." + m.Name); }
                if (!m.HasBody) continue;
                foreach (var ins in m.Body.Instructions)
                {
                    var op = ins.Operand;
                    try
                    {
                        if (op is MethodReference mr)
                        {
                            if (RedirectRef(mr.DeclaringType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[call]: " + t.FullName + "." + m.Name + " -> " + mr.FullName); }
                            if (RedirectRef(mr.ReturnType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[call返回]: " + t.FullName + "." + m.Name + " -> " + mr.FullName); }
                            foreach (var p in mr.Parameters)
                                if (RedirectRef(p.ParameterType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[call参数]: " + t.FullName + "." + m.Name + " -> " + mr.FullName); }
                        }
                        else if (op is FieldReference fr)
                        {
                            if (RedirectRef(fr.DeclaringType, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[ldfld]: " + t.FullName + "." + m.Name + " -> " + fr.FullName); }
                        }
                        else if (op is TypeReference tr)
                        {
                            if (RedirectRef(tr, target, ref tmp) != null) { remain++; Console.WriteLine("  残留[类型操作数]: " + t.FullName + "." + m.Name + " -> " + tr.FullName); }
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }
        foreach (var nt in t.NestedTypes)
            ScanRemainingRefs(nt, target, ref remain);
    }

    static void RedirectType(TypeDefinition t, ModuleDefinition target, ref int fixedCount)
    {
        try
        {
            
            var br = RedirectRef(t.BaseType, target, ref fixedCount);
            if (br != null) t.BaseType = br;
            foreach (var intf in t.Interfaces.ToList())
            {
                var ir = RedirectRef(intf.InterfaceType, target, ref fixedCount);
                if (ir != null) intf.InterfaceType = ir;
            }
            
            foreach (var gp in t.GenericParameters)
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
                    
                    
                    foreach (var ins in m.Body.Instructions)
                    {
                        var op = ins.Operand;
                        try
                        {
                            if (op is MethodReference mr2)
                            {
                                var ndt = RedirectRef(mr2.DeclaringType, target, ref fixedCount);
                                if (ndt != null && !ReferenceEquals(ndt, mr2.DeclaringType))
                                    ins.Operand = RedirectMethodRef(mr2, ndt, target, ref fixedCount);
                            }
                            else if (op is FieldReference fr2)
                            {
                                var ndt = RedirectRef(fr2.DeclaringType, target, ref fixedCount);
                                if (ndt != null && !ReferenceEquals(ndt, fr2.DeclaringType))
                                    ins.Operand = new FieldReference(fr2.Name, RedirectRef(fr2.FieldType, target, ref fixedCount) ?? target.ImportReference(fr2.FieldType), ndt);
                            }
                            else if (op is TypeReference tr2)
                            {
                                var ntr = RedirectRef(tr2, target, ref fixedCount);
                                if (ntr != null) ins.Operand = ntr;
                            }
                        }
                        catch { }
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
                bool changed = el != null;
                var n = new GenericInstanceType(el ?? git.ElementType);
                foreach (var a in git.GenericArguments)
                {
                    var ar = RedirectRef(a, target, ref fixedCount);
                    if (ar != null) changed = true;
                    n.GenericArguments.Add(ar ?? a);
                }
                return changed ? n : null;   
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

    
    static MethodReference RedirectMethodRef(MethodReference mr, TypeReference newDeclaring, ModuleDefinition target, ref int fixedCount)
    {
        try
        {
            var rt = RedirectRef(mr.ReturnType, target, ref fixedCount) ?? target.ImportReference(mr.ReturnType);
            var nmr = new MethodReference(mr.Name, rt, newDeclaring)
            {
                HasThis = mr.HasThis,
                ExplicitThis = mr.ExplicitThis,
                CallingConvention = mr.CallingConvention,
            };
            foreach (var p in mr.Parameters)
            {
                var pt = RedirectRef(p.ParameterType, target, ref fixedCount) ?? target.ImportReference(p.ParameterType);
                nmr.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, pt));
            }
            foreach (var gp in mr.GenericParameters)
                nmr.GenericParameters.Add(new GenericParameter(gp.Name, nmr));
            if (mr is GenericInstanceMethod gim)
            {
                var ngim = new GenericInstanceMethod(nmr);
                foreach (var a in gim.GenericArguments)
                {
                    var ar = RedirectRef(a, target, ref fixedCount) ?? target.ImportReference(a);
                    ngim.GenericArguments.Add(ar);
                }
                fixedCount++;
                return ngim;
            }
            fixedCount++;
            return nmr;
        }
        catch { return mr; }
    }

    static void CreateTypeRec(ModuleDefinition target, TypeDefinition src, TypeDefinition parent,
        System.Collections.Generic.Dictionary<string, TypeDefinition> typeMap)
    {
        if (src.FullName == "<Module>") return;
        var existing = target.GetType(src.FullName);
        if (existing != null)
        {
            if (src.Name == "<PrivateImplementationDetails>")
            {
                
                
                
                Console.WriteLine("合并 <PrivateImplementationDetails> 数据字段: " + src.Fields.Count);
                MergePidFields(target, existing, src);
                typeMap[src.FullName] = existing;
            }
            else
            {
                Console.WriteLine("类型已存在，跳过: " + src.FullName);
            }
            return;
        }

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

    
    
    
    static void MergePidFields(ModuleDefinition target, TypeDefinition existing, TypeDefinition src)
    {
        
        foreach (var nested in src.NestedTypes)
        {
            if (existing.NestedTypes.Any(x => x.Name == nested.Name)) continue;
            var nn = new TypeDefinition(nested.Namespace, nested.Name, nested.Attributes,
                nested.BaseType != null ? target.ImportReference(nested.BaseType) : null);
            nn.IsExplicitLayout = nested.IsExplicitLayout;
            nn.PackingSize = nested.PackingSize;
            nn.ClassSize = nested.ClassSize;
            foreach (var f in nested.Fields)
            {
                var nf = new FieldDefinition(f.Name, f.Attributes, target.ImportReference(f.FieldType));
                if (f.HasConstant) nf.Constant = f.Constant;
                if (f.InitialValue != null) nf.InitialValue = f.InitialValue;
                nn.Fields.Add(nf);
            }
            existing.NestedTypes.Add(nn);
        }
        
        foreach (var f in src.Fields)
        {
            if (existing.Fields.Any(x => x.Name == f.Name)) continue;
            var nf = new FieldDefinition(f.Name, f.Attributes, target.ImportReference(f.FieldType));
            if (f.HasConstant) nf.Constant = f.Constant;
            if (f.InitialValue != null) nf.InitialValue = f.InitialValue;
            existing.Fields.Add(nf);
        }
        Console.WriteLine("  PID 合并后字段数: " + existing.Fields.Count + " / 嵌套: " + existing.NestedTypes.Count);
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
                    
                    
                    int dc = 0;
                    return RedirectMethodRef(mr, lt, target, ref dc);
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

    
    static void InjectFrame(ModuleDefinition main, string typeName, string methodName)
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
        var gcType = main.GetType("PvzheMod.FrameDriver");
        if (gcType == null) { Console.WriteLine("警告: 找不到 PvzheMod.FrameDriver"); return; }
        var onFrame = gcType.Methods.FirstOrDefault(x => x.Name == "OnFrame");
        if (onFrame == null) { Console.WriteLine("警告: 找不到 FrameDriver.OnFrame"); return; }

        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, onFrame));
        Console.WriteLine("已注入 " + typeName + "." + methodName + " 开头 -> GlobalColor.OnFrame");
    }

    
    
    
    
    static void InjectForceDrawThrottle(ModuleDefinition main)
    {
        var t = main.GetType("ResourceManager");
        if (t == null) { Console.WriteLine("警告: 找不到 ResourceManager"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "LoadBuiltInRoot" && x.HasBody);
        if (method == null) { Console.WriteLine("警告: 找不到 ResourceManager.LoadBuiltInRoot"); return; }
        if (HasInjectedCall(method, "ForceDrawThrottled")) { Console.WriteLine("LoadBuiltInRoot 强制绘制已注入，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var fd = gc.Methods.FirstOrDefault(x => x.Name == "ForceDrawThrottled" && x.IsStatic);
        if (fd == null) { Console.WriteLine("警告: 找不到 ForceDrawThrottled"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Call, fd));
        Console.WriteLine("已注入 ResourceManager.LoadBuiltInRoot -> 强制绘制节流(每8资源)");
    }

    
    
    
    
    
    
    static void InjectCharacterSceneHook(ModuleDefinition main)
    {
        var t = main.GetType("ResourceManager");
        if (t == null) { Console.WriteLine("警告: 找不到 ResourceManager"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }

        var m2 = t.Methods.FirstOrDefault(x => x.Name == "GetCharacterScene" && x.HasBody);
        var f2 = gc.Methods.FirstOrDefault(x => x.Name == "EnsureCharacterSceneLoaded" && x.IsStatic);
        if (m2 == null || f2 == null)
        {
            Console.WriteLine(m2 == null ? "跳过角色场景钩子（无 GetCharacterScene）" : "警告: 找不到 EnsureCharacterSceneLoaded");
        }
        else if (HasInjectedCall(m2, "EnsureCharacterSceneLoaded")) Console.WriteLine("角色场景钩子已注入，跳过");
        else if (f2.Parameters.Count != 1) Console.WriteLine("警告: EnsureCharacterSceneLoaded 签名不符（应为 1 参），跳过");
        else
        {
            var il2 = m2.Body.GetILProcessor();
            var first2 = m2.Body.Instructions[0];
            il2.InsertBefore(first2, il2.Create(OpCodes.Ldarg_1));   
            il2.InsertBefore(first2, il2.Create(OpCodes.Call, f2));
            Console.WriteLine("已注入 GetCharacterScene -> 自定义场景写入(真二创)");
        }
    }

    
    
    
    
    
    
    static void InjectPrewarmResourceRoots(ModuleDefinition main)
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
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var pw = gc.Methods.FirstOrDefault(x => x.Name == "PrewarmResourceRoots" && x.IsStatic);
        if (pw == null) { Console.WriteLine("警告: 找不到 PrewarmResourceRoots（mod 里被删了？）"); return; }
        
        if (pw.Parameters.Count != 1 || pw.Parameters[0].ParameterType.Name != "IReadOnlyList`1")
        {
            Console.WriteLine("警告: PrewarmResourceRoots 签名不符（应为 1 个 IReadOnlyList<string> 参数），跳过注入");
            return;
        }
        var il = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));   
        il.InsertBefore(first, il.Create(OpCodes.Call, pw));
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
                : "警告: 找不到 ResourceManager.RunResourceLoadOnMainThread");
            return;
        }
        if (HasInjectedCall(method, "Sleep")) { Console.WriteLine("RunResourceLoadOnMainThread 节流已注入过，跳过"); return; }
        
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
        Console.WriteLine("已注入 ResourceManager.RunResourceLoadOnMainThread -> 加载节流(10ms/资源, 非主线程分支)");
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

    
    static void InjectCharm(ModuleDefinition main)
    {
        var t = main.GetType("TowerDefenseCharacter");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseCharacter"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "BatchProcessUpdate" && !x.IsStatic && x.HasBody);
        if (method == null) { Console.WriteLine("警告: 找不到 TowerDefenseCharacter.BatchProcessUpdate"); return; }
        if (HasInjectedCall(method, "ApplyCharmPatch")) { Console.WriteLine("BatchProcessUpdate 魅惑已注入，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var charm = gc.Methods.FirstOrDefault(x => x.Name == "ApplyCharmPatch");
        if (charm == null) { Console.WriteLine("警告: 找不到 ApplyCharmPatch"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, charm));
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

    
    
    static void InjectShovel(ModuleDefinition main)
    {
        var t = main.GetType("TowerDefenseCellInstance");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseCellInstance"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "Shovel" && !x.IsStatic && x.HasBody);
        if (method == null) { Console.WriteLine("警告: 找不到 TowerDefenseCellInstance.Shovel"); return; }
        if (HasInjectedCall(method, "OnCellShovel")) { Console.WriteLine("Shovel 铲子已注入，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var hook = gc.Methods.FirstOrDefault(x => x.Name == "OnCellShovel");
        if (hook == null) { Console.WriteLine("警告: 找不到 OnCellShovel"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, hook));
        Console.WriteLine("已注入 Shovel -> OnCellShovel");
    }

    
    
    
    static void InjectBulletTrack(ModuleDefinition main)
    {
        var t = main.GetType("BulletField");
        if (t == null) { Console.WriteLine("警告: 找不到 BulletField"); return; }
        var spawn = t.Methods.FirstOrDefault(x => x.Name == "Spawn" && !x.IsStatic && x.HasBody && x.Parameters.Count == 1);
        if (spawn == null) { Console.WriteLine("警告: 找不到 BulletField.Spawn"); return; }
        if (HasInjectedCall(spawn, "ShouldTrackBullets")) { Console.WriteLine("BulletField.Spawn 子弹追踪/随机已注入，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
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
        
        il.InsertBefore(first, il.Create(OpCodes.Call, bma));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse, skip));
        
        var origLocal = new VariableDefinition(main.TypeSystem.Boolean);
        spawn.Body.Variables.Add(origLocal);
        
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Ldfld, trackOpen));
        il.InsertBefore(first, il.Create(OpCodes.Stloc, origLocal));
        
        il.InsertBefore(first, il.Create(OpCodes.Ldloc, origLocal));
        il.InsertBefore(first, il.Create(OpCodes.Call, should));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Stfld, trackOpen));
        Console.WriteLine("已注入 BulletField.Spawn 子弹追踪(保留原值)");
        
        
        var tsiField = dataType.Fields.FirstOrDefault(x => x.Name == "trackSearchInterval");
        var tsi = gc.Methods.FirstOrDefault(x => x.Name == "TrackIntervalOverride");
        if (tsiField != null && tsi != null)
        {
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));       
            il.InsertBefore(first, il.Create(OpCodes.Ldflda, tsiField));  
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Ldfld, tsiField));   
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Ldfld, trackOpen));  
            il.InsertBefore(first, il.Create(OpCodes.Ldloc, origLocal));  
            il.InsertBefore(first, il.Create(OpCodes.Call, tsi));
            il.InsertBefore(first, il.Create(OpCodes.Stind_I4));
            Console.WriteLine("已注入 BulletField.Spawn 追踪间隔(条件重搜)");
        }
        
        var speedField = dataType.Fields.FirstOrDefault(x => x.Name == "speed" && x.FieldType.FullName == "System.Single");
        var rs = gc.Methods.FirstOrDefault(x => x.Name == "RandomizeSpeed");
        if (speedField != null && rs != null)
        {
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Ldfld, speedField));
            il.InsertBefore(first, il.Create(OpCodes.Call, rs));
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
            il.InsertBefore(first, il.Create(OpCodes.Call, rpc));
            il.InsertBefore(first, il.Create(OpCodes.Castclass, configField.FieldType));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Stfld, configField));
            Console.WriteLine("已注入 BulletField.Spawn 随机子弹种类");
        }
        
        
        il.InsertBefore(first, skip);
    }

    
    
    
    
    
    
    
    
    
    
    
    static void InjectPvpImmunity(ModuleDefinition main)
    {
        var t = main.GetType("TowerDefenseCharacter");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseCharacter"); return; }
        var np = main.GetType("PvzheMod.NetPvp");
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
                il.InsertBefore(first, il.Create(OpCodes.Call, charm));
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
                il.InsertBefore(first, il.Create(OpCodes.Call, hard));
                il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_1));
                il.InsertBefore(first, il.Create(OpCodes.Ret));
                n++;
            }
        }
        else Console.WriteLine("警告: 找不到 NetPvp.ShouldImmuneHardControl");

        Console.WriteLine("已注入 对战免疫（魅惑/硬控）" + n + " 处");
    }

    
    
    
    
    
    
    
    
    
    
    
    
    
    static void InjectPvpPlantBan(ModuleDefinition main)
    {
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        int n = 0;

        
        
        
        var chkAt = gc.Methods.FirstOrDefault(x => x.Name == "ShouldBlockPlantAt");
        if (chkAt != null) n += InjectReturnNullIfBlocked2(main, "TowerDefenseInGamePacketShow", "Plant", chkAt);
        else Console.WriteLine("警告: 找不到 ShouldBlockPlantAt");

        
        var chk = gc.Methods.FirstOrDefault(x => x.Name == "ShouldBlockThisPlant");
        if (chk != null) n += InjectReturnNullIfBlocked(main, "TowerDefensePacketConfig", "Plant", chk);
        else Console.WriteLine("警告: 找不到 ShouldBlockThisPlant");

        Console.WriteLine("已注入 对战禁卡/分区拦截 " + n + " 处");
    }

    
    
    
    static int InjectReturnNullIfBlocked2(ModuleDefinition main, string typeName, string methodName, MethodReference chk)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return 0; }
        int n = 0;
        foreach (var m in t.Methods.Where(x => x.Name == methodName && !x.IsStatic && x.HasBody &&
                 x.Parameters.Count >= 1 && x.Parameters[0].ParameterType.FullName == "Godot.Vector2I").ToList())
        {
            if (HasInjectedCall(m, "ShouldBlockPlantAt")) continue;
            var il = m.Body.GetILProcessor();
            var first = m.Body.Instructions[0];
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
            il.InsertBefore(first, il.Create(OpCodes.Call, chk));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
            il.InsertBefore(first, il.Create(OpCodes.Ldnull));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            n++;
        }
        return n;
    }

    
    
    
    static int InjectReturnNullIfBlocked(ModuleDefinition main, string typeName, string methodName, MethodReference chk)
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
            il.InsertBefore(first, il.Create(OpCodes.Call, chk));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
            il.InsertBefore(first, il.Create(OpCodes.Ldnull));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            n++;
        }
        return n;
    }

    
    
    
    
    static void InjectPlantColumn(ModuleDefinition main)
    {
        var t = main.GetType("TowerDefenseInGamePacketShow");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow"); return; }
        var plant = t.Methods.FirstOrDefault(x => x.Name == "Plant" && !x.IsStatic && x.HasBody &&
            x.Parameters.Count >= 1 && x.Parameters[0].ParameterType.FullName == "Godot.Vector2I");
        if (plant == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow.Plant(Vector2I,...)"); return; }
        if (HasInjectedCall(plant, "OnPlantPlaced")) { Console.WriteLine("TowerDefenseInGamePacketShow.Plant 种列已注入，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var op = gc.Methods.FirstOrDefault(x => x.Name == "OnPlantPlaced");
        if (op == null) { Console.WriteLine("警告: 找不到 OnPlantPlaced"); return; }
        var first = plant.Body.Instructions[0];
        var il = plant.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Call, op));
        Console.WriteLine("已注入 TowerDefenseInGamePacketShow.Plant 种列");
    }

    
    
    
    static void InjectPacketPlantRandom(ModuleDefinition main)
    {
        var t = main.GetType("TowerDefenseInGamePacketShow");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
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
        il.InsertBefore(first, il.Create(OpCodes.Call, cb));
        Console.WriteLine("已注入 TowerDefenseInGamePacketShow.Plant 卡牌砸前随机");
    }

    
    
    
    static void InjectVaseBreakRandom(ModuleDefinition main)
    {
        var t = main.GetType("VaseContentComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 VaseContentComponent"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var cb = gc.Methods.FirstOrDefault(x => x.Name == "OnVaseAboutToBreak");
        if (cb == null) { Console.WriteLine("警告: 找不到 OnVaseAboutToBreak"); return; }
        var ds = t.Methods.FirstOrDefault(x => x.Name == "DestroySet" && !x.IsStatic && x.HasBody);
        if (ds == null) { Console.WriteLine("警告: 找不到 VaseContentComponent.DestroySet"); return; }
        if (HasInjectedCall(ds, "OnVaseAboutToBreak")) { Console.WriteLine("VaseContentComponent.DestroySet 罐子随机已注入，跳过"); return; }
        var first = ds.Body.Instructions[0];
        var il = ds.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, cb));
        Console.WriteLine("已注入 VaseContentComponent.DestroySet 罐子砸前随机");
    }

    
    
    
    static void InjectNoAttackAndNoMove(ModuleDefinition main)
    {
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }

        
        
        InjectVoidReturnIf(main, gc, "FireComponent", "IdleProcessing", "ShouldPlantNoAttack");

        
        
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

        
        
        
        
        
        
        InjectVoidReturnIf(main, gc, "TowerDefenseZombie", "BatchUpdate", "ShouldZombieNoMove!this");
        InjectVoidReturnIf(main, gc, "TowerDefenseZombie", "BatchUpdateValidated", "ShouldZombieNoMove!this");
        InjectVoidReturnIf(main, gc, "GroundMoveComponent", "BatchUpdate", "ShouldZombieNoMove!this");
        InjectVoidReturnIf(main, gc, "GroundMoveComponent", "BatchUpdateValidated", "ShouldZombieNoMove!this");
        InjectVoidReturnIf(main, gc, "TowerDefenseZombieBalloon", "FlyProcessing", "ShouldZombieNoMove!this");

        
        InjectVoidReturnIf(main, gc, "TowerDefenseZombieBoss", "HeadExitedEntered", "ShouldBossNoBow");
        
        InjectVoidReturnIf(main, gc, "ImpThrowerComponent", "SpawnImp", "ShouldNoThrowImp");

        
        
        
        
        
        foreach (var awardType in new[] { "TowerDefenseControlNew", "TowerDefenseLevelControl", "TowerDefenseControl" })
            InjectVoidReturnIf(main, gc, awardType, "AwardCreate", "ShouldBlockClientAward");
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
        il.InsertBefore(first, il.Create(OpCodes.Call, check));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 " + t.Name + "." + method.Name + " (" + checkName + ")");
    }

    
    
    static void InjectReturnFalseIfInstance(ModuleDefinition main, TypeDefinition gc, string typeName, string methodName, string checkMethodName)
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
        il.InsertBefore(first, il.Create(OpCodes.Call, check));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 " + typeName + "." + methodName + " (" + checkName + ")");
    }

    
    
    static void InjectVoidReturnIf(ModuleDefinition main, TypeDefinition gc, string typeName, string methodName, string checkMethodName)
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
        il.InsertBefore(first, il.Create(OpCodes.Call, check));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 " + typeName + "." + methodName + " (" + checkName + ")");
    }

    
    
    static void InjectNoSleep(ModuleDefinition main)
    {
        var t = main.GetType("SleepComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 SleepComponent"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "CanSleep" && !x.IsStatic && x.HasBody);
        if (method == null) { Console.WriteLine("警告: 找不到 SleepComponent.CanSleep"); return; }
        if (HasInjectedCall(method, "ShouldPreventSleep")) { Console.WriteLine("SleepComponent.CanSleep 已注入，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var sp = gc.Methods.FirstOrDefault(x => x.Name == "ShouldPreventSleep");
        if (sp == null) { Console.WriteLine("警告: 找不到 ShouldPreventSleep"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        var skip = il.Create(OpCodes.Nop);
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, sp));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 SleepComponent.CanSleep 蘑菇不睡");
    }

    
    
    static void InjectFogHide(ModuleDefinition main)
    {
        var t = main.GetType("TowerDefenseFog");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseFog"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "SetCanVisible" && !x.IsStatic && x.HasBody && x.Parameters.Count == 1);
        if (method == null) { Console.WriteLine("警告: 找不到 TowerDefenseFog.SetCanVisible"); return; }
        if (HasInjectedCall(method, "ShouldBlockFogVisible")) { Console.WriteLine("TowerDefenseFog.SetCanVisible 迷雾拦截已注入，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var sbf = gc.Methods.FirstOrDefault(x => x.Name == "ShouldBlockFogVisible");
        if (sbf == null) { Console.WriteLine("警告: 找不到 ShouldBlockFogVisible"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        var skip = il.Create(OpCodes.Nop);
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Call, sbf));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 TowerDefenseFog.SetCanVisible 迷雾拦截(强制隐藏)");
    }

    
    
    
    static void InjectInstantGrow(ModuleDefinition main)
    {
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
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
        il.InsertBefore(first, il.Create(OpCodes.Call, check));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_R4, float.MaxValue));
        il.InsertBefore(first, il.Create(OpCodes.Stfld, timerField));
        il.InsertBefore(first, skip);
        Console.WriteLine("已注入 GrowUpComponent.PhysicsProcess 秒成长");
    }

    
    
    static void InjectForceUsable(ModuleDefinition main)
    {
        var t = main.GetType("TowerDefenseInGamePacketShow");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseInGamePacketShow"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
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
            il.InsertBefore(first, il.Create(OpCodes.Call, force));
            Console.WriteLine("已注入 " + mn + " 无冷却强制清除");
        }
    }

    
    
    static void InjectExplodeTrick(ModuleDefinition main, string hookName, string label, string[] typeNames)
    {
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var hook = gc.Methods.FirstOrDefault(x => x.Name == hookName);
        if (hook == null) { Console.WriteLine("警告: 找不到 " + hookName); return; }
        foreach (var tn in typeNames)
        {
            var t = main.GetType(tn);
            if (t == null) { Console.WriteLine("警告: 找不到 " + tn); continue; }
            var method = t.Methods.FirstOrDefault(x => x.Name == "Explode" && x.Parameters.Count == 0 && x.HasBody);
            if (method == null) { Console.WriteLine("警告: 找不到 " + tn + ".Explode"); continue; }
            if (HasInjectedCall(method, hookName)) { Console.WriteLine(tn + ".Explode 已注入，跳过"); continue; }
            var first = method.Body.Instructions[0];
            var il = method.Body.GetILProcessor();
            
            
            var skip = il.Create(OpCodes.Nop);
            il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(first, il.Create(OpCodes.Call, hook));
            il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, skip));
            il.InsertBefore(first, il.Create(OpCodes.Ret));
            il.InsertBefore(first, skip);
            Console.WriteLine("已注入 " + tn + ".Explode " + label);
        }
    }

    
    static void InjectPresentBoxTrick(ModuleDefinition main)
    {
        InjectExplodeTrick(main, "OnPresentBoxExplode", "礼盒篡改",
            new string[] { "TowerDefensePlantPresentBox", "TowerDefensePlantPresentBoxGreen" });
    }

    
    
    
    static void InjectRandomPacketPlantTrick(ModuleDefinition main)
    {
        InjectExplodeTrick(main, "OnRandomPacketPlantExplode", "抽卡植物篡改",
            new string[] { "TowerDefensePlantBYWZ", "TowerDefensePlantLuckyBlover", "TowerDefensePlantGardenSet",
                           "TowerDefensePlantUpgradebean", "TowerDefensePlantLampShroom", "TowerDefensePlantMagicBean" });
    }

    
    static void InjectNoCooldown(ModuleDefinition main)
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
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var skip = gc.Methods.FirstOrDefault(x => x.Name == "ShouldSkipCooldownSet");
        if (skip == null) { Console.WriteLine("警告: 找不到 ShouldSkipCooldownSet"); return; }
        var first = method.Body.Instructions[0];
        var last = method.Body.Instructions[method.Body.Instructions.Count - 1];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(first, il.Create(OpCodes.Call, skip));
        il.InsertBefore(first, il.Create(OpCodes.Brtrue_S, last));
        Console.WriteLine("已注入 set_coldDownOpen 无冷却");
    }

    
    
    static void InjectReturnZeroIf(ModuleDefinition main, string typeName, string methodName, string checkMethodName)
    {
        InjectReturnValueIf(main, typeName, methodName, checkMethodName, 0);
    }

    
    
    static void InjectReturnValueIf(ModuleDefinition main, string typeName, string methodName, string checkMethodName, int value)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (method == null || method.Body == null) { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName); return; }
        if (HasInjectedCall(method, checkMethodName)) { Console.WriteLine(typeName + "." + methodName + " 已注入开关，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var check = gc.Methods.FirstOrDefault(x => x.Name == checkMethodName);
        if (check == null) { Console.WriteLine("警告: 找不到 " + checkMethodName); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        
        il.InsertBefore(first, il.Create(OpCodes.Call, check));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4, value));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        Console.WriteLine("已注入 " + typeName + "." + methodName + " 开关(开则返回" + value + ")");
    }

    
    
    static void InjectReturnTrueIf(ModuleDefinition main, string typeName, string methodName, string checkMethodName)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (method == null || method.Body == null) { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName); return; }
        if (HasInjectedCall(method, checkMethodName)) { Console.WriteLine(typeName + "." + methodName + " 已注入开关，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var check = gc.Methods.FirstOrDefault(x => x.Name == checkMethodName);
        if (check == null) { Console.WriteLine("警告: 找不到 " + checkMethodName); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        
        il.InsertBefore(first, il.Create(OpCodes.Call, check));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_1));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        Console.WriteLine("已注入 " + typeName + "." + methodName + " 开关(开则 true)");
    }

    
    static void InjectReturnFalseIf(ModuleDefinition main, string typeName, string methodName, string checkMethodName)
    {
        var t = main.GetType(typeName);
        if (t == null) { Console.WriteLine("警告: 找不到 " + typeName); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == methodName);
        if (method == null || method.Body == null) { Console.WriteLine("警告: 找不到 " + typeName + "." + methodName); return; }
        if (HasInjectedCall(method, checkMethodName)) { Console.WriteLine(typeName + "." + methodName + " 已注入开关，跳过"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var check = gc.Methods.FirstOrDefault(x => x.Name == checkMethodName);
        if (check == null) { Console.WriteLine("警告: 找不到 " + checkMethodName); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        
        il.InsertBefore(first, il.Create(OpCodes.Call, check));
        il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
        il.InsertBefore(first, il.Create(OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(OpCodes.Ret));
        Console.WriteLine("已注入 " + typeName + "." + methodName + " 开关(开则 false)");
    }

    
    static void InjectReturnTrue(ModuleDefinition main, string typeName, string methodName)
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

    
    static void InjectReturnFalse(ModuleDefinition main, string typeName, string methodName)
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

    
    
    static void InjectAttackSpeedPatch(ModuleDefinition main)
    {
        var t = main.GetType("AttackComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 AttackComponent"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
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
        il.InsertBefore(first, il.Create(OpCodes.Call, accel));
        Console.WriteLine("已注入 BatchUpdateValidated 攻速加速(独立timer)");
    }

    
    
    static void InjectFireSpeedPatch(ModuleDefinition main)
    {
        var t = main.GetType("FireComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 FireComponent"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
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
        il.InsertBefore(first, il.Create(OpCodes.Call, accel));
        Console.WriteLine("已注入 FireComponent.PhysicsProcessValidated 射速加速(独立timer)");
    }

    
    static void InjectCannonNoCooldownPatch(ModuleDefinition main)
    {
        var t = main.GetType("CannonComponent");
        if (t == null) { Console.WriteLine("警告: 找不到 CannonComponent"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
        if (gc == null) { Console.WriteLine("警告: 找不到 PvzheMod.GameCheats"); return; }
        var tick = gc.Methods.FirstOrDefault(x => x.Name == "CannonNoCooldownTick");
        if (tick == null) { Console.WriteLine("警告: 找不到 CannonNoCooldownTick"); return; }
        var method = t.Methods.FirstOrDefault(x => x.Name == "TickRestTimer" && !x.IsStatic && x.HasBody && x.Parameters.Count >= 1);
        if (method == null) { Console.WriteLine("警告: 找不到 CannonComponent.TickRestTimer"); return; }
        if (HasInjectedCall(method, "CannonNoCooldownTick")) { Console.WriteLine("炮类无冷却已注入，跳过"); return; }
        var first = method.Body.Instructions[0];
        var il = method.Body.GetILProcessor();
        il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(first, il.Create(OpCodes.Call, tick));
        Console.WriteLine("已注入 CannonComponent.TickRestTimer 炮类无冷却");
    }

    
    
    static void InjectInstanceDamageScaling(ModuleDefinition main)
    {
        var t = main.GetType("TowerDefenseCharacterInstance");
        if (t == null) { Console.WriteLine("警告: 找不到 TowerDefenseCharacterInstance"); return; }
        var gc = main.GetType("PvzheMod.GameCheats");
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
                il.InsertBefore(first, il.Create(OpCodes.Call, scaleD));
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
                il.InsertBefore(first, il.Create(OpCodes.Call, blocked));
                il.InsertBefore(first, il.Create(OpCodes.Brfalse_S, first));
                il.InsertBefore(first, il.Create(OpCodes.Ldc_R8, 0.0));
                il.InsertBefore(first, il.Create(OpCodes.Ret));
                Console.WriteLine("已注入 " + method.Name + " 无敌屏蔽");
            }
        }
    }
}
