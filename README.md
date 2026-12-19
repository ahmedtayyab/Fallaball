# Fallaball: Endless Drop

A portrait, one-finger, hybrid-casual endless-faller for Android by **Nexivologics**. Slide a ball through procedurally generated gaps, collect coins and power-ups, and fall through five depth zones that change the sky, weather and speed.

**Download the Android preview (APK):** [latest release](https://github.com/ahmedtayyab/Fallaball-releases/releases/latest) (sideload; not on Google Play)

## Highlights
- Unity 6 (6000.3.5f2), URP, C#, IL2CPP, arm64.
- Seeded procedural world generation with an independent validator and a bot-fairness simulation.
- Pure-C# core (`Fallaball.Core`) with EditMode tests; PlayMode tests drive the real scene.
- Power-ups (Overdrive, Shield, Second Chance), ranks, daily rewards and missions, 16 balls plus 25 premium skins with per-skin effects and sounds.
- Everything built at runtime from one tiny scene: procedural textures, runtime-synthesised audio, code-built uGUI.
- Measured about 60 FPS on a Poco X3 NFC (Adreno 618, Android 12), Balanced tier, short runs. See [docs/09_Performance_Report.md](docs/09_Performance_Report.md) for what is and is not measured.

## Build
Open the project with Unity 6000.3.5f2 (Android Build Support installed), or headless:

```
Unity -batchmode -quit -buildTarget Android -executeMethod Fallaball.EditorTools.ProjectBuilder.BuildAndroidRelease
```

Details in [docs/07_Developer_Guide.md](docs/07_Developer_Guide.md). Tests: `tools/run_tests.ps1`.

## Not in this repository
The online leaderboard backend (SQL) and the announcer voice clips are omitted; the game runs fully offline and is silent on those lines. Internal planning documents are also omitted.

## License
Copyright © Nexivologics / Ahmad Tayyab. All rights reserved. The source is published for viewing and portfolio purposes; no licence to reuse it is granted.
