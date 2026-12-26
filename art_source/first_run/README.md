# Pictures for the first run

Everything here is for the prototype of the first run. Look at `mockups/` first.
Nothing here is used by the game yet: copy a file to `assets/` when it is needed.

- `ver13/` means the producer's download folder `C:\_video_edit\character design\chatgpt\ver13\`.
- **Temporary = yes**: a local model (Qwen-Image-Edit) made the picture or changed it. Redo it before release. The other pictures come from the producer's own AI art, so Steam's AI disclosure covers all of them.
- Scales are for a 1280x720 view where Lumi is about 130 px high. In the game: 1 world unit = 0.8 px of that view.

## How to use
- **Background**: draw order sky, wall, ground, ledges. Sky, wall and ground repeat over their full picture width. Checked at 2640 px wide, day and night: no visible seam.
- **Monsters**: same rules as `assets/monsters/combat_test`. All poses of one monster have the same height, stand on the bottom edge, are centred and face left. Suggested `view.height` in world units: Seedling 190, Slime 210, Treant 290.
- **Campfire**: change frames every 0.12 to 0.18 s in the order 0, 1, 2, 1. The pot, stones and tripod stay still. Add a warm light in the engine.
- **Whirlwind**: 0, 1, 2 at about 12 frames per second. Move or stretch it a little in code.
- **Impacts**: 0 to 3 at about 14 frames per second. Frame 3 is almost gone on purpose.

## Weak spots
- Treant `attack`: rounder body and face than the other poses. Redo it first. `ver13/C/C4/ver13_C4_28.png` is a cleaner sheet if the whole Treant is redone.
- Whirlwind and shield sign: harder and brighter than the painted art. Good for reading danger, not final.
- The three campfire frames differ only in the flame, so the light on the stones does not move.
- Slime `healed` is a little smaller than `idle`.
- The mock-ups use an old drawing of Lumi, not her game sprite, and the boss is the normal mushroom drawn bigger.

## Files

### Background

| File | Size | Use | Source | Made with | Ground line / pivot | Temporary |
|---|---|---|---|---|---|---|
| `background/sky_day.png` | 1574x941 | far layer, parallax 0.1, scale 0.82 | ver13/B/B1G/retake/ver13_B1G_7.png | tiled + graded by script | horizon hidden by the wall | no |
| `background/sky_night.png` | 1500x941 | far layer of the boss room | ver13/B/B1H/9334514f-91fd-4b20-91ef-be8ad5c89c6e.png | tiled + graded by script |  | no |
| `background/wall_day.png` | 1464x750 | middle layer, parallax 0.5, scale 0.9 | ver13/B/B2G/retake/ver13_B2G_17.png | tiled, sky cut out, faded, graded by script | bottom fades out behind the ground | no |
| `background/wall_night.png` | 1464x810 | middle layer of the boss room | ver13/B/B2H/c0ab12ff-dddc-49f3-8800-4b057ab5525e.png | tiled, sky cut out, faded, graded by script | bottom fades out behind the ground | no |
| `background/ground_day.png` | 1042x191 | ground strip, parallax 1, scale 0.75 | ver13/B/B3H/0eb1ebbd-1a57-4695-9f6f-3372402b81db.png | tiled + graded by script | feet at y = 11 | no |
| `background/ground_night.png` | 1042x191 | ground strip of the boss room | ver13/B/B3H/0eb1ebbd-1a57-4695-9f6f-3372402b81db.png | tiled + graded by script | feet at y = 11 | no |
| `background/ledge_wide_day.png` | 592x189 | wide stone ledge, day, scale 0.7 | ver13/B/B4C/34d54900-1cf2-47c5-9cb7-b9b3b38cb4af.png | cut + graded by script | feet at y = 42 | no |
| `background/ledge_wide_night.png` | 592x189 | wide stone ledge, night, scale 0.7 | ver13/B/B4C/34d54900-1cf2-47c5-9cb7-b9b3b38cb4af.png | cut + graded by script | feet at y = 42 | no |
| `background/ledge_vine_day.png` | 243x294 | small ledge with hanging vines, day, scale 0.7 | ver13/B/B4C/34d54900-1cf2-47c5-9cb7-b9b3b38cb4af.png | cut + graded by script | feet at y = 36 | no |
| `background/ledge_vine_night.png` | 243x294 | small ledge with hanging vines, night, scale 0.7 | ver13/B/B4C/34d54900-1cf2-47c5-9cb7-b9b3b38cb4af.png | cut + graded by script | feet at y = 36 | no |
| `background/ledge_root_day.png` | 497x267 | tree root ledge, day, scale 0.7 | ver13/B/B4C/34d54900-1cf2-47c5-9cb7-b9b3b38cb4af.png | cut + graded by script | feet at y = 44 | no |
| `background/ledge_root_night.png` | 497x267 | tree root ledge, night, scale 0.7 | ver13/B/B4C/34d54900-1cf2-47c5-9cb7-b9b3b38cb4af.png | cut + graded by script | feet at y = 44 | no |
| `background/ledge_small_day.png` | 220x146 | small plain ledge, day, scale 0.7 | ver13/B/B4C/34d54900-1cf2-47c5-9cb7-b9b3b38cb4af.png | cut + graded by script | feet at y = 7 | no |
| `background/ledge_small_night.png` | 220x146 | small plain ledge, night, scale 0.7 | ver13/B/B4C/34d54900-1cf2-47c5-9cb7-b9b3b38cb4af.png | cut + graded by script | feet at y = 7 | no |

### Monsters

| File | Size | Use | Source | Made with | Ground line / pivot | Temporary |
|---|---|---|---|---|---|---|
| `monsters/seedling/idle.png` | 328x383 | Seedling (the spitter): standing | ver13/C/C5/ver13_C5_2.png | cut by script | feet = bottom edge | no |
| `monsters/seedling/hop.png` | 402x383 | Seedling (the spitter): in the air (already lifted in the picture) | ver13/C/C5/ver13_C5_2.png | cut by script | feet = bottom edge | no |
| `monsters/seedling/windup.png` | 309x383 | Seedling (the spitter): cheeks full: about to spit | ver13/C/C5/ver13_C5_2.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script | feet = bottom edge | **yes** |
| `monsters/seedling/attack.png` | 309x383 | Seedling (the spitter): spits; add seed_shot.png | ver13/C/C5/ver13_C5_2.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script | feet = bottom edge | **yes** |
| `monsters/seedling/broken.png` | 292x383 | Seedling (the spitter): Break, dizzy | ver13/C/C5/ver13_C5_2.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script; stars from combat_test/beetle/broken.png | feet = bottom edge | **yes** |
| `monsters/seedling/healed.png` | 252x383 | Seedling (the spitter): awake | ver13/C/C5/ver13_C5_2.png | cut by script | feet = bottom edge | no |
| `monsters/slime/idle.png` | 289x421 | Honey Slime: standing | ver13/C/C1/ver13_C1_30.png | cut by script | feet = bottom edge | no |
| `monsters/slime/windup.png` | 336x421 | Honey Slime: squashed: about to jump | ver13/C/C1/ver13_C1_30.png | cut by script | feet = bottom edge | no |
| `monsters/slime/attack.png` | 285x421 | Honey Slime: in the air (already lifted in the picture) | ver13/C/C1/ver13_C1_30.png | cut by script | feet = bottom edge | no |
| `monsters/slime/broken.png` | 289x421 | Honey Slime: Break, dizzy | ver13/C/C1/ver13_C1_30.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script; same stars | feet = bottom edge | **yes** |
| `monsters/slime/healed.png` | 212x421 | Honey Slime: awake, flower removed | ver13/C/C1/ver13_C1_30.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script | feet = bottom edge | **yes** |
| `monsters/treant/idle.png` | 340x454 | Treant: standing | ver13/C/C4/ver13_C4_19.png | cut by script | feet = bottom edge | no |
| `monsters/treant/guard.png` | 362x454 | Treant: arm in front | ver13/C/C4/ver13_C4_19.png | cut by script | feet = bottom edge | no |
| `monsters/treant/windup.png` | 371x454 | Treant: arms up | ver13/C/C4/ver13_C4_19.png | cut by script | feet = bottom edge | no |
| `monsters/treant/attack.png` | 394x454 | Treant: fists on the ground | ver13/C/C4/ver13_C4_19.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script | feet = bottom edge | **yes** |
| `monsters/treant/broken.png` | 352x454 | Treant: Break, dizzy | ver13/C/C4/ver13_C4_19.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script; same stars | feet = bottom edge | **yes** |
| `monsters/treant/healed.png` | 331x454 | Treant: awake | ver13/C/C4/ver13_C4_19.png | cut by script | feet = bottom edge | no |

### Props

| File | Size | Use | Source | Made with | Ground line / pivot | Temporary |
|---|---|---|---|---|---|---|
| `props/campfire_0.png` | 438x484 | campfire with pot, flicker frame 0: calm flame | new object; style reference assets/props/common/chest_open.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script | ground = bottom edge, front stones; draw about 8 px lower than the ground line | **yes** |
| `props/campfire_1.png` | 438x484 | campfire with pot, flicker frame 1: flame leans right | new object; style reference assets/props/common/chest_open.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script | ground = bottom edge, front stones; draw about 8 px lower than the ground line | **yes** |
| `props/campfire_2.png` | 438x484 | campfire with pot, flicker frame 2: tall flame | new object; style reference assets/props/common/chest_open.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script | ground = bottom edge, front stones; draw about 8 px lower than the ground line | **yes** |
| `props/chest_closed.png` | 255x230 | closed chest, scale 0.37 | assets/props/common/chest.png | edge cleaned by script | ground = bottom edge | no |
| `props/chest_open.png` | 277x296 | open chest, scale 0.37 | assets/props/common/chest_open.png | edge cleaned by script | ground = bottom edge | no |
| `props/gate_closed.png` | 332x1385 | room gate, light on = locked, scale 0.31 | assets/props/common/gate.png | edge cleaned, stone made cooler by script | ground = bottom edge | no |
| `props/gate_open.png` | 333x1387 | room gate, light off = free, scale 0.31 | assets/props/common/gate_off.png | edge cleaned, stone made cooler by script | ground = bottom edge | no |

### Dishes

| File | Size | Use | Source | Made with | Ground line / pivot | Temporary |
|---|---|---|---|---|---|---|
| `dishes/roast_mushrooms.png` | 256x256 | roast mushrooms; readable at 48 px | new object; style reference assets/props/shop/cart.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script |  | **yes** |
| `dishes/spicy_stew.png` | 256x256 | spicy stew; readable at 48 px | new object; style reference assets/props/shop/cart.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script |  | **yes** |
| `dishes/honey_cake.png` | 256x256 | honey cake; readable at 48 px | new object; style reference assets/props/shop/cart.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script |  | **yes** |
| `dishes/berry_tart.png` | 256x256 | berry tart; readable at 48 px | new object; style reference assets/props/shop/cart.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script |  | **yes** |
| `dishes/herb_soup.png` | 256x256 | herb soup; readable at 48 px | new object; style reference assets/props/shop/cart.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script |  | **yes** |
| `dishes/hot_peppers.png` | 256x256 | hot peppers; readable at 48 px | new object; style reference assets/props/shop/cart.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script |  | **yes** |
| `dishes/cheese_bread.png` | 256x256 | cheese bread; readable at 48 px | new object; style reference assets/props/shop/cart.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script |  | **yes** |
| `dishes/blueberry_jelly.png` | 256x256 | blueberry jelly; readable at 48 px | new object; style reference assets/props/shop/cart.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script |  | **yes** |

### Map icons

| File | Size | Use | Source | Made with | Ground line / pivot | Temporary |
|---|---|---|---|---|---|---|
| `map_icons/fight.png` | 256x256 | fight room; readable at 48 px | art_source/weapons/silver_leaf_sword_front.png | badge drawn by script |  | no |
| `map_icons/treasure.png` | 256x256 | treasure room; readable at 48 px | props/chest_closed.png | badge drawn by script |  | no |
| `map_icons/campfire.png` | 256x256 | campfire room; readable at 48 px | flame of the third campfire frame | badge drawn by script |  | **yes** |
| `map_icons/elite.png` | 256x256 | elite room; readable at 48 px | monsters/treant/idle.png | badge drawn by script |  | no |
| `map_icons/boss.png` | 256x256 | boss room; readable at 48 px | assets/monsters/combat_test/mushroom/swell.png | badge drawn by script |  | no |

### Effects

| File | Size | Use | Source | Made with | Ground line / pivot | Temporary |
|---|---|---|---|---|---|---|
| `effects/whirlwind_0.png` | 479x595 | blue whirlwind (guard it), spin frame 0 | ver13/D/D4/254442c2-9cce-49b1-87c6-1e299f637cee.png as the starting picture | Qwen-Image-Edit 2511 in ComfyUI + cut by script | ground = bottom edge, foot at x = 227 | **yes** |
| `effects/whirlwind_1.png` | 479x595 | blue whirlwind (guard it), spin frame 1 | ver13/D/D4/254442c2-9cce-49b1-87c6-1e299f637cee.png as the starting picture | Qwen-Image-Edit 2511 in ComfyUI + cut by script | ground = bottom edge, foot at x = 227 | **yes** |
| `effects/whirlwind_2.png` | 479x595 | blue whirlwind (guard it), spin frame 2 | ver13/D/D4/254442c2-9cce-49b1-87c6-1e299f637cee.png as the starting picture | Qwen-Image-Edit 2511 in ComfyUI + cut by script | ground = bottom edge, foot at x = 227 | **yes** |
| `effects/spore_drop.png` | 96x160 | blue spore rain drop (guard it), about 46 px high | new object; style reference assets/props/common/mp_token.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script | hit point = bottom middle | **yes** |
| `effects/shield_sign.png` | 137x160 | blue shield sign over a monster: guard this attack | new object; style reference assets/props/common/mp_token.png | Qwen-Image-Edit 2511 in ComfyUI + cut by script | centre | **yes** |
| `effects/seed_shot.png` | 170x72 | seed shot, flies left, about 26 px high | ver13/C/C5/ver13_C5_2.png (spit cell) | Qwen-Image-Edit 2511 in ComfyUI + cut by script | centre of the seed at x = 50, y = 36 | **yes** |
| `effects/seed_impact_0.png` | 256x256 | seed impact, frame 0 | ver13/D/D3/ver13_D3_9.png | black turned into transparency by script | centre | no |
| `effects/seed_impact_1.png` | 256x256 | seed impact, frame 1 | ver13/D/D3/ver13_D3_9.png | black turned into transparency by script | centre | no |
| `effects/seed_impact_2.png` | 256x256 | seed impact, frame 2 | ver13/D/D3/ver13_D3_9.png | black turned into transparency by script | centre | no |
| `effects/seed_impact_3.png` | 256x256 | seed impact, frame 3 | ver13/D/D3/ver13_D3_9.png | black turned into transparency by script | centre | no |
| `effects/spore_burst_0.png` | 256x256 | blue spore drop lands, frame 0 | ver13/D/D3/ver13_D3_7.png | black turned into transparency, recoloured blue by script | centre | no |
| `effects/spore_burst_1.png` | 256x256 | blue spore drop lands, frame 1 | ver13/D/D3/ver13_D3_7.png | black turned into transparency, recoloured blue by script | centre | no |
| `effects/spore_burst_2.png` | 256x256 | blue spore drop lands, frame 2 | ver13/D/D3/ver13_D3_7.png | black turned into transparency, recoloured blue by script | centre | no |
| `effects/spore_burst_3.png` | 256x256 | blue spore drop lands, frame 3 | ver13/D/D3/ver13_D3_7.png | black turned into transparency, recoloured blue by script | centre | no |
| `effects/honey_puddle.png` | 480x114 | honey puddle the slime leaves | ver13/D/D2/ver13_D2_2.png | cut by script | draw its middle on the ground line | no |

### Mock-ups

| File | Size | Use | Source | Made with | Ground line / pivot | Temporary |
|---|---|---|---|---|---|---|
| `mockups/mock_fight_room.png` | 1280x720 | fight room, for looking only, not a game file | files above + assets/monsters/combat_test + .documents/sample_pictures/8_ver10_Lumi_Spine2.png | composed by script |  | mixed |
| `mockups/mock_campfire_room.png` | 1280x720 | campfire room, for looking only, not a game file | files above + assets/monsters/combat_test + .documents/sample_pictures/8_ver10_Lumi_Spine2.png | composed by script |  | mixed |
| `mockups/mock_boss_room.png` | 1280x720 | boss room, for looking only, not a game file | files above + assets/monsters/combat_test + .documents/sample_pictures/8_ver10_Lumi_Spine2.png | composed by script |  | mixed |
