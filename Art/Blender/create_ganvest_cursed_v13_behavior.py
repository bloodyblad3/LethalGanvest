"""Create a stylized, cursed Ganvest-inspired Lethal Company enemy blockout.
Version: v13 - expressive pursuit, observe, summon, talk and stun actions; preserves the v12 idle gesture.

Run with Blender 4.5 LTS or newer:
    blender --background --python create_ganvest_cursed.py

Outputs beside this script:
    Ganvest_Cursed_Rigged.blend
    Ganvest_Cursed_Rigged.fbx

This is a procedural low-poly character blockout with semantic per-part skinning.
Face, ears and jewelry are bound to Head; torso/jacket to Chest; limbs and fingers
to their intended bones. Idle v12 places the right hand beside the face with a forward-facing palm, middle finger extended, and the remaining fingers curled back toward the palm.
"""
from pathlib import Path
import math
import re
import bpy
from mathutils import Vector, Euler, Matrix

OUT = Path(__file__).resolve().parent
scene = bpy.context.scene

# -----------------------------------------------------------------------------
# Scene and materials
# -----------------------------------------------------------------------------
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)


def mat(name, color, metallic=0.0, roughness=0.75):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1.0)
    m.use_nodes = True
    p = m.node_tree.nodes.get("Principled BSDF")
    p.inputs["Base Color"].default_value = (*color, 1.0)
    p.inputs["Metallic"].default_value = metallic
    p.inputs["Roughness"].default_value = roughness
    return m

M = {
    "skin": mat("Skin - sickly porcelain", (0.62, 0.48, 0.43), 0.0, 0.9),
    "leather": mat("Jacket - cracked black leather", (0.025, 0.022, 0.03), 0.05, 0.52),
    "leather_hi": mat("Jacket seams - graphite", (0.12, 0.105, 0.12), 0.1, 0.48),
    "shirt": mat("Shirt - filthy charcoal", (0.075, 0.055, 0.075), 0.0, 0.95),
    "pants": mat("Trousers - near black", (0.035, 0.032, 0.04), 0.0, 0.95),
    "boot": mat("Boots - rubber", (0.018, 0.02, 0.025), 0.0, 0.9),
    "hair": mat("Hair - midnight", (0.025, 0.018, 0.055), 0.05, 0.5),
    "purple": mat("Hair tips - toxic violet", (0.34, 0.035, 0.62), 0.05, 0.48),
    "cyan": mat("Hair tips - cold cyan", (0.03, 0.48, 0.52), 0.05, 0.48),
    "tattoo": mat("Tattoo ink - blue black", (0.035, 0.065, 0.12), 0.0, 0.95),
    "tattoo_red": mat("Tattoo ink - dried rose", (0.46, 0.035, 0.075), 0.0, 0.95),
    "white": mat("Eyes and teeth - dirty ivory", (0.82, 0.79, 0.68), 0.0, 0.62),
    "black": mat("Pupils and mouth", (0.006, 0.003, 0.008), 0.0, 0.4),
    "gold": mat("Chain - tarnished gold", (0.72, 0.39, 0.06), 0.78, 0.28),
    "silver": mat("Piercings - cold steel", (0.55, 0.62, 0.68), 0.85, 0.22),
    "red": mat("Small details - warning red", (0.55, 0.012, 0.025), 0.1, 0.5),
}

parts = []


def finish(obj, name, material, smooth=False):
    obj.name = name
    if material:
        obj.data.materials.append(material)
    if obj.type == "MESH":
        for p in obj.data.polygons:
            p.use_smooth = smooth
    parts.append(obj)
    return obj


def uv(name, loc, scale, material, segments=12, rings=8, smooth=False, rotation=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, location=loc)
    o = bpy.context.object
    o.scale = scale
    if rotation is not None:
        # Orient the ellipsoid before joining it into the skinned character mesh.
        o.rotation_mode = "QUATERNION"
        o.rotation_quaternion = rotation
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(o, name, material, smooth)


def cube(name, loc, scale, material, bevel=0.04, rotation=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object
    o.dimensions = scale
    if rotation:
        o.rotation_euler = rotation
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = o.modifiers.new("soft low-poly edges", "BEVEL")
        mod.width = bevel
        mod.segments = 1
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return finish(o, name, material, False)


def cyl(name, loc, radius, depth, material, rotation=None, vertices=10):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=loc)
    o = bpy.context.object
    if rotation:
        o.rotation_euler = rotation
    return finish(o, name, material, False)


def cone(name, loc, radius1, radius2, depth, material, rotation=None, vertices=7):
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius1, radius2=radius2, depth=depth, location=loc)
    o = bpy.context.object
    if rotation:
        o.rotation_euler = rotation
    return finish(o, name, material, False)


def torus(name, loc, major, minor, material, rotation=None):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                    major_segments=12, minor_segments=6, location=loc)
    o = bpy.context.object
    if rotation:
        o.rotation_euler = rotation
    return finish(o, name, material, True)


def line(name, points, material, radius=0.009, cyclic=False):
    c = bpy.data.curves.new(name, "CURVE")
    c.dimensions = "3D"
    c.resolution_u = 1
    c.bevel_depth = radius
    c.bevel_resolution = 1
    s = c.splines.new("POLY")
    s.points.add(len(points) - 1)
    for p, co in zip(s.points, points):
        p.co = (*co, 1.0)
    s.use_cyclic_u = cyclic
    o = bpy.data.objects.new(name, c)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(material)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.object
    o.select_set(False)
    parts.append(o)
    return o

# -----------------------------------------------------------------------------
# Boots, legs, and narrow cursed torso
# Front of the character faces -Y. Feet sit at Z=0; overall height ~2.05 m.
# -----------------------------------------------------------------------------
for side, x in (("L", -0.19), ("R", 0.19)):
    cube(f"{side} boot sole", (x, -0.055, 0.085), (0.26, 0.43, 0.12), M["boot"], 0.035)
    uv(f"{side} boot upper", (x, -0.025, 0.20), (0.125, 0.22, 0.16), M["leather"], 10, 6)
    cube(f"{side} shin", (x, 0.0, 0.48), (0.18, 0.22, 0.55), M["pants"], 0.035)
    cube(f"{side} thigh", (x, 0.015, 0.79), (0.22, 0.25, 0.36), M["pants"], 0.04)
    # Slightly mismatched knee pads contribute to the deliberately cursed look.
    uv(f"{side} knee patch", (x, -0.132, 0.56), (0.105, 0.035, 0.075), M["leather_hi"], 8, 5)

uv("pelvis", (0.0, 0.015, 0.91), (0.32, 0.22, 0.20), M["pants"])
uv("torso shirt", (0.0, 0.015, 1.20), (0.36, 0.235, 0.40), M["shirt"])

# Open jacket body and wide, uneven lapels.
uv("jacket back", (0.0, 0.085, 1.22), (0.46, 0.22, 0.42), M["leather"])
cube("left jacket front", (-0.205, -0.205, 1.22), (0.19, 0.105, 0.52), M["leather"], 0.035, (0.0, -0.10, -0.04))
cube("right jacket front", (0.205, -0.205, 1.22), (0.19, 0.105, 0.52), M["leather"], 0.035, (0.0, 0.10, 0.04))
# Crooked oversized lapels.
cube("left lapel", (-0.17, -0.275, 1.43), (0.20, 0.055, 0.36), M["leather_hi"], 0.018, (0.0, -0.38, -0.18))
cube("right lapel", (0.18, -0.278, 1.40), (0.18, 0.06, 0.34), M["leather_hi"], 0.018, (0.0, 0.32, 0.20))
# Chest opening is visible between jacket panels.
line("jacket left piping", [(-0.29,-0.263,1.47),(-0.25,-0.273,1.31),(-0.22,-0.263,1.03)], M["silver"], 0.008)
line("jacket right piping", [(0.28,-0.263,1.45),(0.25,-0.273,1.25),(0.22,-0.263,1.02)], M["silver"], 0.008)
for x in (-0.27, 0.27):
    for z in (1.20, 1.33):
        cyl("jacket snap", (x, -0.271, z), 0.018, 0.012, M["silver"], (math.pi/2,0,0), 8)

# Long sleeves, angular elbows, and deliberately oriented hands.
# IMPORTANT: Blender bone local Y follows head->tail and EditBone.align_roll(v)
# aligns bone local Z to v. Therefore the hand mesh MUST use the same basis:
# local X = forearm_dir x back_axis, local Y = forearm_dir, local Z = back_axis.
# Earlier versions built the palm with its long axis on mesh-local Z while the
# bone's long axis was local Y. That frame mismatch made hand rotations look twisted.
def hand_frame(wrist, elbow):
    forearm_dir = (wrist - elbow).normalized()
    back_axis = Vector((0.0, 1.0, 0.0))
    palm_x = forearm_dir.cross(back_axis).normalized()
    # Matrix columns now exactly match Blender's bone local X/Y/Z axes.
    orientation = Matrix((palm_x, forearm_dir, back_axis)).transposed().to_quaternion()
    return forearm_dir, palm_x, back_axis, orientation

HAND_LAYOUT = {}
for side, sign in (("L", -1), ("R", 1)):
    shoulder = Vector((sign*0.34, 0.005, 1.43))
    elbow = Vector((sign*0.59, -0.005, 1.20))
    wrist = Vector((sign*0.82, -0.015, 0.98))
    upper_vec = elbow - shoulder
    lower_vec = wrist - elbow
    uv(f"{side} shoulder", shoulder, (0.20,0.20,0.19), M["leather"])
    cyl(f"{side} upper sleeve", (shoulder+elbow)/2, 0.135, upper_vec.length, M["leather"], upper_vec.to_track_quat("Z","Y").to_euler(), 10)
    uv(f"{side} elbow", elbow, (0.14,0.14,0.14), M["leather"])
    cyl(f"{side} lower sleeve", (elbow+wrist)/2, 0.112, lower_vec.length, M["leather"], lower_vec.to_track_quat("Z","Y").to_euler(), 10)
    forearm_dir, palm_x, back_axis, hand_rotation = hand_frame(wrist, elbow)
    # The cuff's ring plane must also be perpendicular to the forearm axis.
    cuff_rotation = forearm_dir.to_track_quat("Z", "Y").to_euler()
    torus(f"{side} cuff ring", wrist, 0.104, 0.016, M["leather_hi"], cuff_rotation)

    palm_center = wrist + forearm_dir * 0.125 + Vector((0.0, -0.030, 0.0))
    # Palm's long axis follows the arm outwards through the wrist, never into the sleeve.
    # Mesh local Y is the long palm axis, just like the bone local Y axis.
    uv(f"{side} hand", palm_center, (0.082,0.112,0.055), M["skin"], 12, 8, rotation=hand_rotation)

    finger_bases = []
    for finger in range(4):
        lateral_offset = (finger - 1.5) * 0.038
        base = wrist + forearm_dir * 0.185 + palm_x * lateral_offset + Vector((0.0, -0.035, 0.0))
        finger_bases.append(base)
        finger_center = base + forearm_dir * 0.060
        finger_rotation = hand_rotation
        # Finger length is now on mesh-local Y (the bone's longitudinal axis).
        uv(f"{side} finger {finger}", finger_center, (0.018,0.067,0.020), M["skin"], 8, 6, rotation=finger_rotation)

    # Project the character's left/right direction onto the plane perpendicular
    # to the forearm so both thumbs point outward, not toward the torso.
    outside = Vector((float(sign), 0.0, 0.0))
    outside = (outside - forearm_dir * outside.dot(forearm_dir)).normalized()
    thumb_dir = (forearm_dir * 0.28 + outside * 0.96).normalized()
    thumb_base = wrist + forearm_dir * 0.165 + outside * 0.060 + Vector((0.0, -0.035, 0.0))
    thumb_center = thumb_base + thumb_dir * 0.045
    thumb_x = thumb_dir.cross(back_axis).normalized()
    thumb_rotation = Matrix((thumb_x, thumb_dir, back_axis)).transposed().to_quaternion()
    uv(f"{side} thumb", thumb_center, (0.024,0.055,0.022), M["skin"], 8, 6, rotation=thumb_rotation)

    HAND_LAYOUT[side] = {
        "wrist": wrist,
        "forearm_dir": forearm_dir,
        "palm_x": palm_x,
        "back_axis": back_axis,
        "finger_bases": finger_bases,
        "thumb_base": thumb_base,
        "thumb_dir": thumb_dir,
    }

# Neck and collar.
cyl("long neck", (0.0, 0.0, 1.61), 0.145, 0.30, M["skin"], vertices=10)
uv("neck shadow", (0.0, -0.04, 1.50), (0.17,0.16,0.10), M["skin"])

# -----------------------------------------------------------------------------
# Oversized, uneven head; huge eyes; unsettling grin; piercings.
# -----------------------------------------------------------------------------
uv("oversized head", (0.0, 0.0, 1.80), (0.49,0.38,0.54), M["skin"], 14, 10)
# Jaw and cheekbones give a severe caricature profile.
uv("jaw", (0.0, -0.035, 1.55), (0.36,0.33,0.23), M["skin"], 12, 8)
uv("left cheek", (-0.31,-0.235,1.64), (0.19,0.14,0.15), M["skin"])
uv("right cheek", (0.31,-0.235,1.64), (0.19,0.14,0.15), M["skin"])

# Oversized asymmetrical eyeballs and pupils.
for side, x, z in (("L",-0.205,1.88),("R",0.205,1.91)):
    uv(f"{side} eye socket", (x,-0.315,z), (0.18,0.105,0.145), M["tattoo"], 10, 6)
    uv(f"{side} eyeball", (x,-0.389,z), (0.135,0.075,0.105), M["white"], 12, 8, True)
    uv(f"{side} pupil", (x+0.025,-0.452,z-0.01), (0.050,0.025,0.068), M["black"], 10, 6)
    uv(f"{side} iris glint", (x+0.035,-0.472,z+0.025), (0.015,0.009,0.018), M["white"], 8, 5)
# Heavy crooked eyebrows.
line("left eyebrow", [(-0.36,-0.414,2.035),(-0.21,-0.442,2.07),(-0.07,-0.405,2.02)], M["hair"], 0.035)
line("right eyebrow", [(0.07,-0.41,2.04),(0.22,-0.44,2.075),(0.37,-0.40,2.01)], M["hair"], 0.035)
# Nose with an exaggerated tip.
uv("nose bridge", (0.0,-0.365,1.73), (0.085,0.12,0.17), M["skin"])
uv("nose tip", (0.0,-0.465,1.67), (0.12,0.105,0.075), M["skin"])
# Wide, dark grin and uneven teeth.
uv("nightmare grin", (0.0,-0.438,1.505), (0.285,0.075,0.095), M["black"], 14, 6)
for i, x in enumerate((-0.19,-0.12,-0.04,0.045,0.13,0.20)):
    height = 0.055 if i in (1,4) else 0.035
    cube(f"crooked tooth {i}", (x,-0.512,1.535), (0.045,0.025,height), M["white"], 0.006,
         (0.0, 0.0, (i-2.5)*0.05))
# Small lower fangs.
cone("left fang", (-0.17,-0.515,1.465), 0.028, 0.003, 0.09, M["white"], (math.pi,0,0), 6)
cone("right fang", (0.17,-0.515,1.465), 0.028, 0.003, 0.09, M["white"], (math.pi,0,0), 6)

# Ears and deliberately excessive jewellery.
for side, x in (("L",-0.49),("R",0.49)):
    uv(f"{side} ear", (x,0.0,1.78), (0.11,0.12,0.19), M["skin"], 10, 6)
    torus(f"{side} ear hoop", (x,-0.085,1.68), 0.075, 0.018, M["silver"], (math.pi/2,0,0))
    torus(f"{side} upper ear ring", (x*0.98,-0.025,1.88), 0.045, 0.012, M["silver"], (math.pi/2,0,0))
torus("septum ring", (0.0,-0.50,1.625), 0.052, 0.012, M["silver"], (math.pi/2,0,0))
uv("lip stud", (0.205,-0.442,1.475), (0.025,0.018,0.025), M["silver"], 8, 5)

# -----------------------------------------------------------------------------
# Cursed punk hair: dark cap + uneven violet/cyan spikes.
# -----------------------------------------------------------------------------
uv("hair cap", (0.0,0.005,2.19), (0.47,0.37,0.19), M["hair"], 12, 6)
spikes = [
    (-0.40,0.02,2.27,-0.55,-0.10,0.34,"purple"),
    (-0.29,0.02,2.31,-0.33,-0.05,0.46,"purple"),
    (-0.15,0.02,2.34,-0.12,0.00,0.48,"cyan"),
    (0.00,0.02,2.35,0.02,0.00,0.55,"purple"),
    (0.15,0.02,2.33,0.20,0.02,0.48,"cyan"),
    (0.30,0.02,2.29,0.40,0.0,0.42,"purple"),
    (0.41,0.02,2.23,0.58,0.05,0.31,"cyan"),
    (-0.30,0.12,2.23,-0.42,0.30,0.28,"cyan"),
    (0.28,0.12,2.23,0.44,0.35,0.29,"purple"),
]
for i,(x,y,z,tx,ty,length,color) in enumerate(spikes):
    start = Vector((x,y,z))
    end = Vector((x+tx*length, y+ty*length, z+length))
    mid = (start+end)/2
    direction = end-start
    rot = direction.to_track_quat("Z","Y").to_euler()
    cone(f"punk spike {i}", mid, 0.115 if i%2==0 else 0.09, 0.003, direction.length, M[color], rot, 7)

# -----------------------------------------------------------------------------
# Face, neck and chest tattoo graphics. These are raised ink lines in the
# blockout; replace/refine with texture decals after UV unwrapping.
# -----------------------------------------------------------------------------
# Forehead scribble / rose-like angular motif.
line("forehead tattoo outline", [(-0.31,-0.365,2.08),(-0.20,-0.405,2.14),(-0.06,-0.405,2.10),(0.07,-0.405,2.15),(0.25,-0.37,2.08)], M["tattoo"], 0.012)
line("forehead red slash", [(-0.31,-0.382,1.99),(-0.20,-0.428,2.025),(-0.10,-0.426,1.98)], M["tattoo_red"], 0.015)
# Under-eye tear marks.
line("left under eye tattoo", [(-0.31,-0.392,1.79),(-0.35,-0.402,1.72),(-0.33,-0.393,1.67)], M["tattoo_red"], 0.012)
line("right under eye tattoo", [(0.31,-0.392,1.80),(0.35,-0.402,1.73),(0.34,-0.392,1.69)], M["tattoo"], 0.010)
# Neck scribbles.
line("neck ink left", [(-0.09,-0.145,1.62),(-0.17,-0.14,1.58),(-0.08,-0.15,1.54),(-0.02,-0.15,1.58)], M["tattoo"], 0.012)
line("neck ink right", [(0.08,-0.145,1.62),(0.17,-0.14,1.58),(0.08,-0.15,1.54),(0.02,-0.15,1.58)], M["tattoo_red"], 0.010)
# Visible chest tattoos between jacket fronts.
line("chest tattoo A", [(-0.12,-0.315,1.35),(-0.03,-0.325,1.30),(0.05,-0.32,1.34),(0.14,-0.30,1.29)], M["tattoo"], 0.012)
line("chest tattoo B", [(-0.14,-0.31,1.20),(-0.07,-0.325,1.15),(0.00,-0.33,1.20),(0.08,-0.318,1.13),(0.15,-0.30,1.19)], M["tattoo_red"], 0.010)
# Removed misplaced hand-tattoo triangles from the blockout.

# -----------------------------------------------------------------------------
# Tarnished gold chain, oversized medallion, jacket zips and hardware.
# -----------------------------------------------------------------------------
line("gold necklace", [(-0.23,-0.255,1.49),(-0.19,-0.31,1.38),(-0.12,-0.33,1.31),(0,-0.345,1.28),
                       (0.12,-0.33,1.31),(0.19,-0.31,1.38),(0.23,-0.255,1.49)], M["gold"], 0.018)
torus("medallion bail", (0.0,-0.354,1.25), 0.045, 0.012, M["gold"], (math.pi/2,0,0))
cyl("gold medallion", (0.0,-0.38,1.16), 0.105, 0.035, M["gold"], (math.pi/2,0,0), 12)
uv("medallion center", (0.0,-0.405,1.16), (0.055,0.014,0.055), M["red"], 10, 6)
line("medallion scratch", [(-0.04,-0.423,1.19),(0.0,-0.425,1.13),(0.04,-0.423,1.19)], M["silver"], 0.006)
# Zipper teeth along jacket edge.
for i in range(7):
    z = 1.03 + i*0.055
    cube(f"zipper tooth {i}", (0.245,-0.276,z), (0.035,0.012,0.014), M["silver"], 0.003)

# -----------------------------------------------------------------------------
# Semantic skinning: assign each disconnected primitive to its intended bone
# BEFORE joining. Never infer a limb from the nearest bone in 3D space.
# -----------------------------------------------------------------------------
FINGER_GROUPS = {
    "L": {0: "Pinky.L", 1: "RingFinger.L", 2: "MiddleFinger.L", 3: "IndexFinger.L"},
    "R": {0: "Pinky.R", 1: "RingFinger.R", 2: "MiddleFinger.R", 3: "IndexFinger.R"},
}

def semantic_bone_for_part(obj):
    """Return an explicit deform bone for each generated mesh island.

    This model is assembled from disconnected primitives.  Every primitive is
    classified by its semantic name; there is deliberately no nearest-bone or
    generic torso fallback because either can attach face/jewellery to an arm.
    """
    name = obj.name.lower().strip()

    # Head, face, ears, hair and head-mounted jewellery.
    head_tokens = (
        "head", "jaw", "cheek", "eye", "pupil", "iris", "eyebrow",
        "nose", "grin", "tooth", "fang", "ear", "hair", "spike",
        "forehead", "under eye", "septum", "lip stud",
    )
    if any(token in name for token in head_tokens):
        return "Head"

    # Neck details must not inherit the chest or either arm.
    if any(token in name for token in ("long neck", "neck shadow", "neck ink")):
        return "Neck"

    if "pelvis" in name:
        return "Hips"

    # Explicit left/right limb pieces.
    side = None
    rest = name
    if name.startswith("l "):
        side, rest = "L", name[2:]
    elif name.startswith("r "):
        side, rest = "R", name[2:]

    if side:
        if "finger" in rest:
            match = re.search(r"finger\s+(\d+)", rest)
            if match:
                index = int(match.group(1))
                return FINGER_GROUPS[side].get(index, f"Hand.{side}")
        if "thumb" in rest:
            return f"Thumb.{side}"
        if "shoulder" in rest or "upper sleeve" in rest:
            return f"UpperArm.{side}"
        if "elbow" in rest or "lower sleeve" in rest:
            return f"LowerArm.{side}"
        if "cuff ring" in rest:
            return f"LowerArm.{side}"
        if "hand" in rest:
            return f"Hand.{side}"
        if "boot" in rest:
            return f"Foot.{side}"
        if "shin" in rest or "knee" in rest:
            return f"LowerLeg.{side}"
        if "thigh" in rest:
            return f"UpperLeg.{side}"

    # Cuff rings remain on the forearm; only the palm and fingers follow Hand.
    # The central shirt volume occupies the lower torso and follows Spine.
    # Jacket panels, lapels and attached chest ornaments follow Chest.
    if "torso shirt" in name or name == "shirt":
        return "Spine"

    chest_tokens = (
        "jacket", "lapel", "piping", "snap", "chest tattoo",
        "necklace", "medallion", "zipper", "shirt seam",
    )
    if any(token in name for token in chest_tokens):
        return "Chest"

    # Fail loudly so a newly added mesh cannot silently receive bad weights.
    raise RuntimeError(
        f"Unclassified mesh part '{obj.name}'. Add an explicit semantic bone mapping."
    )

for part in parts:
    if part.type != "MESH" or not part.data.vertices:
        continue
    group_name = semantic_bone_for_part(part)
    group = part.vertex_groups.get(group_name) or part.vertex_groups.new(name=group_name)
    group.add(list(range(len(part.data.vertices))), 1.0, "REPLACE")
    print(f"[Ganvest skinning] {part.name} -> {group_name}")

# -----------------------------------------------------------------------------
# Merge character pieces into one multi-material static mesh for easy Mixamo
# auto-rigging. Stage/camera/lights are added separately and not exported.
# -----------------------------------------------------------------------------
bpy.ops.object.select_all(action="DESELECT")
for o in parts:
    if o.name in bpy.data.objects:
        o.select_set(True)
active = parts[0]
bpy.context.view_layer.objects.active = active
bpy.ops.object.join()
model = bpy.context.object
model.name = "Ganvest_Cursed_Blockout"
model.data.name = "Ganvest_Cursed_Blockout_Mesh"
bpy.ops.object.origin_set(type="ORIGIN_CURSOR", center="MEDIAN")
model.location = (0.0,0.0,0.0)
# Keep low-poly facets visible; the Unity artist may alter smoothing per material.
for poly in model.data.polygons:
    poly.use_smooth = False

# -----------------------------------------------------------------------------
# Procedural humanoid rig. Each disconnected primitive is assigned to a
# semantically selected bone before mesh joining; no nearest-bone heuristic is used.
# -----------------------------------------------------------------------------
ARMATURE_BONES = {
    "Root": ((0, 0, 0.00), (0, 0, 0.92), None),
    "Hips": ((0, 0, 0.88), (0, 0, 1.06), "Root"),
    "Spine": ((0, 0, 1.02), (0, 0, 1.34), "Hips"),
    "Chest": ((0, 0, 1.31), (0, 0, 1.55), "Spine"),
    "Neck": ((0, 0, 1.52), (0, 0, 1.72), "Chest"),
    "Head": ((0, 0, 1.70), (0, 0, 2.15), "Neck"),
    "UpperArm.L": ((-0.31, 0, 1.43), (-0.59, 0, 1.20), "Chest"),
    "LowerArm.L": ((-0.59, 0, 1.20), (-0.82, 0, 0.98), "UpperArm.L"),
    "Hand.L": ((-0.82, 0, 0.98), (-1.01, 0, 0.79), "LowerArm.L"),
    "UpperArm.R": ((0.31, 0, 1.43), (0.59, 0, 1.20), "Chest"),
    "LowerArm.R": ((0.59, 0, 1.20), (0.82, 0, 0.98), "UpperArm.R"),
    "Hand.R": ((0.82, 0, 0.98), (1.01, 0, 0.79), "LowerArm.R"),
    "UpperLeg.L": ((-0.18, 0, 0.94), (-0.19, 0, 0.56), "Hips"),
    "LowerLeg.L": ((-0.19, 0, 0.56), (-0.19, 0, 0.23), "UpperLeg.L"),
    "Foot.L": ((-0.19, 0, 0.23), (-0.19, -0.24, 0.08), "LowerLeg.L"),
    "UpperLeg.R": ((0.18, 0, 0.94), (0.19, 0, 0.56), "Hips"),
    "LowerLeg.R": ((0.19, 0, 0.56), (0.19, 0, 0.23), "UpperLeg.R"),
    "Foot.R": ((0.19, 0, 0.23), (0.19, -0.24, 0.08), "LowerLeg.R"),
}

# Individual finger bones use the same local Y axis as their mesh geometry.
for side, sign in (("L", -1), ("R", 1)):
    layout = HAND_LAYOUT[side]
    wrist = layout["wrist"]
    forearm_dir = layout["forearm_dir"]
    finger_bases = layout["finger_bases"]
    thumb_base = layout["thumb_base"]
    thumb_dir = layout["thumb_dir"]
    ARMATURE_BONES[f"Hand.{side}"] = (
        tuple(wrist), tuple(wrist + forearm_dir * 0.245), f"LowerArm.{side}"
    )
    for finger in range(4):
        finger_name = FINGER_GROUPS[side][finger]
        base = finger_bases[finger]
        ARMATURE_BONES[finger_name] = (
            tuple(base), tuple(base + forearm_dir * 0.125), f"Hand.{side}"
        )
    ARMATURE_BONES[f"Thumb.{side}"] = (
        tuple(thumb_base), tuple(thumb_base + thumb_dir * 0.095), f"Hand.{side}"
    )

bpy.ops.object.select_all(action="DESELECT")
bpy.ops.object.armature_add(enter_editmode=True, location=(0, 0, 0))
rig = bpy.context.object
rig.name = "Ganvest_Cursed_Rig"
rig.data.name = "Ganvest_Cursed_Armature"
rig.show_in_front = True
edit_bones = rig.data.edit_bones
edit_bones.remove(edit_bones[0])
for bone_name, (head, tail, parent_name) in ARMATURE_BONES.items():
    bone = edit_bones.new(bone_name)
    bone.head = Vector(head)
    bone.tail = Vector(tail)
    bone.use_deform = bone_name != "Root"
    if parent_name:
        bone.parent = edit_bones[parent_name]
        bone.use_connect = False
    if bone_name.startswith(("Hand.", "Pinky.", "RingFinger.", "MiddleFinger.", "IndexFinger.", "Thumb.")):
        # Blender align_roll aligns local Z; mesh local Z is the back axis (+Y).
        bone.align_roll(Vector((0.0, 1.0, 0.0)))
bpy.ops.object.mode_set(mode="OBJECT")

# Preserve the original model transform. The armature is at the world origin.
armature_modifier = model.modifiers.new("Ganvest Humanoid Skin", "ARMATURE")
armature_modifier.object = rig
model.parent = rig
model.matrix_parent_inverse = rig.matrix_world.inverted()

# The per-part semantic vertex groups were merged with the mesh above.
# Validate that every deform bone has a populated group; do not reassign by proximity.
required_groups = [name for name, (_head, _tail, _parent) in ARMATURE_BONES.items() if name != "Root"]
missing_groups = [name for name in required_groups if model.vertex_groups.get(name) is None]
if missing_groups:
    raise RuntimeError("Missing semantic skin groups: " + ", ".join(missing_groups))

empty_groups = []
for name in required_groups:
    group = model.vertex_groups.get(name)
    used = False
    for vertex in model.data.vertices:
        if any(item.group == group.index and item.weight > 0.0 for item in vertex.groups):
            used = True
            break
    if not used:
        empty_groups.append(name)
if empty_groups:
    raise RuntimeError("Empty semantic skin groups: " + ", ".join(empty_groups))
print(f"[Ganvest skinning] Validated {len(required_groups)} semantic deform groups.")

for pose_bone in rig.pose.bones:
    pose_bone.rotation_mode = "XYZ"

# First-pass clips for the Unity Animator. Looping clips end in their starting pose.
def create_action(name, keyframes):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = action
    for frame, pose in keyframes:
        scene.frame_set(frame)
        for pose_bone in rig.pose.bones:
            pose_bone.rotation_euler = Euler(pose.get(pose_bone.name, (0.0, 0.0, 0.0)), "XYZ")
            pose_bone.keyframe_insert(data_path="rotation_euler", frame=frame, group=pose_bone.name)
    rig.animation_data.action = None
    return action

# Idle: relaxed slouch, left arm loose, right hand held beside the face with
# middle finger extended while index/ring/pinky curl. Subtle head/chest motion
# keeps the pose alive without sacrificing the readable gesture.
# Idle v12: the v10 diagnostic exposed two independent errors:
# 1) The wrist was at Y=-0.12 while the torso front reaches about Y=-0.43.
#    Since the character faces -Y, the hand was buried inside the torso depth.
# 2) Hand local Z is the DORSAL/back-of-hand axis (+Y), not the palm normal.
#    The v10 hint (-Y) flipped the back of the hand toward the camera, turning
#    the palm away. Keep local Z at +Y; the actual palm normal is -local Z.
# The new elbow/wrist targets preserve the original limb lengths while bringing
# the palm out of the torso and beside the right side of the face.
def set_pose_bone_between(bone_name, start, end, z_hint):
    start = Vector(start)
    end = Vector(end)
    direction = end - start
    if direction.length < 1e-6:
        raise RuntimeError(f"Idle target for {bone_name} has zero length")
    direction.normalize()

    z_axis = Vector(z_hint).normalized()
    x_axis = direction.cross(z_axis)
    if x_axis.length < 1e-5:
        fallback = Vector((1.0, 0.0, 0.0))
        if abs(direction.dot(fallback)) > 0.95:
            fallback = Vector((0.0, 0.0, 1.0))
        x_axis = direction.cross(fallback)
    x_axis.normalize()
    z_axis = x_axis.cross(direction).normalized()

    # PoseBone.matrix is expressed in armature object space. Its columns are
    # the desired bone-local X/Y/Z axes; local Y follows head -> tail.
    basis = Matrix((x_axis, direction, z_axis)).transposed().to_4x4()
    basis.translation = start
    rig.pose.bones[bone_name].matrix = basis


def create_idle_action_v12():
    action = bpy.data.actions.new("Idle")
    action.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = action

    upper = rig.data.bones["UpperArm.R"]
    shoulder = upper.head_local.copy()

    # Relaxed right-arm gesture: shoulder -> elbow moves slightly forward,
    # forearm rises and reaches forward/outward. Front is -Y. The torso front
    # is around Y=-0.43, so wrist Y=-0.54 places the whole palm ahead of it.
    # Distances stay within 0.015 m of the original armature bone lengths.
    frames = [
        (1,  Vector((0.480, -0.310, 1.340)), Vector((0.630, -0.540, 1.500)), 0.000),
        (24, Vector((0.482, -0.310, 1.345)), Vector((0.632, -0.540, 1.505)), 0.008),
        (48, Vector((0.480, -0.310, 1.340)), Vector((0.630, -0.540, 1.500)), 0.000),
    ]
    # Validate the target chain against the rest lengths before generating keys.
    elbow_check = frames[0][1]
    wrist_check = frames[0][2]
    hand_tip_check = wrist_check + Vector((0.0, 0.0, 0.245))
    for bone_name, target_length in (
        ("UpperArm.R", (elbow_check - shoulder).length),
        ("LowerArm.R", (wrist_check - elbow_check).length),
        ("Hand.R", (hand_tip_check - wrist_check).length),
    ):
        rest_length = rig.data.bones[bone_name].length
        print(f"[Idle v12] {bone_name}: target={target_length:.4f} rest={rest_length:.4f}")
        if abs(target_length - rest_length) > 0.015:
            raise RuntimeError(
                f"Idle target length mismatch for {bone_name}: "
                f"target={target_length:.4f}, rest={rest_length:.4f}"
            )


    animated_bones = [
        "Head", "UpperArm.R", "LowerArm.R", "Hand.R",
        "IndexFinger.R", "RingFinger.R", "MiddleFinger.R", "Pinky.R", "Thumb.R",
    ]

    for frame, elbow, wrist, breath in frames:
        scene.frame_set(frame)
        for pose_bone in rig.pose.bones:
            pose_bone.rotation_mode = "XYZ"
            pose_bone.location = (0.0, 0.0, 0.0)
            pose_bone.rotation_euler = (0.0, 0.0, 0.0)
            pose_bone.scale = (1.0, 1.0, 1.0)

        # Head tilt and a tiny breathing motion. Keep the chest anchor fixed so
        # the explicitly positioned arm chain remains connected at the shoulder.
        rig.pose.bones["Head"].rotation_euler = (
            0.035 + breath * 0.25,
            0.075,
            -0.16 + breath * 0.8,
        )

        bpy.context.view_layer.update()
        set_pose_bone_between("UpperArm.R", shoulder, elbow, (0.0, 1.0, 0.0))
        bpy.context.view_layer.update()
        set_pose_bone_between("LowerArm.R", elbow, wrist, (0.0, 1.0, 0.0))
        bpy.context.view_layer.update()
        palm_tip = wrist + Vector((0.0, 0.0, 0.245))
        # Hand local Z is the dorsal/back-of-hand axis (+Y). Keep it pointing
        # away from the viewer so the palm (-local Z) faces the viewer at -Y.
        set_pose_bone_between("Hand.R", wrist, palm_tip, (0.0, 1.0, 0.0))

        # Make a clear raised-middle-finger gesture:
        # - middle finger remains straight (+local Y, approximately world +Z)
        # - index/ring/pinky fold DOWN and BACK toward the palm/face (+world Y),
        #   not forward away from the face (-world Y).
        # In this hand frame local X is mirrored relative to world X. Positive
        # local-X flexion sends the finger axis toward +world Y and -world Z.
        # 2.70-2.75 rad brings the tips back onto the palm instead of splaying
        # them out in front of it.
        rig.pose.bones["IndexFinger.R"].rotation_euler = (2.75, 0.0, 0.0)
        rig.pose.bones["RingFinger.R"].rotation_euler = (2.75, 0.0, 0.0)
        rig.pose.bones["Pinky.R"].rotation_euler = (2.70, 0.0, 0.0)
        # Thumb folds inward across the palm to hold the curled fingers in.
        rig.pose.bones["Thumb.R"].rotation_euler = (0.75, 0.0, 0.10)
        rig.pose.bones["MiddleFinger.R"].rotation_euler = (0.0, 0.0, 0.0)
        bpy.context.view_layer.update()

        if frame == 1:
            for finger_name in ("IndexFinger.R", "RingFinger.R", "Pinky.R", "MiddleFinger.R"):
                pb = rig.pose.bones[finger_name]
                direction = (pb.tail - pb.head).normalized()
                print(
                    f"[Idle v12] {finger_name}: dir=({direction.x:.3f},{direction.y:.3f},{direction.z:.3f}) "
                    f"toward_face(+Y)={direction.y:.3f} downward(-Z)={-direction.z:.3f}"
                )

        for bone_name in animated_bones:
            pose_bone = rig.pose.bones[bone_name]
            pose_bone.keyframe_insert(data_path="location", frame=frame, group=bone_name)
            pose_bone.keyframe_insert(data_path="rotation_euler", frame=frame, group=bone_name)
            pose_bone.keyframe_insert(data_path="scale", frame=frame, group=bone_name)

    rig.animation_data.action = None
    return action


create_idle_action_v12()

create_action("Walk", [
    (1, {"UpperLeg.L": (0.52, 0, 0), "UpperLeg.R": (-0.52, 0, 0), "LowerLeg.L": (0.12, 0, 0), "LowerLeg.R": (0.08, 0, 0), "UpperArm.L": (-0.52, 0.08, -0.14), "UpperArm.R": (0.34, -0.06, 0.10), "LowerArm.L": (-0.20, 0, 0), "Spine": (-0.06, 0.02, -0.04), "Chest": (0.06, 0, 0.04), "Head": (0.05, 0.08, -0.13), "Hips": (0.0, 0.0, 0.06)}),
    (9, {"UpperLeg.L": (-0.52, 0, 0), "UpperLeg.R": (0.52, 0, 0), "LowerLeg.L": (0.08, 0, 0), "LowerLeg.R": (0.12, 0, 0), "UpperArm.L": (0.34, -0.06, 0.12), "UpperArm.R": (-0.52, 0.08, -0.16), "LowerArm.R": (-0.20, 0, 0), "Spine": (-0.02, -0.02, 0.04), "Chest": (-0.06, 0, -0.04), "Head": (-0.04, -0.08, 0.15), "Hips": (0.0, 0.0, -0.06)}),
    (17, {"UpperLeg.L": (0.52, 0, 0), "UpperLeg.R": (-0.52, 0, 0), "LowerLeg.L": (0.12, 0, 0), "LowerLeg.R": (0.08, 0, 0), "UpperArm.L": (-0.52, 0.08, -0.14), "UpperArm.R": (0.34, -0.06, 0.10), "LowerArm.L": (-0.20, 0, 0), "Spine": (-0.06, 0.02, -0.04), "Chest": (0.06, 0, 0.04), "Head": (0.05, 0.08, -0.13), "Hips": (0.0, 0.0, 0.06)}),
])
create_action("Run", [
    (1, {"UpperLeg.L": (0.92, 0, 0), "UpperLeg.R": (-0.92, 0, 0), "LowerLeg.L": (0.28, 0, 0), "LowerLeg.R": (0.84, 0, 0), "UpperArm.L": (-0.90, 0.10, -0.22), "UpperArm.R": (0.72, -0.10, 0.18), "LowerArm.L": (-0.55, 0, 0), "LowerArm.R": (0.30, 0, 0), "Spine": (-0.28, 0.08, -0.08), "Chest": (0.13, 0, 0.08), "Head": (-0.16, 0.10, -0.18), "Hips": (0.0, 0.0, 0.08)}),
    (7, {"UpperLeg.L": (-0.92, 0, 0), "UpperLeg.R": (0.92, 0, 0), "LowerLeg.L": (0.84, 0, 0), "LowerLeg.R": (0.28, 0, 0), "UpperArm.L": (0.72, -0.10, 0.18), "UpperArm.R": (-0.90, 0.10, -0.22), "LowerArm.L": (0.30, 0, 0), "LowerArm.R": (-0.55, 0, 0), "Spine": (-0.28, -0.08, 0.08), "Chest": (0.13, 0, -0.08), "Head": (-0.16, -0.10, 0.18), "Hips": (0.0, 0.0, -0.08)}),
    (13, {"UpperLeg.L": (0.92, 0, 0), "UpperLeg.R": (-0.92, 0, 0), "LowerLeg.L": (0.28, 0, 0), "LowerLeg.R": (0.84, 0, 0), "UpperArm.L": (-0.90, 0.10, -0.22), "UpperArm.R": (0.72, -0.10, 0.18), "LowerArm.L": (-0.55, 0, 0), "LowerArm.R": (0.30, 0, 0), "Spine": (-0.28, 0.08, -0.08), "Chest": (0.13, 0, 0.08), "Head": (-0.16, 0.10, -0.18), "Hips": (0.0, 0.0, 0.08)}),
])
create_action("Dance", [
    (1, {"UpperArm.L": (-1.35, 0.10, -0.90), "LowerArm.L": (-0.48, 0.0, 0.16), "UpperArm.R": (1.05, -0.12, 0.82), "LowerArm.R": (-0.58, 0.0, -0.12), "Head": (0.18, 0.08, -0.48), "Neck": (0.0, 0.0, -0.12), "Spine": (-0.10, 0.0, -0.14), "Chest": (0.08, 0.0, 0.10), "Hips": (0.08, 0, -0.30), "UpperLeg.L": (0.25, 0, 0), "UpperLeg.R": (-0.18, 0, 0)}),
    (12, {"UpperArm.L": (-0.45, 0.0, 1.12), "LowerArm.L": (-0.72, 0.0, -0.12), "UpperArm.R": (1.42, 0.12, -0.95), "LowerArm.R": (0.22, 0.0, 0.15), "Head": (-0.24, -0.12, 0.52), "Neck": (0.0, 0.0, 0.14), "Spine": (0.16, 0.0, 0.13), "Chest": (-0.08, 0.0, -0.12), "Hips": (-0.08, 0, 0.32), "UpperLeg.L": (-0.18, 0, 0), "UpperLeg.R": (0.28, 0, 0)}),
    (24, {"UpperArm.L": (-1.45, 0.08, -0.82), "LowerArm.L": (-0.32, 0.0, 0.20), "UpperArm.R": (0.70, -0.10, 1.15), "LowerArm.R": (-0.68, 0.0, -0.10), "Head": (0.28, 0.08, -0.60), "Neck": (0.0, 0.0, -0.14), "Spine": (-0.18, 0.0, -0.18), "Chest": (0.10, 0.0, 0.12), "Hips": (0.12, 0, -0.36), "UpperLeg.L": (0.30, 0, 0), "UpperLeg.R": (-0.22, 0, 0)}),
    (36, {"UpperArm.L": (-0.55, 0.0, 1.05), "LowerArm.L": (-0.64, 0.0, -0.12), "UpperArm.R": (1.38, 0.12, -1.02), "LowerArm.R": (0.28, 0.0, 0.14), "Head": (-0.20, -0.12, 0.56), "Neck": (0.0, 0.0, 0.12), "Spine": (0.18, 0.0, 0.13), "Chest": (-0.08, 0.0, -0.10), "Hips": (-0.10, 0, 0.30), "UpperLeg.L": (-0.22, 0, 0), "UpperLeg.R": (0.26, 0, 0)}),
    (48, {"UpperArm.L": (-1.35, 0.10, -0.90), "LowerArm.L": (-0.48, 0.0, 0.16), "UpperArm.R": (1.05, -0.12, 0.82), "LowerArm.R": (-0.58, 0.0, -0.12), "Head": (0.18, 0.08, -0.48), "Neck": (0.0, 0.0, -0.12), "Spine": (-0.10, 0.0, -0.14), "Chest": (0.08, 0.0, 0.10), "Hips": (0.08, 0, -0.30), "UpperLeg.L": (0.25, 0, 0), "UpperLeg.R": (-0.18, 0, 0)}),
])
create_action("Attack", [
    (1, {"UpperArm.R": (-0.2, 0.0, -0.20), "Spine": (0.0, 0.0, 0.0)}),
    (7, {"UpperArm.R": (-1.45, 0.0, -0.15), "LowerArm.R": (-0.45, 0.0, 0.0), "Spine": (-0.12, 0.0, 0.0), "Head": (0.08, 0.0, 0.0)}),
    (12, {"UpperArm.R": (0.85, 0.0, -0.10), "LowerArm.R": (0.15, 0.0, 0.0), "Spine": (0.18, 0.0, 0.0), "Head": (-0.08, 0.0, 0.0)}),
    (19, {"UpperArm.R": (-0.2, 0.0, -0.20), "Spine": (0.0, 0.0, 0.0)}),
])
create_action("Death", [
    (1, {"Spine": (0.0, 0.0, 0.0), "Chest": (0.0, 0.0, 0.0), "Head": (0.0, 0.0, 0.0), "UpperArm.L": (0.0, 0.0, 0.0), "UpperArm.R": (0.0, 0.0, 0.0)}),
    (8, {"Spine": (0.46, 0.0, -0.10), "Chest": (0.18, 0.0, 0.12), "Head": (-0.38, 0.12, 0.32), "UpperArm.L": (-1.05, 0.0, -0.55), "LowerArm.L": (-0.35, 0.0, 0.0), "UpperArm.R": (-0.72, 0.0, 0.80), "LowerArm.R": (-0.70, 0.0, 0.0), "UpperLeg.L": (0.20, 0, 0), "UpperLeg.R": (0.42, 0, 0)}),
    (18, {"Spine": (0.92, 0.0, 0.14), "Chest": (0.38, 0.0, -0.18), "Head": (0.66, -0.16, -0.42), "UpperArm.L": (-1.25, 0.0, -0.72), "LowerArm.L": (-0.52, 0.0, 0.10), "UpperArm.R": (-1.10, 0.0, 0.58), "LowerArm.R": (-0.45, 0.0, -0.12), "UpperLeg.L": (0.62, 0, 0), "UpperLeg.R": (0.36, 0, 0)}),
    (30, {"Spine": (1.22, 0.0, 0.08), "Chest": (0.58, 0.0, -0.08), "Head": (0.92, 0.18, -0.30), "UpperArm.L": (-1.42, 0.0, -0.85), "LowerArm.L": (-0.72, 0.0, 0.16), "UpperArm.R": (-1.24, 0.0, 0.64), "LowerArm.R": (-0.62, 0.0, -0.18), "UpperLeg.L": (0.78, 0, 0), "UpperLeg.R": (0.72, 0, 0)}),
    (42, {"Spine": (1.28, 0.0, 0.0), "Chest": (0.62, 0.0, 0.0), "Head": (0.86, 0.0, 0.0), "UpperArm.L": (-1.48, 0.0, -0.82), "LowerArm.L": (-0.68, 0.0, 0.12), "UpperArm.R": (-1.38, 0.0, 0.72), "LowerArm.R": (-0.64, 0.0, -0.12), "UpperLeg.L": (0.82, 0, 0), "UpperLeg.R": (0.78, 0, 0)}),
])

# New expressive action set for the 0.3.0 personality pass. These are short,
# readable one-shots; the Animator returns to Idle and AI selects locomotion.
create_action("Observe", [
    (1, {"Spine": (-0.05, 0.0, -0.05), "Chest": (0.03, 0.0, 0.04), "Neck": (0.0, 0.0, -0.08), "Head": (0.02, 0.10, -0.34), "UpperArm.L": (-0.24, 0.0, -0.20), "LowerArm.L": (-0.18, 0.0, 0.04)}),
    (12, {"Spine": (-0.12, 0.0, 0.10), "Chest": (0.06, 0.0, -0.06), "Neck": (0.0, 0.0, 0.10), "Head": (-0.12, -0.10, 0.38), "UpperArm.L": (-0.42, 0.0, -0.12), "LowerArm.L": (-0.34, 0.0, 0.08)}),
    (24, {"Spine": (-0.05, 0.0, -0.05), "Chest": (0.03, 0.0, 0.04), "Neck": (0.0, 0.0, -0.08), "Head": (0.02, 0.10, -0.34), "UpperArm.L": (-0.24, 0.0, -0.20), "LowerArm.L": (-0.18, 0.0, 0.04)}),
])
create_action("Summon", [
    (1, {"Spine": (0.22, 0.0, 0.0), "Hips": (0.18, 0.0, 0.0), "UpperLeg.L": (0.22, 0.0, 0.0), "UpperLeg.R": (0.22, 0.0, 0.0), "UpperArm.L": (-0.30, 0.0, -0.35), "UpperArm.R": (-0.30, 0.0, 0.35), "Head": (0.18, 0.0, 0.0)}),
    (12, {"Spine": (-0.30, 0.0, 0.0), "Chest": (-0.16, 0.0, 0.0), "Hips": (0.25, 0.0, 0.0), "UpperLeg.L": (0.35, 0.0, 0.0), "UpperLeg.R": (0.35, 0.0, 0.0), "UpperArm.L": (-1.45, 0.0, -0.85), "LowerArm.L": (-0.55, 0.0, 0.0), "UpperArm.R": (-1.45, 0.0, 0.85), "LowerArm.R": (-0.55, 0.0, 0.0), "Head": (-0.20, 0.0, 0.0)}),
    (24, {"Spine": (-0.42, 0.0, 0.0), "Chest": (-0.18, 0.0, 0.0), "Hips": (0.20, 0.0, 0.0), "UpperLeg.L": (0.28, 0.0, 0.0), "UpperLeg.R": (0.28, 0.0, 0.0), "UpperArm.L": (-1.10, 0.0, -0.60), "LowerArm.L": (-0.35, 0.0, 0.0), "UpperArm.R": (-1.10, 0.0, 0.60), "LowerArm.R": (-0.35, 0.0, 0.0), "Head": (0.10, 0.0, 0.0)}),
    (30, {"Spine": (-0.05, 0.0, 0.0), "Chest": (0.0, 0.0, 0.0), "Hips": (0.0, 0.0, 0.0), "UpperLeg.L": (0.0, 0.0, 0.0), "UpperLeg.R": (0.0, 0.0, 0.0), "UpperArm.L": (-0.2, 0.0, -0.1), "UpperArm.R": (-0.2, 0.0, 0.1), "Head": (0.0, 0.0, 0.0)}),
])
create_action("Talk", [
    (1, {"Head": (0.02, 0.0, -0.10), "Neck": (0.0, 0.0, -0.04), "Spine": (-0.05, 0.0, 0.0), "UpperArm.L": (-0.30, 0.0, -0.22), "LowerArm.L": (-0.15, 0.0, 0.0)}),
    (6, {"Head": (-0.12, 0.12, 0.18), "Neck": (0.05, 0.0, 0.06), "Spine": (0.04, 0.0, 0.0), "UpperArm.L": (-0.85, 0.0, -0.38), "LowerArm.L": (-0.45, 0.0, 0.12)}),
    (12, {"Head": (0.10, -0.12, -0.20), "Neck": (-0.04, 0.0, -0.06), "Spine": (-0.08, 0.0, 0.0), "UpperArm.L": (-0.18, 0.0, 0.05), "LowerArm.L": (-0.08, 0.0, 0.0)}),
    (24, {"Head": (0.02, 0.0, -0.10), "Neck": (0.0, 0.0, -0.04), "Spine": (-0.05, 0.0, 0.0), "UpperArm.L": (-0.30, 0.0, -0.22), "LowerArm.L": (-0.15, 0.0, 0.0)}),
])
create_action("Stun", [
    (1, {"Spine": (0.0, 0.0, 0.0), "Head": (0.0, 0.0, 0.0), "UpperArm.L": (-0.20, 0.0, -0.10), "UpperArm.R": (-0.20, 0.0, 0.10)}),
    (5, {"Spine": (0.38, 0.0, 0.0), "Chest": (0.15, 0.0, 0.0), "Head": (-0.36, 0.0, 0.22), "UpperArm.L": (-1.05, 0.0, -0.40), "UpperArm.R": (-1.05, 0.0, 0.40), "LowerArm.L": (-0.45, 0.0, 0.0), "LowerArm.R": (-0.45, 0.0, 0.0)}),
    (12, {"Spine": (0.18, 0.0, 0.0), "Chest": (0.05, 0.0, 0.0), "Head": (0.18, 0.0, -0.12), "UpperArm.L": (-0.42, 0.0, -0.18), "UpperArm.R": (-0.42, 0.0, 0.18)}),
    (18, {"Spine": (0.0, 0.0, 0.0), "Head": (0.0, 0.0, 0.0), "UpperArm.L": (-0.20, 0.0, -0.10), "UpperArm.R": (-0.20, 0.0, 0.10)}),
])

# Reset the armature after authoring clips. create_action() leaves the last
# keyed pose on the pose bones after clearing the active Action. Without this
# reset the saved scene and preview inherit the final Death pose.
def reset_rig_to_rest_pose():
    if rig.animation_data is not None:
        rig.animation_data.action = None
    for pose_bone in rig.pose.bones:
        pose_bone.rotation_mode = "XYZ"
        pose_bone.location = (0.0, 0.0, 0.0)
        pose_bone.rotation_euler = (0.0, 0.0, 0.0)
        pose_bone.scale = (1.0, 1.0, 1.0)
    scene.frame_set(1)
    bpy.context.view_layer.update()

reset_rig_to_rest_pose()

# Add simple presentation floor, camera and lights; none are selected for export.
floor_mat = mat("Preview floor", (0.035,0.04,0.055), 0.0, 0.95)
bpy.ops.mesh.primitive_plane_add(size=200, location=(0,0,-0.012))
floor = bpy.context.object
floor.name = "PREVIEW_ONLY_Floor"
floor.data.materials.append(floor_mat)

bpy.ops.object.camera_add(location=(3.2,-6.8,2.65))
cam = bpy.context.object
cam.name = "PREVIEW_ONLY_Camera"
target = Vector((0.0,0.0,1.12))
cam.rotation_euler = (target- cam.location).to_track_quat("-Z","Y").to_euler()
cam.data.lens = 58
bpy.context.scene.camera = cam

for name, loc, power, size in (
    ("PREVIEW_ONLY_Key", (3.6,-4.2,5.3), 750, 4.0),
    ("PREVIEW_ONLY_Fill", (-4.0,-2.0,2.7), 400, 3.5),
    ("PREVIEW_ONLY_Rim", (0.0,3.2,4.0), 900, 2.5),
):
    bpy.ops.object.light_add(type="AREA", location=loc)
    light = bpy.context.object
    light.name = name
    light.data.energy = power
    light.data.shape = "DISK"
    light.data.size = size
    light.rotation_euler = (Vector((0,0,1.15))-light.location).to_track_quat("-Z","Y").to_euler()

scene = bpy.context.scene

# Blender 5.0 renamed EEVEE's render-engine identifier back to
# BLENDER_EEVEE. Blender 4.x uses BLENDER_EEVEE_NEXT, while older
# releases use BLENDER_EEVEE. Detect the identifiers supported by the
# running Blender build instead of guessing from the version number.
def select_render_engine(target_scene):
    engine_property = target_scene.render.bl_rna.properties.get("engine")
    if engine_property is None:
        raise RuntimeError("Could not inspect Blender render-engine options.")

    available = {item.identifier for item in engine_property.enum_items}
    for candidate in (
        "BLENDER_EEVEE",       # Blender 5.x and legacy Blender releases
        "BLENDER_EEVEE_NEXT",  # Blender 4.x
        "CYCLES",
        "BLENDER_WORKBENCH",
    ):
        if candidate in available:
            target_scene.render.engine = candidate
            print(f"Using render engine: {candidate}")
            return candidate

    raise RuntimeError(
        "No supported render engine found. Available engines: "
        + ", ".join(sorted(available))
    )


select_render_engine(scene)
scene.render.resolution_x = 900
scene.render.resolution_y = 1200
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.filepath = str(OUT / "Ganvest_Cursed_Preview.png")
scene.world.color = (0.015,0.015,0.025)

# Export only the character mesh; Unity/Blender stage objects are excluded.
# Blender distributions may ship FBX I/O as an add-on/extension; enable it when available.
try:
    bpy.ops.preferences.addon_enable(module="io_scene_fbx")
except Exception:
    pass
bpy.ops.object.select_all(action="DESELECT")
model.select_set(True)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
fbx_path = OUT / "Ganvest_Cursed_Rigged.fbx"
bpy.ops.export_scene.fbx(
    filepath=str(fbx_path),
    use_selection=True,
    object_types={"MESH", "ARMATURE"},
    apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z",
    axis_up="Y",
    path_mode="AUTO",
    bake_space_transform=False,
    bake_anim=True,
    bake_anim_use_all_actions=True,
    bake_anim_force_startend_keying=True,
    bake_anim_step=1.0,
)

# FBX baking iterates through every Action. Render the custom Idle gesture so the
# preview shows the intended attitude, then save the editable BLEND in neutral rest pose.
reset_rig_to_rest_pose()
blend_path = OUT / "Ganvest_Cursed_Rigged.blend"
idle_action = bpy.data.actions.get("Idle")
if idle_action is not None:
    rig.animation_data_create()
    rig.animation_data.action = idle_action
    scene.frame_set(1)
    bpy.context.view_layer.update()
# Render as an optional visual check. In headless setups this may be skipped.
try:
    bpy.ops.render.render(write_still=True)
except Exception as exc:  # render support can vary by Blender build / GPU
    print(f"Preview render skipped: {exc}")
reset_rig_to_rest_pose()
bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

print(f"Created model: {blend_path}")
print(f"Created rigged FBX: {fbx_path}")
print("Created animation actions: Idle, Walk, Run, Dance, Attack, Death, Observe, Summon, Talk, Stun.")
print("Semantic skinning validated; mesh local Y follows each hand/finger bone and local Z follows +Y.")
print("Idle v12 uses wrist Y=-0.54; middle finger extended, index/ring/pinky flex toward +Y/-Z onto palm, thumb folds inward.")
print("Idle gesture is previewed, then the rig is reset for the saved rest pose.")
print("Outward thumb direction and hand/finger local frames generated for both sides.")
print("Next: inspect the new one-shot actions, import the FBX into Unity 2022.3.9f1, and run Ganvest Company > Update Animator for 0.3.0.")
