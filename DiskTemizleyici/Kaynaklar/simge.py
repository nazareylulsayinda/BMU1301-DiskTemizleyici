# Kullanım: python simge.py uygulama.ico onizleme.png
# Disk Temizleyici simgesi: camgöbeği degrade karo + beyaz disk çizgisi (Logo.Ciz ile aynı)
import sys
from PIL import Image, ImageDraw
def ciz(n):
    S = n * 4
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    # degrade (sol üst açık → sağ alt koyu)
    g = Image.new("RGBA", (S, S))
    a, b = (45, 212, 191), (14, 124, 134)
    px = g.load()
    for y in range(S):
        for x in range(S):
            t = (x * 0.5 + y * 0.866) / (S * 1.366)
            px[x, y] = tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3)) + (255,)
    maske = Image.new("L", (S, S), 0)
    ImageDraw.Draw(maske).rounded_rectangle([0, 0, S - 1, S - 1], radius=int(S * 0.27), fill=255)
    im.paste(g, (0, 0), maske)
    d = ImageDraw.Draw(im)
    w, h = S * 0.56, S * 0.24
    x0, y0 = (S - w) / 2, (S - h) / 2
    kal = max(4, int(S / 16))
    d.rounded_rectangle([x0, y0, x0 + w, y0 + h], radius=int(h * 0.35), outline=(255, 255, 255, 255), width=kal)
    r = h * 0.17
    cx, cy = x0 + w - h * 0.55, y0 + h / 2
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(255, 255, 255, 255))
    return im.resize((n, n), Image.LANCZOS)
boyutlar = [16, 20, 24, 32, 40, 48, 64, 256]
resimler = [ciz(n) for n in boyutlar]
resimler[-1].save(sys.argv[1], format="ICO", sizes=[(n, n) for n in boyutlar], append_images=resimler[:-1])
ciz(256).save(sys.argv[2])
