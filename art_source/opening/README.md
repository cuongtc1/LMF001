# Pictures for the six-minute opening

Prototype pictures. **Temporary = yes**: a local model made or changed the picture; redo it before release.
Model: Qwen-Image-Edit 2511 (Lightning, 4 steps) in local ComfyUI, then cut out by script. "z-image" = Z-Image Turbo, also local.

- Bottom edge = ground line, unless the table says otherwise. All characters look left.
- **Raccoon scale**: the standing raccoon (`idle.png`) is 544 px high. Use one scale factor for the whole folder.
- `run_0` and `run_1` share one canvas, so swap them without moving anything. `run_0` is in the air: its feet are 18 px above the bottom edge on purpose.
- `sit` and `happy` share one canvas; only the face differs.
- `thorn_wall` and `thorn_bloom` have the same size and nearly the same vines: cross-fade them.

| File | Size | Made from | Made with | Temporary | Weak spots |
|---|---|---|---|---|---|
| `assets/npcs/orin/sit.png` | 590x700 | sample_pictures/ver12/F/take2/ver12_F_t2_12.png (side + front view) | Qwen + cut | yes | tail tip is the lowest point, the front paws end about 20 px higher; no turquoise tail tip |
| `assets/npcs/orin/happy.png` | 590x700 | sit picture | Qwen + cut | yes | smile a little wide; white patch around the eye is bigger than in `sit` |
| `assets/props/opening/lunchbox.png` | 303x300 | new object | Qwen + cut | yes | looks like a round box; outline thicker than the characters |
| `assets/props/opening/lunchbox_empty.png` | 452x418 | lunchbox picture | Qwen + cut, rice grain enlarged by script | yes | same scale as `lunchbox.png`; oval box with a lid, the box in `sorry.png` is square and has no lid |
| `assets/props/opening/rice_ball.png` | 217x200 | new object | Qwen + cut | yes | simple shading |
| `assets/props/opening/thorn_wall.png` | 296x700 | new object, style of door_thorn.png, colours of the raccoon | Qwen + cut, made 18 % narrower by script | yes | colours stronger than the painted backgrounds; most of its height is about 220 px wide, only the foot is 296 |
| `assets/props/opening/thorn_bloom.png` | 296x700 | thorn_wall picture | Qwen + cut | yes | flowers are small |
| `assets/props/opening/thorn_patch.png` | 420x121 | new object | Qwen + cut, recoloured to the wall by script | yes | soft magenta glow is part of the picture |
| `assets/props/opening/thorn_piece_0..2.png` | about 120 | thorn_wall picture | Qwen + cut, turned by script | yes | three similar bent stubs |
| `assets/monsters/opening/raccoon/idle.png` | 470x544 | raccoon_mask/idle.png | cleaned by script only | no | |
| `assets/monsters/opening/raccoon/windup.png` | 508x449 | raccoon_mask/windup.png | cleaned by script only | no | thin gold line round one paw is in the original |
| `assets/monsters/opening/raccoon/run_0.png`, `run_1.png` | 577x506 | idle.png | Qwen + cut | yes | longer nose than `idle`; the lunch box looks like a small sack; pointed tail |
| `assets/monsters/opening/raccoon/laugh.png` | 539x550 | idle.png + lunchbox picture | Qwen + cut | yes | outline thicker than `idle` |
| `assets/monsters/opening/raccoon/throw.png` | 623x560 | idle.png | Qwen + cut | yes | the moment after the throw, hand empty; outline thicker than `idle` |
| `assets/monsters/opening/raccoon/broken.png` | 583x641 | idle.png | Qwen + cut | yes | height includes the stars; tail tip is the lowest point |
| `assets/monsters/opening/raccoon/sorry.png` | 477x507 | wave picture | Qwen + cut | yes | big hanging ears, a little like a dog; no honey pot |
| `assets/monsters/opening/raccoon/wave.png` | 505x543 | idle.png + raccoon_mask/healed.png (colours) | Qwen + cut | yes | outline thicker than `idle`; no honey pot |
| `assets/monsters/opening/raccoon/rock.png` | 137x160 | honey pot of idle.png | Qwen + cut | yes | turn it round its centre |
| `assets/backgrounds/chapter_01/opening/valley.jpg` | 1920x1080 | new picture | z-image, repainted with Qwen, small cross on the tower removed by script | yes | flowers and big leaves at the lower edge; flatter style than the game backgrounds |
