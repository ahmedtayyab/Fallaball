# Fallaball — Project Status & Decision Log
*Last updated 2026-12-16*

## Status (updated 2026-12-16, end of first build session)
| Area | State |
|---|---|
| Phase 1–2 docs and mockups | ✅ Complete |
| Phase 3 approval | Treated as given: you instructed "start building" |
| Core logic (`Fallaball.Core`) | ✅ Generator, validator, power-ups, progression, save, atmosphere — 30 EditMode tests pass |
| Game layer (`Fallaball.Game`) | ✅ Built: world streaming + pooling, floating origin, steering, camera, run loop, power-ups, atmosphere, FX, synthesised audio, haptics hook, UI (menu, HUD, pause, results, store, settings, tutorial), debug console |
| Tests | ✅ 30 EditMode (incl. 40-seed × 4 km bot-survival simulation) + 4 PlayMode (real scene, autopilot, floating origin, death/save) all pass |
| Windows builds | ✅ Dev and Release build; the release player contains no debug/automation types (checked in the compiled DLL) |
| **Android APK** | ✅ Release APK (arm64, ~33 MB) builds headless and runs on a Poco X3 NFC (Android 12). See the 2026-12-20 update. |
| **Device performance** | 🟡 First measurements only: ~60 FPS on Adreno 618, Balanced tier, short runs. Long runs, thermals, battery and other devices are not measured. |
| Visual verification | ✅ Scripted Windows playthrough screenshots reviewed (menu, store, settings, run, Overdrive, Shield, night, rain, fog, aurora, sunset, results) |

### What is NOT done / not verified
- No APK, no on-device touch feel, haptics or audio mix check (synthesised audio was never listened to by me).
- Frame-rate figures shown in dev screenshots come from a desktop PC and say nothing about a mid-range phone.
- Rain and fog are subtle in screenshots; balance them by eye on device.
- Not implemented (post-MVP per GDD): Daily Challenge, achievements, extra biomes, localisation, cloud save, real ads/IAP.
- The save file written by PlayMode tests lives in the Unity editor's `persistentDataPath`; delete it for a clean first-run experience.

## Needed from you
1. **Install Android Build Support** (details in D-09) — then run `Fallaball ▸ Build ▸ Android Development APK`.
2. Plug in a phone (USB debugging) so `docs/09_Performance_Report.md` can be filled with real numbers.
3. Tell me the phone model / Android version.

## Decision log
| ID | Date | Decision | Alternatives | Rationale |
|---|---|---|---|---|
| D-01 | 2026-12-16 | Use Unity 6000.3.5f2 | 2022.3.62f3 (has Android) | Brief prefers Unity 6 LTS; needs Android module added |
| D-02 | 2026-12-16 | Project root `D:\Projects\Fallaball` | other D: folders | New, non-conflicting |
| D-03 | 2026-12-16 | Custom kinematic movement + analytic collision | Rigidbody2D | Determinism, no tunnelling, perf |
| D-04 | 2026-12-16 | URP 3D renderer + ortho camera (provisional) | 2D Renderer mixing | Verify on device in M1 |
| D-05 | 2026-12-16 | Art direction A "Soft Diorama" (proposed) | B Neon Glass, C Paper-Cut | See art doc |
| D-06 | 2026-12-16 | Skip 4 of 7 candidate skill repos | — | Paid dependency / stale / bloat |
| D-07 | 2026-12-16 | Floating origin + double depth counter | Large coordinates | Precision on endless runs |
| D-08 | 2026-12-16 | Everything built at runtime from one tiny scene (`GameBootstrap`) with procedural textures, runtime-synthesised audio and code-built uGUI | Hand-authored prefabs/scene, imported art/audio | No licensing risk, tiny build, whole object graph readable in one file, repeatable via `ProjectBuilder.SetupAll` |
| D-09 | 2026-12-16 | **Correction:** the Android module for 6000.3.5f2 is **1.5 GB download / ~6.8 GB installed** (plus OpenJDK 118 MB, SDK tools 1.3 GB, NDK 0.8 GB), not "1–2 GB" as earlier docs said. Editor folder needs admin rights. | Prototype in 2022.3 (has Android) | C: has ~10 GB free, so the install fits but is large; I did not install it without your approval |
| D-10 | 2026-12-16 | One rounded font family (Baloo 2); Nunito dropped | Baloo 2 + Nunito | Nunito's variable-font default instance rendered too light for small UI text |
| D-11 | 2026-12-16 | Particle effects via one CPU-simulated quad batch per material (`QuadBatch`) instead of ParticleSystems | ParticleSystem | One draw call each, hard capacity budget, trivial to scale down with Reduce Effects |
| D-12 | 2026-12-16 | Input System package only (`activeInputHandler = 1`) | Legacy input / both | Touch + mouse + keyboard through one API |
| D-13 | 2026-12-16 | Backend: anonymous device-bound id + secret, RLS on with no policies, SECURITY DEFINER RPCs with server-side plausibility checks | Supabase Auth, third-party leaderboard | No personal data, no sign-up friction, anon key cannot read or write tables directly. **Unverified**: Supabase project creation was blocked by the org's free-project limit; SQL never ran (see `11_Backend_Setup.md`) |
| D-14 | 2026-12-16 | Weekly season prizes are cosmetic only (skins + coins, not purchasable) | Gameplay advantages | Fairness; keeps the leaderboard honest |
| D-15 | 2026-12-16 | Perspective camera (32 deg FOV) replaces orthographic (supersedes D-04) | Ortho | Real depth and natural backdrop parallax; gameplay still on the z = 0 plane |
| D-16 | 2026-12-16 | URP HDR + runtime post-FX (bloom, vignette, grading); off on Low tier / Reduce effects | No post-processing | Modern look. Cost unmeasured on device |
| D-17 | 2026-12-16 | Depth zones (400 m each: Meadow, Orchard, Dusk, Frost Night, Lagoon Dawn) replace random weather; cross-fade 120 m around borders | Random weather schedule | Players found random changes confusing; the journey is now predictable and tested |
| D-18 | 2026-12-16 | Fall speed is linear in depth, 7 to 20 over 3000 m | Smoothstep from 6.5 to 15 | Speed-up felt flat early; linear makes it constant and noticeable. Bot fairness test still passes |
| D-19 | 2026-12-16 | Voice announcer lines (`Resources/Voice`) with a Settings toggle. Current WAVs are placeholders from Windows SAPI | Licensed recordings | **Replace before release**: redistribution rights of SAPI output not confirmed |
| D-20 | 2026-12-16 | Per-skin particle effects (`BallEffect`) on the shared quad-batch system | ParticleSystem per skin | Same budget and Reduce Effects handling as other FX |

### Update 2026-12-16 (late)
- Added: accounts (offline-first), 7 rank tiers, daily rewards, missions, leaderboard + profile screens, season skins, 16 balls, voice announcer, depth zones, perspective camera + post-FX, per-skin effects, new SFX/music.
- Tests: 40 EditMode (incl. zone continuity and speed ramp) and 4 PlayMode pass.
- Still not verified: audio by ear, device performance, Android build size (estimate 25-40 MB, unmeasured), online leaderboard against a live backend.


### Update 2026-12-17: 25 premium skins
- Added 25 premium skins (5 Rare, 8 Epic, 8 Legendary, 4 Mythic incl. Mythic rarity) approved from `docs/concepts/skin_catalogue.html`. Each has a procedural painter (`PremiumSkins`), emissive pulse, optional 3D accessory (Saturn ring, Black Hole accretion disc, Starship fins), two layered particle effects with 3D depth (`FxService.SkinEffect`), a trail style/colours, and its own synthesised pickup + Overdrive sound (`SkinSynth`, `SkinSound`).
- Store: card previews share the effect code (`UiBallFx`), popups show the real ball in a drag-to-rotate 3D stage (`BallPreviewStage`, RenderTexture, camera only active while shown), per-gate requirement lists (level, best depth, coins collected, power-ups, runs) and a TRY IT button that equips a locked skin until the next run ends.
- Decisions: D-21 skins are cosmetic only (collision size, movement and balance unchanged); D-22 requirement gates read lifetime stats from the save so no new save fields are needed; D-23 prices follow the catalogue, which is untested economy (no balance data yet).
- Bug found while verifying: `Mathf.SmoothStep(from,to,t)` is a lerp, not an edge smoothstep, which made the ring texture ~1 percent opaque. Fixed and re-captured.
- Verified: Windows dev build screenshot playthrough, 0 exceptions, 25 skins captured in-run, store, popups; EditMode 40/40, PlayMode 4/4. NOT verified: device frame rate/thermals with the new effects, audio by ear, other aspect ratios, balance of the new prices.

### Update 2026-12-20: first device build
- Installed Unity 6000.3.5f2 + Android Build Support (Windows was reinstalled) and built the release APK headless: `Unity -batchmode -buildTarget Android -executeMethod Fallaball.EditorTools.ProjectBuilder.BuildAndroidRelease` (set `FB_ANDROID_ROOT=D:/Android`).
- **Bug found only on device:** the previous release APK crashed `GameBootstrap.Awake` (`SphereCollider doesn't exist`) because IL2CPP managed stripping removed the physics module used by `GameObject.CreatePrimitive`. Only the Daily screen appeared. Fixed with `Assets/link.xml` preserving `UnityEngine.PhysicsModule` and `Physics2DModule`. Verified on the phone: menu, run, game-over, no errors in logcat.
- D-24: release APKs are signed with Unity's debug keystore (sideload/portfolio only). Create a real keystore before any Play Store upload.
- Known issues: voice announcer WAVs are still SAPI placeholders (D-19, redistribution rights unconfirmed); online leaderboard not connected (no `OnlineConfig.json`); audio not judged by ear; long-run performance, thermals and battery unmeasured.
