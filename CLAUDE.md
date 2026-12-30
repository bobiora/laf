# Dots and Figures — Project Context

> AI context file. Read this first — it captures the project's structure and mechanics so you
> don't have to re-analyze the whole codebase. A skill at `.claude/skills/dots-and-figures/`
> overlaps but is partly stale (it predates `InputController`, `CameraFitter`, and the
> `Shapes/`, `Players/`, `Save/` layers); **this file is the authoritative reference.**

## AI knowledge base

A deeper, structured knowledge base for agents lives in `docs/ai/`. This file stays the
short always-on brief; open the KB only when you need more detail.
- Start at [`docs/ai/INDEX.md`](docs/ai/INDEX.md) — one-page map + KB file table.
- Machine-readable graph: [`docs/ai/project-kb.json`](docs/ai/project-kb.json).
- Source-of-truth order: `Assets/Scripts/` (code) > `CLAUDE.md` > `docs/ai/**` > the stale skill file.

## 1. Project Overview

A **two-player local (hot-seat) Unity 2D game for Android**. Players alternate turns drawing
lines between adjacent dots on a grid. When a line closes a scorable polygon, that region is
**claimed** by the current player, filled with their color, classified by shape, and scored.
Closing at least one shape grants **another turn**. The game ends when **no legal move
remains**; the player with the most points wins (ties = draw).

**Stack:** Unity 6, URP 2D, **new Input System** (`UnityEngine.InputSystem`) only — never
`UnityEngine.Input`. TextMeshPro for text. Two scenes: `MainMenu` (build index 0) → `Game`
(build index 1).

## 2. Architecture Map

All scripts live in `Assets/Scripts/`. Two singletons/statics matter most:
`GameManager.Instance` (game logic) and the static `GameSettings` (scene-to-scene config).

**Core loop**
- `GameManager.cs` — central authority: turns, scoring, edge/line storage, move validation, planar face detection, region claiming, end-game detection, and preview-line support. Auto-adds `InputController` in `Awake`.
- `InputController.cs` — pointer input state machine (`Idle → Pressed → Dragging`). Owns drag-to-draw + tap-tap; commits moves via `GameManager.TryCommitLine`. Attached at runtime, no scene wiring.
- `BoardGenerator.cs` — instantiates the dot grid from `GameSettings.BoardWidth/Height`; computes `GridBounds`; auto-attaches `CameraFitter`.
- `CameraFitter.cs` — sizes/positions the orthographic camera so the whole grid fits any resolution/aspect, reserving pixel margins for UI.
- `NotebookBackground.cs` — squared-exercise-book paper behind the board (sortingOrder −20). Auto-added to the Main Camera by `BoardGenerator`. Bakes one ruled cell into a `Repeat`-wrapped `Texture2D`, then stretches a world-space quad over the camera whose UVs are `(worldXY − BoardGenerator.Origin) / spacing`, so the pale-blue ruling stays locked to the dots at any size/zoom. Extra cells show past the board; optional faint red margin line. Also sets the camera clear color to the paper color.
- `PointClick.cs` — one dot. Passive: holds `gridX/gridY` and its visual state (selection color, target glow). Does **not** read input.
- `PolygonFill.cs` — static ear-clipping mesh builder for claimed-area fills; also `PointInPolygon`.
- `GameSettings.cs` — static `BoardWidth`/`BoardHeight` carried from menu into the Game scene.

**Shape recognition**
- `ShapeRecognizer.cs` — orders + simplifies a face's boundary, then runs it through a priority list of shape definitions; maps to `ShapeType` enum + points/name. Contains `SimplifyPolygon`.
- `Shapes/IShapeDefinition.cs` — interface: `Name`, `Points`, `Matches(boundary)`.
- `Shapes/SquareShape.cs` (3 pts), `ParallelogramShape.cs` (4), `AcuteTriangleShape.cs` (2), `RightTriangleShape.cs` (1), `UnknownShape.cs` (fallback, 1).

**Players**
- `Players/IPlayer.cs` — `Id`, `Color`, `Icon`, `DisplayName`, `IsHuman`.
- `Players/HumanPlayer.cs` — the only implementation today; pulls its icon live from `PlayerIcons`.
- `Players/PlayerNames.cs` — typed player names (max 12 chars, saved via `SaveSystem`); empty = "Player 1" / "Player 2". Surfaced through `IPlayer.DisplayName`.

**Save**
- `Save/ISaveSystem.cs` — key/value persistence interface.
- `Save/PlayerPrefsSaveSystem.cs` — default `PlayerPrefs`-backed impl.
- `Save/SaveSystem.cs` — static facade: `SaveSystem.Current` (swap to change backend).

**UI / Menu**
- `MainMenu.cs` — single-screen menu: player pictures and name fields, Width/Height sliders, "Play" → loads Game. Its scene object also holds `IconPickerDialog`.
- `BottomHud.cs` — bottom in-game panel (root of `Prefabs/BottomHud.prefab`, own scaled canvas, sorting order −1): player 1 left, Menu and "?" center, player 2 right. Active side is bright with a glow above it (slides on turn change, one pulse per move, "breathes" after 6 s idle); the other side is dimmed. `ReservedPixels` tells `CameraFitter` how much space to keep clear.
- `FirstPlayerToss.cs` — coin toss before every match (root of `Prefabs/FirstPlayerToss.prefab`, sorting order 10, off in the tutorial): picks the first player at random via `GameManager.SetFirstPlayer`; its full-screen backdrop blocks the board until the coin has flown to the HUD. A tap skips ahead. While it runs, `IsFirstPlayerPending` keeps the HUD neutral.
- `GameOverUI.cs` — end screen (root of `Prefabs/GameOver.prefab`, own scaled canvas, sorting order 10): card with the winner's picture (both on a draw), results, "Play again" / "Menu". Buttons work only after the pop-in.
- `FireworksUI.cs` — fireworks behind that card; a single-mesh UI graphic, because a ParticleSystem is not visible on an overlay canvas. Bursts avoid the card.
- `BackToMenu.cs` — Menu button on `BottomHud.prefab` → MainMenu scene; asks for confirmation (`LeaveDialog`) once a line has been drawn.
- `ScorePopupUI.cs` / `ScorePopup.cs` — "+N" number spawned at the closed shape's center (`GameManager.ShapeWorldCenter`, projected to the overlay canvas); one same-frame popup per move (two faces fold into one +total). Drawn as a white coin: `ScorePopup.prefab` children Shadow / Coin / Rim (Images, sprites in `Assets/Sprites/ScorePopup/`) + Text; the root is resized to fit the digits, the rim takes the player color.
- `Config/ScorePopupConfig.cs` — ScriptableObject (`Resources/ScorePopupConfig.asset`) holding the popup's pivot/offset, speed, durations, rise distance, start/end scale, easing curves and coin look (padding, min diameter, face/rim/text/shadow colors). Its inspector (`Editor/ScorePopupConfigEditor.cs`) has a Play-Mode "Play test popup" button.
- `IconPickerDialog.cs` — reusable modal grid of selectable icons. Must sit on an always-active object, not on the panel it hides.
- `PlayerIcons.cs` — static icon registry; loads `Resources/Icons`, persists choices, generates a fallback circle.

**Tutorial & rules** (`Assets/Scripts/Tutorial/`)
- `TutorialController.cs` — guided first game in the Game scene on a 3×3 board (`GameSettings.IsTutorial`): seeded lines, one allowed move per step (`GameManager.MoveFilter`), animated hand, finish card. Disables itself in a match.
- `TutorialProgress.cs` — saved "completed"/"hint shown" flags; `StartTutorial` / `StartMatch` scene switches. The first Play runs the tutorial.
- `RuleHints.cs` — one-time toasts when a rule first blocks a player or a closed shape gives no points.
- `RulesDialog.cs` — "How to play" card opened by the "?" buttons (menu and `BottomHud`); points come from `ShapeScoringConfig`.
- `SafeAreaFitter.cs` — keeps a stretched rect inside the safe area.

**Font:** Orbitron (`Assets/Fonts/Orbitron/`, OFL), also the TMP default. ASCII only, falls back to LiberationSans (Cyrillic names). In the SDF asset the digit 0 is mapped to the "O" glyph, because Orbitron's slashed zero looks like an icon; redo this if the asset is regenerated.

**Scenes:** `Assets/Scenes/MainMenu.unity`, `Game.unity`.
**Prefabs:** `Assets/Prefabs/` — `Point.prefab` (SpriteRenderer + Circle Collider 2D + `PointClick`), `Line.prefab` (LineRenderer), `IconCell.prefab` (icon-picker cell), `BottomHud.prefab` (in-game panel + leave dialog), `GameOver.prefab`, `FirstPlayerToss.prefab`, `TutorialUI.prefab`, `RuleHints.prefab`, `RulesDialog.prefab`.

## 3. Core Mechanics

### Grid generation & sizing
`BoardGenerator.GenerateGrid` lays out a `width × height` grid of `Point` prefabs centered on
its transform, `spacing` (1.2 world units) apart, tagging each with integer `gridX/gridY`.
Width/Height come from `GameSettings` (set by the menu sliders, **3–7, default 4×4**).
`GridBounds` is published for the camera fitter.

### Line drawing (`InputController`)
Two input styles share the exact same rules (both end in `GameManager.TryCommitLine`):

- **Drag (primary):** press on point A → once the finger moves past `dragThresholdPixels`, a
  **preview line** appears. As the finger aims toward a valid adjacent point it **snaps** onto
  it (the `currentTarget`); the preview locks solid on the snapped target, otherwise it trails
  the finger semi-transparent. The target is **re-targetable** — aiming A→B then A→C just
  overwrites it; the last hovered valid neighbor wins. Dragging **back onto A cancels** the
  pending target (preview hides) without ending the drag. **The line is committed only on
  release** — never mid-drag. Releasing with no target (or on A) cancels entirely.
- **Tap-tap (fallback):** tap A, then tap a neighbor. Tapping A twice deselects.

The primary pointer is a touch when a `Touchscreen` is active, else the mouse — one code path
for mobile and desktop. **Targeting is by aim direction, not by reaching the target dot:** once
the finger leaves a small dead-zone around A (`startDeadZoneFraction` of the nearest-neighbor
distance), the preview snaps to the legal neighbor whose A→neighbor direction is within
`snapAngleDegrees` (38°) of the finger's drag direction. This is what makes a diagonal drawable
on a zoomed-out 10×10 board where dots are only a few pixels wide (the old "progress ≥ 0.9 onto
the tiny target collider" snap made late-game diagonals nearly impossible to commit). On release,
if no target latched, it falls back to the dot under the finger if that is a legal neighbor.
Geometry validity (crossing, claimed-area) is computed in **grid coordinates with exact integer
math**, so the camera zoom never causes a float false-`[Reject:Crossing]`/`[Reject:InClaimed]`.

### Move validation (order is strict — `GameManager.IsLegalMove`)
1. **Adjacent** — `max(|dx|,|dy|) == 1` in grid coords (8-directional). Blocks long lines through intermediate dots.
2. **Edge doesn't already exist.**
3. **Doesn't cross an existing edge** — segment-intersection test; a *shared endpoint is not* a crossing.
4. **Doesn't pass through a claimed region** — samples the segment at 25/50/75% against claimed polygons.

Rejection is logged with a `[Reject:*]` reason; turn/score are unchanged.

### Loop/face detection & claiming (`GameManager`)
Edges form a **planar graph**. A new edge (a,b) can close at most two minimal faces — one on
each side. `FindAllNewClosedShapes` walks both directions with the **next-clockwise-edge**
rule (`TraceFace` + `GetSortedNeighborsByAngle`) and keeps only **bounded** faces
(signed area > 0; the infinite outer face is CW/negative). Faces are deduped by a normalized
vertex sequence (`NormalizeFace`/`FacesEqual`), so the same cell is never scored twice.

A traced face is **rejected** (not filled/scored) when:
- it has **more than 4 boundary dots** (a shape stretched through intermediate grid points), or
- it **encloses a free grid point** (unfinished region that should still be split), or
- it classifies as **Unknown** (e.g. a trapezoid) — deliberately left unclaimed so it stays splittable into valid shapes.

Otherwise the region is claimed: filled via `PolygonFill.Create` (semi-transparent player
color, sorting order −1) and recorded so future lines can't cross it.

### Shape classification & scoring (`ShapeRecognizer`)
Boundary is ordered by angle and **`SimplifyPolygon`**'d (collinear intermediates removed, so a
triangle drawn through a midpoint is still a triangle) **before** matching. Definitions are
tried in **priority order** — first `Matches` wins:

Points below are the shipped values in `Resources/ShapeScoringConfig.asset` (code defaults apply only if it is missing).
The UI calls the acute triangle "Big triangle" and the right one "Small triangle".

| Shape | Points | Notes |
|-------|:---:|-------|
| Square | 10 | before Parallelogram (a square is also a parallelogram) |
| Parallelogram | 20 | opposite sides equal & parallel |
| Acute triangle | 15 | no right/obtuse angle — **also claims large isosceles-right** (equal legs > 1 cell) |
| Right triangle | 5 | has a ~90° angle, excluding the large isosceles-right case |
| Unknown | 1 | fallback; but faces classified Unknown are **not** filled/scored (see above) |

### Turns, scoring, end-game
The first player of each match is random (`FirstPlayerToss`); the tutorial always starts with player 1.
Points go to the current player (`scores[]`, exposed as `player1Score`/`player2Score`).
`SwitchPlayer` toggles `currentPlayerIndex` **only if no shape was closed** — closing a shape
means the same player goes again. After every commit, `AnyLegalMoveRemains` scans all pairs; if
none are legal, `EndGame` blocks input at once, waits for the "+N" coin to finish plus `gameOverDelay`
(0.9 s, so the last closed shape is seen), then shows `GameOverUI` with the winner (or draw).

### Screen fit (`CameraFitter`)
The dots are world-space; the UI is a separate Screen-Space Overlay canvas. So the lever for
"fit the whole grid" is the **camera's orthographic size + position**. `Fit` computes the world
units-per-pixel needed to fit `GridBounds` (plus `worldPadding`) inside the safe area minus
reserved margins (bottom = `BottomHud.ReservedPixels`, top 60 px, sides 40 px),
clamps to `minOrthographicSize` (5), and centers the grid in the available rectangle. Re-runs on
resolution/orientation/safe-area change (`LateUpdate`). Warns (doesn't fail) if on-screen dot
spacing drops below `minDotSpacingPixels` (44).

## 4. Key Design Decisions & Constraints

- **Grid coordinates are the source of truth** for geometry (adjacency, area membership). World
  positions are used for rendering and segment-intersection math only.
- **Adjacency is 8-directional** (`max(|dx|,|dy|)==1`): orthogonal *and* diagonal neighbors.
- **A shared endpoint is not a crossing** — otherwise adjacent lines meeting at a dot couldn't coexist (`SegmentsIntersect` early-outs on shared vertices).
- **Faces are deduped by normalized sequence, not by vertex set** — distinct faces sharing vertices aren't merged.
- **Two "not a real cell" guards** (>4 boundary dots; encloses a free grid point) prevent oversized/composite fills and premature scoring. Do not remove them.
- **Unknown ≠ scored.** Trapezoids etc. are intentionally left open so they can still be subdivided into scorable shapes.
- **Commit only on release; cancel only mid-drag.** No auto-commit while the finger is down; returning to the start point cancels the pending target but keeps the drag alive.
- **One click processed per frame** (`lastClickFrame` guard) — several `PointClick`s could otherwise dispatch the same physical click.
- **Zero manual wiring for input/camera:** `GameManager` auto-adds `InputController`; `BoardGenerator` auto-adds `CameraFitter`. Don't rely on them being in the scene.
- **Board size limited to 3–7** (slider min/max in `MainMenu.unity`, whole numbers). Large boards can make dots hard to tap — `CameraFitter` warns but still shows the whole grid (pan/zoom is a TODO).
- **`GameManager.debugEndGame` defaults to `false`** (shipping). It gates the verbose `[EndGameCheck]`/`[Face]`/`[Diag]` diagnostics; when on, logging is kept to O(1) per-move summaries (never O(all pairs)) so it can't flood the console on a 10×10 board. `InputController.debugInput` (also default `false`) independently gates the `[Swipe:*]` input logs. `[Reject:*]` rejection logs are always on (they fire only on an actual rejected move).
- **Board queries are cached, never scanned per move.** `GameManager` caches the dot array + a `(gridX,gridY)` lookup, an O(1) coord-keyed edge set (`EdgeExists`), and an incident-edge adjacency map (face tracing). `AnyLegalMoveRemains` re-validates a cached known-legal move first (fast-path), else scans each dot against only its 8 grid neighbours (O(points)) and stops at the first legal move. Don't reintroduce `FindObjectsByType` in the move/drag hot paths.
- **Player colors come only from `GameManager`** (`player1Color`/`player2Color`, set in `Game.unity`); lines, fills, HUD, glow and popups all follow them. Keep them readable on the light paper.

## 5. Conventions

- **Language:** all comments, `Debug.Log`, and UI text are **English**. Translate any legacy strings when you touch them.
- **Input:** new Input System only (`Mouse.current`, `Touchscreen.current`). Never `UnityEngine.Input`.
- **Fields:** `[SerializeField] private` + `public` properties where access is needed (see `BoardGenerator.GridBounds`, `GameManager` delegating props).
- **Sorting orders** (low→high): notebook paper **−20** → claimed fills **−1** → lines **0** → preview line **5** → dots **10**. Dots always render above lines.
- **Runtime-instantiated UI** should be a prefab under `Assets/Prefabs/`, not built procedurally.
- **New scripts** go in `Assets/Scripts/` (subfoldered by concern: `Shapes/`, `Players/`, `Save/`).
- **Editor steps:** when a change needs Unity Editor actions (new GameObjects, inspector wiring, anchors), output them as a **numbered checklist at the end** of the response, separate from code.

## 6. How to Extend

- **Add a shape type:** implement `IShapeDefinition` in `Shapes/`, add an enum value to `ShapeRecognizer.ShapeType` (+`GetPoints`/`GetName`), and register the class in `ShapeRecognizer.definitions` at the correct **priority position** (more specific before more general; `UnknownShape` stays last).
- **Change scoring:** edit `Resources/ShapeScoringConfig.asset`; the rules card and tutorial texts follow it.
- **Add an AI opponent:** implement `IPlayer` (e.g. `AIPlayer`) and swap it into a slot in `GameManager.Awake` (`players[1] = new AIPlayer(...)`). Turn/score/color handling needs no other change; you'll add the move-generation hook. (Marked `// TODO: AIPlayer` in `GameManager`.)
- **Change grid limits/default:** edit the Width/Height slider `m_MinValue`/`m_MaxValue`/`m_Value` in `MainMenu.unity` (and the defaults in `GameSettings`).
- **Swap the save backend:** implement `ISaveSystem` and assign `SaveSystem.Current` at startup (e.g. cloud save). No call-site changes needed.
- **Tune drag feel:** `InputController` inspector fields — `dragThresholdPixels`, `snapAngleDegrees` (aim tolerance for snapping to a neighbor; keep < 44° since neighbors are 45° apart), `startDeadZoneFraction`.
- **Adjust screen fit:** `CameraFitter` margins/limits (`topMarginPixels`, `sideMarginPixels`, `minOrthographicSize`, `worldPadding`); bottom space via `BottomHud` `contentHeight`/`boardGap`.
- **Not yet implemented:** **sound** (only Unity's default `AudioListener` exists — no SFX/music system) and **animations** (only the point scale-up highlight in `PointClick.SetHighlighted`). Add an audio manager script + prefab if needed.

### The face-closure idea (the one non-obvious algorithm)
A new edge closes at most two minimal cells. Walk each side by, at every vertex, taking the
neighbor **immediately clockwise** from the edge you arrived on, until you return to the start —
then keep only faces with **positive signed area** (bounded):

```
// GameManager.TraceFace: at vertex v arriving from u, next = neighbor just before u in
// angle-sorted order (wrap). Return the vertex loop when back at prev->start.
List<PointClick> sorted = GetSortedNeighborsByAngle(v);   // atan2(dy,dx)
int idx = sorted.IndexOf(u);
PointClick w = sorted[(idx - 1 + sorted.Count) % sorted.Count];
```
