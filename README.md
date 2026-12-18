# Unlimited Speed

A [Pulsar](https://github.com/SpaceGT/Pulsar) plugin for **Space Engineers 1** that removes or customizes the game's speed limit.

By default Space Engineers caps ships and players at 100 m/s. This plugin lets you lift that cap completely,
set one limit for everything, or tune small grids, large grids and the player (jetpack) independently.

## Features

- **Four modes**
  - **Game default**: vanilla limits, plugin does nothing.
  - **Unlimited**: the engine's own ceiling (149,896,220 m/s, about half the speed of light).
  - **Global**: one limit shared by small grids, large grids and the player.
  - **Per category**: a separate limit, or "unlimited", for small grid / large grid / player-jetpack.
- **Real speed, not cosmetic**: the limit is applied to the physics bodies, the thrusters and the character/jetpack,
  so ships and players genuinely go faster.
- **Speed dial adapts**: the HUD dial scales to the limit of whatever you control (small grid, large grid, or character).
- **In-game settings window**: open it with the gear button next to the plugin in Pulsar. Fields that have no effect
  in the selected mode are greyed out and show the values that mode really applies: the vanilla limits in **Game
  default** (100 m/s for grids, 110 m/s total for the jetpack), the engine ceiling in **Unlimited** with every
  **Unlimited** box ticked, the global limit everywhere in **Global**.
- **Player jetpack limit**: the number you enter for the player is the total jetpack speed, running speed included.
  It applies while the jetpack produces thrust and never goes below the fastest grid limit, so you can still follow
  or move inside a ship that is faster than the player limit. In **Per category** the settings enforce it directly:
  raising a grid speed raises the jetpack value with it, the jetpack cannot be typed below the fastest grid, and when
  a grid is unlimited the jetpack becomes unlimited too. A row marked **Unlimited** shows the engine ceiling
  (149,896,220 m/s) in its number field while it is ticked; unticking it restores the last finite speed set for that
  row. Walking, ladders and free fall keep the game's own caps, which follow the same fastest grid limit.
- **Real defaults**: the stored default speeds are the game's own limits (100 m/s, 110 m/s total for the jetpack).
- Settings are saved automatically and apply to grids already loaded when you click **Apply**.

## Install

Via Pulsar's plugin list (PluginHub): click the **+** button under the plugin list, search for **Unlimited Speed**,
tick it, then click **Apply**. The game restarts with the plugin enabled.

Then select the plugin in the list and click the **gear** button to open the settings.

### Manual / local install

1. Build the plugin (see below) or take `UnlimitedSpeed.dll`.
2. Copy `UnlimitedSpeed.dll` and `UnlimitedSpeed\UnlimitedSpeed.xml` to `%APPDATA%\Pulsar\Legacy\Local`.
3. Restart the game through Pulsar (local plugins are only scanned at startup), then enable it from the **+** list.

Settings are stored in `%APPDATA%\SpaceEngineers\Storage\UnlimitedSpeed.cfg`.

## Usage tips

- To test quickly: set **Global** to 300, push a ship past 100 m/s and watch it keep going.
- In **Per category**, tick **Unlimited** on a row to remove the cap for that category only.
- Very high speeds can make the physics engine (Havok) unstable. If a ship starts to jitter or tear apart,
  lower the limit.

## Limitations

- The plugin acts locally. In multiplayer, the **host or server** runs the physics, so it only changes real speeds
  where the plugin is running on the physics side (single player, or when you host).
- On a listen host, joined players' clients still run the vanilla limits (with or without the plugin) while the host
  moves their grids and characters faster. Expect position corrections above 100 m/s on those clients.
- Grids already in the world are updated when you click **Apply**; others pick the new limit up when loaded.
- Tested on Space Engineers 1.211 with Pulsar 2.4 (Interim / .NET 10).

## Build from source

```powershell
dotnet build UnlimitedSpeed -c Release
```

The game runs on .NET 10 but the build is meant to work with a .NET 9 SDK, so it compiles against the .NET 10
reference assemblies placed in a `refs-net10` folder next to the project
(copy the `ref/net10.0/*.dll` files of the NuGet package `Microsoft.NETCore.App.Ref` 10.0.10 there).
Override the game and Harmony paths with `-p:SpaceEngineersBin=...` and `-p:HarmonyDll=...`.
Output: `UnlimitedSpeed\bin\Release\net9.0\UnlimitedSpeed.dll`.

Pulsar (PluginHub) compiles the plugin itself from the `UnlimitedSpeed` source folder, so no build is needed to install it from the Hub.

## Bugs and feedback

Found a bug, a crash, or something that behaves oddly? **Don't hesitate to contact me: GitHub
[@ampynjord](https://github.com/ampynjord)** (open an issue on this repository or message me).
Please include your game version, Pulsar version, the mode you were using and what happened, and the
`%APPDATA%\SpaceEngineers\SpaceEngineers_*.log` lines containing `[Unlimited Speed]` if there are any.

## License

MIT, see [LICENSE](LICENSE).
