# Wicked Hit Sum 1.1.5

Source for **UI for testing DMG** (Nexus Mods, *No Rest for the Wicked*). The overlay totals damage dealt by the local player for five seconds after the first hit. Press **Scroll Lock** to cycle between compact, detailed and hidden views. Hiding the panel does not stop measurement.

Tested with the Steam experimental build **27503322** (game **36823**, Unity **6000.3.30f1**) on Linux using Proton. Other builds and combinations of loader plugins are unverified.

## What runs

| File in the upload | Source | Purpose |
| --- | --- | --- |
| `Mods/WickedHitSum.dll` | [HitSum.cs](HitSum.cs), [Counter.cs](Counter.cs) | Harmony callbacks for local damage and Focus events, a Unity HUD, and a five-test history in memory. |
| `Plugins/WickedSupport.dll` | [Support.cs](Support.cs) | Compatibility plugin for this Unity build. It skips selected hook registrations in the Il2CppInterop initializer. This affects the loader as a whole and can conflict with other plugins. |

The HUD polls `GetAsyncKeyState` for Scroll Lock, reads or creates `UserData/WickedHitSum.cfg`, and writes diagnostics through MelonLoader. Neither custom DLL makes network requests. The bundled third-party loader may download dependencies during its first run to generate game bindings. The mod does not patch game files on disk.

White and gold show ordinary and critical damage, respectively. Rune and damage-over-time rows are subsets, not extra damage. Focus refunds are estimates: positive restoration events are matched to the local hero and hit tick. Delayed refunds can be missed and other same-tick effects can be included. A rising Focus bar alone does not count as a refund.

## Rebuild both DLLs

This is a **source** repository, not a game installation. No game code, generated assemblies, runtime binaries or saves are supplied here. Use your own copy of the matching game. The build does not install or launch the mod.

1. Install Python 3 and a .NET host for the compiler and tests (tested with Python 3.14 and .NET 9.0.19). Extract [Microsoft.Net.Compilers.Toolset 4.12.0](https://www.nuget.org/packages/Microsoft.Net.Compilers.Toolset/4.12.0). Use `tasks/netcore/bincore/csc.dll` from that package.
2. For **compile-time references**, extract the [Microsoft .NET Runtime 6.0.36, Windows x64 ZIP](https://builds.dotnet.microsoft.com/dotnet/Runtime/6.0.36/dotnet-runtime-6.0.36-win-x64.zip). Use its `shared/Microsoft.NETCore.App/6.0.36` directory, not the SDK reference pack. This legacy runtime is specific to the loader; no system-wide .NET 6 installation is needed.
3. Use [MelonLoader 0.7.4-ci.2708](https://github.com/LavaGang/MelonLoader/actions/runs/50291997161), artifact `MelonLoader.Windows.x64.CI.Release`, [source commit](https://github.com/LavaGang/MelonLoader/tree/90a61ba5f1794ef82d3333fcb6d0be6e831b1686). The `MelonLoader/net6` directory from the submitted package also works as the loader reference directory. Do not mix loader versions.
4. Use `MelonLoader/Il2CppAssemblies` generated locally for build 36823. To generate it, run the matching loader once with the game in an isolated installation, with the .NET runtime ZIP contents under `MelonLoader/Dependencies/dotnet/`. The loader can generate bindings before the Unity support stage fails. If necessary, compile `Support.cs` first using the `WickedSupport` compiler invocation in [build.py](build.py) and place `WickedSupport.dll` in `Plugins/`. Close the game before building. Do not redistribute generated references.
5. From the repository root, set `TOOLSET`, `RUNTIME`, and `GAME` to **absolute** directories for the extracted compiler package, extracted runtime ZIP and game installation. Run in Bash:

```bash
python3 -B build.py \
  --dotnet "$(command -v dotnet)" \
  --csc "$TOOLSET/tasks/netcore/bincore/csc.dll" \
  --framework "$RUNTIME/shared/Microsoft.NETCore.App/6.0.36" \
  --loader "$GAME/MelonLoader/net6" \
  --interop "$GAME/MelonLoader/Il2CppAssemblies" \
  --out "$PWD/out"
```

The script runs the counter tests, builds both DLLs, then checks the compiled HUD and game callback signatures. Only `out/WickedHitSum.dll` and `out/WickedSupport.dll` are mod binaries. Test executables are not shipped. The `SMOKE` test flag is not defined in this build.

## Review the submitted package

See [CHECKSUMS.md](CHECKSUMS.md) for hashes and the rebuild comparison. The Windows executables in the ZIP are third-party components: `MonoMod.exe` in MelonLoader's `net35` and `net472` directories, and Microsoft's `dotnet.exe` and `createdump.exe`. They are not built from this repository. Their upstream licenses and notices are included in the submitted package.
