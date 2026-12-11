"""The expedition backpack drawn at full size, in the 4-colour style of Graphics/Sprites/UI/Backpack/Icon_Backpack.png,
so the trip screens never show it scaled up. Run: python backpack.py [--preview]"""
import os
import sys
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), '..', 'Resources', 'GenSprites')
LINE = (63, 40, 50, 255)    # outline and seams
DARK = (116, 63, 57, 255)   # shade
BASE = (184, 111, 80, 255)  # leather
LIGHT = (228, 166, 114, 255)  # highlight

SIZES = {'backpack_big': (44, 60), 'backpack_mid': (30, 41)}


def backpack(w, h):
    img = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    px = img.load()
    k = w / 44  # proportions are tuned on the 44 px design
    r = lambda v: max(1, round(v * k))

    def put(x, y, c):
        if 0 <= x < w and 0 <= y < h:
            px[x, y] = c

    cx = (w - 1) / 2
    top = r(6)  # room for the carry handle

    def rounded(x, y, x0, y0, x1, y1, rt, rb):
        """Inside a rectangle with top corners of radius rt and bottom corners of radius rb."""
        if not (x0 <= x <= x1 and y0 <= y <= y1):
            return False
        for rad, ccx, ccy, on in ((rt, x0 + rt, y0 + rt, y < y0 + rt and x < x0 + rt),
                                  (rt, x1 - rt, y0 + rt, y < y0 + rt and x > x1 - rt),
                                  (rb, x0 + rb, y1 - rb, y > y1 - rb and x < x0 + rb),
                                  (rb, x1 - rb, y1 - rb, y > y1 - rb and x > x1 - rb)):
            if on and (x - ccx) ** 2 + (y - ccy) ** 2 > (rad + 0.4) ** 2:
                return False
        return True

    def shape(inside, fill, light=True, dark=True):
        """Fills a shape, outlines it, lights its top-left inner edge and shades its bottom-right one."""
        cells = {(x, y) for y in range(h) for x in range(w) if inside(x, y)}
        edge = {(x, y) for x, y in cells if any((x + dx, y + dy) not in cells for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))}
        for x, y in cells:
            put(x, y, LINE if (x, y) in edge else fill)
        for x, y in cells - edge:
            if light and ((x - 1, y) in edge or (x, y - 1) in edge) and x < cx + w * 0.3:
                put(x, y, LIGHT)
            if dark and ((x + 1, y) in edge or (x, y + 1) in edge):
                put(x, y, DARK)
        return cells

    # Carry handle: a strap loop above the body
    hw = r(7)
    shape(lambda x, y: abs(x - cx) <= hw and 0 <= y <= top + 1 and not (abs(x - cx) <= hw - r(3) and y >= r(3)),
          BASE, dark=False)

    # Body, rounded on top like a sack
    body = shape(lambda x, y: rounded(x, y, 0, top, w - 1, h - 1, r(13), r(5)), BASE)

    # Flap over the top, its edge curving down to the strap
    flap_y = top + round((h - top) * 0.36)
    depth = r(5)

    def flap_edge(x):
        f = (x - cx) / (w / 2)
        return flap_y + round(depth * (1 - f * f))

    for x in range(w):
        ys = [y for (bx, y) in body if bx == x]
        if not ys:
            continue
        e = flap_edge(x)
        if min(ys) < e < max(ys) - 1:
            # Step towards the neighbour's height so the curve has no gaps
            prev = flap_edge(x - 1 if x <= cx else x + 1)
            for y in range(min(e, prev + 1 if prev < e else e), e + 1):
                put(x, y, LINE)
            put(x, e + 1, DARK)  # its shadow on the bag
            if 2 <= x <= w - 3 and x % 2 == 0:
                put(x, e - r(2), DARK)  # stitching along the edge

    # Front pocket with its own flap and stitching
    p0, p1 = r(9), w - 1 - r(9)
    q0, q1 = top + round((h - top) * 0.62), h - 1 - r(5)
    shape(lambda x, y: rounded(x, y, p0, q0, p1, q1, r(3), r(3)), BASE)
    pf = q0 + r(4)
    for x in range(p0 + 1, p1):
        put(x, pf, LINE)
        put(x, pf + 1, DARK)
    for y in range(pf + r(3), q1 - 1, 2):
        put(p0 + r(2), y, DARK)
        put(p1 - r(2), y, DARK)

    # Strap from the flap down to a buckle on the pocket flap
    sw = r(3)
    s0 = flap_edge(int(cx)) - 1
    b = r(3)  # buckle half-size
    by = q0 + r(2)
    shape(lambda x, y: abs(x - cx) <= sw and s0 <= y <= by, BASE, dark=False)
    shape(lambda x, y: abs(x - cx) <= sw + 1 and abs(y - by) <= b, LIGHT, light=False)
    for y in range(by - b + 2, by + b - 1):
        put(round(cx), y, LINE)  # the prong
    return img


def main(preview):
    os.makedirs(OUT, exist_ok=True)
    tiles = []
    for name, (w, h) in SIZES.items():
        img = backpack(w, h)
        img.save(os.path.join(OUT, name + '.png'))
        tiles.append(img)
    if preview:
        orig = Image.open(os.path.join(os.path.dirname(__file__), '..', '..', 'Graphics', 'Sprites', 'UI', 'Backpack',
                                       'Icon_Backpack.png')).convert('RGBA')
        tiles.insert(0, orig)
        s = 6
        width = sum(t.size[0] * s + 20 for t in tiles)
        sheet = Image.new('RGBA', (width, 60 * s + 20), (40, 40, 60, 255))
        x = 10
        for t in tiles:
            sheet.alpha_composite(t.resize((t.size[0] * s, t.size[1] * s), Image.NEAREST), (x, 10))
            x += t.size[0] * s + 20
        sheet.save(sys.argv[2] if len(sys.argv) > 2 else 'backpack_preview.png')


if __name__ == '__main__':
    main('--preview' in sys.argv)
