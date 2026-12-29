# One-Click Lab Keycard 1.0.0

SPT 5.0.1 · EFT 48982 · English / Русский

## Installation

Close the game. Remove the previous BepInEx/plugins/LabsKeycard/LabsKeycard.dll if installed. Extract One-Click-Lab-Keycard-1.0.0-SPT-5.0.1.zip into the folder containing EscapeFromTarkov.exe.
To uninstall, remove BepInEx/plugins/OneClickLabKeycard/OneClickLabKeycard.dll.

When entering The Lab, the plugin automatically moves an access card from your stash to your equipment.
If you have none, click BUY to purchase one at the lowest eligible rouble price on the flea market.
A price increase requires another click. Keep one slot free in your stash and room in your equipment.

## Установка

Закройте игру. Если установлена старая версия, удалите BepInEx/plugins/LabsKeycard/LabsKeycard.dll. Распакуйте One-Click-Lab-Keycard-1.0.0-SPT-5.0.1.zip в папку с EscapeFromTarkov.exe.
Для удаления уберите BepInEx/plugins/OneClickLabKeycard/OneClickLabKeycard.dll.

При входе в «Лабораторию» мод сам перенесёт карту из схрона в снаряжение.
Если карты нет, нажмите «Купить». Мод купит одну карту по самой низкой доступной цене в рублях на барахолке и перенесёт её.
Если цена выросла, подтвердите новую сумму повторным нажатием. Оставьте свободную ячейку в схроне и место в снаряжении.

## Build from source

Use .NET SDK 10 or newer and SPT 5.0.1 with generated BepInEx interop assemblies.
Run from the project directory with your game path.

    dotnet build LabsKeycard.csproj -c Release "-p:Game=D:\Games\SPT"

Output is dist/OneClickLabKeycard.dll.
