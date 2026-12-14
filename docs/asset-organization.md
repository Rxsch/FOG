# FOG asset organization

The project-owned gameplay scripts are grouped under `Assets/scripts` by their
main use: `Bedroom`, `Carnival`, `Asylum`, `Interaction`, `UI`, and `Gameplay`.
Script names and contents are unchanged. Each script was moved together with
its original `.meta` file so serialized Unity references retain their GUIDs.
Each new folder also has its own Unity `.meta` file.

Other asset folders, third-party packages, scene files, prefabs, materials,
textures, audio, and `Resources` remain in their original paths. Their
dependencies need a Unity Editor check before moving or removing them; see
[the asset audit](asset-audit.md). In Unity, open the project and inspect the
Console and scene objects with missing scripts, then play the build scenes.
