"""Diagnose Ganvest Idle v11 in Blender 5.3+.
Run:
  blender --background Ganvest_Cursed_Rigged.blend --python diagnose_ganvest_idle_pose_v2.py
Prints arm chain, corrected palm-facing direction, and evaluated torso/hand depth.
"""
import bpy
from mathutils import Vector

scene = bpy.context.scene
rig = bpy.data.objects.get("Ganvest_Cursed_Rig")
mesh = bpy.data.objects.get("Ganvest_Cursed_Blockout")
print("========== GANVEST IDLE POSE DIAGNOSTIC v2 ==========")
print("Blender:", bpy.app.version_string)
print("Blend:", bpy.data.filepath)
if rig is None or mesh is None:
    raise RuntimeError("Ganvest rig or mesh not found")
idle = bpy.data.actions.get("Idle")
if idle is None:
    raise RuntimeError("Idle action not found")
rig.animation_data_create()
rig.animation_data.action = idle
front = Vector((0.0, -1.0, 0.0))
back = Vector((0.0, 1.0, 0.0))
groups = {g.name: g.index for g in mesh.vertex_groups}

for frame in (1, 24, 48):
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    pb = rig.pose.bones
    shoulder = rig.matrix_world @ pb["UpperArm.R"].head
    elbow = rig.matrix_world @ pb["LowerArm.R"].head
    wrist = rig.matrix_world @ pb["Hand.R"].head
    tip = rig.matrix_world @ pb["Hand.R"].tail
    hand_back = (rig.matrix_world.to_3x3() @ pb["Hand.R"].matrix.to_3x3().col[2]).normalized()
    palm_normal = -hand_back
    chest_head = rig.matrix_world @ pb["Chest"].head
    print(f"\n--- FRAME {frame} ---")
    for label, point in (("shoulder", shoulder), ("elbow", elbow), ("wrist", wrist), ("palmTip", tip)):
        print(f"{label:9s}=({point.x:.3f},{point.y:.3f},{point.z:.3f})")
    print(f"arm lengths upper={ (elbow-shoulder).length:.4f} lower={ (wrist-elbow).length:.4f} hand={ (tip-wrist).length:.4f}")
    print(f"hand dorsal axis dot back(+Y)={hand_back.dot(back):.4f}")
    print(f"actual palm normal dot front(-Y)={palm_normal.dot(front):.4f}")
    print(f"wrist relative chest head dx={(wrist.x-chest_head.x):.3f} dy={(wrist.y-chest_head.y):.3f} dz={(wrist.z-chest_head.z):.3f}")

    deps = bpy.context.evaluated_depsgraph_get()
    eval_obj = mesh.evaluated_get(deps)
    eval_mesh = eval_obj.to_mesh()
    try:
        bounds = {}
        for group_name in ("Spine", "Chest", "Hand.R", "MiddleFinger.R", "IndexFinger.R", "RingFinger.R", "Pinky.R", "Thumb.R"):
            gi = groups.get(group_name)
            if gi is None:
                continue
            pts = []
            for v in mesh.data.vertices:
                if any(g.group == gi and g.weight >= 0.25 for g in v.groups):
                    pts.append(eval_obj.matrix_world @ eval_mesh.vertices[v.index].co)
            if pts:
                mn = min(p.y for p in pts)
                mx = max(p.y for p in pts)
                center = sum(pts, Vector()) / len(pts)
                bounds[group_name] = (mn, mx)
                print(f"MESH {group_name}: center=({center.x:.3f},{center.y:.3f},{center.z:.3f}) Y-range=({mn:.3f}..{mx:.3f})")
        torso_front = min(bounds[g][0] for g in ("Spine", "Chest") if g in bounds)
        hand_back_edge = bounds.get("Hand.R", (0.0, 0.0))[1]
        print(f"torso_front_minY={torso_front:.3f}; hand_back_edge_maxY={hand_back_edge:.3f}; depth_clearance={torso_front-hand_back_edge:.3f}")
    finally:
        eval_obj.to_mesh_clear()

rig.animation_data.action = None
scene.frame_set(1)
bpy.context.view_layer.update()
print("\n====================================================")
print("Expected: dorsal axis dot +Y near +1; actual palm normal dot -Y near +1.")
print("Positive depth_clearance means the whole hand group is in front of the torso groups along Y.")
