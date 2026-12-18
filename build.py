"""Build from the exact game/loader references, not from NuGet guesses. No deployment."""
from pathlib import Path
import argparse, os, subprocess as sp, json
parser=argparse.ArgumentParser()
for key in ('dotnet','csc','framework','interop','loader','out'):
    parser.add_argument('--'+key,type=Path,required=True)
a=parser.parse_args();a.out.mkdir(parents=True,exist_ok=True)
os.chdir(Path(__file__).parent);os.environ['DOTNET_ROLL_FORWARD']='Major'
base='Private.CoreLib Runtime Linq Console Text.RegularExpressions Collections IO.FileSystem Runtime.Extensions Diagnostics.Process Diagnostics.TraceSource Threading Reflection Threading.Thread Security.Cryptography.Algorithms Security.Cryptography.Primitives Memory Collections.Concurrent Runtime.InteropServices Reflection.Primitives Runtime.Loader Runtime.Serialization.Formatters'.split()
framework=[a.framework/('System.'+n+'.dll') for n in base]+[a.framework/'netstandard.dll']
loader=[a.loader/(n+'.dll') for n in ['MelonLoader','Il2CppInterop.Runtime','0Harmony','Il2CppInterop.Common']]
interop=[a.interop/n for n in ['Il2Cpp__forsaken.dll', 'Il2Cppmoon.quantum.forsaken.dll', 'Il2CppQuantum.Engine.dll', 'Il2Cppmscorlib.dll', 'UnityEngine.CoreModule.dll', 'UnityEngine.IMGUIModule.dll', 'UnityEngine.InputLegacyModule.dll', 'UnityEngine.TextRenderingModule.dll', 'UnityEngine.UI.dll', 'UnityEngine.UIModule.dll', 'Unity.TextMeshPro.dll', 'UnityEngine.TextCoreFontEngineModule.dll', 'UnityEngine.TextCoreTextEngineModule.dll']]
def build(target,sources,refs):
    opts=['-nologo','-nostdlib','-langversion:latest','-optimize+']
    if target not in ('CounterTests','SceneRegression'):opts+=['-target:library']
    sp.run([a.dotnet,a.csc,*opts,*['-r:'+str(p) for p in framework+refs],'-out:'+str(a.out/(target+'.dll')),*sources],check=True)
build('CounterTests',['tests/CounterTests.cs','Counter.cs'],[])
(a.out/'CounterTests.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':'6.0.0'}}}))
sp.run([a.dotnet,a.out/'CounterTests.dll'],check=True)
build('WickedSupport',['Support.cs'],loader)
build('WickedHitSum',['Counter.cs','HitSum.cs'],loader+interop)
assert not any(x in (a.out/'WickedHitSum.dll').read_bytes() for x in (b'SkipFixture',b'keybd_event',b'Probe'))
build('SceneRegression',['tests/SceneRegression.cs'],[])
sp.run([a.dotnet,'exec','--runtimeconfig',a.out/'CounterTests.runtimeconfig.json',a.out/'SceneRegression.dll',a.out,a.loader,a.interop],check=True)
