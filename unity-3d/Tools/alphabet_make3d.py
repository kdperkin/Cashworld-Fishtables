import json, sys, numpy as np, cv2
src_png, src_json, out_png, out_json = sys.argv[1:5]
d = json.load(open(src_json))
A = cv2.imread(src_png, cv2.IMREAD_UNCHANGED)          # BGRA, top-left origin
H = A.shape[0]
PADL, PADR, PADT, PADB = 14, 30, 14, 34                 # room for outline, extrusion and shadow
DEPTH = 11

def over(dst, src):                                     # premultiplied "src over dst", float 0..1 BGRA
    a = src[..., 3:4]
    dst[..., :3] = src[..., :3] + dst[..., :3] * (1 - a)
    dst[..., 3:4] = a + dst[..., 3:4] * (1 - a)

def layer(mask, bgr):                                   # flat colour layer, premultiplied
    L = np.zeros(mask.shape + (4,), np.float32)
    L[..., 3] = mask
    for c in range(3): L[..., c] = mask * bgr[c] / 255.0
    return L

def shift(m, dx, dy):
    M = np.float32([[1, 0, dx], [0, 1, dy]])
    return cv2.warpAffine(m, M, (m.shape[1], m.shape[0]), flags=cv2.INTER_LINEAR, borderValue=0)

tiles = []
for g in d["glyphs"]:
    y0 = H - g["y"] - g["h"]
    crop = A[y0:y0 + g["h"], g["x"]:g["x"] + g["w"]].astype(np.float32) / 255.0
    h, w = crop.shape[:2]
    T = np.zeros((h + PADT + PADB, w + PADL + PADR, 4), np.float32)
    T[PADT:PADT + h, PADL:PADL + w] = crop
    # drop thin slivers cut from neighbouring letters: keep only sizeable connected pieces (letter, crown, coin)
    m = (T[..., 3] > 0.25).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(m, 8)
    if n > 2:
        areas = stats[1:, cv2.CC_STAT_AREA]; big = areas.max()
        keep = np.zeros(n, bool); keep[1:] = areas >= big * 0.03
        # thin streaks (very wide or very tall and skinny) go too, unless they are the letter itself
        for i in range(1, n):
            w_, h_ = stats[i, cv2.CC_STAT_WIDTH], stats[i, cv2.CC_STAT_HEIGHT]
            if areas[i - 1] < big and min(w_, h_) <= 6: keep[i] = False
        km = cv2.dilate(keep[lab].astype(np.uint8), np.ones((3, 3), np.uint8)).astype(np.float32)
        T[..., 3] *= km
    a = T[..., 3].copy()
    bgr = T[..., :3].copy()

    # clean white specks inside letters (background that leaked in): repaint them from neighbours
    mn = bgr.min(axis=2); mx = bgr.max(axis=2)
    speck = ((mn > 0.78) & (mx - mn < 0.18) & (a > 0.3)).astype(np.uint8)
    speck = cv2.dilate(speck, np.ones((3, 3), np.uint8))
    if speck.any():
        b8 = (np.clip(bgr, 0, 1) * 255).astype(np.uint8)
        bgr = cv2.inpaint(b8, speck, 5, cv2.INPAINT_TELEA).astype(np.float32) / 255.0

    # crisper detail on the face (unsharp mask)
    blur = cv2.GaussianBlur(bgr, (0, 0), 1.6)
    bgr = np.clip(bgr + (bgr - blur) * 0.7, 0, 1)

    # glossy shine: brighter at the top of each letter, and a bright rim on the upper-left edges
    ys = np.linspace(1.0, 0.0, T.shape[0], dtype=np.float32)[:, None, None]
    bgr = np.clip(bgr * (0.88 + 0.32 * ys) , 0, 1)
    rim = np.clip(a - shift(a, 2.5, 3.0), 0, 1) * a
    bgr = np.clip(bgr + rim[..., None] * 0.55, 0, 1)
    face = np.dstack([bgr * a[..., None], a])

    # extrusion: the letter's gold side, getting darker further back
    ext = np.zeros_like(T)
    for k in range(DEPTH, 0, -1):
        t = k / DEPTH
        col = (np.array([20, 110, 190]) * (1 - t) + np.array([10, 40, 80]) * t)   # BGR: gold -> deep bronze
        over(ext, layer(shift(a, k * 0.55, k * 1.0), col))
    full = np.maximum(a, ext[..., 3])

    # dark edge around the whole 3D letter, then a soft drop shadow
    outline = cv2.dilate(full, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7)))
    shadow = cv2.GaussianBlur(shift(outline, 7, 12), (0, 0), 6) * 0.65

    out = np.zeros_like(T)
    over(out, layer(shadow, (0, 0, 0)))
    over(out, layer(outline, (40, 5, 25)))
    over(out, ext)
    over(out, face)
    tiles.append((g, out))

# pack into a 2048 x 2048 atlas
W = 2048; x = y = rowh = 0; placed = []
for g, t in tiles:
    th, tw = t.shape[:2]
    if x + tw > W: x = 0; y += rowh + 4; rowh = 0
    placed.append((g, t, x, y)); x += tw + 4; rowh = max(rowh, th)
AH = 2048
assert y + rowh <= AH, (y + rowh)
atlas = np.zeros((AH, W, 4), np.float32)
glyphs = []
for g, t, px, py in placed:
    th, tw = t.shape[:2]
    atlas[py:py + th, px:px + tw] = t
    n = dict(g)
    n["x"], n["y"], n["w"], n["h"] = px, AH - py - th, tw, th
    n["bearingX"] = -PADL
    n["bearingY"] = g["bearingY"] + PADT
    n["advance"] = g["advance"] + 6
    glyphs.append(n)

# un-premultiply and save
al = atlas[..., 3:4]
rgb = np.where(al > 1e-4, atlas[..., :3] / np.maximum(al, 1e-4), 0)
outimg = (np.clip(np.dstack([rgb, al]), 0, 1) * 255).astype(np.uint8)
cv2.imwrite(out_png, outimg)
d2 = dict(d); d2["width"], d2["height"], d2["glyphs"] = W, AH, glyphs
json.dump(d2, open(out_json, "w"), indent=1)
print("packed rows up to", y + rowh, "glyphs", len(glyphs))
