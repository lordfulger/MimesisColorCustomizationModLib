# Mimesis Color Customization Lib
Adds a **Mods** button to the Esc menu of MIMESIS, and a **Mods** tab to its Settings screen, which you can also open from the main menu. It lists every loaded mod. Click one to open its menu or change its settings.

- Works with every MelonLoader mod: its preferences show up as switches, sliders, choices and text boxes. No support from the mod needed.
- Mods that support this library open their own menu from the list.
- For other mods it looks for the key that opens their menu, and offers a button that presses it.
- Only you need it. It changes nothing for other players.

Changes are saved when you close the list. Some mods only use them after a restart or in the next lobby.

## Bugs and comments
Report bugs, ask questions or suggest something on [GitHub](https://github.com/lordfulger/MimesisColorCustomizationModLib/issues). For a bug, please attach `MelonLoader/Latest.log` from your game or profile folder, and say what you did.

## Install
Needs MelonLoader 0.7.3. Import the zip in your mod manager, or copy `Mods/MimesisMenuLib.dll` into the `Mods` folder.

This mod used to be called MimesisMenuLib. Remove that one first, or both will load. Its file and its name for other mods are still `MimesisMenuLib`.

## For mod makers
Your `MelonPreferences` are shown without any work. To add your own menu or settings, reference `MimesisMenuLib.dll` and call `ModMenu` from `OnLateInitializeMelon`:

```csharp
using MelonLoader;
using MimesisMenuLib;

[assembly: MelonInfo(typeof(ExampleMod), "Example", "1.0.0", "You")]
[assembly: MelonGame("ReLUGames", "MIMESIS")]

public class ExampleMod : MelonMod
{
    private bool _enabled = true;
    private float _speed = 5f;
    private string _mode = "Easy";
    private bool _menuOpen;

    public override void OnLateInitializeMelon()
    {
        // Clicking your mod opens your menu. With direct: false it shows the settings below, with a button for your menu.
        ModMenu.SetMenu(this, () => _menuOpen = true, direct: false);

        ModMenu.AddHeading(this, "General");
        ModMenu.AddSwitch(this, "Enabled", () => _enabled, v => _enabled = v, "Turns the mod on or off.");
        ModMenu.AddNumber(this, "Speed", 0f, 10f, () => _speed, v => _speed = v);
        ModMenu.AddChoice(this, "Mode", new[] { "Easy", "Hard" }, () => _mode, v => _mode = v);
        ModMenu.AddButton(this, "Speed", "Reset it", () => _speed = 5f);
    }
}
```

| Call | What it does |
|---|---|
| `SetMenu(mod, open, direct = true)` | Opens your menu. The game's own menus close first. Can be called from the main menu too, where there is no player yet. |
| `AddSwitch`, `AddNumber`, `AddChoice`, `AddText`, `AddButton`, `AddHeading` | Add rows to your settings page, in the order you call them. |
| `ShowPreferences(mod, false)` | Hides your `MelonPreferences` from the page, if you show them your own way. |

You save values from these rows yourself. Preferences are saved for you. `AddNumber` keeps values within its limits.

**Without needing the library:** a mod that references a missing library breaks as soon as it calls it. To make it optional, call it by name instead:

```csharp
MelonBase lib = FindMelon("MimesisMenuLib", "Lordfulger");
if (lib != null)
    lib.MelonAssembly.Assembly.GetType("MimesisMenuLib.ModMenu").GetMethod("SetMenu")
        .Invoke(null, new object[] { this, (System.Action)OpenMyMenu, true });
```

Built for game version 0.4.3.

## Download
Get the newest zip from [Releases](https://github.com/lordfulger/MimesisColorCustomizationModLib/releases/latest). Version 1.1.3 has not been confirmed in the game yet: if the Mods tab is missing from Settings, the lines from `MimesisMenuLib` in `MelonLoader/Latest.log` say why.

## Building
You need the .NET 8 SDK, the game, and MelonLoader 0.7.3. No game files are in this repository.

```bash
dotnet build menulib/MimesisMenuLib.csproj -c Release -p:GamePath="<MIMESIS folder>"
```

Or pass `-p:GameManagedPath=<MIMESIS_Data/Managed>` and `-p:MelonLoaderPath=<MelonLoader/net35>`. The result is `menulib/bin/Release/netstandard2.1/MimesisMenuLib.dll`.

```bash
dotnet run -c Release --project tests
```

Add `-- <MimesisMenuLib.dll> <Managed> <MelonLoader/net35>` to also check the library against the game's files.

**Package:** zip everything in `menulib/thunderstore/` at the root and the DLL as `Mods/MimesisMenuLib.dll`, named `Lordfulger-Mimesis_Color_Customization_Lib-<version>.zip`.

**Release:** change the version in all three places below, describe it in `CHANGELOG.md`, put the new zip in `dist/`, and push to `main`. GitHub checks that they agree and publishes the release. A version that is already released is left alone.

**Keep in mind**
- The version is in `MimesisMenuLib.csproj`, `LibMain.cs` and `manifest.json`. `AssemblyVersion` stays 1.0.0.0 for all 1.x.
- MimesisCustomisation finds the library by the name `MimesisMenuLib` and calls `ModMenu.SetMenu(MelonBase, Action, bool)` by reflection. Do not change either.
- `shared/` is also compiled into MimesisCustomisation. Keep the two copies in step.
