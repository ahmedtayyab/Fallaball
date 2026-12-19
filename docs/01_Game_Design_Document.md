# Fallaball: Endless Drop — Game Design Document (GDD)
*v0.1 · 2026-12-16 · Tagline: **Fall. Explore. Repeat.***

## 1. Executive summary
Fallaball is a portrait, one-finger, hybrid-casual endless-falling arcade game. A ball falls through a procedurally generated vertical world; the player slides it left/right to thread gaps, grab coins and trigger power-ups. The world changes biome, weather and time of day as you descend, so *curiosity* ("what's below?") pulls the player forward as much as score does. Visuals are premium stylized 2.5D (lightweight 3D meshes under an orthographic camera) on a strict mobile budget.

## 2. Vision & pillars
1. **Fun first** — a run is never punishing; failure is quick, restart is instant.
2. **One-finger clarity** — learnable in 3 seconds, no text-heavy tutorial.
3. **Descent as discovery** — every ~60–90 s the world shows something new.
4. **Juicy, not noisy** — satisfying feedback, never obscuring obstacles.
5. **Fair always** — every generated section has a verified safe path.

## 3. Target audience & market position
Broad casual audience (ages 7+ to adult), commuters and short-session players. Positioned between *Helix Jump*-style simplicity and *Alto's Odyssey*-style atmosphere: a "calm-to-thrilling" falling game with collectible cosmetics. Differentiators: evolving biomes + atmosphere layering, Overdrive speed set-piece, Second Chance revive moment. Content rating target: Everyone (no violence, no gambling mechanics).

## 4. Core mechanics
| Mechanic | Rule |
|---|---|
| Fall | Ball descends automatically at `fallSpeed(depth)` (data-driven curve). Camera follows; world scrolls up visually. |
| Steering | Horizontal only. **Default: relative drag** (finger delta moves ball; no need to touch the ball). Alternatives prototyped in M1 playtest: absolute follow, tilt (off by default). Sensitivity setting. |
| Collision | Hazard hit = lose run (unless Shield/Second Chance/Overdrive). Hitboxes are slightly *smaller* than visuals (forgiveness margin ≥ 8%). Walls = soft slide, not death. |
| Coins | Collected on touch; magnet range power-up. |
| Depth | Metres fallen; primary score driver. |
| Score | `depth × 1 + coinsCollected × 5 + nearMissBonus`; tunable in data. |
| XP | Per run: `depth/10 + coins + bonusEvents`; feeds account level. |

### Core loop (≈ 60–180 s)
`Tap Play → fall/steer/collect → crash → results (coins, XP, record) → one-tap Restart` (or Store/Home).
### Meta loop
`Earn coins/XP → level up → unlock/buy cosmetics & biomes → equip → run again`; plus daily challenge & achievements.

## 5. Difficulty philosophy
- Early depth (0–300 m): wide gaps, slow speed, relaxed coin sections. First crash is unlikely in 20 s.
- Difficulty rises via **speed, pattern combination and movement**, with a *floor* on gap width (never below ball diameter × 2.4 at normal size).
- **Rubber-band assist:** after 3 consecutive early deaths, next run begins with a free Shield (hidden, configurable).
- **Relaxed sections** every ~400 m (coin ribbons, scenic) as breathers; intensity follows a sawtooth curve.
- No impossible combinations: every chunk validated (see TDD §World Generation).

## 6. Power-ups
| ID | Effect | Duration | Priority |
|---|---|---|---|
| Overdrive (signature) | Speed ×2.2, smash breakable obstacles, speed lines, FOV/zoom, haptics; safe slow-down exit | 5 s | **MVP** |
| Second Chance (rare) | Auto-saves from one fatal hit: slow-mo pause, shatter, rebuild, shockwave clears nearby hazards, 2 s invulnerability. Max **1 per run** | one-shot | **MVP** |
| Shield | Absorbs 1 hit, break VFX | until hit / 12 s | v1.0 |
| Coin Magnet | Pulls coins within radius | 8 s | v1.0 |
| Time Warp | World speed ×0.6, eased | 5 s | v1.1 |
| Giant Ball | Scale ×1.6, smashes breakables; spawns only where openings allow | 6 s | v1.1 |
| Mini Ball | Scale ×0.65 | 8 s | v1.1 |
| Rainbow Rush | Phase through designated hazards | 4 s | v1.2 |

### Power-up rules (state machine)
- Categories: **Movement** (Overdrive, Time Warp), **Body** (Giant, Mini), **Protection** (Shield, Rainbow, Second Chance), **Utility** (Magnet).
- One active per category. Picking up another of the same category **refreshes** duration (no stacking multiplicative effects). Giant and Mini are mutually exclusive (newer replaces older).
- Overdrive suppresses new hazard damage; Protection effects pause (not consume) during it.
- Damage resolution order: **Overdrive/Rainbow (ignore) → Shield (consume) → Second Chance (consume, revive) → death**.
- Expiry always eases out (0.4–0.6 s) and grants 0.75 s grace invulnerability.

```mermaid
stateDiagram-v2
  [*] --> Falling
  Falling --> Overdrive: pickup
  Overdrive --> Falling: expire (ease + grace)
  Falling --> Hit: hazard contact
  Hit --> Falling: Shield consumed
  Hit --> Reviving: Second Chance available
  Reviving --> Falling: rebuilt + shockwave + 2s i-frames
  Hit --> Dead: no protection
  Dead --> Results
  Results --> Falling: Restart
```

## 7. Obstacles (introduction schedule)
| Depth | New element |
|---|---|
| 0 m | Static platforms with wide gap |
| ~150 m | Slow horizontal movers |
| ~350 m | Rotating bars (slow) |
| ~600 m | Opening/closing gates (telegraphed) |
| ~900 m | Breakable platforms, bouncers |
| ~1300 m | Biome-specific (laser gate w/ 1 s telegraph, etc.) |
Every hazard: unique silhouette, consistent danger colour language (warm = hazard, cool/neutral = safe, gold = reward).

## 8. Biomes (MVP = 1 polished, then expand)
Recommended set after art exploration (see UI/Art doc): **Sky Gardens → Cloud Ruins → Neon Skyline (night) → Crystal Dimension → Ocean Deep → Outer Worlds**. MVP ships *Sky Gardens* fully polished with 4 atmosphere states (Morning, Daylight, Sunset, Night) + Fog/Rain overlays; Cloud Ruins is first expansion. Biome, weather, time-of-day and difficulty are **four independent ScriptableObject-driven systems**.

## 9. Atmosphere systems
Time of day cycles Morning → Day → Golden → Sunset → Night → Sunrise over ~8 min of play. Weather (clear, cloudy, light fog, rain, rare aurora) is a weighted random layer. All transitions are 6–10 s lerps of palette, light, fog, particles, ambient audio; weather never reduces obstacle contrast below a minimum (validated by a contrast rule: hazards use emissive rim light that weather does not dim).

## 10. Bonus events
Coin shower, rainbow tunnel (MVP+), treasure portal, relaxed zone. Event director triggers at most one per ~90 s, never within 10 s of a hard section. Advanced events are post-MVP.

## 11. Economy & progression (all values in ScriptableObjects)
| Resource | Source | Sink |
|---|---|---|
| Coins | Pickups, run end bonus, daily reward | Cosmetics |
| XP | Per-run formula | Account level (never spent) |
| Depth/Score | Run results | Records, achievements, future leaderboard |
Level curve: `xpToNext(L) = 100 × L^1.35` (tunable). Rewards every level: coins, every 5 levels: cosmetic/biome unlock.
Starter pricing guideline: common ball 300 coins, rare 1,200, epic 3,000; average run ≈ 120 coins → first purchase in ~3 runs, rare in ~10. **No premium currency.** Some cosmetics are achievement-locked (Ghost: reach 1000 m; Black Hole: all biomes seen).
Missed days: daily reward streak **pauses, never resets**.

## 12. Cosmetics
Ball skins (material, pattern, idle anim, trail, impact effect, sound). Initial 12: Signature, Watermelon, Basketball, Ice Marble, Panda, Robot, Ghost, Fireball, Saturn, Black Hole, Jelly, Disco, Golden. MVP ships ~6 with the shared ball shader (pattern textures + trail variants), rest are data-only additions. **No gameplay effect.**

## 13. Game modes
Classic (MVP) → Daily Challenge (seeded, v1.0) → Zen / Rush / Time Attack (future).

## 14. Retention
Daily challenge, daily/weekly missions (3 each), achievements, personal bests, discoverable biomes, cosmetic collection, optional daily reward. Offline-first; online (leaderboards, cloud save) deferred.

## 15. Monetization (deferred, modular)
None in MVP. Later options (require your approval): rewarded ad for coin double / extra Second Chance, one-time "Remove Ads/Supporter" purchase, optional cosmetic IAP. Children's-audience safeguards (Google Families policy, no personalized ads for under-13) apply.

## 16. Scope tiers
| Tier | Contents |
|---|---|
| **Portfolio MVP** | Controls, Sky Gardens biome with atmosphere cycle, procedural chunks + validator, coins/XP, Overdrive + Second Chance + Shield, menu/results/store (6 balls), local save, settings, audio pass, measured Android perf |
| **Commercial 1.0** | + Cloud Ruins & Neon Skyline, Magnet/Time Warp/Giant/Mini, Daily Challenge, achievements, missions, 12 balls, Play Store assets |
| **Future** | Rainbow Rush, more biomes, events, leaderboards, cloud save, iOS |
