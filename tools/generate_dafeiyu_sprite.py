"""Generate a refined, pixel-exact 64x128 (4x4 of 16x32) Stardew Valley NPC sprite sheet for 大肥鱼."""

from __future__ import annotations

import struct
import zlib
from pathlib import Path
from typing import Dict, List, Tuple

RGBA = Tuple[int, int, int, int]

PALETTE: Dict[str, RGBA] = {
    ".": (0, 0, 0, 0),
    # Outlines (Stardew uses tinted warm/cool darks, never harsh black)
    "O": (30, 36, 66, 255),      # Deep midnight navy outer outline
    "S": (146, 92, 86, 255),     # Warm soft skin/chin outline
    # Hair (ocean blue -> sky blue -> ice blue gradient matching reference)
    "H": (44, 72, 132, 255),     # Deep ocean hair shadow
    "h": (74, 122, 194, 255),    # Main ocean blue hair
    "b": (122, 174, 232, 255),   # Sky blue mid/lower hair
    "c": (178, 224, 250, 255),   # Ice blue hair tips & bright shine
    # Whale fin-ears & whale tail
    "F": (40, 52, 92, 255),      # Whale dark navy-slate
    "f": (72, 94, 144, 255),     # Whale mid blue-grey
    "u": (222, 234, 248, 255),   # Whale pale underside
    "R": (72, 194, 244, 255),    # Sky-blue ribbon bow on right fin-ear
    # Skin & face
    "k": (255, 231, 216, 255),   # Fair warm peach skin
    "K": (240, 198, 178, 255),   # Skin shadow
    "p": (248, 166, 172, 255),   # Rosy cheek blush
    "M": (218, 128, 130, 255),   # Cute tiny smile
    "E": (24, 42, 94, 255),      # Eye dark upper iris
    "e": (86, 176, 255, 255),    # Eye sparkling bright blue lower
    "w": (255, 255, 255, 255),   # Pure white highlight
    # White maid headdress / frills / apron / socks
    "W": (248, 250, 255, 255),   # Crisp maid white
    "g": (194, 206, 230, 255),   # Soft lavender-blue cloth shadow (internal edges)
    # Navy maid dress & accents
    "D": (34, 40, 74, 255),      # Deep navy dress shadow
    "d": (56, 68, 118, 255),     # Main navy maid dress
    "m": (84, 102, 162, 255),    # Striped blue inner skirt panel
    "G": (240, 208, 126, 255),   # Gold button / lace accent
    "B": (98, 202, 255, 255),    # Collar blue gem
}


def write_png(path: Path, width: int, height: int, pixels: List[List[RGBA]]) -> None:
    raw = bytearray()
    for y in range(height):
        raw.append(0)
        for r, g, b, a in pixels[y]:
            raw.extend((r, g, b, a))

    def chunk(tag: bytes, data: bytes) -> bytes:
        crc = zlib.crc32(tag + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(png)


def parse_frame(lines: List[str]) -> List[List[RGBA]]:
    assert len(lines) == 32, f"Expected 32 rows, got {len(lines)}"
    out: List[List[RGBA]] = []
    for i, line in enumerate(lines):
        assert len(line) == 16, f"Row {i} length is {len(line)}, expected 16: {line!r}"
        out.append([PALETTE[ch] for ch in line])
    return out


def flip_h(frame: List[List[RGBA]]) -> List[List[RGBA]]:
    return [list(reversed(row)) for row in frame]


def shift_y(frame: List[List[RGBA]], dy: int) -> List[List[RGBA]]:
    h, w = len(frame), len(frame[0])
    blank = [(0, 0, 0, 0)] * w
    out = [list(blank) for _ in range(h)]
    for y in range(h):
        ny = y + dy
        if 0 <= ny < h:
            out[ny] = list(frame[y])
    return out


# ==============================================================================
# ROW 0: FACING DOWN (Front View) - Soft rounded Stardew head, sweet vertical
# sparkling blue eyes, clear navy bow & corset waist separating white chest from
# white ruffled apron, whale fin-ears + sky-blue ribbon, whale tail on right!
# ==============================================================================
DOWN_IDLE = [
    "................",  # 00 safe margin for -1px walk bounce
    "................",  # 01
    ".....OHhO.......",  # 02 cute curved ahoge
    "....Oh..OO......",  # 03 ahoge stem
    "...OWWWWWWO.....",  # 04 rounded white ruffled maid headband
    "..OWgHhhHgWO....",  # 05 headband hugging rounded hair crown
    "..OWhhbbhhWO....",  # 06 ocean blue hair shine
    "..OhhhbhhhhRO...",  # 07 bangs + sky-blue ribbon bow on right ear
    ".OFFHhhhhhHFFO..",  # 08 dark navy whale fin-ears sticking out
    "OFuuHhkhhkHuuFO.",  # 09 pale whale ear underside + bangs
    ".OOHhkkhkkkhhHO.",  # 10 bangs framing forehead
    "..OhkEkkkkEkhhO.",  # 11 sweet vertical dark upper eyes
    "..ObkekkkkekbhO.",  # 12 sparkling bright blue lower eyes
    "..ObkpkkkkpkbhO.",  # 13 rosy cheeks + clean sweet Stardew face
    "..OcbhKSSKhbcO..",  # 14 soft chin + flowing blue hair
    "..OcbODBBDObcO..",  # 15 navy collar ribbon bow + bright blue gem
    "..OcdWgWWgWdcO..",  # 16 puffy navy sleeves + white frilled chest
    "..OcdgWggWgdccO.",  # 17 sleeves + white chest buttons + ice-blue hair
    ".OcbdOdGGdOdbcO.",  # 18 clear navy corset waist + 2 gold buttons!
    ".OcOdOddddOdOcO.",  # 19 navy waist band separating chest & apron
    "..OWkDgWWgDkWO..",  # 20 white cuffs + hands + rounded apron top
    "..OkkdWWWWdkOFO.",  # 21 hands + flared navy skirt + whale tail tip
    "..OddgWWWWgdFFO.",  # 22 navy skirt + white apron + whale tail fluke
    "..OdmWWWWWWdfFO.",  # 23 apron with tiny whale silhouette
    ".OdmWgWFFWgmfuO.",  # 24 striped inner panel + tiny whale + pale tail
    ".OdGdgWWWWgdGO..",  # 25 gold dress trim + apron bottom
    ".OddddggggddddO.",  # 26 navy skirt hem
    ".OWWWgWWWWgWWWO.",  # 27 crisp white lace petticoat ruffle
    "....OWW..WWO....",  # 28 white socks
    "....ODD..DDO....",  # 29 navy Mary Jane shoes
    "....OOD..DOO....",  # 30
    "................",  # 31
]

DOWN_WALK1 = [
    "................",  # 00
    "................",  # 01
    "....OHhO........",  # 02 ahoge sways left
    "...Oh..OO.......",  # 03
    "...OWWWWWWO.....",  # 04
    "..OWgHhhHgWO....",  # 05
    "..OWhhbbhhWO....",  # 06
    "..OhhhbhhhhRO...",  # 07
    ".OFFHhhhhhHFFO..",  # 08
    "OFuuHhkhhkHuuFO.",  # 09
    ".OOHhkkhkkkhhHO.",  # 10
    "..OhkEkkkkEkhhO.",  # 11
    "..ObkekkkkekbhO.",  # 12
    "..ObkpkkkkpkbhO.",  # 13
    "..OcbhKSSKhbcO..",  # 14
    "..OcbODBBDObcO..",  # 15
    "..OcdWgWWgWdcO..",  # 16
    "..OcdgWggWgdccO.",  # 17
    ".OcbdOdGGdOdbcO.",  # 18
    ".OcWdOddddOdOcO.",  # 19 left arm slightly forward
    "..OkkDgWWgDdWO..",  # 20
    "...OddWWWWdkFFO.",  # 21 tail wags up!
    "..OddgWWWWgdfFO.",  # 22
    "..OdmWWWWWWdfuO.",  # 23
    ".OdmWgWFFWgmFO..",  # 24
    ".OdGdgWWWWgdGO..",  # 25
    ".OddddggggddddO.",  # 26
    ".OWWWgWWWWgWWWO.",  # 27
    "...OWW....WWO...",  # 28 left step forward
    "...ODD....OO....",  # 29
    "...OOD..........",  # 30
    "................",  # 31
]

DOWN_WALK2 = [
    "................",  # 00
    "................",  # 01
    "......OHhO......",  # 02 ahoge sways right
    ".....Oh..OO.....",  # 03
    "...OWWWWWWO.....",  # 04
    "..OWgHhhHgWO....",  # 05
    "..OWhhbbhhWO....",  # 06
    "..OhhhbhhhhRO...",  # 07
    ".OFFHhhhhhHFFO..",  # 08
    "OFuuHhkhhkHuuFO.",  # 09
    ".OOHhkkhkkkhhHO.",  # 10
    "..OhkEkkkkEkhhO.",  # 11
    "..ObkekkkkekbhO.",  # 12
    "..ObkpkkkkpkbhO.",  # 13
    "..OcbhKSSKhbcO..",  # 14
    "..OcbODBBDObcO..",  # 15
    "..OcdWgWWgWdcO..",  # 16
    "..OcdgWggWgdccO.",  # 17
    ".OcbdOdGGdOdbcO.",  # 18
    ".OcOdOddddOdWcO.",  # 19 right arm slightly forward
    "..OWdDgWWgDkkO..",  # 20
    "..OkkdWWWWddO...",  # 21
    "..OddgWWWWgdFO..",  # 22 tail wags down
    "..OdmWWWWWWdFFO.",  # 23
    ".OdmWgWFFWgmfFO.",  # 24
    ".OdGdgWWWWgdGuO.",  # 25
    ".OddddggggddddO.",  # 26
    ".OWWWgWWWWgWWWO.",  # 27
    "...WWO....OWW...",  # 28 right step forward
    "....OO....ODD...",  # 29
    "..........OOD...",  # 30
    "................",  # 31
]


# ==============================================================================
# ROW 1: FACING RIGHT (Side View) - Round Stardew profile head, cute maid
# headband, sky-blue bow + whale fin-ear, navy bodice & corset, rounded flared
# skirt with white apron in front, unmistakable whale tail curling behind!
# ==============================================================================
RIGHT_IDLE = [
    "................",  # 00
    "................",  # 01
    "......OHhO......",  # 02 ahoge
    ".....Oh..OO.....",  # 03
    "....OWWWWWO.....",  # 04 rounded maid headband
    "...OWgHhhgWO....",  # 05
    "..OWhhbbhhhO....",  # 06 rounded hair crown
    "..OhhbhhRhhhO...",  # 07 sky-blue ear ribbon
    "..OhhhhFFhhkO...",  # 08 whale fin-ear on side
    "..OhbhFuuHkkO...",  # 09 fin-ear underside + bangs
    "..OhbhhhkkhkO...",  # 10 forehead + bangs
    "..ObbhhkkkEkO...",  # 11 sweet blue eye upper
    "..ObbhhkkkeKO...",  # 12 bright blue eye lower
    "..OcbhhkkpkO....",  # 13 rosy cheek
    "..OcbhHHSSO.....",  # 14 soft chin + flowing hair
    "..OcbhODBBO.....",  # 15 navy bow + blue gem
    "..OcbOWdWWO.....",  # 16 navy bodice + white chest frill
    "..OcbdddgWO.....",  # 17 sleeve + white chest
    "..OcdGddddO.....",  # 18 clear navy corset waist!
    ".OFcOdddgdO.....",  # 19 whale tail fluke curling behind!
    "OFFO.OWkWWO.....",  # 20 tail fluke + white cuff & hand + apron
    ".OFO.OdkWWWO....",  # 21
    ".OfFOOddgWWO....",  # 22 whale tail curving smoothly into skirt
    "..OfuOdmdWWO....",  # 23 pale whale tail underside + flared skirt
    "...OFOddGWWO....",  # 24 gold trim + white apron front
    "...OOddddgWO....",  # 25 flared navy skirt
    "...OdddddggO....",  # 26
    "...OWWWgWWWO....",  # 27 white lace petticoat hem
    ".....OWWWO......",  # 28 white socks
    ".....ODDDDO.....",  # 29 navy shoe
    ".....OODDO......",  # 30
    "................",  # 31
]

RIGHT_WALK1 = [
    "................",  # 00
    "................",  # 01
    ".....OHhO.......",  # 02
    "....Oh..OO......",  # 03
    "....OWWWWWO.....",  # 04
    "...OWgHhhgWO....",  # 05
    "..OWhhbbhhhO....",  # 06
    "..OhhbhhRhhhO...",  # 07
    "..OhhhhFFhhkO...",  # 08
    "..OhbhFuuHkkO...",  # 09
    "..OhbhhhkkhkO...",  # 10
    "..ObbhhkkkEkO...",  # 11
    "..ObbhhkkkeKO...",  # 12
    "..OcbhhkkpkO....",  # 13
    "..OcbhHHSSO.....",  # 14
    "..OcbhODBBO.....",  # 15
    "..OcbOWdWWO.....",  # 16
    "..OcbdddgWO.....",  # 17
    ".OFcdGddddO.....",  # 18 tail wags higher
    "OFFcOdddgdO.....",  # 19
    ".OFO.OdWWkO.....",  # 20 arm swings forward
    ".OfFOOddWWO.....",  # 21
    "..OfuOddgWWO....",  # 22
    "...OFdmdgWWO....",  # 23
    "...OOddGgWWO....",  # 24
    "..OdddddgWWO....",  # 25 skirt sways with stride
    "..OdddddggWO....",  # 26
    "..OWWWgWWWWO....",  # 27
    "...OWW..OWW.....",  # 28 open stride
    "..ODDO...ODDO...",  # 29
    "..OOD....OOD....",  # 30
    "................",  # 31
]

RIGHT_WALK2 = [
    "................",  # 00
    "................",  # 01
    ".......OHhO.....",  # 02
    "......Oh..OO....",  # 03
    "....OWWWWWO.....",  # 04
    "...OWgHhhgWO....",  # 05
    "..OWhhbbhhhO....",  # 06
    "..OhhbhhRhhhO...",  # 07
    "..OhhhhFFhhkO...",  # 08
    "..OhbhFuuHkkO...",  # 09
    "..OhbhhhkkhkO...",  # 10
    "..ObbhhkkkEkO...",  # 11
    "..ObbhhkkkeKO...",  # 12
    "..OcbhhkkpkO....",  # 13
    "..OcbhHHSSO.....",  # 14
    "..OcbhODBBO.....",  # 15
    "..OcbOWdWWO.....",  # 16
    "..OcbdddgWO.....",  # 17
    "..OcdGddddO.....",  # 18
    "..OcOdddgdO.....",  # 19
    ".OFcOWkddWO.....",  # 20 arm swings back, tail lower
    "OFFO.OkkdWWO....",  # 21
    ".OFO.OddgWWO....",  # 22
    ".OfFOdmdgWWO....",  # 23
    "..OfuddGgWWO....",  # 24
    "...OFdddgWWO....",  # 25
    "...OdddddggO....",  # 26
    "...OWWWgWWWO....",  # 27
    "....OWW.WWO.....",  # 28 passing stride
    "....ODD.DDO.....",  # 29
    "....OOD.DOO.....",  # 30
    "................",  # 31
]


# ==============================================================================
# ROW 2: FACING UP (Back View) - Lush wavy ocean->ice blue hair cascading down,
# rounded maid headband, whale fin-ears + bow, crisp white back-bow on waist,
# flared navy dress & whale tail curling out right!
# ==============================================================================
UP_IDLE = [
    "................",  # 00
    "................",  # 01
    ".....OHhO.......",  # 02 ahoge
    "....Oh..OO......",  # 03
    "...OWWWWWWO.....",  # 04 rounded white maid headband
    "..OWgHhhHgWO....",  # 05
    "..OWhhbbhhWO....",  # 06
    "..OhhhbbhhhRO...",  # 07 sky-blue ear ribbon
    ".OFFhhhhhhhhFFO.",  # 08 whale fin-ears both sides
    "OFuuHhhbbhhHuuFO",  # 09 fin-ear undersides + ocean blue hair
    ".OOHhhhbbhhhHHO.",  # 10
    "..OhhhbbbbhhbhO.",  # 11
    "..OhhbccccbbbhO.",  # 12 bright ice-blue hair shine halo
    "..ObbbbccbbbbhO.",  # 13
    "..ObhbbbbbbhbcO.",  # 14 cascading wavy hair
    "..OcbhbbbbhbccO.",  # 15
    "..OcbcbhhbcbccO.",  # 16 ice-blue wavy tips
    "..OcdOcbbccOdcO.",  # 17 navy sleeves + hair tips
    ".OcbdOOWWOOWdcO.",  # 18 cute white apron bow tied on back
    ".OcOdOWggWWOdcO.",  # 19 bow knot + tails
    "..OWdOOWWOOdWO..",  # 20 white cuffs + waist
    "..OkkOWddWOkOFO.",  # 21 hands + skirt + whale tail tip right
    "..OddddddddOdFFO",  # 22 flared navy skirt + whale tail
    "..OdmddddmddOfFO",  # 23
    ".OdmmddddmmdOfuO",  # 24 whale tail pale underside
    ".OdGGddddGGdOFO.",  # 25 gold dress trim
    ".OddddddddddOdO.",  # 26
    ".OWWWgWWWWgWWWO.",  # 27 white lace petticoat ruffle
    "....OWW..WWO....",  # 28 white socks
    "....ODD..DDO....",  # 29 navy shoes
    "....OOD..DOO....",  # 30
    "................",  # 31
]

UP_WALK1 = [
    "................",  # 00
    "................",  # 01
    "....OHhO........",  # 02
    "...Oh..OO.......",  # 03
    "...OWWWWWWO.....",  # 04
    "..OWgHhhHgWO....",  # 05
    "..OWhhbbhhWO....",  # 06
    "..OhhhbbhhhRO...",  # 07
    ".OFFhhhhhhhhFFO.",  # 08
    "OFuuHhhbbhhHuuFO",  # 09
    ".OOHhhhbbhhhHHO.",  # 10
    "..OhhhbbbbhhbhO.",  # 11
    "..OhhbccccbbbhO.",  # 12
    "..ObbbbccbbbbhO.",  # 13
    "..ObhbbbbbbhbcO.",  # 14
    "..OcbhbbbbhbccO.",  # 15
    "..OcbcbhhbcbccO.",  # 16
    "..OcdOcbbccOdcO.",  # 17
    ".OcbdOOWWOOWdcO.",  # 18
    ".OcWdOWggWWOdcO.",  # 19
    "..OkkOOWWOOdWO..",  # 20
    "...OdOWddWOkOFF.",  # 21 tail wags up
    "..OddddddddOdfFO",  # 22
    "..OdmddddmddOfuO",  # 23
    ".OdmmddddmmdOFO.",  # 24
    ".OdGGddddGGdOO..",  # 25
    ".OddddddddddOdO.",  # 26
    ".OWWWgWWWWgWWWO.",  # 27
    "...OWW....WWO...",  # 28
    "...ODD....OO....",  # 29
    "...OOD..........",  # 30
    "................",  # 31
]

UP_WALK2 = [
    "................",  # 00
    "................",  # 01
    "......OHhO......",  # 02
    ".....Oh..OO.....",  # 03
    "...OWWWWWWO.....",  # 04
    "..OWgHhhHgWO....",  # 05
    "..OWhhbbhhWO....",  # 06
    "..OhhhbbhhhRO...",  # 07
    ".OFFhhhhhhhhFFO.",  # 08
    "OFuuHhhbbhhHuuFO",  # 09
    ".OOHhhhbbhhhHHO.",  # 10
    "..OhhhbbbbhhbhO.",  # 11
    "..OhhbccccbbbhO.",  # 12
    "..ObbbbccbbbbhO.",  # 13
    "..ObhbbbbbbhbcO.",  # 14
    "..OcbhbbbbhbccO.",  # 15
    "..OcbcbhhbcbccO.",  # 16
    "..OcdOcbbccOdcO.",  # 17
    ".OcbdOOWWOOWdcO.",  # 18
    ".OcOdOWggWWOWcO.",  # 19
    "..OWdOOWWOOkkO..",  # 20
    "..OkkOWddWOdO...",  # 21
    "..OddddddddOdFO.",  # 22 tail wags down
    "..OdmddddmddOFFO",  # 23
    ".OdmmddddmmdOfFO",  # 24
    ".OdGGddddGGdOfuO",  # 25
    ".OddddddddddOdO.",  # 26
    ".OWWWgWWWWgWWWO.",  # 27
    "...WWO....OWW...",  # 28
    "....OO....ODD...",  # 29
    "..........OOD...",  # 30
    "................",  # 31
]


def build_sheet() -> List[List[RGBA]]:
    d0 = parse_frame(DOWN_IDLE)
    d1 = shift_y(parse_frame(DOWN_WALK1), -1)
    d2 = parse_frame(DOWN_IDLE)
    d3 = shift_y(parse_frame(DOWN_WALK2), -1)

    r0 = parse_frame(RIGHT_IDLE)
    r1 = shift_y(parse_frame(RIGHT_WALK1), -1)
    r2 = parse_frame(RIGHT_IDLE)
    r3 = shift_y(parse_frame(RIGHT_WALK2), -1)

    u0 = parse_frame(UP_IDLE)
    u1 = shift_y(parse_frame(UP_WALK1), -1)
    u2 = parse_frame(UP_IDLE)
    u3 = shift_y(parse_frame(UP_WALK2), -1)

    l0 = flip_h(r0)
    l1 = flip_h(r1)
    l2 = flip_h(r2)
    l3 = flip_h(r3)

    rows_of_frames = [
        [d0, d1, d2, d3],
        [r0, r1, r2, r3],
        [u0, u1, u2, u3],
        [l0, l1, l2, l3],
    ]

    sheet: List[List[RGBA]] = [[(0, 0, 0, 0)] * 64 for _ in range(128)]
    for ry, frame_row in enumerate(rows_of_frames):
        for rx, frame in enumerate(frame_row):
            for fy in range(32):
                for fx in range(16):
                    sheet[ry * 32 + fy][rx * 16 + fx] = frame[fy][fx]
    return sheet


def write_upscaled_preview(sheet: List[List[RGBA]], out_path: Path, scale: int = 8) -> None:
    h, w = len(sheet), len(sheet[0])
    ph, pw = h * scale, w * scale
    preview: List[List[RGBA]] = [[(0, 0, 0, 255)] * pw for _ in range(ph)]
    for y in range(h):
        for x in range(w):
            r, g, b, a = sheet[y][x]
            bg = (232, 224, 206, 255) if ((x // 2 + y // 2) % 2 == 0) else (220, 212, 194, 255)
            if x % 16 == 0 or y % 32 == 0:
                bg = (190, 178, 158, 255)
            px = (r, g, b, 255) if a > 0 else bg
            for sy in range(scale):
                row = preview[y * scale + sy]
                base_x = x * scale
                for sx in range(scale):
                    row[base_x + sx] = px
    write_png(out_path, pw, ph, preview)


def main() -> None:
    sheet = build_sheet()
    mod_asset = Path(__file__).resolve().parent.parent / "FarmGuardMod/assets/dafeiyu_sprite.png"
    write_png(mod_asset, 64, 128, sheet)

    preview_path = Path(
        "/Users/alec/.gemini/antigravity/brain/f5aa7365-a3eb-4b80-a145-0dd84e04b4c6/scratch/dafeiyu_sprite_preview.png"
    )
    write_upscaled_preview(sheet, preview_path, scale=8)
    print(f"Wrote refined 64x128 sprite sheet: {mod_asset}")


if __name__ == "__main__":
    main()
