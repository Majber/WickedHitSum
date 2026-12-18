using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MelonLoader;
using Il2CppInterop.Runtime.Injection;
[assembly: MelonInfo(typeof(WickedSupport), "WickedSupport", "1.0.0", "Wicked Hit Sum")]
// The two loader components used here register non-generic types only. Unity 6000.3.30
// lacks the GenericMethod target expected by the stock interop initializer.
public sealed class WickedSupport : MelonPlugin {
    public override void OnPreModsLoaded() {
        var helper=typeof(ClassInjector).Assembly.GetType("Il2CppInterop.Runtime.Injection.InjectorHelpers",true);
        HarmonyInstance.Patch(AccessTools.Method(helper,"Setup"), transpiler:
            new HarmonyMethod(typeof(WickedSupport),nameof(NonGeneric)) { priority = HarmonyLib.Priority.Last });
        LoggerInstance.Msg("Non-generic Unity support enabled");
    }
    static IEnumerable<CodeInstruction> NonGeneric(IEnumerable<CodeInstruction> code) {
        var seq = new List<CodeInstruction>(code);
        int count=0;
        for(int i=1;i<seq.Count;i++) {
            if(seq[i-1].opcode!=OpCodes.Ldsfld || seq[i-1].operand is not FieldInfo field ||
               !(field.Name=="GenericMethodGetMethodHook_Unity6" || field.Name=="GenericMethodGetMethodHook" ||
                 field.Name=="GetTypeInfoFromTypeDefinitionIndexHook" || field.Name=="GetFieldDefaultValueHook") ||
               seq[i].operand is not MethodInfo method || method.Name!="ApplyHook") continue;
            seq[i-1].opcode=seq[i].opcode=OpCodes.Nop;
            seq[i-1].operand=seq[i].operand=null;
            count++;
        }
        if(count==0) throw new InvalidOperationException("Unexpected interop initializer");
        return seq;
    }
}
