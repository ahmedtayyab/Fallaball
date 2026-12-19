# 12 - Visual overhaul: audit, concepts, recommendation

Status: waiting for owner approval. Nothing below is implemented yet.
Mockups: `docs/concepts/concepts_sheet.png` (current build + A/B/C). They are 2D illustrations drawn to the real gameplay layout, not Unity renders.

## Audit (root causes, from the current Game View)
1. No consistent shape language: smooth glossy ball, chamfered boxes, soft clouds and low-poly rocks come from different styles.
2. Value structure is flat: platforms, sky and islands sit in the same mid-value range, so nothing separates foreground from background.
3. Lighting is one directional light plus a procedural texture; there is no contact shadow or ambient occlusion, so objects float.
4. Colour is applied per-material instead of from a palette per zone; the sky gradient does most of the work.
5. Background has depth only through fog/alpha; shapes (islands) are generic cones.
6. UI uses default pills with no matching line weight or icon style (partly fixed this session: ink outlines).

## Concepts
| | A Paper Diorama | B Clay Toybox | C Ink & Gouache |
|---|---|---|---|
| Idea | layered cut paper, soft drop shadows between layers | chunky rounded clay, soft AO, glossy-soft highlights | bold ink outline, 2-tone cel shading, halftone and hatch texture |
| Visual quality | calm, elegant, low contrast | richest depth, closest to premium casual games | strongest identity, crisp silhouettes |
| Readability at speed | weakest (pastel, low contrast ball) | good (ball is the brightest saturated object) | best (outline separates every object) |
| Originality | high | medium (crowded genre) | high |
| Feasibility in Unity/URP | easy (flat materials + shadow quad) | medium (needs baked AO / blob shadows) | medium (inverted-hull or edge shader; cheap on mobile if hull only on ball, platforms, coins) |
| Mobile performance | excellent | good | good (outlines add ~1 extra draw per object) |

## Recommendation
C (Ink & Gouache), borrowing B's soft contact shadow under platforms and ball. It answers the three biggest complaints (lineart, hierarchy, identity), reads best at 20 m/s fall speed and stays cheap on mobile. Palette per zone (Meadow, Orchard, Dusk, Frost Night, Lagoon) keeps the five environments distinct.

## Planned order after approval
1. Shared toon shader + outline pass (ball, platforms, coins) and contact shadows.
2. Platform/obstacle meshes with silhouette variety per zone.
3. Background layers (parallax hills/clouds/islands, animated).
4. Ball/coin/power-up animation and collect effects.
5. UI system (icons, line weight, transitions).
Each step: screenshot review, EditMode/PlayMode tests, and a phone frame-time check.
