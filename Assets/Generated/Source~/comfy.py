"""
Generate pixel-art candidates with the local ComfyUI (http://127.0.0.1:8188) and turn them into real sprites.

A diffusion model only paints something that *looks* like pixel art at 1024 px: blurry blocks, hundreds of
colours, an uneven grid. pixelize() makes a real sprite out of it:
  1. remove the flat background (flood fill from the borders),
  2. downscale to the target size taking the most common colour of each block (no blending),
  3. snap every pixel to the game's palette (pixel.RAMPS) and drop stray single pixels.

  python comfy.py gen  --model sdxl|zimage --prompt "..." --out DIR [--seeds 1-8]   -> raw 1024 images
  python comfy.py pix  RAW.png --size 44x60 --out sprite.png [--keep-palette]       -> clean sprite
  python comfy.py sheet DIR out.png                                                  -> contact sheet, 4x
  python comfy.py build                                                              -> RECIPES into GenSprites

Picked raw images are kept in ai/ next to this script, so the sprites can be rebuilt without the model.
"""
import argparse
import json
import os
import sys
import time
import urllib.request
from collections import Counter

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pixel import RAMPS, hx  # noqa: E402

URL = 'http://127.0.0.1:8188'

STYLE = {
    'sdxl': 'pixel art, game sprite, 16-bit, clean dark outline, flat shading, limited palette, '
            'single object centered, plain flat white background, no text',
    'zimage': 'pixel art sprite for a cozy 16-bit farming game, crisp large square pixels, thick dark outline, '
              'flat cel shading with 3 tones per colour, flat solid colours without texture or noise, limited palette, single object centered, whole object in frame, '
              'plain flat pure white background, no shadow, no ground, no text',
}
NEGATIVE = 'blurry, smooth gradient, photo, 3d render, text, watermark, border, frame, multiple objects, noise, dithering'


def graph(model, prompt, seed, width=1024, height=1024):
    if model == 'sdxl':
        return {
            '1': {'class_type': 'CheckpointLoaderSimple', 'inputs': {'ckpt_name': 'sd_xl_base_1.0.safetensors'}},
            '2': {'class_type': 'LoraLoader', 'inputs': {'model': ['1', 0], 'clip': ['1', 1],
                                                         'lora_name': 'pixel-art-xl.safetensors',
                                                         'strength_model': 1.2, 'strength_clip': 1.0}},
            '3': {'class_type': 'CLIPTextEncode', 'inputs': {'clip': ['2', 1], 'text': prompt}},
            '4': {'class_type': 'CLIPTextEncode', 'inputs': {'clip': ['2', 1], 'text': NEGATIVE}},
            '5': {'class_type': 'EmptyLatentImage', 'inputs': {'width': width, 'height': height, 'batch_size': 1}},
            '6': {'class_type': 'KSampler', 'inputs': {'model': ['2', 0], 'positive': ['3', 0], 'negative': ['4', 0],
                                                       'latent_image': ['5', 0], 'seed': seed, 'steps': 30, 'cfg': 6.0,
                                                       'sampler_name': 'dpmpp_2m', 'scheduler': 'karras', 'denoise': 1.0}},
            '7': {'class_type': 'VAEDecode', 'inputs': {'samples': ['6', 0], 'vae': ['1', 2]}},
            '8': {'class_type': 'SaveImage', 'inputs': {'images': ['7', 0], 'filename_prefix': 'farm_sdxl'}},
        }
    return {  # Z-Image Turbo, the setup already used on this machine
        '1': {'class_type': 'UNETLoader', 'inputs': {'unet_name': 'z_image_turbo_int8_convrot.safetensors', 'weight_dtype': 'default'}},
        '2': {'class_type': 'CLIPLoader', 'inputs': {'clip_name': 'qwen_3_4b_fp8_mixed.safetensors', 'type': 'lumina2', 'device': 'default'}},
        '3': {'class_type': 'VAELoader', 'inputs': {'vae_name': 'ae.safetensors'}},
        '4': {'class_type': 'ModelSamplingAuraFlow', 'inputs': {'model': ['1', 0], 'shift': 3.0}},
        '5': {'class_type': 'CLIPTextEncode', 'inputs': {'clip': ['2', 0], 'text': prompt}},
        '6': {'class_type': 'ConditioningZeroOut', 'inputs': {'conditioning': ['5', 0]}},
        '7': {'class_type': 'EmptySD3LatentImage', 'inputs': {'width': width, 'height': height, 'batch_size': 1}},
        '8': {'class_type': 'KSampler', 'inputs': {'model': ['4', 0], 'positive': ['5', 0], 'negative': ['6', 0],
                                                   'latent_image': ['7', 0], 'seed': seed, 'steps': 8, 'cfg': 1.0,
                                                   'sampler_name': 'res_multistep', 'scheduler': 'simple', 'denoise': 1.0}},
        '9': {'class_type': 'VAEDecode', 'inputs': {'samples': ['8', 0], 'vae': ['3', 0]}},
        '10': {'class_type': 'SaveImage', 'inputs': {'images': ['9', 0], 'filename_prefix': 'farm_zimage'}},
    }


def call(path, data=None):
    req = urllib.request.Request(URL + path, data=json.dumps(data).encode() if data is not None else None,
                                 headers={'Content-Type': 'application/json'})
    with urllib.request.urlopen(req) as r:
        return r.read()


def generate(model, prompt, seed, out_path, width=1024, height=1024):
    full = prompt + ', ' + STYLE[model]
    pid = json.loads(call('/prompt', {'prompt': graph(model, full, seed, width, height)}))['prompt_id']
    while True:
        hist = json.loads(call('/history/' + pid))
        if pid in hist:
            entry = hist[pid]
            if entry.get('status', {}).get('status_str') == 'error':
                raise RuntimeError(json.dumps(entry['status'])[:2000])
            for node in entry['outputs'].values():
                for img in node.get('images', []):
                    q = 'filename=%s&subfolder=%s&type=%s' % (img['filename'], img['subfolder'], img['type'])
                    with urllib.request.urlopen(URL + '/view?' + q) as r, open(out_path, 'wb') as f:
                        f.write(r.read())
                    return out_path
        time.sleep(0.5)


# --- pixelize -------------------------------------------------------------------------------------

PALETTE = sorted({hx(c)[:3] for ramp in RAMPS.values() for c in ramp})


def nearest(c, palette):
    return min(palette, key=lambda p: (p[0] - c[0]) ** 2 * 0.3 + (p[1] - c[1]) ** 2 * 0.59 + (p[2] - c[2]) ** 2 * 0.11)


def remove_background(img, tol=40, holes=False, min_hole=600):
    """Flood fill from every border pixel through colours close to the corner colour."""
    img = img.convert('RGBA')
    w, h = img.size
    px = img.load()
    bg = Counter(px[x, y][:3] for x, y in [(0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)]).most_common(1)[0][0]
    close = lambda c: sum(abs(c[i] - bg[i]) for i in range(3)) <= tol
    stack = [(x, 0) for x in range(w)] + [(x, h - 1) for x in range(w)] + [(0, y) for y in range(h)] + [(w - 1, y) for y in range(h)]
    seen = set()
    while stack:
        x, y = stack.pop()
        if (x, y) in seen or not (0 <= x < w and 0 <= y < h):
            continue
        seen.add((x, y))
        if px[x, y][3] and close(px[x, y]):
            px[x, y] = (0, 0, 0, 0)
            stack += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    # enclosed pieces of background (inside a handle loop): any big blob of the background colour.
    # Off by default: it would also eat the whites of eyes.
    rest = {(x, y) for y in range(h) for x in range(w) if px[x, y][3] and close(px[x, y])} if holes else set()
    while rest:
        start = rest.pop()
        blob, stack = [start], [start]
        while stack:
            x, y = stack.pop()
            for n in [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]:
                if n in rest:
                    rest.discard(n)
                    blob.append(n)
                    stack.append(n)
        if len(blob) >= min_hole:
            for x, y in blob:
                px[x, y] = (0, 0, 0, 0)
    return img


def pixelize(src, size, keep_palette=False, colours=16, holes=False):
    img = remove_background(Image.open(src), holes=holes)
    img = img.crop(img.getbbox())
    tw, th = size
    # keep the aspect: fit inside the target box (the result is cropped to what is drawn)
    k = min(tw / img.width, th / img.height)
    w, h = max(1, round(img.width * k)), max(1, round(img.height * k))
    px = img.load()
    out = Image.new('RGBA', (tw, th), (0, 0, 0, 0))
    ox, oy = (tw - w) // 2, th - h  # stand on the bottom edge
    for y in range(h):
        for x in range(w):
            x0, x1 = int(x * img.width / w), max(int(x * img.width / w) + 1, int((x + 1) * img.width / w))
            y0, y1 = int(y * img.height / h), max(int(y * img.height / h) + 1, int((y + 1) * img.height / h))
            # sample the inner part of the block: edges of a block are where the model blurs
            mx, my = (x1 - x0) // 4, (y1 - y0) // 4
            block = [px[i, j] for i in range(x0 + mx, x1 - mx) for j in range(y0 + my, y1 - my)] or [px[x0, y0]]
            solid = [c for c in block if c[3] > 128]
            if len(solid) * 2 < len(block):
                continue
            q = Counter((c[0] // 8 * 8, c[1] // 8 * 8, c[2] // 8 * 8) for c in solid).most_common(1)[0][0]
            out.putpixel((ox + x, oy + y), q + (255,))
    alpha = out.getchannel('A')
    if keep_palette:
        # the image's own colours, cut down to a few
        out = out.convert('RGB').quantize(colors=colours, method=Image.Quantize.MEDIANCUT).convert('RGBA')
    else:
        o = out.load()
        for y in range(th):
            for x in range(tw):
                if alpha.getpixel((x, y)):
                    o[x, y] = nearest(o[x, y], PALETTE) + (255,)
    out.putalpha(alpha)
    out = despeckle(fringe(out))
    return out.crop(out.getbbox())  # the native size is the drawn size


def fringe(img, light=215):
    """Peel off near-white pixels touching the outside: leftovers of the white background and soft shadows."""
    o = img.load()
    w, h = img.size
    changed = True
    while changed:
        changed = False
        for y in range(h):
            for x in range(w):
                c = o[x, y]
                if c[3] and min(c[:3]) >= light and max(c[:3]) - min(c[:3]) < 40:
                    n = [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
                    if any(not (0 <= i < w and 0 <= j < h) or o[i, j][3] == 0 for i, j in n):
                        o[x, y] = (0, 0, 0, 0)
                        changed = True
    return img


def despeckle(img):
    """A lone pixel whose 4 neighbours all share one other colour takes that colour."""
    o = img.load()
    w, h = img.size
    src = img.copy().load()
    for y in range(h):
        for x in range(w):
            n = [src[i, j] for i, j in [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)] if 0 <= i < w and 0 <= j < h]
            if len(n) == 4 and all(c == n[0] for c in n) and n[0] != src[x, y]:
                o[x, y] = n[0]
    return img


def sheet(folder, out, k=4):
    files = sorted(f for f in os.listdir(folder) if f.endswith('.png'))
    imgs = [Image.open(os.path.join(folder, f)).convert('RGBA') for f in files]
    if not imgs:
        return
    cell = max(max(i.width, i.height) for i in imgs)
    small = cell <= 128
    k = k if small else 1
    tile = cell * k + 8
    cols = min(4, len(imgs))
    rows = (len(imgs) + cols - 1) // cols
    canvas = Image.new('RGBA', (cols * tile, rows * tile), (226, 196, 140, 255))
    for n, i in enumerate(imgs):
        i = i.resize((i.width * k, i.height * k), Image.NEAREST)
        canvas.paste(i, ((n % cols) * tile + 4, (n // cols) * tile + 4), i)
    canvas.save(out)


HERE = os.path.dirname(os.path.abspath(__file__))
GEN = os.path.join(HERE, '..', 'Resources', 'GenSprites')

# sprite name -> raw image in ai/, the box it must fit, extra pixelize options. Prompts are in the comments.
RECIPES = {
    # zimage seed 6: "a brown leather adventurer backpack with a rounded top, a carry handle loop, a front flap
    # with a strap and a brass buckle, a front pocket, front view"
    'backpack_big': ('backpack.png', (54, 60), {'holes': True}),
    'backpack_mid': ('backpack.png', (36, 40), {'holes': True}),
    # zimage seed 3: "Commander Eggplant the Third: a stern little purple eggplant alien general with big round
    # eyes, a tiny green military cap with a gold star, a gold medal on his chest, bust portrait facing the viewer"
    'ai_commander': ('commander.png', (36, 36), {}),
    # zimage seed 1: "Tomatovich: a cheerful round red tomato alien with a small green leaf crown on top, big round
    # eyes, rosy cheeks and a small open smile, bust portrait facing the viewer"
    'ai_tomato': ('tomato.png', (36, 36), {}),
    # zimage seed 3: "a tiny cute walking robot shaped like a pale grey-blue metal watering can, a round handle loop
    # on top, a spout on the left, its whole front is a dark navy screen showing a simple bright green smiling face,
    # two short stubby legs, side-front view, very simple chunky shape, icon" -- the farm bot, walking on the map
    'map_bot': ('bot.png', (24, 22), {'holes': True, 'colours': 12}),
}


def build():
    for name, (raw, size, opts) in RECIPES.items():
        img = pixelize(os.path.join(HERE, 'ai', raw), size, keep_palette=True, **opts)
        img.save(os.path.join(GEN, name + '.png'))
        print(name, img.size)


def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest='cmd', required=True)
    g = sub.add_parser('gen')
    g.add_argument('--model', default='sdxl', choices=['sdxl', 'zimage'])
    g.add_argument('--prompt', required=True)
    g.add_argument('--out', required=True)
    g.add_argument('--seeds', default='1-4')
    g.add_argument('--name', default='img')
    p = sub.add_parser('pix')
    p.add_argument('src')
    p.add_argument('--size', required=True)
    p.add_argument('--out', required=True)
    p.add_argument('--keep-palette', action='store_true')
    p.add_argument('--colours', type=int, default=16)
    p.add_argument('--holes', action='store_true', help='also clear enclosed background, e.g. inside a handle')
    s = sub.add_parser('sheet')
    s.add_argument('folder')
    s.add_argument('out')
    sub.add_parser('build')
    a = ap.parse_args()
    if a.cmd == 'build':
        build()
        return
    if a.cmd == 'gen':
        os.makedirs(a.out, exist_ok=True)
        lo, _, hi = a.seeds.partition('-')
        for seed in range(int(lo), int(hi or lo) + 1):
            path = os.path.join(a.out, '%s_%s_%d.png' % (a.name, a.model, seed))
            t = time.time()
            generate(a.model, a.prompt, seed, path)
            print(path, '%.1fs' % (time.time() - t))
    elif a.cmd == 'pix':
        w, h = (int(v) for v in a.size.split('x'))
        pixelize(a.src, (w, h), a.keep_palette, a.colours, a.holes).save(a.out)
    else:
        sheet(a.folder, a.out)


if __name__ == '__main__':
    main()
