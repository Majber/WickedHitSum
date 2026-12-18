using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.CompilerServices;
class SceneRegression {
 static void Main(string[] args) {
  AssemblyLoadContext.Default.Resolving += (ctx,id)=>{
   foreach (string dir in args) {
    string path=Path.Combine(dir,id.Name+".dll");
    if(File.Exists(path))return ctx.LoadFromAssemblyPath(path);
   }
   return null;
  };
  var assembly=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(args[0],"WickedHitSum.dll"));
  var type=assembly.GetType("HitSum",true);
  var counter=type.GetField("count", BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
  var model=counter.GetType();
  var callback=type.GetMethod("OnSceneWasLoaded",BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly);
  var hit=model.GetMethod("Hit");
  hit.Invoke(counter,new object[]{10.0,63.0});hit.Invoke(counter,new object[]{10.019,23.0});hit.Invoke(counter,new object[]{10.019,63.0});
  if(callback!=null) callback.Invoke(System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type),new object[]{-1,"streamed scenery"});
  double total=(double)model.GetProperty("Total").GetValue(counter);
  Console.WriteLine($"Damage after additive load: {total}");
  if (total!=149) throw new Exception("A scene notification deleted the result");
  hit.Invoke(counter,new object[]{10.2,66.0});hit.Invoke(counter,new object[]{10.4,64.0});
  if ((double)model.GetProperty("Total").GetValue(counter)!=279 || (int)model.GetProperty("Hits").GetValue(counter)!=5) throw new Exception("Lost delayed hits");
  Console.WriteLine("PASS: five hits, 279 retained across scene callback");
  var privateStatic=BindingFlags.Static|BindingFlags.NonPublic;
  var columns=type.GetField("Columns",privateStatic) ?? throw new Exception("Missing separate HUD columns");
  if ((int)columns.GetRawConstantValue()!=3) throw new Exception("Expected three aligned damage columns");
  var key=type.GetField("VisibilityKey",privateStatic) ?? throw new Exception("Missing one-key mapping");
  if ((int)key.GetRawConstantValue()!=0x91 || model.GetMethod("Keys")!=null || model.GetMethod("DetailKey")!=null)
    throw new Exception("Only Scroll Lock may be bound");
  if(type.GetMethod("Hover",BindingFlags.NonPublic|BindingFlags.Instance)!=null || model.GetMethod("Hover")!=null)
    throw new Exception("Unexpected cursor interaction");
  var cycle=model.GetMethod("ToggleVisibility");
  foreach(var pair in new[]{(true,true),(false,false),(true,false),(true,true),(false,false),(true,false)}) {
    cycle.Invoke(counter,new object[]{true});cycle.Invoke(counter,new object[]{true});cycle.Invoke(counter,new object[]{false});
    if ((bool)model.GetProperty("Visible").GetValue(counter)!=pair.Item1 || (bool)model.GetProperty("Expanded").GetValue(counter)!=pair.Item2 || (double)model.GetProperty("Total").GetValue(counter)!=279) throw new Exception("Scroll Lock cycle failed");
  }
  Console.WriteLine("PASS: Scroll Lock only, two complete cycles preserve damage, no hover");
  foreach(string n in new[]{"ReadBar","ReadSpent","After"}) {
    var method=type.GetMethod(n,privateStatic) ?? throw new Exception("Missing adapter: "+n);
    var target = n=="ReadBar" ? "SetCurrentFocus" : n=="ReadSpent" ? "OnFocusSpent" : "OnDamageResolved";
    var p=method.GetParameters();
    Type[] signature=Array.ConvertAll(p[1..], x=>x.ParameterType);
    var m=p[0].ParameterType.GetMethod(target,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,signature,null);
    if(m==null || m.ReturnType!=typeof(void)) throw new Exception("Game method missing: "+target);
    Console.WriteLine("Adapter: "+n+" -> "+p[0].ParameterType.Name+"."+target);
  }
  var gain=type.GetMethod("ReadGain",privateStatic) ?? throw new Exception("Missing gain adapter");
  var gainArgs=gain.GetParameters();
  var signatureGain=Array.ConvertAll(gainArgs,x=>x.ParameterType);
  var wrapper=signatureGain[0].GetMethod("OnFocusRestoredWrapper",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,null,signatureGain,null);
  if (wrapper==null || wrapper.ReturnType!=typeof(void)) throw new Exception("Focus restoration callback signature changed");
  Console.WriteLine("Adapter: ReadGain -> "+wrapper.DeclaringType.Name+"."+wrapper.Name);
  if(type.GetMethod("Probe",privateStatic)!=null) throw new Exception("probe in release");
 }
}