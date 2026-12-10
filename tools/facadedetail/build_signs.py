"""Builds the atlas of shop sign lettering for the facade shader (Shaders/FacadeInput.hlsl).

Use: python3 build_signs.py <out.png>

1024 x 1024, greyscale, text white on black: 2 columns x 16 rows of cells 512 x 64 px (8 : 1). Cell k sits in column
k % 2 and row k // 2, rows counted from the bottom of the image (Unity's v = 0). The names are trades, made up for the
game: no real shop of Koblenz is meant. Set with free fonts (DejaVu, Liberation, Inter).
"""
import sys

from PIL import Image, ImageDraw, ImageFont

NAMES = [
    "BÄCKEREI", "Café", "MODE", "OPTIK", "Blumen", "BÜCHER", "FRISEUR", "Eiscafé",
    "KIOSK", "SCHUHE", "IMBISS", "Reisebüro", "TABAK", "UHREN", "Bistro", "FOTO",
    "APOTHEKE", "Weinstube", "METZGEREI", "SCHMUCK", "Antik", "SPIELWAREN", "Lederwaren", "WEINHAUS",
    "Pizzeria", "GALERIE", "Teehaus", "KONDITOREI", "SOUVENIRS", "Obst & Gemüse", "RESTAURANT", "Goldschmied",
]
FONTS = [
    "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
    "/usr/share/fonts/truetype/liberation/LiberationSerif-BoldItalic.ttf",
    "/usr/share/fonts/opentype/inter/Inter-Bold.otf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf",
]
CW, CH, COLS, ROWS = 512, 64, 2, 16


def cell(name, font_path):
    """One name, centred, as large as fits a 480 x 46 px box."""
    size = 60
    while True:
        font = ImageFont.truetype(font_path, size)
        box = font.getbbox(name)
        w, h = box[2] - box[0], box[3] - box[1]
        if (w <= 480 and h <= 46) or size <= 10:
            break
        size -= 1
    img = Image.new("L", (CW, CH), 0)
    ImageDraw.Draw(img).text(((CW - w) / 2 - box[0], (CH - h) / 2 - box[1]), name, fill=255, font=font)
    return img


def main():
    atlas = Image.new("L", (CW * COLS, CH * ROWS), 0)
    for k, name in enumerate(NAMES):
        col, row = k % COLS, k // COLS
        atlas.paste(cell(name, FONTS[k % len(FONTS)]), (col * CW, (ROWS - 1 - row) * CH))
    atlas.save(sys.argv[1])


if __name__ == "__main__":
    main()
