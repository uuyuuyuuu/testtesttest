---
name: rw-sprite
description: Generate RimWorld sprites and icons (apparel, weapons, items, buildings, ability and gene icons) with Cloudflare Workers AI (FLUX.2 klein, free tier) using the rw_sprite.py script in this folder. Use whenever a mod needs new art or existing art redrawn, instead of drawing it by hand with Pillow or SVG.
---

# RimWorld sprite generation

Generate sprites with the `rw_sprite.py` script in this skill's folder (Cloudflare Workers AI, FLUX.2 klein, free tier). Do not hand-draw sprites with SVG or Pillow.

Command (run with the script's full path; Pillow must be installed: `pip install pillow`):

    python <this skill folder>/rw_sprite.py gen "<description>" --name <Def_Name> --out <Textures/...folder> --size <px> [--views south,north,east | single]

Other options: `--ref <south.png>` (use an existing south view), `--seed`, `--style` (override the style prompt), `--tol` (white-background removal tolerance, 0-80), `--keep-raw`.

## Token

The script needs CLOUDFLARE_API_TOKEN, from any one of:
1. a network secret for api.cloudflare.com in the Claude Code cloud environment (recommended: works in every session, and the token never appears in a file or the chat);
2. an environment variable;
3. a `.env` file next to the script or in the working folder.

If the script reports HTTP 401/403, the token is missing or wrong: tell the user, and don't try to work around it. Never ask for the token in chat.

Rules:
- Directional things (apparel, hair, bodies, pawns): generate south, north and east. Never make a west file; RimWorld mirrors east.
- Non-directional things (weapons, items, buildings, icons): use `--views single`.
- `--size` should match the vanilla texture for that kind of thing (check vanilla if unsure; apparel is usually 128).
- After generating, open every output image and check it against the style guide below. If it is off-style, has a messy cutout, or the views do not match each other, regenerate. At most 3 attempts per item, then keep the best one and tell me what is wrong with it.
- Process items in batches of at most 10, then stop and report. The free quota is about 170 images per day. If the script prints "HTTP 429", stop and tell me; do not retry.
- Never print the API token, commit it, or copy it into any other file. If a `.env` holds it, `.env` must be in `.gitignore`.
- To keep one design consistent across views, the script feeds the south image back as a reference for north and east. If I give you a hand-made south sprite, pass it with `--ref`.

Art style (edit this to match your mod; the same text is in the STYLE variable at the top of rw_sprite.py):
- Hand-painted 2D top-down look like vanilla RimWorld, thick dark outline, flat shading with soft two-tone highlights, muted earthy limited palette, no shadow, no text.
