# Repository Guidelines

## Project Overview

«Зомби в доме» — turn-based board game for 2–5 hot-seat players, built with **Unity 2020.3.0f1** (`ProjectSettings/ProjectVersion.txt`, revision `c7b5465681fb`). Namespace `Zombies`; all user-facing text and XML doc comments are in Russian. The game: players control heroes inside a 12×12 house, spinning a sector dial to move, reveal card cells, fight monsters, and win by driving away in the pickup truck with the Key + Canister. The repo is a Unity project (not a package); there is no npm/bun/CI tooling — the Unity Editor is the build, run, and test environment.

## Architecture & Data Flow

The key layering decision: **all game rules live in Unity-free C#**; Unity types appear only in the presentation layer.

- `Assets/Scripts/Core/` — pure C#, no `UnityEngine` dependency: `Board.cs` (grid topology), `Cards.cs` (card/hero/difficulty data), `GameEngine.cs` (full rules, phase state machine, seeded `System.Random`).
- `Assets/Scripts/` root — presentation: `Game.cs` (IMGUI UI, singleton `Game.instance`, ~958 lines), `Tile.cs` (click input), `AlignTiles.cs` (instantiates the 12×12 tile grid + wall cubes), `Art.cs` (static texture cache, shader material creation).
- Flow: `Tile.OnMouseUpAsButton()` → `Game.instance.CellClicked(cell)` → dispatches to `GameEngine` methods (`ChooseHero`, `MoveHeroTo`, `EscapeTo`). The engine never calls back into Unity; `Game.Update`/`LateUpdate` read engine state each frame (`SyncTokens`, `Repaint`) and draw the IMGUI panel in `OnGUI`.
- **Phase state machine** (`GameEngine.Phase`): `Roll → ChooseHero → Move → Battle → BattleEscape → GameOver` (plus internal `ZombieChoose`/`ZombieMove` transitions). The zombie phase runs automatically every round after all living players have acted, even before anyone is eliminated (`NextZombie` → `AutoZombieTurn`): every living monster on the field moves once and chases the nearest reachable hero along the cheapest Dijkstra path (`MonsterPaths`: open passage = 1 step, boarded door/window = 3 steps, so boards slow monsters down and can force a detour or an extra turn; monsters rip crossed boards via `BreakBoards`). Battles pause the phase until the hero resolves them via `BattleSpin`/`EscapeTo`. Every UI path guards on `engine.phase`; phase hints live in `Game.PhaseHint`.
- **Determinism**: all randomness flows through `GameEngine.rng = new System.Random(seed)`. Tests construct engines with fixed seeds; `Game.StartGame()` uses `seed = DateTime.Now.Ticks & 0x7fffffff` and increments per game. Never introduce `System.DateTime`/ungseeded `Random` into the core.
- **Board indexing** (`Board.cs`): char layout is 25 rows of 24–25 chars — `#` wall, `D` door, `W` window, `.` floor, `o` outdoor, `S` start, `C` car. Cell content maps to char `(col=2x, row=2*(Size-1-y)+1)`; openings to `(2x+1, row±1)` / `(2x±1, row)`. `Board.At()` clamps out-of-bounds to `'#'`. The ctor throws `ArgumentException` on wrong row count or missing `S`/`C`; a consistency pass then mirrors wall/opening state across neighbours.
- **Enum-order coupling**: `CardKind` order is load-bearing — range checks `IsMonster` = `kind <= Boss`, plus `IsMelee`/`IsRanged`/`IsWeapon` rely on contiguous ordering. Do not reorder, insert, or alphabetize the enum.

## Key Directories

```
Assets/Scripts/Core/   Board.cs, Cards.cs, GameEngine.cs  — Unity-free rules (namespace Zombies)
Assets/Scripts/        Game.cs, Tile.cs, AlignTiles.cs, Art.cs — presentation
Assets/Scripts/Scripts.asmdef      asmdef "Scripts", no references
Assets/Tests/          4 NUnit test files + Tests.asmdef (Editor-only, refs Scripts + TestRunners)
Assets/Prefabs/        Tile.prefab (+ Prefabs.asmdef)
Assets/Resources/      Sprite.shader (shader "Zombies/Sprite"), Sprites/ (28 game sprites),
                       Ui/ (dial, bite, melee, ranged, escape, skull, steps, gold, Arrow/arrow_00..71)
Assets/Scenes/         SampleScene.unity (the only scene)
ProjectSettings/        Unity 2020.3.0f1 settings; SampleScene registered in EditorBuildSettings; AndroidTVCompatibility=1, minSdk=21
Packages/manifest.json  com.unity.test-framework 1.1.22, com.unity.textmeshpro 3.0.1
```

Unity-generated IDE files are tracked in git (`Scripts.csproj`, `Tests.csproj`, `Turn based game.sln`, `Assembly-CSharp.csproj`); `.gitignore` excludes `Library/`, `Logs/`, `Temp/`, `Obj/`, `UserSettings/`, `*.app/`, `Builds/`. Do not hand-edit the `.csproj`/`.sln` files — Unity regenerates them.

## Development Commands

- **Open/edit**: Unity 2020.3.0f1 only. The project opens in Unity Hub; opening in a newer editor will upgrade `ProjectVersion.txt` — avoid.
- **Run the game**: open `Assets/Scenes/SampleScene.unity` and press Play (`SampleScene` is registered in `EditorBuildSettings.asset`). Android builds need Android Build Support (with SDK/NDK) installed in Unity Hub.
- **Run tests**: Editor-only assembly `Assets/Tests/Tests.asmdef` → Unity Test Runner (Window ▸ General ▸ Test Runner), EditMode tab. There is no command-line test harness in the repo.
- **Compile check without Unity**: none defined. The tracked `.csproj`/`.sln` files let Visual Studio/Rider compile, but they are Unity-generated artifacts.

## Code Conventions & Common Patterns

- **Language/docs**: Russian XML doc comments (`/// <summary>…`) and Russian UI strings; keep both consistent with surrounding text. `Cards.CardKind.Title()` holds card display names.
- **Pure core rule**: anything touching `UnityEngine` belongs in `Assets/Scripts/` root, never in `Core/`. `GameEngine`'s header comment states the contract: the visual part only calls methods and reads fields.
- **State changes go through the engine**: presentation never mutates `Hero`/`Monster`/`Cell` state directly (tests do so deliberately to set up scenarios — e.g. `engine.lastRoll = 1` to force a step count; that's fine in tests only).
- **Cell accessors**: `board[x, y]` indexer; `board.Neighbour(cell, side)`; `Cell.HasClosedCard`/`HasLoot`; `Side` has an `Opposite()` extension. Reachability BFS in `Board.Reachable()` takes `canPass`/`canPassThrough`/`canEndOn` callbacks — pass them through rather than reimplementing traversal.
- **UI drawing**: everything is IMGUI (`OnGUI`, `GUILayout`) with a manual `GUI.matrix` scale (`UiScale`); no uGUI canvas. Styles are lazily built in `EnsureStyles()`. Token GameObjects are synced per-frame from engine collections via the `heroTokens`/`monsterTokens`/`cardTokens`/`lootTokens` dictionaries; `SyncCellTokens` diffs a wanted set against existing tokens — copy that pattern for any new per-cell visual.
- **Sprites**: load via `Art.Texture(name)` (`Resources/Sprites/<name>`) or `Art.Ui(name)` (`Resources/Ui/<name>`); the `Zombies/Sprite` shader (`Assets/Resources/Sprite.shader`) is used through `Art.Material(sprite, tint)`. Arrow frames are pre-rendered at 5° steps: `arrow_00`…`arrow_71`, indexed `((int)Round(angle/5) % 72 + 72) % 72`.
- **Naming**: test classes `<Subject>Test.cs` in namespace `Tests`; game enums/records in `Zombies`. `Game.cs` uses region-style comment banners (`// ---------- Клики ----------`).
- **Determinism-sensitive code**: weighted sector rolls use `level.sectorWeight[4]` indexed by `(int)sector` — keep `Sector` enum order stable (Escape=0, Bite=1, Melee=2, Ranged=3).

## Important Files

- `Assets/Scripts/Core/GameEngine.cs` — the entire rules surface: ctor `new GameEngine(playerCount, seed[, difficulty][, board])`; public methods `Spin`, `BattleSpin`, `MoveHeroTo`, `Reachable`, `EscapeReachable`/`EscapeTo`, `UseGrenade`/`UseRocketLauncher`, `NailBoard`/`PryBoard`/`Give`, `CanDriveAway`/`DriveAway`, `EndTurn`. The log list caps at 200 entries (drops oldest 100).
- `Assets/Scripts/Core/Board.cs` — `Board.Layout` (the 25-row char map — edit it here to change the house), `Cell` (openings/boarded/card/loot/monster/heroes), `Reachable` BFS.
- `Assets/Scripts/Core/Cards.cs` — `CardKind` (order-sensitive, see above), `HeroDef.All` (5 heroes: Sasha, Nastya, Max, Nadya, Boris), `DifficultyDef.All` (Easy/Normal/Hard with `sectorWeight`), `Deck.Build(playerCount, difficulty)`.
- `Assets/Scripts/Game.cs` — singleton entry point; `CellClicked` is the single input dispatch per phase; `ShowFromLog()` maps Russian log substrings ("погибает", "находит", "убивает"…) to event cards — log wording changes break this mapping.
- `Assets/Tests/GameEngineTest.cs` — the richest test: full death/zombie-phase/game-over loop driven by fixed seeds.
- `Assets/Resources/Ui/` — UI textures referenced by string name; missing ones only warn at runtime (`Art.WarmUp()`), they don't fail tests.

## Runtime/Tooling Preferences

- Editor: Unity 2020.3.0f1 (macOS arm64 host). No lockfile conflicts — `Packages/packages-lock.json` is present; don't bump `com.unity.test-framework` without re-running all tests.
- Input conventions: Space = spin the dial, Esc (or gamepad B / `JoystickButton1`) = back/pause (`Game.HandleRemoteInput`). Mouse clicks drive everything; TV remote / keyboard focus mode (`remoteMode`, yellow outline via `FocusButton`/`FocusToggle`/`RegisterBoardFocus`) uses arrows/D-pad + axes to move geometric focus over registered IMGUI rects and board cells, Enter/KeypadEnter/`JoystickButton0` to activate. Modal windows (pause/help) clear `focusItems` so background buttons aren't focusable. Android TV: `AndroidTVCompatibility: 1` and `AndroidMinSdkVersion: 21` in `ProjectSettings.asset`.
- The game runs in Play Mode only — the scene has no build registration yet; tests are Editor-only and gated by the `UNITY_INCLUDE_TESTS` constraint on `Tests.asmdef`.

## Testing & QA

- Framework: Unity Test Framework (`com.unity.test-framework` 1.1.22) + NUnit, EditMode assembly `Tests.asmdef` referencing `Scripts`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`.
- Coverage today: `BoardTest.cs` (layout shape 25 rows / 144 cells, wall symmetry both sides, reachability count 143, closed-card boarding blocking), `GameEngineTest.cs` (setup, spin range 1–5 over 200 seeds, reveal/battle, grenade vs boss rocket launcher, hero death → loot guarded → zombie phase → game over, trading adjacency, drive-away victory), `DifficultyTest.cs` (sector distribution ±0.03 over 6000 rolls, lives bonus, deck composition counts), `AlignTilesTest.cs` (instantiation 144 tiles, adjacency links).
- Test patterns to copy: construct engines with fixed seeds (`new GameEngine(2, 42)`); mutate `engine.lastRoll` to force step counts; `ClearCards()` helper to neutralize deck randomness; `PocketBoard()` mutates one `Board.Layout` row to create a dead-end cell. Statistical tests use ±0.03 tolerance on shares.
- After changing `CardKind`, `Sector`, or `Difficulty` enum order: run `DifficultyTest` and `GameEngineTest` first — range checks and `sectorWeight` indexing depend on ordering.
- No lint/format config in the repo; match surrounding style (4-space indent, Russian comments, `// ---------- … ----------` banners in `Game.cs`).