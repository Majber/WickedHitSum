# Wicked Hit Sum 1.1.5 — review checksums

SHA-256 of the distribution archive and its two custom DLLs, **not** of the GitHub source download:

```text
f228032d0e0e44083c22e114d8c0309f1301250cba11c803bf6c061debf44214  Wicked-Hit-Sum-1.1.5.zip
b386475210fe07f785e08476f11bcf5b66a2c7ec18a80c5fa5b9365e04afcf48  Mods/WickedHitSum.dll
5d44622e0eef98deb607a28a0972e9e4e4b7340fb71114cd299965f74b817b28  Plugins/WickedSupport.dll
```

The build uses Roslyn 4.12.0 without deterministic mode. Recompiling from this source with the same references matched every byte of both uploaded DLLs except the PE/COFF timestamp and the module version ID (MVID). The test build passed 111 counter checks and the scene, hotkey and adapter checks. These tests are not a security certification or live combat validation.

For this build only, zeroing the following byte ranges **in a copy in memory** gives these comparison hashes. Offsets are zero-based, end exclusive. The ranges are the COFF TimeDateStamp and the single-entry CLR `#GUID` heap referenced by the Module table's MVID. For different compilers or layouts, inspect the metadata rather than relying on these offsets.

| DLL | Ranges | SHA-256 after normalization |
| --- | --- | --- |
| WickedHitSum.dll | `[136,140)`, `[27276,27292)` | `0857676816c7fbf7610911026a5ff1ddee8215afd314d653c2bdb7b4990a04a2` |
| WickedSupport.dll | `[136,140)`, `[3420,3436)` | `6678da95f03cfa0df83a5d0e5d365df809e2cce3d6c7a4d149d56993999b6a3a` |

## Upstream ZIPs

```text
d608eea8a8a02a41e17c4442ac58ca25121aa5e84d42c26656dd07455a397354  MelonLoader.Windows.x64.CI.Release.zip
c077ccc342c5571ceb7a3c06d1dfbc99b989ed5a6e0f3a0b0b450531c1259615  dotnet-runtime-6.0.36-win-x64.zip
```

[MelonLoader build](https://github.com/LavaGang/MelonLoader/actions/runs/50291997161) · [Microsoft .NET runtime source](https://github.com/dotnet/runtime/tree/v6.0.36)
