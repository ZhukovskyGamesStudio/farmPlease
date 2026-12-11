"""Selection rings for the planet map: a 1-pixel outline around each biome piece of the planet dialog art.
Run: python planet_rings.py   (reads Assets/Graphics/Sprites/PlanetDialog/new/Biom_*.png)"""
import os
from PIL import Image

PIECES = {'dunes': 1, 'swamps': 2, 'oceans': 3, 'rocks': 4}
RING = (255, 238, 140, 255)


def ring(src, only_water=False):
    """only_water: the oceans piece also holds the central sand; the ring goes around the water only."""
    w, h = src.size
    rgba = src.load()
    a = {}
    for y in range(h):
        for x in range(w):
            r, g, b, al = rgba[x, y]
            a[x, y] = al if al >= 128 and (not only_water or b > r + 30) else 0
    # Stray pixels and specks in the art would get rings of their own: keep only sizeable shapes
    seen = set()
    for start in list(a):
        if a[start] == 0 or start in seen:
            continue
        shape, stack = [], [start]
        seen.add(start)
        while stack:
            px_ = stack.pop()
            shape.append(px_)
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                n = (px_[0] + dx, px_[1] + dy)
                if n in a and a[n] > 0 and n not in seen:
                    seen.add(n)
                    stack.append(n)
        if len(shape) < 40:
            for p_ in shape:
                a[p_] = 0
    out = Image.new('RGBA', (w + 2, h + 2), (0, 0, 0, 0))
    px = out.load()
    solid = lambda x, y: 0 <= x < w and 0 <= y < h and a[x, y] > 0
    for y in range(-1, h + 1):
        for x in range(-1, w + 1):
            if not solid(x, y) and any(solid(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                px[x + 1, y + 1] = RING
    return out


if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    src_dir = os.path.join(here, '..', '..', 'Graphics', 'Sprites', 'PlanetDialog', 'new')
    out_dir = os.path.join(here, '..', 'Resources', 'GenSprites')
    for name, index in PIECES.items():
        for frame in (1, 2):
            src = Image.open(os.path.join(src_dir, f'Biom_{index}.{frame}.png')).convert('RGBA')
            ring(src, name == 'oceans').save(os.path.join(out_dir, f'planet_ring_{name}_{frame}.png'))
            print(name, frame, src.size)
    space = Image.open(os.path.join(out_dir, 'biome_space.png')).convert('RGBA')
    ring(space).save(os.path.join(out_dir, 'planet_ring_space.png'))
