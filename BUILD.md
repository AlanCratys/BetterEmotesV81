# Building BetterEmotes V81

Use the .NET 8 SDK with a local Windows copy of Lethal Company V81 and the BepInEx 5 core folder containing BepInEx.dll and 0Harmony.dll. The game and its libraries are external references only. Build from the repository root in PowerShell.

```powershell
dotnet build BetterEmote/BetterEmote.csproj -c Release "-p:GameDir=$env:LC_GAME" "-p:BepInExCore=$env:BEPINEX_CORE" -p:DebugType=None -o artifacts/release
dotnet run --project Tests/Checks.csproj -c Release
python package.py artifacts/release/BetterEmotesV81.dll
```

Set LC_GAME to the game installation directory and BEPINEX_CORE to the loader core directory. Run commands from either the repository root or the packaged `Source/` directory. Packaging uses Python 3.11 or newer; `package.py` bundles the clean MIT `Source/` tree while strictly excluding imported third-party bundles. The tests simulate transports and game objects. The default setup uses generated assets with no Unity Editor dependency. To test both paths use an Auto guest with no bundles and an ExternalOnly guest with the two locally supplied 1.5.8 bundles. Check [Assets] in each log. See README for layout. Do not package any imported resources. The optional icon script uses Pillow and an installed copy of Consolas Bold on Windows.

For multiplayer checks, use one host without BetterEmotes and two guests with this fork. Check gesture start and stop, non-ASCII sign text, replay after reconnect and the unmodified host view. Test Steam separately with three accounts. Local loopback is a separate transport.
