# v037 사용자 블렌더 모델(함선 EN03~05 · 소총 AKM·K-44) → Unity 런타임 JSON
#  좌표: 블렌더(앞 -Y, 위 Z) → Unity(앞 +Z, 위 Y): (x, y, z) → (-x, z, -y). 손잡이 방향이 바뀌어 삼각형 순서를 뒤집음
#  꼭짓점은 면마다 나눔(납작 음영) · UV는 박스 투영(미터, 런타임에서 텍스처 크기로 나눔)
#  재질: 이름 키워드 → kind (함선: Hull.Skin 이름 / glowBlue·glowOrange·dark, 총: metal·poly·gold·lens·glow·dark), col = 바탕색(sRGB)
#  실행: 블렌더 파이썬에서 exec(open(r"...\ArtSource\Blend\blend_export.py", encoding="utf-8").read())
import bpy, json, os
from mathutils import Vector
ROOT = r"C:\Users\sabre\Desktop\Project_D\Project_N"
BL = os.path.join(ROOT, "ArtSource", "Blend")
RES = os.path.join(ROOT, "Assets", "Resources")

SHIPS = {"EN03": 1.56, "EN04": 1.5, "EN05": 2.6}   # 배율: v046 두 배 (EN03 ~12m · EN04 ~11.8m · EN05 ~32m), 예전 0.78 · 0.75 · 1.3
GUNS = {
    "AKM": dict(out="WP06_akm_v2", length=0.75, grip="AK_Pistol_Grip", bore="AK_Muzzle_DeepBore", eject="AK_Bolt_Carrier"),
    "K-44": dict(out="WP01_k44", length=0.66, grip="Pistol_Grip_White", bore="Muzzle_Bore_Cavity", eject="EjectionPort_Recess"),
}
SHIP_KIND = [("Glow_Cyan", "glowBlue"), ("Glow_Blue", "glowBlue"), ("Glow", "glowOrange"), ("Cavity", "dark"), ("Bore", "dark"),
             ("Hull_Main", "ExtArmor"), ("Armor_White", "ExtArmor"), ("Hull_Dark", "Manifold"), ("Frame_Slate", "Bolted"),
             ("Faction", "Bolted"), ("Cryo_Tank", "IntBulkhead"), ("Polymer", "Manifold"), ("Steel", "Bolted"),
             ("IceBlue", "Bolted"), ("Grey", "Bolted"), ("Gray", "Bolted")]
GUN_KIND = [("Cavity", "dark"), ("Bore", "dark"), ("SightOrange", "glow"), ("Lens", "lens"), ("Gold", "gold"), ("Polymer", "poly")]

def kind_of(name, table, default):
    for k, v in table:
        if k in name: return v
    return default

def srgb(c):
    return [round(1.055 * (x ** (1 / 2.4)) - 0.055 if x > 0.0031308 else 12.92 * x, 4) for x in c]

def mat_info(m, table, default):
    col, emi = [0.8, 0.8, 0.8], 0.0
    if m is not None and m.use_nodes:
        p = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if p is not None:
            col = list(p.inputs["Base Color"].default_value)[:3]
            ec = p.inputs.get("Emission Color"); es = p.inputs.get("Emission Strength")
            if ec is not None and es is not None and max(ec.default_value[:3]) > 0.01: emi = round(es.default_value, 3)
    elif m is not None:
        col = list(m.diffuse_color)[:3]
    nm = m.name if m is not None else "Material"
    return {"name": nm, "kind": kind_of(nm, table, default), "col": srgb(col), "emi": emi}

def U(p): return Vector((-p.x, p.z, -p.y))

def tris_of(ob):
    """오브젝트 → [(재질 이름, [(Unity 위치, Unity 법선)×3], 면 법선)]"""
    me = ob.data
    me.calc_loop_triangles()
    mw = ob.matrix_world; nm3 = mw.to_3x3().inverted().transposed()
    cn = me.corner_normals if hasattr(me, "corner_normals") else None
    out = []
    for tri in me.loop_triangles:
        poly = me.polygons[tri.polygon_index]
        mat = me.materials[poly.material_index] if len(me.materials) > poly.material_index and me.materials else None
        fn = U((nm3 @ poly.normal).normalized())
        pts = []
        for li in tri.loops:
            v = U(mw @ me.vertices[me.loops[li].vertex_index].co)
            n = (cn[li].vector if (cn is not None and poly.use_smooth) else poly.normal)
            pts.append((v, U((nm3 @ n).normalized())))
        out.append((mat, pts, fn))
    return out

def box_uv(p, fn):
    ax, ay, az = abs(fn.x), abs(fn.y), abs(fn.z)
    if ax >= ay and ax >= az: return (p.z * (1 if fn.x > 0 else -1), p.y)
    if ay >= az: return (p.z, p.x * (1 if fn.y > 0 else -1))
    return (p.x * (-1 if fn.z > 0 else 1), p.y)

def pack(tris, xf, mats, table, default):
    """삼각형 묶음 → {v,n,uv,subs}. xf = Unity 좌표 변환 (배율·원점)"""
    V, N, UV, subs = [], [], [], {}
    for mat, pts, fn in tris:
        key = mat.name if mat is not None else "Material"
        if key not in mats: mats[key] = (len(mats), mat_info(mat, table, default))
        base = len(V) // 3
        for v, n in pts:
            q = xf(v)
            V += [round(q.x, 4), round(q.y, 4), round(q.z, 4)]
            N += [round(n.x, 3), round(n.y, 3), round(n.z, 3)]
            u = box_uv(q, fn)
            UV += [round(u[0], 4), round(u[1], 4)]
        subs.setdefault(mats[key][0], []).extend([base, base + 2, base + 1])
    return {"v": V, "n": N, "uv": UV, "subs": [{"m": k, "t": t} for k, t in subs.items()]}

def meshes():
    return [o for o in bpy.data.objects if o.type == "MESH" and o.visible_get() and len(o.data.polygons) > 0]

def bounds(pts):
    a = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    b = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return a, b

def mats_list(mats): return [info for _, info in sorted(mats.values(), key=lambda x: x[0])]

def export_ship(code, s):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(BL, code + ".blend"))
    obs = meshes()
    allt = {o.name: tris_of(o) for o in obs}
    a, b = bounds([p for t in allt.values() for _, pts, _ in t for p, _ in pts])
    c = (a + b) * 0.5
    mats, parts = {}, []
    for o in obs:
        t = allt[o.name]
        pa, pb = bounds([p for _, pts, _ in t for p, _ in pts])
        pc = (pa + pb) * 0.5
        d = pack(t, lambda v, pc=pc: (v - pc) * s, mats, SHIP_KIND, "ExtArmor")
        q = (pc - c) * s
        d["name"] = o.name; d["pos"] = [round(q.x, 4), round(q.y, 4), round(q.z, 4)]
        parts.append(d)
    os.makedirs(os.path.join(RES, "Ships"), exist_ok=True)
    path = os.path.join(RES, "Ships", code + ".json")
    sz = (b - a) * s
    json.dump({"size": [round(sz.x, 3), round(sz.y, 3), round(sz.z, 3)], "mats": mats_list(mats), "parts": parts},
              open(path, "w", encoding="utf-8"), separators=(",", ":"))
    return code, len(parts), [round(x, 2) for x in sz], os.path.getsize(path)

def export_gun(name, cfg):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(BL, name + ".blend"))
    obs = meshes()
    allt = {o.name: tris_of(o) for o in obs}
    a, b = bounds([p for t in allt.values() for _, pts, _ in t for p, _ in pts])
    s = cfg["length"] / (b.z - a.z)
    ba, bb = bounds([p for _, pts, _ in allt[cfg["bore"]] for p, _ in pts])
    axis_y = (ba.y + bb.y) * 0.5
    org = Vector((0.0, axis_y, a.z))
    xf = lambda v: (v - org) * s
    ismag = lambda n: "Magazine" in n or "Mag_Rib" in n
    mats = {}
    body = pack([t for o in obs if not ismag(o.name) for t in allt[o.name]], xf, mats, GUN_KIND, "metal")
    mag = pack([t for o in obs if ismag(o.name) for t in allt[o.name]], xf, mats, GUN_KIND, "metal")
    P = lambda o: [xf(p) for _, pts, _ in allt[o] for p, _ in pts]
    mb = P(next(o.name for o in obs if "Magazine_Body" in o.name))
    top = max(p.y for p in mb)
    mp = sum((p for p in mb if p.y > top - 0.004), Vector()) / len([p for p in mb if p.y > top - 0.004])
    fp = P(next(o.name for o in obs if "Magazine_Floorplate" in o.name))
    fa, fb = bounds(fp)
    md = (((fa + fb) * 0.5) - mp).normalized()
    gp = P(cfg["grip"]); gt = max(p.y for p in gp)
    gsel = [p for p in gp if p.y > gt - 0.006]
    grip = sum(gsel, Vector()) / len(gsel); grip.x = 0.0
    ea, eb = bounds(P(cfg["eject"]))
    ej = (ea + eb) * 0.5; ej.x = max(abs(ea.x), abs(eb.x))
    R = lambda v: [round(v.x, 4), round(v.y, 4), round(v.z, 4)]
    d = {"scale": round(s, 4), "muzzle": [0.0, 0.0, round(cfg["length"], 4)], "mp": R(mp), "md": R(md), "grip": R(grip), "ej": R(ej),
         "mats": mats_list(mats), "body": body, "mag": mag}
    path = os.path.join(RES, "Weapons", cfg["out"] + ".json")
    json.dump(d, open(path, "w", encoding="utf-8"), separators=(",", ":"))
    return name, d["scale"], d["mp"], d["md"], d["grip"], d["ej"], [m["name"] + ":" + m["kind"] for m in d["mats"]], os.path.getsize(path)

RESULT = [export_ship(k, v) for k, v in SHIPS.items()] + [export_gun(k, v) for k, v in GUNS.items()]
for r in RESULT: print(r)
