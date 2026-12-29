# One-Click Lab Keycard 1.0.0

SPT 5.0.1 · EFT 48982 · English / Русский

## Installation

Close the game. Remove the previous BepInEx/plugins/LabsKeycard/LabsKeycard.dll if installed. Extract One-Click-Lab-Keycard-1.0.0-SPT-5.0.1.zip into the folder containing EscapeFromTarkov.exe.
To uninstall, remove BepInEx/plugins/OneClickLabKeycard/OneClickLabKeycard.dll.

When entering The Lab, the plugin automatically moves an access card from your stash to your equipment.
If you have none, click BUY to purchase one at the lowest eligible rouble price on the flea market.
A price increase requires another click. Keep one slot free in your stash and room in your equipment.

## Build from source

Use .NET SDK 10 or newer and SPT 5.0.1 with generated BepInEx interop assemblies.
Run from the project directory with your game path.

    dotnet build LabsKeycard.csproj -c Release "-p:Game=D:\Games\SPT"

Output is dist/OneClickLabKeycard.dll.
