# DaCard
![image](https://raw.githubusercontent.com/gurobase/DaCard/8e9251f5163d9389a7ca3c8b36ca1d610db61160/dacard.gif)

Gotta collect them all.

Guro created DaCard and handed maintenance over to Chazut. DaCard 3.0.0 supports SPT 4.1.5 through 4.1.x and SPT 5.0.x. The two builds share the same source and include DaCard Fixes.

## Installation

1. Close the game, dashboard and server. When upgrading, back up your profiles and `SPT_Runtime/user/mods/Guro-DaCard/data`. Keep that folder in place.
2. Remove the old standalone add-on from `BepInEx/plugins/DaCardFixes` and `SPT_Runtime/user/mods/DaCardFixes` if installed.
3. Download DaCard for [SPT 4.1](https://github.com/Chazut/DaCard/releases/download/3.0.0/DaCard-3.0.0-SPT-4.1.zip) or [SPT 5.0](https://github.com/Chazut/DaCard/releases/download/3.0.0/DaCard-3.0.0-SPT-5.0.zip). For solo play, extract the full ZIP into your SPT folder and allow files to be overwritten. For Fika, follow the steps below.
4. Install your preferred card collections separately. Check that any add-ons support DaCard 3.0.0.

Keep the data folders for different SPT installations separate. To share a collection, export it in the dashboard and import the ZIP on the other installation.

### Fika

Use the latest **DaCard 3.0.0** ZIP for your SPT version on every machine. Both ZIPs have been updated under the same version number. If you already play with Fika, download DaCard again and update everyone together.

1. **Shared SPT server** — Merge the ZIP's `SPT_Runtime` folder with the one in your SPT root. Install your card collections on this server.
2. **Every player, including the raid host** — Merge the ZIP's `BepInEx` folder into the game folder. You should have `BepInEx/plugins/DaCard/DaCard.Client.dll`. If you also run the server from this folder, extract the whole ZIP here.
3. **Headless host, if used** — Install the same `BepInEx` folder in the headless game directory. If you launch it directly and it reports missing bundles, copy `SPT_Runtime/user/mods/Guro-DaCard/bundles` from the server to the same path on the headless machine.
4. Start the server first, then the headless host if you use one, then the players' clients.

Fika is optional for solo play.

On SPT 4.1 with Fika 2.4 and SPT 5.0 with Fika 3, cards in player and bot inventories keep their edition, layers and foil effects. Mixing client builds can leave cards without their variant data.

You can import example cards separately under **Collections** in the dashboard.

## Features
- Collectable cards that can be found around the world.
- Card binders that can store your cards. Binders stay in the stash: they can't be taken into a raid.
- Booster packs for card unboxing: each pack opens cards of one collection.
- A new trader called Geek.
- Most of the numbers are configurable (prices, chances).
- Easy to use tools for custom Cards/Collections/Booster Packs creation with a layer system (**each layer has a chance based system for appearing on a card!**) without having to bundle them in Unity.
- Custom rarities per collection: name, colour, price and chance. A card roll picks a rarity first (0–100 ranges), then a random card of it.
- Foil per layer: every layer that can be foil rolls its own foil (10% by default, per collection or per layer) and its own foil type (Rainbow, Linear, Radial, Sparkle, Galaxy, Diamond, Squares, Circles, Surge, Ripple, Speckle, Crackle). A foil mask limits the foil to part of a layer. Foils raise a copy's price up to ×2, shared between the layers that could be foil.
- Variant layers: one layer, several versions, exactly one rolled per copy by its chance (a rare evolved character over the common base one). Each variant has its own pictures and foil setup.
- Layers can be just a mask, for normal map effects without a picture.
- Built for big collections: cards share one item per collection and rarity, so tens of thousands of cards don't slow the game down.
- 3D cards.
- Optional setup for mask and depth generation using ComfyUI for 3D cards.
- Collections export and import as a single .zip, so they are easy to share.
- Everything is kept in one database (`data/dacard.db`, pictures next to it in `data/collections/`), read by the server only when it needs it.
- Safeguard for removed/broken cards/binders/booster packs that runs on server startup.
- The game keeps downloaded cards in `BepInEx\cache\DaCard` and only downloads what changed. Deleting that folder is safe.

## DaCard Dashboard
- Run **SPT_Runtime\user\mods\Guro-DaCard\DaCard Dashboard.bat**. It opens the dashboard at http://127.0.0.1:6967 in your browser.
- Keep its window open while you work. Closing the browser tab does not stop anything that is running (imports, exports, updates).
- Restart the SPT server to get your changes in game.
- The port can be changed in `dashboard\settings.json`.
![image](https://media.githubusercontent.com/media/gurobase/DaCard/main/dacard_card_edit.png)

## Updating from 1.x
Your addons are moved into the database automatically, the first time the SPT server starts or the dashboard opens. The old folders are kept in `data\_legacy\`. Item IDs stay the same, so cards players already own keep working. Old addon .zip files can still be imported under **Collections**.

## Updating from 2.0.x
Cards, foil cards and their stickers in your profiles are converted the first time the SPT server starts: every copy keeps its card and the layers it rolled, foil cards become foil on every layer that can be foil. A backup of each profile is saved in `user\dacard\backups\` before it changes. Update the server mod and the client plugin together.

Settings move over on their own: the booster pack rarity chances become the rarity chances, and the per-rarity spawn chances become one card chance per container. Booster packs that covered several collections now open the collection most of their cards came from. The dashboard lists each change once. If `data\_legacy\` still holds pre-2.0 data, the dashboard reminds you that it was already imported and can be deleted.

## Collections
Collections would be greatly appreciated and future updates will expand the possibilities of the card editor.

## Building both versions

Use the .NET 10 SDK, Node.js 22.13 or newer, npm and PowerShell. Launch SPT 5 once to generate the IL2CPP wrappers. Both targets use the same solution. The `SPTVersion` property selects Mono for 4.1 and enables `SPT5` for the IL2CPP client and 5.0 server APIs.

For packaging, place Guro's unmodified `Guro-DaCard-2.1.0.zip` in the repository root. The script checks its SHA-256 digest and copies only the Unity bundles, exported dashboard resources and Node runtime from that archive. It builds both DLLs and the dashboard from source. Players only need the resulting ZIP.

```powershell
$game41 = 'D:\Games\SPT-4.1'
$game50 = 'D:\Games\SPT5'
$assets = '.\Guro-DaCard-2.1.0.zip'
.\package.ps1 -SPTVersion 4.1 -SptGameDir $game41 -AssetArchive $assets
.\package.ps1 -SPTVersion 5.0 -SptGameDir $game50 -AssetArchive $assets
```

The ZIPs are in `artifacts`. To compile without packaging, use `dotnet build DaCard.slnx -c Release -p:SPTVersion=5.0 "-p:SptGameDir=$game50"`. Release builds stage under `artifacts/staging/<version>`. Debug builds copy output into the specified game directory.

## Checks

Packaging runs the client checks for the selected target. Before releasing, run both builds. Each checks startup without Fika and the same card sync scenarios.

```powershell
$stage = 'artifacts/staging'
dotnet run --project tests/TextureUsage -c Release
dotnet run --project tests/Fence -c Release -- "$game41/SPT_Runtime" "$stage/4.1/SPT_Runtime/user/mods/Guro-DaCard/DaCard.Server.dll"
dotnet run --project tests/Fence -c Release -- "$game50/SPT_Runtime" "$stage/5.0/SPT_Runtime/user/mods/Guro-DaCard/DaCard.Server.dll"
dotnet run --project src/DaCard.Client.SPT5.Tests -c Release -- $game41 "$stage/4.1/BepInEx/plugins/DaCard/DaCard.Client.dll"
dotnet run --project src/DaCard.Client.SPT5.Tests -c Release -- $game50 "$stage/5.0/BepInEx/plugins/DaCard/DaCard.Client.dll"
npm --prefix src/DaCard.Dashboard test
```

To check another 4.1 patch, append its `SPTarkov.Server.Core.dll` path to the 4.1 Fence command. To validate cached manifests, append a DaCard `cards` cache folder to the client command. The client checks resolve patch signatures without starting Unity.

In game, inspect foil variants before and after the texture timeout, check binder filters and pockets, open a pack, and restart to verify the same card copies retain their layers. Check the client log for card counts and the SPT 5 patch summary.

For Fika, run a raid on each SPT version with a headless host and a connected player. Compare card IDs, editions, layers and foils on both machines. Pick up cards from a container and a bot, extract, then verify the same copies in the menu and saved profile.
