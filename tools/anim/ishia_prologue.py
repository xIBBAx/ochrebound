"""Ishia for the illustrated prologue (tableau 3, "the two"): reading the margin of the Unfinished Atlas, the book held
up at her chest, head bowed over it, weight on her toes (STORY.md: she still talks to the margins of books)."""
import ishia_moves as base
from ishia_moves import FACING, BODY, merge  # noqa: F401  (render_frames reads FACING; dump tools read BODY)

READ = merge(base.IDLE_BASE, {
    "spine": [4, 0, 0], "chest": [6, 0, 2], "neck": [14, 0, 0], "head": [22, 0, 4],
    "upper_arm_L": [-38, 22, 8], "forearm_L": [-100, 0, 0], "hand_L": [-18, 0, 0], "grip_L": "pinch",
    "upper_arm_R": [-34, -22, -8], "forearm_R": [-104, 0, 0], "hand_R": [-14, 0, 0], "grip_R": "pinch",
})
ANIMS = {"pro_read": {"length": 1, "loop": False, "keys": [{"t": 0, "pose": READ}], "samples": [0.0], "holds": [1], "pony_lift": 2.0}}
