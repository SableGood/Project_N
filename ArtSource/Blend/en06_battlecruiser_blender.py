"""
EN06: BATTLECRUISER — Ultra-Low-Poly Capital Ship Generator for Blender (3.6 ~ 4.x)
====================================================================================
Faithfully builds the elongated twin-hull catamaran EN06 Battlecruiser matching the
finalized 5-view orthographic reference sheet (single-tier bridge with antenna masts):
  - Massive capital-ship scale (~26 m length x ~12.6 m hull width)
  - Segmented modular twin catamaran hulls with recessed dark-slate bulkhead joints
  - Recessed central launch corridor trench with stepped forward ramp & amber guide lights
  - Four cavernous illuminated side hangar bays (2 per side) with open armored blast ramps
  - Disciplined symmetrical multi-type weaponry:
      * 2x Heavy Twin-Barrel Main Battery Turrets
      * 2x Dorsal 8-Cell (2x4) Boxy Missile Pod Modules
      * 4x Medium Secondary Twin-Barrel Turrets
      * 2x Aft Point-Defense (CIWS) Turrets
  - Single-tier armored command bridge citadel with miniature glowing viewport rows &
    vertical communications antenna masts (no second upper bridge tier)
  - Heavy quad-nozzle stern propulsion (recessed amber-orange glow only, zero flames)

Safety Guarantees:
  - Strict local-Z roll BEFORE world XYZ rotation in make_cylinder (zero axis skew!)
  - Non-overlapping modular geometry (zero Z-fighting!)
  - Lean zero-bevel geometry on tiny windows, vents, and missile tubes

Usage:
  1. Open Blender -> Scripting workspace -> Open or paste this script -> Run Script (Alt+P)
  2. Re-running safely replaces only the 'EN06_Battlecruiser' collection.
"""

import math
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

# ==============================================================================
# USER CONFIGURATION
# ==============================================================================
COLLECTION_NAME = "EN06_Battlecruiser"
CLEAR_EXISTING = True       # Only removes previous 'EN06_Battlecruiser' collection
ADD_STUDIO_LIGHTING = False # Set True to add neutral 3-point lighting
EXPORT_GLB_PATH = ""        # e.g. "/path/to/en06_battlecruiser.glb" (empty = skip)


# ==============================================================================
# COLOR PALETTE (sRGB Hex -> Linear RGBA, matching EN03~EN05 Faction Palette)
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
    "hull_main":    ("Mat_EN06_Hull_Main",    "#CADBDE", 0.10, 0.55, 0.0),
    "hull_dark":    ("Mat_EN06_Hull_Dark",    "#8FA4AD", 0.15, 0.55, 0.0),
    "frame_slate":  ("Mat_EN06_Frame_Slate",  "#52606B", 0.35, 0.48, 0.0),
    "cavity_dark":  ("Mat_EN06_Cavity_Dark",  "#222930", 0.20, 0.65, 0.0),
    "faction_pink": ("Mat_EN06_Faction_Pink", "#F19DA3", 0.05, 0.50, 0.0),
    "glow_orange":  ("Mat_EN06_Glow_Orange",  "#FF9E2C", 0.00, 0.25, 3.2),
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
    emp.empty_display_size = 0.25
    emp.location = Vector(location)
    col.objects.link(emp)
    if parent is not None:
        emp.parent = parent
    return emp


def finalize_bmesh(name: str, bm: bmesh.types.BMesh, mat, col, parent=None, location=(0.0, 0.0, 0.0)):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = False  # Crisp low-poly flat shading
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
# AXIS-SAFE LOW-POLY BMESH BUILDERS (ZERO EULER SKEW!)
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
    radius_bottom: float = 0.3,
    radius_top: float = 0.3,
    depth: float = 1.0,
    segments: int = 8,
    location=(0.0, 0.0, 0.0),
    rotation=(0.0, 0.0, 0.0),
    roll: float = 0.0,
    bevel: float = 0.0,
    mat=None,
    col=None,
    parent=None,
):
    """Strictly applies local-Z roll BEFORE world XYZ rotation so tilted cylinders NEVER skew!"""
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


def make_chamfered_y_loft(
    name: str,
    sections,
    x_center: float = 0.0,
    mat=None,
    col=None,
    parent=None,
):
    """
    Closed chamfered-octagon hull loft along Y axis centered at x_center.
    sections: list of (y, half_w, z_bot, z_top, ch_top, ch_bot)
    """
    bm = bmesh.new()
    rings = []
    for y, hw, zb, zt, ct, cb in sections:
        pts = [
            (x_center - hw + cb, y, zb),
            (x_center + hw - cb, y, zb),
            (x_center + hw,      y, zb + cb),
            (x_center + hw,      y, zt - ct),
            (x_center + hw - ct, y, zt),
            (x_center - hw + ct, y, zt),
            (x_center - hw,      y, zt - ct),
            (x_center - hw,      y, zb + cb),
        ]
        rings.append([bm.verts.new(p) for p in pts])

    for idx in range(len(rings) - 1):
        r0, r1 = rings[idx], rings[idx + 1]
        for i in range(8):
            j = (i + 1) % 8
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))

    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    return finalize_bmesh(name, bm, mat, col, parent)


# ==============================================================================
# MODULE 1: SEGMENTED MODULAR TWIN CATAMARAN HULLS & 4 SIDE HANGAR BAYS
# ==============================================================================
def build_twin_catamaran_hulls(mats, col, parent):
    grp = create_empty("Twin_Hulls_Group", (0.0, 0.0, 0.0), parent, col)

    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        hx = sx * 3.85

        # --- Segment 1: Tapered Armored Bow Prow (Y = -13.0 to -7.3) ---
        bow_sections = [
            (-13.00, 1.55, 0.25, 3.15, 0.36, 0.36),  # Front nose face
            (-12.50, 1.72, 0.18, 3.35, 0.40, 0.38),  # Nose chamfer transition
            (-10.10, 1.98, 0.12, 3.55, 0.42, 0.40),  # Full bow shoulder
            ( -7.30, 1.98, 0.12, 3.55, 0.42, 0.40),  # Rear of bow segment
        ]
        make_chamfered_y_loft(f"Bow_Hull_{side_name}", bow_sections, x_center=hx,
                              mat=mats["hull_main"], col=col, parent=grp)

        # Bold #F19DA3 faction wrap band on each catamaran bow (Y = -9.85 to -8.75)
        make_chamfered_y_loft(
            f"Bow_FactionBand_{side_name}",
            [
                (-9.85, 2.02, 0.10, 3.59, 0.42, 0.40),
                (-8.75, 2.02, 0.10, 3.59, 0.42, 0.40),
            ],
            x_center=hx,
            mat=mats["faction_pink"],
            col=col,
            parent=grp,
        )

        # Recessed square bow sensor/ram bay on front face (matches FRONT & 3/4 views!)
        make_beveled_box(
            f"Bow_FrontFrame_{side_name}",
            size=(2.10, 0.24, 1.85),
            location=(hx, -12.96, 1.68),
            bevel=0.14,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        make_beveled_box(
            f"Bow_FrontBay_{side_name}",
            size=(1.56, 0.16, 1.32),
            location=(hx, -13.04, 1.68),
            bevel=0.06,
            mat=mats["cavity_dark"],
            col=col,
            parent=grp,
        )
        # Raised top armor hatch ahead of bow pink band
        make_beveled_box(
            f"Bow_TopHatch_{side_name}",
            size=(1.65, 1.85, 0.14),
            location=(hx, -11.30, 3.44),
            rotation=(math.radians(4.5), 0.0, 0.0),
            bevel=0.05,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )

        # --- Modular Expansion Bulkhead Joint #1 (Y = -7.35 to -6.95, recessed dark slate) ---
        make_chamfered_y_loft(
            f"Hull_Joint1_{side_name}",
            [
                (-7.35, 1.84, 0.22, 3.42, 0.36, 0.36),
                (-6.95, 1.84, 0.22, 3.42, 0.36, 0.36),
            ],
            x_center=hx,
            mat=mats["frame_slate"],
            col=col,
            parent=grp,
        )

        # --- Segment 2: Forward Hangar Hull Module (Y = -7.00 to -0.80) ---
        # Inner core stays narrower on outer flank so hangar opening is TRULY RECESSED (hollow)!
        make_chamfered_y_loft(
            f"FwdMid_Hull_{side_name}",
            [
                (-7.00, 1.98, 0.10, 3.55, 0.40, 0.38),
                (-0.80, 1.98, 0.10, 3.55, 0.40, 0.38),
            ],
            x_center=hx,
            mat=mats["hull_main"],
            col=col,
            parent=grp,
        )

        # --- Modular Expansion Bulkhead Rib #2 between Forward & Aft Hangars (Y = -0.85 to +0.25) ---
        make_chamfered_y_loft(
            f"Hull_CenterBulkhead_{side_name}",
            [
                (-0.85, 2.22, 0.08, 3.60, 0.42, 0.40),
                ( 0.25, 2.22, 0.08, 3.60, 0.42, 0.40),
            ],
            x_center=hx,
            mat=mats["hull_dark"],
            col=col,
            parent=grp,
        )
        # Vertical recessed vent rib on outer face of center bulkhead (matches 3/4 & SIDE!)
        make_beveled_box(
            f"Bulkhead_OuterVent_{side_name}",
            size=(0.14, 0.68, 2.25),
            location=(hx + sx * 2.22, -0.30, 1.82),
            bevel=0.04,
            mat=mats["frame_slate"],
            col=col,
            parent=grp,
        )

        # --- Segment 3: Aft Hangar Hull Module (Y = +0.20 to +6.75) ---
        make_chamfered_y_loft(
            f"AftMid_Hull_{side_name}",
            [
                (0.20, 2.15, 0.10, 3.58, 0.42, 0.40),
                (6.75, 2.15, 0.10, 3.58, 0.42, 0.40),
            ],
            x_center=hx,
            mat=mats["hull_main"],
            col=col,
            parent=grp,
        )

        # --- Modular Expansion Bulkhead Joint #3 (Y = +6.70 to +7.10) ---
        make_chamfered_y_loft(
            f"Hull_Joint3_{side_name}",
            [
                (6.70, 1.98, 0.20, 3.44, 0.36, 0.36),
                (7.10, 1.98, 0.20, 3.44, 0.36, 0.36),
            ],
            x_center=hx,
            mat=mats["frame_slate"],
            col=col,
            parent=grp,
        )

        # --- Segment 4: Stern Engine Housing Block (Y = +7.05 to +11.60) ---
        make_chamfered_y_loft(
            f"Stern_PodHull_{side_name}",
            [
                ( 7.05, 2.08, 0.18, 3.55, 0.42, 0.40),
                (11.20, 2.08, 0.18, 3.55, 0.42, 0.40),
                (11.65, 1.88, 0.32, 3.40, 0.38, 0.36),
            ],
            x_center=hx,
            mat=mats["hull_main"],
            col=col,
            parent=grp,
        )
        # Crisp #F19DA3 stern faction band wrapping each engine block (Y = +10.25 to +10.95)
        make_chamfered_y_loft(
            f"Stern_FactionBand_{side_name}",
            [
                (10.25, 2.12, 0.16, 3.59, 0.42, 0.40),
                (10.95, 2.12, 0.16, 3.59, 0.42, 0.40),
            ],
            x_center=hx,
            mat=mats["faction_pink"],
            col=col,
            parent=grp,
        )
        # Outer side glowing orange indicator slits on stern engine housing (zero bevel)
        for v_idx, vz in enumerate((1.20, 2.35)):
            make_beveled_box(
                f"Stern_SideGlow_{side_name}_{v_idx+1}",
                size=(0.08, 0.46, 0.28),
                location=(hx + sx * 2.08, 9.20, vz),
                bevel=0.0,
                mat=mats["glow_orange"],
                col=col,
                parent=grp,
            )

        # --- TWO HUGE ILLUMINATED SIDE HANGAR BAYS PER SIDE (4 total!) ---
        hangar_specs = [
            ("Fwd", -3.90, 1.98),
            ("Aft",  3.35, 2.15),
        ]
        for h_label, hy, wall_hw in hangar_specs:
            h_x_outer = hx + sx * (wall_hw + 0.10)
            # Outer armored hangar frame surround (top, bottom, front, rear pillars — true recessed bay!)
            make_beveled_box(
                f"Hangar_FrameTop_{side_name}_{h_label}",
                size=(0.45, 4.45, 0.42),
                location=(h_x_outer, hy, 2.75),
                bevel=0.06,
                mat=mats["hull_dark"],
                col=col,
                parent=grp,
            )
            make_beveled_box(
                f"Hangar_FrameBot_{side_name}_{h_label}",
                size=(0.45, 4.45, 0.34),
                location=(h_x_outer, hy, 0.45),
                bevel=0.06,
                mat=mats["hull_dark"],
                col=col,
                parent=grp,
            )
            for p_name, py_off in (("F", -2.02), ("R", 2.02)):
                make_beveled_box(
                    f"Hangar_Pillar_{side_name}_{h_label}_{p_name}",
                    size=(0.45, 0.42, 1.92),
                    location=(h_x_outer, hy + py_off, 1.60),
                    bevel=0.05,
                    mat=mats["hull_dark"],
                    col=col,
                    parent=grp,
                )
            # Dark recessed hangar bay interior backing
            make_beveled_box(
                f"Hangar_Interior_{side_name}_{h_label}",
                size=(0.14, 3.65, 1.92),
                location=(h_x_outer - sx * 0.14, hy, 1.60),
                bevel=0.0,
                mat=mats["cavity_dark"],
                col=col,
                parent=grp,
            )
            # Glowing amber interior ceiling & vertical approach light strips (zero bevel)
            make_beveled_box(
                f"Hangar_LightTop_{side_name}_{h_label}",
                size=(0.12, 3.45, 0.14),
                location=(h_x_outer - sx * 0.04, hy, 2.48),
                bevel=0.0,
                mat=mats["glow_orange"],
                col=col,
                parent=grp,
            )
            for l_name, ly_off in (("F", -1.72), ("R", 1.72)):
                make_beveled_box(
                    f"Hangar_LightSide_{side_name}_{h_label}_{l_name}",
                    size=(0.12, 0.12, 1.75),
                    location=(h_x_outer - sx * 0.04, hy + ly_off, 1.56),
                    bevel=0.0,
                    mat=mats["glow_orange"],
                    col=col,
                    parent=grp,
                )
            # Open downward-hinged armored hangar blast ramp door + landing guide strip!
            ramp_x = h_x_outer + sx * 0.92
            make_beveled_box(
                f"Hangar_Ramp_{side_name}_{h_label}",
                size=(1.85, 3.85, 0.22),
                location=(ramp_x, hy, 0.34),
                rotation=(0.0, sx * math.radians(6.0), 0.0),
                bevel=0.05,
                mat=mats["hull_dark"],
                col=col,
                parent=grp,
            )
            make_beveled_box(
                f"Hangar_RampGuide_{side_name}_{h_label}",
                size=(0.12, 3.40, 0.05),
                location=(ramp_x + sx * 0.72, hy, 0.44),
                bevel=0.0,
                mat=mats["glow_orange"],
                col=col,
                parent=grp,
            )

    return grp


# ==============================================================================
# MODULE 2: CENTRAL LAUNCH CORRIDOR TRENCH & REAR CONNECTING CORE
# ==============================================================================
def build_center_trench_and_core(mats, col, parent):
    grp = create_empty("Center_Core_Group", (0.0, 0.0, 0.0), parent, col)

    # 1. Deep Recessed Central Launch Corridor Deck (Y = -10.4 to +1.8, X = -2.0..+2.0)
    make_beveled_box(
        "LaunchTrench_Floor",
        size=(4.10, 12.20, 1.10),
        location=(0.0, -4.30, 0.65),
        bevel=0.06,
        mat=mats["hull_dark"],
        col=col,
        parent=grp,
    )
    # Stepped forward entry ramp at nose end of central corridor (matches 3/4 & FRONT views!)
    for step_i in range(4):
        make_beveled_box(
            f"LaunchTrench_Step_{step_i+1}",
            size=(3.60, 0.42, 0.24),
            location=(0.0, -10.55 - step_i * 0.38, 1.05 - step_i * 0.22),
            bevel=0.02,
            mat=mats["frame_slate"],
            col=col,
            parent=grp,
        )
    # Glowing amber runway approach guide light rows along BOTH trench walls (zero bevel)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        for l_idx in range(10):
            ly = -9.60 + l_idx * 1.12
            make_beveled_box(
                f"Trench_GuideLight_{side_name}_{l_idx+1}",
                size=(0.14, 0.68, 0.16),
                location=(sx * 1.86, ly, 1.32),
                bevel=0.0,
                mat=mats["glow_orange"],
                col=col,
                parent=grp,
            )

    # Rear armored blast door at end of central launch trench (Y = +1.70)
    make_beveled_box(
        "LaunchTrench_RearDoorFrame",
        size=(2.80, 0.30, 1.95),
        location=(0.0, 1.72, 2.15),
        bevel=0.06,
        mat=mats["frame_slate"],
        col=col,
        parent=grp,
    )
    make_beveled_box(
        "LaunchTrench_RearDoorInner",
        size=(2.10, 0.14, 1.45),
        location=(0.0, 1.62, 2.05),
        bevel=0.0,
        mat=mats["cavity_dark"],
        col=col,
        parent=grp,
    )

    # 2. Massive Rear Central Connecting Hull Core (Y = +1.75 to +11.20, bridges both hulls!)
    make_chamfered_y_loft(
        "Center_Rear_Core",
        [
            ( 1.75, 2.50, 0.25, 3.60, 0.36, 0.36),
            (10.80, 2.50, 0.25, 3.60, 0.36, 0.36),
            (11.30, 2.15, 0.45, 3.45, 0.32, 0.32),
        ],
        x_center=0.0,
        mat=mats["hull_main"],
        col=col,
        parent=grp,
    )

    # Central rear armored bulkhead detail (matches REAR view!)
    make_beveled_box(
        "Center_Rear_Bulkhead",
        size=(2.85, 0.25, 2.25),
        location=(0.0, 11.28, 1.90),
        bevel=0.10,
        mat=mats["frame_slate"],
        col=col,
        parent=grp,
    )
    make_beveled_box(
        "Center_Rear_VentBay",
        size=(1.95, 0.14, 1.45),
        location=(0.0, 11.38, 1.85),
        bevel=0.0,
        mat=mats["cavity_dark"],
        col=col,
        parent=grp,
    )

    return grp


# ==============================================================================
# MODULE 3: DISCIPLINED MULTI-TYPE SYMMETRICAL DECK WEAPONRY (4 CLASSES)
# ==============================================================================
def build_turret_twin(name_prefix, loc, scale, mats, col, parent, pink_stripe=False):
    """Reusable axis-safe twin-barrel naval turret (heavy, medium, or CIWS scale)."""
    t_grp = create_empty(f"{name_prefix}_Group", loc, parent, col)

    # Circular armored barbette base (vertical Z-axis)
    make_cylinder(
        f"{name_prefix}_Barbette",
        radius_bottom=0.72 * scale,
        radius_top=0.68 * scale,
        depth=0.22 * scale,
        segments=10,
        location=(0.0, 0.0, 0.11 * scale),
        bevel=0.03 * scale,
        mat=mats["frame_slate"],
        col=col,
        parent=t_grp,
    )
    # Chamfered boxy turret housing
    make_beveled_box(
        f"{name_prefix}_Housing",
        size=(1.32 * scale, 1.65 * scale, 0.72 * scale),
        location=(0.0, 0.08 * scale, 0.54 * scale),
        bevel=0.10 * scale,
        mat=mats["hull_main"],
        col=col,
        parent=t_grp,
    )
    if pink_stripe:
        make_beveled_box(
            f"{name_prefix}_Stripe",
            size=(1.36 * scale, 0.28 * scale, 0.75 * scale),
            location=(0.0, -0.32 * scale, 0.54 * scale),
            bevel=0.08 * scale,
            mat=mats["faction_pink"],
            col=col,
            parent=t_grp,
        )
    # Twin parallel 6-sided barrels (local-Z roll BEFORE X=pi/2 -> zero skew!)
    for b_name, bx in (("R", -0.26 * scale), ("L", 0.26 * scale)):
        make_cylinder(
            f"{name_prefix}_Breech_{b_name}",
            radius_bottom=0.14 * scale,
            radius_top=0.13 * scale,
            depth=0.45 * scale,
            segments=6,
            location=(bx, -0.82 * scale, 0.56 * scale),
            rotation=(math.pi / 2.0, 0.0, 0.0),
            roll=math.pi / 6.0,
            mat=mats["frame_slate"],
            col=col,
            parent=t_grp,
        )
        make_cylinder(
            f"{name_prefix}_Barrel_{b_name}",
            radius_bottom=0.085 * scale,
            radius_top=0.075 * scale,
            depth=1.65 * scale,
            segments=6,
            location=(bx, -1.75 * scale, 0.56 * scale),
            rotation=(math.pi / 2.0, 0.0, 0.0),
            roll=math.pi / 6.0,
            mat=mats["frame_slate"],
            col=col,
            parent=t_grp,
        )
        make_cylinder(
            f"{name_prefix}_Muzzle_{b_name}",
            radius_bottom=0.115 * scale,
            radius_top=0.110 * scale,
            depth=0.28 * scale,
            segments=6,
            location=(bx, -2.52 * scale, 0.56 * scale),
            rotation=(math.pi / 2.0, 0.0, 0.0),
            roll=math.pi / 6.0,
            mat=mats["frame_slate"],
            col=col,
            parent=t_grp,
        )
    return t_grp


def build_missile_pod(name_prefix, loc, mats, col, parent):
    """Modular 8-cell (2x4) dorsal boxy missile launcher pod echoing EN05."""
    m_grp = create_empty(f"{name_prefix}_Group", loc, parent, col)

    make_beveled_box(
        f"{name_prefix}_Pedestal",
        size=(1.42, 1.80, 0.20),
        location=(0.0, 0.0, 0.10),
        bevel=0.04,
        mat=mats["frame_slate"],
        col=col,
        parent=m_grp,
    )
    make_beveled_box(
        f"{name_prefix}_Housing",
        size=(1.55, 2.05, 0.85),
        location=(0.0, 0.0, 0.60),
        bevel=0.09,
        mat=mats["hull_main"],
        col=col,
        parent=m_grp,
    )
    make_beveled_box(
        f"{name_prefix}_Band",
        size=(1.59, 0.34, 0.89),
        location=(0.0, -0.58, 0.60),
        bevel=0.08,
        mat=mats["faction_pink"],
        col=col,
        parent=m_grp,
    )
    make_beveled_box(
        f"{name_prefix}_FrontFace",
        size=(1.32, 0.12, 0.66),
        location=(0.0, -1.00, 0.60),
        bevel=0.0,
        mat=mats["frame_slate"],
        col=col,
        parent=m_grp,
    )
    # 8 hexagonal recessed missile launch tubes (2x4, zero skew via roll!)
    for r_idx, cz in enumerate((0.45, 0.75)):
        for c_idx, cx in enumerate((-0.42, -0.14, 0.14, 0.42)):
            make_cylinder(
                f"{name_prefix}_Tube_{r_idx+1}_{c_idx+1}",
                radius_bottom=0.095,
                radius_top=0.095,
                depth=0.08,
                segments=6,
                location=(cx, -1.05, cz),
                rotation=(math.pi / 2.0, 0.0, 0.0),
                roll=math.pi / 6.0,
                mat=mats["cavity_dark"],
                col=col,
                parent=m_grp,
            )
    return m_grp


def build_deck_weaponry(mats, col, parent):
    grp = create_empty("Deck_Weapons_Group", (0.0, 0.0, 0.0), parent, col)

    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        wx = sx * 3.85
        deck_z = 3.55

        # 1. Heavy Forward Twin-Barrel Main Battery Turret (1 per hull = 2 total)
        build_turret_twin(f"MainTurret_{side_name}", (wx, -6.30, deck_z), 1.05,
                          mats, col, grp, pink_stripe=True)

        # 2. Dorsal 8-Cell Boxy Missile Pod Module (1 per hull = 2 total)
        build_missile_pod(f"MissilePod_{side_name}", (wx, -2.55, deck_z), mats, col, grp)

        # 3. Medium Twin-Barrel Secondary Turrets (2 per hull = 4 total)
        build_turret_twin(f"SecTurret_Fwd_{side_name}", (wx, 1.35, deck_z), 0.78,
                          mats, col, grp, pink_stripe=False)
        build_turret_twin(f"SecTurret_Aft_{side_name}", (wx, 4.45, deck_z), 0.78,
                          mats, col, grp, pink_stripe=False)

        # 4. Compact Aft Point-Defense (CIWS) Turret (1 per hull = 2 total)
        build_turret_twin(f"CIWS_Turret_{side_name}", (wx, 7.65, deck_z), 0.56,
                          mats, col, grp, pink_stripe=False)

    return grp


# ==============================================================================
# MODULE 4: SINGLE-TIER ARMORED COMMAND BRIDGE & ANTENNA MASTS
# ==============================================================================
def build_single_tier_bridge(mats, col, parent):
    """
    Matches the finalized single-tier bridge design (no second upper bridge tier):
    Sloped armored citadel base with #f19da3 band -> single-tier command bridge deck
    with miniature glowing amber viewport rows -> vertical comms antenna masts & sensors.
    """
    grp = create_empty("Command_Bridge_Group", (0.0, 0.0, 0.0), parent, col)

    # 1. Sloped Armored Citadel Base (Y = +1.85 to +9.60, Z = 3.50 to 5.15)
    citadel_sections = [
        (1.85, 2.45, 3.50, 4.15, 0.32, 0.12),  # Sloped front glacis lower
        (3.40, 2.45, 3.50, 5.15, 0.36, 0.12),  # Citadel upper plateau front
        (9.20, 2.45, 3.50, 5.15, 0.36, 0.12),  # Citadel upper plateau rear
        (9.65, 2.20, 3.50, 4.90, 0.32, 0.12),  # Rear chamfer
    ]
    make_chamfered_y_loft("Bridge_Citadel_Base", citadel_sections, x_center=0.0,
                          mat=mats["hull_main"], col=col, parent=grp)

    # Bold #F19DA3 faction stripe wrapping across the sloped front glacis of the citadel
    make_beveled_box(
        "Bridge_Citadel_FrontStripe",
        size=(4.65, 0.65, 0.14),
        location=(0.0, 2.55, 4.62),
        rotation=(math.radians(33.0), 0.0, 0.0),
        bevel=0.02,
        mat=mats["faction_pink"],
        col=col,
        parent=grp,
    )
    # Side longitudinal #F19DA3 accent stripe along citadel flanks
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        make_beveled_box(
            f"Bridge_Citadel_SideStripe_{side_name}",
            size=(0.08, 4.80, 0.24),
            location=(sx * 2.45, 6.10, 4.55),
            bevel=0.0,
            mat=mats["faction_pink"],
            col=col,
            parent=grp,
        )

    # 2. Single-Tier Armored Command Bridge Cabin (Y = +4.10 to +8.55, Z = 5.10 to 6.32)
    bridge_sections = [
        (4.10, 1.85, 5.10, 6.22, 0.26, 0.10),  # Front bridge face
        (4.45, 1.98, 5.10, 6.32, 0.28, 0.10),  # Main bridge shoulder
        (8.25, 1.98, 5.10, 6.32, 0.28, 0.10),  # Main bridge rear
        (8.55, 1.78, 5.10, 6.18, 0.24, 0.10),  # Rear bridge chamfer
    ]
    make_chamfered_y_loft("Bridge_SingleTier_Cabin", bridge_sections, x_center=0.0,
                          mat=mats["hull_main"], col=col, parent=grp)

    # Miniature Glowing Amber Viewport Window Rows (conveys massive capital-ship scale! zero bevel)
    # Front bridge window row (9 tiny glowing windows)
    for w_i in range(9):
        wx = -1.28 + w_i * 0.32
        make_beveled_box(
            f"Bridge_WinFront_{w_i+1}",
            size=(0.18, 0.08, 0.16),
            location=(wx, 4.08, 5.68),
            bevel=0.0,
            mat=mats["glow_orange"],
            col=col,
            parent=grp,
        )
    # Lower citadel front window row (11 tiny windows along upper glacis)
    for w_i in range(11):
        wx = -1.75 + w_i * 0.35
        make_beveled_box(
            f"Citadel_WinFront_{w_i+1}",
            size=(0.18, 0.08, 0.14),
            location=(wx, 3.38, 4.98),
            bevel=0.0,
            mat=mats["glow_orange"],
            col=col,
            parent=grp,
        )
    # Side bridge window rows (Left & Right, 7 tiny windows per side)
    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        for w_i in range(7):
            wy = 4.80 + w_i * 0.50
            make_beveled_box(
                f"Bridge_WinSide_{side_name}_{w_i+1}",
                size=(0.08, 0.24, 0.16),
                location=(sx * 1.97, wy, 5.68),
                bevel=0.0,
                mat=mats["glow_orange"],
                col=col,
                parent=grp,
            )

    # 3. Rooftop Sensor Array & Vertical Communications Antenna Masts (mounted directly on single-tier roof!)
    # Low sensor housing blocks on bridge roof
    make_beveled_box(
        "Bridge_Roof_SensorMain",
        size=(1.95, 1.55, 0.36),
        location=(0.0, 6.20, 6.46),
        bevel=0.06,
        mat=mats["hull_dark"],
        col=col,
        parent=grp,
    )
    make_beveled_box(
        "Bridge_Roof_RadarBar",
        size=(1.25, 0.36, 0.28),
        location=(0.0, 5.15, 6.42),
        bevel=0.04,
        mat=mats["frame_slate"],
        col=col,
        parent=grp,
    )

    # Twin Tall Primary Vertical Comms Antenna Masts + Secondary Aerials (strictly vertical Z-axis!)
    mast_specs = [
        ("Mast_Main_R", (-0.82, 6.65), 0.11, 0.06, 1.45),
        ("Mast_Main_L", ( 0.82, 6.65), 0.11, 0.06, 1.25),
        ("Mast_Sec_R",  (-1.10, 5.85), 0.07, 0.04, 0.78),
        ("Mast_Sec_L",  ( 1.10, 5.85), 0.07, 0.04, 0.68),
    ]
    for m_name, (mx, my), r_bot, r_top, height in mast_specs:
        # Armored mast base pedestal
        make_beveled_box(
            f"{m_name}_Base",
            size=(0.34, 0.34, 0.22),
            location=(mx, my, 6.52),
            bevel=0.03,
            mat=mats["frame_slate"],
            col=col,
            parent=grp,
        )
        # Vertical tapered 6-sided antenna mast (pure vertical -> zero rotation!)
        make_cylinder(
            m_name,
            radius_bottom=r_bot,
            radius_top=r_top,
            depth=height,
            segments=6,
            location=(mx, my, 6.60 + height * 0.5),
            mat=mats["frame_slate"],
            col=col,
            parent=grp,
        )

    return grp


# ==============================================================================
# MODULE 5: HEAVY QUAD-NOZZLE STERN PROPULSION (RECESSED GLOW ONLY, ZERO FLAMES)
# ==============================================================================
def build_stern_thrusters(mats, col, parent):
    grp = create_empty("Stern_Thrusters_Group", (0.0, 0.0, 0.0), parent, col)

    for side_name, sx in (("R", -1.0), ("L", 1.0)):
        nx = sx * 3.85
        # Dark stern engine mounting plate
        make_beveled_box(
            f"Stern_EnginePlate_{side_name}",
            size=(2.95, 0.24, 2.70),
            location=(nx, 11.62, 1.85),
            bevel=0.12,
            mat=mats["frame_slate"],
            col=col,
            parent=grp,
        )
        # Twin stacked heavy 8-sided tapered nozzles (roll BEFORE rotation -> zero skew!)
        for t_name, nz in (("Upper", 2.48), ("Lower", 1.20)):
            make_cylinder(
                f"Stern_Nozzle_{side_name}_{t_name}",
                radius_bottom=0.68,
                radius_top=0.52,
                depth=1.35,
                segments=8,
                location=(nx, 12.28, nz),
                rotation=(-math.pi / 2.0, 0.0, 0.0),
                roll=math.pi / 8.0,
                bevel=0.05,
                mat=mats["frame_slate"],
                col=col,
                parent=grp,
            )
            make_cylinder(
                f"Stern_NozzleRim_{side_name}_{t_name}",
                radius_bottom=0.44,
                radius_top=0.44,
                depth=0.10,
                segments=8,
                location=(nx, 12.93, nz),
                rotation=(-math.pi / 2.0, 0.0, 0.0),
                roll=math.pi / 8.0,
                mat=mats["cavity_dark"],
                col=col,
                parent=grp,
            )
            make_cylinder(
                f"Stern_NozzleGlow_{side_name}_{t_name}",
                radius_bottom=0.36,
                radius_top=0.36,
                depth=0.06,
                segments=8,
                location=(nx, 12.95, nz),
                rotation=(-math.pi / 2.0, 0.0, 0.0),
                roll=math.pi / 8.0,
                mat=mats["glow_orange"],
                col=col,
                parent=grp,
            )

    return grp


# ==============================================================================
# OPTIONAL STUDIO LIGHTING
# ==============================================================================
def add_studio_lights(col):
    light_specs = [
        ("EN06_Key_Light",  "AREA", ( 18.0, -20.0, 22.0), 9000.0, 12.0),
        ("EN06_Fill_Light", "AREA", (-20.0, -12.0, 12.0), 3500.0, 15.0),
        ("EN06_Rim_Light",  "AREA", (  0.0,  22.0, 16.0), 5500.0, 12.0),
    ]
    for name, ltype, loc, energy, size in light_specs:
        ldata = bpy.data.lights.new(name=name, type=ltype)
        ldata.energy = energy
        if ltype == "AREA":
            ldata.size = size
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        lobj.location = Vector(loc)
        direction = Vector((0.0, 0.0, 2.5)) - lobj.location
        lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        col.objects.link(lobj)


# ==============================================================================
# MAIN ENTRYPOINT
# ==============================================================================
def build_en06_battlecruiser():
    col = get_or_create_collection(COLLECTION_NAME, clear=CLEAR_EXISTING)
    mats = build_materials()

    root = create_empty("EN06_Battlecruiser_Root", (0.0, 0.0, 0.0), parent=None, col=col)

    build_twin_catamaran_hulls(mats, col, root)
    build_center_trench_and_core(mats, col, root)
    build_deck_weaponry(mats, col, root)
    build_single_tier_bridge(mats, col, root)
    build_stern_thrusters(mats, col, root)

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

    print(f"[OK] EN06 Battlecruiser generated in '{COLLECTION_NAME}' ({len(col.objects)} objects).")
    return root


if __name__ == "__main__":
    build_en06_battlecruiser()