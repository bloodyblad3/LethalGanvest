"""Detailed Ganvest rig-axis diagnostic for Blender 5.3+.
Run:
blender --background Ganvest_Cursed_Rigged.blend --python diagnose_ganvest_rig_v2.py
Prints bone local axes and checks palm/finger geometry principal axes. Does not modify assets.
"""
import bpy
from mathutils import Vector
import numpy as np

print("\n========== GANVEST RIG DIAGNOSTIC v2 ==========")
print("Blender:", bpy.app.version_string)
print("Blend:", bpy.data.filepath)
arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE' and 'Ganvest' in o.name), None)
mesh = next((o for o in bpy.data.objects if o.type == 'MESH' and 'Ganvest_Cursed_Blockout' in o.name), None)
if arm is None or mesh is None:
    raise RuntimeError(f"Missing armature or mesh: arm={arm}, mesh={mesh}")

back = Vector((0.0, 1.0, 0.0))
for side in ("L", "R"):
    bone = arm.data.bones.get(f"Hand.{side}")
    if bone is None:
        print(f"ERROR missing Hand.{side}")
        continue
    y_expected = (bone.tail_local - bone.head_local).normalized()
    z_expected = back
    x_expected = y_expected.cross(z_expected).normalized()
    basis = bone.matrix_local.to_3x3()
    bx = (basis @ Vector((1, 0, 0))).normalized()
    by = (basis @ Vector((0, 1, 0))).normalized()
    bz = (basis @ Vector((0, 0, 1))).normalized()
    print(f"\nHAND BONE {side}")
    print(f"  local X={tuple(round(v,4) for v in bx)} dot_expected={bx.dot(x_expected):.4f}")
    print(f"  local Y={tuple(round(v,4) for v in by)} dot_forearm={by.dot(y_expected):.4f}")
    print(f"  local Z={tuple(round(v,4) for v in bz)} dot_back={bz.dot(z_expected):.4f}")

    group = mesh.vertex_groups.get(f"Hand.{side}")
    if group is None:
        print("  ERROR palm vertex group missing")
        continue
    group_idx = group.index
    pts = [mesh.matrix_world @ v.co for v in mesh.data.vertices
           if any(g.group == group_idx and g.weight > 0 for g in v.groups)]
    if len(pts) < 8:
        print(f"  ERROR insufficient palm vertices: {len(pts)}")
        continue
    arr = np.array([[p.x, p.y, p.z] for p in pts], dtype=float)
    centered = arr - arr.mean(axis=0)
    cov = centered.T @ centered / max(len(arr), 1)
    vals, vecs = np.linalg.eigh(cov)
    order = np.argsort(vals)[::-1]
    axes = [Vector(vecs[:, i].tolist()).normalized() for i in order]
    # In v9, palm major/middle/minor axes should follow bone Y/X/Z respectively.
    print(f"  palm PCA major-vs-boneY={abs(axes[0].dot(by)):.4f}; "
          f"middle-vs-boneX={abs(axes[1].dot(bx)):.4f}; "
          f"minor-vs-boneZ={abs(axes[2].dot(bz)):.4f}")

    for finger_name in (f"Pinky.{side}", f"RingFinger.{side}", f"MiddleFinger.{side}", f"IndexFinger.{side}", f"Thumb.{side}"):
        fb = arm.data.bones.get(finger_name)
        if fb is None:
            print(f"  ERROR missing bone {finger_name}")
            continue
        fby = (fb.matrix_local.to_3x3() @ Vector((0,1,0))).normalized()
        fdir = (fb.tail_local - fb.head_local).normalized()
        fbz = (fb.matrix_local.to_3x3() @ Vector((0,0,1))).normalized()
        print(f"  {finger_name}: localY-vs-bone={fby.dot(fdir):.4f}; localZ-vs-back={fbz.dot(back):.4f}")

print("\nActions:")
for action in bpy.data.actions:
    print(f"  {action.name}: frames={action.frame_range[0]:.1f}-{action.frame_range[1]:.1f}")
print("==============================================\n")
