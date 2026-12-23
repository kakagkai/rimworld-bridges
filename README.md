# rimworld-bridges

Compatibility mods for RimWorld 1.7.

| Mod | Folder | Status |
|---|---|---|
| Empire Refactored + Rim War (Continued) | `EmpireRimWar` | 2.0, being tested |
| Empire Refactored + These Are Our People | | planned |

## Empire Refactored + Rim War (Continued)

- Rim War sees Empire settlements, and hostile units can march on them.
- A unit that reaches a settlement or an outpost starts a battle under Empire's rules.
- Empire's raid timer and the attacks launched by More Events are off by default.
- Warbands can attack Vanilla Outposts Expanded outposts. This needs Empire Refactored: Outposts & Settlements.

The newest archive is on the [`build`](../../tree/build) branch. Unpack it into `RimWorld/Mods` and load it after Empire Refactored and Rim War (Continued).

## Building

```
tools/fetch_deps.sh
dotnet build EmpireRimWar/Source/Outposts/EmpireRimWarBridge.Outposts.csproj -c Release
```

`fetch_deps.sh` downloads the DLLs of the other mods from their own repositories. They are not stored or packaged here.

## Authors and licence

GPL-3.0, see [LICENSE](LICENSE).

- Copyright (C) 2026 kakagkai
- `EmpireRimWar/Source/Core/EmpireRW` and `EmpireRimWar/1.7/Patches`: Matathias, from [Empire Refactored](https://github.com/matathias/Empire-1_6-Continued) (GPL-3.0). Changes are noted in the files.

Additional term under section 7(b) of the GPL: copies and modified versions must keep this list of authors.

Rim War is by Torann and is continued by [Mysz Soda](https://github.com/myszsoda/RimWar---Threaded).
