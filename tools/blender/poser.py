"""Pose a character rig from plain, readable pose specs.

A spec is a dict. Rotations are degrees about the ARMATURE axes of the rest pose (x = the character's
left, y = backward, z = up), applied in the parent's already-posed frame, so "chest": [10, 0, 0]
always means "bend the chest 10 degrees forward relative to the spine", whatever the bone rolls are.

    hips:      {"loc": [x, y, z] metres, "rot": [x, y, z]}
    spine, chest, neck, head, clavicle_*, upper_arm_*, forearm_*, hand_*, toe_*, ponytail, satchel: [x, y, z]
    foot_L/R:  {"loc": [x, y, z] offset of the ankle from rest, "rot": [x, y, z]}   (legs are IK)
    knee_L/R:  [x, y, z] offset of the knee pole target
    fingers_L/R, thumb_L/R: curl 0..1
    stretch:   {bone: length scale}        smears and stretch
    squash:    [sx, sy, sz] whole-body scale about the feet

Positive x rotation bends a bone forward-and-down from its rest direction for the spine (lean forward);
for limbs hanging down, negative x swings them forward.
"""
import json
import math

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

FK = ["hips", "spine", "chest", "neck", "head", "ponytail_1", "ponytail_2", "satchel"]
for _t in ("L", "R"):
    FK += [f"clavicle_{_t}", f"upper_arm_{_t}", f"forearm_{_t}", f"hand_{_t}", f"toe_{_t}"]
    FK += [f"{f}_{i}_{_t}" for f in ("index", "middle", "ring", "pinky", "thumb") for i in (1, 2)]

FINGER_CURL_DEG = {"1": 62.0, "2": 78.0}
THUMB_CURL_DEG = {"1": 30.0, "2": 45.0}


def _eul(v):
    return Euler([math.radians(a) for a in v], "YXZ").to_matrix()  # side, then pitch, then twist


class Poser:
    def __init__(self, rig):
        self.rig = rig
        self.rest = {b.name: b.matrix_local.to_3x3() for b in rig.data.bones}
        self.rest_obj_scale = rig.scale.copy()
        for b in rig.data.bones:
            b.inherit_scale = "NONE" if b.parent and b.parent.name != "root" else "FULL"
        for pb in rig.pose.bones:
            pb.rotation_mode = "QUATERNION"
        self.hand_axes = json.loads(rig.get("ochre_hand_axes", "{}"))

    def reset(self):
        for pb in self.rig.pose.bones:
            pb.location = (0, 0, 0)
            pb.rotation_quaternion = (1, 0, 0, 0)
            pb.scale = (1, 1, 1)
        self.rig.scale = self.rest_obj_scale

    def _set_rot(self, name, deg):
        R = self.rest[name]
        basis = R.inverted() @ _eul(deg) @ R
        self.rig.pose.bones[name].rotation_quaternion = basis.to_quaternion()

    def _set_loc(self, name, offset):
        R = self.rest[name]
        self.rig.pose.bones[name].location = R.inverted() @ Vector(offset)

    def _curl(self, side, amount, thumb):
        names = ["thumb"] if thumb else ["index", "middle", "ring", "pinky"]
        for f in names:
            for seg in ("1", "2"):
                bone = f"{f}_{seg}_{side}"
                axis = Vector(self.hand_axes.get(side, {}).get("curl_axis", (1, 0, 0)))
                ang = (THUMB_CURL_DEG if thumb else FINGER_CURL_DEG)[seg] * amount
                R = self.rest[bone]
                D = Matrix.Rotation(math.radians(ang), 3, axis)
                # the axis is in armature space; express D relative to the parent's rest frame
                self.rig.pose.bones[bone].rotation_quaternion = (R.inverted() @ D @ R).to_quaternion()

    def apply(self, spec):
        self.reset()
        for key, val in spec.items():
            if key == "hips":
                if "loc" in val:
                    self._set_loc("hips", val["loc"])
                if "rot" in val:
                    self._set_rot("hips", val["rot"])
            elif key in ("foot_L", "foot_R"):
                t = key[-1]
                if "loc" in val:
                    self._set_loc(f"foot_ik_{t}", val["loc"])
                if "rot" in val:
                    self._set_rot(f"foot_ik_{t}", val["rot"])
            elif key in ("knee_L", "knee_R"):
                self._set_loc(f"knee_pole_{key[-1]}", val)
            elif key in ("fingers_L", "fingers_R"):
                self._curl(key[-1], val, thumb=False)
            elif key in ("thumb_L", "thumb_R"):
                self._curl(key[-1], val, thumb=True)
            elif key == "ponytail":
                self._set_rot("ponytail_1", val)
                self._set_rot("ponytail_2", [a * 0.8 for a in val])
            elif key == "stretch":
                for b, s in val.items():
                    self.rig.pose.bones[b].scale = (1.0, s, 1.0)
            elif key == "squash":
                self.rig.scale = Vector(val)
            elif key in self.rest:
                self._set_rot(key, val)
            else:
                raise KeyError(f"unknown pose key {key!r}")
        bpy.context.view_layer.update()

    def world(self, bone, local_co=None, tail=False):
        """World position of a bone's head/tail, or of a rest-space point carried by the bone."""
        pb = self.rig.pose.bones[bone]
        M = self.rig.matrix_world @ pb.matrix
        if local_co is None:
            return self.rig.matrix_world @ (pb.tail if tail else pb.head)
        rest = pb.bone.matrix_local
        return M @ (rest.inverted() @ Vector(local_co))


def mirror(spec):
    """Swap left and right and mirror rotations across the body's midline (for the second half of cycles)."""
    def m_rot(v):
        return [v[0], -v[1], -v[2]]

    def m_loc(v):
        return [-v[0], v[1], v[2]]
    out = {}
    for k, v in spec.items():
        k2 = k[:-1] + ("R" if k.endswith("L") else "L") if k[-2:] in ("_L", "_R") else k
        if k in ("hips",):
            out[k] = {kk: (m_loc(vv) if kk == "loc" else m_rot(vv)) for kk, vv in v.items()}
        elif k.startswith("foot_"):
            out[k2] = {kk: (m_loc(vv) if kk == "loc" else m_rot(vv)) for kk, vv in v.items()}
        elif k.startswith("knee_"):
            out[k2] = m_loc(v)
        elif k in ("fingers_L", "fingers_R", "thumb_L", "thumb_R"):
            out[k2] = v
        elif k == "stretch":
            out[k] = {(b[:-1] + ("R" if b.endswith("L") else "L") if b[-2:] in ("_L", "_R") else b): s
                      for b, s in v.items()}
        elif k == "squash":
            out[k] = v
        elif isinstance(v, list):
            out[k2] = m_rot(v)
        else:
            out[k2] = v
    return out
