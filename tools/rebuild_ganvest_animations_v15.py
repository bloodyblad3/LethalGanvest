"""Ganvest Company — animation rework v15.

Animation-only rebuild for an existing Ganvest_Cursed_Rigged.blend.
The mesh, armature, weights and materials are preserved. Only the Ganvest
animation Actions are replaced. New Actions keep the names expected by Unity:
Idle, Walk, Run, Dance, Death, Observe, Summon, Talk, Stun.

Run with Blender 5.3.1 (or compatible Blender 4.5+):
  blender --background Ganvest_Cursed_Rigged.blend --python rebuild_ganvest_animations_v14.py

Outputs next to the source .blend:
  Ganvest_Cursed_Rigged_v15.blend
  Ganvest_Cursed_Rigged_v15.fbx
  Ganvest_Animation_Rework_v15_AUDIT.txt

This script deliberately does NOT overwrite the source .blend or the Unity FBX.
"""
from __future__ import annotations

import math
import shutil
from datetime import datetime
from pathlib import Path

import bpy
from mathutils import Euler, Matrix, Vector

VERSION = "14.2"
EXPECTED_ACTIONS = (
    "Idle", "Walk", "Run", "Dance",
    "Death", "Observe", "Summon", "Talk", "Stun",
)
BODY_BONES = ("Root", "Hips", "Spine", "Chest", "Neck", "Head")
SIDES = (("L", -1.0), ("R", 1.0))
FRONT = Vector((0.0, -1.0, 0.0))
BACK = Vector((0.0, 1.0, 0.0))
UP = Vector((0.0, 0.0, 1.0))


def log(message: str) -> None:
    print(f"[Ganvest Animation v{VERSION}] {message}")


def normalized(vector: Vector, fallback: Vector | None = None) -> Vector:
    result = Vector(vector)
    if result.length < 1.0e-8:
        if fallback is None:
            raise ValueError("Cannot normalize a zero-length vector")
        result = Vector(fallback)
    return result.normalized()


def mix_vector(a: Vector, b: Vector, amount: float) -> Vector:
    t = max(0.0, min(1.0, float(amount)))
    return Vector(a) * (1.0 - t) + Vector(b) * t


def clamp01(value: float) -> float:
    return max(0.0, min(1.0, float(value)))


def smoothstep(value: float) -> float:
    t = clamp01(value)
    return t * t * (3.0 - 2.0 * t)


def radians(degrees: float) -> float:
    return math.radians(degrees)


def angle_degrees(a: Vector, b: Vector) -> float:
    aa = normalized(a)
    bb = normalized(b)
    dot = max(-1.0, min(1.0, aa.dot(bb)))
    return math.degrees(math.acos(dot))


def make_bent_forearm(upper_direction: Vector, bend_toward: Vector,
                      bend_degrees: float) -> Vector:
    """Create a forearm direction at a controlled angle from the upper arm.

    This is the key anti-stiffness rule: the elbow is never authored as one
    straight shoulder-to-wrist segment. The forearm is rotated toward a chosen
    gesture direction by roughly 38–68 degrees, producing a visibly articulated elbow.
    """
    upper = normalized(upper_direction)
    toward = normalized(bend_toward, FRONT)
    bend_plane = toward - upper * toward.dot(upper)
    if bend_plane.length < 1.0e-5:
        fallback = Vector((1.0, 0.0, 0.0))
        bend_plane = fallback - upper * fallback.dot(upper)
    bend_plane = normalized(bend_plane, Vector((0.0, 0.0, 1.0)))
    theta = radians(max(5.0, min(85.0, bend_degrees)))
    return normalized(upper * math.cos(theta) + bend_plane * math.sin(theta))


def set_segment_pose(rig, bone_name: str, start: Vector, end: Vector) -> None:
    """Pose a bone between armature-space points while preserving its rest roll."""
    pose_bone = rig.pose.bones.get(bone_name)
    if pose_bone is None:
        raise RuntimeError(f"Required bone is missing: {bone_name}")

    start = Vector(start)
    end = Vector(end)
    direction = end - start
    if direction.length < 1.0e-6:
        raise RuntimeError(f"Zero-length target segment for {bone_name}")
    direction.normalize()

    # Keep the bone's original local X axis as the roll reference. The previous
    # implementation treated a global X vector as local Z for Foot bones, which
    # introduced an approximately 90-degree axial twist in the foot mesh.
    rest_axes = rig.data.bones[bone_name].matrix_local.to_3x3()
    x_axis = rest_axes.col[0].copy()
    x_axis -= direction * x_axis.dot(direction)

    if x_axis.length < 1.0e-5:
        # If rest X is parallel to the requested bone direction, derive X from
        # the rest Z axis instead of choosing an arbitrary global roll direction.
        z_hint = rest_axes.col[2].copy()
        z_hint -= direction * z_hint.dot(direction)
        if z_hint.length < 1.0e-5:
            candidates = (
                Vector((1.0, 0.0, 0.0)),
                Vector((0.0, 1.0, 0.0)),
                Vector((0.0, 0.0, 1.0)),
            )
            fallback = max(
                candidates,
                key=lambda axis: (axis - direction * axis.dot(direction)).length,
            )
            x_axis = fallback - direction * fallback.dot(direction)
        else:
            z_hint.normalize()
            x_axis = direction.cross(z_hint)
    x_axis.normalize()

    z_axis = x_axis.cross(direction).normalized()
    x_axis = direction.cross(z_axis).normalized()

    basis = Matrix((x_axis, direction, z_axis)).transposed().to_4x4()
    basis.translation = start
    pose_bone.matrix = basis

def solve_two_bone_joint(start: Vector, end: Vector, length_a: float,
                         length_b: float, pole: Vector = FRONT) -> Vector:
    """Stable two-bone IK point with tolerance for tiny reach errors."""
    delta = Vector(end) - Vector(start)
    actual_distance = delta.length

    min_reach = abs(length_a - length_b) + 1.0e-4
    max_reach = length_a + length_b - 1.0e-4

    if actual_distance < 1.0e-6:
        raise RuntimeError(
            "Leg IK received coincident hip and ankle targets"
        )

    # Allow tiny numerical/animation errors, but reject real rig problems.
    reach_tolerance = max(
        2.0e-4,
        (length_a + length_b) * 1.0e-3
    )

    if actual_distance > max_reach + reach_tolerance:
        raise RuntimeError(
            f"Leg IK target is unreachable: distance={actual_distance:.4f}, "
            f"maximum={max_reach:.4f}, "
            f"tolerance={reach_tolerance:.4f}"
        )

    if actual_distance < min_reach - reach_tolerance:
        raise RuntimeError(
            f"Leg IK target is inside minimum reach: "
            f"distance={actual_distance:.4f}, "
            f"minimum={min_reach:.4f}, "
            f"tolerance={reach_tolerance:.4f}"
        )

    # Clamp insignificant deviations to the mathematically valid range.
    distance = min(max(actual_distance, min_reach), max_reach)

    axis = delta / actual_distance

    along = (
        length_a * length_a
        - length_b * length_b
        + distance * distance
    ) / (2.0 * distance)

    height_sq = max(
        0.0,
        length_a * length_a - along * along
    )
    height = math.sqrt(height_sq)

    pole_vector = Vector(pole)
    perpendicular = pole_vector - axis * pole_vector.dot(axis)

    if perpendicular.length < 1.0e-5:
        alternate = Vector((1.0, 0.0, 0.0))
        perpendicular = alternate - axis * alternate.dot(axis)

    perpendicular.normalize()

    return Vector(start) + axis * along + perpendicular * height


def set_rest_pose(rig, clear_action: bool = True) -> None:
    # Keep the active Action while sampling poses; otherwise keyframe_insert()
    # would lose its destination on the first sample. Clear it only between clips.
    if clear_action and rig.animation_data is not None:
        rig.animation_data.action = None
    for pose_bone in rig.pose.bones:
        pose_bone.rotation_mode = "XYZ"
        pose_bone.location = (0.0, 0.0, 0.0)
        pose_bone.rotation_euler = (0.0, 0.0, 0.0)
        pose_bone.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()


def apply_body(rig, body: dict, root_up_local: Vector) -> None:
    root = rig.pose.bones["Root"]
    root.location = root_up_local * float(body.get("bob", 0.0))
    for bone_name in BODY_BONES:
        if bone_name == "Root":
            continue
        values = body.get(bone_name, (0.0, 0.0, 0.0))
        rig.pose.bones[bone_name].rotation_euler = Euler(values, "XYZ")
    bpy.context.view_layer.update()


def idle_upper(side_sign: float, phase: float) -> Vector:
    # Natural low shoulder line; arms angle down and slightly inward instead
    # of pointing sideways like rigid coat-hangers.
    sway = math.sin(phase + (0.35 if side_sign > 0 else -0.35))
    return normalized(Vector((side_sign * (0.30 + 0.035 * sway),
                             -0.07 - 0.035 * sway,
                             -0.95 + 0.025 * math.cos(phase))))


def arm_parameters(style: str, side: str, phase: float, u: float,
                   amount: float = 0.0):
    """Return upper-arm direction, bend target, bend angle and wrist bias."""
    sign = -1.0 if side == "L" else 1.0
    phase_side = phase + (0.0 if side == "L" else math.pi)
    gait = math.sin(phase_side)
    idle = idle_upper(sign, phase)

    if style == "idle":
        upper = idle
        target = Vector((0.0, -1.0, 0.22))
        bend = 44.0 + 3.0 * math.sin(phase)
        wrist = 0.0

    elif style == "walk":
        upper = normalized(Vector((sign * (0.29 + 0.045 * gait),
                                  -0.075 - 0.11 * gait,
                                  -0.95)))
        target = Vector((0.0, -1.0, 0.15))
        bend = 43.0 + 5.0 * abs(gait)
        wrist = 0.03 * gait

    elif style == "run":
        upper = normalized(Vector((sign * (0.20 + 0.055 * gait),
                                  -0.13 - 0.15 * gait,
                                  -0.97)))
        target = Vector((0.0, -1.0, 0.08))
        bend = 55.0 + 4.0 * math.sin(phase_side + 0.4)
        wrist = 0.06 * gait

    elif style == "dance":
        # Alternating 6/7 hand-pump pose: elbows stay bent and hands travel
        # above shoulder height without flinging the upper arms out sideways.
        raise_amount = 0.5 + 0.5 * math.sin(phase + (0.0 if side == "L" else math.pi))
        raised = normalized(Vector((sign * 0.18, -0.12, 0.97)))
        lowered = normalized(Vector((sign * 0.20, -0.10, -0.82)))
        target = Vector((0.0, -1.0, 0.42 + 0.22 * raise_amount))
        upper = normalized(mix_vector(lowered, raised, raise_amount))
        bend = 58.0 + 7.0 * raise_amount
        wrist = 0.09 * math.sin(phase_side + 0.4)

    elif style == "attack":
        t = clamp01(amount)
        if side == "R":
            striking = normalized(Vector((0.18, -0.76, 0.63)))
            upper = normalized(mix_vector(idle, striking, t))
            target = Vector((0.08, -1.0, 0.24))
            bend = 40.0 + 8.0 * t
        else:
            bracing = normalized(Vector((-0.35, -0.20, -0.91)))
            upper = normalized(mix_vector(idle, bracing, t))
            target = Vector((0.0, -1.0, 0.35))
            bend = 49.0
        wrist = -0.04 * t

    elif style == "observe":
        t = clamp01(amount)
        if side == "R":
            hand_to_face = normalized(Vector((0.46, -0.12, 0.88)))
            upper = normalized(mix_vector(idle, hand_to_face, t))
            target = Vector((-0.12, -1.0, 0.72))
            bend = 65.0
        else:
            upper = normalized(mix_vector(idle, Vector((-0.30, -0.14, -0.94)), 0.20 * t))
            target = Vector((0.0, -1.0, 0.25))
            bend = 46.0
        wrist = 0.08 * t

    elif style == "summon":
        t = clamp01(amount)
        spread = normalized(Vector((sign * 0.68, -0.28, 0.68)))
        upper = normalized(mix_vector(idle, spread, t))
        target = Vector((0.0, -1.0, -0.30))
        bend = 58.0
        wrist = 0.10 * t

    elif style == "talk":
        gesture = 0.5 + 0.5 * math.sin(phase + (0.0 if side == "L" else math.pi))
        if side == "L":
            gesturing = normalized(Vector((-0.42, -0.22, -0.30)))
            upper = normalized(mix_vector(idle, gesturing, 0.40 + 0.32 * gesture))
            target = Vector((0.0, -1.0, 0.82))
            bend = 57.0
            wrist = 0.07 * gesture
        else:
            upper = normalized(mix_vector(idle, Vector((0.35, -0.12, -0.90)), 0.12 * gesture))
            target = Vector((0.0, -1.0, 0.20))
            bend = 44.0
            wrist = 0.02 * gesture

    elif style == "stun":
        t = clamp01(amount)
        recoil = normalized(Vector((sign * 0.25, -0.08, 0.94)))
        upper = normalized(mix_vector(idle, recoil, t))
        target = Vector((0.0, -1.0, -0.24))
        bend = 62.0
        wrist = -0.08 * t

    elif style == "death":
        t = clamp01(amount)
        slump = normalized(Vector((sign * 0.34, 0.06, -0.94)))
        upper = normalized(mix_vector(idle, slump, t))
        target = Vector((0.0, -1.0, -0.30))
        bend = 44.0 - 3.0 * t
        wrist = -0.12 * t

    else:
        raise ValueError(f"Unknown arm style: {style}")

    return upper, target, bend, wrist


def apply_arms(rig, style: str, phase: float, u: float, amount: float = 0.0) -> None:
    bpy.context.view_layer.update()
    for side, _sign in SIDES:
        upper_name = f"UpperArm.{side}"
        lower_name = f"LowerArm.{side}"
        hand_name = f"Hand.{side}"

        upper_dir, bend_target, bend_degrees, wrist_bias = arm_parameters(
            style, side, phase, u, amount
        )
        forearm_dir = make_bent_forearm(upper_dir, bend_target, bend_degrees)
        hand_dir = normalized(forearm_dir * 0.92 + Vector((0.0, -0.12, -0.12 + wrist_bias)))

        shoulder = rig.pose.bones[upper_name].head.copy()
        upper_length = rig.data.bones[upper_name].length
        lower_length = rig.data.bones[lower_name].length
        hand_length = rig.data.bones[hand_name].length

        elbow = shoulder + upper_dir * upper_length
        wrist = elbow + forearm_dir * lower_length
        fingertips = wrist + hand_dir * hand_length

        set_segment_pose(rig, upper_name, shoulder, elbow)
        bpy.context.view_layer.update()
        set_segment_pose(rig, lower_name, elbow, wrist)
        bpy.context.view_layer.update()
        set_segment_pose(rig, hand_name, wrist, fingertips)
        bpy.context.view_layer.update()


def apply_legs(rig, phase: float, stride: float, lift: float,
               ankle_height: float, side_shift: float = 0.0,
               foot_pitch: float = -0.16) -> None:
    bpy.context.view_layer.update()
    for side, sign in SIDES:
        phase_side = phase + (0.0 if side == "L" else math.pi)
        upper_name = f"UpperLeg.{side}"
        lower_name = f"LowerLeg.{side}"
        foot_name = f"Foot.{side}"
        hip = rig.pose.bones[upper_name].head.copy()

        stride_phase = math.sin(phase_side)
        lift_phase = max(0.0, math.cos(phase_side))
        ankle = Vector((
            hip.x + sign * side_shift * stride_phase,
            hip.y - stride * stride_phase,
            ankle_height + lift * lift_phase,
        ))

        upper_length = rig.data.bones[upper_name].length
        lower_length = rig.data.bones[lower_name].length
        knee = solve_two_bone_joint(hip, ankle, upper_length, lower_length, FRONT)

        set_segment_pose(rig, upper_name, hip, knee)
        bpy.context.view_layer.update()
        set_segment_pose(rig, lower_name, knee, ankle)
        bpy.context.view_layer.update()

        foot_length = rig.data.bones[foot_name].length
        local_pitch = foot_pitch + 0.16 * lift_phase
        foot_dir = normalized(Vector((0.0, -math.cos(local_pitch), math.sin(local_pitch))))
        toe = ankle + foot_dir * foot_length
        set_segment_pose(rig, foot_name, ankle, toe)
        bpy.context.view_layer.update()


def apply_finger_curl(rig, curl: float, phase: float = 0.0, gesture: float = 0.0) -> None:
    """Animate each available finger bone; never leave the palms frozen open."""
    amount = max(0.02, min(0.92, float(curl)))
    for side, sign in SIDES:
        side_phase = phase + (0.0 if side == "L" else math.pi * 0.72)
        # Small staggered flexion makes fingers move independently rather than as a mitten.
        fingers = {
            f"IndexFinger.{side}": amount * (0.66 + 0.10 * math.sin(side_phase + 0.2)),
            f"MiddleFinger.{side}": amount * (0.78 + 0.08 * math.sin(side_phase + 0.8)),
            f"RingFinger.{side}": amount * (0.88 + 0.07 * math.sin(side_phase + 1.3)),
            f"Pinky.{side}": amount * (0.98 + 0.06 * math.sin(side_phase + 1.8)),
            f"Thumb.{side}": -amount * (0.34 + 0.08 * math.sin(side_phase + 0.5)),
        }
        for bone_name, flex in fingers.items():
            pose_bone = rig.pose.bones.get(bone_name)
            if pose_bone is None:
                continue
            pose_bone.rotation_euler = Euler((flex, 0.0, sign * (0.025 + 0.018 * math.sin(side_phase))), "XYZ")
    bpy.context.view_layer.update()


def pose_for_action(name: str, u: float) -> dict:
    """Deterministic whole-body pose specification for a normalized time u."""
    phase = 2.0 * math.pi * u
    oscillation = math.sin(phase)

    if name == "Idle":
        return {
            "phase": phase,
            "arm_style": "idle",
            "amount": 0.0,
            "finger_curl": 0.23,
            "body": {
                "bob": 0.006 + 0.004 * math.sin(phase),
                "Hips": (0.015 * oscillation, 0.018 * math.sin(phase + 0.7), 0.022 * math.sin(phase)),
                "Spine": (-0.075 + 0.012 * math.sin(phase), 0.0, -0.018 * oscillation),
                "Chest": (0.035 + 0.012 * math.cos(phase), 0.0, 0.012 * oscillation),
                "Neck": (0.0, 0.015 * oscillation, 0.0),
                "Head": (0.012 * math.cos(phase), 0.035 * oscillation, 0.045 * math.sin(phase + 0.5)),
            },
            "legs": {"phase": 0.35, "stride": 0.025, "lift": 0.0, "ankle_height": 0.27},
        }

    if name == "Walk":
        return {
            "phase": phase,
            "arm_style": "walk",
            "amount": 0.0,
            "finger_curl": 0.20,
            "body": {
                "bob": 0.010 + 0.012 * (0.5 + 0.5 * math.cos(2.0 * phase)),
                "Hips": (0.015, 0.035 * math.sin(phase), 0.055 * math.sin(phase)),
                "Spine": (-0.115, 0.0, -0.035 * math.sin(phase)),
                "Chest": (0.045, 0.0, 0.025 * math.sin(phase + math.pi)),
                "Neck": (0.0, 0.012 * math.sin(phase), 0.0),
                "Head": (0.015, 0.025 * math.sin(phase + math.pi), 0.025 * math.sin(phase + math.pi)),
            },
            "legs": {"phase": phase, "stride": 0.135, "lift": 0.050, "ankle_height": 0.27, "foot_pitch": -0.12},
        }

    if name == "Run":
        return {
            "phase": phase,
            "arm_style": "run",
            "amount": 0.0,
            "finger_curl": 0.25,
            "body": {
                "bob": 0.018 + 0.024 * (0.5 + 0.5 * math.cos(2.0 * phase)),
                "Hips": (0.035, 0.050 * math.sin(phase), 0.085 * math.sin(phase)),
                "Spine": (-0.255, 0.0, -0.035 * math.sin(phase)),
                "Chest": (0.105, 0.0, 0.035 * math.sin(phase + math.pi)),
                "Neck": (0.035, 0.0, 0.0),
                "Head": (-0.095, 0.018 * math.sin(phase), 0.022 * math.sin(phase + math.pi)),
            },
            "legs": {"phase": phase, "stride": 0.185, "lift": 0.125, "ankle_height": 0.29, "foot_pitch": 0.02},
        }

    if name == "Dance":
        # Six-Seven meme-inspired dance: alternating high/low hand pumps,
        # compact side-to-side weight shifts, bouncy knees and alternating toe taps.
        beat = 4.0 * math.pi * u
        sway = math.sin(beat)
        return {
            "phase": beat,
            "arm_style": "dance",
            "amount": 0.0,
            "finger_curl": 0.30 + 0.12 * (0.5 + 0.5 * math.sin(beat + 0.7)),
            "body": {
                "bob": 0.018 + 0.026 * (0.5 + 0.5 * math.cos(2.0 * beat)),
                "Hips": (0.018 * math.sin(beat), 0.105 * sway, 0.075 * sway),
                "Spine": (-0.035 + 0.025 * math.sin(beat + 0.4), 0.0, 0.035 * sway),
                "Chest": (0.025 + 0.018 * math.cos(beat), 0.0, -0.025 * sway),
                "Neck": (0.018 * sway, 0.0, 0.0),
                "Head": (0.025 * math.sin(beat), 0.045 * math.sin(beat + 0.5), 0.09 * sway),
            },
            "legs": {"phase": beat, "stride": 0.070, "lift": 0.035, "ankle_height": 0.275, "side_shift": 0.035 * sway, "foot_pitch": -0.035},
        }

    if name == "Death":
        collapse = smoothstep((u - 0.05) / 0.88)
        return {
            "phase": math.pi * 0.5 + 0.18 * collapse,
            "arm_style": "death",
            "amount": collapse,
            "finger_curl": 0.10 + 0.25 * collapse,
            "body": {
                "bob": -0.018 * collapse,
                "Hips": (0.08 + 0.20 * collapse, 0.025 * collapse, 0.10 * collapse),
                "Spine": (0.08 + 0.78 * collapse, 0.0, 0.055 * collapse),
                "Chest": (0.035 + 0.24 * collapse, 0.0, -0.04 * collapse),
                "Neck": (0.10 * collapse, 0.0, 0.04 * collapse),
                "Head": (0.18 + 0.48 * collapse, 0.06 * collapse, -0.18 * collapse),
            },
            "legs": {"phase": math.pi * 0.5 + 0.18 * collapse, "stride": 0.075, "lift": 0.0, "ankle_height": 0.265, "foot_pitch": -0.22},
        }

    if name == "Observe":
        look = math.sin(math.pi * u)
        return {
            "phase": 0.0,
            "arm_style": "observe",
            "amount": look,
            "finger_curl": 0.20,
            "body": {
                "bob": 0.004 * look,
                "Hips": (0.0, 0.015 * look, 0.025 * look),
                "Spine": (-0.045 - 0.065 * look, 0.0, -0.015 * look),
                "Chest": (0.03 + 0.025 * look, 0.0, 0.0),
                "Neck": (0.035 * look, 0.0, 0.02 * look),
                "Head": (0.02 * look, 0.10 * look, -0.30 * look),
            },
            "legs": {"phase": 0.25, "stride": 0.025, "lift": 0.0, "ankle_height": 0.27},
        }

    if name == "Summon":
        open_amount = math.sin(math.pi * u)
        return {
            "phase": 0.0,
            "arm_style": "summon",
            "amount": open_amount,
            "finger_curl": 0.18 - 0.12 * open_amount,
            "body": {
                "bob": 0.006 + 0.012 * open_amount,
                "Hips": (0.06 * open_amount, 0.015, 0.0),
                "Spine": (-0.04 - 0.16 * open_amount, 0.0, 0.0),
                "Chest": (0.04 + 0.12 * open_amount, 0.0, 0.0),
                "Neck": (-0.025 * open_amount, 0.0, 0.0),
                "Head": (0.04 * open_amount, 0.0, 0.06 * open_amount),
            },
            "legs": {"phase": 0.65, "stride": 0.075 * open_amount, "lift": 0.012, "ankle_height": 0.27},
        }

    if name == "Talk":
        return {
            "phase": phase,
            "arm_style": "talk",
            "amount": 0.0,
            "finger_curl": 0.16,
            "body": {
                "bob": 0.005 + 0.003 * math.sin(phase),
                "Hips": (0.012 * oscillation, 0.012 * math.sin(phase), 0.025 * math.sin(phase)),
                "Spine": (-0.06 + 0.02 * oscillation, 0.0, 0.02 * oscillation),
                "Chest": (0.035, 0.0, 0.015 * oscillation),
                "Neck": (0.015 * oscillation, 0.02 * oscillation, 0.0),
                "Head": (0.025 * math.sin(2.0 * phase), 0.05 * oscillation, 0.10 * math.sin(phase)),
            },
            "legs": {"phase": 0.25, "stride": 0.022, "lift": 0.0, "ankle_height": 0.27},
        }

    if name == "Stun":
        recoil = math.sin(math.pi * clamp01(u / 0.82))
        return {
            "phase": 0.0,
            "arm_style": "stun",
            "amount": recoil,
            "finger_curl": 0.08 + 0.16 * recoil,
            "body": {
                "bob": 0.012 * recoil,
                "Hips": (0.07 * recoil, 0.02, 0.035 * recoil),
                "Spine": (0.36 * recoil, 0.0, 0.045 * recoil),
                "Chest": (0.14 * recoil, 0.0, 0.0),
                "Neck": (-0.12 * recoil, 0.0, 0.025 * recoil),
                "Head": (-0.30 * recoil, 0.04 * recoil, 0.14 * recoil),
            },
            "legs": {"phase": 0.55, "stride": 0.085 * recoil, "lift": 0.012 * recoil, "ankle_height": 0.27},
        }

    raise ValueError(f"No pose function for action {name}")


def apply_pose(rig, spec: dict, root_up_local: Vector) -> None:
    set_rest_pose(rig, clear_action=False)
    apply_body(rig, spec["body"], root_up_local)
    legs = dict(spec["legs"])
    apply_legs(
        rig,
        phase=float(legs.get("phase", 0.0)),
        stride=float(legs.get("stride", 0.0)),
        lift=float(legs.get("lift", 0.0)),
        ankle_height=float(legs.get("ankle_height", 0.27)),
        side_shift=float(legs.get("side_shift", 0.0)),
        foot_pitch=float(legs.get("foot_pitch", -0.16)),
    )
    apply_arms(
        rig,
        style=spec["arm_style"],
        phase=float(spec.get("phase", 0.0)),
        u=float(spec.get("u", 0.0)),
        amount=float(spec.get("amount", 0.0)),
    )
    apply_finger_curl(rig, float(spec.get("finger_curl", 0.20)) + 0.045 * math.sin(2.0 * math.pi * float(spec.get("u", 0.0)) + float(spec.get("phase", 0.0))), float(spec.get("phase", 0.0)), float(spec.get("amount", 0.0)))
    bpy.context.view_layer.update()


def iter_action_fcurves(action):
    # Blender 5.x layered Actions store F-curves in strip channelbags.
    try:
        for layer in action.layers:
            for strip in layer.strips:
                for channelbag in strip.channelbags:
                    for fcurve in channelbag.fcurves:
                        yield fcurve
        return
    except Exception:
        pass
    # Compatibility fallback for legacy Actions.
    try:
        for fcurve in action.fcurves:
            yield fcurve
    except Exception:
        return


def smooth_action_curves(action) -> None:
    for fcurve in iter_action_fcurves(action):
        for point in fcurve.keyframe_points:
            point.interpolation = "BEZIER"
            point.handle_left_type = "AUTO_CLAMPED"
            point.handle_right_type = "AUTO_CLAMPED"
        try:
            fcurve.update()
        except Exception:
            pass


def key_all_bones(rig, frame: int) -> None:
    for pose_bone in rig.pose.bones:
        pose_bone.keyframe_insert(data_path="location", frame=frame, group=pose_bone.name)
        pose_bone.keyframe_insert(data_path="rotation_euler", frame=frame, group=pose_bone.name)
        pose_bone.keyframe_insert(data_path="scale", frame=frame, group=pose_bone.name)


def elbow_bend(rig, side: str) -> float:
    upper = rig.pose.bones[f"UpperArm.{side}"]
    lower = rig.pose.bones[f"LowerArm.{side}"]
    upper_dir = upper.tail - upper.head
    lower_dir = lower.tail - lower.head
    return angle_degrees(upper_dir, lower_dir)


def build_action(rig, name: str, frame_count: int, samples: int,
                 root_up_local: Vector, loop: bool = False) -> dict:
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    action["ganvest_animation_version"] = VERSION
    action["looping"] = bool(loop)
    rig.animation_data_create()
    rig.animation_data.action = action

    if samples < 2 or samples > frame_count:
        raise ValueError(
            f"Invalid sampling for {name}: samples={samples}, frames={frame_count}. "
            "Use between 2 and frame_count samples."
        )

    # Blender 5.3.1 Scene.frame_set() requires an integer frame argument.
    # The old v14.0 code passed a float for clips with evenly spaced subframes,
    # which aborted generation at the first sample. Distribute samples over
    # unique integer frames instead; keyframe_insert receives the same integer.
    sample_frames = [
        int(round(1 + (frame_count - 1) * index / float(samples - 1)))
        for index in range(samples)
    ]
    if len(set(sample_frames)) != samples:
        raise RuntimeError(
            f"Animation sample frames are not unique for {name}: {sample_frames}"
        )

    recorded_bends = {"L": [], "R": []}
    for index, frame in enumerate(sample_frames):
        u = index / float(samples - 1)
        spec = pose_for_action(name, u)
        spec["u"] = u
        bpy.context.scene.frame_set(frame)
        apply_pose(rig, spec, root_up_local)
        key_all_bones(rig, frame)
        bpy.context.view_layer.update()
        for side, _sign in SIDES:
            recorded_bends[side].append(elbow_bend(rig, side))

    rig.animation_data.action = None
    smooth_action_curves(action)

    # Hard validation: every generated Action must actually contain keyed data.
    # This catches accidental action-slot loss before a seemingly valid FBX is exported.
    fcurve_count = sum(1 for _ in iter_action_fcurves(action))
    key_count = sum(len(curve.keyframe_points) for curve in iter_action_fcurves(action))
    if fcurve_count == 0 or key_count < samples * 3:
        raise RuntimeError(
            f"Animation data missing for {name}: {fcurve_count} F-curves, "
            f"{key_count} keyframes; expected populated keyframed channels."
        )

    min_bends = {side: min(values) for side, values in recorded_bends.items()}
    max_bends = {side: max(values) for side, values in recorded_bends.items()}
    log(
        f"{name}: {frame_count} frames; elbow bend L={min_bends['L']:.1f}..{max_bends['L']:.1f} deg, "
        f"R={min_bends['R']:.1f}..{max_bends['R']:.1f} deg; "
        f"curves={fcurve_count}; keys={key_count}"
    )
    return {
        "name": name,
        "frames": frame_count,
        "min_bend_l": min_bends["L"],
        "max_bend_l": max_bends["L"],
        "min_bend_r": min_bends["R"],
        "max_bend_r": max_bends["R"],
        "fcurves": fcurve_count,
        "keyframes": key_count,
        "loop": loop,
    }


def find_rig_and_meshes():
    rig = bpy.data.objects.get("Ganvest_Cursed_Rig")
    if rig is None or rig.type != "ARMATURE":
        candidates = [obj for obj in bpy.data.objects if obj.type == "ARMATURE" and "Ganvest" in obj.name]
        rig = candidates[0] if candidates else None
    if rig is None:
        raise RuntimeError("Ganvest armature not found. Expected Ganvest_Cursed_Rig.")

    required = [
        "Root", "Hips", "Spine", "Chest", "Neck", "Head",
        "UpperArm.L", "LowerArm.L", "Hand.L", "UpperArm.R", "LowerArm.R", "Hand.R",
        "UpperLeg.L", "LowerLeg.L", "Foot.L", "UpperLeg.R", "LowerLeg.R", "Foot.R",
    ]
    missing = [name for name in required if rig.data.bones.get(name) is None]
    if missing:
        raise RuntimeError("The current rig does not match this animation pass. Missing: " + ", ".join(missing))

    meshes = []
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        if obj.parent == rig or any(mod.type == "ARMATURE" and mod.object == rig for mod in obj.modifiers):
            meshes.append(obj)
    if not meshes:
        raise RuntimeError("No skinned Ganvest mesh found under the armature.")

    return rig, meshes


def remove_old_ganvest_actions(rig) -> int:
    if rig.animation_data is not None:
        rig.animation_data.action = None
    expected = set(EXPECTED_ACTIONS)
    candidates = []
    for action in bpy.data.actions:
        short_name = action.name.split("|")[-1]
        base_name = short_name.split(".")[0]
        if short_name in expected or base_name in expected:
            candidates.append(action)
    for action in candidates:
        bpy.data.actions.remove(action, do_unlink=True)
    return len(candidates)


def write_audit(path: Path, stats: list[dict], source_path: Path,
                output_fbx: Path, backup_path: Path) -> None:
    lines = [
        "GANVEST ANIMATION REWORK v15 AUDIT",
        f"Generated: {datetime.now().isoformat(timespec='seconds')}",
        f"Blender: {bpy.app.version_string}",
        f"Source blend: {source_path}",
        f"Source backup: {backup_path}",
        f"Output FBX: {output_fbx}",
        "",
        "Action | Frames | Loop | Min elbow bend L | Min elbow bend R | Max elbow bend L | Max elbow bend R | F-curves | Keys",
        "-" * 104,
    ]
    for item in stats:
        lines.append(
            f"{item['name']} | {item['frames']} | {item['loop']} | "
            f"{item['min_bend_l']:.1f} deg | {item['min_bend_r']:.1f} deg | "
            f"{item['max_bend_l']:.1f} deg | {item['max_bend_r']:.1f} deg | "
            f"{item['fcurves']} | {item['keyframes']}"
        )
    lines += [
        "",
        "Expected clips: " + ", ".join(EXPECTED_ACTIONS),
        "The source blend and original Unity FBX were not overwritten.",
    ]
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> None:
    source_path = Path(bpy.data.filepath).resolve()
    if not source_path.exists() or source_path.suffix.lower() != ".blend":
        raise RuntimeError(
            "Open Ganvest_Cursed_Rigged.blend before running this script. "
            "The source .blend path was not detected."
        )

    output_dir = source_path.parent
    timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
    backup_dir = output_dir / "_animation_backups"
    backup_dir.mkdir(parents=True, exist_ok=True)
    backup_path = backup_dir / f"{source_path.stem}_before_v15_{timestamp}.blend"
    shutil.copy2(str(source_path), str(backup_path))
    log(f"Source backup created: {backup_path}")

    rig, meshes = find_rig_and_meshes()
    log(f"Rig: {rig.name}; skinned meshes: {len(meshes)}; bones: {len(rig.data.bones)}")

    root_data = rig.data.bones["Root"]
    root_up_local = root_data.matrix_local.to_3x3().inverted() @ UP
    root_up_local = normalized(root_up_local, Vector((0.0, 1.0, 0.0)))
    log(f"Root local up axis: ({root_up_local.x:.3f}, {root_up_local.y:.3f}, {root_up_local.z:.3f})")

    removed = remove_old_ganvest_actions(rig)
    log(f"Removed {removed} old Ganvest actions from the output scene copy.")

    clip_specs = (
        ("Idle", 64, 25, True),
        ("Walk", 24, 24, True),
        ("Run", 18, 18, True),
        ("Dance", 48, 25, True),
        ("Death", 48, 25, False),
        ("Observe", 36, 19, False),
        ("Summon", 36, 19, False),
        ("Talk", 36, 19, True),
        ("Stun", 24, 17, False),
    )

    stats = []
    for name, frames, samples, loop in clip_specs:
        set_rest_pose(rig)
        stats.append(build_action(rig, name, frames, samples, root_up_local, loop))

    # Guard against accidentally recreating a straight-armed set.
    weak = [
        item["name"] for item in stats
        if min(item["min_bend_l"], item["min_bend_r"]) < 18.0
    ]
    if weak:
        raise RuntimeError(
            "Animation QA rejected clips with nearly straight elbows: " + ", ".join(weak)
        )

    missing_actions = [name for name in EXPECTED_ACTIONS if bpy.data.actions.get(name) is None]
    if missing_actions:
        raise RuntimeError("Animation QA failed; missing Actions: " + ", ".join(missing_actions))

    set_rest_pose(rig)
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = max(item[1] for item in clip_specs)
    bpy.context.scene.frame_set(1)

    output_blend = output_dir / "Ganvest_Cursed_Rigged_v15.blend"
    output_fbx = output_dir / "Ganvest_Cursed_Rigged_v15.fbx"
    audit_path = output_dir / "Ganvest_Animation_Rework_v15_AUDIT.txt"

    # Export only the selected skinned character and armature. The action names
    # are deliberately unchanged so the existing Unity Animator can keep them.
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    for mesh in meshes:
        mesh.select_set(True)
    bpy.context.view_layer.objects.active = rig

    try:
        bpy.ops.preferences.addon_enable(module="io_scene_fbx")
    except Exception:
        pass
    if not hasattr(bpy.ops, "export_scene") or not hasattr(bpy.ops.export_scene, "fbx"):
        raise RuntimeError("Blender FBX exporter is unavailable. Enable the FBX I/O extension and rerun.")

    export_properties = {
        "filepath": str(output_fbx),
        "use_selection": True,
        "object_types": {"MESH", "ARMATURE"},
        "apply_scale_options": "FBX_SCALE_ALL",
        "axis_forward": "-Z",
        "axis_up": "Y",
        "path_mode": "AUTO",
        "bake_space_transform": False,
        "bake_anim": True,
        "bake_anim_use_all_actions": True,
        "bake_anim_force_startend_keying": True,
        "bake_anim_step": 1.0,
    }
    rna_properties = {prop.identifier for prop in bpy.ops.export_scene.fbx.get_rna_type().properties}
    if "bake_anim_use_nla_strips" in rna_properties:
        export_properties["bake_anim_use_nla_strips"] = False
    if "bake_anim_simplify_factor" in rna_properties:
        export_properties["bake_anim_simplify_factor"] = 0.0

    result = bpy.ops.export_scene.fbx(**export_properties)
    if "FINISHED" not in result or not output_fbx.exists() or output_fbx.stat().st_size < 100_000:
        raise RuntimeError("FBX export did not produce a valid-sized output file.")
    log(f"FBX exported: {output_fbx} ({output_fbx.stat().st_size:,} bytes)")

    # Save as a new .blend. The original file remains intact as a rollback point.
    bpy.ops.wm.save_as_mainfile(filepath=str(output_blend))
    write_audit(audit_path, stats, source_path, output_fbx, backup_path)
    log(f"New Blender scene saved: {output_blend}")
    log(f"Audit report saved: {audit_path}")
    log("SUCCESS: rebuilt all 9 Ganvest animation clips; original model and source files were preserved.")


if __name__ == "__main__":
    main()
