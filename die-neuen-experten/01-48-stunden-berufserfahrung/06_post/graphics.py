"""Renders all text graphics as transparent 1080x1920 PNGs (subtitles, overlays, end card, cover)."""
import os, re, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from timeline import W, H, cue_times

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "gfx")
os.makedirs(OUT, exist_ok=True)
FD = "/usr/share/fonts/opentype/inter/"
OFF_WHITE = (242, 240, 235, 255)
ACCENT = (233, 196, 106, 255)
SUB_FONT = ImageFont.truetype(FD + "Inter-SemiBold.otf", 50)
SUB_Y = 1300          # top of subtitle block (well above IG caption/UI zone)
SUB_CX = 510          # slightly left of centre: keeps clear of IG action buttons
LINE_GAP = 66


def tokens(line):
    """split '**x** y' into [(text, highlighted)]"""
    out = []
    for part in re.split(r"(\*\*[^*]+\*\*)", line):
        if not part:
            continue
        hl = part.startswith("**")
        out.append((part.strip("*") if hl else part, hl))
    return out


def text_w(font, s):
    return font.getlength(s)


def draw_rich(draw, x, y, line, font):
    for txt, hl in tokens(line):
        draw.text((x, y), txt, font=font, fill=ACCENT if hl else OFF_WHITE)
        x += text_w(font, txt)


def subtitle(text, path):
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    shadow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    lines = text.split("\n")
    d, ds = ImageDraw.Draw(img), ImageDraw.Draw(shadow)
    for i, ln in enumerate(lines):
        plain = "".join(t for t, _ in tokens(ln))
        w = text_w(SUB_FONT, plain)
        assert w < 900, (text, w)
        x, y = SUB_CX - w / 2, SUB_Y + i * LINE_GAP
        ds.text((x, y + 3), plain, font=SUB_FONT, fill=(0, 0, 0, 200))
        draw_rich(d, x, y, ln, SUB_FONT)
    shadow = shadow.filter(ImageFilter.GaussianBlur(6))
    Image.alpha_composite(shadow, img).save(path)


def prompt_box(text, path):
    """S09: the chat prompt he types, as a minimal UI-less text field"""
    f = ImageFont.truetype(FD + "Inter-Regular.otf", 44)
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    w = text_w(f, text)
    bx0, by0, bx1, by1 = 540 - w / 2 - 44, 820, 540 + w / 2 + 44, 920
    d.rounded_rectangle((bx0, by0, bx1, by1), radius=22, fill=(24, 24, 22, 215), outline=(242, 240, 235, 70), width=2)
    d.text((bx0 + 44, by0 + 24), text, font=f, fill=OFF_WHITE)
    img.save(path)


def banner(path):
    """S11: webinar lower third"""
    f1 = ImageFont.truetype(FD + "Inter-Bold.otf", 40)
    f2 = ImageFont.truetype(FD + "Inter-Medium.otf", 34)
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    x0, y0 = 70, 250
    d.rectangle((x0, y0, x0 + 12, y0 + 128), fill=ACCENT)
    d.rectangle((x0 + 12, y0, 960, y0 + 128), fill=(14, 14, 13, 200))
    d.text((x0 + 44, y0 + 18), "MASTERCLASS", font=f1, fill=ACCENT)
    d.text((x0 + 44, y0 + 70), "In 48 h zur eigenen KI-Agentur · 997 €", font=f2, fill=OFF_WHITE)
    img.save(path)


def end_card(path, cover_bg=None):
    big = ImageFont.truetype(FD + "InterDisplay-SemiBold.otf", 86)
    small = ImageFont.truetype(FD + "Inter-Regular.otf", 36)
    tiny = ImageFont.truetype(FD + "Inter-Medium.otf", 28)
    img = Image.new("RGBA", (W, H), (8, 8, 8, 255))
    d = ImageDraw.Draw(img)
    for i, s in enumerate(["DIE NEUEN", "EXPERTEN"]):
        d.text((540 - text_w(big, s) / 2, 760 + i * 100), s, font=big, fill=OFF_WHITE)
    d.rectangle((510, 990, 570, 994), fill=ACCENT)
    for i, s in enumerate(["Dieses Video wurde mit KI produziert.", "Von Experten. Seit Dienstag."]):
        d.text((540 - text_w(small, s) / 2, 1040 + i * 54), s, font=small, fill=(242, 240, 235, 200))
    s = "FOLGE 1 · 48 STUNDEN BERUFSERFAHRUNG"
    d.text((540 - text_w(tiny, s) / 2, 690), s, font=tiny, fill=(242, 240, 235, 120))
    img.save(path)


def cover(bg_path, path):
    bg = Image.open(bg_path).convert("RGB").resize((W, H), Image.LANCZOS)
    # darken lower part for legibility
    grad = Image.new("L", (1, H))
    for y in range(H):
        grad.putpixel((0, y), int(max(0, (y - 900) / (H - 900)) ** 1.4 * 215))
    shade = Image.new("RGB", (W, H), (0, 0, 0))
    bg = Image.composite(shade, bg, grad.resize((W, H)))
    d = ImageDraw.Draw(bg)
    tiny = ImageFont.truetype(FD + "Inter-Medium.otf", 32)
    big = ImageFont.truetype(FD + "InterDisplay-Bold.otf", 112)
    d.text((80, 1250), "DIE NEUEN EXPERTEN · FOLGE 1", font=tiny, fill=ACCENT[:3])
    for i, s in enumerate(["48 Stunden", "Berufserfahrung"]):
        d.text((76, 1300 + i * 122), s, font=big, fill=OFF_WHITE[:3])
    bg.save(path, quality=95)


if __name__ == "__main__":
    for i, (s, e, t) in enumerate(cue_times()):
        subtitle(t, os.path.join(OUT, f"sub_{i:02d}.png"))
    prompt_box("bitte mach dass es geht", os.path.join(OUT, "prompt_S09.png"))
    banner(os.path.join(OUT, "banner_S11.png"))
    end_card(os.path.join(OUT, "endcard.png"))
    if len(sys.argv) > 1:
        cover(sys.argv[1], os.path.join(HERE, "../07_final/cover.jpg"))
    print("ok", len(os.listdir(OUT)))
