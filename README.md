# TidyBot

![TidyBot animated preview](Media/Preview.gif)

TidyBot adds an autonomous floor-cleaning robot for RimWorld `1.7` (`net10.0`, C# 14, MIT). Inspired by AUTOMATIC1111's original *Autocleaner*; all code, XML defs, textures, and UI icons are written and drawn from scratch.

Build one at a machining table or fabrication bench after researching Microelectronics for 60 steel, 10 plasteel, and 2 industrial components. Disassembling a bot returns 30 steel, 5 plasteel, and 1 component.

## What it does
- Raid auto-shelter checks for active hostile threats (map-wide or within a configurable radius) with an all-clear cooldown. Bots stop cleaning, skip field repairs, and retreat to their home dock or raid shelter area.
- Controls live on the pawn gizmo bar: battery and status card, `Recall`, map-wide `Recall All`, `Auto-Shelter`, `Move To`, `Set Home`, direct `Area` and raid shelter area picker, silent `Pause`, and `Pack Up`.
- The `TidyBotDock` pad is a standable `1x1` floor charger (`5W` standby, `50W` charging). Without a dock, bots fall back to powered conduits inside their allowed area.
- Battery drain and charging scale accurately by tick delta (`delta / 60f`) inside `TickInterval`, charging below `25%` and resuming at `95%`.
- Packing a bot into its crate stores the pawn inside `ThingOwner<Pawn>` (`IThingHolder`), keeping its identity, charge, health, home spot, and settings across saves.
- Damaged bots head back to a safe dock before stopping for repairs. Light scratches only need labor without using a component, and colonists defer field repairs during threats unless the bot is safely docked.

## Build & Test

```powershell
dotnet build Source/TidyBot.slnx -c Release
dotnet test Source/TidyBot.slnx -c Release --no-build
```

Opt-in RimWorld deployment:

```powershell
dotnet build Source/TidyBot.slnx -c Release -p:SkipRimWorldDeploy=false -p:RimWorldModsDir="D:/SteamLibrary/steamapps/common/RimWorld/Mods"
```
