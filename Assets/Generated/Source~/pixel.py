"""
Tiny pixel-art toolkit for placeholder art in the FarmPlease style.

A sprite is drawn as text: each letter is a colour ramp (see RAMPS), '.' is transparent.
Uppercase letters are shaded automatically with light from the top-left;
lowercase forces the ramp's shadow tone, '*' a white glint, digits pick a ramp tone directly
from the ramp of the nearest letter to the left (0 = shadow .. 3 = highlight).
Every shape gets a 1-pixel outline in the darker tone of its own ramp, like the game's icons.
"""
from PIL import Image

def hx(s):
    return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4)) + (255,)

# outline, shadow, base, light, highlight. Colours come from the game's own sprites (a DB32-like palette).
RAMPS = {
    'S': ['3f2832', '595652', '847e87', '9badb7', 'cbdbfc'],  # stone
    'M': ['222034', '4c5c68', '87a6b7', 'afbfd2', 'ffffff'],  # metal
    'W': ['3f2832', '663931', '8f563b', 'b86f50', 'd9a066'],  # wood / bark
    'T': ['3f2832', 'b28c5c', 'd9a066', 'e4a672', 'eec39a'],  # light wood, rings
    'H': ['743f39', 'b28c5c', 'e4a672', 'eec39a', 'fff7f0'],  # shell, paper-ish warm
    'G': ['1f2041', '327345', '4b692f', '6abe30', '99e550'],  # green
    'E': ['1f2041', '2a5a77', '37946e', '63c64d', '99e550'],  # teal green, glass
    'C': ['1f2041', '306082', '5fcde4', '2ce8f4', 'ffffff'],  # crystal cyan
    'B': ['1f2041', '2a5a77', '5775af', '789bc6', 'c2c3ec'],  # blue water
    'R': ['3f2832', '743f39', 'c8344f', 'e53b44', 'f28648'],  # red
    'O': ['3f2832', '743f39', 'd64a2a', 'fb922b', 'ffc23e'],  # orange
    'Y': ['3c3114', '776127', 'f0c53f', 'fcdf4e', 'fff7f0'],  # gold / yellow
    'Q': ['743f39', 'd99a35', 'ffe762', 'fff3a0', 'ffffff'],  # the game's smiling coin (UI/ProfileView/coin_5)
    'F': ['743f39', 'ed711e', 'ed711e', 'ed711e', 'ed711e'],  # ...and its face, one flat orange
    'P': ['45283c', '76428a', 'd77bba', 'e899cf', 'fff7f0'],  # pink petals
    'V': ['1f2041', '45283c', '76428a', '918fcc', 'c2c3ec'],  # violet
    'A': ['3f2832', '9fb3cc', 'e5e5e5', 'fff7f0', 'ffffff'],  # paper / white
    'K': ['080810', '121928', '1f2041', '485284', '6d88b4'],  # dark navy
    'N': ['3c3114', '5a6672', 'cbb19a', 'e4a672', 'fff7f0'],  # skin / sand
}
WHITE = hx('ffffff')


def parse(rows):
    w = max(len(r) for r in rows)
    return [r.ljust(w, '.') for r in rows]


def draw(rows, outline=True):
    rows = parse(rows)
    h, w = len(rows), len(rows[0])
    pad = 1 if outline else 0
    img = Image.new('RGBA', (w + pad * 2, h + pad * 2), (0, 0, 0, 0))
    px = img.load()

    def ramp_at(x, y):
        if 0 <= y < h and 0 <= x < w:
            c = rows[y][x]
            if c.isalpha():
                return c.upper()
            if c.isdigit() or c == '*':
                # inherit the ramp from the left/up neighbour letter
                for dx in range(1, w):
                    if x - dx >= 0 and rows[y][x - dx].isalpha():
                        return rows[y][x - dx].upper()
                for dy in range(1, h):
                    if y - dy >= 0 and rows[y - dy][x].isalpha():
                        return rows[y - dy][x].upper()
        return None

    def solid(x, y):
        return 0 <= y < h and 0 <= x < w and rows[y][x] != '.'

    for y in range(h):
        for x in range(w):
            c = rows[y][x]
            if c == '.':
                continue
            r = ramp_at(x, y)
            ramp = RAMPS.get(r, RAMPS['S'])
            if c == '*':
                col = WHITE
            elif c.isdigit():
                col = hx(ramp[1 + min(3, int(c))])
            elif c.islower():
                col = hx(ramp[1])
            else:
                same = lambda xx, yy: ramp_at(xx, yy) == r and rows[yy][xx].isupper()
                lit = not same(x - 1, y) or not same(x, y - 1)
                dark = not same(x + 1, y) or not same(x, y + 1)
                corner = not same(x - 1, y - 1)
                if lit and not dark:
                    col = hx(ramp[3])
                elif dark and not lit:
                    col = hx(ramp[1])
                elif lit and dark:
                    col = hx(ramp[2])
                else:
                    col = hx(ramp[3]) if corner else hx(ramp[2])
            px[x + pad, y + pad] = col

    if outline:
        for y in range(-1, h + 1):
            for x in range(-1, w + 1):
                if solid(x, y):
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    if solid(x + dx, y + dy):
                        r = ramp_at(x + dx, y + dy) or 'S'
                        px[x + pad, y + pad] = hx(RAMPS[r][0])
                        break
    return img


def scale(img, k):
    return img.resize((img.width * k, img.height * k), Image.NEAREST)
