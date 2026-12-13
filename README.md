# Free Starter Monster (MSInicial)

BepInEx 5 plugin for Monster Sanctuary. It replaces the 4-Spectral-Familiar starter screen with a queue
of every monster in the game. The chosen monster is flagged as the player's familiar (read as the
Spectral Wolf by the game), so cutscenes, NPCs and keeper battles keep working.

Written with the help of Claude (Anthropic's AI).

## Files
- `Plugin.cs` - BepInEx entry point and Harmony setup
- `StarterQueue.cs` - the starter queue UI, navigation and info panel
- `StarterChoice.cs` - choice confirmation, familiar marker, save/load handling
- `WolfEggReward.cs` - End of Time room reward (Infinite Flame / Spectral Wolf Egg)
- `MSInicial.csproj` - project file

## Building
1. Install the .NET SDK and BepInEx 5 for Monster Sanctuary.
2. Edit `GameDir` in `MSInicial.csproj` to your Monster Sanctuary folder.
3. Run `dotnet build -c Release`. The DLL is copied to `BepInEx/plugins`.

The project references the game's own assemblies (`Assembly-CSharp` etc.) from `GameDir`. They are not
included in this repository.

## License
MIT, see LICENSE.
