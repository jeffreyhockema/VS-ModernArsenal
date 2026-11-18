# Kill-confirm hitmarker: a full, thick X with a hollow centre, 64x64 white RGBA (tinted red in game).
# Usage: python tools/texgen/gen-killmarker.py   (needs Pillow)
from PIL import Image, ImageDraw
import os
S = 256
im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
c = S / 2
for w, col in ((30, (0, 0, 0, 140)), (18, (255, 255, 255, 255))):   # dark outline first, then white
    for sx, sy in ((-1, -1), (1, -1)):
        d.line([(c + sx * 100, c + sy * 100), (c + sx * 26, c + sy * 26)], fill=col, width=w)
        d.line([(c - sx * 100, c - sy * 100), (c - sx * 26, c - sy * 26)], fill=col, width=w)
im = im.resize((64, 64), Image.LANCZOS)
out = os.path.join(os.path.dirname(__file__), '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'textures', 'gui', 'killmarker.png')
im.save(out)
print('wrote', os.path.normpath(out))
