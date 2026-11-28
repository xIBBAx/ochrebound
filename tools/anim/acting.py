"""Ishia's and Kai's stroll, idles, sibling beats and reactions (owner overhaul, 26 Nov 2026).

Orders: never run; a calm, weighty, confident walk with an eased start and a settled stop; no hand held up; relaxed
hanging arms that swing against the legs (Kai's near hand in his coat pocket); varied idles and sibling chemistry;
in-character reactions when the giants or Orom-Bael laugh; heads that turn toward the world.

Real motion, measured (tools/anim/mocap/bvh_study.py on the Bandai Namco Research Motion Dataset walks, normal and
"masculinity", 80 cm legs): upper arms swing about +-23 deg around hanging straight, lagging the opposite thigh by
~0.05 cycle; elbows bend 0-45 deg (mean 13-24), most on the forward swing; wrists ride at hip height; the shoulder line
counter-rotates ~+-10 deg against the pelvis, which yaws ~+-7-10 deg; the pelvis bobs ~4 cm; head and trunk upright.

Speed. Physics is shared (MovementTuning). Ishia's legs are 0.55 m and Kai's 0.63 m (rig_dims), so the same
dynamics as an adult stroll (Froude v^2/gL ~0.3) is ~1.3 m/s here: the body-scaled equivalent of a ~1.55 m/s adult
walk. Faster forces either a scamper (the old 1.25 m/s walk turned over at 187 steps a minute) or lunging strides.
Owner, 26 Nov ~05:40: "~1.5-1.85 m/s": 1.5 m/s (Froude 0.42 Ishia, 0.36 Kai: still a walk, brisker), with the cycles
a little quicker so the steps do not lunge. Ishia: 0.76 s cycles (158 steps/min, 0.57 m steps); Kai: 0.82 s (146/min,
0.62 m), longer and calmer.

Every travelling drawing keeps its planted foot moving backward at exactly ground speed (locomotion.Gait for the
loop; the same rule written out for the first step and the stopping step), so nothing skates. Clips that do not
travel keep both feet still. Gestures start and end on the idle drawing, so the game can cut into and out of them.
"""
import math

import locomotion as L
from timeline import Timeline

SPEED = 1.5          # m/s on screen, both children (owner, 26 Nov ~05:40: "~1.5-1.85 m/s"; MovementTuning.RunSpeed = this)
T_OFF = 7.2          # stance share 0.6 of the cycle (12 units)


def add(pose, **deltas):
    """A copy of pose with rotations added channel by channel (hips: {"loc": [...], "rot": [...]})."""
    p = {k: (dict(v) if isinstance(v, dict) else (list(v) if isinstance(v, list) else v)) for k, v in pose.items()}
    for k, d in deltas.items():
        if k == "hips":
            h = p.setdefault("hips", {"loc": [0, 0, 0], "rot": [0, 0, 0]})
            for part in ("loc", "rot"):
                if part in d:
                    base = list(h.get(part, [0, 0, 0]))
                    h[part] = [base[i] + d[part][i] for i in range(3)]
        elif isinstance(d, (list, tuple)) and len(d) == 3 and not isinstance(p.get(k), dict):
            base = p.get(k, [0, 0, 0]) if isinstance(p.get(k), list) else [0, 0, 0]
            p[k] = [base[i] + d[i] for i in range(3)]
        else:
            p[k] = d
    return p


def setp(pose, **vals):
    """A copy of pose with whole channels replaced."""
    p = dict(pose)
    p.update(vals)
    return p


GAZE = {
    # chin lifts, eyes up ahead: a ship, a chimney, a giant over the street
    "up": {"chest": [-2, 0, 0], "neck": [-8, 0, 0], "head": [-15, 0, 0]},
    # the head turns into the scene (away from the camera) and a little up: workshops, the aqueduct, the ridge
    "look": {"chest": [0, 0, 4], "neck": [-3, 0, 12], "head": [-7, 0, 21]},
}


def gaze(pose, kind, k=1.0):
    if not kind:
        return pose
    return add(pose, **{b: [v * k for v in d] for b, d in GAZE[kind].items()})


# ------------------------------------------------------------------------------------------------ the stroll
def stroll_pose(t, who, gaze_kind=None, gk=1.0):
    """Body (not feet) at cycle time t (12 units; right heel strikes at 0, left at 6)."""
    ph = t / L.LENGTH * 2 * math.pi
    tw = 7.0 * math.cos(ph)                        # pelvis yaw: the forward leg's hip leads
    bob = 0.013 if who == "ishia" else 0.012
    # (27 Nov 2026, owner: "check how normally people walk"): no standing crouch under the walk. The hips ride at full
    # height at mid-stance and are lowest just after each heel strike, bob 2.6 cm peak to peak (the measured adult walk's
    # 3.7 cm, scaled to her 0.55 m legs); the 2 cm crouch plus a stride longer than her leg had made fix_reach drop her
    # ~8 cm at every double support, a lunging bounce no person walks with
    pose = {
        "hips": {"loc": [0.011 * math.sin(ph), 0, -bob - bob * math.cos(2 * ph - 0.6)],
                 "rot": [3.0, 2.6 * math.sin(ph), tw]},
        "spine": [1, 0, -0.5 * tw], "chest": [-2.5, 0, -0.9 * tw],                # shoulders counter the pelvis ~10 deg
        "neck": [-2, 0, 0.25 * tw], "head": [1.0, 0, 0.35 * tw],                  # the head stays on the line of travel
        "fingers_L": 0.20, "fingers_R": 0.20, "thumb_L": 0.15, "thumb_R": 0.15,           # hands relaxed, never fists
        "knee_L": [0.02, -0.1, 0], "knee_R": [-0.02, -0.1, 0],
    }
    lag = 0.30                                      # the arms trail the legs ~0.05 cycle
    A = 18.0 if who == "ishia" else 17.0           # Bandai walk_normal: upper arm -30..+23 deg, a loose pendulum
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        c = math.cos(ph - lag) * sgn                # +1: this arm at its most forward
        pose[f"upper_arm_{side}"] = [-A * c - 1.0, 35 * sgn, 3 * sgn]
        # the elbow only softens on the forward swing (measured 1-36 deg, mean 16): a forearm held bent read as a fist
        # punched forward at the waist
        pose[f"forearm_{side}"] = [-(6.0 + 16.0 * max(0.0, math.cos(ph - 0.55) * sgn) ** 1.3), 0, 0]
        pose[f"hand_{side}"] = [-3.0 - 5.0 * math.cos(ph - 1.25) * sgn, 0, 0]   # the wrist trails (relaxed, drooping)
    if who == "kai":
        # his near hand rides in the coat pocket; the shoulder still breathes with the walk
        pose["upper_arm_R"] = [4.0 + 1.5 * math.cos(ph), -44, -6]
        pose["forearm_R"] = [-30, 0, 10]
        pose["hand_R"] = [-10, 0, -4]
        pose["fingers_R"] = 0.55
        pose["thumb_R"] = 0.4
        pose["chest"] = [-3.0, 0, -0.8 * tw]
    return gaze(pose, gaze_kind, gk)


def stroll_swing(contact_y, k=1.0):
    """Swing-foot keys (t, y, z, rot) between toe-off (7.2) and the next heel strike (12); the trailing positions were
    authored for a 0.57 m step and scale with the step (k = step / 0.57)."""
    return [(8.2, 0.33 * k, 0.075, 30), (9.4, 0.12 * k, 0.105, 14), (10.6, contact_y + 0.13 * k, 0.08, 0), (11.4, contact_y + 0.03, 0.03, -10)]


def gait(body, who, cycle_s, contact_y):
    k = SPEED * cycle_s / 2.0 / 0.57
    return L.Gait(body, SPEED, cycle_s, FACING, contact_y, T_OFF, stroll_swing(contact_y, k),
                  strike=-20.0, toe_off=34.0, t_flat=1.2, t_roll=4.4)    # heel first, toes up ~20 deg (people land 15-25)


def stroll(body, who, g, drawings, gaze_kind=None, gk=1.0):
    keys = [{"t": float(i), "pose": stroll_pose(float(i), who, gaze_kind, gk)} for i in range(12)]
    return {"length": 12, "loop": True, "keys": keys, "drawings": drawings, "foot_fn": g.feet, "speed": SPEED,
            "stride_m": g.stride_m, "cycle_s": g.cycle_s, "index": "distance", "pony_lift": 3.0, "satchel_lean": 3.0}


# ------------------------------------------------------------------------------------------------ helpers for feet
def flat(y, x=0.0, toe_out=0.0):
    return {"loc": [x, y, 0.0], "rot": [0.0, 0.0, toe_out]}


def foot_y(spec):
    return spec["loc"][1]


def _sm(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3 - 2 * u)


def with_toe_out(spec, x, toe_out):
    out = {"loc": list(spec["loc"]), "rot": list(spec["rot"])}
    out["loc"][0] += x
    out["rot"][2] += toe_out
    return out


def swing_to(a, b, u, lift):
    """A foot in the air between two exact specs a and b (ankle loc + rot), lifted in an arc; ends on b exactly."""
    s = _sm(u)
    la, lb = a["loc"], b["loc"]
    loc = [la[k] + (lb[k] - la[k]) * s for k in range(3)]
    loc[2] += lift * math.sin(math.pi * min(1.0, max(0.0, u)))
    rot = [a["rot"][k] + (b["rot"][k] - a["rot"][k]) * s for k in range(3)]
    return {"loc": loc, "rot": rot}


def stance_shift(g, ts):
    """Ground shift (forward axis) of a stance foot's pivot at stance time ts of the walk (Gait._stance)."""
    return g.C + g.G * ts


# ------------------------------------------------------------------------------------------------ start / stop / settle
def _body(p):
    return {k: v for k, v in p.items() if not k.startswith(("foot_", "toe_"))}


def start_clip(body, who, g, idle, n=8):
    """The first step from standing, indexed by distance: weight onto the near foot, a lean into the step, the far foot
    swings through to the walk's left heel strike; planted feet move back at exactly ground speed. The last drawing
    hands over to the walk at t 6 with identical feet (the near foot's heel already peeling, the far heel striking)."""
    from ishia_moves import blend  # noqa: E402  (shared helper)
    f6, _ = g.feet(6.0)
    xR, xL = idle["foot_R"]["loc"][0], idle["foot_L"]["loc"][0]
    toR, toL = idle["foot_R"]["rot"][2], idle["foot_L"]["rot"][2]
    sR0, sL0 = foot_y(idle["foot_R"]), foot_y(idle["foot_L"])
    sR1 = stance_shift(g, 6.0)                       # the near foot's pivot shift at the hand-over
    d_axis = sR1 - sR0
    d0 = d_axis * math.sin(FACING)
    walk6 = Timeline([{"t": float(i), "pose": stroll_pose(float(i), who)} for i in range(12)], 12, loop=True).sample(6.0)
    keys = []
    for i in range(n + 1):
        u = i / n
        p = blend(_body(idle), _body(walk6), _sm(u))
        p = add(p, hips={"rot": [4.5 * math.sin(math.pi * min(1.0, u * 1.25)), 0, 0]})    # lean into the first step
        keys.append({"t": float(i), "pose": p, "ease": "linear"})
    roll_end = f6["foot_R"]["rot"][0]

    def feet(t):
        u = min(1.0, t / n)
        shift = d_axis * u
        k = 1.0 - _sm(u)                                                    # toe-out fades into the walk's straight feet
        if u > 0.5:                                                         # the stance heel peels toward the walk's roll
            fr = L.roll_about(body, body.ball, roll_end * ((u - 0.5) / 0.5) ** 1.35, sR0 + shift)
        else:
            fr = flat(sR0 + shift)
        fr = with_toe_out(fr, xR * k, toR * k)
        if u <= 0.18:                                                       # the far heel lifts before the foot leaves
            fl = with_toe_out(L.roll_about(body, body.ball, 22.0 * (u / 0.18), sL0 + shift), xL, toL)
            planted = ["R", "L_ball"]
        else:
            a = with_toe_out(L.roll_about(body, body.ball, 22.0, sL0 + 0.18 * d_axis), xL, toL)
            fl = swing_to(a, f6["foot_L"], (u - 0.18) / 0.82, 0.065)
            planted = ["R"] if u < 0.999 else ["R_ball", "L"]
        return {"foot_R": fr, "foot_L": fl, "toe_R": [0, 0, 0], "toe_L": [0, 0, 0]}, planted
    return {"length": n, "keys": keys, "drawings": n, "foot_fn": feet, "speed": SPEED, "stride_m": round(d0, 4),
            "cycle_s": d0 / SPEED, "index": "distance", "pony_lift": 2.0, "satchel_lean": 2.0}


def stop_clip(body, who, g, idle, pre, lead="R", n=7):
    """The stopping step, indexed by distance: from the walk's heel strike of the LEAD foot (t 0 for R, 6 for L), the
    lead foot takes the weight and moves back at ground speed to its standing place while the trailing foot finishes
    its push, swings up beside it and sets down flat. The game brakes so the body stops exactly at the end."""
    from ishia_moves import blend  # noqa: E402
    t0 = 0.0 if lead == "R" else 6.0
    trail = "L" if lead == "R" else "R"
    f0, _ = g.feet(t0)
    s_lead0 = stance_shift(g, 0.0)                    # heel strike
    s_lead1 = foot_y(idle[f"foot_{lead}"])
    s_tr0 = stance_shift(g, 6.0)                      # the trailing foot is at stance time 6 (heel peeling)
    d_axis = s_lead1 - s_lead0
    d0 = d_axis * math.sin(FACING)
    tl = Timeline([{"t": float(i), "pose": stroll_pose(float(i), who)} for i in range(12)], 12, loop=True)
    wp = tl.sample(t0)
    keys = []
    for i in range(n + 1):
        u = i / n
        keys.append({"t": float(i), "pose": blend(_body(wp), _body(pre), _sm(u)), "ease": "linear"})
    strike = f0[f"foot_{lead}"]["rot"][0]
    tr_rot0 = f0[f"foot_{trail}"]["rot"][0]
    x_lead, to_lead = idle[f"foot_{lead}"]["loc"][0], idle[f"foot_{lead}"]["rot"][2]
    end_tr = idle[f"foot_{trail}"]

    def feet(t):
        u = min(1.0, t / n)
        s = s_lead0 + d_axis * u
        k = _sm(u)
        ang = strike * max(0.0, 1 - u / 0.25)
        fl = L.roll_about(body, body.heel, ang, s) if ang < 0 else flat(s)
        fl = with_toe_out(fl, x_lead * k, to_lead * k)
        if u < 0.2:
            ft = L.roll_about(body, body.ball, tr_rot0 + (32.0 - tr_rot0) * (u / 0.2), s_tr0 + d_axis * u)
            planted = [lead, f"{trail}_ball"]
        else:
            a = L.roll_about(body, body.ball, 32.0, s_tr0 + d_axis * 0.2)
            ft = swing_to(a, end_tr, (u - 0.2) / 0.8, 0.045)
            planted = [lead] if u < 0.999 else [lead, trail]
        return {f"foot_{lead}": fl, f"foot_{trail}": ft, "toe_R": [0, 0, 0], "toe_L": [0, 0, 0]}, planted
    return {"length": n, "keys": keys, "drawings": n, "foot_fn": feet, "speed": SPEED, "stride_m": round(d0, 4),
            "cycle_s": d0 / SPEED, "index": "distance", "pony_lift": 1.0, "satchel_lean": -3.0}


def settle_clip(idle, pre):
    """The body comes to rest after the stopping step: knees take the weight, the arms swing past and back."""
    dip = add(idle, hips={"loc": [0, 0, -0.012], "rot": [1.5, 0, 0]}, chest=[1, 0, 0],
              upper_arm_L=[4, 0, 0], upper_arm_R=[4, 0, 0])
    back = add(idle, hips={"loc": [0, 0, 0.003], "rot": [-0.5, 0, 0]}, upper_arm_L=[-2, 0, 0], upper_arm_R=[-2, 0, 0])
    return {"length": 12, "keys": [{"t": 0, "pose": pre, "ease": "out"}, {"t": 4, "pose": dip, "ease": "smooth"},
                                   {"t": 8, "pose": back, "ease": "smooth"}, {"t": 12, "pose": idle}],
            "exposures": "twos", "pony_lift": 0.0, "satchel_lean": 0.0}


def turn_clip(idle):
    """Turning round, unhurried: the body pivots toward the camera on the planted feet (the game flips the drawing at the
    front-facing middle and plays these back out the other way). Six drawings, feet still."""
    keys = []
    for i, (f, yaw) in enumerate(((0, 0.0), (2, -10.0), (4, -26.0), (6, -44.0), (8, -58.0), (10, -66.0))):
        p = add(idle, hips={"loc": [0, 0, -0.006 * math.sin(math.pi * f / 10)]}, head=[-2.0 * math.sin(math.pi * f / 10), 0, -6 * (f / 10)])
        p = setp(p, yaw=yaw)
        keys.append({"t": f, "pose": p, "ease": "linear"})
    return {"length": 12, "keys": keys, "exposures": "twos", "pony_lift": 2.0, "satchel_lean": 0.0}


# ------------------------------------------------------------------------------------------------ gestures
def gesture(idle, beats, length, exposures="twos", **kw):
    """A gesture from the idle drawing and back: beats = [(frame, pose deltas dict or callable(idle)->pose, ease)]."""
    keys = [{"t": 0, "pose": idle, "ease": "smooth"}]
    for f, d, ease in beats:
        pose = d(idle) if callable(d) else add(idle, **d)
        keys.append({"t": f, "pose": pose, "ease": ease})
    keys.append({"t": length, "pose": idle})
    out = {"length": length, "keys": keys, "exposures": exposures, "pony_lift": 0.0, "satchel_lean": 0.0}
    out.update(kw)
    return out


def loop_idle(idle, breathe_in, sway, length=48):
    return {"length": length, "loop": True, "keys": [{"t": 0, "pose": idle}, {"t": 14, "pose": breathe_in},
                                                      {"t": 26, "pose": sway}, {"t": 38, "pose": breathe_in}],
            "exposures": "twos", "pony_lift": 0.0, "satchel_lean": 0.0}


FACING = math.radians(65.0)


# ------------------------------------------------------------------------------------------------ the stair, climbed
# The dye-makers' stair (28 Nov 2026; owner: "when Kai and Ishia go up the stairs their body position should change,
# showing going up"): a three-quarter-back step-up, climbed in place (the game raises the drawing at a steady rate, one
# tread per step: World.DepthClimbPath), so a planted foot stays on its tread while the body rises over it.
CLIMB_RISE = 0.16    # m: one riser, in the body's own scale (a domestic stair's 15-18 cm)
CLIMB_GO = 0.24      # m: the going (the next tread's nosing ahead of this one)
CLIMB_YAW = 75.0     # deg past the side view, away from the camera: 140 deg from the camera axis, back and right side


class ClimbGait:
    """Right foot plants on the next tread at t = 0 (one rise up, one going ahead of the hips) and, planted, falls down and
    back under the rising body until it pushes off at t_off; it then swings up over the nosing (toe lifted, knee bent no
    further than the garments allow) to the tread above. Left foot half a cycle later."""
    def __init__(self, body, rise=CLIMB_RISE, go=CLIMB_GO, t_off=6.8):
        self.b, self.rise, self.go, self.t_off = body, rise, go, t_off
        ahead, behind = -0.5 * go, 0.5 * go                      # negative y: ahead of the hips
        self.ahead, self.behind = ahead, behind
        # swing keys (t, y, z, foot pitch): toe-off, up past the nosing, over, down onto the tread
        self.swing = [(t_off, behind, 0.0, 18.0), (t_off + 1.4, behind * 0.4, rise * 0.55, 22.0),
                      (t_off + 2.8, ahead * 0.35, rise + 0.07, 6.0), (L.LENGTH - 0.9, ahead, rise + 0.02, -4.0),
                      (L.LENGTH, ahead, rise, 0.0)]

    def right(self, t):
        t = t % L.LENGTH
        if t <= self.t_off:
            u = t / self.t_off
            y = self.ahead + (self.behind - self.ahead) * u        # back under the body
            z = self.rise * (1.0 - u)                               # down as the body rises over it
            heel = 14.0 * max(0.0, (u - 0.7) / 0.3) ** 1.5          # the heel lifts into the push-off
            return {"loc": [0.0, y, z], "rot": [heel, 0.0, 0.0]}, -heel * 0.8, "R"
        S = self.swing
        i = max(j for j in range(len(S) - 1) if S[j][0] <= t)
        a, b = S[i], S[min(i + 1, len(S) - 1)]
        u = (t - a[0]) / max(1e-6, b[0] - a[0]); u = u * u * (3 - 2 * u)
        y, z, rot = (a[1] + (b[1] - a[1]) * u, a[2] + (b[2] - a[2]) * u, a[3] + (b[3] - a[3]) * u)
        return {"loc": [0.0, y, z], "rot": [rot, 0.0, 0.0]}, -max(0.0, 12.0 - (t - self.t_off) * 8.0), None

    def feet(self, t):
        fr, toer, pr = self.right(t)
        fl, toel, pl = self.right(t + L.LENGTH / 2)
        spec = {"foot_R": fr, "foot_L": fl, "toe_R": [toer, 0, 0], "toe_L": [toel, 0, 0]}
        planted = [p for p in (pr, pl.replace("R", "L") if pl else None) if p]
        return spec, planted


def climb_pose(t, who, back=True):
    """The body climbing: the walk's arms and counter-rotation, quieter; the trunk leaning a little into the stair; the
    hips riding lowest as each foot takes the weight. Turned three-quarters away (yaw)."""
    p = stroll_pose(t, who)
    ph = t / L.LENGTH * 2 * math.pi
    p = add(p, hips={"loc": [0, 0, -0.012 - 0.008 * math.cos(2 * ph)], "rot": [5.0, 0, 0]}, spine=[3, 0, 0], chest=[2, 0, 0],
            neck=[-3, 0, 0], head=[-2, 0, 0])
    for side in ("L", "R"):
        if f"upper_arm_{side}" in p and not (who == "kai" and side == "R"):
            ua = p[f"upper_arm_{side}"]; p[f"upper_arm_{side}"] = [ua[0] * 0.7, ua[1], ua[2]]
    if who == "kai" and back:
        # seen from behind, a far hand swinging at his side shows only as fingertips past the coat (ink slivers floating
        # beside it, 28 Nov 2026): on the stair he holds the scroll tube's strap at his chest instead, wholly behind him
        p["upper_arm_L"] = [-38.0 + 2.0 * math.cos(ph), 18, 12]
        p["forearm_L"] = [-112, 0, 0]
        p["hand_L"] = [-8, 0, 0]
        p["fingers_L"] = 0.6
        p["thumb_L"] = 0.45
    return setp(p, yaw=CLIMB_YAW)


# ------------------------------------------------------------------------------------------------ the High Parapet
# Owner, 28 Nov 2026: on the terrace "Ishia and Kai should face backwards": at rest they stand with their backs to us,
# looking out over the basin (three-quarters away, the climb's own angle, so the stair's last drawing and the terrace
# agree); only walking left or right turns them side-on (VistaOverlookZone plays turn_away there and back).
BACK_YAW = CLIMB_YAW


def _back(pose, who, k=1.0):
    """pose turned k of the way to the back view; Kai's far hand goes to the scroll tube's strap at his chest as it turns
    (seen from behind, a hand at his side shows only as fingertips past the coat: the climb's own fix)."""
    p = add(pose, head=[0, 0, 6.0 * k])
    if who == "kai":
        strap = {"upper_arm_L": [-38.0, 18, 12], "forearm_L": [-112, 0, 0], "hand_L": [-8, 0, 0]}
        for ch, v in strap.items():
            b = p.get(ch, [0, 0, 0]) if isinstance(p.get(ch), list) else [0, 0, 0]
            p[ch] = [b[i] + (v[i] - b[i]) * k for i in range(3)]
        for ch, v in (("fingers_L", 0.6), ("thumb_L", 0.45)):
            b = p.get(ch, 0.0) if isinstance(p.get(ch), (int, float)) else 0.0
            p[ch] = b + (v - b) * k
    return setp(p, yaw=BACK_YAW * k)


def turn_away(idle, who):
    """Turning from side-on to face away (the basin): six drawings, feet still, the body pivoting away from the camera."""
    keys = []
    for f, k in ((0, 0.0), (2, 0.14), (4, 0.35), (6, 0.59), (8, 0.81), (10, 1.0)):
        p = add(idle, hips={"loc": [0, 0, -0.006 * math.sin(math.pi * f / 10)]})
        keys.append({"t": f, "pose": _back(p, who, k), "ease": "linear"})
    return {"length": 12, "keys": keys, "exposures": "twos", "pony_lift": 2.0, "satchel_lean": 0.0}


def back_idle(idle, breathe_in, sway, who, length=48):
    """Standing with the back to the camera, looking out over the basin, breathing: turn_away's last drawing, alive."""
    out = loop_idle(_back(idle, who), _back(breathe_in, who), _back(sway, who), length)
    out["pony_lift"] = 2.0
    return out


def climb(body, who, drawings=16):
    g = ClimbGait(body)
    keys = [{"t": float(i), "pose": climb_pose(float(i), who)} for i in range(12)]
    return {"length": 12, "loop": True, "keys": keys, "drawings": drawings, "foot_fn": g.feet, "speed": 0.0,
            "stride_m": 2 * CLIMB_GO, "cycle_s": 0.56, "index": "time", "pony_lift": 2.0, "satchel_lean": 2.0}


def climb_down(body, who, drawings=16):
    """Coming down the same stair facing the street, three-quarters toward the camera: the climb's gait played backwards
    (each foot reaches down to the tread below, takes the weight, the body settles over it)."""
    g = ClimbGait(body)
    feet = lambda t: g.feet(L.LENGTH - t)
    keys = []
    for i in range(12):
        p = climb_pose(float(i), who, back=False)
        p = add(p, hips={"rot": [-8.0, 0, 0]}, spine=[-3, 0, 0], chest=[-2, 0, 0], neck=[4, 0, 0], head=[5, 0, 0])   # upright, eyes down the steps
        keys.append({"t": float(i), "pose": setp(p, yaw=-60.0)})
    return {"length": 12, "loop": True, "keys": keys, "drawings": drawings, "foot_fn": feet, "speed": 0.0,
            "stride_m": 2 * CLIMB_GO, "cycle_s": 0.56, "index": "time", "pony_lift": 2.0, "satchel_lean": 2.0}
