"""
EN06-A: TWIN-PRONG INTERCEPTOR — Low-Poly Sci-Fi Fighter (Blender 3.6 ~ 4.x)
=============================================================================
Faithfully models the 5-view twin-prong interceptor concept sheet designed to
launch from the EN06 Battlecruiser's hangars and central catapult runway:
  - Sleek twin forward-fork prongs tapering to razor wedge tips with recessed
    laser cannons, forward-pointing orange chevron markings & cyan nav lights
  - Faceted central dorsal spine with transverse orange armor band & dorsal hatch
  - Recessed (음각) multi-pane dark glass cockpit canopy tucked between the forks,
    flanked by louvered front air intakes & a glowing cyan belly light
  - Twin chamfered outer side pods with orange front bands & recessed rear vents
  - Large hollow rear main thruster bell with glowing cyan outer ring & core

Dimensions (at SCALE = 1.0, sized to fit cleanly inside EN06 Battlecruiser):
  - Length: ~3.45 m (Y = -2.08 gun tips to +1.37 thruster exit)
  - Wingspan: ~2.52 m (X = -1.26 to +1.26 across outer side pods)
  - Height: ~0.92 m (Z = 0.00 belly to 0.92 spine crest)

Usage:
  1. Open Blender -> Scripting workspace -> Open or paste this script -> Run Script (Alt+P)
  2. Re-running safely replaces only the 'EN06_Interceptor' collection (won't delete EN06_Battlecruiser!).
"""

import math
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

# ==============================================================================
# USER CONFIGURATION
# ==============================================================================
COLLECTION_NAME = "EN06_Interceptor"
CLEAR_EXISTING = True       # Only removes previous 'EN06_Interceptor' collection
SCALE = 1.0                 # 1.0 fits inside EN06 Battlecruiser hangars & catapult
ADD_STUDIO_LIGHTING = False # Set True to add neutral 3-point lighting
EXPORT_GLB_PATH = ""        # e.g. "/path/to/en06_interceptor.glb" (empty = skip)


# ==============================================================================
# COLOR PALETTE (Matches concept sheet; swap accent_orange -> #F19DA3 for EN06 pink)
# ==============================================================================
def hex_to_linear_rgba(hex_str: str, alpha: float = 1.0):
    hex_str = hex_str.lstrip("#")
    r = int(hex_str[0:2], 16) / 255.0
    g = int(hex_str[2:4], 16) / 255.0
    b = int(hex_str[4:6], 16) / 255.0

    def srgb_to_lin(c: float) -> float:
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    return (srgb_to_lin(r), srgb_to_lin(g), srgb_to_lin(b), alpha)


PALETTE = {
    # key: (name, hex_color, metallic, roughness, emission_strength)
    "hull_white":    ("Mat_INT_Hull_White",    "#D8DCE0", 0.08, 0.50, 0.0),
    "hull_gray":     ("Mat_INT_Hull_Gray",     "#6E7780", 0.22, 0.52, 0.0),
    "hull_dark":     ("Mat_INT_Hull_Dark",     "#3A414A", 0.38, 0.46, 0.0),
    "cavity_dark":   ("Mat_INT_Cavity_Dark",   "#1B2026", 0.15, 0.35, 0.0),
    "canopy_glass":  ("Mat_INT_Canopy_Glass",  "#232A32", 0.25, 0.14, 0.0),
    "accent_orange": ("Mat_INT_Accent_Orange", "#E87A24", 0.05, 0.45, 0.0),
    "glow_cyan":     ("Mat_INT_Glow_Cyan",     "#8CF4FF", 0.00, 0.18, 4.5),
}


# ==============================================================================
# SCENE & MATERIAL HELPERS
# ==============================================================================
def get_or_create_collection(name: str, clear: bool = True):
    if name in bpy.data.collections:
        col = bpy.data.collections[name]
        if clear:
            for obj in list(col.objects):
                bpy.data.objects.remove(obj, do_unlink=True)
        return col
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def build_materials():
    mats = {}
    for key, (mat_name, hex_col, metallic, roughness, em_strength) in PALETTE.items():
        mat = bpy.data.materials.get(mat_name)
        if mat is None:
            mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        if bsdf is None:
            nt.nodes.clear()
            bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
            out = nt.nodes.new("ShaderNodeOutputMaterial")
            nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        rgba = hex_to_linear_rgba(hex_col)
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness

        if em_strength > 0.0:
            em_input = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
            if em_input is not None:
                em_input.default_value = rgba
            em_str = bsdf.inputs.get("Emission Strength")
            if em_str is not None:
                em_str.default_value = em_strength

        mats[key] = mat
    return mats


def create_empty(name: str, location=(0.0, 0.0, 0.0), parent=None, col=None):
    emp = bpy.data.objects.new(name, None)
    emp.empty_display_type = "PLAIN_AXES"
    emp.empty_display_size = 0.15
    emp.location = Vector(location)
    col.objects.link(emp)
    if parent is not None:
        emp.parent = parent
    return emp


def finalize_bmesh(name: str, bm: bmesh.types.BMesh, mat, col, parent=None, location=(0.0, 0.0, 0.0)):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = False  # Crisp low-poly faceted flat shading
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(location)
    if mat is not None:
        obj.data.materials.append(mat)
    col.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


# ==============================================================================
# AXIS-SAFE LOW-POLY BMESH PRIMITIVES (ZERO EULER SKEW, ZERO Z-FIGHTING!)
# ==============================================================================
def make_beveled_box(
    name: str,
    size=(1.0, 1.0, 1.0),
    location=(0.0, 0.0, 0.0),
    rotation=(0.0, 0.0, 0.0),
    bevel: float = 0.0,
    mat=None,
    col=None,
    parent=None,
):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=min(bevel, min(sx, sy, sz) * 0.35),
            segments=1,
            affect="EDGES",
            clamp_overlap=True,
        )
    rot_mat = Euler(rotation, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=rot_mat, verts=bm.verts)
    return finalize_bmesh(name, bm, mat, col, parent, location)


def make_cylinder(
    name: str,
    radius_bottom: float = 0.1,
    radius_top: float = 0.1,
    depth: float = 0.5,
    segments: int = 8,
    location=(0.0, 0.0, 0.0),
    rotation=(0.0, 0.0, 0.0),
    roll: float = 0.0,
    bevel: float = 0.0,
    mat=None,
    col=None,
    parent=None,
):
    """Strictly applies local-Z roll BEFORE world XYZ rotation so Y-aligned cylinders NEVER skew."""
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=radius_bottom,
        radius2=radius_top,
        depth=depth,
    )
    if bevel > 0.0:
        cap_edges = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4]
        bmesh.ops.bevel(
            bm,
            geom=cap_edges,
            offset=min(bevel, depth * 0.22),
            segments=1,
            affect="EDGES",
            clamp_overlap=True,
        )
    if roll != 0.0:
        roll_mat = Euler((0.0, 0.0, roll), "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(bm, matrix=roll_mat, verts=bm.verts)
    rot_mat = Euler(rotation, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=rot_mat, verts=bm.verts)
    return finalize_bmesh(name, bm, mat, col, parent, location)


def make_polygon_loft_y(name: str, rings_pts, mat=None, col=None, parent=None):
    """
    Closed faceted loft along Y from arbitrary matching N-point cross-section rings.
    Each ring is a list of N (x, y, z) tuples ordered consistently around the cross-section.
    """
    bm = bmesh.new()
    bm_rings = [[bm.verts.new(p) for p in ring] for ring in rings_pts]
    n = len(bm_rings[0])
    for r_idx in range(len(bm_rings) - 1):
        r0, r1 = bm_rings[r_idx], bm_rings[r_idx + 1]
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    bm.faces.new(list(reversed(bm_rings[0])))
    bm.faces.new(bm_rings[-1])
    return finalize_bmesh(name, bm, mat, col, parent)


def make_hollow_ring_y(
    name: str,
    y0: float,
    y1: float,
    r_out0: float,
    r_out1: float,
    r_in0: float,
    r_in1: float,
    segments: int = 12,
    center_xz=(0.0, 0.0),
    roll: float = 0.0,
    mat=None,
    col=None,
    parent=None,
):
    """True HOLLOW tapered polygonal ring/nozzle aligned along Y (zero Z-fighting!)."""
    cx, cz = center_xz
    bm = bmesh.new()

    def make_loop(y, r):
        verts = []
        for k in range(segments):
            ang = roll + (2.0 * math.pi * k) / segments
            verts.append(bm.verts.new((cx + r * math.cos(ang), y, cz + r * math.sin(ang))))
        return verts

    o0 = make_loop(y0, r_out0)
    o1 = make_loop(y1, r_out1)
    i0 = make_loop(y0, r_in0)
    i1 = make_loop(y1, r_in1)

    for k in range(segments):
        n = (k + 1) % segments
        bm.faces.new((o0[k], o0[n], o1[n], o1[k]))
        bm.faces.new((i1[k], i1[n], i0[n], i0[k]))
        bm.faces.new((i0[k], i0[n], o0[n], o0[k]))
        bm.faces.new((o1[k], o1[n], i1[n], i1[k]))

    return finalize_bmesh(name, bm, mat, col, parent)


def oct_ring(y, x_min, x_max, z_bot, z_top, ch_top_x, ch_top_z, ch_bot_x, ch_bot_z):
    """Helper to generate an 8-point chamfered cross-section ring at Y."""
    return [
        (x_min + ch_bot_x, y, z_bot),
        (x_max - ch_bot_x, y, z_bot),
        (x_max,            y, z_bot + ch_bot_z),
        (x_max,            y, z_top - ch_top_z),
        (x_max - ch_top_x, y, z_top),
        (x_min + ch_top_x, y, z_top),
        (x_min,            y, z_top - ch_top_z),
        (x_min,            y, z_bot + ch_bot_z),
    ]


# ==============================================================================
# MODULE 1: CENTRAL FUSELAGE, FACETED DORSAL SPINE & ORANGE ARMOR BAND
# ==============================================================================
def build_central_fuselage(mats, col, parent):
    grp = create_empty("Central_Fuselage_Group", (0.0, 0.0, 0.0), parent, col)

    # 1. Main Rear Faceted Dorsal Spine (Y = +0.02 to +0.96, rises to Z = 0.88)
    spine_rings = [
        oct_ring(0.02, -0.36, 0.36, 0.34, 0.84, 0.16, 0.14, 0.08, 0.08),
        oct_ring(0.32, -0.45, 0.45, 0.24, 0.90, 0.20, 0.18, 0.12, 0.10),
        oct_ring(0.72, -0.44, 0.44, 0.22, 0.86, 0.20, 0.18, 0.12, 0.10),
        oct_ring(0.96, -0.35, 0.35, 0.24, 0.76, 0.15, 0.15, 0.10, 0.10),
    ]
    make_polygon_loft_y("Fuselage_DorsalSpine", spine_rings, mat=mats["hull_gray"], col=col, parent=grp)

    # 2. Bold Transverse Orange Band wrapping across the Dorsal Spine (Y = +0.20 to +0.42)
    band_rings = [
        oct_ring(0.20, -0.435, 0.435, 0.31, 0.895, 0.19, 0.17, 0.10, 0.09),
        oct_ring(0.32, -0.462, 0.462, 0.25, 0.914, 0.20, 0.18, 0.12, 0.10),
        oct_ring(0.42, -0.458, 0.458, 0.24, 0.905, 0.20, 0.18, 0.12, 0.10),
    ]
    make_polygon_loft_y("Fuselage_OrangeBand", band_rings, mat=mats["accent_orange"], col=col, parent=grp)

    # Raised gray dorsal maintenance hatch nestled cleanly on top of the orange band
    make_beveled_box(
        "Fuselage_DorsalHatch",
        size=(0.24, 0.24, 0.06),
        location=(0.0, 0.31, 0.905),
        bevel=0.015,
        mat=mats["hull_gray"],
        col=col,
        parent=grp,
    )

    # 3. Thin Orange Longitudinal Accent Trim Strips along Rear Spine Sides
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_beveled_box(
            f"Spine_SideTrim_{side_name}",
            size=(0.03, 0.56, 0.05),
            location=(sx * 0.42, 0.64, 0.72),
            rotation=(math.radians(-6.0), sx * math.radians(38.0), 0.0),
            bevel=0.0,
            mat=mats["accent_orange"],
            col=col,
            parent=grp,
        )

    # 4. Faceted Dark-Charcoal Underbelly Keel (Y = -0.58 to +0.92, grounded cleanly near Z = 0.02)
    belly_rings = [
        oct_ring(-0.56, -0.20, 0.20, 0.12, 0.36, 0.05, 0.05, 0.06, 0.06),
        oct_ring(-0.22, -0.34, 0.34, 0.02, 0.38, 0.08, 0.06, 0.10, 0.08),
        oct_ring( 0.58, -0.40, 0.40, 0.02, 0.38, 0.08, 0.06, 0.12, 0.10),
        oct_ring( 0.92, -0.30, 0.30, 0.12, 0.36, 0.06, 0.06, 0.09, 0.08),
    ]
    make_polygon_loft_y("Fuselage_Underbelly", belly_rings, mat=mats["hull_dark"], col=col, parent=grp)

    # Recessed glowing cyan belly navigation light at front chin (clearly seen in Front & 3/4 views)
    make_beveled_box(
        "Belly_NavLight_Bezel",
        size=(0.14, 0.08, 0.06),
        location=(0.0, -0.50, 0.11),
        rotation=(math.radians(16.0), 0.0, 0.0),
        bevel=0.0,
        mat=mats["cavity_dark"],
        col=col,
        parent=grp,
    )
    make_beveled_box(
        "Belly_NavLight_Glow",
        size=(0.10, 0.04, 0.036),
        location=(0.0, -0.53, 0.105),
        rotation=(math.radians(16.0), 0.0, 0.0),
        bevel=0.0,
        mat=mats["glow_cyan"],
        col=col,
        parent=grp,
    )

    return grp


# ==============================================================================
# MODULE 2: RECESSED COCKPIT CANOPY & LOUVERED FRONT SHOULDER INTAKES
# ==============================================================================
def build_cockpit_and_intakes(mats, col, parent):
    grp = create_empty("Cockpit_Intakes_Group", (0.0, 0.0, 0.0), parent, col)

    # 1. Armored Lower Cockpit Nose Cowling (Y = -0.62 to +0.08)
    cowl_rings = [
        oct_ring(-0.62, -0.18, 0.18, 0.16, 0.42, 0.06, 0.08, 0.05, 0.06),
        oct_ring(-0.36, -0.27, 0.27, 0.12, 0.50, 0.08, 0.08, 0.06, 0.06),
        oct_ring( 0.08, -0.33, 0.33, 0.16, 0.50, 0.08, 0.06, 0.06, 0.06),
    ]
    make_polygon_loft_y("Cockpit_LowerCowling", cowl_rings, mat=mats["hull_dark"], col=col, parent=grp)

    # Light-gray faceted front nose armor cap on cockpit chin (visible in Front & Top views)
    nose_cap_rings = [
        oct_ring(-0.63, -0.15, 0.15, 0.24, 0.43, 0.05, 0.06, 0.04, 0.04),
        oct_ring(-0.46, -0.22, 0.22, 0.26, 0.49, 0.07, 0.06, 0.04, 0.04),
    ]
    make_polygon_loft_y("Cockpit_NoseCap", nose_cap_rings, mat=mats["hull_gray"], col=col, parent=grp)

    # 2. RECESSED Dark Glass Canopy Core (sits slightly inset behind canopy frame ribs!)
    glass_rings = [
        oct_ring(-0.45, -0.19, 0.19, 0.47, 0.52, 0.06, 0.02, 0.02, 0.02),
        oct_ring(-0.22, -0.24, 0.24, 0.48, 0.72, 0.09, 0.09, 0.02, 0.02),
        oct_ring( 0.08, -0.27, 0.27, 0.48, 0.80, 0.11, 0.10, 0.02, 0.02),
    ]
    make_polygon_loft_y("Cockpit_RecessedGlass", glass_rings, mat=mats["canopy_glass"], col=col, parent=grp)

    # 3. Crisp Raised Canopy Structural Frame Mullions (creates genuine recessed glass panes!)
    # Top roof spine bar
    make_beveled_box(
        "Canopy_Frame_RoofBar",
        size=(0.14, 0.34, 0.055),
        location=(0.0, -0.06, 0.79),
        rotation=(math.radians(14.0), 0.0, 0.0),
        bevel=0.01,
        mat=mats["hull_dark"],
        col=col,
        parent=grp,
    )
    # Front center windshield divider rib (sloped down to nose cap)
    make_beveled_box(
        "Canopy_Frame_CenterStrut",
        size=(0.042, 0.34, 0.045),
        location=(0.0, -0.34, 0.625),
        rotation=(math.radians(40.0), 0.0, 0.0),
        bevel=0.0,
        mat=mats["hull_dark"],
        col=col,
        parent=grp,
    )
    # Horizontal brow crossbar separating front windshield from upper skylight
    make_beveled_box(
        "Canopy_Frame_BrowBar",
        size=(0.44, 0.048, 0.048),
        location=(0.0, -0.22, 0.73),
        bevel=0.0,
        mat=mats["hull_dark"],
        col=col,
        parent=grp,
    )
    # Side canopy pillars (front angled A-pillars + rear B-pillars + lower sill rails)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_beveled_box(
            f"Canopy_Frame_APillar_{side_name}",
            size=(0.045, 0.34, 0.048),
            location=(sx * 0.20, -0.33, 0.61),
            rotation=(math.radians(38.0), sx * math.radians(18.0), sx * math.radians(-12.0)),
            bevel=0.0,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        make_beveled_box(
            f"Canopy_Frame_BPillar_{side_name}",
            size=(0.048, 0.055, 0.32),
            location=(sx * 0.24, -0.04, 0.64),
            rotation=(0.0, sx * math.radians(20.0), 0.0),
            bevel=0.0,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        make_beveled_box(
            f"Canopy_Frame_Sill_{side_name}",
            size=(0.055, 0.56, 0.045),
            location=(sx * 0.25, -0.18, 0.49),
            rotation=(0.0, 0.0, sx * math.radians(-8.0)),
            bevel=0.0,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )

    # 4. Inner Shoulder Cheeks & Recessed Louvered Front Intakes (between cockpit & prongs!)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        x_in = sx * 0.28
        x_out = sx * 0.56
        x0, x1 = min(x_in, x_out), max(x_in, x_out)

        # Sloped white shoulder fairing bridging cockpit to wing root
        cheek_rings = [
            oct_ring(-0.24, x0, x1, 0.24, 0.44, 0.04, 0.05, 0.04, 0.04),
            oct_ring( 0.08, x0, x1, 0.20, 0.58, 0.05, 0.08, 0.04, 0.05),
            oct_ring( 0.42, x0, x1, 0.20, 0.62, 0.05, 0.08, 0.04, 0.05),
        ]
        make_polygon_loft_y(f"Intake_ShoulderCheek_{side_name}", cheek_rings, mat=mats["hull_white"], col=col, parent=grp)

        # Dark recessed intake mouth cavity at front of shoulder cheek (Y = -0.26)
        make_beveled_box(
            f"Intake_Cavity_{side_name}",
            size=(0.24, 0.08, 0.16),
            location=(sx * 0.42, -0.25, 0.34),
            bevel=0.0,
            mat=mats["cavity_dark"],
            col=col,
            parent=grp,
        )
        # 3 crisp horizontal intake louver slats (zero bevel, matches Front view!)
        for s_idx, sz in enumerate((0.29, 0.34, 0.39)):
            make_beveled_box(
                f"Intake_Louver_{side_name}_{s_idx+1}",
                size=(0.23, 0.03, 0.018),
                location=(sx * 0.42, -0.285, sz),
                bevel=0.0,
                mat=mats["hull_dark"],
                col=col,
                parent=grp,
            )

    return grp


# ==============================================================================
# MODULE 3: TWIN FORWARD-FORK PRONGS, ORANGE ARROWS & RECESSED LASER CANNONS
# ==============================================================================
def build_twin_forward_prongs(mats, col, parent):
    grp = create_empty("Twin_Prongs_Group", (0.0, 0.0, 0.0), parent, col)

    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        # --- A. Main White Wing Shoulder & Mid-Prong Body (Y = -1.05 to +0.86) ---
        # Faceted, sharp-edged diamond/hex cross-section tapering cleanly forward!
        def prong_ring(y, x_in_abs, x_out_abs, z_bot, z_mid, z_top, x_ridge_abs):
            """6-point crisp low-poly airfoil/faceted prong cross-section."""
            pts = [
                (sx * x_in_abs,    y, z_bot),
                (sx * x_ridge_abs, y, z_bot - 0.02),
                (sx * x_out_abs,   y, z_mid),
                (sx * x_ridge_abs, y, z_top),
                (sx * x_in_abs,    y, z_top - 0.03),
                (sx * (x_in_abs - 0.03), y, z_mid),
            ]
            # Keep winding consistent across mirrored left/right sides
            return pts if sx > 0 else list(reversed(pts))

        white_prong_rings = [
            prong_ring(-1.05, 0.62, 0.84, 0.34, 0.40, 0.46, 0.74),
            prong_ring(-0.20, 0.56, 0.92, 0.28, 0.41, 0.56, 0.76),
            prong_ring( 0.35, 0.42, 0.98, 0.22, 0.42, 0.64, 0.72),
            prong_ring( 0.74, 0.38, 0.94, 0.22, 0.42, 0.62, 0.68),
            prong_ring( 0.88, 0.36, 0.82, 0.28, 0.42, 0.56, 0.60),
        ]
        make_polygon_loft_y(f"Prong_MainWhite_{side_name}", white_prong_rings, mat=mats["hull_white"], col=col, parent=grp)

        # --- B. Razor-Tapered Dark-Gray Forward Prong Tip (Y = -1.92 to -1.04) ---
        tip_prong_rings = [
            prong_ring(-1.92, 0.70, 0.80, 0.38, 0.40, 0.42, 0.75),
            prong_ring(-1.45, 0.66, 0.82, 0.36, 0.40, 0.44, 0.75),
            prong_ring(-1.04, 0.62, 0.84, 0.34, 0.40, 0.46, 0.74),
        ]
        make_polygon_loft_y(f"Prong_TipGray_{side_name}", tip_prong_rings, mat=mats["hull_gray"], col=col, parent=grp)

        # --- C. Dark Charcoal Underside Chin Armor on Prong (matches Side & 3/4 views) ---
        under_rings = [
            prong_ring(-1.55, 0.67, 0.81, 0.35, 0.37, 0.38, 0.74),
            prong_ring(-0.40, 0.59, 0.88, 0.25, 0.31, 0.34, 0.74),
            prong_ring( 0.42, 0.46, 0.90, 0.19, 0.26, 0.30, 0.70),
        ]
        make_polygon_loft_y(f"Prong_UnderArmor_{side_name}", under_rings, mat=mats["hull_dark"], col=col, parent=grp)

        # --- D. Bold Forward-Pointing Orange Arrow Stripe on Top of Each Prong ---
        # Longitudinal orange shaft running forward along upper ridge
        make_beveled_box(
            f"Prong_OrangeShaft_{side_name}",
            size=(0.075, 1.18, 0.022),
            location=(sx * 0.74, -0.52, 0.515),
            rotation=(math.radians(-6.4), sx * math.radians(-4.0), sx * math.radians(1.5)),
            bevel=0.0,
            mat=mats["accent_orange"],
            col=col,
            parent=grp,
        )
        # Angled forward arrowhead chevron tip at Y = -1.16
        make_beveled_box(
            f"Prong_OrangeArrowHead_{side_name}",
            size=(0.11, 0.22, 0.024),
            location=(sx * 0.74, -1.16, 0.455),
            rotation=(math.radians(-3.5), 0.0, sx * math.radians(14.0)),
            bevel=0.0,
            mat=mats["accent_orange"],
            col=col,
            parent=grp,
        )
        # Diagonal orange shoulder branch stripe (matches Top & Side views!)
        make_beveled_box(
            f"Prong_OrangeBranch_{side_name}",
            size=(0.085, 0.42, 0.028),
            location=(sx * 0.81, -0.05, 0.555),
            rotation=(math.radians(-8.0), sx * math.radians(-16.0), sx * math.radians(-34.0)),
            bevel=0.0,
            mat=mats["accent_orange"],
            col=col,
            parent=grp,
        )
        # Orange wrap accent on outer lower cheek of prong (visible in Side view)
        make_beveled_box(
            f"Prong_SideOrangeWrap_{side_name}",
            size=(0.04, 0.24, 0.18),
            location=(sx * 0.90, -0.10, 0.37),
            rotation=(math.radians(-18.0), sx * math.radians(12.0), 0.0),
            bevel=0.0,
            mat=mats["accent_orange"],
            col=col,
            parent=grp,
        )

        # --- E. Recessed Inner Prong Channel Trim & Rear Shoulder Cyan Status Light ---
        make_beveled_box(
            f"Prong_InnerChannel_{side_name}",
            size=(0.04, 1.05, 0.07),
            location=(sx * 0.59, -0.78, 0.40),
            rotation=(0.0, 0.0, sx * math.radians(3.5)),
            bevel=0.0,
            mat=mats["cavity_dark"],
            col=col,
            parent=grp,
        )
        # Recessed cyan light strip on top of rear white wing shoulder (Top & 3/4 views)
        make_beveled_box(
            f"Shoulder_LightBezel_{side_name}",
            size=(0.14, 0.26, 0.04),
            location=(sx * 0.72, 0.44, 0.625),
            rotation=(math.radians(-4.0), sx * math.radians(-12.0), 0.0),
            bevel=0.0,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        make_beveled_box(
            f"Shoulder_LightGlow_{side_name}",
            size=(0.08, 0.20, 0.025),
            location=(sx * 0.72, 0.44, 0.642),
            rotation=(math.radians(-4.0), sx * math.radians(-12.0), 0.0),
            bevel=0.0,
            mat=mats["glow_cyan"],
            col=col,
            parent=grp,
        )

        # --- F. Forward-Mounted Recessed Laser Cannon Barrel (extends to Y = -2.08!) ---
        # Axis-safe Y-aligned cylinder (roll BEFORE X-tilt -> zero skew!)
        make_cylinder(
            f"Prong_CannonShroud_{side_name}",
            radius_bottom=0.046,
            radius_top=0.040,
            depth=0.42,
            segments=6,
            location=(sx * 0.76, -1.62, 0.37),
            rotation=(math.pi / 2.0, 0.0, 0.0),
            roll=math.pi / 6.0,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        make_cylinder(
            f"Prong_CannonBarrel_{side_name}",
            radius_bottom=0.026,
            radius_top=0.022,
            depth=0.34,
            segments=6,
            location=(sx * 0.76, -1.91, 0.37),
            rotation=(math.pi / 2.0, 0.0, 0.0),
            roll=math.pi / 6.0,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        # Tiny recessed outer-side & ventral cyan navigation lights (Side, Front, 3/4 views)
        make_beveled_box(
            f"Prong_SideNavLight_{side_name}",
            size=(0.028, 0.065, 0.028),
            location=(sx * 0.84, -1.02, 0.39),
            bevel=0.0,
            mat=mats["glow_cyan"],
            col=col,
            parent=grp,
        )
        make_beveled_box(
            f"Prong_BellyNavLight_{side_name}",
            size=(0.055, 0.055, 0.024),
            location=(sx * 0.74, -0.58, 0.255),
            bevel=0.0,
            mat=mats["glow_cyan"],
            col=col,
            parent=grp,
        )

    return grp


# ==============================================================================
# MODULE 4: TWIN OUTER SIDE PODS (ORANGE FRONT BANDS & RECESSED REAR VENTS)
# ==============================================================================
def build_outer_side_pods(mats, col, parent):
    grp = create_empty("Outer_SidePods_Group", (0.0, 0.0, 0.0), parent, col)

    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        # Structural mounting pylon connecting wing shoulder (X = ±0.92) to side pod (X = ±1.02)
        make_beveled_box(
            f"SidePod_Pylon_{side_name}",
            size=(0.16, 0.34, 0.14),
            location=(sx * 0.96, 0.54, 0.42),
            bevel=0.015,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        # Tiny forward-facing cyan LED dot on the pylon front face (Front view)
        make_beveled_box(
            f"SidePod_PylonGlow_{side_name}",
            size=(0.04, 0.03, 0.04),
            location=(sx * 0.98, 0.36, 0.40),
            bevel=0.0,
            mat=mats["glow_cyan"],
            col=col,
            parent=grp,
        )

        # Main Chamfered White Side Pod Body (X = ±1.02 to ±1.26, Y = +0.28 to +0.84)
        px0, px1 = min(sx * 1.02, sx * 1.26), max(sx * 1.02, sx * 1.26)
        pod_rings = [
            oct_ring(0.28, px0 + 0.02, px1 - 0.02, 0.29, 0.55, 0.04, 0.04, 0.04, 0.04),
            oct_ring(0.36, px0,        px1,        0.26, 0.58, 0.05, 0.05, 0.05, 0.05),
            oct_ring(0.76, px0,        px1,        0.26, 0.58, 0.05, 0.05, 0.05, 0.05),
            oct_ring(0.84, px0 + 0.02, px1 - 0.02, 0.29, 0.55, 0.04, 0.04, 0.04, 0.04),
        ]
        make_polygon_loft_y(f"SidePod_Body_{side_name}", pod_rings, mat=mats["hull_white"], col=col, parent=grp)

        # Bold Orange Wrap Band near Front of Side Pod (Y = +0.34 to +0.47, matches all views!)
        band_rings = [
            oct_ring(0.35, px0 - 0.008, px1 + 0.008, 0.252, 0.588, 0.05, 0.05, 0.05, 0.05),
            oct_ring(0.47, px0 - 0.008, px1 + 0.008, 0.252, 0.588, 0.05, 0.05, 0.05, 0.05),
        ]
        make_polygon_loft_y(f"SidePod_OrangeBand_{side_name}", band_rings, mat=mats["accent_orange"], col=col, parent=grp)

        # Dark-charcoal outer side armor recess strip (Side view)
        make_beveled_box(
            f"SidePod_SideTrim_{side_name}",
            size=(0.025, 0.22, 0.14),
            location=(sx * 1.262, 0.62, 0.42),
            bevel=0.0,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )

        # Recessed Front & Rear Dark Intake/Vent Bezels (Front & Rear views)
        make_beveled_box(
            f"SidePod_FrontBezel_{side_name}",
            size=(0.18, 0.05, 0.22),
            location=(sx * 1.14, 0.27, 0.42),
            bevel=0.015,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        make_beveled_box(
            f"SidePod_FrontCavity_{side_name}",
            size=(0.12, 0.03, 0.15),
            location=(sx * 1.14, 0.245, 0.42),
            bevel=0.0,
            mat=mats["cavity_dark"],
            col=col,
            parent=grp,
        )
        make_beveled_box(
            f"SidePod_RearBezel_{side_name}",
            size=(0.18, 0.05, 0.22),
            location=(sx * 1.14, 0.85, 0.42),
            bevel=0.015,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        make_beveled_box(
            f"SidePod_RearCavity_{side_name}",
            size=(0.12, 0.03, 0.15),
            location=(sx * 1.14, 0.875, 0.42),
            bevel=0.0,
            mat=mats["cavity_dark"],
            col=col,
            parent=grp,
        )

    return grp


# ==============================================================================
# MODULE 5: HOLLOW REAR MAIN THRUSTER WITH CYAN GLOW RING & PLASMA CORE
# ==============================================================================
def build_main_thruster(mats, col, parent):
    grp = create_empty("Main_Thruster_Group", (0.0, 0.0, 0.0), parent, col)
    tz = 0.46  # Centered cleanly on the rear fuselage axis

    # 1. Rear Thrust Mounting Collar (Y = +0.90 to +1.00)
    make_hollow_ring_y(
        "Thruster_MountCollar",
        y0=0.90,
        y1=1.00,
        r_out0=0.33,
        r_out1=0.31,
        r_in0=0.22,
        r_in1=0.22,
        segments=10,
        center_xz=(0.0, tz),
        roll=math.pi / 10.0,
        mat=mats["hull_dark"],
        col=col,
        parent=grp,
    )

    # 2. Front Half of Hollow Tapered Thruster Bell (Y = +1.00 to +1.18)
    make_hollow_ring_y(
        "Thruster_BellFore",
        y0=1.00,
        y1=1.18,
        r_out0=0.30,
        r_out1=0.28,
        r_in0=0.21,
        r_in1=0.20,
        segments=10,
        center_xz=(0.0, tz),
        roll=math.pi / 10.0,
        mat=mats["hull_gray"],
        col=col,
        parent=grp,
    )

    # 3. Bright Glowing Cyan External Thruster Ring Band (Y = +1.18 to +1.26, Top/Side/3/4 views!)
    make_hollow_ring_y(
        "Thruster_CyanGlowRing",
        y0=1.18,
        y1=1.26,
        r_out0=0.285,
        r_out1=0.280,
        r_in0=0.195,
        r_in1=0.195,
        segments=10,
        center_xz=(0.0, tz),
        roll=math.pi / 10.0,
        mat=mats["glow_cyan"],
        col=col,
        parent=grp,
    )

    # 4. Rear Dark-Gunmetal Nozzle Exit Lip (Y = +1.26 to +1.37)
    make_hollow_ring_y(
        "Thruster_ExitLip",
        y0=1.26,
        y1=1.37,
        r_out0=0.275,
        r_out1=0.245,
        r_in0=0.195,
        r_in1=0.180,
        segments=10,
        center_xz=(0.0, tz),
        roll=math.pi / 10.0,
        mat=mats["hull_dark"],
        col=col,
        parent=grp,
    )

    # 5. Recessed Bright Cyan Plasma Core Plate inside the Hollow Nozzle (Rear view!)
    make_cylinder(
        "Thruster_PlasmaCore",
        radius_bottom=0.19,
        radius_top=0.19,
        depth=0.06,
        segments=10,
        location=(0.0, 1.16, tz),
        rotation=(math.pi / 2.0, 0.0, 0.0),
        roll=math.pi / 10.0,
        mat=mats["glow_cyan"],
        col=col,
        parent=grp,
    )

    return grp


# ==============================================================================
# OPTIONAL STUDIO LIGHTING
# ==============================================================================
def add_studio_lights(col):
    light_specs = [
        ("INT_Key_Light",  "AREA", ( 5.0, -6.0, 6.0), 800.0, 3.5),
        ("INT_Fill_Light", "AREA", (-6.0, -4.0, 3.0), 320.0, 4.5),
        ("INT_Rim_Light",  "AREA", ( 0.0,  6.5, 4.5), 500.0, 3.5),
    ]
    for name, ltype, loc, energy, size in light_specs:
        ldata = bpy.data.lights.new(name=name, type=ltype)
        ldata.energy = energy
        if ltype == "AREA":
            ldata.size = size
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        lobj.location = Vector(loc)
        direction = Vector((0.0, 0.0, 0.45)) - lobj.location
        lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        col.objects.link(lobj)


# ==============================================================================
# MAIN ENTRYPOINT
# ==============================================================================
def build_en06_interceptor():
    col = get_or_create_collection(COLLECTION_NAME, clear=CLEAR_EXISTING)
    mats = build_materials()

    root = create_empty("EN06_Interceptor_Root", (0.0, 0.0, 0.0), parent=None, col=col)

    build_central_fuselage(mats, col, root)
    build_cockpit_and_intakes(mats, col, root)
    build_twin_forward_prongs(mats, col, root)
    build_outer_side_pods(mats, col, root)
    build_main_thruster(mats, col, root)

    if SCALE != 1.0:
        root.scale = (SCALE, SCALE, SCALE)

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

    print(f"[OK] EN06-A Twin-Prong Interceptor generated in '{COLLECTION_NAME}' ({len(col.objects)} objects).")
    return root


if __name__ == "__main__":
    build_en06_interceptor()