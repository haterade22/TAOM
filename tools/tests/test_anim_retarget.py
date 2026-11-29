#!/usr/bin/env python3
"""Contract tests for tools/anim_retarget.py: a result, posed the way Blender poses a rig, must put the
rig's bones where the game puts its own.

Run:  python -m unittest tools.tests.test_anim_retarget
"""
import math
import os
import sys
import unittest

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import anim_retarget as ar  # noqa: E402
import tpac_anim as ta  # noqa: E402


def rotation(axis, degrees):
    axis = np.asarray(axis, float) / np.linalg.norm(axis)
    a = math.radians(degrees)
    k = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
    return np.eye(3) + math.sin(a) * k + (1 - math.cos(a)) * (k @ k)


def random_rotations(rng, count, degrees):
    return np.stack([rotation(rng.normal(size=3), rng.uniform(-degrees, degrees)) for _ in range(count)])


NAMES = ["pelvis", "spine", "l_arm", "l_hand", "r_arm", "r_hand", "l_leg", "l_foot", "r_leg", "r_foot"]
PARENTS = [-1, 0, 1, 2, 1, 4, 0, 6, 0, 8]
WORLD_REST = np.array([[0, 0, 1], [0, 0, 1.5], [-0.3, 0, 1.7], [-0.8, 0, 1.4], [0.3, 0, 1.7], [0.8, 0, 1.4],
                       [-0.15, 0, 0.5], [-0.15, 0.2, 0.0], [0.15, 0, 0.5], [0.15, 0.2, 0.0]], float)


def game_skeleton(seed=1):
    """A ten-bone figure whose bones each have their own rest frame, as a game skeleton has."""
    rng = np.random.default_rng(seed)
    world_rot = random_rotations(rng, len(NAMES), 180)
    rest_rot, rest_pos = world_rot.copy(), WORLD_REST.copy()
    for i, p in enumerate(PARENTS):
        if p >= 0:
            rest_rot[i] = world_rot[p].T @ world_rot[i]
            rest_pos[i] = world_rot[p].T @ (WORLD_REST[i] - WORLD_REST[p])
    return ta.Skeleton("figure", "guid", list(NAMES), list(PARENTS), rest_rot, rest_pos), world_rot


def clip(skeleton, frames=5, seed=2):
    rng = np.random.default_rng(seed)
    rot = np.stack([skeleton.rest_rot @ random_rotations(rng, len(NAMES), 70) for _ in range(frames)])
    rot[0] = skeleton.rest_rot                                    # frame 0 is the rest pose
    root = rng.normal(scale=0.3, size=(frames, 3))
    root[0] = 0
    return rot, root


def rig_like(skeleton, world_rot, facing=np.eye(3), scale=1.0, roll_seed=None, names=None):
    """A rig with the game's rest shape, turned by `facing`, sized by `scale`, each bone's own frame changed."""
    rest = facing @ world_rot
    if roll_seed is not None:
        rest = rest @ random_rotations(np.random.default_rng(roll_seed), len(NAMES), 180)
    return ar.Target(list(names or skeleton.names), list(skeleton.parents), rest, scale * (WORLD_REST @ facing.T))


class SolveTests(unittest.TestCase):
    def setUp(self):
        self.sk, self.world_rot = game_skeleton()
        self.rot, self.root = clip(self.sk)
        self.game_rot, self.game_pos = ta.fk(self.sk.parents, self.rot, self.sk.rest_pos, self.root)

    def test_the_same_rig_takes_the_game_pose_exactly(self):
        target = rig_like(self.sk, self.world_rot)
        result = ar.solve(self.sk, self.rot, self.root, target)
        rot, pos = ar.pose_target(target, result)
        np.testing.assert_allclose(result.facing, np.eye(3), atol=1e-9)
        self.assertAlmostEqual(result.scale, 1.0)
        np.testing.assert_allclose(pos, self.game_pos, atol=1e-6)
        np.testing.assert_allclose(rot, self.game_rot, atol=1e-6)
        self.assertEqual((result.root_bone, result.unmatched_rig, result.unmatched_game), ("pelvis", [], []))

    def test_frame_zero_of_a_rest_clip_is_no_pose_at_all(self):
        target = rig_like(self.sk, self.world_rot, roll_seed=5)
        result = ar.solve(self.sk, self.rot, self.root, target)
        np.testing.assert_allclose(np.abs(result.quats[0]), np.tile([1.0, 0, 0, 0], (len(NAMES), 1)), atol=1e-6)
        np.testing.assert_allclose(result.locations[0], 0, atol=1e-9)

    def test_a_turned_scaled_rig_with_other_bone_frames(self):
        """The rig faces the other way, is 1.1 times the size and every bone has its own roll: the facing and the
        scale are found from the rig, and its bones go where the game's go, in its own space and size."""
        turn = rotation([0, 0, 1], 180)
        target = rig_like(self.sk, self.world_rot, facing=turn, scale=1.1, roll_seed=7)
        result = ar.solve(self.sk, self.rot, self.root, target)
        np.testing.assert_allclose(result.facing, turn, atol=1e-9)
        self.assertAlmostEqual(result.scale, 1.1, places=6)
        _, pos = ar.pose_target(target, result)
        np.testing.assert_allclose(pos, 1.1 * (self.game_pos @ turn.T), atol=1e-6)

    def test_a_rig_modelled_on_its_side(self):
        side = rotation([1, 0, 0], 90)                       # Y up, as some tools export
        target = rig_like(self.sk, self.world_rot, facing=side, roll_seed=3)
        result = ar.solve(self.sk, self.rot, self.root, target)
        np.testing.assert_allclose(result.facing, side, atol=1e-9)
        _, pos = ar.pose_target(target, result)
        np.testing.assert_allclose(pos, self.game_pos @ side.T, atol=1e-6)

    def other_rest_rig(self):
        """The same figure modelled with its arms raised 50 degrees (a T pose against the game's A pose)."""
        local = self.sk.rest_rot.copy()
        for arm, sign in (("l_arm", 1), ("r_arm", -1)):
            i = self.sk.index(arm)
            lift = rotation([0, 1, 0], 50 * sign)                        # about world forward
            parent_world = self.world_rot[self.sk.parents[i]]
            local[i] = parent_world.T @ lift @ self.world_rot[i]
        rot, pos = ta.fk(self.sk.parents, local, self.sk.rest_pos)
        return ar.Target(list(NAMES), list(PARENTS), rot, pos)

    def test_aim_makes_a_rig_with_another_rest_pose_point_where_the_game_points(self):
        target = self.other_rest_rig()
        self.assertGreater(np.abs(target.heads - WORLD_REST).max(), 0.2)         # the hands really are elsewhere at rest
        result = ar.solve(self.sk, self.rot, self.root, target, facing=np.eye(3), scale=1.0)
        _, pos = ar.pose_target(target, result)
        np.testing.assert_allclose(pos, self.game_pos, atol=1e-6)

    def test_delta_keeps_the_rigs_own_rest_difference(self):
        target = self.other_rest_rig()
        result = ar.solve(self.sk, self.rot, self.root, target, mode=ar.DELTA, facing=np.eye(3), scale=1.0)
        _, pos = ar.pose_target(target, result)
        hand = NAMES.index("l_hand")
        self.assertGreater(np.linalg.norm(pos[:, hand] - self.game_pos[:, hand], axis=1).min(), 0.2)
        np.testing.assert_allclose(pos[:, NAMES.index("l_foot")], self.game_pos[:, NAMES.index("l_foot")], atol=1e-6)

    def test_extra_and_missing_rig_bones(self):
        """The rig has a bone the game lacks above the pelvis, lacks the left hand, and names two bones loosely."""
        names = ["root"] + [{"spine": "Spine", "r_arm": "r_arm.001"}.get(n, n) for n in NAMES if n != "l_hand"]
        keep = [i for i, n in enumerate(NAMES) if n != "l_hand"]
        back = {old: new + 1 for new, old in enumerate(keep)}
        parents = [-1] + [0 if PARENTS[i] < 0 else back[PARENTS[i]] for i in keep]
        extra = rotation([0, 0, 1], 30)
        target = ar.Target(names, parents, np.concatenate([extra[None], self.world_rot[keep]]),
                           np.concatenate([np.zeros((1, 3)), WORLD_REST[keep]]))
        result = ar.solve(self.sk, self.rot, self.root, target)
        self.assertEqual(result.unmatched_rig, ["root"])
        self.assertEqual(result.unmatched_game, ["l_hand"])
        self.assertEqual(result.root_bone, "pelvis")
        _, pos = ar.pose_target(target, result)
        np.testing.assert_allclose(pos[:, 1:], self.game_pos[:, keep], atol=1e-6)
        np.testing.assert_allclose(pos[:, 0], 0, atol=1e-9)

    def test_no_root_track_gives_no_location(self):
        target = rig_like(self.sk, self.world_rot)
        result = ar.solve(self.sk, self.rot, None, target)
        self.assertIsNone(result.root_bone)
        np.testing.assert_allclose(result.locations, 0)

    def test_neighbouring_keys_stay_on_the_same_side(self):
        target = rig_like(self.sk, self.world_rot, roll_seed=9)
        rot, root = clip(self.sk, frames=40, seed=11)
        result = ar.solve(self.sk, rot, root, target)
        self.assertGreaterEqual(np.einsum("fbc,fbc->fb", result.quats[1:], result.quats[:-1]).min(), 0.0)

    def test_unknown_mode(self):
        with self.assertRaises(ValueError):
            ar.solve(self.sk, self.rot, self.root, rig_like(self.sk, self.world_rot), mode="local")


class MathTests(unittest.TestCase):
    def test_matrix_to_quat_round_trip_including_half_turns(self):
        rng = np.random.default_rng(4)
        mats = np.concatenate([random_rotations(rng, 200, 180), np.stack([rotation(a, 180) for a in np.eye(3)]), np.eye(3)[None]])
        np.testing.assert_allclose(ta.quat_to_matrix(ar.matrix_to_quat(mats)), mats, atol=1e-9)

    def test_shortest_arc(self):
        a, b = np.array([1.0, 2.0, 0.5]), np.array([-0.3, 0.1, 2.0])
        got = ar.shortest_arc(a, b) @ (a / np.linalg.norm(a))
        np.testing.assert_allclose(got, b / np.linalg.norm(b), atol=1e-9)
        back = ar.shortest_arc(a, -a)
        np.testing.assert_allclose(back @ a, -a, atol=1e-9)
        np.testing.assert_allclose(back @ back.T, np.eye(3), atol=1e-9)

    def test_match_prefers_the_exact_name(self):
        self.assertEqual(ar.match(["Arm", "arm", "leg"], ["arm", "ARM.002", "Leg", "tail"]), [1, 0, 2, -1])

    def test_facing_is_identity_with_too_few_bones(self):
        target = ar.Target(["a", "b"], [-1, 0], np.repeat(np.eye(3)[None], 2, 0), np.array([[0, 0, 0], [0, 1, 0.0]]))
        np.testing.assert_allclose(ar.find_facing(np.array([[0, 0, 0], [1, 0, 0.0]]), target, [0, 1]), np.eye(3))

    def test_facing_keeps_an_odd_angle_when_no_axis_turn_is_near(self):
        sk, world_rot = game_skeleton()
        turn = rotation([0, 0, 1], 40)
        target = rig_like(sk, world_rot, facing=turn)
        np.testing.assert_allclose(ar.find_facing(WORLD_REST, target, list(range(len(NAMES)))), turn, atol=1e-9)


if __name__ == "__main__":
    unittest.main()
