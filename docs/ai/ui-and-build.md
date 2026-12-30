# UI & Build

## Scenes

| Scene | Build index | Loaded by |
|-------|:--:|-----------|
| `Assets/Scenes/MainMenu.unity` | 0 | `SceneManager.LoadScene("MainMenu")` (`GameOverUI`, `BackToMenu`) |
| `Assets/Scenes/Game.unity` | 1 | `SceneManager.LoadScene("Game")` (`MainMenu.OnStartGameClicked`) |

Scenes are loaded **by name**, so both must be in Build Settings' scene list.

## Canvases & UI

- The dots are **world-space** objects rendered by the Main Camera. The UI (score/turn/menu, game-over panel) lives on a **separate Screen-Space Overlay Canvas** drawn on top. This is why `CameraFitter` moves the *camera*, not the canvas, to fit the board.
- The in-game Canvas is Constant-Pixel-Size; `BottomHud` has its own scaled canvas. `CameraFitter` reserves `BottomHud.ReservedPixels` at the bottom, 60 px top, 40 px sides.

### UI scripts

- `BottomHud` — names, scores, Menu button, turn glow; own canvas scaled to 1080×1920 (Expand).
- `FirstPlayerToss` — coin toss before every match (not in the tutorial); calls `GameManager.SetFirstPlayer`, then the coin flies to that player's side of `BottomHud`.
- `GameOverUI` — winner/draw card (`GameOver.prefab`) with `FireworksUI`; `Show(player1, score1, player2, score2)`; Play again reloads active scene, Menu loads MainMenu. `GameManager.gameOverUI` **must be assigned** in the inspector.
- `MainMenu` — one screen: pictures and name fields for both players, width/height sliders (3–7), Play, Quit. Canvas scales from 1080×1920 (Expand).
- `IconPickerDialog` — modal grid built from `Assets/Prefabs/IconCell.prefab`; icons from `PlayerIcons.AvailableIcons`. The script must be on an always-active object: on the panel itself the first open closes immediately.
- `BackToMenu` — `RequestMenu()` opens the leave dialog mid-match, otherwise loads MainMenu.

## Prefabs

| Prefab | Contents |
|--------|----------|
| `Assets/Prefabs/Point.prefab` | SpriteRenderer + CircleCollider2D + `PointClick` |
| `Assets/Prefabs/Line.prefab` | LineRenderer (used for committed lines and the reused preview) |
| `Assets/Prefabs/IconCell.prefab` | icon-picker cell (UI Button + child Image) |

## Sorting orders (low → high)

| Order | Layer |
|:--:|-------|
| −1 | claimed region fills (`PolygonFill`) |
| 0 | committed lines (`GameManager.DrawLine`) |
| 5 | preview line (`GameManager.PreviewLine`) |
| 10 | dots (`BoardGenerator` sets on each Point's SpriteRenderer) |

Dots always render above lines.

## Icons

- Icons load from `Assets/Resources/Icons/` (must be under a `Resources` folder). Each Sprite PNG becomes a selectable icon (import with Sprite Mode = **Single**, otherwise slices show up as separate icons). If none exist, `PlayerIcons.GetFallbackSprite()` generates a white circle at runtime.
- Choices persist via `SaveSystem.Current` (PlayerPrefs) keys `player1_icon`/`player2_icon`. Names use `player1_name`/`player2_name` (`PlayerNames`).

## Android / build

- **Target:** Android, minimum SDK **25**. Build via **File → Build Profiles**.
- **Unity:** 6000.3.16f1 (Unity 6), URP 2D.
- **Input System package is required** — the whole input path uses `UnityEngine.InputSystem`. Ensure "Active Input Handling" includes the new Input System.
- **Haptics:** `HapticFeedback` drives the native Android `Vibrator`/`VibratorManager`. It needs the `android.permission.VIBRATE` permission. The code references `Handheld.Vibrate` in a never-executed branch so Unity auto-adds VIBRATE to the built manifest as a safety net; add it explicitly if customizing the manifest. No-op in Editor / non-Android.

## Editor wiring notes (no code needed for these)

- `InputController`, `HapticFeedback`, `CameraFitter` are auto-added at runtime — do **not** require them in the scene.
- To edit haptic durations in the inspector, add `HapticFeedback` to the `GameManager` GameObject in `Game.unity`.
- `GameManager.gameOverUI` and `GameManager.linePrefab` must be assigned in `Game.unity`.
- `MainMenu` slider/panel/icon references are inspector-wired.
