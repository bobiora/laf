const fs=require('fs');let s=fs.readFileSync('CLAUDE.md','utf8');const cr=s.includes('\r\n');s=s.replace(/\r\n/g,'\n');
function r(a,b){if(s.split(a).length!==2)throw Error(a);s=s.replace(a,()=>b)}
r('**Scenes:** `Assets/Scenes/MainMenu.unity`',`**Tutorial & rules** (\`Assets/Scripts/Tutorial/\`)
- \`TutorialController.cs\` — guided first game in the Game scene on a 3×3 board (\`GameSettings.IsTutorial\`): seeded lines, one allowed move per step (\`GameManager.MoveFilter\`), animated hand, finish card. Disables itself in a match.
- \`TutorialProgress.cs\` — saved "completed"/"hint shown" flags; \`StartTutorial\` / \`StartMatch\` scene switches. The first Play runs the tutorial.
- \`RuleHints.cs\` — one-time toasts when a rule first blocks a player or a closed shape gives no points.
- \`RulesDialog.cs\` — "How to play" card opened by the "?" buttons (menu and \`BottomHud\`); points come from \`ShapeScoringConfig\`.
- \`SafeAreaFitter.cs\` — keeps a stretched rect inside the safe area.

**Font:** Orbitron (\`Assets/Fonts/Orbitron/\`, OFL), also the TMP default. ASCII only, falls back to LiberationSans (Cyrillic names). In the SDF asset the digit 0 is mapped to the "O" glyph, because Orbitron's slashed zero looks like an icon; redo this if the asset is regenerated.

**Scenes:** \`Assets/Scenes/MainMenu.unity\``);
r('`BottomHud.prefab` (in-game panel + leave dialog).','`BottomHud.prefab` (in-game panel + leave dialog), `TutorialUI.prefab`, `RuleHints.prefab`, `RulesDialog.prefab`.');
r('player 1 left, Menu center,','player 1 left, Menu and "?" center,');
r('| Square | 3 |','| Square | 10 |');r('| Parallelogram | 4 |','| Parallelogram | 20 |');r('| Acute triangle | 2 |','| Acute triangle | 15 |');r('| Right triangle | 1 |','| Right triangle | 5 |');
r('| Shape | Points | Notes |','Points below are the shipped values in `Resources/ShapeScoringConfig.asset` (code defaults apply only if it is missing).\nThe UI calls the acute triangle "Big triangle" and the right one "Small triangle".\n\n| Shape | Points | Notes |');
r("- **Change scoring:** edit each shape's `Points` and `ShapeRecognizer.GetPoints` (keep them in sync).",'- **Change scoring:** edit `Resources/ShapeScoringConfig.asset`; the rules card and tutorial texts follow it.');
fs.writeFileSync('CLAUDE.md',cr?s.replace(/\n/g,'\r\n'):s);
