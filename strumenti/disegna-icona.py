"""Disegna l'icona di ErgoSpeed Next: un tachimetro azzurro su fondo scuro, nei colori del tema dell'app.

Uso: python strumenti/disegna-icona.py  (scrive src/ErgoSpeed.App/Risorse/ErgoSpeedNext.ico)
"""
import math
from pathlib import Path

from PIL import Image, ImageDraw

SFONDO = (0x15, 0x17, 0x1A, 255)
ACCENTO = (0x2D, 0x9C, 0xDB, 255)
TESTO = (0xE8, 0xEA, 0xED, 255)
LATI = [16, 24, 32, 48, 64, 128, 256]
GRANDE = 1024  # si disegna in grande e si rimpicciolisce, così i bordi restano morbidi


def disegna() -> Image.Image:
    img = Image.new("RGBA", (GRANDE, GRANDE), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, GRANDE - 1, GRANDE - 1], radius=GRANDE * 0.22, fill=SFONDO)
    cx, cy, r = GRANDE / 2, GRANDE * 0.58, GRANDE * 0.36
    spessore = int(GRANDE * 0.09)
    # arco del tachimetro, da sinistra in basso a destra in basso passando per l'alto
    d.arc([cx - r, cy - r, cx + r, cy + r], start=150, end=390, fill=ACCENTO, width=spessore)
    # lancetta verso l'alto a destra: velocità alta
    angolo = math.radians(-50)
    lunghezza = r * 0.85
    punta = (cx + lunghezza * math.cos(angolo), cy + lunghezza * math.sin(angolo))
    d.line([(cx, cy), punta], fill=TESTO, width=int(GRANDE * 0.065))
    perno = GRANDE * 0.07
    d.ellipse([cx - perno, cy - perno, cx + perno, cy + perno], fill=TESTO)
    return img


def main() -> None:
    uscita = Path(__file__).resolve().parent.parent / "src" / "ErgoSpeed.App" / "Risorse" / "ErgoSpeedNext.ico"
    uscita.parent.mkdir(parents=True, exist_ok=True)
    grande = disegna()
    immagini = [grande.resize((l, l), Image.LANCZOS) for l in LATI]
    immagini[-1].save(uscita, format="ICO", sizes=[(l, l) for l in LATI], append_images=immagini[:-1])
    print(uscita)


if __name__ == "__main__":
    main()
