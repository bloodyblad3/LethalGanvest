"""Dependency-light generator for the initial Ganvest low-poly 3D blockout.

Requires Python 3 + trimesh + numpy:
    python -m pip install trimesh numpy
    python build_mesh_blockout.py

Creates a non-rigged GLB and OBJ/MTL that can be opened in Blender or imported
into Unity. For the editable Blender scene and FBX export, run
create_ganvest_cursed.py inside Blender as described in README.md.
"""
from pathlib import Path
import math
import numpy as np
import trimesh
from trimesh.visual.material import PBRMaterial, SimpleMaterial

OUT = Path(__file__).resolve().parent
scene = trimesh.Scene()

COLORS = {
    "skin": (158, 120, 108), "leather": (12, 10, 16), "leather_hi": (51, 44, 54),
    "shirt": (34, 25, 36), "pants": (14, 13, 18), "boot": (7, 8, 12),
    "hair": (18, 12, 40), "purple": (112, 16, 176), "cyan": (12, 154, 166),
    "tattoo": (10, 20, 42), "tattoo_red": (132, 16, 35), "white": (214, 205, 178),
    "black": (2, 1, 5), "gold": (184, 106, 17), "silver": (145, 165, 181),
    "red": (153, 7, 22),
}


def material(name):
    r, g, b = COLORS[name]
    return PBRMaterial(name=name, baseColorFactor=[r, g, b, 255],
                       metallicFactor=0.68 if name in ("gold", "silver") else 0.02,
                       roughnessFactor=0.35 if name in ("gold", "silver") else 0.82)


def add(name, mesh, mat):
    mesh.visual = trimesh.visual.TextureVisuals(material=material(mat))
    scene.add_geometry(mesh, geom_name=name, node_name=name)
    return mesh


def ellipsoid(name, pos, scale, mat, subdivisions=1):
    m = trimesh.creation.icosphere(subdivisions=subdivisions, radius=1.0)
    m.apply_scale(scale)
    m.apply_translation(pos)
    return add(name, m, mat)


def box(name, pos, scale, mat, rot_z=0.0):
    m = trimesh.creation.box(extents=scale)
    if rot_z:
        m.apply_transform(trimesh.transformations.rotation_matrix(rot_z, [0,0,1]))
    m.apply_translation(pos)
    return add(name, m, mat)


def cylinder_between(name, start, end, radius, mat, sections=8):
    a, b = np.asarray(start,dtype=float), np.asarray(end,dtype=float)
    direction = b-a
    length = np.linalg.norm(direction)
    if length < 1e-6:
        return None
    m = trimesh.creation.cylinder(radius=radius, height=length, sections=sections)
    rot = trimesh.geometry.align_vectors([0,0,1], direction)
    if rot is not None:
        m.apply_transform(rot)
    m.apply_translation((a+b)/2)
    return add(name, m, mat)


def cone_between(name, start, end, radius, mat, sections=7):
    a, b = np.asarray(start,dtype=float), np.asarray(end,dtype=float)
    direction = b-a
    length = np.linalg.norm(direction)
    m = trimesh.creation.cone(radius=radius, height=length, sections=sections)
    rot = trimesh.geometry.align_vectors([0,0,1], direction)
    if rot is not None:
        m.apply_transform(rot)
    m.apply_translation((a+b)/2)
    return add(name, m, mat)


def ring(name, center, major, minor, mat, plane="XZ"):
    # trimesh torus lies in XY; turn it upright so its normal points toward -Y.
    m = trimesh.creation.torus(major_radius=major, minor_radius=minor,
                               major_sections=16, minor_sections=6)
    if plane == "XZ":
        m.apply_transform(trimesh.transformations.rotation_matrix(math.pi/2, [1,0,0]))
    m.apply_translation(center)
    return add(name, m, mat)


def polyline(name, points, radius, mat):
    for i, (a,b) in enumerate(zip(points, points[1:])):
        cylinder_between(f"{name}_{i}", a, b, radius, mat, 6)

# Boots and limbs.
for side, x in (("L",-0.19),("R",0.19)):
    box(f"{side}_boot_sole", (x,-0.055,0.085), (0.26,0.43,0.12), "boot")
    ellipsoid(f"{side}_boot_upper", (x,-0.025,0.20), (0.125,0.22,0.16), "leather")
    box(f"{side}_shin", (x,0.0,0.48), (0.18,0.22,0.55), "pants")
    box(f"{side}_thigh", (x,0.015,0.79), (0.22,0.25,0.36), "pants")
    ellipsoid(f"{side}_knee_patch", (x,-0.132,0.56), (0.105,0.035,0.075), "leather_hi")
ellipsoid("pelvis", (0,0.015,0.91), (0.32,0.22,0.20), "pants")
ellipsoid("shirt_torso", (0,0.015,1.20), (0.36,0.235,0.40), "shirt")
ellipsoid("jacket_back", (0,0.085,1.22), (0.46,0.22,0.42), "leather")
box("jacket_front_L", (-0.205,-0.205,1.22), (0.19,0.105,0.52), "leather")
box("jacket_front_R", (0.205,-0.205,1.22), (0.19,0.105,0.52), "leather")
box("jacket_lapel_L", (-0.17,-0.275,1.43), (0.20,0.055,0.36), "leather_hi", -0.18)
box("jacket_lapel_R", (0.18,-0.278,1.40), (0.18,0.06,0.34), "leather_hi", 0.20)
polyline("jacket_piping_L", [(-.29,-.263,1.47),(-.25,-.273,1.31),(-.22,-.263,1.03)], .008, "silver")
polyline("jacket_piping_R", [(.28,-.263,1.45),(.25,-.273,1.25),(.22,-.263,1.02)], .008, "silver")
for i,(side,x,lean) in enumerate((("L",-.55,-.18),("R",.55,.18))):
    shoulder = np.array([x*0.62, 0.005, 1.43])
    elbow = np.array([x*1.08, -0.005, 1.20])
    wrist = np.array([x*1.48, -0.015, 0.98])
    ellipsoid(f"{side}_shoulder", shoulder, (.20,.20,.19), "leather")
    cylinder_between(f"{side}_upper_sleeve", shoulder, elbow, .135, "leather", 10)
    ellipsoid(f"{side}_elbow", elbow, (.14,.14,.14), "leather")
    cylinder_between(f"{side}_lower_sleeve", elbow, wrist, .112, "leather", 10)
    ring(f"{side}_cuff", wrist, .104, .016, "leather_hi")
    hand = wrist + np.array([x*0.12, -0.025, -0.075])
    ellipsoid(f"{side}_hand", hand, (.095,.07,.12), "skin")
    for f in range(4):
        dx=(f-1.5)*.041
        ellipsoid(f"{side}_finger_{f}", (hand[0]+dx,hand[1]-0.015,hand[2]-0.105), (.023,.026,.075), "skin")

# Neck and giant grotesque head.
cylinder_between("neck", (0,0,1.48), (0,0,1.75), .145, "skin", 10)
ellipsoid("head", (0,0,1.80), (.49,.38,.54), "skin", 2)
ellipsoid("jaw", (0,-.035,1.55), (.36,.33,.23), "skin")
ellipsoid("cheek_L", (-.31,-.235,1.64), (.19,.14,.15), "skin")
ellipsoid("cheek_R", (.31,-.235,1.64), (.19,.14,.15), "skin")
for side,x,z in (("L",-.205,1.88),("R",.205,1.91)):
    ellipsoid(f"{side}_eye_socket", (x,-.315,z), (.18,.105,.145), "tattoo")
    ellipsoid(f"{side}_eyeball", (x,-.389,z), (.135,.075,.105), "white", 2)
    ellipsoid(f"{side}_pupil", (x+.025,-.452,z-.01), (.050,.025,.068), "black")
    ellipsoid(f"{side}_glint", (x+.035,-.472,z+.025), (.015,.009,.018), "white")
polyline("eyebrow_L", [(-.36,-.414,2.035),(-.21,-.442,2.07),(-.07,-.405,2.02)], .035, "hair")
polyline("eyebrow_R", [(.07,-.41,2.04),(.22,-.44,2.075),(.37,-.40,2.01)], .035, "hair")
ellipsoid("nose_bridge", (0,-.365,1.73), (.085,.12,.17), "skin")
ellipsoid("nose_tip", (0,-.465,1.67), (.12,.105,.075), "skin")
ellipsoid("nightmare_grin", (0,-.438,1.505), (.285,.075,.095), "black")
for i,x in enumerate((-.19,-.12,-.04,.045,.13,.20)):
    h=.055 if i in (1,4) else .035
    box(f"crooked_tooth_{i}", (x,-.512,1.535), (.045,.025,h), "white")
cone_between("fang_L", (-.17,-.515,1.51), (-.17,-.515,1.43), .028, "white")
cone_between("fang_R", (.17,-.515,1.51), (.17,-.515,1.43), .028, "white")
for side,x in (("L",-.49),("R",.49)):
    ellipsoid(f"{side}_ear", (x,0,1.78), (.11,.12,.19), "skin")
    ring(f"{side}_ear_hoop", (x,-.085,1.68), .075, .018, "silver")
    ring(f"{side}_ear_upper_ring", (x*.98,-.025,1.88), .045, .012, "silver")
ring("septum_ring", (0,-.50,1.625), .052, .012, "silver")
ellipsoid("lip_stud", (.205,-.442,1.475), (.025,.018,.025), "silver")

# Hair cap + tall uneven spikes.
ellipsoid("hair_cap", (0,.005,2.19), (.47,.37,.19), "hair", 1)
spikes = [(-.40,.02,2.27,-.55,-.10,.34,"purple"),(-.29,.02,2.31,-.33,-.05,.46,"purple"),
          (-.15,.02,2.34,-.12,0,.48,"cyan"),(0,.02,2.35,.02,0,.55,"purple"),
          (.15,.02,2.33,.20,.02,.48,"cyan"),(.30,.02,2.29,.40,0,.42,"purple"),
          (.41,.02,2.23,.58,.05,.31,"cyan"),(-.30,.12,2.23,-.42,.30,.28,"cyan"),
          (.28,.12,2.23,.44,.35,.29,"purple")]
for i,(x,y,z,tx,ty,length,color) in enumerate(spikes):
    cone_between(f"punk_spike_{i}",(x,y,z),(x+tx*length,y+ty*length,z+length),.115 if i%2==0 else .09,color,7)

# Raised-ink tattoo motifs (will be replaced by proper UV texture decals later).
polyline("forehead_ink", [(-.31,-.365,2.08),(-.20,-.405,2.14),(-.06,-.405,2.10),(.07,-.405,2.15),(.25,-.37,2.08)], .012, "tattoo")
polyline("forehead_red_slash", [(-.31,-.382,1.99),(-.20,-.428,2.025),(-.10,-.426,1.98)], .015, "tattoo_red")
polyline("tear_L", [(-.31,-.392,1.79),(-.35,-.402,1.72),(-.33,-.393,1.67)], .012, "tattoo_red")
polyline("tear_R", [(.31,-.392,1.80),(.35,-.402,1.73),(.34,-.392,1.69)], .010, "tattoo")
polyline("neck_ink_L", [(-.09,-.145,1.62),(-.17,-.14,1.58),(-.08,-.15,1.54),(-.02,-.15,1.58)], .012, "tattoo")
polyline("neck_ink_R", [(.08,-.145,1.62),(.17,-.14,1.58),(.08,-.15,1.54),(.02,-.15,1.58)], .010, "tattoo_red")
polyline("chest_tattoo_A", [(-.12,-.315,1.35),(-.03,-.325,1.30),(.05,-.32,1.34),(.14,-.30,1.29)], .012, "tattoo")
polyline("chest_tattoo_B", [(-.14,-.31,1.20),(-.07,-.325,1.15),(0,-.33,1.20),(.08,-.318,1.13),(.15,-.30,1.19)], .010, "tattoo_red")

# Tarnished gold necklace and oversized medallion.
polyline("gold_chain", [(-.23,-.255,1.49),(-.19,-.31,1.38),(-.12,-.33,1.31),(0,-.345,1.28),(.12,-.33,1.31),(.19,-.31,1.38),(.23,-.255,1.49)], .018, "gold")
ring("medallion_bail", (0,-.354,1.25), .045, .012, "gold")
cylinder_between("medallion_coin", (0,-.40,1.16), (0,-.36,1.16), .105, "gold", 12)
ellipsoid("medallion_red_center", (0,-.407,1.16), (.055,.014,.055), "red")
for i in range(7):
    z=1.03+i*.055
    box(f"zipper_tooth_{i}", (.245,-.276,z), (.035,.012,.014), "silver")

# Set a stable ground origin and export model only.
# Join all meshes in a temporary scene for one easy-to-import OBJ/GLB mesh.
meshes = list(scene.geometry.values())
combined = trimesh.util.concatenate(meshes)
combined.metadata["name"] = "Ganvest_Cursed_Blockout"
combined.visual = trimesh.visual.ColorVisuals(mesh=combined)
# Use face colors for a safe fallback preview; GLB export above retains PBR materials
# from the separate meshes, so export scene.glb first.
glb_path = OUT / "Ganvest_Cursed_Blockout.glb"
scene.export(str(glb_path), file_type="glb")
obj_path = OUT / "Ganvest_Cursed_Blockout.obj"
obj_data = scene.export(file_type="obj")
if isinstance(obj_data, dict):
    for filename, data in obj_data.items():
        target = OUT / filename
        target.write_bytes(data if isinstance(data, bytes) else data.encode("utf-8"))
else:
    obj_path.write_text(obj_data, encoding="utf-8")

# Basic geometry checks.
loaded = trimesh.load(glb_path, force="scene")
bounds = loaded.bounds
size = bounds[1] - bounds[0]
assert np.all(np.isfinite(size)) and size[2] > 1.8, f"Unexpected model dimensions: {size}"
assert len(scene.geometry) >= 50, f"Unexpectedly low part count: {len(scene.geometry)}"
print(f"Created {glb_path.name} ({glb_path.stat().st_size:,} bytes)")
print(f"Created OBJ/MTL: {obj_path.name}")
print(f"Parts: {len(scene.geometry)}; bounds (m): {size.round(3).tolist()}")
print("Status: static non-rigged blockout. Next: inspect, UV texture, rig, animate, then import in Unity 2022.3.9f1.")
