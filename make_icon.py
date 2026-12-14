"""Membuat icon.ico LayarKiri: kotak membulat gradasi ungu-oranye, layar putih dengan strip hitam bergaris di kiri."""
from PIL import Image, ImageDraw

S = 1024
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
grad = Image.new("RGBA", (S, S))
gd = ImageDraw.Draw(grad)
for y in range(S):
    for x in range(0, S, 8):
        t = (x + y) / (2 * S)
        c = (int(124 + (245 - 124) * t), int(58 + (130 - 58) * t), int(237 + (40 - 237) * t), 255)
        gd.line([(x, y), (x + 8, y)], fill=c)
mask = Image.new("L", (S, S), 0)
ImageDraw.Draw(mask).rounded_rectangle([0, 0, S - 1, S - 1], radius=int(S * 0.22), fill=255)
img.paste(grad, (0, 0), mask)
d = ImageDraw.Draw(img)
# layar
x0, y0, x1, y1 = 170, 250, 854, 690
d.rounded_rectangle([x0 - 28, y0 - 28, x1 + 28, y1 + 28], radius=50, fill=(30, 32, 36, 255))
d.rectangle([x0, y0, x1, y1], fill=(255, 255, 255, 255))
# strip hitam yang menutup garis rusak
d.rectangle([x0, y0, x0 + 200, y1], fill=(20, 20, 22, 255))
for i, col in enumerate([(255, 80, 80, 255), (80, 220, 120, 255), (90, 160, 255, 255)]):
    xx = x0 + 45 + i * 55
    d.rectangle([xx, y0, xx + 12, y1], fill=col)
# kaki monitor
d.rectangle([462, 718, 562, 800], fill=(30, 32, 36, 255))
d.rounded_rectangle([352, 790, 672, 840], radius=20, fill=(30, 32, 36, 255))
img.save("icon.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
img.resize((256, 256), Image.LANCZOS).save("icon-preview.png")
print("icon.ico dibuat")
