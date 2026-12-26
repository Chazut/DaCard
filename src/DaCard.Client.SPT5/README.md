# DaCard client for SPT 5.0

Build with .NET 10 after launching the target SPT 5 installation once. Set `Spt5Root` to that installation. The compiler reads BepInEx 6, the installed SPT modules and the generated IL2CPP wrappers directly. The analyzer package targets EFT 1.3.5.1.48982.

From the repository root, run the following commands in PowerShell.

```powershell
$game = 'D:\Games\SPT5'
dotnet build src\DaCard.Client.SPT5 -c Release "-p:Spt5Root=$game"
$dll = 'src\DaCard.Client.SPT5\bin\Release\net10.0\DaCard.Client.dll'
dotnet run --project src\DaCard.Client.SPT5.Tests -c Release -- $game $dll
```

The build only produces the DLL. Place it under `BepInEx/plugins/DaCard` alongside the matching server installation. The existing `DaCard.Client` project still builds for SPT 4.1.

To check cached cards, append the path to a DaCard `cards` cache directory to the test command. To validate the optional DaCard Fixes registration, append its SPT 5 DLL path after the cache path. Pass `-` for the cache when checking the add-on alone. The tests inspect native target signatures and run the managed serialization code without starting Unity.

## Runtime checks

* Verify the server card and booster counts in the client log, then review the patch summary.
* Compare two variants of the same card template in the stash. Inspect names, rarity colors, fronts, backs and foil effects. Reopen the inventory after the idle texture timeout.
* Open a binder, change pages, filter by name and rarity, and try a wrong card in a pocket. Check that the equipped inventory rejects the binder.
* Open a pack in the stash, then restart and verify that the same card copies retain their layers and foil data.
* Check a card in the world and compare the lighting with the inventory preview.

The SPT 5 client uses the game's JSON wrappers only at the item update boundary. Server manifests and the disk cache use managed System.Text.Json. `CardRendererHooks.Register` lets one add-on provide a renderer list during cleanup. The default provider scans the scene. The tracking component and its activation policy belong to DaCard Fixes.
