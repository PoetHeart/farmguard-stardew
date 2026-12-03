"""Build a crisp 512x512 (4x4 of 128x128) RGBA HD Japanese pixel chibi sprite sheet for 大肥鱼."""

from __future__ import annotations

import collections
import struct
import subprocess
import zlib
from pathlib import Path
from typing import List, Tuple

RGBA = Tuple[int, int, int, int]

SRC_JPG = Path("/Users/alec/.gemini/antigravity/brain/f5aa7365-a3eb-4b80-a145-0dd84e04b4c6/whale_maid_chibi_turnaround_sheet_v3_1796319526331.jpg")
TMP_PNG = Path("/Users/alec/.gemini/antigravity/brain/f5aa7365-a3eb-4b80-a145-0dd84e04b4c6/scratch/turnaround_raw.png")
OUT_SHEET = Path(__file__).resolve().parent.parent / "FarmGuardMod/assets/dafeiyu_hd_sprite.png"
OUT_PREVIEW = Path("/Users/alec/.gemini/antigravity/brain/f5aa7365-a3eb-4b80-a145-0dd84e04b4c6/scratch/dafeiyu_hd_preview.png")


def _paeth(a: int, b: int, c: int) -> int:
    p = a + b - c
    pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
    if pa <= pb and pa <= pc:
        return a
    if pb <= pc:
        return b
    return c


def read_png_rgba(path: Path) -> Tuple[int, int, List[List[RGBA]]]:
    data = path.read_bytes()
    assert data[:8] == b"\x89PNG\r\n\x1a\n", "Not a PNG"
    pos = 8
    width = height = bit_depth = color_type = 0
    idat = bytearray()
    while pos < len(data):
        length = struct.unpack(">I", data[pos:pos + 4])[0]
        tag = data[pos + 4:pos + 8]
        chunk = data[pos + 8:pos + 8 + length]
        pos += 12 + length
        if tag == b"IHDR":
            width, height, bit_depth, color_type, _, _, _ = struct.unpack(">IIBBBBB", chunk)
        elif tag == b"IDAT":
            idat.extend(chunk)
        elif tag == b"IEND":
            break

    assert bit_depth == 8 and color_type in (2, 6), f"Unsupported PNG format bit={bit_depth} ct={color_type}"
    bpp = 3 if color_type == 2 else 4
    raw = zlib.decompress(bytes(idat))
    stride = width * bpp

    recon = bytearray(height * stride)
    src_i = 0
    for y in range(height):
        flt = raw[src_i]
        src_i += 1
        row_start = y * stride
        prev_start = (y - 1) * stride
        for x in range(stride):
            val = raw[src_i]
            src_i += 1
            a = recon[row_start + x - bpp] if x >= bpp else 0
            b = recon[prev_start + x] if y > 0 else 0
            c = recon[prev_start + x - bpp] if (y > 0 and x >= bpp) else 0
            if flt == 0:
                r = val
            elif flt == 1:
                r = (val + a) & 0xFF
            elif flt == 2:
                r = (val + b) & 0xFF
            elif flt == 3:
                r = (val + ((a + b) >> 1)) & 0xFF
            elif flt == 4:
                r = (val + _paeth(a, b, c)) & 0xFF
            else:
                raise ValueError(f"Unknown PNG filter {flt}")
            recon[row_start + x] = r

    pixels: List[List[RGBA]] = []
    for y in range(height):
        row_start = y * stride
        row: List[RGBA] = []
        if bpp == 3:
            for x in range(0, stride, 3):
                row.append((recon[row_start + x], recon[row_start + x + 1], recon[row_start + x + 2], 255))
        else:
            for x in range(0, stride, 4):
                row.append((recon[row_start + x], recon[row_start + x + 1], recon[row_start + x + 2], recon[row_start + x + 3]))
        pixels.append(row)
    return width, height, pixels


def write_png_rgba(path: Path, pixels: List[List[RGBA]]) -> None:
    height = len(pixels)
    width = len(pixels[0])
    raw = bytearray()
    for y in range(height):
        raw.append(0)
        for r, g, b, a in pixels[y]:
            raw.extend((r, g, b, a))

    def chunk(tag: bytes, body: bytes) -> bytes:
        crc = zlib.crc32(tag + body) & 0xFFFFFFFF
        return struct.pack(">I", len(body)) + tag + body + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    out = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(out)


def is_magenta_bg(px: RGBA) -> bool:
    r, g, b, a = px
    if a == 0:
        return True
    # Classic bright magenta #FF00FF with JPEG compression tolerance
    return r > 155 and b > 155 and g < 135 and (r - g) > 55 and (b - g) > 55


def is_magenta_fringe(px: RGBA) -> bool:
    r, g, b, a = px
    if a == 0:
        return False
    # Anti-aliased pink/purple halo pixels along the outer boundary
    return (r - g) > 30 and (b - g) > 28 and r > 95 and b > 95


def remove_magenta_clean(img: List[List[RGBA]]) -> List[List[RGBA]]:
    h, w = len(img), len(img[0])
    out = [list(row) for row in img]
    visited = [[False] * w for _ in range(h)]
    q: collections.deque[Tuple[int, int]] = collections.deque()

    # Seed flood-fill from all border pixels
    for x in range(w):
        for y in (0, h - 1):
            if is_magenta_bg(out[y][x]):
                visited[y][x] = True
                q.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            if not visited[y][x] and is_magenta_bg(out[y][x]):
                visited[y][x] = True
                q.append((x, y))

    while q:
        cx, cy = q.popleft()
        out[cy][cx] = (0, 0, 0, 0)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = cx + dx, cy + dy
            if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx]:
                if is_magenta_bg(out[ny][nx]):
                    visited[ny][nx] = True
                    q.append((nx, ny))

    # Also clear enclosed magenta holes (e.g. inside ahoge loop, between legs, under whale tail!)
    for y in range(h):
        for x in range(w):
            if out[y][x][3] > 0 and is_magenta_bg(out[y][x]):
                out[y][x] = (0, 0, 0, 0)

    # 2 passes of smart fringe erosion/despill strictly on boundary pixels touching transparency
    for _pass in range(2):
        to_clear: List[Tuple[int, int]] = []
        to_navy: List[Tuple[int, int]] = []
        for y in range(h):
            for x in range(w):
                px = out[y][x]
                if px[3] == 0:
                    continue
                touches_trans = False
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if nx < 0 or ny < 0 or nx >= w or ny >= h or out[ny][nx][3] == 0:
                        touches_trans = True
                        break
                if touches_trans and is_magenta_fringe(px):
                    r, g, b, _ = px
                    if r > 145 and b > 145 and g < 125:
                        to_clear.append((x, y))
                    else:
                        # Dark magenta-tinted outline pixel -> clean midnight navy outline
                        to_navy.append((x, y))
        for x, y in to_clear:
            out[y][x] = (0, 0, 0, 0)
        for x, y in to_navy:
            out[y][x] = (30, 36, 66, 255)

    return out


def tight_crop(img: List[List[RGBA]]) -> List[List[RGBA]]:
    h, w = len(img), len(img[0])
    min_x, min_y, max_x, max_y = w, h, -1, -1
    for y in range(h):
        for x in range(w):
            if img[y][x][3] > 0:
                if x < min_x: min_x = x
                if y < min_y: min_y = y
                if x > max_x: max_x = x
                if y > max_y: max_y = y
    if max_x < min_x:
        return [[(0, 0, 0, 0)]]
    return [row[min_x:max_x + 1] for row in img[min_y:max_y + 1]]


def resize_pixel_crisp(img: List[List[RGBA]], new_w: int, new_h: int) -> List[List[RGBA]]:
    """Area-dominant alpha-aware downscale preserving crisp pixel-art look without soft halo blur."""
    src_h, src_w = len(img), len(img[0])
    out: List[List[RGBA]] = [[(0, 0, 0, 0)] * new_w for _ in range(new_h)]
    sx = src_w / new_w
    sy = src_h / new_h

    for dy in range(new_h):
        y0 = int(dy * sy)
        y1 = max(y0 + 1, min(src_h, int((dy + 1) * sy + 0.5)))
        for dx in range(new_w):
            x0 = int(dx * sx)
            x1 = max(x0 + 1, min(src_w, int((dx + 1) * sx + 0.5)))
            rs = gs = bs = cnt = total = 0
            for yy in range(y0, y1):
                row = img[yy]
                for xx in range(x0, x1):
                    total += 1
                    r, g, b, a = row[xx]
                    if a >= 128:
                        rs += r
                        gs += g
                        bs += b
                        cnt += 1
            if cnt * 2 >= total and cnt > 0:
                out[dy][dx] = (rs // cnt, gs // cnt, bs // cnt, 255)
    return out


def place_in_frame(cropped: List[List[RGBA]], frame_size: int = 128, target_h: int = 114, foot_y: int = 123) -> List[List[RGBA]]:
    src_h, src_w = len(cropped), len(cropped[0])
    scale = min(target_h / src_h, (frame_size - 8) / src_w)
    nw = max(1, int(round(src_w * scale)))
    nh = max(1, int(round(src_h * scale)))
    resized = resize_pixel_crisp(cropped, nw, nh)

    # Align horizontally by center of feet (bottom 14% of sprite) so the body stays centered over ground shadow!
    foot_band_start = max(0, int(nh * 0.86))
    xs = [x for y in range(foot_band_start, nh) for x in range(nw) if resized[y][x][3] > 0]
    foot_cx = (min(xs) + max(xs)) / 2.0 if xs else nw / 2.0

    ox = int(round(frame_size / 2.0 - foot_cx))
    # Clamp so hair/tail never clip out of 128x128 frame
    ox = max(2, min(frame_size - nw - 2, ox))
    oy = max(2, foot_y - nh)

    frame: List[List[RGBA]] = [[(0, 0, 0, 0)] * frame_size for _ in range(frame_size)]
    for y in range(nh):
        fy = oy + y
        if 0 <= fy < frame_size:
            for x in range(nw):
                fx = ox + x
                if 0 <= fx < frame_size:
                    frame[fy][fx] = resized[y][x]
    return frame


def flip_h(img: List[List[RGBA]]) -> List[List[RGBA]]:
    return [list(reversed(row)) for row in img]


def make_walk_frame(idle: List[List[RGBA]], direction: str, step: int) -> List[List[RGBA]]:
    """
    Create crisp, lively RPG-style walk frames from the foot-aligned 128x128 idle frame.
    step: +1 (left step / walk1) or -1 (right step / walk2).
    """
    h, w = len(idle), len(idle[0])
    out: List[List[RGBA]] = [[(0, 0, 0, 0)] * w for _ in range(h)]

    # Strictly isolate only the white socks & Mary Jane shoes below the lace hem & whale tail!
    leg_split_y = 112
    foot_half_w = 12 if direction in ("down", "up") else 10
    cx = w // 2

    # 1. Draw socks/shoes first with clean alternating stride
    for y in range(leg_split_y, h):
        for x in range(w):
            px = idle[y][x]
            if px[3] == 0 or abs(x - cx) > foot_half_w:
                continue
            if direction in ("down", "up"):
                is_left = x < cx
                lift = -3 if ((step == 1 and is_left) or (step == -1 and not is_left)) else 0
                ny = y + lift
                if 0 <= ny < h:
                    out[ny][x] = px
            else:
                dx = (2 if (x >= cx) else -2) * step
                dy = -2 if ((x < cx and step == 1) or (x >= cx and step == -1)) else 0
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h:
                    out[ny][nx] = px

    # 2. Draw entire upper body + dress + whale tail as one unbroken piece with cheerful 2px bounce!
    for y in range(0, h):
        for x in range(w):
            px = idle[y][x]
            if px[3] == 0:
                continue
            if y >= leg_split_y and abs(x - cx) <= foot_half_w:
                continue
            dy = -2
            dx = step if y >= 82 else 0
            nx, ny = x + dx, y + dy
            if 0 <= nx < w and 0 <= ny < h:
                out[ny][nx] = px

    return out


def make_preview(sheet: List[List[RGBA]], out_path: Path) -> None:
    h, w = len(sheet), len(sheet[0])
    preview: List[List[RGBA]] = [[(0, 0, 0, 255)] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            r, g, b, a = sheet[y][x]
            bg = (232, 224, 206, 255) if (((x // 8) + (y // 8)) % 2 == 0) else (218, 210, 192, 255)
            if x % 128 == 0 or y % 128 == 0:
                bg = (182, 168, 146, 255)
            preview[y][x] = (r, g, b, 255) if a > 0 else bg
    write_png_rgba(out_path, preview)


def main() -> None:
    TMP_PNG.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        ["sips", "-s", "format", "png", str(SRC_JPG), "--out", str(TMP_PNG)],
        check=True,
        stdout=subprocess.DEVNULL,
    )

    w, h, full = read_png_rgba(TMP_PNG)
    print(f"Loaded turnaround PNG: {w}x{h}")
    mw, mh = w // 2, h // 2

    # Quadrants from v3:
    # TL = Front (Down), TR = Right, BL = Back (Up), BR = Side w/ bow -> flip_h gives exact Left!
    q_down = [row[:mw] for row in full[:mh]]
    q_right = [row[mw:] for row in full[:mh]]
    q_up = [row[:mw] for row in full[mh:]]
    q_left = flip_h([row[mw:] for row in full[mh:]])

    views = [
        ("down", q_down),
        ("right", q_right),
        ("up", q_up),
        ("left", q_left),
    ]

    sheet: List[List[RGBA]] = [[(0, 0, 0, 0)] * 512 for _ in range(512)]
    for row_idx, (direction, raw_q) in enumerate(views):
        cleaned = remove_magenta_clean(raw_q)
        cropped = tight_crop(cleaned)
        idle = place_in_frame(cropped, frame_size=128, target_h=114, foot_y=123)
        walk1 = make_walk_frame(idle, direction, step=1)
        walk2 = make_walk_frame(idle, direction, step=-1)
        frames = [idle, walk1, idle, walk2]

        for col_idx, frame in enumerate(frames):
            for fy in range(128):
                for fx in range(128):
                    sheet[row_idx * 128 + fy][col_idx * 128 + fx] = frame[fy][fx]
        print(f"Processed row {row_idx} ({direction}): cropped={len(cropped[0])}x{len(cropped)}")

    write_png_rgba(OUT_SHEET, sheet)
    make_preview(sheet, OUT_PREVIEW)
    print(f"Wrote 512x512 HD sprite sheet: {OUT_SHEET}")
    print(f"Wrote preview:                 {OUT_PREVIEW}")


if __name__ == "__main__":
    main()
