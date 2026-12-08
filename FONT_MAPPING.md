# FOG typography

Fonts apply automatically in Play Mode and builds, including inactive menu panels and runtime-generated text. No manual TMP atlas generation or OS installation is required. Runtime SDF atlases are not committed, avoiding generated-font merge conflicts.

| Text | Font |
| --- | --- |
| FOG, YOU DIED, GAME OVER, YOU ESCAPED titles | Bloodcrow |
| Main/pause/death buttons, confirmation actions, keypad buttons | Cinzel SemiBold (600) |
| Interaction prompts, objectives, smoke instructions, clue/ticket HUD | Cinzel Medium (500) |
| Settings labels/values, controls descriptions, notices and keypad guidance | Cinzel Medium |
| NoteUI document body, including Bedroom's message | Special Elite |

Legacy UI Text, TextMeshProUGUI and the immediate-mode HUD/keypad are covered. Existing layout and colors remain; Canvas text can shrink to fit. World-space clues, UV material effects, hospital monitor digits and text baked into drawings/textures are preserved. Their artwork must be edited separately if a new style is wanted.

## Additional text to review

- Settings labels, controls help, confirmation dialogs, loading/transition messages, puzzle errors/success notices, code-entry text and ending/credits are categories missing from the original specification. Existing UI uses Cinzel; major ending titles use Bloodcrow. No new credits/loading screens are added.
- School contains two serialized `New Text` values. They may be placeholders replaced at runtime; check the note panels in Play Mode before editing their content.
- Combined and standalone Carnival scenes still contain older key/chest notifications (`You found a key`, `Chest is empty`, `I need a key`). Some are inactive legacy objects. Check whether any are visible during ticket gameplay.
- Font styling does not add text to image-based signs, notes or drawings.

## Sources and licenses

- Cinzel: https://github.com/google/fonts/tree/main/ofl/cinzel — SIL OFL, included. Static 500/600 instances generated with fontTools from the variable font; weight metadata retained.
- Special Elite: https://github.com/google/fonts/tree/main/apache/specialelite — Apache license included.
- Blood Crow by Iconian Fonts: https://www.dafont.com/blood-crow.font — original bloodcrow.ttf and included license. Freely distributable for noncommercial use; obtain appropriate permission before commercial distribution.

Font files and licenses: `My project/Assets/Resources/FogFonts`.
Shared mapping: `My project/Assets/scripts/FogTypography.cs`.

## Validation

Check main menu, pause/options/controls, note reading, Carnival ticket HUD, School notes/torches, Asylum keypad, Retry/Quit and the ending at 1280x720 and 1920x1080. Verify long notes and prompts fit. Enter multiple scenes and reopen inactive panels. UV numbers and heart monitor should retain their original appearance.

Font weights/glyph coverage and C# syntax checked offline. Unity compilation, rendered layout and Play Mode require editor testing.
