#!/usr/bin/env python3
"""Put a game animation on another rig: the math, with no Blender in it.

A game clip gives, per frame, a rotation for every bone of a game skeleton (tools/tpac_anim.py). An
artist's rig for the same creature has the same bone names but its own rest pose (T or A), its own
bone rolls, its own size and maybe its own facing. `solve` returns, for every rig bone that has a
game bone of the same name, the pose rotation that makes the rig bone POINT where the game bone
points on that frame, so a skinned mesh on the rig deforms as it will in game.

    target = Target(names, parents, rest_rot, heads)        # the rig, in its armature's space
    result = solve(skeleton, rotations, root, target)       # rotations, root from tpac_anim.sample
    result.quats    (frames, matched bones, 4) as w, x, y, z: pose-bone rotations for Blender
    result.locations (frames, 3): the root bone's pose location

How it works. For each matched bone, the game's world rotation on a frame, relative to the game's
rest pose, is turned into the rig's space (`facing`) and applied on top of the rig's rest rotation.
In mode "aim" (the default) the rig bone is first turned by the shortest arc from its own rest
direction to the game bone's rest direction, so a T-pose rig takes the game's rest pose and not its
own. "delta" leaves that step out: right only when both rest poses agree. A rig bone with no game
bone keeps its rest rotation relative to its parent.

`facing` and the scale are found from the rig itself: the best-fit rotation between the two sets of
rest bone positions over ALL matched bones, snapped to the nearest axis-to-axis rotation, and the
median ratio of matched bone lengths. No bone name is special, so this works for a horse, a warg or
a troll as it does for a human.

`pose_target` rebuilds the rig's world pose from a result the way Blender does. The tests use it to
prove a result, and tools/blender/anim_preview.py uses it to check what Blender made.

The world-aim retarget follows Urien586/BannerlordBlenderLink `anim.py` (MIT, read at ddd9447;
#1643), which finds the facing from six human bone names; MIT License, Copyright (c) 2026 Urien586.
Needs `numpy`.
"""
from __future__ import annotations

import re
from dataclasses import dataclass

import numpy as np

AIM, DELTA = "aim", "delta"
EYE = np.eye(3)


@dataclass
class Target:
    """A rig's rest pose in its armature's space. Parents come before their children."""
    names: list[str]
    parents: list[int]
    rest_rot: np.ndarray        # (n, 3, 3): each bone's rest rotation (Blender: bone.matrix_local[:3, :3])
    heads: np.ndarray           # (n, 3): each bone's rest head position


@dataclass
class Result:
    names: list[str]            # the matched rig bones, parents first
    quats: np.ndarray           # (F, m, 4) w, x, y, z
    locations: np.ndarray       # (F, 3) for the rig bone matched to the game's root bone, zeros when there is none
    root_bone: str | None
    scale: float
    facing: np.ndarray          # (3, 3): game space -> the rig's armature space
    unmatched_rig: list[str]
    unmatched_game: list[str]


def _norm(name: str) -> str:
    return re.sub(r"\.\d{3}$", "", name).lower()


def match(game_names: list[str], rig_names: list[str]) -> list[int]:
    """Per rig bone the index of its game bone, or -1. Exact name first, then without case and a `.001` suffix."""
    exact = {n: i for i, n in enumerate(game_names)}
    loose = {}
    for i, n in enumerate(game_names):
        loose.setdefault(_norm(n), i)
    return [exact.get(n, loose.get(_norm(n), -1)) for n in rig_names]


def matrix_to_quat(m: np.ndarray) -> np.ndarray:
    """(..., 3, 3) rotations -> (..., 4) unit quaternions as w, x, y, z. The largest of the four components is
    taken from the diagonal, which keeps it stable for every rotation."""
    t = np.stack([1 + m[..., 0, 0] + m[..., 1, 1] + m[..., 2, 2], 1 + m[..., 0, 0] - m[..., 1, 1] - m[..., 2, 2],
                  1 - m[..., 0, 0] + m[..., 1, 1] - m[..., 2, 2], 1 - m[..., 0, 0] - m[..., 1, 1] + m[..., 2, 2]], -1)
    a, b, c = m[..., 2, 1] - m[..., 1, 2], m[..., 0, 2] - m[..., 2, 0], m[..., 1, 0] - m[..., 0, 1]
    d, e, f = m[..., 0, 1] + m[..., 1, 0], m[..., 0, 2] + m[..., 2, 0], m[..., 1, 2] + m[..., 2, 1]
    rows = np.stack([np.stack([t[..., 0], a, b, c], -1), np.stack([a, t[..., 1], d, e], -1),
                     np.stack([b, d, t[..., 2], f], -1), np.stack([c, e, f, t[..., 3]], -1)], -2)
    q = np.take_along_axis(rows, np.argmax(t, -1)[..., None, None], -2)[..., 0, :]
    return q / np.linalg.norm(q, axis=-1, keepdims=True)


def shortest_arc(a: np.ndarray, b: np.ndarray) -> np.ndarray:
    """The smallest rotation that takes direction a to direction b."""
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    cos = float(a @ b)
    if cos < -0.999999:                                  # opposite: half a turn about any axis square to a
        axis = np.cross(a, [1.0, 0.0, 0.0] if abs(a[0]) < 0.9 else [0.0, 1.0, 0.0])
        axis /= np.linalg.norm(axis)
        return 2 * np.outer(axis, axis) - EYE
    v = np.cross(a, b)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return EYE + k + k @ k / (1 + cos)


def _world_rest(parents, rot, pos):
    world_rot, world_pos = rot.copy(), pos.copy()
    for bone, parent in enumerate(parents):
        if parent >= 0:
            world_rot[bone] = world_rot[parent] @ rot[bone]
            world_pos[bone] = world_pos[parent] + world_rot[parent] @ pos[bone]
    return world_rot, world_pos


def find_scale(game_pos: np.ndarray, game_parents: list[int], target: Target, pairs: list[int]) -> float:
    """Rig size over game size: the median ratio of the lengths of bones matched at both ends."""
    ratios = []
    for j, i in enumerate(pairs):
        p = target.parents[j]
        if i >= 0 and p >= 0 and pairs[p] >= 0:
            length = np.linalg.norm(game_pos[i] - game_pos[pairs[p]])
            if length > 1e-6:
                ratios.append(np.linalg.norm(target.heads[j] - target.heads[p]) / length)
    return float(np.median(ratios)) if ratios else 1.0


def find_facing(game_pos: np.ndarray, target: Target, pairs: list[int]) -> np.ndarray:
    """The rotation from game space to the rig's space: the best fit between the two sets of matched rest
    bone positions (Kabsch), snapped to an axis-to-axis rotation when one is near. Identity with under three
    matched bones."""
    rig = np.array([target.heads[j] for j, i in enumerate(pairs) if i >= 0])
    game = np.array([game_pos[i] for i in pairs if i >= 0])
    if len(rig) < 3:
        return EYE.copy()
    u, _, vt = np.linalg.svd((rig - rig.mean(0)).T @ (game - game.mean(0)))
    fit = u @ np.diag([1.0, 1.0, np.sign(np.linalg.det(u @ vt)) or 1.0]) @ vt
    snapped = np.zeros((3, 3))
    for column in range(3):
        row = int(np.argmax(np.abs(fit[:, column])))
        snapped[row, column] = np.sign(fit[row, column])
    proper = abs(np.linalg.det(snapped) - 1) < 1e-6 and np.allclose(snapped @ snapped.T, EYE)
    return snapped if proper and np.abs(fit - snapped).max() < 0.5 else fit


def solve(skeleton, rotations: np.ndarray, root: np.ndarray | None, target: Target, mode: str = AIM,
          scale: float | None = None, facing: np.ndarray | None = None) -> Result:
    """`skeleton` is a tpac_anim.Skeleton (names, parents, rest_rot, rest_pos); `rotations` (F, n, 3, 3) and
    `root` (F, 3) come from tpac_anim.sample."""
    if mode not in (AIM, DELTA):
        raise ValueError(f"mode {mode!r}: use 'aim' or 'delta'")
    pairs = match(skeleton.names, target.names)
    game_rest_rot, game_rest_pos = _world_rest(skeleton.parents, skeleton.rest_rot, skeleton.rest_pos)
    if facing is None:
        facing = find_facing(game_rest_pos, target, pairs)
    if scale is None:
        scale = find_scale(game_rest_pos, skeleton.parents, target, pairs)
    frames, count = rotations.shape[0], len(target.names)

    game_world = rotations.copy()                         # world rotations of the game bones on each frame
    for bone, parent in enumerate(skeleton.parents):
        if parent >= 0:
            game_world[:, bone] = game_world[:, parent] @ rotations[:, bone]
    # world rotation since rest, per game bone, in the rig's space
    since_rest = facing @ game_world @ np.swapaxes(game_rest_rot, -1, -2) @ facing.T
    rest_in_rig = game_rest_pos @ facing.T

    children = [[k for k in range(count) if target.parents[k] == j] for j in range(count)]
    aim = np.repeat(EYE[None], count, 0)
    if mode == AIM:
        for j in range(count):                            # parents first, so a leaf can take its parent's turn
            i = pairs[j]
            if i < 0:
                continue
            turn = None
            for k in children[j]:                         # the first child that is this bone's child in the game too
                ci = pairs[k]
                if ci >= 0 and skeleton.parents[ci] == i:
                    rig_dir, game_dir = target.heads[k] - target.heads[j], rest_in_rig[ci] - rest_in_rig[i]
                    if np.linalg.norm(rig_dir) > 1e-6 and np.linalg.norm(game_dir) > 1e-6:
                        turn = shortest_arc(rig_dir, game_dir)
                        break
            if turn is None and target.parents[j] >= 0:
                turn = aim[target.parents[j]]
            if turn is not None:
                aim[j] = turn

    posed = np.repeat(np.repeat(EYE[None, None], frames, 0), count, 1)       # rig world rotations per frame
    basis = posed.copy()
    locations = np.zeros((frames, 3))
    root_bone = None
    for j in range(count):
        p = target.parents[j]
        local = target.rest_rot[p].T @ target.rest_rot[j] if p >= 0 else target.rest_rot[j]
        parent_posed = posed[:, p] if p >= 0 else np.broadcast_to(EYE, (frames, 3, 3))
        i = pairs[j]
        if i < 0:
            posed[:, j] = parent_posed @ local
            continue
        posed[:, j] = since_rest[:, i] @ aim[j] @ target.rest_rot[j]
        basis[:, j] = local.T @ np.swapaxes(parent_posed, -1, -2) @ posed[:, j]
        if skeleton.parents[i] < 0 and root is not None:
            root_bone = target.names[j]
            moved = scale * (root @ facing.T)             # the game's root offset, in the rig's space and size
            locations = np.einsum("fji,fj->fi", parent_posed @ local, moved)

    chosen = [j for j in range(count) if pairs[j] >= 0]
    quats = matrix_to_quat(basis[:, chosen]) if chosen else np.zeros((frames, 0, 4))
    if chosen:
        quats[0] *= np.where(quats[0, :, :1] < 0, -1.0, 1.0)
        flips = np.einsum("f...c,f...c->f...", quats[1:], quats[:-1]) < 0   # keep neighbours on the same side, so an
        quats[1:] *= np.cumprod(np.where(flips, -1.0, 1.0), axis=0)[..., None]   # interpolated key never spins the long way
    used = {pairs[j] for j in chosen}
    return Result([target.names[j] for j in chosen], quats, locations, root_bone, scale, facing,
                  [target.names[j] for j in range(count) if pairs[j] < 0],
                  [n for i, n in enumerate(skeleton.names) if i not in used])


def pose_target(target: Target, result: Result) -> tuple[np.ndarray, np.ndarray]:
    """The rig's world bone rotations (F, n, 3, 3) and head positions (F, n, 3) under a result, built the way
    Blender builds a pose: world = parent world x (parent rest inverse x rest) x basis, and a bone's head sits
    at its rest offset from the parent, in the parent's posed frame, plus the pose location."""
    from tpac_anim import quat_to_matrix
    frames, count = result.quats.shape[0], len(target.names)
    column = {name: k for k, name in enumerate(result.names)}
    rot = np.zeros((frames, count, 3, 3))
    pos = np.zeros((frames, count, 3))
    for j, name in enumerate(target.names):
        p = target.parents[j]
        basis = quat_to_matrix(result.quats[:, column[name]]) if name in column else np.broadcast_to(EYE, (frames, 3, 3))
        local = target.rest_rot[p].T @ target.rest_rot[j] if p >= 0 else target.rest_rot[j]
        frame = (rot[:, p] if p >= 0 else np.broadcast_to(EYE, (frames, 3, 3))) @ local
        rot[:, j] = frame @ basis
        offset = target.rest_rot[p].T @ (target.heads[j] - target.heads[p]) if p >= 0 else target.heads[j]
        pos[:, j] = (pos[:, p] + np.einsum("fij,j->fi", rot[:, p], offset)) if p >= 0 else np.broadcast_to(offset, (frames, 3))
        if name == result.root_bone:
            pos[:, j] = pos[:, j] + np.einsum("fij,fj->fi", frame, result.locations)
    return rot, pos
