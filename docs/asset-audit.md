# FOG asset audit — review

Snapshot: `main` at `4101c238bbf524c9a0577e44af54b8bbe335bd44`.
Tracked files: 9,546; tracked blob sizes: **8,149.84 MB (8.15 GB)**.
These figures describe current tracked content, not the Windows build or Git
history; deleting a file does not remove its older copies from Git history.

## Candidates evaluated before cleanup

| Candidate | Size | Evidence | Decision |
| --- | ---: | --- | --- |
| `Assets/Scenes/Carnival_Colliders_Backup.unity` and `.meta` | 8.361 MB | Outside the build scene list; its GUID `5a27e31a0efa14611b1c7b47c8499ea7` was not referenced in checked-out scenes, scripts, or project settings; no script mentions its name. | Remove on this branch; reversible through Git. |
| `Assets/Enemy Asset/Creepy Lady Monster/TEXTURES/bake_normal.psd` | 96.0 MiB | No direct GUID reference in checked-out scenes or scripts; indirect material/prefab references remain unverified. | Keep pending full dependency check. |
| `Assets/danthaigames/DS UK Public Telephone/PSD/` | 71.6 MiB | Source images; use by imported materials is unverified. | Keep pending dependency and license check. |
| `Assets/LeartesStudios/TheCarnival/Scene/URP_TheCarnival.unity` | 2.13 MB | Blob duplicates a scene in `Assets/Carnival Area 1 LeartesStudios/`; GUIDs may differ. | Keep until scene references are checked. |
| 37 groups of identical content | Up to 55.6 MiB repeated | Git blob hashes match; different `.meta` GUIDs can still be independently referenced. | Keep until GUID references are checked. |

## Scenes and indirect dependencies

`ProjectSettings/EditorBuildSettings.asset` enables `mainMenu`, `Bedroom`,
`Carnival_Combined`, `Carnival_Puzzle1`, `Carnival_Puzzle2`,
`Carnival_Puzzle3`, `DeathScene`, `School`, `Asylum`, `EndingScene`,
and `Showcase`. All eleven remain. Scripts still refer to legacy puzzle
names and `Showcase`. `Ending` and `FOG Main Area` are outside the build
list but remain until editor and dynamic use is established. Folders next to
old scenes can supply prefabs or textures to live scenes.

Direct GUID counts in checked-out scenes: `Bedroom` 98,
`Carnival_Combined` 101, `Carnival_Puzzle1` 64, `Carnival_Puzzle2` 59,
`Carnival_Puzzle3` 74, `School` 88, `Asylum` 67, `mainMenu` 16,
`DeathScene` 21. This is only the first level of serialized references:
prefabs, materials, models, animation, shaders, and scripts add indirect
dependencies. Scripts load `Resources/UVFluorescent`, `Resources/FogFonts/*`,
and scenes by name. No other asset is removed without a full dependency audit.

Largest folders include `Abandoned_Asylum/Textures` (1,671.5 MiB),
`Carnival Area 1 LeartesStudios/TheCarnival` (964.9 MiB),
`Enemy Asset/DemonDoll` (837.7 MiB), and `Scenes/ZNS3D` (386.0 MiB).
Changing texture/audio import settings might reduce the build but needs
visual and listening comparisons. The README credits the team and
BasicHorrorGameAssets/User1 Productions; source URLs and licenses for other
imported packages and sounds still require verification from their original
sources. Preserve package readmes and license files.

## Result and checks

Removed the backup carnival scene and its matching `.meta`. Tracked content
falls from **8,149.837 MB** to **8,141.476 MB**, saving **8.361 MB /
0.008361 GB (0.103%)**. README changed; the screenshot guide and this report
were added. Live gameplay scenes, scripts, lights, and audio are untouched.

Static review confirmed 11 enabled build scenes exist and none references the
removed scene by name. Unity 6000.3.25f1 and a Windows build were unavailable
in this workspace, so Unity import errors, scene transitions, puzzles,
enemies, audio, and the executable remain untested. Before merging, open
the project in Unity, inspect Console and missing references, play from the
menu through all levels and death paths, and generate and launch a Windows
build. Add only verified screenshots after playing.
