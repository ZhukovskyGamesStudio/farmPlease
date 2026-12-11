"""Story portraits and base cards: small scenes at the size of their box, so nothing is shown scaled up.
The character stands at its own size on the night sand, like the game's own avatars in Graphics/Sprites/UI/Avatars.
Run after sprites.py and comfy.py build: python portraits.py [--preview out.png]"""
import os
import sys
from PIL import Image

HERE = os.path.dirname(__file__)
GEN = os.path.join(HERE, '..', 'Resources', 'GenSprites')
SIZE = 48

SKY = (31, 32, 65, 255)
STAR = (230, 232, 255, 255)
STAR_DIM = (120, 124, 170, 255)
SAND = (255, 237, 84, 255)
SAND_DARK = (222, 178, 64, 255)
SAND_LINE = (190, 140, 52, 255)

# Fixed star field, the same in every portrait
STARS = [(4, 5), (13, 2), (22, 8), (31, 3), (41, 6), (45, 15), (7, 15), (37, 12), (18, 14), (27, 18), (2, 24), (44, 25)]
DIM = [(9, 9), (26, 4), (35, 20), (16, 22), (40, 2), (5, 31)]

# speaker sprite -> (portrait name, how it sits: 'stand' on the sand or 'float' in the sky)
PORTRAITS = {
    'note': ('portrait_note', 'stand'),
    'ai_tomato': ('portrait_tomato', 'stand'),  # ai_*: made with the local model, see comfy.py
    'ai_commander': ('portrait_commander', 'stand'),
    'mat_artifact': ('portrait_union', 'float'),
}

# The base card on the trip screen: the base on its sand, 32x30
BASE_SIZE = (32, 30)
BASES = {'base_site': 'stand', 'base_workshop': 'stand', 'base_nursery': 'stand', 'base_desalinator': 'stand',
         'base_station': 'space'}  # the station is in orbit: no sand under it


def scene(width=SIZE, height=SIZE, sand=True):
    img = Image.new('RGBA', (width, height), SKY)
    ground = height - round(height * 0.23) if sand else height + 3
    for stars, colour in ((STARS, STAR), (DIM, STAR_DIM)):
        for x, y in stars:
            if x < width and y < ground - 3:
                img.putpixel((x, y), colour)
    if not sand:
        return img, ground - 2
    a, b = width // 4, width - 1 - width // 4  # a low dune: the horizon rises a little in the middle
    for x in range(width):
        top = ground - (1 if a <= x <= b else 0) - (1 if a + width // 8 <= x <= b - width // 8 else 0)
        for y in range(top, height):
            img.putpixel((x, y), SAND)
        img.putpixel((x, top), SAND_LINE if x % 7 == 0 else SAND_DARK)
    for x, y in ((6, 42), (15, 45), (29, 43), (38, 46), (43, 41), (4, 27), (20, 28)):
        if x < width and ground + 2 < y < height:
            img.putpixel((x, y), SAND_DARK)
    return img, ground - 2


def portrait(sprite, mode, width=SIZE, height=SIZE):
    img, feet = scene(width, height, mode != 'space')
    w, h = sprite.size
    x = (width - w) // 2
    if mode == 'stand':
        y = feet + 3 - h
        # A soft shadow under the feet
        for sx in range(x + 1, x + w - 1):
            img.putpixel((sx, feet + 3), SAND_LINE)
    elif mode == 'space':
        y = (height - h) // 2
    else:
        y = (feet - h) // 2 + 2
    img.alpha_composite(sprite, (x, y))
    return img


def main():
    out = []
    for source, (name, mode) in PORTRAITS.items():
        sprite = Image.open(os.path.join(GEN, source + '.png')).convert('RGBA')
        img = portrait(sprite, mode)
        img.save(os.path.join(GEN, name + '.png'))
        out.append(img)
    for source, mode in BASES.items():
        sprite = Image.open(os.path.join(GEN, source + '.png')).convert('RGBA')
        img = portrait(sprite, mode, *BASE_SIZE)
        img.save(os.path.join(GEN, source + '_scene.png'))
        framed = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 255))
        framed.alpha_composite(img, (0, 0))
        out.append(framed)
    if '--preview' in sys.argv:
        s = 5
        sheet = Image.new('RGBA', (len(out) * (SIZE * s + 10), SIZE * s), (0, 0, 0, 255))
        for i, img in enumerate(out):
            sheet.alpha_composite(img.resize((SIZE * s, SIZE * s), Image.NEAREST), (i * (SIZE * s + 10), 0))
        sheet.save(sys.argv[sys.argv.index('--preview') + 1])


if __name__ == '__main__':
    main()
