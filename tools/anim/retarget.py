"""Adapt authored move specs to a rig whose proportions differ from the one they were keyed on.

The move files describe performance (timing, arcs, weight, where the feet are planted). A new body keeps
that performance if three things are corrected:

  * arm rest angle: "lower toward the body" values were keyed for arms resting 39 deg out from the torso;
    a rig whose arms rest at a different angle gets the difference added (rig prop ochre_retarget);
  * finger curl: older rigs had two-joint fingers; numeric curls are scaled so the hand closes the same;
  * leg reach: planted feet are tied to ground speed (no skating), so with shorter legs a far plant may be
    out of reach. fix_reach() lowers the hips just enough, frame by frame, keeping the IK knee bent.
"""
import json

import bpy


def profile(rig):
    return json.loads(rig.get("ochre_retarget", "{}"))


def adapt(spec, prof):
    if not prof:
        return spec
    out = dict(spec)
    off = prof.get("arm_lower_offset_deg", 0.0)
    for t, s in (("L", 1), ("R", -1)):
        k = f"upper_arm_{t}"
        if k in out and isinstance(out[k], list):
            v = list(out[k]); v[1] = v[1] + s * off; out[k] = v
        fk = f"fingers_{t}"
        if isinstance(out.get(fk), (int, float)):
            out[fk] = out[fk] * prof.get("finger_scale", 1.0)
    return out


def drive_coat(poser, rig, lag_deg=0.0, follow=0.36):
    """Coat panels follow about half of each thigh's swing; the back panel trails by the spring lag
    (the same follow-through signal as the satchel), so a heavy coat swings slower than the body."""
    import math
    if "coat_B" not in rig.pose.bones:
        return
    def swing(t):
        pb = rig.pose.bones[f"thigh_{t}"]
        d = (pb.tail - pb.head).normalized()
        d0 = (pb.bone.tail_local - pb.bone.head_local).normalized()
        return math.degrees(math.atan2(-d.y, -d.z) - math.atan2(-d0.y, -d0.z))
    sl, sr = swing("L"), swing("R")
    # a raised thigh (crouch, tuck, high knee) carries the side panel with it: the coat drapes over the knee instead
    # of the knee pushing through the cloth (the pale patches of the old crouch and run drawings, audit OB-04)
    def follow_of(a):
        u = max(0.0, min(1.0, (abs(a) - 35.0) / 60.0)); return follow + (0.50 - follow) * u * u * (3 - 2 * u)
    # gravity: the coat hangs from the shoulders, so when the pelvis tips forward (a running lean) the panels
    # must swing back toward vertical instead of tipping out behind like a cape
    hb = rig.pose.bones["hips"]
    d = (hb.tail - hb.head).normalized()
    d0 = (hb.bone.tail_local - hb.bone.head_local).normalized()
    pitch = math.degrees(math.atan2(-d.y, d.z) - math.atan2(-d0.y, d0.z))
    poser._set_rot("coat_L", [-follow_of(sl) * sl - 0.55 * pitch, 0, 0])
    poser._set_rot("coat_R", [-follow_of(sr) * sr - 0.55 * pitch, 0, 0])
    # the back panel barely follows the legs; it trails on inertia (lag) and lifts a little when they tuck
    # a heavy drafting coat: the back panel trails a little, never flares like a cape (owner review, 21 Nov)
    # crouched (both thighs raised), the back panel hangs from the seat toward the heels rather than flaring out
    tuck = max(0.0, min(1.0, (min(abs(sl), abs(sr)) - 35.0) / 45.0))
    poser._set_rot("coat_B", [max(-8.0, min(13.0, 0.06 * (sl + sr) + 0.55 * lag_deg)) - 0.8 * pitch + 0.25 * tuck * pitch, 0, 0])
    bpy.context.view_layer.update()


def fix_reach(poser, rig, spec, margin=0.985):
    """Lower the hips until both ankles are inside the legs' reach; re-pose if anything changed."""
    total = 0.0
    for _ in range(3):
        drop = 0.0
        for t in ("L", "R"):
            thigh = rig.pose.bones[f"thigh_{t}"]
            L = thigh.bone.length + rig.pose.bones[f"shin_{t}"].bone.length
            hip = rig.matrix_world @ thigh.head
            ik = rig.pose.bones[f"foot_ik_{t}"]
            ankle = rig.matrix_world @ ik.head
            d = ankle - hip
            if d.length > L * margin:
                horiz2 = d.x ** 2 + d.y ** 2
                need_z = max(0.0, (L * margin) ** 2 - horiz2) ** 0.5
                drop = max(drop, abs(d.z) - need_z)
        if drop <= 1e-4:
            break
        total += drop
        hips = dict(spec.get("hips", {}))
        loc = list(hips.get("loc", [0, 0, 0])); loc[2] -= total
        hips["loc"] = loc
        poser.apply({**spec, "hips": hips})
    return total
