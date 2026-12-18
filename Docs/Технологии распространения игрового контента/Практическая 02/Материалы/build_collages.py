import os
from PIL import Image, ImageDraw, ImageFont

BASE = r"c:\Projects\Very Wild Berries\Docs\Технологии распространения игрового контента\Практическая 02\Материалы"
SHOTS = os.path.join(BASE, "shots")

pairs = [
    ("01_MainMenu", "pair_01_main_menu.png", "Русский (ru-RU) — Главное меню", "English (en-US) — Main Menu"),
    ("02_Settings", "pair_02_settings.png", "Русский (ru-RU) — Настройки языка", "English (en-US) — Language Settings"),
    ("03_Gameplay", "pair_03_gameplay.png", "Русский (ru-RU) — Игровой HUD, диалог и вывески", "English (en-US) — Gameplay HUD, Dialogue & Signs"),
    ("04_GameOver", "pair_04_gameover.png", "Русский (ru-RU) — Экран окончания смены", "English (en-US) — Shift Complete Screen"),
]

# Load font
font_path = r"C:\Windows\Fonts\arialbd.ttf"
font = ImageFont.truetype(font_path, 24) if os.path.exists(font_path) else ImageFont.load_default()

for prefix, out_name, lbl_ru, lbl_en in pairs:
    im_ru = Image.open(os.path.join(SHOTS, f"{prefix}_RU.png")).convert("RGB")
    im_en = Image.open(os.path.join(SHOTS, f"{prefix}_EN.png")).convert("RGB")

    target_w = 900
    target_h = int(im_ru.height * target_w / im_ru.width)
    im_ru = im_ru.resize((target_w, target_h), Image.Resampling.LANCZOS)
    im_en = im_en.resize((target_w, target_h), Image.Resampling.LANCZOS)

    pad = 16
    hdr = 42
    border = 2
    canvas_w = target_w * 2 + pad * 3
    canvas_h = target_h + hdr + pad * 2

    canvas = Image.new("RGB", (canvas_w, canvas_h), (255, 255, 255))
    draw = ImageDraw.Draw(canvas)

    # Borders + images
    for idx, (im, lbl) in enumerate([(im_ru, lbl_ru), (im_en, lbl_en)]):
        x = pad + idx * (target_w + pad)
        y = hdr + pad
        # Header bar
        draw.rectangle([x, pad, x + target_w, pad + hdr - 6], fill=(234, 240, 240), outline=(140, 155, 165), width=1)
        bbox = draw.textbbox((0, 0), lbl, font=font)
        tw = bbox[2] - bbox[0]
        th = bbox[3] - bbox[1]
        draw.text((x + (target_w - tw) // 2, pad + (hdr - 6 - th) // 2 - 2), lbl, fill=(30, 41, 59), font=font)
        # Image with thin frame
        draw.rectangle([x - border, y - border, x + target_w + border, y + target_h + border], outline=(140, 155, 165), width=border)
        canvas.paste(im, (x, y))

    out_path = os.path.join(BASE, out_name)
    canvas.save(out_path, optimize=True)
    print("Saved:", out_path)
