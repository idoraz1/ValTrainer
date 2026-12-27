"""Brings a finished map from its own project into ValTrainer.   python tools/maps/import_map.py <map project folder> <map key>

Reads (never writes) <project>/maps/<key>/<key>.glb and <key>.boxes.json. Writes, all generated, don't edit by hand:
  ValTrainerGodot/assets/maps/<key>/<key>.glb       the visible map without pictures: one mesh per material and 20 m square
  ValTrainerGodot/assets/maps/shared/*.jpg|png       pictures, with Godot import settings; maps use the same ones, so each is kept once
  ValTrainerGodot/assets/maps/<key>/*.jpg|png        the pictures only this map has: its baked light and its signs
  ValTrainerGodot/src/Maps/Baked/<Key>.cs            collision boxes, material table, light settings
Coordinates: the map's own metres moved by ORIGIN, so the drill's choke is the origin and the lowest floor is at 0 or above."""
import json, os, re, struct, sys
import numpy as np

SRC, KEY = sys.argv[1], sys.argv[2]
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "ValTrainerGodot"))
OUT = os.path.join(ROOT, "assets", "maps", KEY); SHARED = os.path.join(ROOT, "assets", "maps", "shared")
CELL = 20.0
# The game's ground plane is 0, so the lowest floor is at 0 or above. Ascent: the Wine corner lies 1 m under A Main.
# Bind: B Long goes down to 1.5 m under the site. Haven: C Lobby and the Garage lie 1 m under the site. Icebox: one ground, at 1 m.
ORIGIN = {"ascent": (55.0, 3.0, -111.0), "bind": (36.0, 1.5, -42.0), "haven": (32.0, 1.0, -18.5), "icebox": (13.0, 1.0, -43.0)}[KEY]
# Colour changes for ValTrainer: enemies have a red outline, so the red brick behind Heaven and Hell is made light.
RECOLOUR = {"ascent": {"brick": (1.35, 2.1, 2.4)}}.get(KEY, {})
# Mountains stand up to 1.3 km from Haven and 1 km from Icebox, and the camera usually sees 400 m; on the other maps the walls hide what is farther.
FAR = {"haven": " Far = 1350f,", "icebox": " Far = 1050f,"}.get(KEY, "")
COARSE = 0.1            # uneven ground made of many thin steps is joined to steps of this height
os.makedirs(OUT, exist_ok=True); os.makedirs(SHARED, exist_ok=True)
org = np.array(ORIGIN)

# ------------------------------------------------------------------ the visible map
f = open(os.path.join(SRC, "maps", KEY, KEY + ".glb"), "rb").read()
n = struct.unpack_from("<I", f, 12)[0]; g = json.loads(f[20:20 + n]); blob = f[28 + n:]
views, accs, mats = g["bufferViews"], g["accessors"], g["materials"]
KIND = {5126: "<f4", 5125: "<u4", 5123: "<u2", 5121: "u1", 5122: "<i2", 5120: "i1"}; WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}

def read(i):
    a = accs[i]; v = views[a["bufferView"]]; w = WIDE[a["type"]]; dt = np.dtype(KIND[a["componentType"]]); at = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    step = v.get("byteStride", 0)
    if step and step != dt.itemsize * w:
        raw = np.frombuffer(blob, "u1", (a["count"] - 1) * step + dt.itemsize * w, at)
        r = np.stack([raw[k * step:k * step + dt.itemsize * w] for k in range(a["count"])]).copy().view(dt)
    else: r = np.frombuffer(blob, dt, a["count"] * w, at)
    r = r.reshape(-1, w)
    if a.get("normalized"): r = r.astype("f4") / {1: 255., 2: 65535.}[dt.itemsize]
    return r

def matrix(nd):
    if "matrix" in nd: return np.array(nd["matrix"], float).reshape(4, 4).T
    x, y, z, w = nd.get("rotation", (0, 0, 0, 1)); m = np.eye(4)
    m[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * np.array(nd.get("scale", (1, 1, 1)))
    m[:3, 3] = nd.get("translation", (0, 0, 0)); return m

parts = {}
def add(i, up):
    nd = g["nodes"][i]; m = up @ matrix(nd)
    for c in nd.get("children", ()): add(c, m)
    if "mesh" not in nd: return
    turn = np.linalg.inv(m[:3, :3]).T; flip = np.linalg.det(m[:3, :3]) < 0
    for p in g["meshes"][nd["mesh"]]["primitives"]:
        if mats[p["material"]]["name"] == "clearglass": continue        # window panes are left out until they can break
        at = p["attributes"]; v = read(at["POSITION"]) @ m[:3, :3].T + m[:3, 3] - org; nn = read(at["NORMAL"]) @ turn.T; nn /= np.maximum(np.linalg.norm(nn, axis=1), 1e-9)[:, None]
        uv, ul = read(at["TEXCOORD_0"]).astype("f4"), read(at["TEXCOORD_1"]).astype("f4"); t = read(p["indices"]).reshape(-1, 3).astype(np.int64)
        if flip: t = t[:, ::-1]
        mid = v[t].mean(1); far = np.abs(mid[:, [0, 2]]).max(1) > 90; cell = np.floor(mid[:, [0, 2]] / CELL).astype(int); cell[far] = 99
        for c in np.unique(cell, axis=0):
            k = (cell == c).all(1); use, back = np.unique(t[k], return_inverse=True)
            parts.setdefault((mats[p["material"]]["name"], *map(int, c)), []).append((v[use], nn[use], uv[use], ul[use], back.reshape(-1, 3)))
scene = g["scenes"][g.get("scene", 0)]
for i in scene["nodes"]: add(i, np.eye(4))

# small groups of one material are not worth their own draw call
tris = lambda L: sum(len(x[4]) for x in L)
for name in {k[0] for k in parts}:
    ks = [k for k in parts if k[0] == name and k[1] != 99]
    if sum(tris(parts[k]) for k in ks) < 900:
        for k in ks: parts.setdefault((name, 98, 98), []).extend(parts.pop(k))

bin_, bv, ac, meshes, nodes, names = bytearray(), [], [], [], [], sorted({k[0] for k in parts})
def put(a, target, typ, comp, box=False):
    while len(bin_) % 4: bin_.append(0)
    bv.append(dict(buffer=0, byteOffset=len(bin_), byteLength=a.nbytes, target=target)); bin_.extend(a.tobytes()); d = dict(bufferView=len(bv) - 1, componentType=comp, count=len(a) if a.ndim > 1 else a.size, type=typ)
    if box: d["min"], d["max"] = a.min(0).tolist(), a.max(0).tolist()
    ac.append(d); return len(ac) - 1
total = 0
for (name, cx, cz), L in sorted(parts.items()):
    o = np.cumsum([0] + [len(x[0]) for x in L]); v, nn, uv, ul = (np.concatenate([x[j] for x in L]).astype("<f4") for j in range(4)); t = np.concatenate([x[4] + s for x, s in zip(L, o)]).astype("<u4").reshape(-1); total += len(t) // 3
    meshes.append(dict(name=f"{name}_{cx}_{cz}", primitives=[dict(attributes=dict(POSITION=put(v, 34962, "VEC3", 5126, True), NORMAL=put(nn, 34962, "VEC3", 5126), TEXCOORD_0=put(uv, 34962, "VEC2", 5126), TEXCOORD_1=put(ul, 34962, "VEC2", 5126)), indices=put(t, 34963, "SCALAR", 5125), material=names.index(name))]))
    nodes.append(dict(name=meshes[-1]["name"], mesh=len(meshes) - 1))
j = json.dumps(dict(asset=dict(version="2.0", generator="ValTrainer import_map.py"), scene=0, scenes=[dict(nodes=list(range(len(nodes))))], nodes=nodes, meshes=meshes, materials=[dict(name=x) for x in names], accessors=ac, bufferViews=bv, buffers=[dict(byteLength=len(bin_))]), separators=(",", ":")).encode(); j += b" " * (-len(j) % 4)
while len(bin_) % 4: bin_.append(0)
open(os.path.join(OUT, KEY + ".glb"), "wb").write(struct.pack("<III", 0x46546C67, 2, 28 + len(j) + len(bin_)) + struct.pack("<II", len(j), 0x4E4F534A) + j + struct.pack("<II", len(bin_), 0x004E4942) + bytes(bin_))
print(f"mesh: {total} triangles, {len(meshes)} pieces, {len(names)} materials, {len(bin_) / 1e6:.1f} MB, farthest point {max(float(np.linalg.norm(x[0], axis=1).max()) for L in parts.values() for x in L):.0f} m away")

# ------------------------------------------------------------------ pictures
IMPORT = """[remap]

importer="texture"
type="CompressedTexture2D"

[deps]

source_file="res://assets/maps/{file}"

[params]

compress/mode=2
compress/high_quality={hq}
compress/lossy_quality=0.7
compress/hdr_compression=1
compress/normal_map={normal}
compress/channel_pack=0
mipmaps/generate=true
mipmaps/limit={limit}
roughness/mode=0
roughness/src_normal=""
process/fix_alpha_border={fix}
process/premult_alpha=false
process/normal_map_invert_y=false
process/hdr_as_srgb=false
process/hdr_clamp_exposure=false
process/size_limit={size}
detect_3d/compress_to=0
"""
files, size = {}, 0
# Relief pictures are most of the download: full size only for what you stand on or walk along.
LARGE = ("setts", "slabs", "herring", "brick", "limestone", "blocks", "plaster", "planks", "boards", "oak", "stone", "sand", "mudbrick", "terratiles", "boxsteel", "clapboard", "snow_")
names_here = {}
def picture(tex, role):
    global size
    im = g["images"][g["textures"][tex]["source"]]; v = views[im["bufferView"]]; raw = blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
    file = im["name"] + (".png" if im["mimeType"].endswith("png") else ".jpg")
    if im["name"] in names_here: return names_here[im["name"]]
    same = os.path.join(SHARED, file)
    own = role == "light" or im["name"].startswith("signs") or os.path.exists(same) and open(same, "rb").read() != raw
    if own and role != "light" and not im["name"].startswith("signs"): print("  not the shared picture of that name:", file)
    file = names_here[im["name"]] = (KEY if own else "shared") + "/" + file
    if file not in files:
        files[file] = role; size += len(raw); open(os.path.join(ROOT, "assets", "maps", file), "wb").write(raw)
        old = os.path.join(ROOT, "assets", "maps", file + ".import")
        most = 0 if role == "light" else 512 if role == "shade" or role == "normal" and not im["name"].startswith(LARGE) else 1024
        text = IMPORT.format(file=file, hq="true" if role == "light" else "false", normal=1 if role == "normal" else 2, limit=2 if role == "light" else -1, fix="false" if role == "light" else "true", size=most)
        if os.path.exists(old): text = re.sub(r"process/size_limit=\d+", f"process/size_limit={most}", open(old, encoding="utf-8").read())      # keeps what Godot filled in (uid, paths)
        open(old, "w", encoding="utf-8", newline="\n").write(text)
    return file
rows = []
num = lambda v: f"{round(float(v), 4):g}f"
for m in mats:
    if m["name"] not in names: continue
    p = m.get("pbrMetallicRoughness", {}); tex = lambda d, role: f'"{picture(d["index"], role)}"' if d else "null"
    col = [c * k for c, k in zip(p.get("baseColorFactor", [1, 1, 1, 1]), RECOLOUR.get(m["name"], (1, 1, 1)))]; em = m.get("emissiveFactor", [0, 0, 0])
    rows.append(f'            new("{m["name"]}", {tex(p.get("baseColorTexture"), "colour")}, {tex(m.get("normalTexture"), "normal")}, {tex(p.get("metallicRoughnessTexture"), "shade")}, new Vector3({", ".join(num(c) for c in col[:3])}), {num(p.get("roughnessFactor", 1))}, {num(p.get("metallicFactor", 1))}, new Vector3({", ".join(num(c) for c in em)}), {num(m.get("alphaCutoff", .5) if m.get("alphaMode") == "MASK" else 0)}),')
ex = g["extras"]; lm = ex["lightmap"]; lk = ex["look"]; light = picture(lm["texture"], "light")
assert lm["encoding"] == "sqrt"
print(f"pictures: {len(files)}, {size / 1e6:.1f} MB")

# ------------------------------------------------------------------ collision
b = json.load(open(os.path.join(SRC, "maps", KEY, KEY + ".boxes.json"), encoding="utf-8"))
boxes = [(np.array(x["min"], float), np.array(x["max"], float), x["type"], x["material"], x["part"], x.get("only", "")) for x in b["boxes"]]
def small(x): return x[2] == "Floor" and x[3] == "Solid" and not x[5] and max(x[1][0] - x[0][0], x[1][2] - x[0][2]) <= 0.75
fine, rest = [x for x in boxes if small(x)], [x for x in boxes if not small(x)]
# join the thin steps: paint them on an eighth-metre grid at rounded heights, then cover equal heights with as few rectangles as possible
q = 0.125; grid = {}
for lo, hi, *_ in fine:
    h = round(round(hi[1] / COARSE) * COARSE, 3)
    for ix in range(round(lo[0] / q), round(hi[0] / q)):
        for iz in range(round(lo[2] / q), round(hi[2] / q)): grid[ix, iz] = max(h, grid.get((ix, iz), -99))
joined = []
while grid:
    (x0, z0), h = min(grid.items(), key=lambda kv: (kv[0][1], kv[0][0])); x1 = x0
    while grid.get((x1 + 1, z0)) == h: x1 += 1
    z1 = z0
    while all(grid.get((x, z1 + 1)) == h for x in range(x0, x1 + 1)): z1 += 1
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1): del grid[x, z]
    joined.append((np.array([x0 * q, fine[0][0][1], z0 * q]), np.array([(x1 + 1) * q, h, (z1 + 1) * q]), "Floor", "Solid", "garden", ""))
# walls come in slices: slices of the same kind that line up exactly become one box again (the shape stays the same)
def join(L):
    while True:
        before = len(L)
        for ax in range(3):
            o = [i for i in range(3) if i != ax]; rows_ = {}
            for x in L: rows_.setdefault((x[2], x[3], x[5], *(round(float(x[e][i]), 3) for i in o for e in (0, 1))), []).append(x)
            L = []
            for g_ in rows_.values():
                g_.sort(key=lambda x: x[0][ax]); cur = None
                for x in g_:
                    if cur is not None and x[0][ax] <= cur[1][ax] + 1e-3: cur[1][ax] = max(cur[1][ax], x[1][ax])
                    else: cur = (x[0].copy(), x[1].copy(), *x[2:]); L.append(cur)
        if len(L) == before: return L
rest = join(rest)
print(f"collision: {len(boxes)} boxes -> {len(rest) + len(joined)} ({len(fine)} thin steps joined to {len(joined)})")
c3 = lambda v: ", ".join(num(c) for c in v - org)
out = []
for lo, hi, ty, ma, pa, only in rest + joined:
    # plain house walls keep the look's own material rule (plaster = stone); everything the map marks itself keeps its mark
    if ty in ("Floor", "Elevated") and ma == "Wood" and hi[1] - lo[1] > 1: ma = "Stone"      # a plank floor on a masonry block: from the side you see the wall
    mark = "" if ma == "Solid" else f", WallMat.{ma}"
    if only: mark = f"{mark}, stops: BoxFor.{dict(player='Body', shot='Shot')[only]}"
    out.append(f"            B({c3(lo)}, {c3(hi)}, Surf.{ty}{mark}),")
v3 = lambda v: "new Vector3(" + c3(np.array(v, float)) + ")"
ropes = "".join(f'\n            new Rope("{r["name"]}", {v3(r["at"])}, {num(r["top"] - org[1])}, {v3(r["off"])}),' for r in b.get("ropes", ()))
if ropes: ropes = f"\n        Ropes = new[]\n        {{{ropes}\n        }},"
code = f"""// Generated by tools/maps/import_map.py from the map's own project. Don't edit by hand.
using Godot;
using ValTrainer.Game;
using ValTrainer.World;

namespace ValTrainer.Maps;

public static partial class BakedMaps
{{
    public static readonly BakedMap {KEY.capitalize()} = new()
    {{
        Key = "{KEY}", Light = "{light}", LightRange = {num(lm["range"])},
        Sun = new Vector3({", ".join(num(c) for c in lk["sun"])}), SunPower = {num(lm["sun"])}, SunColor = new Vector3({", ".join(num(c) for c in lk["sunColor"])}),
        Fog = new Vector3({", ".join(num(c) for c in lk["fog"])}), FogDensity = {round(float(lk["fogDensity"]), 5):g}f,{FAR}
        Materials = new BakedMaterial[]
        {{
{chr(10).join(rows)}
        }},
        Boxes = new[]
        {{
{chr(10).join(out)}
        }},{ropes}
    }};
}}
"""
p = os.path.join(ROOT, "src", "Maps", "Baked"); os.makedirs(p, exist_ok=True); open(os.path.join(p, KEY.capitalize() + ".cs"), "w", encoding="utf-8", newline="\n").write(code)
d = b.get("drill", {}); at = lambda x: "V(" + ", ".join(num(c) for c in np.array(x["at"], float) - org) + ")"
print("start", at(d["start"]), " choke", at(d["choke"]))
for k, x in d["enemies"].items(): print(f'            E("{k}", {at(x)[2:-1]}{", Stance.Crouch" if x.get("crouch") else ""}),')
print("plants", ", ".join(map(at, d["plants"]))); print("retake", ", ".join(map(at, d["retake"]))); print("smokes", {k: at(x) for k, x in d["smokes"].items()})
