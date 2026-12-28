# Autocleaner Bot

Clean-room RimWorld `1.7` (`net10.0`, C# 14, MIT) autonomous floor-cleaning robot with raid/threat safety, fleet recall controls, buildable floor charging docks, lossless `ThingOwner<Pawn>` pack-up storage, smart repair policies, and fresh RimWorld-style industrial sprites.

Concept inspired by AUTOMATIC1111's original *Autocleaner*; all code, XML defs, textures, and UI icons are authored fresh.

## Key Features
- **Raid & Threat Auto-Shelter:** Automatically detects active hostile threats (map-wide or proximity mode) with an all-clear cooldown, aborts cleaning, suppresses field repairs, and retreats bots to their assigned Home Dock or Raid Shelter Area.
- **Direct On-Pawn & Fleet Controls:** Battery/status gizmo, `Recall to Dock`, map-wide `Fleet Recall All`, `Auto-Shelter`, `Move To & Hold`, `Set Home Dock`, direct `Allowed Area` + `Raid Shelter Area` picker, silent `Pause / Resume`, and lossless `Pack Up`.
- **Charging Dock Pad (`AutocleanerBotDock`):** Standable `1×1` floor charging pad (`5W` standby / `50W` active charging) plus safe Allowed-Area-aware fallback corner charging.
- **Accurate Battery & Storage Math:** `TickInterval`-driven `delta / 60f` math, hysteresis (`25%` low / `95%` resume), and `IThingHolder` + `ThingOwner<Pawn>` serialization (zero save loss on pack-up).
- **Smarter Damage & Repair:** Damaged bots limp home to their dock instead of freezing in crossfire; light scratches repair without consuming a component; colonists defer field repairs during threats unless the bot is safely sheltered/docked.

## Build & Test

```powershell
dotnet build Source/AutocleanerBot.slnx -c Release
dotnet test Source/AutocleanerBot.slnx -c Release --no-build
```

Opt-in RimWorld deployment:

```powershell
dotnet build Source/AutocleanerBot.slnx -c Release -p:SkipRimWorldDeploy=false -p:RimWorldModsDir="D:/SteamLibrary/steamapps/common/RimWorld/Mods"
```
