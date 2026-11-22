"""Kai for the illustrated prologue (tableau 3, "the two"): standing at the parapet in his father's cut-down coat,
looking out toward the Copyhouse on the far cliff, one hand on his satchel strap (STORY.md: he maps before he walks)."""
import kai_moves as base
from kai_moves import FACING, BODY, compose  # noqa: F401

WATCH = compose({**base.KAI_IDLE, "chest": [-4, 0, 0], "neck": [-4, 0, 0], "head": [-10, 0, -4],
                 "upper_arm_R": [-30, -22, -12], "forearm_R": [-118, 0, 10], "hand_R": [-6, 0, 0], "grip_R": "grip"})
ANIMS = {"pro_watch": {"length": 1, "loop": False, "keys": [{"t": 0, "pose": WATCH}], "samples": [0.0], "holds": [1], "pony_lift": 2.0}}
