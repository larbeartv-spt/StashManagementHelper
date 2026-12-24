# Stash Management Helper: unofficial SPT 5.0 port

An unofficial port of **[Stash Management Helper](https://github.com/Markosz22/StashManagementHelper)** by **Markosz**. All credit for the idea and design goes to them. They did not make or check this port, so please don't ask them for support. If they release their own 5.0 version, use that instead.

> **SPT 5.0.0** (EFT 1.3.5.1.48982). Back up your profile (`SPT_Runtime\user\profiles`) before installing.

## What it does

Changes how the stash sort button orders items, and can merge stacks, fold and rotate items while sorting. Settings are in F12.

## Different from the original

- No support for the Foldables add-on.
- **New: Put into cases.** Right-click the sort button to move loose stash items into the cases they belong in. It only touches your stash, never what your character carries.
- **New: Sort into here.** Right-click a case to pick what goes in it. Cases you leave alone are chosen by their tag and type.
- **New:** loose ammo packs, gifts and sealed weapon cases are opened first, so what is inside gets sorted too. Turn it off with "Open boxes first" in F12.
- **New:** items you name under "Leave out for selling" in F12 stay loose.
- A case tagged `Kappa` collects one of each item for the Collector task, found in raid only.

## Install

Close the game, then extract the zip from Releases into your SPT folder (the one with `EscapeFromTarkov.exe`). To remove it, delete the same files.

## Testing and help

I play with this version in my own game, on the full SPT 5.0.0 release.

The code was written by Claude, Anthropic's AI model, at my direction. Report bugs under Issues with your `BepInEx\LogOutput.log`, and check it for your Windows username first.

## Build

Needs the .NET 10 SDK and an SPT 5.0 install that has been started once.

```
dotnet build -c Release -p:SPTPath="C:\SPT"
```

## License

MIT, the same as the original. See `LICENSE.txt`.
