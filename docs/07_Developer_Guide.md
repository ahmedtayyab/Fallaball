# Quick start (implemented project)
Unity 6000.3.5f2. Open `D:\Projects\Fallaball` in Unity Hub. Scripts live in `Assets/_Fallaball/Scripts/{Core,Game,Editor}`.

| Task | How |
|---|---|
| Rebuild all generated assets/scene/settings | Menu **Fallaball ▸ Build ▸ Setup All** — or headless: `Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod Fallaball.EditorTools.ProjectBuilder.SetupAll` (on a fresh clone run `...ProjectBuilder.ImportTmpOnly` first, without `-quit`) |
| Run EditMode / PlayMode tests | `powershell -File tools\run_tests.ps1 -Platform EditMode` (or `PlayMode`); results in `logs\` |
| Windows dev / release player | **Fallaball ▸ Build ▸ Windows Development Build** (output `Builds/`) |
| Visual regression walk-through | Run a *Development* Windows build with `-fbshots <folder> -screen-width 540 -screen-height 1170`: it plays itself and saves 13 screenshots |
| Android APK | Needs Android Build Support installed in Unity Hub, then **Fallaball ▸ Build ▸ Android Development APK** |
| Tune balance | Edit `Assets/_Fallaball/Resources/GameConfig.asset` (tuning + ball catalogue) |
| Add a ball skin | *Create ▸ Fallaball ▸ Ball Definition*, add it to GameConfig.balls |
| Debug console | Editor/Development builds only: backtick key (4-finger tap on device) |

Flow of control: `GameBootstrap.Awake` builds everything → `RunController.Update` runs the fixed-step simulation → views (`UiManager`, FX, audio) react to its events.

---
# Fallaball — Developer Guide
*Skeleton for Phase 1. Sections marked (M#) are filled as milestones land.*

## Setup
1. Unity Hub → Installs → 6000.3.5f2 → Add modules → **Android Build Support** (+ OpenJDK). (M0)
2. Preferences → External Tools → untick bundled SDK/NDK; set Android SDK = `D:\DevTools\android-sdk`, NDK = `D:\DevTools\android-sdk\ndk\28.2.13676358`, JDK = Unity bundled.
3. Phone: Developer options → USB debugging; verify with `adb devices`.
4. Open `D:\Projects\Fallaball` in Unity Hub. Build: File → Build Profiles → Android → Build And Run.

## Folder organisation
See TDD §3. Content lives in `Assets/_Fallaball/Data` (ScriptableObjects); code in `Scripts` by feature with asmdefs.

## Modify content without code (M3+)
Add ball: *Create → Fallaball → Ball Definition*, assign material/trail, set price, add to `BallCatalog`. Tune economy: `EconomyConfig`. Difficulty: `DifficultyProfile` curves. Patterns: duplicate a chunk prefab, set corridors, add to biome `ChunkPool`; **Window → Fallaball → Chunk Validator** checks it.

## Debug & profile
Dev builds show the debug overlay (triple-tap top-left). Profiler: Build Profiles → Development Build + Autoconnect Profiler. `adb logcat -s Unity`.

## Git conventions
Conventional commit prefixes (`feat:`, `fix:`, `perf:`, `docs:`, `test:`), one logical change per commit, `.meta` files tracked, Unity `.gitignore` (Library/Temp/Logs/Builds excluded).
