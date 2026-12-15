"""
PROJECT_N — PLAYER FLAGSHIP: 'EXODUS' MODULAR MOTHERSHIP (REBUILT PROPORTIONS)
==============================================================================
Orbital Deployment & He-3 Logistics Carrier — High-Detail Hard-Surface 3D Generator
(Blender 3.6 ~ 4.x | Python / bmesh / numpy)

Precision-rebuilt against the cropped Top & Side Profile Blueprints and viewport checks:
  - Overall Dimensions: ~34.0 m (L) x 12.2 m (W) x 8.8 m (H)
    (Sleek 2.8:1 Length:Width dorsal ratio & muscular 5.3m hull height volume;
     ~26% longer than EN06 Battlecruiser; Bow -> -Y, Stern -> +Y, Up -> +Z)
  - 1. SLEEK, LONG & NARROW BOW + STEPPED SIDE CHEEKS + REAL VERTICAL VOLUME:
       Narrow central armored fuselage (half_w 1.45 -> 3.05m) with full 4.3m vertical
       volume (Z = 0.95..5.25m), high angled nose chin (Z = 2.0..4.0m), and lower stepped
       angular cheek armor flaring smoothly into the side He-3 cargo bays.
  - 2. TALLER, CHUNKY 3x2 WHITE HEXAGONAL He-3 CARGO PODS:
       12 flat-top horizontal 6-sided white thermal pods scaled to fill the full side hull
       volume (Z = 1.05..4.95m) snugly inside X-braced cages flush with the hull flank.
  - 3. EMPTY OPEN THROUGH-HULL STATION WELL (DOCKED STATION REMOVED):
       Clean stepped-down midship well deck (Z = 2.55..4.90m), octagonal open pit, and
       angled ventral arch frame (Z = 0.0..2.55m) with central open cutout.
  - 4. COMPACT LOW-PROFILE BRIDGE & SOLID STERN TRANSOM (ZERO FLOATING PARTS):
       Muscular aft hull with bold side reactor sponsons, compact bridge (Z = 5.3..7.35m),
       and a solid continuous aft transom (X = +/-3.4m) directly bridging all 4 enlarged
       octagonal prismatic engines (flush deck height Z = 4.20 Upper / 1.88 Lower, 5.0m
       armored housings + 1.9m dark hollow octagonal nozzles with recessed blue ion rings).

Usage:
  1. Open Blender -> Scripting workspace -> Open or paste this script -> Run Script (Alt+P)
  2. Switch Viewport Shading to 'Material Preview' (Z -> Material Preview) or 'Rendered'.
"""

import math
import os
import tempfile
import bpy
import bmesh
import numpy as np
from mathutils import Euler, Vector

# ==============================================================================
# USER CONFIGURATION
# ==============================================================================
COLLECTION_NAME = "EXODUS_Modular_Mothership"
CLEAR_EXISTING = True        # Only removes previous 'EXODUS_Modular_Mothership' collection
TEX_SIZE = 2048              # 2048px industrial carrier PBR atlas (packed into .blend)
SAVE_TEXTURES_DIR = ""       # Optional directory to also export PNG maps (empty = pack only)
ADD_STUDIO_LIGHTING = False  # Set True to add neutral 3-point lighting
EXPORT_GLB_PATH = ""         # Optional .glb export path (empty = skip)
NOSE_HATCH_DEPLOY_DEG = 90.0   # 0.0 = closed blunt bow | 90.0 = horizontal catapult ramp
CUTAWAY_ROOF_HIDE = False      # Set True to hide Bridge & Aft Roof plates for interior view


# ==============================================================================
# COLOR PALETTE (EXODUS Industrial Carrier & He-3 Logistics Specification)
# ==============================================================================
def hex_to_srgb(hex_str: str, alpha: float = 1.0):
    hex_str = hex_str.lstrip("#")
    return (
        int(hex_str[0:2], 16) / 255.0,
        int(hex_str[2:4], 16) / 255.0,
        int(hex_str[4:6], 16) / 255.0,
        alpha,
    )


def scale_rgb(col, factor: float):
    return (
        max(0.0, min(1.0, col[0] * factor)),
        max(0.0, min(1.0, col[1] * factor)),
        max(0.0, min(1.0, col[2] * factor)),
        col[3],
    )


C = {
    "hull_light":    hex_to_srgb("#AEB4BA"),
    "hull_light_hi": hex_to_srgb("#C4C9CE"),
    "hull_light_sh": hex_to_srgb("#8F969D"),
    "hull_seam":     hex_to_srgb("#4A5056"),
    "hull_mid":      hex_to_srgb("#7D848B"),
    "hull_mid_hi":   hex_to_srgb("#949BA2"),
    "hull_mid_sh":   hex_to_srgb("#636A71"),
    "hull_mid_seam": hex_to_srgb("#373D43"),
    "hull_dark":     hex_to_srgb("#4B5158"),
    "hull_dark_hi":  hex_to_srgb("#5F666E"),
    "hull_dark_sh":  hex_to_srgb("#363B41"),
    "hull_dk_seam":  hex_to_srgb("#202429"),
    "nozzle_metal":  hex_to_srgb("#575E66"),
    "nozzle_hi":     hex_to_srgb("#6E7680"),
    "nozzle_sh":     hex_to_srgb("#3B4148"),
    "cavity":        hex_to_srgb("#1B1F24"),
    "cargo_white":   hex_to_srgb("#E4E8EC"),
    "cargo_hi":      hex_to_srgb("#F4F7FA"),
    "cargo_sh":      hex_to_srgb("#C4CBD2"),
    "cargo_seam":    hex_to_srgb("#7A828B"),
    "stencil_dark":  hex_to_srgb("#3B4249"),
    "copper":        hex_to_srgb("#9E6D40"),
    "amber_glow":    hex_to_srgb("#FFA32E"),
    "amber_hot":     hex_to_srgb("#FFD27D"),
    "blue_glow":     hex_to_srgb("#4EB8FF"),
    "blue_hot":      hex_to_srgb("#A8E4FF"),
}


# ==============================================================================
# 2048x2048 PACKED PBR UV ATLAS (ALBEDO / EMISSION / ROUGHNESS / METALLIC / BUMP)
# ==============================================================================
UV_PATCH = {
    "hull_light":    (0.01, 0.49, 0.51, 0.99),  # Top-left: light-grey plated armor
    "hull_mid":      (0.51, 0.99, 0.51, 0.99),  # Top-right: medium-grey flank/structural armor
    "hull_dark":     (0.01, 0.49, 0.26, 0.49),  # Mid-left: dark gunmetal underbelly/trusses
    "cargo_white":   (0.51, 0.99, 0.26, 0.49),  # Mid-right: white He-3 thermal cargo plating
    "nozzle_metal":  (0.01, 0.34, 0.01, 0.24),  # Bot-left: ribbed octagonal engine metal
    "louver_vent":   (0.36, 0.64, 0.01, 0.24),  # Bot-mid: dark recessed industrial louvers
    "cavity_dark":   (0.66, 0.77, 0.01, 0.24),  # Bot-right-1: deep cavity / dark armored glass
    "copper":        (0.79, 0.89, 0.01, 0.24),  # Bot-right-2: copper/bronze conduits
    "amber_core":    (0.91, 0.99, 0.13, 0.24),  # Far bot-right top: stern port / alignment amber
    "thruster_blue": (0.91, 0.99, 0.01, 0.11),  # Far bot-right bot: recessed nozzle ion glow
}


def generate_exodus_atlas_arrays(size: int = 2048):
    """Generates 5 aligned 2048x2048 PBR maps for industrial hard-surface hull detail."""
    rng = np.random.default_rng(2026)
    s = size
    t = max(1, s // 1024)

    alb = np.zeros((s, s, 4), dtype=np.float32); alb[:, :] = C["hull_light"]
    emi = np.zeros((s, s, 4), dtype=np.float32); emi[:, :, 3] = 1.0
    rgh = np.ones((s, s, 4), dtype=np.float32);  rgh[:, :, :3] = 0.50
    met = np.zeros((s, s, 4), dtype=np.float32); met[:, :, :3] = 0.28; met[:, :, 3] = 1.0
    bmp = np.ones((s, s, 4), dtype=np.float32);  bmp[:, :, :3] = 0.55

    def px(u: float) -> int:
        return max(0, min(s, int(round(u * s))))

    def rect(arr, x0, x1, y0, y1, col):
        x0, x1 = max(0, min(s, int(x0))), max(0, min(s, int(x1)))
        y0, y1 = max(0, min(s, int(y0))), max(0, min(s, int(y1)))
        if x1 > x0 and y1 > y0:
            arr[y0:y1, x0:x1] = col

    def rect_scalar(arr, x0, x1, y0, y1, val: float):
        rect(arr, x0, x1, y0, y1, (val, val, val, 1.0))

    def draw_plate(
        x0, x1, y0, y1,
        base_col, hi_col, sh_col, seam_col,
        base_rgh=0.48, base_met=0.28,
        allow_subdetails=True, weathering=True,
    ):
        w, h = x1 - x0, y1 - y0
        if w < 6 * t or h < 6 * t:
            return
        tone = float(rng.uniform(0.93, 1.06))
        bc = scale_rgb(base_col, tone)
        hc = scale_rgb(hi_col, min(1.08, tone * 1.03))
        sc = scale_rgb(sh_col, tone * 0.97)
        pr = max(0.18, min(0.84, base_rgh + float(rng.uniform(-0.07, 0.08))))
        pm = max(0.05, min(0.92, base_met + float(rng.uniform(-0.05, 0.06))))
        ph = float(rng.uniform(0.51, 0.65))

        rect(alb, x0, x1, y0, y1, bc)
        rect_scalar(rgh, x0, x1, y0, y1, pr)
        rect_scalar(met, x0, x1, y0, y1, pm)
        rect_scalar(bmp, x0, x1, y0, y1, ph)

        if weathering and w >= 18 * t and h >= 18 * t:
            for _ in range(max(2, min(8, w // (20 * t)))):
                sx0 = int(rng.integers(x0 + 2 * t, max(x0 + 3 * t, x1 - 4 * t)))
                sw = int(rng.integers(1 * t, max(2 * t, min(5 * t, w // 6))))
                sy0 = int(rng.integers(y0 + 2 * t, max(y0 + 3 * t, y1 - 8 * t)))
                sh_len = int(rng.integers(max(4 * t, h // 4), max(6 * t, (h * 4) // 5)))
                sy1 = min(y1 - 2 * t, sy0 + sh_len)
                rect(alb, sx0, sx0 + sw, sy0, sy1, scale_rgb(bc, float(rng.uniform(0.93, 0.98))))
                rect_scalar(rgh, sx0, sx0 + sw, sy0, sy1, min(0.88, pr + 0.09))

        sw = t
        rect(alb, x0, x1, y0, y0 + sw, seam_col); rect(alb, x0, x1, y1 - sw, y1, seam_col)
        rect(alb, x0, x0 + sw, y0, y1, seam_col); rect(alb, x1 - sw, x1, y0, y1, seam_col)
        rect_scalar(bmp, x0, x1, y0, y0 + sw, 0.14); rect_scalar(bmp, x0, x1, y1 - sw, y1, 0.14)
        rect_scalar(bmp, x0, x0 + sw, y0, y1, 0.14); rect_scalar(bmp, x1 - sw, x1, y0, y1, 0.14)
        rect_scalar(rgh, x0, x1, y0, y0 + sw, 0.80); rect_scalar(rgh, x0, x1, y1 - sw, y1, 0.80)
        rect_scalar(rgh, x0, x0 + sw, y0, y1, 0.80); rect_scalar(rgh, x1 - sw, x1, y0, y1, 0.80)

        rect(alb, x0 + t, x1 - t, y1 - 2 * t, y1 - t, hc)
        rect(alb, x0 + t, x0 + 2 * t, y0 + t, y1 - t, hc)
        rect(alb, x0 + t, x1 - t, y0 + t, y0 + 2 * t, sc)
        rect(alb, x1 - 2 * t, x1 - t, y0 + t, y1 - t, sc)

        if allow_subdetails and w >= 28 * t and h >= 28 * t:
            roll = float(rng.random())
            if roll < 0.30:
                hw = int(rng.uniform(0.28, 0.48) * w)
                hh = int(rng.uniform(0.26, 0.46) * h)
                hx0 = int(rng.integers(x0 + 5 * t, max(x0 + 6 * t, x1 - hw - 5 * t)))
                hy0 = int(rng.integers(y0 + 5 * t, max(y0 + 6 * t, y1 - hh - 5 * t)))
                rect(alb, hx0, hx0 + hw, hy0, hy0 + hh, scale_rgb(bc, 0.91))
                rect(alb, hx0, hx0 + hw, hy0, hy0 + t, seam_col)
                rect(alb, hx0, hx0 + hw, hy0 + hh - t, hy0 + hh, seam_col)
                rect(alb, hx0, hx0 + t, hy0, hy0 + hh, seam_col)
                rect(alb, hx0 + hw - t, hx0 + hw, hy0, hy0 + hh, seam_col)
                rect_scalar(bmp, hx0, hx0 + hw, hy0, hy0 + hh, ph - 0.13)
            elif roll < 0.42 and w >= 40 * t:
                lw = min(w - 14 * t, int(rng.uniform(0.30, 0.50) * w))
                lh = max(6 * t, min(12 * t, h // 5))
                lx0 = x0 + (w - lw) // 2
                ly0 = y0 + (h - lh) // 2
                rect(alb, lx0, lx0 + lw, ly0, ly0 + lh, scale_rgb(bc, 0.82))
                rect_scalar(bmp, lx0, lx0 + lw, ly0, ly0 + lh, 0.25)
                for ly in range(ly0 + 2 * t, ly0 + lh - t, 3 * t):
                    rect(alb, lx0 + t, lx0 + lw - t, ly, ly + t, seam_col)
                    rect_scalar(bmp, lx0 + t, lx0 + lw - t, ly, ly + t, 0.12)
            elif roll < 0.72:
                r_sz = max(1, t)
                for rx in (x0 + 4 * t, x1 - 4 * t - r_sz):
                    for ry in (y0 + 4 * t, y1 - 4 * t - r_sz):
                        rect(alb, rx, rx + r_sz, ry, ry + r_sz, seam_col)
                        rect_scalar(bmp, rx, rx + r_sz, ry, ry + r_sz, 0.28)

    def fill_plating(
        u0, u1, v0, v1, col_weights, row_bands,
        base_col, hi_col, sh_col, seam_col,
        base_rgh=0.48, base_met=0.28, allow_subdetails=True, weathering=True,
    ):
        xs, xe = px(u0), px(u1)
        ys, ye = px(v0), px(v1)
        tw, th = xe - xs, ye - ys
        w_sum = sum(col_weights)
        x_edges = [xs]
        acc = 0.0
        for cw in col_weights[:-1]:
            acc += cw / w_sum
            x_edges.append(xs + int(round(acc * tw)))
        x_edges.append(xe)

        for ci in range(len(x_edges) - 1):
            cx0, cx1 = x_edges[ci], x_edges[ci + 1]
            n_rows = row_bands[ci % len(row_bands)]
            rw_list = [float(rng.uniform(0.65, 1.50)) for _ in range(n_rows)]
            rw_sum = sum(rw_list)
            y_edges = [ys]
            y_acc = 0.0
            for rw in rw_list[:-1]:
                y_acc += rw / rw_sum
                y_edges.append(ys + int(round(y_acc * th)))
            y_edges.append(ye)
            for ri in range(len(y_edges) - 1):
                cy0, cy1 = y_edges[ri], y_edges[ri + 1]
                draw_plate(cx0, cx1, cy0, cy1, base_col, hi_col, sh_col, seam_col,
                           base_rgh, base_met, allow_subdetails, weathering)

    fill_plating(
        0.00, 0.50, 0.50, 1.00,
        col_weights=[1.1, 0.85, 1.3, 0.95, 1.2, 1.0, 0.9, 1.15],
        row_bands=[7, 9, 6, 8, 7, 9, 6, 8],
        base_col=C["hull_light"], hi_col=C["hull_light_hi"],
        sh_col=C["hull_light_sh"], seam_col=C["hull_seam"],
        base_rgh=0.48, base_met=0.26,
    )
    fill_plating(
        0.50, 1.00, 0.50, 1.00,
        col_weights=[1.0, 1.25, 0.9, 1.15, 0.85, 1.2, 1.0],
        row_bands=[8, 6, 9, 7, 8, 6, 7],
        base_col=C["hull_mid"], hi_col=C["hull_mid_hi"],
        sh_col=C["hull_mid_sh"], seam_col=C["hull_mid_seam"],
        base_rgh=0.50, base_met=0.34,
    )
    fill_plating(
        0.00, 0.50, 0.25, 0.50,
        col_weights=[1.0, 1.2, 0.9, 1.1, 1.3, 0.95],
        row_bands=[5, 6, 4, 6, 5, 4],
        base_col=C["hull_dark"], hi_col=C["hull_dark_hi"],
        sh_col=C["hull_dark_sh"], seam_col=C["hull_dk_seam"],
        base_rgh=0.46, base_met=0.52,
    )
    fill_plating(
        0.50, 1.00, 0.25, 0.50,
        col_weights=[1.0, 1.0, 1.0, 1.0],
        row_bands=[3, 3, 3, 3],
        base_col=C["cargo_white"], hi_col=C["cargo_hi"],
        sh_col=C["cargo_sh"], seam_col=C["cargo_seam"],
        base_rgh=0.36, base_met=0.14, allow_subdetails=False, weathering=True,
    )
    for ci in range(4):
        bx0 = px(0.50 + ci * 0.125)
        for ri in range(3):
            by0 = px(0.25 + ri * (0.25 / 3.0))
            rect(alb, bx0 + 16 * t, bx0 + 54 * t, by0 + 18 * t, by0 + 24 * t, C["stencil_dark"])
            rect(alb, bx0 + 16 * t, bx0 + 38 * t, by0 + 28 * t, by0 + 32 * t, C["cargo_seam"])
            rect(alb, bx0 + 84 * t, bx0 + 98 * t, by0 + 18 * t, by0 + 32 * t, C["stencil_dark"])
            rect_scalar(bmp, bx0 + 16 * t, bx0 + 54 * t, by0 + 18 * t, by0 + 24 * t, 0.45)

    nx0, nx1, ny0, ny1 = px(0.00), px(0.35), px(0.00), px(0.25)
    rect(alb, nx0, nx1, ny0, ny1, C["nozzle_metal"])
    rect_scalar(rgh, nx0, nx1, ny0, ny1, 0.38)
    rect_scalar(met, nx0, nx1, ny0, ny1, 0.72)
    rect_scalar(bmp, nx0, nx1, ny0, ny1, 0.54)
    for rx in range(nx0 + 6 * t, nx1 - 6 * t, 14 * t):
        rect(alb, rx, rx + 3 * t, ny0, ny1, C["nozzle_hi"])
        rect(alb, rx + 3 * t, rx + 5 * t, ny0, ny1, C["nozzle_sh"])
        rect_scalar(bmp, rx, rx + 3 * t, ny0, ny1, 0.72)
        rect_scalar(bmp, rx + 3 * t, rx + 5 * t, ny0, ny1, 0.26)
    for ry in range(ny0 + 32 * t, ny1 - 16 * t, 48 * t):
        rect(alb, nx0, nx1, ry, ry + 2 * t, C["hull_dk_seam"])
        rect_scalar(bmp, nx0, nx1, ry, ry + 2 * t, 0.16)

    lx0, lx1, ly0, ly1 = px(0.35), px(0.65), px(0.00), px(0.25)
    rect(alb, lx0, lx1, ly0, ly1, C["cavity"])
    rect_scalar(rgh, lx0, lx1, ly0, ly1, 0.56)
    rect_scalar(met, lx0, lx1, ly0, ly1, 0.62)
    rect_scalar(bmp, lx0, lx1, ly0, ly1, 0.18)
    for ly in range(ly0 + 4 * t, ly1 - 4 * t, 9 * t):
        rect(alb, lx0 + 4 * t, lx1 - 4 * t, ly, ly + 3 * t, C["hull_dark_hi"])
        rect(alb, lx0 + 4 * t, lx1 - 4 * t, ly + 3 * t, ly + 5 * t, C["hull_dark_sh"])
        rect_scalar(bmp, lx0 + 4 * t, lx1 - 4 * t, ly, ly + 3 * t, 0.68)
        rect_scalar(bmp, lx0 + 4 * t, lx1 - 4 * t, ly + 3 * t, ly + 5 * t, 0.12)

    cx0, cx1, cy0, cy1 = px(0.65), px(0.78), px(0.00), px(0.25)
    rect(alb, cx0, cx1, cy0, cy1, C["cavity"])
    rect_scalar(rgh, cx0, cx1, cy0, cy1, 0.18)
    rect_scalar(met, cx0, cx1, cy0, cy1, 0.45)
    rect_scalar(bmp, cx0, cx1, cy0, cy1, 0.35)

    px0, px1, py0, py1 = px(0.78), px(0.90), px(0.00), px(0.25)
    rect(alb, px0, px1, py0, py1, C["copper"])
    rect_scalar(rgh, px0, px1, py0, py1, 0.34)
    rect_scalar(met, px0, px1, py0, py1, 0.80)
    rect_scalar(bmp, px0, px1, py0, py1, 0.58)

    gx0, gx1, gy0, gy1 = px(0.90), px(1.00), px(0.12), px(0.25)
    rect(alb, gx0, gx1, gy0, gy1, C["amber_hot"])
    rect(emi, gx0, gx1, gy0, gy1, C["amber_glow"])
    rect_scalar(rgh, gx0, gx1, gy0, gy1, 0.22)
    rect_scalar(met, gx0, gx1, gy0, gy1, 0.05)

    bx0, bx1, by0, by1 = px(0.90), px(1.00), px(0.00), px(0.12)
    rect(alb, bx0, bx1, by0, by1, C["blue_hot"])
    rect(emi, bx0, bx1, by0, by1, C["blue_glow"])
    rect_scalar(rgh, bx0, bx1, by0, by1, 0.20)
    rect_scalar(met, bx0, bx1, by0, by1, 0.05)

    return alb, emi, rgh, met, bmp


def pack_rgba_image(name: str, rgba_arr: np.ndarray, colorspace: str = "sRGB"):
    h, w, _ = rgba_arr.shape
    img = bpy.data.images.get(name)
    if img is not None:
        bpy.data.images.remove(img)
    img = bpy.data.images.new(name=name, width=w, height=h, alpha=True, float_buffer=False)
    img.pixels.foreach_set(np.ascontiguousarray(rgba_arr, dtype=np.float32).ravel())
    img.update()

    if SAVE_TEXTURES_DIR:
        os.makedirs(SAVE_TEXTURES_DIR, exist_ok=True)
        out_path = os.path.join(SAVE_TEXTURES_DIR, f"{name}.png")
    else:
        out_path = os.path.join(tempfile.gettempdir(), f"{name}.png")

    img.filepath_raw = out_path
    img.file_format = "PNG"
    img.save()
    img.pack()
    img.colorspace_settings.name = colorspace
    img.update()

    if not SAVE_TEXTURES_DIR and os.path.exists(out_path):
        try:
            os.remove(out_path)
        except OSError:
            pass
    return img


def build_uv_atlas_material():
    alb, emi, rgh, met, bmp = generate_exodus_atlas_arrays(TEX_SIZE)
    img_alb = pack_rgba_image("EXODUS_Atlas_Albedo",    alb, "sRGB")
    img_emi = pack_rgba_image("EXODUS_Atlas_Emission",  emi, "sRGB")
    img_rgh = pack_rgba_image("EXODUS_Atlas_Roughness", rgh, "Non-Color")
    img_met = pack_rgba_image("EXODUS_Atlas_Metallic",  met, "Non-Color")
    img_bmp = pack_rgba_image("EXODUS_Atlas_Bump",      bmp, "Non-Color")

    mat_name = "MAT_EXODUS_Flagship_PBR"
    mat = bpy.data.materials.get(mat_name)
    if mat is None:
        mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial"); out.location = (640, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled"); bsdf.location = (300, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def add_tex(img, loc):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = img
        n.location = loc
        n.interpolation = "Linear"
        n.extension = "CLIP"
        return n

    n_alb = add_tex(img_alb, (-320,  340))
    n_met = add_tex(img_met, (-320,  100))
    n_rgh = add_tex(img_rgh, (-320, -140))
    n_emi = add_tex(img_emi, (-320, -380))
    n_bmp = add_tex(img_bmp, (-320, -620))

    bump = nt.nodes.new("ShaderNodeBump"); bump.location = (40, -560)
    bump.inputs["Strength"].default_value = 0.24
    bump.inputs["Distance"].default_value = 0.035

    nt.links.new(n_alb.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(n_met.outputs["Color"], bsdf.inputs["Metallic"])
    nt.links.new(n_rgh.outputs["Color"], bsdf.inputs["Roughness"])
    nt.links.new(n_bmp.outputs["Color"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    if "Emission Color" in bsdf.inputs:
        nt.links.new(n_emi.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 5.0
    elif "Emission" in bsdf.inputs:
        nt.links.new(n_emi.outputs["Color"], bsdf.inputs["Emission"])
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = 5.0

    return mat




def build_bridge_glass_material():
    mat_name = "MAT_EXODUS_BridgeGlass"
    mat = bpy.data.materials.get(mat_name)
    if mat is None:
        mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial"); out.location = (420, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled"); bsdf.location = (100, 0)
    bsdf.inputs["Base Color"].default_value = (0.06, 0.12, 0.16, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.08
    bsdf.inputs["Metallic"].default_value = 0.15
    if "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = 0.28
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    if hasattr(mat, "blend_method"):
        mat.blend_method = "BLEND"
    return mat


# ==============================================================================
# SCENE & BMESH HARD-SURFACE GEOMETRY HELPERS
# ==============================================================================
def get_or_create_collection(name: str, clear: bool = True):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(col)
    elif clear:
        for obj in list(col.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        for child in list(col.children):
            bpy.data.collections.remove(child)
    return col


def create_empty(name: str, location=(0.0, 0.0, 0.0), rotation=(0.0, 0.0, 0.0), parent=None, col=None):
    obj = bpy.data.objects.new(name, None)
    obj.empty_display_type = "PLAIN_AXES"
    obj.empty_display_size = 0.5
    obj.location = Vector(location)
    obj.rotation_euler = Euler(rotation, "XYZ")
    if col is not None:
        col.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def apply_box_uv_to_patch(bm, uv_patch, scale: float = 0.16, mirror_x: bool = True):
    uv_layer = bm.loops.layers.uv.verify()
    u0, u1, v0, v1 = uv_patch
    pad = 0.004
    u_min, u_max = u0 + pad, u1 - pad
    v_min, v_max = v0 + pad, v1 - pad
    du_p, dv_p = max(1e-4, u_max - u_min), max(1e-4, v_max - v_min)

    for face in bm.faces:
        n = face.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in face.loops:
            co = loop.vert.co
            vx = abs(co.x) if mirror_x else co.x
            if az >= ax and az >= ay:
                pu, pv = vx * scale, co.y * scale
            elif ax >= ay and ax >= az:
                pu, pv = co.y * scale, co.z * scale
            else:
                pu, pv = vx * scale, co.z * scale
            fu = pu - math.floor(pu)
            fv = pv - math.floor(pv)
            loop[uv_layer].uv = (u_min + fu * du_p, v_min + fv * dv_p)


def finalize_bmesh(
    name: str, bm, mat, col, parent=None,
    location=(0.0, 0.0, 0.0), rotation=(0.0, 0.0, 0.0),
    uv_patch=None, uv_scale: float = 0.16, mirror_x: bool = True,
):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if uv_patch is not None:
        apply_box_uv_to_patch(bm, uv_patch, scale=uv_scale, mirror_x=mirror_x)

    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    if len(mesh.polygons) > 0:
        mesh.polygons.foreach_set("use_smooth", [False] * len(mesh.polygons))
    mesh.update()

    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(location)
    obj.rotation_euler = Euler(rotation, "XYZ")
    if mat is not None:
        obj.data.materials.append(mat)
    if col is not None:
        col.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def make_box(
    name: str, size, location=(0.0, 0.0, 0.0), rotation=(0.0, 0.0, 0.0),
    uv_patch=UV_PATCH["hull_light"], uv_scale: float = 0.16,
    mat=None, col=None, parent=None, mirror_x: bool = True,
):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    for v in bm.verts:
        v.co.x *= sx
        v.co.y *= sy
        v.co.z *= sz
    return finalize_bmesh(
        name, bm, mat, col, parent=parent,
        location=location, rotation=rotation,
        uv_patch=uv_patch, uv_scale=uv_scale, mirror_x=mirror_x,
    )


def make_chamfered_y_loft(
    name: str, sections, x_center: float = 0.0,
    uv_patch=UV_PATCH["hull_light"], uv_scale: float = 0.14,
    mat=None, col=None, parent=None, mirror_x: bool = True,
):
    bm = bmesh.new()
    rings = []
    for sec in sections:
        if len(sec) == 6:
            y, hw, zb, zt, ct, cb = sec
            x0, x1 = x_center - hw, x_center + hw
        else:
            y, x0, x1, zb, zt, ct, cb = sec
            if x0 > x1:
                x0, x1 = x1, x0
        w = x1 - x0
        h = zt - zb
        ct = min(ct, w * 0.46, h * 0.46)
        cb = min(cb, w * 0.46, h * 0.46)
        pts = [
            (x0 + cb, y, zb),
            (x1 - cb, y, zb),
            (x1,      y, zb + cb),
            (x1,      y, zt - ct),
            (x1 - ct, y, zt),
            (x0 + ct, y, zt),
            (x0,      y, zt - ct),
            (x0,      y, zb + cb),
        ]
        rings.append([bm.verts.new(p) for p in pts])

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        n = len(r0)
        for j in range(n):
            jn = (j + 1) % n
            bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))

    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])

    return finalize_bmesh(
        name, bm, mat, col, parent=parent,
        uv_patch=uv_patch, uv_scale=uv_scale, mirror_x=mirror_x,
    )




def make_hollow_chamfered_y_bay(
    name: str, outer_sections, inner_sections, x_center: float = 0.0,
    uv_patch=UV_PATCH["hull_light"], uv_scale: float = 0.14,
    mat=None, col=None, parent=None, mirror_x: bool = True,
):
    """Creates a clean watertight hollow chamfered-rectangle bay along Y:
    open at sections[0] (front launch mouth) and closed at sections[-1] (rear bulkhead)."""
    bm = bmesh.new()

    def build_ring(sec):
        y, hw, zb, zt, ct, cb = sec
        x0, x1 = x_center - hw, x_center + hw
        w, h = x1 - x0, zt - zb
        ct = min(ct, w * 0.46, h * 0.46)
        cb = min(cb, w * 0.46, h * 0.46)
        pts = [
            (x0 + cb, y, zb),
            (x1 - cb, y, zb),
            (x1,      y, zb + cb),
            (x1,      y, zt - ct),
            (x1 - ct, y, zt),
            (x0 + ct, y, zt),
            (x0,      y, zt - ct),
            (x0,      y, zb + cb),
        ]
        return [bm.verts.new(p) for p in pts]

    outer_rings = [build_ring(s) for s in outer_sections]
    inner_rings = [build_ring(s) for s in inner_sections]

    # Outer shell walls
    for i in range(len(outer_rings) - 1):
        r0, r1 = outer_rings[i], outer_rings[i + 1]
        for j in range(8):
            jn = (j + 1) % 8
            bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))

    # Inner launch bay tunnel walls (inward-facing normals)
    for i in range(len(inner_rings) - 1):
        r0, r1 = inner_rings[i], inner_rings[i + 1]
        for j in range(8):
            jn = (j + 1) % 8
            bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))

    # Front launch mouth frame bezel (connects outer_rings[0] to inner_rings[0])
    for j in range(8):
        jn = (j + 1) % 8
        bm.faces.new((outer_rings[0][j], inner_rings[0][j], inner_rings[0][jn], outer_rings[0][jn]))

    # Rear closed bulkhead caps
    bm.faces.new(outer_rings[-1])
    bm.faces.new(list(reversed(inner_rings[-1])))

    return finalize_bmesh(
        name, bm, mat, col, parent=parent,
        uv_patch=uv_patch, uv_scale=uv_scale, mirror_x=mirror_x,
    )


def make_cyl(
    name: str, radius_bottom: float, radius_top: float, depth: float,
    segments: int = 8, location=(0.0, 0.0, 0.0), rotation=(0.0, 0.0, 0.0),
    uv_patch=UV_PATCH["hull_dark"], uv_scale: float = 0.20,
    mat=None, col=None, parent=None, mirror_x: bool = False,
):
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=segments,
        radius1=radius_bottom, radius2=radius_top, depth=depth,
    )
    return finalize_bmesh(
        name, bm, mat, col, parent=parent,
        location=location, rotation=rotation,
        uv_patch=uv_patch, uv_scale=uv_scale, mirror_x=mirror_x,
    )


def make_hex_pod_x(
    name: str, length_x: float, half_y: float, half_z: float,
    location=(0.0, 0.0, 0.0), end_taper: float = 0.09,
    uv_patch=UV_PATCH["cargo_white"], uv_scale: float = 0.34,
    mat=None, col=None, parent=None,
):
    """Flat-top / flat-bottom horizontal 6-sided hexagonal prism He-3 pod aligned along X."""
    bm = bmesh.new()
    hx = length_x * 0.5
    ix = hx - end_taper
    stations = [
        (-hx, 0.88),
        (-ix, 1.00),
        ( ix, 1.00),
        ( hx, 0.88),
    ]
    base_yz = [
        ( half_y,        0.0),
        ( half_y * 0.58,  half_z),
        (-half_y * 0.58,  half_z),
        (-half_y,        0.0),
        (-half_y * 0.58, -half_z),
        ( half_y * 0.58, -half_z),
    ]
    rings = []
    for sx, sc in stations:
        rings.append([bm.verts.new((sx, y * sc, z * sc)) for (y, z) in base_yz])

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for j in range(6):
            jn = (j + 1) % 6
            bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])

    return finalize_bmesh(
        name, bm, mat, col, parent=parent,
        location=location, uv_patch=uv_patch, uv_scale=uv_scale, mirror_x=False,
    )


def make_oct_prism_y(
    name: str, stations, x_center: float = 0.0, z_center: float = 0.0,
    uv_patch=UV_PATCH["nozzle_metal"], uv_scale: float = 0.22,
    mat=None, col=None, parent=None,
):
    bm = bmesh.new()
    rings = []
    for y, rx, rz in stations:
        ring = []
        for k in range(8):
            ang = math.radians(22.5 + k * 45.0)
            ring.append(bm.verts.new((x_center + rx * math.cos(ang), y, z_center + rz * math.sin(ang))))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for j in range(8):
            jn = (j + 1) % 8
            bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])

    return finalize_bmesh(
        name, bm, mat, col, parent=parent,
        uv_patch=uv_patch, uv_scale=uv_scale, mirror_x=False,
    )


def make_hollow_oct_nozzle_y(
    name: str, outer_stations, inner_stations, x_center: float = 0.0, z_center: float = 0.0,
    uv_patch=UV_PATCH["nozzle_metal"], uv_scale: float = 0.22,
    mat=None, col=None, parent=None,
):
    bm = bmesh.new()
    outer_rings, inner_rings = [], []

    for y, rx, rz in outer_stations:
        ring = []
        for k in range(8):
            ang = math.radians(22.5 + k * 45.0)
            ring.append(bm.verts.new((x_center + rx * math.cos(ang), y, z_center + rz * math.sin(ang))))
        outer_rings.append(ring)

    for y, rx, rz in inner_stations:
        ring = []
        for k in range(8):
            ang = math.radians(22.5 + k * 45.0)
            ring.append(bm.verts.new((x_center + rx * math.cos(ang), y, z_center + rz * math.sin(ang))))
        inner_rings.append(ring)

    for i in range(len(outer_rings) - 1):
        r0, r1 = outer_rings[i], outer_rings[i + 1]
        for j in range(8):
            jn = (j + 1) % 8
            bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))

    for i in range(len(inner_rings) - 1):
        r0, r1 = inner_rings[i], inner_rings[i + 1]
        for j in range(8):
            jn = (j + 1) % 8
            bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))

    for j in range(8):
        jn = (j + 1) % 8
        bm.faces.new((outer_rings[0][j], inner_rings[0][j], inner_rings[0][jn], outer_rings[0][jn]))
        bm.faces.new((outer_rings[-1][j], outer_rings[-1][jn], inner_rings[-1][jn], inner_rings[-1][j]))

    bm.faces.new(inner_rings[0])

    return finalize_bmesh(
        name, bm, mat, col, parent=parent,
        uv_patch=uv_patch, uv_scale=uv_scale, mirror_x=False,
    )


def make_strut(
    name: str, p0, p1, width: float, thickness: float,
    uv_patch=UV_PATCH["hull_dark"], mat=None, col=None, parent=None,
):
    v0, v1 = Vector(p0), Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-4:
        return None
    mid = (v0 + v1) * 0.5
    rot = diff.normalized().to_track_quat("Y", "Z").to_euler("XYZ")
    return make_box(
        name, size=(width, length, thickness), location=mid, rotation=rot,
        uv_patch=uv_patch, mat=mat, col=col, parent=parent, mirror_x=False,
    )


# ==============================================================================
# MODULE 1: SLEEK NARROW BOW FUSELAGE WITH FULL VERTICAL VOLUME & SIDE CHEEKS
# ==============================================================================
def build_forward_armored_hull(mat, col, parent):
    grp = create_empty("Forward_Armored_Hull_Group", (0.0, 0.0, 0.0), parent=parent, col=col)

    # 1. DEEP HOLLOW FORWARD LAUNCH BAY SHELL (Y = -17.00..-4.20 = 12.8m deep!)
    #    + SOLID REAR BULKHEAD CAP (Y = -4.20..-3.30) before the open Station Docking Well.
    #    Top View stays the exact constant half_w = 1.80m straight rectangle with unbroken upper bow.
    hollow_outer = [
        # (y,     half_w, z_bot, z_top, ch_top, ch_bot)
        (-17.00,  1.80,   1.42,  4.28,  0.42,   0.38),
        (-15.85,  1.80,   1.18,  4.68,  0.44,   0.38),
        (-13.70,  1.80,   0.98,  5.18,  0.44,   0.36),
        (-10.80,  1.80,   0.88,  5.30,  0.42,   0.36),
        (-10.20,  1.80,   0.78,  5.32,  0.40,   0.36),
        (-4.20,   1.80,   0.78,  5.32,  0.40,   0.36),
    ]
    hollow_inner = [
        (-17.00,  1.42,   1.74,  3.90,  0.24,   0.16),
        (-15.85,  1.42,   1.74,  4.02,  0.26,   0.16),
        (-13.70,  1.42,   1.74,  4.10,  0.26,   0.16),
        (-10.80,  1.42,   1.74,  4.10,  0.26,   0.16),
        (-10.20,  1.42,   1.74,  4.10,  0.26,   0.16),
        (-4.20,   1.42,   1.74,  4.10,  0.26,   0.16),
    ]
    make_hollow_chamfered_y_bay(
        "Bow_CentralSleekFuselage_FrontBay", hollow_outer, hollow_inner, x_center=0.0,
        uv_patch=UV_PATCH["hull_light"], uv_scale=0.14,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    make_chamfered_y_loft(
        "Bow_CentralSleekFuselage_AftSolid",
        [(-4.20,   1.80,   0.78,  5.32,  0.40,   0.36),
         (-3.30,   1.80,   0.78,  5.32,  0.40,   0.36)],
        x_center=0.0, uv_patch=UV_PATCH["hull_light"], uv_scale=0.14,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )

    # 2. DEEP INTERNAL ELECTROMAGNETIC LAUNCH CATAPULT BAY (Y = -17.00..-4.25 = 12.75m runway!)
    cat_grp = create_empty("Bow_InternalCatapult_Group", (0.0, 0.0, 0.0), parent=grp, col=col)

    # Dark metallic launch deck (top at Z = 1.82) & recessed central shuttle trough
    make_box(
        "Catapult_DeckFloor",
        size=(2.80, 12.74, 0.08), location=(0.0, -10.63, 1.78),
        uv_patch=UV_PATCH["hull_dark"], uv_scale=0.22,
        mat=mat, col=col, parent=cat_grp,
    )
    make_box(
        "Catapult_CenterLaunchSlot",
        size=(0.34, 12.58, 0.06), location=(0.0, -10.68, 1.83),
        uv_patch=UV_PATCH["cavity_dark"], uv_scale=0.30,
        mat=mat, col=col, parent=cat_grp,
    )
    # Launch shuttle sled positioned deep inside the bay ready for launch
    make_box(
        "Catapult_LaunchShuttle",
        size=(0.62, 0.80, 0.14), location=(0.0, -6.20, 1.89),
        uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=cat_grp,
    )

    # Twin heavy guide rails (top at Z = 1.95) + glowing blue-cyan EM accelerator strips (top at Z = 1.90)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_box(
            f"Catapult_GuideRail_{side_name}",
            size=(0.18, 12.66, 0.14), location=(sx * 0.66, -10.66, 1.88),
            uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=cat_grp, mirror_x=False,
        )
        make_box(
            f"Catapult_EMRail_Glow_{side_name}",
            size=(0.12, 12.62, 0.08), location=(sx * 0.44, -10.68, 1.86),
            uv_patch=UV_PATCH["thruster_blue"], uv_scale=0.25,
            mat=mat, col=col, parent=cat_grp, mirror_x=False,
        )
        # Continuous upper interior amber bay guide strip lights
        make_box(
            f"Catapult_BayGuideLight_{side_name}",
            size=(0.08, 11.90, 0.08), location=(sx * 1.24, -10.55, 3.68),
            uv_patch=UV_PATCH["amber_core"], uv_scale=0.25,
            mat=mat, col=col, parent=cat_grp, mirror_x=False,
        )

    # 10 interior structural rib frames along the full 12.8m launch tunnel
    for r_i in range(10):
        ry = -16.20 + r_i * 1.25
        for side_name, sx in (("R", -1.0), ("L", 1.0)):
            make_box(
                f"Catapult_WallRib_{side_name}_{r_i+1}",
                size=(0.12, 0.22, 1.98), location=(sx * 1.36, ry, 2.84),
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=cat_grp, mirror_x=False,
            )
        make_box(
            f"Catapult_CeilingRib_{r_i+1}",
            size=(2.46, 0.22, 0.12), location=(0.0, ry, 3.92 if ry < -15.5 else 4.02),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=cat_grp,
        )

    # Rear blast deflector / internal hangar bulkhead door at the deep end (Y = -4.30)
    make_box(
        "Catapult_RearBlastDoor",
        size=(2.20, 0.18, 2.05), location=(0.0, -4.30, 2.86),
        uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=cat_grp,
    )
    make_box(
        "Catapult_RearDoorFrame",
        size=(1.50, 0.24, 1.55), location=(0.0, -4.33, 2.75),
        uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=cat_grp,
    )

    # 2b. HORIZONTAL DOWNWARD-FOLDING NOSE HATCH (RIGGED AT Z = 1.76 HINGE PIVOT!)
    #     At NOSE_HATCH_DEPLOY_DEG = 90.0, ramp deck (Z=1.82), EM strips (Z=1.90), and
    #     guide rails (Z=1.95) align 100% flush & dead-level with the internal catapult!
    hatch_pivot = create_empty(
        "Bow_NoseHatch_Hinge_Pivot",
        location=(0.0, -17.00, 1.76),
        rotation=(math.radians(NOSE_HATCH_DEPLOY_DEG), 0.0, 0.0),
        parent=grp, col=col,
    )

    # Main armored nose hatch door slab (seals the front opening cleanly at 0 deg)
    make_box(
        "Bow_NoseHatch_DoorSlab",
        size=(2.92, 0.26, 2.28), location=(0.0, -0.13, 1.14),
        uv_patch=UV_PATCH["hull_mid"], uv_scale=0.18,
        mat=mat, col=col, parent=hatch_pivot,
    )
    # Beveled outer armored nose face & lower bumper (underside when deployed at 90 deg)
    make_box(
        "Bow_NoseHatch_OuterArmorPlate",
        size=(2.58, 0.12, 1.96), location=(0.0, -0.30, 1.14),
        uv_patch=UV_PATCH["hull_light"], uv_scale=0.18,
        mat=mat, col=col, parent=hatch_pivot,
    )
    make_box(
        "Bow_NoseHatch_LowerBumper",
        size=(2.30, 0.18, 0.32), location=(0.0, -0.32, 0.20),
        uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=hatch_pivot,
    )

    # Inner catapult extension ramp rails & glowing EM strips (flush horizontal at 90 deg!)
    make_box(
        "Bow_NoseHatch_RampDeck",
        size=(2.68, 0.06, 2.24), location=(0.0, 0.03, 1.12),
        uv_patch=UV_PATCH["hull_dark"], uv_scale=0.22,
        mat=mat, col=col, parent=hatch_pivot,
    )
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_box(
            f"Bow_NoseHatch_RampCurb_{side_name}",
            size=(0.16, 0.16, 2.26), location=(sx * 1.38, 0.08, 1.13),
            uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=hatch_pivot, mirror_x=False,
        )
        make_box(
            f"Bow_NoseHatch_CatapultRail_{side_name}",
            size=(0.18, 0.14, 2.22), location=(sx * 0.66, 0.12, 1.11),
            uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=hatch_pivot, mirror_x=False,
        )
        make_box(
            f"Bow_NoseHatch_EMStrip_{side_name}",
            size=(0.12, 0.08, 2.20), location=(sx * 0.44, 0.10, 1.10),
            uv_patch=UV_PATCH["thruster_blue"], uv_scale=0.25,
            mat=mat, col=col, parent=hatch_pivot, mirror_x=False,
        )
        # Heavy hinge knuckle mounted on the bottom nose edge
        make_cyl(
            f"Bow_NoseHatch_HingeKnuckle_{side_name}",
            radius_bottom=0.16, radius_top=0.16, depth=0.42, segments=8,
            location=(sx * 1.14, -17.00, 1.72), rotation=(0.0, math.radians(90.0), 0.0),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp,
        )

    # 3. FACETED ANGULAR SIDE CHEEKS + DARK RECESSED INNER CHEEK POCKETS
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_chamfered_y_loft(
            f"Bow_SideCheekStructure_{side_name}",
            # (y,      x_inner,   x_outer,   z_bot, z_top, ch_top, ch_bot)
            [(-15.65,  sx * 1.72, sx * 2.06, 1.55,  3.35,  0.26,   0.24),
             (-13.85,  sx * 1.72, sx * 3.04, 1.24,  3.92,  0.62,   0.34),
             (-11.85,  sx * 1.72, sx * 3.74, 1.12,  4.30,  0.76,   0.38),
             (-10.55,  sx * 1.72, sx * 3.98, 1.06,  4.46,  0.78,   0.40)],
            uv_patch=UV_PATCH["hull_mid"], uv_scale=0.16,
            mat=mat, col=col, parent=grp, mirror_x=False,
        )
        make_chamfered_y_loft(
            f"Bow_SideFlankShoulder_{side_name}",
            [(-10.65,  sx * 1.70, sx * 2.28, 0.78,  4.84,  0.24,   0.30),
             (-3.30,   sx * 1.70, sx * 2.28, 0.78,  4.84,  0.24,   0.30)],
            uv_patch=UV_PATCH["hull_mid"], uv_scale=0.16,
            mat=mat, col=col, parent=grp, mirror_x=False,
        )
        make_box(
            f"Bow_CheekJunctionPocket_{side_name}",
            size=(0.42, 1.45, 1.80), location=(sx * 2.04, -14.55, 2.48),
            rotation=(0.0, 0.0, sx * math.radians(16.0)),
            uv_patch=UV_PATCH["cavity_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
        )
        make_box(
            f"Bow_CheekPocketFrame_{side_name}",
            size=(0.50, 0.22, 1.94), location=(sx * 2.06, -15.18, 2.48),
            rotation=(0.0, 0.0, sx * math.radians(16.0)),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
        )

    # 4. Straight Rectangular Raised Dorsal Armor Spine (SOLID UNBROKEN UPPER BOW)
    make_chamfered_y_loft(
        "Bow_DorsalArmorSpine",
        [(-15.70, 1.34, 4.58, 4.86, 0.22, 0.04),
         (-13.60, 1.34, 5.06, 5.40, 0.24, 0.04),
         (-10.60, 1.34, 5.22, 5.56, 0.24, 0.04),
         (-3.35,  1.34, 5.22, 5.56, 0.24, 0.04)],
        x_center=0.0, uv_patch=UV_PATCH["hull_light"], uv_scale=0.16,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )

    # 5. Forward Dorsal Recessed Centerline Louver Grille Bay
    make_chamfered_y_loft(
        "Bow_DorsalVent_Frame",
        [(-10.30, 1.03, 5.50, 5.70, 0.14, 0.04),
         (-7.70,  1.03, 5.50, 5.70, 0.14, 0.04)],
        x_center=0.0, uv_patch=UV_PATCH["hull_mid"], uv_scale=0.20,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    make_box(
        "Bow_DorsalVent_Recess",
        size=(1.66, 2.18, 0.12), location=(0.0, -9.00, 5.66),
        uv_patch=UV_PATCH["louver_vent"], uv_scale=0.32,
        mat=mat, col=col, parent=grp,
    )
    for i in range(6):
        vy = -9.80 + i * 0.32
        make_box(
            f"Bow_DorsalVent_Slat_{i+1}",
            size=(1.56, 0.11, 0.07), location=(0.0, vy, 5.72),
            rotation=(math.radians(16.0), 0.0, 0.0),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp,
        )

    # 6. DEEP PROTRUDING SOLID ENCLOSED UNDERBELLY KEEL (drops boldly to Z = 0.00m)
    make_chamfered_y_loft(
        "Bow_SolidEnclosedUnderbelly",
        [(-14.60, 1.55, 0.92, 1.52, 0.10, 0.36),
         (-13.10, 1.98, 0.32, 1.40, 0.10, 0.52),
         (-11.40, 2.38, 0.02, 1.32, 0.10, 0.62),
         (-9.50,  2.52, 0.00, 1.30, 0.10, 0.64),
         (-3.35,  2.56, 0.00, 1.30, 0.10, 0.64)],
        x_center=0.0, uv_patch=UV_PATCH["hull_mid"], uv_scale=0.16,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    make_chamfered_y_loft(
        "Bow_VentralKeelSkid",
        [(-11.60, 1.48, -0.10, 0.06, 0.04, 0.12),
         (-3.55,  1.56, -0.10, 0.06, 0.04, 0.12)],
        x_center=0.0, uv_patch=UV_PATCH["hull_dark"], uv_scale=0.18,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    for v_i, vy in enumerate((-8.45, -5.45)):
        make_box(
            f"Bow_VentralLouverBay_{v_i+1}",
            size=(1.46, 1.85, 0.10), location=(0.0, vy, -0.06),
            uv_patch=UV_PATCH["louver_vent"], uv_scale=0.35,
            mat=mat, col=col, parent=grp,
        )

    return grp


# ==============================================================================
# MODULE 2: TALLER, CHUNKY 3x2 WHITE HEXAGONAL He-3 CARGO PODS (12 PODS TOTAL)
# ==============================================================================
def build_he3_cargo_bays(mat, col, parent):
    grp = create_empty("He3_Cargo_Bays_Group", (0.0, 0.0, 0.0), parent=parent, col=col)

    # 3 bays along Y (-10.65 to -3.45 = 7.20m) x 2 tiers vertically (Z = 1.06..4.94 = 3.88m)
    # Pulled tightly inward against the central hull (x_in = +/-2.15 to x_out = +/-4.85)
    bay_y_centers = (-9.45, -7.05, -4.65)
    tier_z_centers = (2.02, 3.98)
    pod_len_x = 2.48   # Spans cleanly from inner backplate (2.15m) out to X = 4.85m
    pod_hy = 1.10      # Fills ~92% of each 2.40m bay
    pod_hz = 0.89      # Deep, chunky vertical profile matching Side View volume

    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        side_grp = create_empty(f"He3_CargoRack_{side_name}", (0.0, 0.0, 0.0), parent=grp, col=col)

        x_in = sx * 2.15
        x_mid = sx * 3.50
        x_out = sx * 4.85
        y_fwd = -10.68
        y_aft = -3.42
        z_bot = 1.04
        z_mid = 3.00
        z_top = 4.96

        make_box(
            f"CargoRack_Backplate_{side_name}",
            size=(0.24, y_aft - y_fwd, z_top - z_bot),
            location=(x_in, (y_fwd + y_aft) * 0.5, (z_bot + z_top) * 0.5),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=side_grp, mirror_x=False,
        )

        for r_tag, rz in (("Bot", z_bot), ("Mid", z_mid), ("Top", z_top)):
            make_box(
                f"CargoRack_OuterRail_{side_name}_{r_tag}",
                size=(0.18, y_aft - y_fwd + 0.14, 0.18),
                location=(x_out, (y_fwd + y_aft) * 0.5, rz),
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=side_grp, mirror_x=False,
            )
            make_box(
                f"CargoRack_InnerRail_{side_name}_{r_tag}",
                size=(0.18, y_aft - y_fwd + 0.14, 0.16),
                location=(x_in + sx * 0.18, (y_fwd + y_aft) * 0.5, rz),
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=side_grp, mirror_x=False,
            )

        stanchion_ys = (y_fwd, -8.25, -5.85, y_aft)
        for s_i, sy in enumerate(stanchion_ys):
            make_box(
                f"CargoRack_Stanchion_{side_name}_{s_i+1}",
                size=(0.18, 0.18, z_top - z_bot + 0.18),
                location=(x_out, sy, (z_bot + z_top) * 0.5),
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=side_grp, mirror_x=False,
            )
            for t_tag, tz in (("Bot", z_bot), ("Mid", z_mid), ("Top", z_top)):
                make_box(
                    f"CargoRack_CrossTie_{side_name}_{s_i+1}_{t_tag}",
                    size=(abs(x_out - x_in), 0.16, 0.16),
                    location=((x_in + x_out) * 0.5, sy, tz),
                    uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=side_grp, mirror_x=False,
                )
            make_strut(
                f"CargoRack_LowerBracket_{side_name}_{s_i+1}",
                (sx * 2.05, sy, 0.26), (x_out - sx * 0.22, sy, z_bot),
                width=0.20, thickness=0.22,
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=side_grp,
            )

        for bi in range(3):
            by0, by1 = stanchion_ys[bi] + 0.09, stanchion_ys[bi + 1] - 0.09
            for ti, (tz0, tz1) in enumerate(((z_bot + 0.09, z_mid - 0.09), (z_mid + 0.09, z_top - 0.09))):
                bx_brace = x_out + sx * 0.03
                make_strut(
                    f"CargoRack_XBraceA_{side_name}_{bi+1}_{ti+1}",
                    (bx_brace, by0, tz0), (bx_brace, by1, tz1),
                    width=0.10, thickness=0.10,
                    uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=side_grp,
                )
                make_strut(
                    f"CargoRack_XBraceB_{side_name}_{bi+1}_{ti+1}",
                    (bx_brace, by0, tz1), (bx_brace, by1, tz0),
                    width=0.10, thickness=0.10,
                    uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=side_grp,
                )

        for bi, by in enumerate(bay_y_centers):
            for ti, bz in enumerate(tier_z_centers):
                pod_tag = f"He3_Pod_{side_name}_{bi+1}_T{ti+1}"
                make_hex_pod_x(
                    pod_tag, length_x=pod_len_x, half_y=pod_hy, half_z=pod_hz,
                    location=(x_mid, by, bz), end_taper=0.10,
                    uv_patch=UV_PATCH["cargo_white"], uv_scale=0.34,
                    mat=mat, col=col, parent=side_grp,
                )
                for b_idx, bx_off in enumerate((-0.62, 0.62)):
                    make_hex_pod_x(
                        f"{pod_tag}_Strap_{b_idx+1}",
                        length_x=0.14, half_y=pod_hy + 0.025, half_z=pod_hz + 0.025,
                        location=(x_mid + bx_off, by, bz), end_taper=0.01,
                        uv_patch=UV_PATCH["hull_dark"], uv_scale=0.30,
                        mat=mat, col=col, parent=side_grp,
                    )

    return grp


# ==============================================================================
# MODULE 3: EMPTY THROUGH-HULL OPEN STATION WELL (STEPPED-DOWN DECK & ARCH)
# ==============================================================================
def build_midship_open_station_well(mat, col, parent):
    grp = create_empty("Station_Docking_Well_Group", (0.0, 0.0, 0.0), parent=parent, col=col)

    well_y0 = -3.40
    well_y1 =  4.70
    well_yc = (well_y0 + well_y1) * 0.5  # +0.65

    # Forward transverse bulkhead tying the straight bow + cargo bays cleanly into the slimmer well
    make_chamfered_y_loft(
        "Well_ForwardBulkheadBridge",
        [(well_y0 - 0.18, 2.88, 1.05, 4.92, 0.24, 0.24),
         (well_y0 + 0.18, 2.88, 1.05, 4.92, 0.24, 0.24)],
        x_center=0.0, uv_patch=UV_PATCH["hull_mid"], uv_scale=0.16,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )

    # 1. Slimmer Port & Starboard Midship Side Hull Beams (X = +/-2.75..+/-4.02 -> ~1.25m thick
    #    instead of 2.05m so the midship waist reads sleek and slender in Top View!)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        beam_sections = [
            (well_y0 - 0.15, sx * 2.75, sx * 3.96, 2.52, 4.92, 0.30, 0.30),
            (well_yc,        sx * 2.75, sx * 4.04, 2.58, 4.92, 0.32, 0.32),
            (well_y1 + 0.25, sx * 2.75, sx * 3.96, 2.52, 4.92, 0.30, 0.30),
        ]
        make_chamfered_y_loft(
            f"Well_SideHullBeam_{side_name}", beam_sections,
            uv_patch=UV_PATCH["hull_light"], uv_scale=0.14,
            mat=mat, col=col, parent=grp, mirror_x=False,
        )

        # Low flush beveled well coaming rim
        make_chamfered_y_loft(
            f"Well_FlushCoaming_{side_name}",
            [(well_y0 - 0.05, sx * 2.77, sx * 3.22, 4.88, 5.08, 0.08, 0.04),
             (well_y1 + 0.05, sx * 2.77, sx * 3.22, 4.88, 5.08, 0.08, 0.04)],
            uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=grp, mirror_x=False,
        )

        # Crisp midship horizontal flank strakes & central vertical hull rib
        for s_i, sz in enumerate((3.12, 3.74, 4.36)):
            make_box(
                f"Well_SideStrake_{side_name}_{s_i+1}",
                size=(0.16, well_y1 - well_y0 - 0.40, 0.24),
                location=(sx * 4.06, well_yc, sz),
                uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=grp, mirror_x=False,
            )
        make_box(
            f"Well_SideCenterRib_{side_name}",
            size=(0.24, 1.25, 2.24), location=(sx * 4.06, well_yc, 3.74),
            uv_patch=UV_PATCH["hull_light"], mat=mat, col=col, parent=grp, mirror_x=False,
        )

        for r_i, ry in enumerate((-1.65, 0.65, 2.95)):
            make_box(
                f"Well_InnerRib_{side_name}_{r_i+1}",
                size=(0.26, 0.45, 2.25), location=(sx * 2.68, ry, 3.72),
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
            )

        # Heavy Angled Ventral Arch Buttresses dropping down to Z = 0.00
        make_chamfered_y_loft(
            f"Well_VentralButtressFwd_{side_name}",
            [(well_y0 - 0.10, sx * 2.62, sx * 3.65, 0.62, 2.65, 0.10, 0.28),
             (well_y0 + 1.35, sx * 2.62, sx * 3.38, 0.04, 2.65, 0.10, 0.24),
             (well_y0 + 2.15, sx * 2.62, sx * 3.24, 0.04, 2.65, 0.10, 0.20)],
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
        )
        make_chamfered_y_loft(
            f"Well_VentralButtressAft_{side_name}",
            [(well_y1 - 2.15, sx * 2.62, sx * 3.24, 0.04, 2.65, 0.10, 0.20),
             (well_y1 - 1.35, sx * 2.62, sx * 3.38, 0.04, 2.65, 0.10, 0.24),
             (well_y1 + 0.10, sx * 2.62, sx * 3.72, 0.72, 2.65, 0.10, 0.28)],
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
        )
        make_box(
            f"Well_VentralBottomRail_{side_name}",
            size=(0.44, well_y1 - well_y0 - 2.00, 0.32),
            location=(sx * 2.90, well_yc, 0.16),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
        )

    # 2. Corner Diagonal Chamfer Bulkheads & Retracted Docking Clamps (clean octagonal pit)
    corner_specs = [
        ("FL",  2.35, well_y0 + 0.60,  math.radians(-45.0)),
        ("FR", -2.35, well_y0 + 0.60,  math.radians( 45.0)),
        ("BL",  2.35, well_y1 - 0.60,  math.radians( 45.0)),
        ("BR", -2.35, well_y1 - 0.60,  math.radians(-45.0)),
    ]
    for c_tag, cx, cy, rot_z in corner_specs:
        make_box(
            f"Well_CornerBulkhead_{c_tag}",
            size=(1.85, 0.62, 2.38), location=(cx, cy, 3.74),
            rotation=(0.0, 0.0, rot_z),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
        )
        arm_x = cx * 0.84
        arm_y = well_yc + (cy - well_yc) * 0.85
        make_box(
            f"Well_DockingClamp_{c_tag}",
            size=(0.64, 0.48, 0.36), location=(arm_x, arm_y, 3.70),
            rotation=(0.0, 0.0, rot_z),
            uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=grp, mirror_x=False,
        )

    for e_tag, ey in (("Fwd", well_y0 + 0.22), ("Aft", well_y1 - 0.22)):
        make_box(
            f"Well_VentralFrameCross_{e_tag}",
            size=(5.80, 0.44, 0.34), location=(0.0, ey, 0.62),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp,
        )
    make_box(
        "Well_VentralAlignMarker",
        size=(0.34, 0.22, 0.10), location=(0.0, well_y0 + 0.25, 0.44),
        uv_patch=UV_PATCH["amber_core"], mat=mat, col=col, parent=grp,
    )

    make_cyl(
        "Well_RimBeaconMast", radius_bottom=0.06, radius_top=0.028, depth=1.35,
        segments=6, location=(-3.02, well_y0 + 0.35, 5.72),
        uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp,
    )

    return grp


# ==============================================================================
# MODULE 4: MUSCULAR AFT SUPERSTRUCTURE & COMPACT LOW-PROFILE COMMAND BRIDGE
# ==============================================================================
def build_aft_hull_and_command_bridge(mat, glass_mat, col, parent):
    grp = create_empty("Aft_Superstructure_Bridge_Group", (0.0, 0.0, 0.0), parent=parent, col=col)

    # Local micro-architecture helpers (1/5 capital-ship interior scale!)
    def add_chair(tag, x, y, z_floor, yaw_deg=0.0, parent_grp=None):
        rad = math.radians(yaw_deg)
        c_grp = create_empty(tag, (x, y, z_floor), (0.0, 0.0, rad), parent=parent_grp, col=col)
        make_cyl(f"{tag}_Ped", 0.042, 0.025, 0.07, 6, (0.0, 0.0, 0.035), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=c_grp)
        make_box(f"{tag}_Seat", (0.11, 0.11, 0.028), (0.0, 0.0, 0.082), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=c_grp)
        make_box(f"{tag}_Back", (0.105, 0.024, 0.115), (0.0, 0.048, 0.145), (math.radians(-8.0), 0.0, 0.0), uv_patch=UV_PATCH["hull_light"], mat=mat, col=col, parent=c_grp)

    def add_stairs(tag, p0, p1, width, steps, parent_grp):
        v0, v1 = Vector(p0), Vector(p1)
        for si in range(steps):
            t = (si + 0.5) / steps
            pos = v0.lerp(v1, t)
            step_len = (v1 - v0).xy.length / steps + 0.02
            yaw = math.atan2(v1.y - v0.y, v1.x - v0.x) - math.pi * 0.5
            make_box(
                f"{tag}_Step_{si+1}", (width, step_len, 0.028), pos, (0.0, 0.0, yaw),
                uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=parent_grp, mirror_x=False,
            )
        # Side stringers
        diff_xy = Vector((v1.x - v0.x, v1.y - v0.y, 0.0))
        perp = Vector((-diff_xy.y, diff_xy.x, 0.0)).normalized() * (width * 0.5)
        for s_tag, s_sign in (("L", 1.0), ("R", -1.0)):
            make_strut(
                f"{tag}_Rail_{s_tag}",
                v0 + perp * s_sign + Vector((0, 0, 0.16)),
                v1 + perp * s_sign + Vector((0, 0, 0.16)),
                0.018, 0.018, uv_patch=UV_PATCH["copper"], mat=mat, col=col, parent=parent_grp,
            )

    def add_railing(tag, p0, p1, height=0.20, posts=4, parent_grp=None):
        v0, v1 = Vector(p0), Vector(p1)
        make_strut(f"{tag}_TopBar", v0 + Vector((0, 0, height)), v1 + Vector((0, 0, height)), 0.018, 0.018, uv_patch=UV_PATCH["copper"], mat=mat, col=col, parent=parent_grp)
        make_strut(f"{tag}_MidBar", v0 + Vector((0, 0, height * 0.5)), v1 + Vector((0, 0, height * 0.5)), 0.014, 0.014, uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=parent_grp)
        for pi in range(posts):
            t = pi / max(1, posts - 1)
            pp = v0.lerp(v1, t)
            make_box(f"{tag}_Post_{pi+1}", (0.018, 0.018, height), pp + Vector((0, 0, height * 0.5)), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=parent_grp, mirror_x=False)

    # ==========================================================================
    # 1. HOLLOW AFT MAIN HULL SHELL (Y = +4.65..+10.15, Z = 0.82..5.36m)
    #    Two full stacked interior decks (Level 1 Armory + Level 2 Maintenance Bay)
    # ==========================================================================
    make_chamfered_y_loft(
        "Aft_Hull_BottomDeckShell",
        [(4.65,  4.00, 0.82, 1.26, 0.06, 0.38),
         (5.85,  4.06, 0.82, 1.26, 0.06, 0.40),
         (8.95,  3.88, 0.86, 1.26, 0.06, 0.40),
         (10.15, 2.72, 0.94, 1.26, 0.06, 0.34)],
        x_center=0.0, uv_patch=UV_PATCH["hull_light"], uv_scale=0.14,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    aft_roof = make_chamfered_y_loft(
        "Aft_Hull_TopRoofPlate",
        [(4.65,  4.00, 4.88, 5.28, 0.38, 0.06),
         (5.85,  4.06, 4.88, 5.36, 0.40, 0.06),
         (8.95,  3.88, 4.88, 5.30, 0.42, 0.06),
         (10.15, 2.72, 4.88, 5.12, 0.36, 0.06)],
        x_center=0.0, uv_patch=UV_PATCH["hull_light"], uv_scale=0.14,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    if CUTAWAY_ROOF_HIDE:
        aft_roof.hide_viewport = True

    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_chamfered_y_loft(
            f"Aft_Hull_SideWall_{side_name}",
            [(4.65,  sx * 3.35, sx * 4.00, 1.24, 4.90, 0.08, 0.08),
             (5.85,  sx * 3.35, sx * 4.06, 1.24, 4.90, 0.08, 0.08),
             (8.95,  sx * 3.25, sx * 3.88, 1.24, 4.90, 0.08, 0.08),
             (10.15, sx * 2.15, sx * 2.72, 1.24, 4.90, 0.08, 0.08)],
            uv_patch=UV_PATCH["hull_light"], uv_scale=0.14,
            mat=mat, col=col, parent=grp, mirror_x=False,
        )

    make_box(
        "Aft_Hull_FrontBulkhead",
        size=(6.76, 0.40, 3.66), location=(0.0, 4.85, 3.07),
        uv_patch=UV_PATCH["hull_mid"], uv_scale=0.16,
        mat=mat, col=col, parent=grp,
    )
    make_box(
        "Aft_Hull_RearBulkhead",
        size=(5.20, 0.56, 3.66), location=(0.0, 9.82, 3.07),
        uv_patch=UV_PATCH["hull_mid"], uv_scale=0.16,
        mat=mat, col=col, parent=grp,
    )

    # ==========================================================================
    # 1e. LOWER HULL LEVEL 1 (Z = 3.18..4.86m): ARMORY & WEAPON ASSEMBLY WORKSHOP
    #     (Matches ref: dense wall weapon racks, armor lockers, 3 workbenches, overhead hoist)
    # ==========================================================================
    arm_grp = create_empty("LowerHull_L1_ArmoryWorkshop_Group", (0.0, 0.0, 0.0), parent=grp, col=col)

    # Mid-deck separator floor (with rear-right stairwell cutout at X = +1.7..+3.1, Y = 8.0..9.4)
    make_box(
        "Armory_DeckFloor_Main",
        size=(6.56, 3.10, 0.10), location=(0.0, 6.60, 3.14),
        uv_patch=UV_PATCH["hull_dark"], uv_scale=0.24,
        mat=mat, col=col, parent=arm_grp,
    )
    make_box(
        "Armory_DeckFloor_AftLeft",
        size=(4.80, 1.38, 0.10), location=(-0.88, 8.84, 3.14),
        uv_patch=UV_PATCH["hull_dark"], uv_scale=0.24,
        mat=mat, col=col, parent=arm_grp,
    )
    add_railing("Armory_StairGuard_Fwd", (1.56, 8.12, 3.19), (3.18, 8.12, 3.19), 0.20, 4, arm_grp)
    add_railing("Armory_StairGuard_In",  (1.56, 8.12, 3.19), (1.56, 9.46, 3.19), 0.20, 4, arm_grp)

    # Interior structural ribs & warm industrial ceiling lights
    for r_i, ry in enumerate((5.50, 6.50, 7.50, 8.50)):
        for side_name, sx in (("R", -1.0), ("L", 1.0)):
            make_box(
                f"Armory_WallRib_{side_name}_{r_i+1}",
                size=(0.12, 0.16, 1.66), location=(sx * 3.24, ry, 4.02),
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=arm_grp, mirror_x=False,
            )
        make_box(
            f"Armory_CeilingBeam_{r_i+1}",
            size=(6.40, 0.16, 0.10), location=(0.0, ry, 4.82),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=arm_grp,
        )
    for lx in (-1.65, 0.0, 1.65):
        make_box(
            f"Armory_CeilingLight_{lx:+.2f}",
            size=(0.08, 3.80, 0.04), location=(lx, 7.15, 4.76),
            uv_patch=UV_PATCH["amber_core"], mat=mat, col=col, parent=arm_grp,
        )

    # Overhead munitions hoist track & copper trolley
    make_box("Armory_OverheadHoistRail", (0.08, 3.90, 0.08), (0.0, 7.15, 4.66), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=arm_grp)
    make_box("Armory_OverheadHoistTrolley", (0.24, 0.22, 0.14), (0.0, 6.85, 4.56), uv_patch=UV_PATCH["copper"], mat=mat, col=col, parent=arm_grp)

    # Dense wall-mounted weapon racks, rifle slots, armor stands & equipment lockers (1/5 scale!)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        for w_i, wy in enumerate((5.75, 6.45, 7.15, 7.85)):
            make_box(
                f"Armory_WeaponRack_{side_name}_{w_i+1}",
                size=(0.24, 0.56, 0.72), location=(sx * 3.08, wy, 3.56),
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=arm_grp, mirror_x=False,
            )
            for r_k in range(4):
                ry_off = wy - 0.18 + r_k * 0.12
                make_cyl(
                    f"Armory_Rifle_{side_name}_{w_i+1}_{r_k+1}",
                    0.016, 0.014, 0.34, 6, (sx * 2.98, ry_off, 3.58),
                    uv_patch=UV_PATCH["nozzle_metal"], mat=mat, col=col, parent=arm_grp,
                )
        # Equipment lockers & armored suit mannequin bay at forward corners
        for l_k in range(3):
            make_box(
                f"Armory_Locker_{side_name}_{l_k+1}",
                size=(0.24, 0.18, 0.64), location=(sx * 3.08, 5.20 + l_k * 0.20, 3.52),
                uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=arm_grp, mirror_x=False,
            )
        # Standing armor mannequin inside glass-framed alcove
        make_box(f"Armory_SuitBay_{side_name}", (0.26, 0.36, 0.68), (sx * 2.98, 8.65, 3.54), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=arm_grp, mirror_x=False)
        make_cyl(f"Armory_SuitTorso_{side_name}", 0.075, 0.06, 0.36, 8, (sx * 2.92, 8.65, 3.48), uv_patch=UV_PATCH["cargo_white"], mat=mat, col=col, parent=arm_grp)

    # 3 Compact 1/5-scale Weapon Assembly Workbenches with blueprint screens & ammo crates
    for b_i, (bx, by) in enumerate(((-1.35, 6.20), (0.0, 7.15), (1.35, 6.20), (-1.20, 8.05))):
        make_box(f"Armory_Bench_{b_i+1}", (0.42, 0.86, 0.22), (bx, by, 3.30), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=arm_grp, mirror_x=False)
        make_box(f"Armory_BenchPad_{b_i+1}", (0.22, 0.38, 0.02), (bx, by, 3.42), uv_patch=UV_PATCH["thruster_blue"], mat=mat, col=col, parent=arm_grp, mirror_x=False)
        make_box(f"Armory_AmmoBox_{b_i+1}", (0.20, 0.16, 0.14), (bx + 0.30, by - 0.28, 3.26), uv_patch=UV_PATCH["cargo_white"], mat=mat, col=col, parent=arm_grp, mirror_x=False)
        add_chair(f"Armory_Chair_{b_i+1}", bx - 0.34, by, 3.19, 90.0, arm_grp)

    # Rear Armory Control Desk + Staircase ascending up to Lower Bridge Sub-Deck (Z = 5.36)
    make_box("Armory_ControlDesk", (0.88, 0.26, 0.24), (-0.45, 9.20, 3.31), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=arm_grp)
    make_box("Armory_ControlMonitor", (0.52, 0.04, 0.16), (-0.45, 9.28, 3.52), uv_patch=UV_PATCH["thruster_blue"], mat=mat, col=col, parent=arm_grp)
    add_chair("Armory_ControlChair", -0.45, 8.95, 3.19, 180.0, arm_grp)

    # ==========================================================================
    # 1f. LOWER HULL LEVEL 2 (Z = 1.28..3.10m): MAINTENANCE, ENGINEERING & REPAIR BAY
    #     (Matches ref: perimeter catwalk + railings, copper gantry crane, robo-arm, stairs!)
    # ==========================================================================
    rep_grp = create_empty("LowerHull_L2_MaintenanceBay_Group", (0.0, 0.0, 0.0), parent=grp, col=col)

    make_box(
        "RepairBay_DeckFloor",
        size=(6.56, 4.44, 0.06), location=(0.0, 7.29, 1.29),
        uv_patch=UV_PATCH["hull_dark"], uv_scale=0.24,
        mat=mat, col=col, parent=rep_grp,
    )
    # Forward airlock & rear propulsion-core transition hatch
    make_box("RepairBay_FwdAirlock", (1.20, 0.12, 1.15), (0.0, 5.08, 1.90), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=rep_grp)
    make_box("RepairBay_AftPropulsionDoor", (1.35, 0.14, 1.25), (0.0, 9.48, 1.95), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=rep_grp)
    make_box("RepairBay_AftDoorLight", (0.48, 0.06, 0.06), (0.0, 9.42, 2.64), uv_patch=UV_PATCH["amber_core"], mat=mat, col=col, parent=rep_grp)

    # Elevated Perimeter Catwalk Mezzanine (Z = 2.18) with Safety Railings & Industrial Stairs!
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_box(
            f"RepairBay_Catwalk_{side_name}",
            size=(0.64, 4.28, 0.06), location=(sx * 2.94, 7.25, 2.18),
            uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=rep_grp, mirror_x=False,
        )
        add_railing(f"RepairBay_CatwalkRail_{side_name}", (sx * 2.64, 5.18, 2.21), (sx * 2.64, 8.92, 2.21), 0.20, 7, rep_grp)
    make_box("RepairBay_Catwalk_Aft", (6.40, 0.56, 0.06), (0.0, 9.18, 2.18), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=rep_grp)
    add_railing("RepairBay_CatwalkRail_Aft", (-2.64, 8.92, 2.21), (1.75, 8.92, 2.21), 0.20, 7, rep_grp)

    # Staircase 1: Floor (Z=1.32) -> Perimeter Catwalk (Z=2.18) along port-aft
    add_stairs("RepairBay_Stairs_FloorToCatwalk", (2.15, 7.25, 1.32), (2.15, 8.85, 2.18), 0.42, 10, rep_grp)
    # Staircase 2: Perimeter Catwalk (Z=2.18) -> Level 1 Armory Deck (Z=3.18) through stairwell cutout
    add_stairs("RepairBay_Stairs_CatwalkToArmory", (2.88, 8.95, 2.18), (2.25, 8.20, 3.18), 0.42, 10, rep_grp)

    # Overhead Industrial Copper Gantry Crane spanning the Maintenance Bay (Z = 2.86)
    for g_tag, gx in (("R", -2.52), ("L", 2.52)):
        make_box(f"RepairBay_GantryRail_{g_tag}", (0.10, 4.10, 0.10), (gx, 7.20, 2.94), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=rep_grp, mirror_x=False)
    make_box("RepairBay_GantryBridge", (5.16, 0.22, 0.14), (0.0, 6.75, 2.82), uv_patch=UV_PATCH["copper"], mat=mat, col=col, parent=rep_grp)
    make_box("RepairBay_GantryHoist", (0.28, 0.26, 0.26), (-0.45, 6.75, 2.62), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=rep_grp)

    # Compact Articulated Robotic Repair Arm (copper/amber industrial arm) + Service Bench
    make_cyl("RepairBay_RoboArm_Base", 0.16, 0.13, 0.22, 8, (-1.45, 6.65, 1.43), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=rep_grp)
    make_strut("RepairBay_RoboArm_Lower", (-1.45, 6.65, 1.54), (-1.20, 6.72, 2.12), 0.08, 0.08, uv_patch=UV_PATCH["copper"], mat=mat, col=col, parent=rep_grp)
    make_strut("RepairBay_RoboArm_Upper", (-1.20, 6.72, 2.12), (-0.78, 6.82, 1.88), 0.06, 0.06, uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=rep_grp)

    # Compact Maintenance Workbenches, Diagnostic Consoles, Shelving & Stacked Crates (1/5 scale!)
    for m_i, (mx, my) in enumerate(((-0.55, 6.85), (0.85, 6.35), (0.85, 7.65), (-1.65, 8.05))):
        make_box(f"RepairBay_Workstation_{m_i+1}", (0.46, 0.82, 0.24), (mx, my, 1.44), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=rep_grp, mirror_x=False)
        make_box(f"RepairBay_Screen_{m_i+1}", (0.04, 0.36, 0.18), (mx + 0.16, my, 1.66), uv_patch=UV_PATCH["thruster_blue"], mat=mat, col=col, parent=rep_grp, mirror_x=False)
        add_chair(f"RepairBay_Chair_{m_i+1}", mx - 0.34, my, 1.32, 90.0, rep_grp)

    # Industrial parts shelving & stacked cargo pallets along outer lower walls
    for p_i, (px, py, pz) in enumerate((
        (-2.25, 5.65, 1.42), (-2.00, 5.65, 1.42), (-2.12, 5.65, 1.62),
        (1.65, 5.55, 1.42),  (1.92, 5.55, 1.42),  (1.78, 5.55, 1.62),
        (-2.45, 7.65, 1.42), (-2.45, 7.95, 1.42),
    )):
        make_box(f"RepairBay_CargoCrate_{p_i+1}", (0.22, 0.22, 0.18), (px, py, pz), uv_patch=UV_PATCH["copper"] if p_i % 2 == 0 else UV_PATCH["cargo_white"], mat=mat, col=col, parent=rep_grp, mirror_x=False)

    for s_i, sy in enumerate((5.85, 6.95, 8.05)):
        make_box(f"RepairBay_WallShelf_R_{s_i+1}", (0.24, 0.68, 0.68), (-3.10, sy, 1.66), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=rep_grp, mirror_x=False)
        make_box(f"RepairBay_WallShelf_L_{s_i+1}", (0.24, 0.68, 0.68), (3.10, sy, 1.66), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=rep_grp, mirror_x=False)

    # ==========================================================================
    # 2. Solid Enclosed Ventral Engine Hull (Ventral View)
    # ==========================================================================
    make_chamfered_y_loft(
        "Aft_VentralEngineHull",
        [(4.75,  2.65, 0.00, 1.30, 0.08, 0.60),
         (8.95,  2.42, 0.04, 1.32, 0.08, 0.54),
         (13.80, 1.98, 0.42, 1.38, 0.08, 0.42)],
        x_center=0.0, uv_patch=UV_PATCH["hull_mid"], uv_scale=0.16,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    make_box("Aft_VentralCenterHatch", (2.35, 2.85, 0.14), (0.0, 7.05, 0.02), uv_patch=UV_PATCH["hull_light"], mat=mat, col=col, parent=grp)
    for r_i, rx in enumerate((-1.15, -0.38, 0.38, 1.15)):
        make_box(f"Aft_VentralCoolingRib_{r_i+1}", (0.24, 4.80, 0.18), (rx, 12.10, 0.42), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False)

    # ==========================================================================
    # 3. Aft Side Reactor Sponsons
    # ==========================================================================
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_chamfered_y_loft(
            f"Aft_SideReactorSponson_{side_name}",
            [(5.25, sx * 3.65, sx * 4.30, 1.35, 4.84, 0.32, 0.32),
             (8.55, sx * 3.65, sx * 4.34, 1.38, 4.86, 0.34, 0.32),
             (9.35, sx * 3.15, sx * 3.96, 1.48, 4.70, 0.30, 0.30)],
            uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=grp, mirror_x=False,
        )
        make_box(f"Aft_SponsonBand_{side_name}", (0.20, 2.45, 1.90), (sx * 4.36, 6.95, 3.10), uv_patch=UV_PATCH["hull_light"], mat=mat, col=col, parent=grp, mirror_x=False)
        for r_i, ry in enumerate((5.75, 8.15)):
            make_box(f"Aft_SponsonRib_{side_name}_{r_i+1}", (0.24, 0.42, 2.75), (sx * 4.36, ry, 3.10), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False)

    # ==========================================================================
    # 4. HOLLOW 2-STORY DUPLEX COMMAND BRIDGE & COCKPIT (Y = +5.70..+9.55, Z = 5.26..7.34m)
    #    - Lower Bridge Sub-Deck (Z = 5.38..6.04m): Tactical Briefing & Ops Deck + Stairs
    #    - Upper Bridge Cockpit (Z = 6.08..6.82m): Panoramic Wrap-Around Helm, 4x 1/5-scale
    #      Seats, Central Octagonal Holo-Table, Mezzanine Railings & Open Stairwell!
    # ==========================================================================
    make_chamfered_y_loft(
        "Bridge_FloorDeckBase",
        [(5.70, 2.25, 5.26, 5.38, 0.08, 0.06),
         (6.25, 2.42, 5.26, 5.38, 0.08, 0.06),
         (9.00, 2.42, 5.26, 5.38, 0.08, 0.06),
         (9.55, 2.08, 5.26, 5.38, 0.08, 0.06)],
        x_center=0.0, uv_patch=UV_PATCH["hull_light"], uv_scale=0.16,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_chamfered_y_loft(
            f"Bridge_LowerSideWall_{side_name}",
            [(5.75, sx * 1.58, sx * 2.25, 5.36, 6.08, 0.24, 0.04),
             (6.25, sx * 1.58, sx * 2.42, 5.36, 6.20, 0.28, 0.04),
             (9.00, sx * 1.58, sx * 2.42, 5.36, 6.20, 0.28, 0.04),
             (9.50, sx * 1.58, sx * 2.08, 5.36, 6.00, 0.22, 0.04)],
            uv_patch=UV_PATCH["hull_light"], uv_scale=0.16,
            mat=mat, col=col, parent=grp, mirror_x=False,
        )
        make_box(f"Bridge_UpperSideSill_{side_name}", (0.20, 2.66, 0.30), (sx * 1.68, 7.52, 6.30), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=grp, mirror_x=False)
    make_chamfered_y_loft(
        "Bridge_FrontLowerWall",
        [(5.70, 1.66, 5.36, 6.08, 0.24, 0.04),
         (6.32, 1.66, 5.36, 6.42, 0.14, 0.04)],
        x_center=0.0, uv_patch=UV_PATCH["hull_light"], uv_scale=0.16,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    make_chamfered_y_loft(
        "Bridge_RearBulkheadWall",
        [(8.74, 1.78, 5.36, 6.84, 0.14, 0.04),
         (9.55, 2.06, 5.36, 6.00, 0.24, 0.04)],
        x_center=0.0, uv_patch=UV_PATCH["hull_mid"], uv_scale=0.16,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )

    # Transparent Tinted Bridge Viewport Glass + Window Mullions
    make_box("Bridge_FrontViewportGlass", (3.28, 0.04, 0.42), (0.0, 6.26, 6.62), uv_patch=None, mat=glass_mat, col=col, parent=grp)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_box(f"Bridge_SideViewportGlass_{side_name}", (0.04, 2.48, 0.42), (sx * 1.66, 7.50, 6.62), uv_patch=None, mat=glass_mat, col=col, parent=grp, mirror_x=False)
    for mx in (-1.64, -1.12, -0.56, 0.0, 0.56, 1.12, 1.64):
        make_box(f"Bridge_FrontMullion_{mx:+.2f}", (0.09, 0.13, 0.44), (mx, 6.24, 6.62), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        for my in (6.72, 7.50, 8.28):
            make_box(f"Bridge_SideMullion_{side_name}_{my:.2f}", (0.13, 0.09, 0.44), (sx * 1.70, my, 6.62), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False)

    # ==========================================================================
    # 4d. INTERIOR: 2-STORY DUPLEX COMMAND BRIDGE (Bridge_Interior_Group, 1/5 SCALE!)
    # ==========================================================================
    br_grp = create_empty("Bridge_Interior_Group", (0.0, 0.0, 0.0), parent=grp, col=col)

    # --- BRIDGE LEVEL 1 (LOWER OPS / BRIEFING SUB-DECK, Z = 5.38..6.04m) ---
    make_box("Bridge_L1_FloorMat", (3.08, 2.36, 0.03), (0.0, 7.52, 5.395), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=br_grp)
    # Lower briefing tactical holo-table + 4 micro-scale briefing chairs
    make_cyl("Bridge_L1_HoloBase", 0.22, 0.25, 0.16, 8, (-0.35, 7.20, 5.49), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=br_grp)
    make_cyl("Bridge_L1_HoloTop",  0.23, 0.23, 0.02, 8, (-0.35, 7.20, 5.58), uv_patch=UV_PATCH["thruster_blue"], mat=mat, col=col, parent=br_grp)
    for c_i, (cx, cy, cyaw) in enumerate(((-0.72, 7.20, 90.0), (0.02, 7.20, -90.0), (-0.35, 6.82, 180.0), (-0.35, 7.58, 0.0))):
        add_chair(f"Bridge_L1_Chair_{c_i+1}", cx, cy, 5.41, cyaw, br_grp)
    # Wall server racks & tactical comms desks on lower bridge deck
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        for s_k, sy in enumerate((6.85, 7.55, 8.25)):
            make_box(f"Bridge_L1_ServerRack_{side_name}_{s_k+1}", (0.20, 0.42, 0.54), (sx * 1.44, sy, 5.68), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=br_grp, mirror_x=False)
            make_box(f"Bridge_L1_RackLED_{side_name}_{s_k+1}", (0.04, 0.28, 0.05), (sx * 1.33, sy, 5.82), uv_patch=UV_PATCH["amber_core"] if s_k == 1 else UV_PATCH["thruster_blue"], mat=mat, col=col, parent=br_grp, mirror_x=False)

    # --- BRIDGE LEVEL 2 (UPPER FLIGHT COCKPIT MEZZANINE FLOOR, Z = 6.06..6.82m) ---
    # Front panoramic cockpit floor + left rear balcony (leaves right-rear stairwell open!)
    make_box("Bridge_L2_CockpitFloor_Front", (3.12, 1.56, 0.06), (0.0, 7.12, 6.05), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=br_grp)
    make_box("Bridge_L2_CockpitFloor_AftR",  (2.10, 0.84, 0.06), (-0.50, 8.30, 6.05), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=br_grp)
    # Staircase connecting Bridge Level 1 (Z=5.41) up to Upper Cockpit Level 2 (Z=6.08)
    add_stairs("Bridge_DuplexStairs", (1.02, 8.58, 5.41), (1.02, 7.92, 6.08), 0.36, 8, br_grp)
    # Mezzanine safety railings around the open duplex stairwell!
    add_railing("Bridge_L2_StairRail_Fwd", (0.58, 7.88, 6.08), (1.52, 7.88, 6.08), 0.16, 4, br_grp)
    add_railing("Bridge_L2_StairRail_In",  (0.58, 7.88, 6.08), (0.58, 8.68, 6.08), 0.16, 4, br_grp)

    # Central Octagonal Tactical Holo-Table (matches top-right inset of image_cdfdad.jpg!)
    make_cyl("Bridge_L2_HoloPedestal", 0.24, 0.28, 0.18, 8, (0.0, 7.26, 6.17), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=br_grp)
    make_cyl("Bridge_L2_HoloScreen",   0.25, 0.25, 0.025, 8, (0.0, 7.26, 6.27), uv_patch=UV_PATCH["thruster_blue"], mat=mat, col=col, parent=br_grp)
    make_cyl("Bridge_L2_HoloBeam",     0.06, 0.14, 0.14, 8, (0.0, 7.26, 6.36), uv_patch=UV_PATCH["thruster_blue"], mat=mat, col=col, parent=br_grp)

    # Wrap-Around Panoramic Cockpit Helm Consoles + 1/5-Scale Crew Chairs (4 front + 2 side!)
    make_box("Bridge_L2_HelmCenter", (0.96, 0.22, 0.20), (0.0, 6.46, 6.18), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=br_grp)
    make_box("Bridge_L2_HelmScreen_C", (0.76, 0.04, 0.10), (0.0, 6.44, 6.32), (math.radians(30.0), 0.0, 0.0), uv_patch=UV_PATCH["thruster_blue"], mat=mat, col=col, parent=br_grp)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        # Angled forward-quarter flight consoles
        make_box(f"Bridge_L2_HelmWing_{side_name}", (0.72, 0.22, 0.20), (sx * 0.92, 6.56, 6.18), (0.0, 0.0, sx * math.radians(-22.0)), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=br_grp, mirror_x=False)
        make_box(f"Bridge_L2_HelmScreen_{side_name}", (0.58, 0.04, 0.10), (sx * 0.90, 6.54, 6.32), (math.radians(30.0), 0.0, sx * math.radians(-22.0)), uv_patch=UV_PATCH["amber_core"] if sx < 0 else UV_PATCH["thruster_blue"], mat=mat, col=col, parent=br_grp, mirror_x=False)
        # Side panoramic consoles under side windows
        make_box(f"Bridge_L2_SideConsole_{side_name}", (0.20, 0.88, 0.20), (sx * 1.44, 7.30, 6.18), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=br_grp, mirror_x=False)
        make_box(f"Bridge_L2_SideScreen_{side_name}", (0.04, 0.72, 0.10), (sx * 1.36, 7.30, 6.32), (0.0, sx * math.radians(-26.0), 0.0), uv_patch=UV_PATCH["thruster_blue"], mat=mat, col=col, parent=br_grp, mirror_x=False)
        # Compact 1/5-scale Pilot, Nav & Side Operator Chairs
        add_chair(f"Bridge_L2_PilotChair_{side_name}",  sx * 0.32, 6.72, 6.08, 0.0, br_grp)
        add_chair(f"Bridge_L2_NavChair_{side_name}",    sx * 0.88, 6.84, 6.08, sx * -20.0, br_grp)
        add_chair(f"Bridge_L2_SideChair_{side_name}",   sx * 1.18, 7.30, 6.08, sx * -90.0, br_grp)

    # Elevated Captain's Command Chair behind the central Holo-Table
    make_box("Bridge_L2_CaptainDais", (0.48, 0.42, 0.05), (-0.15, 7.82, 6.105), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=br_grp)
    add_chair("Bridge_L2_CaptainChair", -0.15, 7.82, 6.13, 0.0, br_grp)
    # Overhead status monitors tucked under the front brow
    for ox in (-0.42, 0.42):
        make_box(f"Bridge_L2_OverheadScreen_{ox:+.2f}", (0.28, 0.04, 0.11), (ox, 6.48, 6.74), (math.radians(-20.0), 0.0, 0.0), uv_patch=UV_PATCH["thruster_blue"], mat=mat, col=col, parent=br_grp)

    # ==========================================================================
    # 4e. Removable Bridge Roof Armor & Exterior Comms/Radar Spire
    # ==========================================================================
    bridge_roof_grp = create_empty("Bridge_Roof_Group", (0.0, 0.0, 0.0), parent=grp, col=col)
    bridge_roof = make_chamfered_y_loft(
        "Bridge_RoofArmor",
        [(6.04, 1.88, 6.82, 7.22, 0.22, 0.05),
         (6.36, 1.96, 6.82, 7.34, 0.24, 0.05),
         (8.78, 1.96, 6.82, 7.34, 0.24, 0.05),
         (9.08, 1.74, 6.82, 7.16, 0.20, 0.05)],
        x_center=0.0, uv_patch=UV_PATCH["hull_light"], uv_scale=0.18,
        mat=mat, col=col, parent=bridge_roof_grp, mirror_x=True,
    )
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_box(f"Bridge_SideSensorWinglet_{side_name}", (1.00, 0.36, 0.12), (sx * 2.34, 7.55, 7.10), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=bridge_roof_grp, mirror_x=False)
    make_cyl("Bridge_RoofRadarBase", 0.78, 0.62, 0.26, 12, (0.0, 7.50, 7.46), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=bridge_roof_grp)
    make_cyl("Bridge_RoofRadarDome", 0.56, 0.30, 0.22, 12, (0.0, 7.50, 7.68), uv_patch=UV_PATCH["hull_light"], mat=mat, col=col, parent=bridge_roof_grp)
    make_box("Bridge_RoofSensorBox", (0.98, 0.72, 0.24), (0.0, 8.38, 7.45), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=bridge_roof_grp)
    make_cyl("Bridge_CommsMast_Main", 0.070, 0.024, 1.52, 6, (-1.10, 6.95, 7.34 + 0.76), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=bridge_roof_grp)
    make_box("Bridge_CommsMast_Crossbar", (0.56, 0.06, 0.06), (-1.10, 6.95, 8.38), uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=bridge_roof_grp, mirror_x=False)
    make_cyl("Bridge_CommsMast_Sec", 0.052, 0.020, 1.02, 6, (1.06, 8.20, 7.34 + 0.51), uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=bridge_roof_grp)

    if CUTAWAY_ROOF_HIDE:
        bridge_roof.hide_viewport = True
        for child in bridge_roof_grp.children:
            child.hide_viewport = True

    return grp


# ==============================================================================
# MODULE 5: SOLID STERN TRANSOM & 4 ENLARGED OCTAGONAL ENGINES (ZERO FLOATING!)
# ==============================================================================
def build_octagonal_prismatic_engines(mat, col, parent):
    grp = create_empty("Octagonal_Prismatic_Engines_Group", (0.0, 0.0, 0.0), parent=parent, col=col)

    # 1. SLIM CENTRAL STERN ENGINEERING SPINE (steps sharply inward behind the bridge:
    #    half_w = 2.42 -> 2.30 -> 2.12m, creating a clean ~0.95m separation channel
    #    between the slim stern hull and the 4 outboard octagonal thruster pods!)
    make_chamfered_y_loft(
        "Stern_SolidCentralCore",
        [(9.85,  2.42, 0.85, 5.10, 0.32, 0.32),
         (14.70, 2.30, 0.96, 5.02, 0.34, 0.34),
         (15.30, 2.12, 1.08, 4.90, 0.32, 0.32)],
        x_center=0.0, uv_patch=UV_PATCH["hull_mid"], uv_scale=0.16,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )

    # Dorsal recessed mechanical deck & twin slender inner manifold tubes on the slim stern spine
    make_box(
        "Stern_DorsalMechDeck",
        size=(2.10, 4.70, 0.22), location=(0.0, 12.45, 5.04),
        uv_patch=UV_PATCH["louver_vent"], uv_scale=0.35,
        mat=mat, col=col, parent=grp,
    )
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_oct_prism_y(
            f"Stern_InnerManifoldTube_{side_name}",
            stations=[
                (9.75,  0.38, 0.36),
                (14.55, 0.38, 0.36),
                (15.05, 0.28, 0.26),
            ],
            x_center=sx * 1.56, z_center=5.06,
            uv_patch=UV_PATCH["hull_light"], uv_scale=0.22,
            mat=mat, col=col, parent=grp,
        )

    # 2. FLUSH REAR TRANSOM MECHANICAL BULKHEAD (compact & tall, matching Rear View ref!)
    make_chamfered_y_loft(
        "Stern_RearTransomCap",
        [(15.05, 1.32, 1.18, 4.80, 0.30, 0.30),
         (15.65, 1.22, 1.30, 4.68, 0.28, 0.28)],
        x_center=0.0, uv_patch=UV_PATCH["hull_light"], uv_scale=0.18,
        mat=mat, col=col, parent=grp, mirror_x=True,
    )
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_box(
            f"Stern_TransomVertRib_{side_name}",
            size=(0.28, 0.30, 3.12), location=(sx * 0.78, 15.62, 3.00),
            uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=grp, mirror_x=False,
        )
        # Flush recessed exhaust louver banks seated cleanly on the slim stern transom (X = +/-1.68)
        make_box(
            f"Stern_FlushLouverBank_{side_name}",
            size=(0.56, 0.24, 2.85), location=(sx * 1.68, 15.24, 3.00),
            uv_patch=UV_PATCH["louver_vent"], uv_scale=0.36,
            mat=mat, col=col, parent=grp, mirror_x=False,
        )
        for l_i in range(6):
            lz = 1.88 + l_i * 0.45
            make_box(
                f"Stern_FlushLouverVane_{side_name}_{l_i+1}",
                size=(0.48, 0.22, 0.09), location=(sx * 1.68, 15.34, lz),
                rotation=(math.radians(-14.0), 0.0, 0.0),
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
            )

    for b_tag, rot_y in (("DiagA", math.radians(45.0)), ("DiagB", math.radians(-45.0))):
        make_box(
            f"Stern_TransomXBrace_{b_tag}",
            size=(1.95, 0.22, 0.24), location=(0.0, 15.64, 3.00),
            rotation=(0.0, rot_y, 0.0),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp,
        )

    make_oct_prism_y(
        "Stern_CenterPortHousing",
        stations=[
            (15.52, 0.62, 0.62),
            (15.92, 0.52, 0.52),
        ],
        x_center=0.0, z_center=3.00,
        uv_patch=UV_PATCH["hull_dark"], uv_scale=0.24,
        mat=mat, col=col, parent=grp,
    )
    make_oct_prism_y(
        "Stern_CenterPortCore",
        stations=[
            (15.86, 0.30, 0.30),
            (15.96, 0.22, 0.22),
        ],
        x_center=0.0, z_center=3.00,
        uv_patch=UV_PATCH["amber_core"], uv_scale=0.25,
        mat=mat, col=col, parent=grp,
    )

    # 3. FOUR SEPARATED OUTBOARD 2x2 EQUILATERAL OCTAGONAL PRISMATIC THRUSTERS
    #    Center nx = +/-4.45, equilateral octagon rx = 1.18, rz = 1.14 -> inner face at +/-3.27m,
    #    leaving a distinct ~0.95m separation channel from the slim stern core (+/-2.30m),
    #    bridged ONLY by compact recessed structural mounting struts!
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        nx = sx * 4.45

        # Compact recessed horizontal mounting struts (connects pods solidly without filling the gap!)
        for s_tag, sz in (("Upper", 4.52), ("Lower", 2.08)):
            make_box(
                f"Engine_MountStrut_{side_name}_{s_tag}",
                size=(1.45, 2.80, 0.58), location=(sx * 2.90, 12.15, sz),
                uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
            )
        # Forward structural collar arm linking front of engine stack to aft hull shoulder
        make_chamfered_y_loft(
            f"Engine_ForwardRootArm_{side_name}",
            [(9.45,  sx * 2.35, sx * 3.85, 1.55, 4.75, 0.30, 0.30),
             (10.75, sx * 2.35, sx * 3.55, 1.75, 4.65, 0.28, 0.28)],
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
        )

        # Inter-nacelle spacer & copper conduit tucked cleanly between upper & lower octagons
        make_box(
            f"Engine_StackBridge_{side_name}",
            size=(1.48, 4.10, 0.36), location=(nx, 12.60, 3.30),
            uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
        )
        make_cyl(
            f"Engine_CopperConduit_{side_name}", radius_bottom=0.13, radius_top=0.13, depth=3.55,
            segments=8, location=(nx + sx * 0.88, 12.65, 3.30),
            rotation=(math.radians(90.0), 0.0, 0.0),
            uv_patch=UV_PATCH["copper"], mat=mat, col=col, parent=grp,
        )

        for tier_name, nz in (("Upper", 4.58), ("Lower", 2.02)):
            tag = f"Engine_OctPod_{side_name}_{tier_name}"

            # 3a. Distinct Self-Contained Equilateral Octagonal Armored Nacelle Housing
            make_oct_prism_y(
                f"{tag}_Housing",
                stations=[
                    (10.15, 0.92, 0.88),
                    (10.65, 1.18, 1.14),
                    (14.65, 1.18, 1.14),
                    (14.95, 1.08, 1.04),
                ],
                x_center=nx, z_center=nz,
                uv_patch=UV_PATCH["hull_light"], uv_scale=0.18,
                mat=mat, col=col, parent=grp,
            )

            # 3b. Heavy Dark Octagonal Collar Ring
            make_oct_prism_y(
                f"{tag}_Collar",
                stations=[
                    (14.80, 1.13, 1.09),
                    (15.20, 1.13, 1.09),
                ],
                x_center=nx, z_center=nz,
                uv_patch=UV_PATCH["hull_dark"], uv_scale=0.22,
                mat=mat, col=col, parent=grp,
            )

            # 3c. Longitudinal Armored Structural Ribs
            for r_tag, rx_off, rz_off, r_sz in (
                ("Top", 0.0,        1.10, (0.42, 3.75, 0.14)),
                ("Bot", 0.0,       -1.10, (0.42, 3.75, 0.14)),
                ("Out", sx * 1.14,  0.0,  (0.14, 3.75, 0.40)),
                ("In", -sx * 1.14,  0.0,  (0.14, 3.75, 0.40)),
            ):
                make_box(
                    f"{tag}_Rib_{r_tag}",
                    size=r_sz, location=(nx + rx_off, 12.65, nz + rz_off),
                    uv_patch=UV_PATCH["hull_mid"], mat=mat, col=col, parent=grp, mirror_x=False,
                )

            # 3d. Crisp Dark Hollow Equilateral Octagonal Exhaust Bell (Y = +15.10..16.75)
            make_hollow_oct_nozzle_y(
                f"{tag}_HollowNozzle",
                outer_stations=[
                    (15.10, 1.08, 1.04),
                    (15.85, 1.03, 0.99),
                    (16.75, 0.94, 0.90),
                ],
                inner_stations=[
                    (15.32, 0.78, 0.74),
                    (16.10, 0.80, 0.76),
                    (16.75, 0.76, 0.72),
                ],
                x_center=nx, z_center=nz,
                uv_patch=UV_PATCH["nozzle_metal"], uv_scale=0.22,
                mat=mat, col=col, parent=grp,
            )

            # 3e. Recessed Blue-Cyan Ion Plasma Ring + Dark Stator Turbine Hub
            make_oct_prism_y(
                f"{tag}_IonPlasmaRing",
                stations=[
                    (15.36, 0.72, 0.69),
                    (15.52, 0.72, 0.69),
                ],
                x_center=nx, z_center=nz,
                uv_patch=UV_PATCH["thruster_blue"], uv_scale=0.25,
                mat=mat, col=col, parent=grp,
            )
            make_oct_prism_y(
                f"{tag}_InnerTurbineHub",
                stations=[
                    (15.40, 0.46, 0.44),
                    (15.82, 0.34, 0.32),
                ],
                x_center=nx, z_center=nz,
                uv_patch=UV_PATCH["cavity_dark"], uv_scale=0.25,
                mat=mat, col=col, parent=grp,
            )
            for v_k in range(4):
                ang = math.radians(v_k * 45.0)
                make_box(
                    f"{tag}_StatorVane_{v_k+1}",
                    size=(1.42, 0.14, 0.08), location=(nx, 15.64, nz),
                    rotation=(0.0, ang, 0.0),
                    uv_patch=UV_PATCH["hull_dark"], mat=mat, col=col, parent=grp, mirror_x=False,
                )

    return grp


# ==============================================================================
# OPTIONAL STUDIO LIGHTING
# ==============================================================================
def add_studio_lights(col):
    light_specs = [
        ("EXODUS_Key_Light",  "AREA", ( 22.0, -24.0, 26.0), 12000.0, 14.0),
        ("EXODUS_Fill_Light", "AREA", (-24.0, -14.0, 14.0),  4500.0, 16.0),
        ("EXODUS_Rim_Light",  "AREA", (  0.0,  26.0, 18.0),  6500.0, 14.0),
    ]
    for name, ltype, loc, energy, size in light_specs:
        ldata = bpy.data.lights.new(name=name, type=ltype)
        ldata.energy = energy
        ldata.size = size
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        lobj.location = Vector(loc)
        direction = Vector((0.0, 0.0, 3.2)) - lobj.location
        lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        col.objects.link(lobj)


# ==============================================================================
# MAIN ENTRYPOINT
# ==============================================================================
def build_exodus_flagship():
    col = get_or_create_collection(COLLECTION_NAME, clear=CLEAR_EXISTING)
    atlas_mat = build_uv_atlas_material()
    glass_mat = build_bridge_glass_material()

    root = create_empty("EXODUS_Flagship_Root", (0.0, 0.0, 0.0), parent=None, col=col)

    build_forward_armored_hull(atlas_mat, col, root)
    build_he3_cargo_bays(atlas_mat, col, root)
    build_midship_open_station_well(atlas_mat, col, root)
    build_aft_hull_and_command_bridge(atlas_mat, glass_mat, col, root)
    build_octagonal_prismatic_engines(atlas_mat, col, root)

    if ADD_STUDIO_LIGHTING:
        add_studio_lights(col)

    if EXPORT_GLB_PATH:
        bpy.ops.object.select_all(action="DESELECT")
        for obj in col.objects:
            obj.select_set(True)
        bpy.ops.export_scene.gltf(
            filepath=EXPORT_GLB_PATH,
            use_selection=True,
            export_format="GLB",
        )

    total_polys = sum(len(o.data.polygons) for o in col.objects if o.type == "MESH")
    total_tris = sum(sum(max(1, len(p.vertices) - 2) for p in o.data.polygons)
                     for o in col.objects if o.type == "MESH")
    print(f"[OK] EXODUS Modular Mothership (Rebuilt Sleek Volume) generated in '{COLLECTION_NAME}' "
          f"({len(col.objects)} objects, {total_polys} faces, {total_tris} tris | "
          f"~34.1m L x 10.8m W x 8.8m H).")
    return root


if __name__ == "__main__":
    build_exodus_flagship()