#!/usr/bin/env python3
"""
RimWorld sprite generator for Claude Code, using Cloudflare Workers AI (free tier).

Model: FLUX.2 [klein] 4B  (@cf/black-forest-labs/flux-2-klein-4b)
  - accepts reference images, so the north/east views are generated FROM the
    south view, which keeps the design consistent between angles.

Setup (one time):
  1. pip install pillow
  2. Give it your token, ONE of these ways:
       a. Claude Code cloud: save it as a network secret for api.cloudflare.com in the
          environment's settings (nothing to put in a file; works in every session).
       b. An environment variable CLOUDFLARE_API_TOKEN.
       c. A file named .env next to this script (or in the folder you run it from) containing
              CLOUDFLARE_API_TOKEN=your_token_here
          Never commit .env. Add it to .gitignore.
     The account ID is already set below; override with CLOUDFLARE_ACCOUNT_ID if needed.

Usage:
  python rw_sprite.py gen "plain brown hooded cloak" --name Apparel_Cloak --out Textures/Apparel --size 128
  python rw_sprite.py gen "iron mace" --name Weapon_Mace --out Textures/Things --views single
  python rw_sprite.py gen "same cloak" --name Apparel_Cloak --ref my_south.png --views north,east

Output: <out>/<name>_south.png, _north.png, _east.png  (RimWorld mirrors east for west).
        With --views single: <out>/<name>.png
"""
import argparse
import base64
import io
import json
import os
import random
import sys
import time
import urllib.error
import urllib.request
import uuid
from pathlib import Path

try:
    from PIL import Image
except ImportError:
    sys.exit("Pillow is required. Run: pip install pillow")

ACCOUNT_ID_DEFAULT = "3af9ed1061268246a10798eb600fa3c7"  # not a secret
MODEL = "@cf/black-forest-labs/flux-2-klein-4b"
GEN_SIZE = 512          # generation resolution (cheap on the free tier)
REF_SIZE = 448          # reference images must be smaller than 512x512

# Edit this to match your mod's art direction. Claude Code reads it too.
STYLE = (
    "2D top-down game sprite in the style of RimWorld, hand-painted, "
    "thick dark outline, flat cel shading with soft two-tone highlights, "
    "muted earthy limited color palette, single object centered, "
    "plain pure white background, no shadow, no text, no border"
)

VIEW_PROMPTS = {
    "north": "Same exact object as image 0, shown from directly behind (back view). "
             "Keep identical design, colors, proportions, outline thickness and art style.",
    "east": "Same exact object as image 0, shown from the right side (side profile facing right). "
            "Keep identical design, colors, proportions, outline thickness and art style.",
    "west": "Same exact object as image 0, shown from the left side (side profile facing left). "
            "Keep identical design, colors, proportions, outline thickness and art style.",
}


def load_env():
    for d in (Path(__file__).resolve().parent, Path.cwd()):
        f = d / ".env"
        if f.is_file():
            for line in f.read_text(encoding="utf-8").splitlines():
                line = line.strip()
                if not line or line.startswith("#") or "=" not in line:
                    continue
                k, v = line.split("=", 1)
                os.environ.setdefault(k.strip(), v.strip().strip('"').strip("'"))


def build_multipart(fields, files):
    boundary = "----rwsprite" + uuid.uuid4().hex
    parts = []
    for k, v in fields.items():
        parts.append(
            f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n'.encode()
        )
    for k, (fname, data, ctype) in files.items():
        parts.append(
            (f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"; '
             f'filename="{fname}"\r\nContent-Type: {ctype}\r\n\r\n').encode()
            + data + b"\r\n"
        )
    parts.append(f"--{boundary}--\r\n".encode())
    return b"".join(parts), f"multipart/form-data; boundary={boundary}"


def png_bytes(img):
    buf = io.BytesIO()
    img.convert("RGB").save(buf, "PNG")
    return buf.getvalue()


def generate(prompt, refs=(), seed=None, retries=3):
    token = os.environ.get("CLOUDFLARE_API_TOKEN")
    if not token:
        # In a Claude Code cloud environment the token can be saved as a network secret for
        # api.cloudflare.com: the proxy then adds it to every request, and the script never sees it.
        # Send a placeholder; if nothing replaces it, Cloudflare answers 401/403 and we say how to fix it.
        token = "injected-by-proxy"
        print("No CLOUDFLARE_API_TOKEN set; relying on a network secret for api.cloudflare.com.")
    account = os.environ.get("CLOUDFLARE_ACCOUNT_ID", ACCOUNT_ID_DEFAULT)
    url = f"https://api.cloudflare.com/client/v4/accounts/{account}/ai/run/{MODEL}"

    fields = {"prompt": prompt, "width": str(GEN_SIZE), "height": str(GEN_SIZE)}
    if seed is not None:
        fields["seed"] = str(seed)
    files = {
        f"input_image_{i}": (f"ref{i}.png", png_bytes(r.resize((REF_SIZE, REF_SIZE), Image.LANCZOS)), "image/png")
        for i, r in enumerate(refs)
    }
    body, ctype = build_multipart(fields, files)

    for attempt in range(1, retries + 1):
        req = urllib.request.Request(
            url, data=body, method="POST",
            headers={"Authorization": f"Bearer {token}", "Content-Type": ctype},
        )
        try:
            with urllib.request.urlopen(req, timeout=120) as resp:
                payload = json.loads(resp.read().decode("utf-8"))
            result = payload.get("result", payload)
            b64 = result.get("image") if isinstance(result, dict) else None
            if not b64:
                sys.exit(f"No image in response: {str(payload)[:300]}")
            return Image.open(io.BytesIO(base64.b64decode(b64))).convert("RGB")
        except urllib.error.HTTPError as e:
            detail = e.read().decode("utf-8", "replace")[:400]
            if e.code == 429:
                sys.exit("HTTP 429: the free daily limit is used up (resets 00:00 UTC). Stop and report this.")
            if e.code in (401, 403):
                sys.exit(f"HTTP {e.code}: token missing, rejected, or without Workers AI permission. "
                         "Set CLOUDFLARE_API_TOKEN (environment variable or .env), or save it as a network "
                         f"secret for api.cloudflare.com. {detail}")
            if e.code >= 500 and attempt < retries:
                time.sleep(2 * attempt)
                continue
            sys.exit(f"HTTP {e.code}: {detail}")
        except urllib.error.URLError as e:
            if attempt < retries:
                time.sleep(2 * attempt)
                continue
            sys.exit(f"Network error: {e}")


def remove_white_bg(img, tol=40):
    """Make the plain white background transparent (flood fill from the edges)."""
    img = img.convert("RGBA")
    w, h = img.size
    px = img.load()
    lim = 255 - tol

    def is_bg(p):
        return p[0] >= lim and p[1] >= lim and p[2] >= lim

    seen = bytearray(w * h)
    stack = []
    for x in range(w):
        stack += [(x, 0), (x, h - 1)]
    for y in range(h):
        stack += [(0, y), (w - 1, y)]
    while stack:
        x, y = stack.pop()
        i = y * w + x
        if seen[i]:
            continue
        seen[i] = 1
        p = px[x, y]
        if not is_bg(p):
            continue
        px[x, y] = (p[0], p[1], p[2], 0)
        if x > 0:
            stack.append((x - 1, y))
        if x < w - 1:
            stack.append((x + 1, y))
        if y > 0:
            stack.append((x, y - 1))
        if y < h - 1:
            stack.append((x, y + 1))
    return img


def finish(raw, size, tol):
    img = remove_white_bg(raw, tol)
    return img.resize((size, size), Image.LANCZOS)


def cmd_gen(a):
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    seed = a.seed if a.seed is not None else random.randint(1, 2**31 - 1)
    single = a.views.strip().lower() == "single"
    views = [] if single else [v.strip() for v in a.views.split(",") if v.strip()]

    style = a.style or STYLE
    if a.ref:
        base_raw = Image.open(a.ref).convert("RGB")
        print(f"Using reference image {a.ref} as the south view")
    else:
        facing = "" if single else " Viewed from the front (south-facing)."
        prompt = f"{style}. Subject: {a.description}.{facing}"
        print(f"Generating base image (seed {seed})...")
        base_raw = generate(prompt, seed=seed)

    raw_dir = out / "_raw"
    if a.keep_raw:
        raw_dir.mkdir(exist_ok=True)

    def save(raw, suffix):
        name = f"{a.name}{suffix}.png"
        finish(raw, a.size, a.tol).save(out / name)
        if a.keep_raw:
            raw.save(raw_dir / name)
        print("saved", out / name)

    if single:
        save(base_raw, "")
        print(f"done. seed={seed}")
        return

    if "south" in views or not views or a.ref is None:
        save(base_raw, "_south")
    for v in views:
        if v == "south":
            continue
        if v not in VIEW_PROMPTS:
            sys.exit(f"Unknown view '{v}'. Use south, north, east, west or single.")
        prompt = f"{VIEW_PROMPTS[v]} {style}. Subject: {a.description}."
        print(f"Generating {v} view...")
        save(generate(prompt, refs=[base_raw], seed=seed), f"_{v}")
    print(f"done. seed={seed}")


def main():
    load_env()
    p = argparse.ArgumentParser(description="RimWorld sprite generator (Cloudflare Workers AI)")
    sub = p.add_subparsers(dest="cmd", required=True)
    g = sub.add_parser("gen", help="generate a sprite set")
    g.add_argument("description", help="what the object is, e.g. 'brown hooded cloak'")
    g.add_argument("--name", required=True, help="file base name, e.g. Apparel_Cloak")
    g.add_argument("--out", default=".", help="output folder, e.g. Textures/Apparel")
    g.add_argument("--size", type=int, default=128, help="final square size in px (match the vanilla texture)")
    g.add_argument("--views", default="south,north,east",
                   help="comma list of south,north,east,west or 'single' for one non-directional image")
    g.add_argument("--ref", help="existing image to use as the south view instead of generating one")
    g.add_argument("--seed", type=int)
    g.add_argument("--style", help="override the default style prompt")
    g.add_argument("--tol", type=int, default=40, help="white-background removal tolerance (0-80)")
    g.add_argument("--keep-raw", action="store_true", help="also save the 512px un-keyed originals in _raw/")
    g.set_defaults(func=cmd_gen)
    a = p.parse_args()
    a.func(a)


if __name__ == "__main__":
    main()
