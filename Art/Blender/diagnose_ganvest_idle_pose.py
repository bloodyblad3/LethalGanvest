"""Diagnose the evaluated Ganvest Idle pose in Blender 5.x.
Run:
  blender --background Ganvest_Cursed_Rigged.blend --python diagnose_ganvest_idle_pose.py
Prints evaluated bone positions/orientations and skinned mesh bounds for key groups.
"""
import bpy
import math
from mathutils import Vector

scene = bpy.context.scene
rig = bpy.data.objects.get("Ganvest_Cursed_Rig")
mesh = bpy.data.objects.get("Ganvest_Cursed_Blockout")

print("========== GANVEST IDLE POSE DIAGNOSTIC v1 ==========")
print("Blender:", bpy.app.version_string)
print("Blend:", bpy.data.filepath)
if rig is None or rig.type != 'ARMATURE':
    raise RuntimeError("Armature 'Ganvest_Cursed_Rig' not found")
if mesh is None or mesh.type != 'MESH':
    raise RuntimeError("Mesh 'Ganvest_Cursed_Blockout' not found")

idle = bpy.data.actions.get("Idle")
if idle is None:
    raise RuntimeError("Action 'Idle' not found in the .blend file")
rig.animation_data_create()
rig.animation_data.action = idle

# Blender 5.x layered actions may expose their frame range through action.frame_range.
try:
    start, end = int(idle.frame_range[0]), int(idle.frame_range[1])
except Exception:
    start, end = 1, 48
frames = sorted(set([start, (start + end) // 2, end]))

world3 = rig.matrix_world.to_3x3()
front_world = (world3 @ Vector((0.0, -1.0, 0.0))).normalized()
up_world = (world3 @ Vector((0.0, 0.0, 1.0))).normalized()

# Original group indices map to the evaluated mesh vertex indices (the armature
# modifier changes positions, not topology, in this generator).
groups = {g.name: g.index for g in mesh.vertex_groups}
check_groups = [
    "Spine", "Chest", "Head", "UpperArm.R", "LowerArm.R", "Hand.R",
    "MiddleFinger.R", "IndexFinger.R", "RingFinger.R", "Pinky.R", "Thumb.R",
    "UpperArm.L", "LowerArm.L", "Hand.L"
]

def world_point(local_point):
    return rig.matrix_world @ local_point

def bone_line(name):
    pb = rig.pose.bones.get(name)
    if pb is None:
        print(f"  BONE {name}: MISSING")
        return None, None
    head = world_point(pb.head)
    tail = world_point(pb.tail)
    direction = (tail - head).normalized() if (tail - head).length > 1e-8 else Vector((0,0,0))
    axes = [
        (world3 @ pb.matrix.to_3x3().col[i]).normalized()
        for i in range(3)
    ]
    print(
        f"  {name}: head=({head.x:.3f},{head.y:.3f},{head.z:.3f}) "
        f"tail=({tail.x:.3f},{tail.y:.3f},{tail.z:.3f}) "
        f"len={(tail-head).length:.3f}"
    )
    print(
        f"    localX=({axes[0].x:.3f},{axes[0].y:.3f},{axes[0].z:.3f}) "
        f"localY=({axes[1].x:.3f},{axes[1].y:.3f},{axes[1].z:.3f}) "
        f"localZ=({axes[2].x:.3f},{axes[2].y:.3f},{axes[2].z:.3f})"
    )
    return head, tail

for frame in frames:
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    print(f"\n--- IDLE FRAME {frame} ---")

    for name in ("Chest", "Head", "UpperArm.R", "LowerArm.R", "Hand.R",
                 "MiddleFinger.R", "IndexFinger.R", "RingFinger.R", "Pinky.R", "Thumb.R",
                 "UpperArm.L", "LowerArm.L", "Hand.L"):
        bone_line(name)

    upper = rig.pose.bones.get("UpperArm.R")
    lower = rig.pose.bones.get("LowerArm.R")
    hand = rig.pose.bones.get("Hand.R")
    if upper and lower and hand:
        shoulder = world_point(upper.head)
        elbow = world_point(lower.head)
        wrist = world_point(hand.head)
        palm_tip = world_point(hand.tail)
        palm_axis = (palm_tip - wrist).normalized()
        palm_normal = (world3 @ hand.matrix.to_3x3().col[2]).normalized()
        print("  RIGHT ARM CHAIN:")
        print(f"    shoulder=({shoulder.x:.3f},{shoulder.y:.3f},{shoulder.z:.3f})")
        print(f"    elbow   =({elbow.x:.3f},{elbow.y:.3f},{elbow.z:.3f})")
        print(f"    wrist   =({wrist.x:.3f},{wrist.y:.3f},{wrist.z:.3f})")
        print(f"    palmTip =({palm_tip.x:.3f},{palm_tip.y:.3f},{palm_tip.z:.3f})")
        print(f"    palmNormal dot front(-Y)={palm_normal.dot(front_world):.4f}; dot up(+Z)={palm_normal.dot(up_world):.4f}")
        print(f"    wrist relative torso center dx={(wrist.x - world_point(rig.pose.bones['Chest'].head).x):.3f}; dz={(wrist.z - world_point(rig.pose.bones['Chest'].head).z):.3f}")

    depsgraph = bpy.context.evaluated_depsgraph_get()
    depsgraph.update()
    eval_obj = mesh.evaluated_get(depsgraph)
    eval_mesh = eval_obj.to_mesh()
    try:
        if len(eval_mesh.vertices) != len(mesh.data.vertices):
            print(f"  WARNING evaluated topology changed: original={len(mesh.data.vertices)} evaluated={len(eval_mesh.vertices)}")
        for group_name in check_groups:
            group_index = groups.get(group_name)
            if group_index is None:
                continue
            points = []
            total_weight = 0.0
            for orig_v in mesh.data.vertices:
                if orig_v.index >= len(eval_mesh.vertices):
                    continue
                weight = 0.0
                for membership in orig_v.groups:
                    if membership.group == group_index:
                        weight = membership.weight
                        break
                if weight >= 0.25:
                    co = eval_obj.matrix_world @ eval_mesh.vertices[orig_v.index].co
                    points.append(co)
                    total_weight += weight
            if points:
                mins = [min(p[i] for p in points) for i in range(3)]
                maxs = [max(p[i] for p in points) for i in range(3)]
                center = sum(points, Vector((0,0,0))) / len(points)
                print(
                    f"  MESH {group_name}: n={len(points)} center=({center.x:.3f},{center.y:.3f},{center.z:.3f}) "
                    f"bounds=(({mins[0]:.3f},{mins[1]:.3f},{mins[2]:.3f})..({maxs[0]:.3f},{maxs[1]:.3f},{maxs[2]:.3f}))"
                )
    finally:
        eval_obj.to_mesh_clear()

# Restore the file's previous action and frame so this diagnostic does not dirty the project.
scene.frame_set(1)
rig.animation_data.action = None
bpy.context.view_layer.update()
print("\n===============================================")
print("If wrist/hand coordinates lie too close to the chest, the target pose intersects the torso.")
print("If palmNormal dot front(-Y) is near -1 or dot up(+Z) is near +1, the palm is facing the wrong way for the intended gesture.")
print("================================================")
