# Fallaball — Performance Report
*Rule: only numbers measured on a real device are recorded as results. Targets are labelled as targets.*

## Status: first device results recorded (2026-12-20), long-run data still missing
First device results (2026-12-20, one mid-range phone, short runs) are in the table below. Anything not in that table is still a target, not a result.

## Targets (goals, not results)
| Metric | Target |
|---|---|
| Frame rate | 60 FPS sustained on a mid-range Android phone (30 FPS option available) |
| p99 frame time | ≤ 20 ms at the 60 FPS setting |
| Per-run GC allocations from gameplay | ~0 (pooling everywhere; verify in Profiler) |
| Draw calls | low tens (shared materials, one batch per particle type) |

## How the game measures itself
`PerformanceMonitor` records every frame of a run and appends one CSV row per run to `perf_log.csv` in the app's persistent data folder: device, GPU, OS, quality tier, target FPS, frame count, average FPS, p99 frame time, worst frame, % frames over budget, depth reached. In Auto quality the game drops to Low (render scale 0.75, no MSAA) if it detects sustained slow frames.

Pull it from a phone:
```powershell
adb pull /sdcard/Android/data/com.fallaball.endlessdrop/files/perf_log.csv .
```
Development builds also show an FPS/worst-frame line and a debug console (backtick key, or a 4-finger tap on device).

## Test protocol (5 minutes per device)
1. Install a Development APK, Settings → Graphics = Auto, Frame rate = 60.
2. Play 3 runs of at least 2 minutes (use the debug console's Autopilot to keep the run alive when needed), including Overdrive and rain/night periods.
3. Copy `perf_log.csv`; add the rows below.

## Results
| Date | Device | Android | Tier | Avg FPS | p99 ms | Worst ms | % over budget | Notes |
|---|---|---|---|---|---|---|---|---|
| 2026-12-20 | Xiaomi Poco X3 NFC (M2007J20CG), Adreno 618 | 12 (API 31) | balanced (Auto) | 59.6 / 60.0 / 60.0 / 60.0 | 16.8 / 16.7 / 16.7 / 16.7 | 50.0 / 16.7 / 16.8 / 16.7 | 0.4 / 0 / 0 / 0 | Release APK 0.1.0, four short runs (11–59 m, 149–546 frames each). First run's 50 ms worst frame is the scene warm-up. **Short runs only: the 2+ minute protocol, Overdrive, night/rain zones, thermals and battery are NOT measured.** |

## Known desktop-only observation (not a device result)
During scripted Windows playthroughs the in-game counter showed ~60 FPS with worst frames of 17–28 ms on the developer PC. This says nothing about phone performance.

> Note (2026-12-16): HDR + bloom + perspective camera were added after this report was drafted. They must be measured on a real phone; Low tier and Reduce effects disable bloom.
