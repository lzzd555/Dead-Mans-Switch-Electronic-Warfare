using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

// 补丁目标静态验证（不启动游戏）：对真实 Assembly-CSharp 逐个解析本模组每个 [HarmonyPatch] 类，
// 并对带 Transpiler 的补丁核对「Transpiler 在目标 IL 上实际跑出的结果里确实出现了本模组的替换调用」——
// 只看有没有抛异常是不够的：锚点落空时 Transpiler 原样返回、Harmony 不报错，功能却静默失效。
//
// 2026-12-01 两起实机事故促成本工具：
//   1) 一个补丁类标到不存在的签名，整包 PatchAll 原子失败、本模组全部补丁落空；
//   2) 与 [MAP]机械族机械师 抢同一批方法：谁后加载谁看到的是已被改写的 IL，原版锚点一处不剩。
//
// 用法（先 dotnet build 本项目，再运行 bin 下的 VerifyPatches）：
//   VerifyPatches <游戏目录> <0Harmony目录> <含本模组DLL的目录> [另一模组DLL路径]
// 给出第四个参数时，先完整打上那个模组的补丁（模拟它先加载），再打本模组——复现共存场景。
// 它不替代实机验证，只回答「每个补丁类能否解析并完成补丁，且 Transpiler 确实生效（或按设计让位）」。

internal static class VerifyPatches
{
    private const string ModAssemblyName = "DMS.ElectronicWarfare";

    private const string PatchAttributeFullName = "HarmonyLib.HarmonyPatch";

    private static int Main(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("usage: VerifyPatches <gameDir> <harmonyDir> <modAssembliesDir> [otherModDll]");
            return 2;
        }

        Assembly mod;
        try
        {
            mod = Assembly.LoadFrom(System.IO.Path.GetFullPath(System.IO.Path.Combine(args[2], ModAssemblyName + ".dll")));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FAIL cannot load mod dll: {ex.GetBaseException().Message}");
            return 1;
        }

        var harmony = new Harmony("verify.only");
        bool otherApplied = false;

        if (args.Length >= 4)
        {
            Console.WriteLine($"=== coexistence: applying the other mod first ({System.IO.Path.GetFileName(args[3])}) ===");
            otherApplied = ApplyOtherMod(harmony, System.IO.Path.GetFullPath(args[3]));
            Console.WriteLine("=== now applying this mod on top ===");
        }

        return Run(harmony, mod, otherApplied);
    }

    /// <summary>先完整打上另一模组的补丁（模拟它先加载）。返回是否有任一补丁类成功。</summary>
    private static bool ApplyOtherMod(Harmony harmony, string dll)
    {
        Assembly other;
        try
        {
            other = Assembly.LoadFrom(dll);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  (other mod) cannot load: {Trim(ex.GetBaseException().Message)}");
            return false;
        }
        bool any = false;
        foreach (var type in AccessTools.GetTypesFromAssembly(other).Where(t => t.IsClass && HasPatchAttribute(t)))
        {
            try
            {
                var patched = harmony.CreateClassProcessor(type).Patch();
                if (patched != null && patched.Count > 0)
                {
                    any = true;
                }
            }
            catch (Exception ex)
            {
                // 另一模组自身的失败与本模组无关（例如它依赖的第三方未装），只记录不计数。
                Console.WriteLine($"  (other mod) {type.Name}: {ex.GetBaseException().GetType().Name}: {Trim(ex.GetBaseException().Message)}");
            }
        }
        return any;
    }

    private static int Run(Harmony harmony, Assembly mod, bool otherApplied)
    {
        int checkedCount = 0;
        int softSkipped = 0;
        int applied = 0;
        int failures = 0;

        // 按自定义特性表的类型名判定，不实例化特性对象：LoadFrom 加载的本模组 DLL 可能解析到另一份
        // 0Harmony，特性实例化会因类型标识不一致静默失败，看起来像「一个补丁类都没有」。
        // 注意不能用 !IsAbstract 过滤：static class 的 IsAbstract 恒为 true，会把所有补丁类排除掉。
        Type[] allTypes = AccessTools.GetTypesFromAssembly(mod);
        var patchTypes = allTypes.Where(t => t.IsClass && HasPatchAttribute(t)).ToList();
        Console.WriteLine($"mod assembly: {mod.Location}");
        Console.WriteLine($"types total={allTypes.Length}, patch classes={patchTypes.Count}");

        // 两个阶段：先对全部补丁类做目标解析 + Transpiler 评估，再统一 Patch()。
        // 不能边评估边 Patch：Harmony 一旦替换过任何方法体，GetOriginalInstructions 对后续方法的读取就不稳定
        // （实测同一 Transpiler 在「前面已 Patch 过」后评估得 0，单独评估得 2）。
        var evaluated = new Dictionary<Type, int>();
        foreach (var type in patchTypes)
        {
            var tr = AccessTools.Method(type, "Transpiler");
            if (tr == null)
            {
                evaluated[type] = -1;
                continue;
            }
            int calls = 0;
            foreach (var target in ResolveTargets(type))
            {
                calls += EvaluateTranspilerOn(tr, target, mod);
            }
            evaluated[type] = calls;
        }

        foreach (var type in patchTypes)
        {
            checkedCount++;
            try
            {
                int ownCalls = evaluated[type];
                var patched = harmony.CreateClassProcessor(type).Patch();
                if (patched == null || patched.Count == 0)
                {
                    softSkipped++;
                    Console.WriteLine($"  SKIP  {type.Name} (soft dependency not installed / Prepare()=false)");
                    continue;
                }
                applied++;
                foreach (var method in patched)
                {
                    string target = $"{method.DeclaringType?.Name}.{method.Name}";
                    if (ownCalls < 0)
                    {
                        Console.WriteLine($"  OK    {type.Name} -> {target}");
                    }
                    else if (ownCalls > 0)
                    {
                        Console.WriteLine($"  OK    {type.Name} -> {target}  [transpiler replaced {ownCalls} call(s)]");
                    }
                    else if (otherApplied)
                    {
                        // 另一模组先改写了同一方法，原版锚点已被消耗；本补丁的共存逻辑应主动让位。
                        Console.WriteLine($"  OK*   {type.Name} -> {target}  [gate already rewritten by the other mod; this patch stands down]");
                    }
                    else
                    {
                        failures++;
                        Console.WriteLine($"  FAIL  {type.Name} -> {target}  [transpiler made NO replacement]");
                    }
                }
            }
            catch (Exception ex)
            {
                Exception root = ex.GetBaseException();
                failures++;
                Console.WriteLine($"  FAIL  {type.Name} — {root.GetType().Name}: {Trim(root.Message)}");
            }
        }

        Console.WriteLine($"--- patch classes checked={checkedCount} applied={applied} soft-skipped={softSkipped} failed={failures} ---");
        return failures == 0 ? 0 : 1;
    }

    private static bool HasPatchAttribute(Type type)
    {
        return type.GetCustomAttributesData().Any(a => a.AttributeType.FullName == PatchAttributeFullName);
    }

    /// <summary>
    /// 解析补丁类的目标方法：类级特性 [HarmonyPatch(typeof(X), "Name", ...)] 用 Harmony 自己的
    /// AccessTools.Method 解析（与 Harmony 打补丁时同一套查找，含 MethodType.Getter/Setter）；
    /// 裸 [HarmonyPatch] 走 TargetMethod()。解析不到返回空（对应游戏内的 "Undefined target method"）。
    /// </summary>
    private static IEnumerable<MethodBase> ResolveTargets(Type type)
    {
        var attr = type.GetCustomAttributesData().FirstOrDefault(a => a.AttributeType.FullName == PatchAttributeFullName);
        if (attr == null)
        {
            yield break;
        }
        var args = attr.ConstructorArguments;
        Type declaring = args.Count > 0 && args[0].ArgumentType == typeof(Type) ? (Type)args[0].Value : null;
        string name = args.Count > 1 && args[1].ArgumentType == typeof(string) ? (string)args[1].Value : null;

        var tm = AccessTools.Method(type, "TargetMethod");
        if (declaring == null || name == null || tm != null)
        {
            var single = tm?.Invoke(null, null) as MethodBase;
            if (single != null)
            {
                yield return single;
            }
            yield break;
        }

        var rest = args.Skip(2).ToList();
        var paramTypes = rest.Where(a => a.ArgumentType == typeof(Type)).Select(a => (Type)a.Value).ToArray();
        var methodTypeArg = rest.FirstOrDefault(a => a.ArgumentType == typeof(MethodType));
        var methodType = methodTypeArg.ArgumentType == typeof(MethodType) ? (MethodType?)methodTypeArg.Value : null;

        // MethodType.Getter/Setter 时 AccessTools 要传空参数数组；普通方法按参数类型匹配。
        MethodBase resolved;
        if (methodType.HasValue && methodType.Value != MethodType.Normal)
        {
            var prop = AccessTools.Property(declaring, name);
            resolved = methodType.Value == MethodType.Getter ? prop?.GetGetMethod(true) : prop?.GetSetMethod(true);
        }
        else
        {
            // 特性里没写参数类型时必须传 null：传空数组会被 AccessTools 当成「精确匹配 0 个参数」，
            // 有参方法（如 OpinionOf(Pawn)）就解析不到。
            resolved = AccessTools.Method(declaring, name, paramTypes.Length == 0 ? null : paramTypes);
        }
        if (resolved != null)
        {
            yield return resolved;
        }
    }

    /// <summary>把 Transpiler 在目标方法「当前」IL 上实际跑一遍，数输出里调用到本模组程序集的指令数。</summary>
    private static int EvaluateTranspilerOn(MethodInfo transpiler, MethodBase target, Assembly mod)
    {
        try
        {
            var original = PatchProcessor.GetOriginalInstructions(target, null).ToList();
            // Transpiler 签名可以是 (instructions) 或 (instructions, __originalMethod)，按参数个数传。
            object[] callArgs = transpiler.GetParameters().Length >= 2 ? new object[] { original, target } : new object[] { original };
            var output = ((IEnumerable<CodeInstruction>)transpiler.Invoke(null, callArgs)).ToList();
            int own = output.Count(ci => ci.operand is MethodInfo mi && mi.DeclaringType?.Assembly == mod);
            return own;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"        (transpiler threw on {target.Name}: {ex.GetBaseException().GetType().Name}: {Trim(ex.GetBaseException().Message)})");
            return 0;
        }
    }

    private static string Trim(string message)
    {
        const int max = 200;
        return message.Length <= max ? message : message.Substring(0, max) + "…";
    }
}
