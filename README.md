# Stash Management Helper: unofficial SPT 5.0 port

An unofficial port of **[Stash Management Helper](https://github.com/Markosz22/StashManagementHelper)** by **Markosz**. All credit for the idea and design goes to them. They did not make or check this port, so please don't ask them for support. If they release their own 5.0 version, use that instead.

> **SPT 5.0.0** (EFT 1.3.5.1.48982). Back up your profile (`SPT_Runtime\user\profiles`) before installing.

## What it does

Changes how the stash sort button orders items, and can merge stacks, fold and rotate items while sorting. Settings are in F12.

## Different from the original

- No support for the Foldables add-on.
- **Known issue:** the right-click menu on the sort button is not confirmed to work.

## Install

Close the game, then extract the zip from Releases into your SPT folder (the one with `EscapeFromTarkov.exe`). To remove it, delete the same files.

## Testing and help

I play with a slightly different version. **This exact build has not been tested in a game yet**, so it is marked as a pre-release. Built on the 5.0 beta of 9 December 2026 and not yet played on the full release.

The code was written by Claude, Anthropic's AI model, at my direction. Report bugs under Issues with your `BepInEx\LogOutput.log`, and check it for your Windows username first.

## Build

Needs the .NET 10 SDK and an SPT 5.0 install that has been started once.

```
dotnet build -c Release -p:SPTPath="C:\SPT"
```

## License

MIT, the same as the original. See `LICENSE.txt`.
