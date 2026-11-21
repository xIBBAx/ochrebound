"""Gait builder shared by both protagonists: ground-locked feet for every travelling cycle.

Why this exists. The game moves the body continuously at 60+ Hz and picks drawings by the distance the body
has travelled (CharacterAnimationDriver), so a cycle's planted foot must move backward at exactly ground
speed in every drawing, including in-betweens sampled at fractional times. Interpolating per-frame foot keys
with a spline does not guarantee that, so stance is analytic here:

  * heel strike: the foot rotates down about the HEEL, which is planted;
  * flat: the whole foot is planted;
  * roll: the heel lifts about the BALL, which is planted.

Each planted point moves backward by G metres (along the character's forward axis) per timeline unit, which
on screen is exactly the body's ground speed. Swing is a Hermite spline through authored keys that starts and
ends with the stance foot's own position and velocity, so lift-off and touch-down have no pops.

Conventions (tools/blender/poser.py): forward is -y, z up, metres; foot "rot" +x points the toes down.
A cycle is LENGTH timeline units long (12); `cycle_s` says how many seconds that is at full speed.
"""
import math

LENGTH = 12.0


class Body:
    """Rest positions of one rig's left foot (armature space), read from art/build/<id>/maquette/rig_dims.json."""
    def __init__(self, dims):
        self.ankle = tuple(dims["ankle_L"])
        self.ball = tuple(dims["ball_L"])
        self.heel = tuple(dims["heel_L"])


def roll_about(body, pivot, angle_deg, shift_y, shift_z=0.0):
    """Ankle offset/rotation for a foot turned by `angle_deg` about a rest-space pivot (heel or ball) whose
    ground position has moved by (shift_y, shift_z). angle 0 = flat foot moved by the shift."""
    a = math.radians(angle_deg)
    ax, ay, az = body.ankle
    dy0, dz0 = ay - pivot[1], az - pivot[2]
    dy = dy0 * math.cos(a) - dz0 * math.sin(a)
    dz = dy0 * math.sin(a) + dz0 * math.cos(a)
    return {"loc": [0.0, pivot[1] + shift_y + dy - ay, pivot[2] + shift_z + dz - az], "rot": [angle_deg, 0.0, 0.0]}


def _smooth(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3 - 2 * u)


class Gait:
    """One travelling cycle. Right foot: contact at t = 0, toe-off at `t_off`; left foot is half a cycle later.

    speed (m/s on screen), cycle_s (s per cycle), facing (radians from the camera axis), contact_y (ankle
    offset at heel strike, negative = ahead of the hips), strike/toe_off (degrees), swing keys
    [(t, y, z, rot), ...] strictly between t_off and LENGTH.
    """
    def __init__(self, body, speed, cycle_s, facing, contact_y, t_off, swing, strike=-8.0, toe_off=40.0,
                 t_flat=0.45, t_roll=None, toe_bend=0.85):
        self.b = body
        self.speed, self.cycle_s = speed, cycle_s
        self.G = speed * cycle_s / LENGTH / math.sin(facing)   # metres along the forward axis per unit
        self.C = contact_y
        self.t_off = t_off
        self.t_flat = t_flat
        self.t_roll = t_roll if t_roll is not None else t_off * 0.52
        self.strike, self.toe_off_deg = strike, toe_off
        self.toe_bend = toe_bend
        # swing spline: stance end, authored keys, next contact
        pts = [(t_off - 0.35, *self._stance_tuple(t_off - 0.35)), (t_off, *self._stance_tuple(t_off))]
        pts += [tuple(k) for k in swing]
        pts += [(LENGTH, *self._stance_tuple(0.0)), (LENGTH + 0.35, *self._stance_tuple(0.35))]   # next contact
        self.pts = pts

    @property
    def stride_m(self):
        """Screen distance the body travels per cycle."""
        return self.speed * self.cycle_s

    def _stance(self, t):
        """Right foot spec while planted (0 <= t <= t_off), plus the toe bend."""
        b = self.b
        sy = self.C + self.G * t
        if t < self.t_flat:
            ang = self.strike * (1.0 - _smooth(t / self.t_flat))
            return roll_about(b, b.heel, ang, sy), 0.0
        if t < self.t_roll:
            return roll_about(b, b.heel, 0.0, sy), 0.0
        u = (t - self.t_roll) / max(1e-6, self.t_off - self.t_roll)
        ang = self.toe_off_deg * (min(1.0, u) ** 1.35)
        return roll_about(b, b.ball, ang, sy), -ang * self.toe_bend

    def _stance_tuple(self, t):
        f, _ = self._stance(t)
        return f["loc"][1], f["loc"][2], f["rot"][0]

    def _swing(self, t):
        P = self.pts
        i = max(j for j in range(len(P) - 1) if P[j][0] <= t)
        i = min(i, len(P) - 2)
        t0, t1 = P[i][0], P[i + 1][0]
        u = (t - t0) / (t1 - t0)
        out = []
        for c in (1, 2, 3):
            p0, p1 = P[i][c], P[i + 1][c]
            m0 = (P[i + 1][c] - P[i - 1][c]) / (P[i + 1][0] - P[i - 1][0]) * (t1 - t0) if i > 0 else (p1 - p0)
            m1 = (P[i + 2][c] - P[i][c]) / (P[i + 2][0] - P[i][0]) * (t1 - t0) if i + 2 < len(P) else (p1 - p0)
            h00, h10 = 2 * u ** 3 - 3 * u ** 2 + 1, u ** 3 - 2 * u ** 2 + u
            h01, h11 = -2 * u ** 3 + 3 * u ** 2, u ** 3 - u ** 2
            out.append(h00 * p0 + h10 * m0 + h01 * p1 + h11 * m1)
        return out

    def right(self, t):
        """(foot spec, toe rotation degrees, planted label or None) for the right foot at cycle time t."""
        t = t % LENGTH
        if t <= self.t_off:
            f, toe = self._stance(t)
            label = "R_ball" if t >= self.t_roll else "R"
            return f, toe, label
        y, z, rot = self._swing(t)
        # the toe relaxes from its bend over the first unit of swing
        toe = -self.toe_off_deg * self.toe_bend * max(0.0, 1.0 - (t - self.t_off) / 1.0)
        return {"loc": [0.0, y, z], "rot": [rot, 0.0, 0.0]}, toe, None

    def feet(self, t):
        """Pose keys for both feet at cycle time t, plus which contact points are planted."""
        fr, toer, pr = self.right(t)
        fl, toel, pl = self.right(t + LENGTH / 2)
        spec = {"foot_R": fr, "foot_L": fl, "toe_R": [toer, 0, 0], "toe_L": [toel, 0, 0]}
        planted = [p for p in (pr, pl.replace("R", "L") if pl else None) if p]
        return spec, planted
