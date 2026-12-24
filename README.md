# Stash Management Helper: unofficial SPT 5.0 port

An unofficial port of **[Stash Management Helper](https://github.com/Markosz22/StashManagementHelper)** by **Markosz**. All credit for the idea and design goes to them. They did not make or check this port, so please don't ask them for support. If they release their own 5.0 version, use that instead.

> Made for **SPT 5.0.0** (EFT 1.3.5.1.48982). Built and played on the 5.0 beta of 9 December 2026. The code of the full release was compared with that beta, which showed nothing that should break these mods, but they have not been played on the full release yet. Back up your profile first (`SPT_Runtime\user\profiles`). Not affiliated with SPT or Battlestate Games.

## What it does

Changes how the stash sort button orders items, and can merge stacks, fold and rotate items while sorting. Settings are in F12.

## Different from the original

- No support for the Foldables add-on.
- **Known issue:** the right-click menu on the sort button is not confirmed to work.

## Install

Close the game, then extract the zip from Releases into your SPT folder (the one with `EscapeFromTarkov.exe`). To remove it, delete the same files.

## Built with Claude

The code was written by Claude, Anthropic's AI model, at my direction. I play with a slightly different version. **This exact build has not been tested in a game yet**, so it is marked as a pre-release. Please report bugs under Issues, with your `BepInEx\LogOutput.log`. Logs can contain your Windows username, so check before posting.

## Build

Needs the .NET 10 SDK and an SPT 5.0 install that has been started once.

```
dotnet build -c Release -p:SPTPath="C:\SPT"
```

## License

MIT, the same as the original. See `LICENSE.txt`.
