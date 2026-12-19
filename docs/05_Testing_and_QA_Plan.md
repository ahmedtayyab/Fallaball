# Fallaball — Testing & QA Plan

| Area | Method | Key cases | Pass criteria |
|---|---|---|---|
| Procedural generation | EditMode + fuzz | 100k seeds × 3 difficulty bands; every consecutive chunk pair has valid corridor; no repeat within N; same seed ⇒ identical sequence | 0 invalid; determinism hash equal |
| Economy/XP | EditMode | Level curve monotonic; reward totals vs. config; rounding; max-level cap | Matches spec table |
| Power-up rules | EditMode (pure logic) | Category exclusivity, refresh, damage resolution order, Second Chance once-per-run, expiry grace | State table fully covered |
| Collision | EditMode + PlayMode | Edge grazing, swept hit at Overdrive speed, forgiveness margin, giant ball in narrowest gap | No tunnelling; no unfair deaths in replay |
| Save system | EditMode + manual | Interrupted write (kill mid-save), corrupt json, missing file, v1→v2 migration, backup recovery | Never loses more than the last run |
| Controls | Device playtest | Latency (touch→move ≤ 2 frames), sensitivity range, edge-of-screen drags, multi-touch, palm touches | Subjective ≥ 4/5 from 5 testers |
| UI | Manual matrix | 16:9, 19.5:9, 21:9, notch/cutout, small phone 5.5", tablet; text overflow; safe areas | No clipped/overlapping UI |
| Lifecycle | Device | Home button, call/notification, screen lock, rotate lock, low-memory, resume countdown | State preserved; no crash |
| Audio/haptics | Device | Mixer volumes persist, mute, interruptions, haptics off | Settings respected |
| Atmosphere | Visual | All biome × time × weather combos legible; hazard contrast measured | Contrast ≥ 3:1 |
| Performance | Profiler over USB | See below | See below |
| Regression | Smoke suite per build | Boot → play 60 s → die → restart → store buy → quit → relaunch | All green |

## Performance protocol
Device: record model, SoC, RAM, Android version, refresh rate (the report will state *only measured* values). Scenarios: idle menu; 10-min normal run; Overdrive ×10; biome + weather transitions; Second Chance ×10; **30-min soak**. Metrics: avg/p95/p99 frame time, dropped frame %, CPU main/render thread, GPU ms, draw calls/SetPass, GC alloc/frame, total memory start vs. end (growth < 5%), battery temp via `adb shell dumpsys battery`. Targets: p95 ≤ 16.7 ms on target device, 0 B/frame GC in Running, no thermal-driven drop > 10% over 30 min. Results stored in `docs/06_Performance_Report.md` (created at M1 — **currently empty: no measurements exist yet**).

## Release acceptance
All Must features pass; no P0/P1 bugs; smoke suite green on 2 devices; perf targets met or documented; save-corruption tests pass; Play policy checklist (privacy policy, data safety, Families) complete.

## Bug severity
P0 crash/data loss · P1 blocks progression/unfair death · P2 visual/functional glitch · P3 polish.
