"""The Sunlit Margin at work: articulated townspeople, posed drawing by drawing, rendered as props (repair pass, 22 Nov).

Audit OB-19: Orrin and Hesper read as rigid geometric puppets beside the travellers. Each worker here is a clothed
figure with real joints (two-bone legs that keep their feet planted, a trunk that bends from the hips, arms with
elbows and hands, a head that turns to look) built from the world kit's primitives and materials, so it paints with
the same gouache, grain and shade as the town (shadow_figure / shadow_cloth: staged in shade, never in full light next
to the travellers). One prop per drawing: prop_w_<worker>_<nn>, all sharing the worker's origin, so Unity swaps
sprites without moving anything. art/spec/world/workers.json gives Unity each drawing's hold and the frame whose
contact makes a sound (the press, the mallet, the wring), so every sound is caused by what is seen.

Poses are keyed pose-to-pose (prep, action, contact, recovery, pause) and in-betweened with eased interpolation;
timing follows the references in docs (holds on contact, a slower recovery, irregular pauses added in Unity).
"""
import json
import math
from pathlib import Path

from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]

# body lengths (m), an adult townsperson ~1.66 m
THIGH, SHIN, TRUNK, NECK, UPPER, FORE, HAND = 0.45, 0.44, 0.50, 0.12, 0.29, 0.26, 0.085


def _dir(a):
    """Unit vector in the x-z plane at angle a from straight down (positive = forward, +x)."""
    return Vector((math.sin(a), 0.0, -math.cos(a)))


def _up(a):
    """Unit vector at angle a from straight up (positive = forward)."""
    return Vector((math.sin(a), 0.0, math.cos(a)))


def _ik(hip, foot, l1, l2, fwd):
    """Knee of a two-bone leg: hip to foot, bending forward (fwd = +1 / -1)."""
    d = foot - hip
    L = max(1e-4, d.length)
    L = min(L, l1 + l2 - 1e-4)
    a = (l1 * l1 + L * L - l2 * l2) / (2 * l1 * L)
    a = max(-1.0, min(1.0, a))
    h = math.sqrt(max(0.0, l1 * l1 - (a * l1) ** 2))
    dn = d.normalized()
    perp = Vector((-dn.z, 0.0, dn.x)) * fwd
    return hip + dn * (a * l1) + perp * h


def lerp(a, b, t):
    return a + (b - a) * t


def ease(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def blend_pose(p, q, t):
    out = {}
    for k in set(p) | set(q):
        a, b = p.get(k, q.get(k)), q.get(k, p.get(k))
        if isinstance(a, (int, float)) and isinstance(b, (int, float)):
            out[k] = lerp(a, b, t)
        elif isinstance(a, (tuple, list)) and isinstance(b, (tuple, list)) and len(a) == len(b) and all(isinstance(x, (int, float)) for x in a):
            out[k] = tuple(lerp(x, y, t) for x, y in zip(a, b))
        else:
            out[k] = a if t < 0.5 else b
    return out


def figure(B, obj, pose, garb):
    """One drawing of a townsperson. pose keys (radians, metres; facing +x unless facing = -1):
       px: pelvis x; pz: pelvis height; feet: (back x, front x); lean: trunk from vertical; head: head tilt;
       arm_n / arm_f: (shoulder angle from down, elbow bend) for the near (camera side) and far arm;
       kneel: knees on the ground (then feet are behind)."""
    f = pose.get("facing", 1)
    F = lambda x: x * f
    pel = Vector((F(pose.get("px", 0.0)), 0.0, pose.get("pz", 0.9)))
    lean = pose.get("lean", 0.0) * f
    sh = pel + _up(lean) * TRUNK
    neck = sh + _up(lean + pose.get("head", 0.0) * f * 0.4) * NECK
    head = neck + _up(lean + pose.get("head", 0.0) * f) * 0.12
    skin, cloth, cloth2 = garb.get("skin", "shadow_figure"), garb.get("cloth", "shadow_cloth"), garb.get("cloth2", "shadow_figure")
    yn, yf = -0.15, 0.15
    # legs (far first, so the near leg reads in front)
    feet = pose.get("feet", (-0.12, 0.12))
    kneel = pose.get("kneel", False)
    legs = []
    for side, fx in (("far", feet[0]), ("near", feet[1])):
        y = yf if side == "far" else yn
        hip = pel + Vector((0, y * 0.6, 0))
        if kneel:
            knee = Vector((F(fx), y * 0.6, 0.06))
            foot = knee + Vector((F(-0.40), 0, 0.0))
        else:
            foot = Vector((F(fx), y * 0.6, 0.06))
            knee = _ik(hip, foot, THIGH, SHIN, f)
        legs.append((hip, knee, foot, y))
        mat = garb.get("trousers", cloth2)
        B.cyl("props", obj, mat, hip, knee, 0.088, 0.07, seg=12)
        B.sphere("props", obj, mat, knee, 0.068, seg=10)
        B.cyl("props", obj, mat, knee, foot + Vector((0, 0, 0.05)), 0.068, 0.052, seg=12)
        B.sphere("props", obj, "timber_dark", foot + Vector((F(0.05), 0, -0.02)), 0.06, 1.7, 0.9, 0.6, seg=10)   # shoe
    # robe / tunic: from the shoulders to the hem, the hem following the knees
    n = Vector((math.cos(lean), 0, -math.sin(lean)))            # forward perpendicular of the trunk
    hem_len = garb.get("hem", 0.75)
    kb, kf = legs[0][1], legs[1][1]
    hem_c = pel + (lerp(kb, kf, 0.5) - pel) * hem_len * 1.1
    if kneel:
        hem_c = Vector((pel.x, 0, 0.12))
    flare = garb.get("flare", 0.2)
    poly = [sh - n * 0.15, sh + n * 0.12, pel + n * 0.16 + Vector((0, 0, 0.1)), hem_c + Vector((F(flare), 0, 0)),
            hem_c - Vector((F(flare + 0.04), 0, 0)), pel - n * 0.18 + Vector((0, 0, 0.1))]
    B.prism("props", obj, cloth, [(p.x, p.z) for p in poly], -0.17, 0.17)
    B.box("props", obj, "cat_dark", pel.x - 0.17, pel.x + 0.17, -0.18, 0.18, pel.z + 0.08, pel.z + 0.13)   # belt
    if garb.get("apron"):
        ap = [pel + n * 0.17 + Vector((0, 0, 0.14)), pel + n * 0.2 - Vector((0, 0, 0.0)), hem_c + Vector((F(flare + 0.03), 0, 0.02)),
              hem_c + Vector((F(flare - 0.2), 0, 0.02))]
        B.prism("props", obj, garb["apron"], [(p.x, p.z) for p in ap], -0.185, -0.175)
    # trunk volume (chest and shoulders under the cloth), neck, head, wrap
    B.cyl("props", obj, cloth, pel + Vector((0, 0, 0.12)), sh, 0.17, 0.19, seg=14)
    B.sphere("props", obj, cloth, sh, 0.12, 1.25, 1.6, 0.8, seg=12)
    B.cyl("props", obj, skin, sh, neck + Vector((0, 0, 0.02)), 0.05, 0.045, seg=10)
    B.sphere("props", obj, skin, head, 0.105, 1.0, 0.95, 1.12, seg=16)
    B.sphere("props", obj, skin, head + _dir(math.pi / 2 * f) * 0.1 + Vector((0, 0, -0.01)), 0.022, seg=8)   # nose
    wrap = garb.get("wrap")
    if wrap:
        B.sphere("props", obj, wrap, head + Vector((F(-0.025), 0, 0.035)), 0.118, 1.05, 1.05, 0.95, seg=16)
        B.cyl("props", obj, wrap, head + Vector((F(-0.09), 0, -0.02)), head + Vector((F(-0.2), 0, -0.26)), 0.05, 0.025, seg=8)
    cap = garb.get("cap")
    if cap:
        B.cyl("props", obj, cap, head + Vector((0, 0, 0.06)), head + Vector((0, 0, 0.13)), 0.105, 0.09, seg=14)
    # arms: far arm first (behind), then the near arm
    hands = {}
    for side, y in (("far", yf), ("near", yn)):
        s_ang, e_ang = pose.get("arm_" + side[0], (0.1, 0.3))
        shoulder = sh + Vector((0, y, -0.03))
        elbow = shoulder + Vector((math.sin(s_ang) * f, 0, -math.cos(s_ang))) * UPPER
        a2 = s_ang + e_ang
        wrist = elbow + Vector((math.sin(a2) * f, 0, -math.cos(a2))) * FORE
        hand = wrist + Vector((math.sin(a2) * f, 0, -math.cos(a2))) * HAND * 0.55
        B.cyl("props", obj, cloth, shoulder, elbow, 0.055, 0.047, seg=10)
        B.cyl("props", obj, garb.get("sleeve", cloth), elbow, wrist, 0.046, 0.038, seg=10)
        B.sphere("props", obj, skin, hand, 0.043, 1.1, 0.75, 1.25, seg=10)
        B.sphere("props", obj, skin, hand + Vector((math.sin(a2 - 0.9) * f, 0, -math.cos(a2 - 0.9))) * 0.04 + Vector((0, -0.025 if side == "near" else 0.025, 0)), 0.019, seg=6)   # thumb
        hands[side] = hand
    return {"hands": hands, "head": head, "pelvis": pel, "shoulder": sh}


# ------------------------------------------------------------------------------------------------- cycles
# Each cycle: key poses with times (s), the drawings to render (time samples) and events. Unity plays the drawings
# at their own times (holds), so pauses cost nothing to draw.

def keyed(keys, t):
    for (t0, p0), (t1, p1) in zip(keys, keys[1:]):
        if t0 <= t <= t1:
            return blend_pose(p0, p1, ease((t - t0) / max(1e-6, t1 - t0)))
    return dict(keys[-1][1])


def dyer_cycle():
    """The dyer at stall 1: lifts a length of cloth from her basket, dips it in the vat (two pushes), lifts it out and
    wrings it (drips), reaches up and hangs it on the line, then rests a hand on the vat's rim and watches the street."""
    stand = {"px": 0.0, "pz": 0.88, "feet": (-0.14, 0.12), "lean": 0.05, "head": 0.0, "arm_n": (0.15, 0.35), "arm_f": (0.05, 0.25)}
    keys = [
        (0.0, stand),
        (0.7, {**stand, "lean": 0.45, "pz": 0.82, "head": 0.25, "arm_n": (0.55, 0.2), "arm_f": (0.45, 0.25)}),        # to the basket
        (1.4, {**stand, "lean": 0.30, "pz": 0.86, "px": 0.08, "head": 0.35, "arm_n": (1.05, 0.25), "arm_f": (0.95, 0.3)}),  # cloth up, to the vat
        (2.1, {**stand, "lean": 0.62, "pz": 0.78, "px": 0.14, "head": 0.45, "arm_n": (0.75, 0.05), "arm_f": (0.7, 0.1)}),   # dip
        (2.6, {**stand, "lean": 0.52, "pz": 0.81, "px": 0.12, "head": 0.4, "arm_n": (0.95, 0.15), "arm_f": (0.9, 0.2)}),    # lift a little
        (3.1, {**stand, "lean": 0.64, "pz": 0.77, "px": 0.14, "head": 0.45, "arm_n": (0.72, 0.05), "arm_f": (0.68, 0.08)}), # dip again
        (3.9, {**stand, "lean": 0.18, "pz": 0.88, "px": 0.04, "head": 0.1, "arm_n": (1.25, 1.1), "arm_f": (1.15, 1.25)}),   # out: wring high
        (4.5, {**stand, "lean": 0.12, "pz": 0.88, "px": 0.02, "head": 0.05, "arm_n": (1.35, 1.35), "arm_f": (1.05, 0.95)}), # twist
        (5.1, {**stand, "lean": 0.12, "pz": 0.88, "px": 0.02, "head": 0.05, "arm_n": (1.2, 0.95), "arm_f": (1.25, 1.35)}),  # twist back
        (5.9, {**stand, "lean": -0.08, "pz": 0.9, "px": -0.04, "head": -0.35, "arm_n": (2.55, 0.3), "arm_f": (2.45, 0.35)}), # up to the line
        (6.6, {**stand, "lean": -0.06, "pz": 0.9, "px": -0.04, "head": -0.3, "arm_n": (2.4, 0.55), "arm_f": (2.6, 0.2)}),   # pegs it
        (7.4, {**stand, "arm_n": (0.35, 0.9), "arm_f": (0.1, 0.2), "head": -0.1}),                                             # wipes her hands
        (8.4, stand),
    ]
    samples = [0.0, 0.35, 0.7, 1.05, 1.4, 1.75, 2.1, 2.35, 2.6, 2.85, 3.1, 3.5, 3.9, 4.2, 4.5, 4.8, 5.1, 5.5, 5.9, 6.25, 6.6, 7.0, 7.4, 7.9]
    events = {"2.1": "dye_dip", "3.1": "dye_dip", "4.5": "dye_wring", "6.6": "cloth_hang"}
    garb = {"skin": "town_skin", "cloth": "tunic_teal", "cloth2": "linen", "wrap": "vellum_red", "apron": "linen_ochre", "hem": 1.25, "flare": 0.24, "sleeve": "tunic_teal"}

    def tool(B, obj, t, fig):
        hn, hf = fig["hands"]["near"], fig["hands"]["far"]
        mid = (hn + hf) / 2
        if 0.9 <= t < 3.6:            # the length of cloth hangs from both hands into (or toward) the vat
            down = Vector((0, 0, -0.45 if t > 1.9 else -0.32))
            B.box("props", obj, "vellum_red", mid.x - 0.06, mid.x + 0.06, -0.12, 0.12, (mid + down).z, mid.z)
        elif 3.6 <= t < 5.6:          # wrung: a twisted rope of cloth between the hands, dripping
            B.cyl("props", obj, "vellum_red", hn, hf, 0.05, 0.05, seg=8)
            B.cyl("props", obj, "vellum_red", mid, mid + Vector((0, 0, -0.2)), 0.035, 0.02, seg=6)
        elif 5.6 <= t < 7.0:          # spread up to the line
            B.box("props", obj, "vellum_red", min(hn.x, hf.x) - 0.12, max(hn.x, hf.x) + 0.12, -0.1, 0.1, mid.z - 0.55, mid.z)
    return {"name": "dyer", "keys": keys, "samples": samples, "events": events, "garb": garb, "tool": tool, "loop_s": 8.4}


def orrin_cycle():
    """Orrin at the hand press: takes a fresh sheet from the stack, lays it on the bed, pulls the lever down (the press
    meets the paper: thump), lets it up, lifts the printed sheet and reads it against the light, sets it on the pile."""
    stand = {"px": 0.0, "pz": 0.88, "feet": (-0.16, 0.14), "lean": 0.12, "head": 0.1, "arm_n": (0.2, 0.4), "arm_f": (0.15, 0.35)}
    keys = [
        (0.0, stand),
        (0.8, {**stand, "lean": 0.42, "pz": 0.84, "px": -0.06, "head": 0.4, "facing": 1, "arm_n": (0.9, 0.05), "arm_f": (0.8, 0.1)}),   # reach for a sheet
        (1.6, {**stand, "lean": 0.48, "pz": 0.84, "px": 0.06, "head": 0.5, "arm_n": (1.2, 0.15), "arm_f": (1.1, 0.2)}),                  # lays it on the bed
        (2.4, {**stand, "lean": 0.22, "pz": 0.88, "px": 0.05, "head": 0.2, "arm_n": (2.2, 0.3), "arm_f": (1.3, 0.8)}),                   # takes the lever, high
        (3.0, {**stand, "lean": 0.55, "pz": 0.8, "px": 0.12, "head": 0.25, "arm_n": (1.15, 0.2), "arm_f": (1.3, 0.8)}),                  # pulls it down: contact
        (3.5, {**stand, "lean": 0.5, "pz": 0.81, "px": 0.11, "head": 0.25, "arm_n": (1.1, 0.25), "arm_f": (1.3, 0.8)}),                  # holds the pressure
        (4.3, {**stand, "lean": 0.24, "pz": 0.88, "px": 0.05, "head": 0.2, "arm_n": (2.0, 0.3), "arm_f": (0.4, 0.5)}),                   # lets it rise
        (5.1, {**stand, "lean": 0.4, "pz": 0.85, "px": 0.07, "head": 0.45, "arm_n": (1.1, 0.25), "arm_f": (1.0, 0.25)}),                 # lifts the sheet
        (6.1, {**stand, "lean": -0.05, "pz": 0.9, "px": 0.0, "head": -0.25, "arm_n": (1.95, 0.45), "arm_f": (1.85, 0.5)}),               # reads it to the light
        (7.2, {**stand, "lean": 0.3, "pz": 0.86, "px": 0.1, "head": 0.3, "arm_n": (0.95, 0.15), "arm_f": (0.85, 0.2)}),                  # sets it on the pile
        (8.4, stand),
    ]
    samples = [0.0, 0.4, 0.8, 1.2, 1.6, 2.0, 2.4, 2.7, 3.0, 3.25, 3.5, 3.9, 4.3, 4.7, 5.1, 5.6, 6.1, 6.6, 7.2, 7.8]
    events = {"3.0": "press", "1.6": "paper_lay", "7.2": "paper_lay"}
    lever = {"2.4": 18.0, "2.7": 6.0, "3.0": -24.0, "3.25": -24.0, "3.5": -22.0, "3.9": -2.0, "4.3": 18.0}
    garb = {"skin": "town_skin", "cloth": "tunic_ochre", "cloth2": "tunic_indigo", "cap": "linen", "apron": "ink", "hem": 0.7, "flare": 0.14}

    def tool(B, obj, t, fig):
        hn, hf = fig["hands"]["near"], fig["hands"]["far"]
        if 0.9 <= t < 1.7 or 5.0 <= t < 7.3:   # a sheet in both hands
            a, b = (hn, hf) if hn.x < hf.x else (hf, hn)
            B.box("props", obj, "paper", a.x - 0.04, b.x + 0.18, -0.1, 0.1, min(a.z, b.z) - 0.02, min(a.z, b.z) + 0.34 if t >= 5.8 else min(a.z, b.z) + 0.01)
    return {"name": "orrin", "keys": keys, "samples": samples, "events": events, "garb": garb, "tool": tool, "loop_s": 8.4, "lever": lever}


def hesper_cycle():
    """Hesper kneeling on the trestle beam under the deck: lifts the mallet (prep), strikes the plank (contact, held a
    beat), recovers, and every other blow tilts her head to listen to the ring of the wood."""
    kneel = {"px": 0.0, "pz": 0.5, "feet": (-0.05, 0.14), "kneel": True, "lean": 0.35, "head": -0.1, "arm_n": (1.4, 0.6), "arm_f": (0.9, 0.5)}
    keys = [
        (0.0, kneel),
        (0.45, {**kneel, "lean": 0.18, "head": -0.25, "arm_n": (2.75, 0.55), "arm_f": (1.0, 0.45)}),    # mallet up, behind the head
        (0.62, {**kneel, "lean": 0.5, "head": -0.05, "arm_n": (1.25, 0.25), "arm_f": (0.95, 0.5)}),     # strike: contact
        (0.8, {**kneel, "lean": 0.48, "head": -0.05, "arm_n": (1.35, 0.3), "arm_f": (0.95, 0.5)}),      # rebound
        (1.3, {**kneel, "lean": 0.4, "head": 0.25, "arm_n": (1.5, 0.6), "arm_f": (0.9, 0.5)}),          # listens
        (2.2, kneel),
    ]
    samples = [0.0, 0.2, 0.35, 0.45, 0.55, 0.62, 0.7, 0.8, 1.0, 1.3, 1.7]
    events = {"0.62": "mallet"}
    garb = {"skin": "town_skin", "cloth": "tunic_red", "cloth2": "timber_dark", "wrap": "linen_ochre", "hem": 0.95, "flare": 0.16}

    def tool(B, obj, t, fig):
        h = fig["hands"]["near"]
        s_ang, e_ang = keyed(keys, t)["arm_n"]
        a = s_ang + e_ang
        d = Vector((math.sin(a), 0, -math.cos(a)))
        perp = Vector((d.z, 0, -d.x))
        head = h + d * 0.06 - perp * 0.24
        B.cyl("props", obj, "timber", h - perp * 0.03, head, 0.017, seg=6)
        B.box("props", obj, "timber_dark", head.x - 0.06, head.x + 0.06, -0.06, 0.06, head.z - 0.09, head.z + 0.09)
    return {"name": "hesper", "keys": keys, "samples": samples, "events": events, "garb": garb, "tool": tool, "loop_s": 2.2}


def joiner_cycle():
    """A joiner on Kārgāh Row planing a board on trestles: lean into the push (shaving curls), draw back, and every few
    strokes stop to sight along the edge."""
    stand = {"px": 0.0, "pz": 0.86, "feet": (-0.3, 0.2), "lean": 0.35, "head": 0.35, "arm_n": (1.05, 0.55), "arm_f": (0.95, 0.6)}
    keys = [
        (0.0, stand),
        (0.6, {**stand, "px": 0.16, "lean": 0.55, "pz": 0.82, "arm_n": (1.45, 0.15), "arm_f": (1.35, 0.2)}),   # push
        (1.1, stand),                                                                                            # draw back
        (1.7, {**stand, "px": 0.16, "lean": 0.55, "pz": 0.82, "arm_n": (1.45, 0.15), "arm_f": (1.35, 0.2)}),
        (2.2, stand),
        (3.0, {**stand, "px": -0.05, "lean": 0.72, "pz": 0.8, "head": 0.9, "arm_n": (0.6, 0.3), "arm_f": (0.4, 0.3)}),   # sights along the edge
        (3.9, {**stand, "px": -0.05, "lean": 0.72, "pz": 0.8, "head": 0.85, "arm_n": (0.6, 0.3), "arm_f": (0.4, 0.3)}),
        (4.5, stand),
    ]
    samples = [0.0, 0.2, 0.4, 0.6, 0.85, 1.1, 1.3, 1.5, 1.7, 1.95, 2.2, 2.6, 3.0, 3.9, 4.2]
    events = {"0.4": "plane", "1.5": "plane"}
    garb = {"skin": "town_skin", "cloth": "tunic_indigo", "cloth2": "timber_dark", "cap": "linen_ochre", "apron": "cat_dark", "hem": 0.65, "flare": 0.15}

    def tool(B, obj, t, fig):
        h = (fig["hands"]["near"] + fig["hands"]["far"]) / 2
        B.box("props", obj, "timber_dark", h.x - 0.1, h.x + 0.12, -0.05, 0.05, h.z - 0.07, h.z + 0.0)   # the plane
    return {"name": "joiner", "keys": keys, "samples": samples, "events": events, "garb": garb, "tool": tool, "loop_s": 4.5}


def drafter_cycle():
    """In the Drafting Tower's window: a drafter turns a large sheet, smooths it flat, pins a corner, and studies it a
    long while. The quietest work on the route."""
    sit = {"px": 0.0, "pz": 0.88, "feet": (-0.1, 0.1), "lean": 0.25, "head": 0.4, "arm_n": (1.0, 0.7), "arm_f": (0.9, 0.75)}
    keys = [
        (0.0, sit),
        (1.2, {**sit, "lean": 0.1, "head": 0.0, "arm_n": (1.8, 0.4), "arm_f": (1.7, 0.45)}),   # lifts the sheet's edge
        (2.2, {**sit, "lean": 0.35, "head": 0.45, "arm_n": (1.15, 0.2), "arm_f": (1.05, 0.25)}),  # lays it over
        (3.0, {**sit, "lean": 0.4, "head": 0.5, "arm_n": (1.0, 0.1), "arm_f": (1.3, 0.3)}),       # smooths it flat
        (3.6, {**sit, "lean": 0.42, "head": 0.55, "arm_n": (1.2, 0.05), "arm_f": (0.9, 0.6)}),    # pins a corner
        (5.5, sit),
    ]
    samples = [0.0, 0.6, 1.2, 1.7, 2.2, 2.6, 3.0, 3.6, 4.5]
    events = {"2.2": "paper_lay"}
    garb = {"skin": "town_skin", "cloth": "linen", "cloth2": "tunic_indigo", "wrap": "tunic_teal", "hem": 1.1, "flare": 0.14}

    def tool(B, obj, t, fig):
        if 0.9 <= t < 2.4:
            a, b = fig["hands"]["near"], fig["hands"]["far"]
            B.box("props", obj, "paper", min(a.x, b.x) - 0.1, max(a.x, b.x) + 0.2, -0.12, 0.12, min(a.z, b.z) - 0.25, min(a.z, b.z) + 0.02)
    return {"name": "drafter", "keys": keys, "samples": samples, "events": events, "garb": garb, "tool": tool, "loop_s": 5.5}


CYCLES = [dyer_cycle, orrin_cycle, hesper_cycle, joiner_cycle, drafter_cycle]


def sets(B):
    """The static pieces each piece of work needs, rendered once: the dyer's vat (dark dye), the joiner's trestles and board,
    Orrin's two stacks of paper (blank to his left, printed to his right). Origins match their workers'."""
    o = "prop_w_dyer_vat"
    B.cyl("props", o, "timber_dark", (0.55, 0, 0.0), (0.55, 0, 0.62), 0.3, 0.33, seg=18)
    B.cyl("props", o, "iron", (0.55, 0, 0.52), (0.55, 0, 0.56), 0.34, seg=18)
    B.cyl("props", o, "iron", (0.55, 0, 0.14), (0.55, 0, 0.18), 0.31, seg=18)
    B.cyl("props", o, "indigo_shutter", (0.55, 0, 0.58), (0.55, 0, 0.62), 0.29, seg=18)   # the dye
    B.box("props", o, "linen_ochre", -0.62, -0.28, -0.2, 0.2, 0.0, 0.32)                   # the basket of cloth
    o = "prop_w_dyer_line"                                                                 # two poles and the drying line
    for px in (-0.9, 2.3):
        B.box("props", o, "timber_dark", px - 0.04, px + 0.04, -0.04, 0.04, 0.0, 2.05)
    B.cyl("props", o, "rope", (-0.9, 0, 2.0), (2.3, 0, 2.0), 0.012, seg=6)
    # the dyed lengths she has already hung: each its own prop (pivot at its peg) so each swings with its own weight
    for k, (mat, w, h) in enumerate((("vellum_red", 0.34, 0.95), ("teal_tile", 0.3, 0.8), ("linen_ochre", 0.38, 1.05), ("indigo_shutter", 0.28, 0.75))):
        o = f"prop_w_cloth_{k}"
        B.box("props", o, mat, -w / 2, w / 2, -0.015, 0.015, -h, 0.0)
        B.box("props", o, mat, -w / 2 + 0.03, -w / 2 + 0.06, -0.03, 0.0, -h + 0.05, -0.02)    # a fold
        B.box("props", o, "timber", -0.02, 0.02, -0.03, 0.03, -0.06, 0.04)                   # the peg
    o = "prop_w_joiner_bench"
    for tx in (0.15, 1.45):
        B.box("props", o, "timber_dark", tx - 0.04, tx + 0.04, -0.25, -0.18, 0.0, 0.78)
        B.box("props", o, "timber_dark", tx - 0.04, tx + 0.04, 0.18, 0.25, 0.0, 0.78)
        B.box("props", o, "timber", tx - 0.07, tx + 0.07, -0.28, 0.28, 0.74, 0.8)
    B.box("props", o, "timber", 0.0, 1.7, -0.12, 0.12, 0.8, 0.86)                          # the board
    for k in range(5):                                                                     # shavings on the ground
        B.box("props", o, "linen_ochre", 0.3 + k * 0.23, 0.38 + k * 0.23, -0.3, -0.2, 0.0, 0.03, rot=0.4 * k)
    o = "prop_w_orrin_stacks"
    B.box("props", o, "timber", -0.62, -0.18, -0.2, 0.2, 0.0, 0.72)
    B.box("props", o, "paper", -0.58, -0.22, -0.16, 0.16, 0.72, 0.86)
    B.box("props", o, "timber", 0.85, 1.25, -0.2, 0.2, 0.0, 0.72)
    B.box("props", o, "paper", 0.88, 1.22, -0.16, 0.16, 0.72, 0.8)
    B.box("props", o, "ink", 0.92, 1.18, -0.17, -0.16, 0.74, 0.79)


def ends(B):
    """The two ends of the route, as built things whose faces are the collision planes (OB-07, OB-08): the props' x = 0
    is the face. West: the town wall with its postern shut this early. East: the next terrace's retaining wall, not yet
    climbable: empty brackets and a chalked doorway where the stair will go (room to grow, like Kārgāh Row)."""
    # west: face at x 0, wall runs back to x -2.8; rests on the market terrace (z 0)
    o = "prop_end_west"
    B.box("props", o, "stone", -2.8, 0.0, -0.45, 2.2, 0.0, 5.2)
    for z in (1.2, 2.4, 3.6, 4.8):                                  # coursing lines
        B.box("props", o, "stone_dark", -2.8, 0.02, -0.47, -0.45, z, z + 0.05)
    B.box("props", o, "stone_dark", -2.95, 0.12, -0.55, 2.3, 5.2, 5.45)      # coping
    B.box("props", o, "timber_dark", -2.1, -0.7, -0.5, -0.46, 0.0, 2.05)     # the postern, shut
    for k in range(4):
        B.box("props", o, "iron", -2.1, -0.7, -0.52, -0.5, 0.3 + k * 0.5, 0.36 + k * 0.5)
    B.box("props", o, "stone_dark", -2.25, -0.55, -0.52, -0.46, 2.05, 2.3)   # lintel
    B.box("props", o, "iron", -0.35, -0.29, -0.6, -0.45, 2.6, 2.66)          # lamp bracket
    B.box("props", o, "vellum", -0.5, -0.18, -0.75, -0.6, 2.1, 2.52)
    B.box("props", o, "stone_dark", -0.08, 0.0, -0.47, 2.2, 0.0, 5.2)       # the face's quoin, so the edge reads
    # east: face at x 0, wall runs on to x 2.4; rests on the Pillar terrace
    o = "prop_end_east"
    B.box("props", o, "ochre_plaster", 0.0, 2.4, -0.45, 2.4, 0.0, 4.4)
    B.box("props", o, "stone_dark", 0.0, 0.1, -0.47, 2.4, 0.0, 4.4)          # quoin at the face
    B.box("props", o, "stone_dark", -0.12, 2.5, -0.55, 2.5, 4.4, 4.62)       # coping
    for k in range(3):                                                         # empty brackets, waiting for a stair
        B.box("props", o, "iron", 0.35 + k * 0.6, 0.41 + k * 0.6, -0.6, -0.45, 1.2 + k * 0.8, 1.26 + k * 0.8)
        B.box("props", o, "iron", 0.35 + k * 0.6, 0.62 + k * 0.6, -0.6, -0.55, 1.2 + k * 0.8, 1.26 + k * 0.8)
    for (x0, x1, z0, z1) in ((0.9, 0.93, 0.02, 2.2), (1.9, 1.93, 0.02, 2.2), (0.9, 1.93, 2.18, 2.21)):   # chalked doorway
        B.box("props", o, "chalk", x0, x1, -0.48, -0.46, z0, z1)
    B.box("props", o, "iron", 0.12, 0.18, -0.6, -0.45, 2.9, 2.96)            # lamp bracket
    B.box("props", o, "vellum", 0.0, 0.32, -0.75, -0.6, 2.4, 2.82)


def build(B):
    """Add every worker drawing to the props collection and write art/spec/world/workers.json."""
    spec = {}
    for make in CYCLES:
        c = make()
        drawings = []
        # twice the drawings: an eased in-between at the midpoint of every sampled interval (the keyed contacts stay
        # on their own drawings, so the sounds and the press lever land exactly where they did)
        base = list(c["samples"]) + [c["loop_s"]]
        c["samples"] = sorted(set(round(x, 3) for x in c["samples"]) | {round((a + b) / 2, 3) for a, b in zip(base, base[1:])})
        for i, t in enumerate(c["samples"]):
            obj = f"prop_w_{c['name']}_{i:02d}"
            pose = keyed(c["keys"], t)
            fig = figure(B, obj, pose, c["garb"])
            c["tool"](B, obj, t, fig)
            nxt = c["samples"][i + 1] if i + 1 < len(c["samples"]) else c["loop_s"]
            d = {"prop": obj, "t": t, "hold": round(nxt - t, 3)}
            ev = c["events"].get(f"{t:g}") or c["events"].get(str(t))
            if ev:
                d["sound"] = ev
            if c.get("lever") and (f"{t:g}" in c["lever"]):
                d["lever"] = c["lever"][f"{t:g}"]; d["has_lever"] = True
            drawings.append(d)
        spec[c["name"]] = {"loop_s": c["loop_s"], "drawings": drawings}
    sets(B)
    ends(B)
    out = ROOT / "art/spec/world/workers.json"
    out.write_text(json.dumps({"workers": [{"name": k, **v} for k, v in spec.items()]}, indent=1))
    print("workers:", {k: len(v["drawings"]) for k, v in spec.items()}, flush=True)
    return spec
