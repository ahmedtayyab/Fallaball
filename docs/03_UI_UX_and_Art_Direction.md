# Fallaball — UI/UX & Art Direction Document
*v0.1 · Visual mockups: open `docs/design/mockups/index.html` in any browser (screens are real rendered HTML/SVG, not descriptions).*

## 1. Art directions evaluated
| | A — **Soft Diorama** (recommended) | B — Neon Glass | C — Paper-Cut Layers |
|---|---|---|---|
| Idea | Clay-soft, rounded architectural miniatures lit by a warm key light and cool fill; matte materials, gentle gradients, tilt-shift feel | Dark glassy world, emissive edges, bloom | Flat layered paper silhouettes with grain and drop-shadows |
| Strengths | Premium & friendly across ages; reads as "real object"; cheap shaders (matte + rim); biome palettes swap easily; strong thumbnail identity | Strong at night/Neon Skyline; dramatic | Very cheap, distinctive, 2D-friendly |
| Weaknesses | Needs disciplined shape language and lighting | **Generic "neon gradient" look the brief rejects**; bloom cost; tiring on eyes | Weaker sense of depth/speed; less "premium 3D" |
| Mobile cost | Low (matte, no shadows) | Medium–High (bloom, transparency) | Lowest |
| Fit to brief | ★★★★★ | ★★ | ★★★ |
**Recommendation: A — Soft Diorama**, with Neon Skyline built as a *biome* inside the same system (night palette, emissive rim accents) rather than as the whole identity. Elements from C (grain, layered parallax silhouettes) are borrowed for backgrounds.

## 2. Visual identity
- **Shape language:** rounded rectangles, arches, cylinders, chamfered edges; corner radius ≥ 12% of object width. Hazards: slightly sharper, with chevron/stripe markings. Collectibles: round/organic.
- **Colour logic (never changes between biomes):** *Hazards = warm coral/amber rim + stripe*; *Safe/structure = cool neutral*; *Rewards = gold*; *Power-ups = unique hue + ring + icon*; *Ball = highest local contrast/saturation*.
- **Materials:** matte clay/ceramic, soft rubber, frosted glass, brushed metal for tech objects. Subtle noise grain overlay (3%).
- **Lighting:** 1 directional key (warm, from upper-left), ambient gradient fill, rim light on ball and hazards. No real-time shadows; contact blob under ground-based props.
- **Proportions:** ball Ø = 1 unit; playfield width 7.2 units; minimum gap = 2.4 units; platform thickness 0.6.
- **Camera:** orthographic, size ≈ 9.5 (≈ 19 units visible vertically); ball held at ≈ 38% from the top of the screen (upper-middle) so ~60% of the upcoming world is visible.

## 3. Palette tokens
| Token | Hex | Use |
|---|---|---|
| Ink | `#1F2540` | Text on light, outlines |
| Cream | `#FFF6E5` | Panels, light text |
| Brand Coral | `#FF6B57` | Primary button, hazards accent |
| Brand Sun | `#FFC933` | Coins, rewards, highlights |
| Brand Teal | `#2EC4B6` | Secondary actions, safe cues |
| Brand Violet | `#7B5CFF` | Power-ups, XP |
| Sky Gardens | sky `#8FD3FF → #D9F4FF`, grass `#7ED28B`, stone `#F2E3C9` | Biome 1 |
| Cloud Ruins | `#B9C6E8`, `#EBD9C4`, `#6E7BA8` | Biome 2 |
| Neon Skyline | `#141A3A`, `#2B2F6B`, accents `#FF4FA3` `#37E3E0` | Biome 3 (night) |
| Crystal Dimension | `#2A1B5E`, `#8E6BFF`, `#6CF0D4` | Biome 4 |
| Ocean Deep | `#06304F`, `#0F7C9B`, `#7FE8E0` | Biome 5 |
| Outer Worlds | `#0B0C1E`, `#4B3FA8`, `#FFB86B` | Biome 6 |
Contrast rule: text ≥ 4.5:1 (WCAG AA); hazard-to-background ≥ 3:1 in every atmosphere state.

## 4. Typography
Headline: **Baloo 2 ExtraBold** (SIL OFL, Google Fonts) — rounded, friendly. Body/UI text: Baloo 2 as well (Nunito was dropped, D-10). Numerals tabular for score counters. Min text size 14 sp; primary buttons 20–24 sp. (Mockups use system rounded fallbacks; real fonts are bundled at implementation and logged in the Asset Register.)

## 5. UI design system
- Buttons: pill, 56–72 px height, 3D "pressed-lip" (bottom shadow 6 px); press = 6% scale down + 40 ms haptic tick.
- Panels: cream cards, 28 px radius, soft shadow, top "tab" header ribbons.
- Icons: 2.5 px stroke rounded, filled accent; one icon family drawn in-house (SVG) for consistency.
- Thumb zone: primary actions in the bottom 35% of the screen; HUD info in the top 12%, kept out of the steering area. Play/Restart ≥ 72 px tall, centred.
- Safe areas: all anchored UI inside `Screen.safeArea` with a 16 px margin; backgrounds bleed to edges.
- Reference size 1080×1920, canvas scaler *match = 0.5*, tested aspect 16:9 → 21:9.

## 6. Screens (see mockups for each)
1 Splash · 2 Main menu · 3 First-time tutorial · 4 Gameplay HUD · 5 Biomes (3 shown) · 6 Time/weather variants · 7 Power-up states · 8 Overdrive · 9 Second Chance sequence · 10 Pause · 11 Game over · 12 New record · 13 XP/level-up · 14 Collection/store · 15 Preview/equip · 16 Daily challenge · 17 Achievements · 18 Settings · 19 Popups.

## 7. User flow
```mermaid
flowchart LR
  S[Splash] --> M[Main Menu]
  M -->|Play| T{First time?}
  T -->|yes| TU[Tutorial] --> G[Gameplay]
  T -->|no| G
  G --> P[Pause] --> G
  P --> M
  G --> GO[Game Over] -->|Restart| G
  GO --> R[New Record] --> GO
  GO --> L[XP / Level Up] --> GO
  GO --> M
  M --> ST[Collection/Store] --> PV[Preview/Equip] --> CP[Confirm popup] --> ST
  M --> D[Daily Challenge] --> G
  M --> A[Achievements]
  M --> SE[Settings]
```
(A rendered version is in the mockup page.)

## 8. Animation & game-feel principles
Ease-out-back on panel entry (220 ms), button squash/stretch, coin pickup = arc to HUD counter with 12-frame pitch-rising chime, number counters roll up, camera punch ≤ 3% size on Overdrive, **max screen shake 0.15 units** (0 when Reduce Motion), flashes ≤ 3 Hz and ≤ 25% screen luminance delta, restart transition ≤ 400 ms. Haptics: light tick on collect, medium on break, heavy double-pulse on revive.

## 9. Audio direction
Warm, airy music (soft mallets, pads, light percussion) in 4 intensity stems (calm / flow / drive / overdrive) crossfaded by run intensity; SFX are rounded and short; pickup pitch ladders; ambient beds per biome/weather. Sources: original synthesis or CC0 only (logged).

## 10. Accessibility
Colour-blind-safe pairing (hazards also differ by *shape + stripe pattern*, not colour alone), Reduce Visual Effects, Reduce Shake/Flash, haptics toggle, adjustable sensitivity, one-hand portrait play, no timed text, left/right-handed HUD mirror (post-MVP).
