"""Geodesic voxel skin weights (after Dionne & de Lasa, "Geodesic Voxel Binding", SCA 2013).

    ~/.venvs/ochrebound/bin/python tools/art/voxel_weights.py IN.npz OUT.npz [--voxel 0.004]

IN.npz : verts (n,3), faces (m,3), bone_a (b,3), bone_b (b,3)   [world metres, rest pose]
OUT.npz: weights (n,b) float32, rows sum to 1, at most 4 influences

The mesh is voxelised as a solid (surface voxels, one voxel of dilation to close cracks, then everything the
outside cannot flood is inside), so generated meshes with nested cloth layers and self-intersections become
one clean volume. Each bone's influence is its shortest path through that volume (18-neighbour Dijkstra), so
it cannot jump an air gap: an arm hanging beside the torso never pulls the torso, one leg never pulls the other.
"""
import argparse

import numpy as np
from scipy import ndimage
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra


def surface_voxels(V, F, lo, vox, shape):
    occ = np.zeros(shape, bool)
    tri = V[F]
    e = np.max(np.linalg.norm(tri - np.roll(tri, 1, axis=1), axis=2), axis=1)
    n = np.clip(np.ceil(e / (vox * 0.5)).astype(int), 1, 64)
    for k in np.unique(n):
        T = tri[n == k]
        ij = [(i, j) for i in range(k + 1) for j in range(k + 1 - i)]
        b = np.array([(i / k, j / k, 1 - (i + j) / k) for i, j in ij])
        P = np.einsum("pk,tkd->tpd", b, T).reshape(-1, 3)
        idx = np.floor((P - lo) / vox).astype(int)
        idx = np.clip(idx, 0, np.array(shape) - 1)
        occ[idx[:, 0], idx[:, 1], idx[:, 2]] = True
    return occ


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("inp"); ap.add_argument("out")
    ap.add_argument("--voxel", type=float, default=0.004)
    ap.add_argument("--power", type=float, default=4.0)
    a = ap.parse_args()
    d = np.load(a.inp)
    V, F, A, B = d["verts"], d["faces"], d["bone_a"], d["bone_b"]
    vox = a.voxel
    lo = np.minimum(V.min(0), np.minimum(A.min(0), B.min(0))) - 4 * vox
    hi = np.maximum(V.max(0), np.maximum(A.max(0), B.max(0))) + 4 * vox
    shape = tuple(np.ceil((hi - lo) / vox).astype(int) + 1)
    shell = surface_voxels(V, F, lo, vox, shape)
    shell = ndimage.binary_dilation(shell, iterations=1)
    lab, _ = ndimage.label(~shell)
    border = np.unique(np.concatenate([lab[0].ravel(), lab[-1].ravel(), lab[:, 0].ravel(), lab[:, -1].ravel(),
                                       lab[:, :, 0].ravel(), lab[:, :, -1].ravel()]))
    outside = np.isin(lab, border[border > 0])
    inside = ~outside
    print(f"grid {shape}, solid voxels {int(inside.sum())}", flush=True)

    ids = -np.ones(shape, dtype=np.int64)
    pts = np.argwhere(inside)
    ids[tuple(pts.T)] = np.arange(len(pts))
    rows, cols, wts = [], [], []
    offs = [(dx, dy, dz) for dx in (-1, 0, 1) for dy in (-1, 0, 1) for dz in (-1, 0, 1)
            if 0 < abs(dx) + abs(dy) + abs(dz) <= 2]
    for dx, dy, dz in offs:
        if (dx, dy, dz) < (0, 0, 0):
            continue  # each undirected edge once
        q = pts + np.array([dx, dy, dz])
        ok = np.all((q >= 0) & (q < np.array(shape)), axis=1)
        src = np.nonzero(ok)[0]
        dst = ids[tuple(q[ok].T)]
        good = dst >= 0
        rows.append(src[good]); cols.append(dst[good])
        wts.append(np.full(good.sum(), np.sqrt(dx * dx + dy * dy + dz * dz) * vox))
    r = np.concatenate(rows); c = np.concatenate(cols); w = np.concatenate(wts)
    G = csr_matrix((np.concatenate([w, w]), (np.concatenate([r, c]), np.concatenate([c, r]))), shape=(len(pts), len(pts)))

    # each surface vertex reads the nearest solid voxel
    vi = np.clip(np.floor((V - lo) / vox).astype(int), 0, np.array(shape) - 1)
    vid = ids[tuple(vi.T)]
    miss = vid < 0
    if miss.any():
        _d, (ix, iy, iz) = ndimage.distance_transform_edt(~inside, return_indices=True)
        nn = np.stack([ix, iy, iz], -1)[tuple(vi[miss].T)]
        vid[miss] = ids[tuple(nn.T)]
    Dv = np.zeros((len(V), len(A)), np.float32)
    for j in range(len(A)):
        s = np.linspace(0, 1, max(2, int(np.linalg.norm(B[j] - A[j]) / (vox * 0.5)) + 1))
        P = A[j] + s[:, None] * (B[j] - A[j])
        bi = np.clip(np.floor((P - lo) / vox).astype(int), 0, np.array(shape) - 1)
        seeds = ids[tuple(bi.T)]
        seeds = np.unique(seeds[seeds >= 0])
        if len(seeds) == 0:   # bone runs outside the solid: seed from the nearest solid voxels instead
            _d, (ix, iy, iz) = ndimage.distance_transform_edt(~inside, return_indices=True)
            nn = np.stack([ix, iy, iz], -1)[tuple(bi.T)]
            seeds = np.unique(ids[tuple(nn.T)])
        dist = dijkstra(G, directed=False, indices=seeds, min_only=True)
        Dv[:, j] = dist[vid]
        print(f"  bone {j}: {len(seeds)} seeds", flush=True)
    Dv = np.where(np.isfinite(Dv), Dv, 10.0)
    W = 1.0 / np.maximum(Dv, vox) ** a.power
    # keep influences within reach of the nearest bone (no far bones at all), then top 4
    near = Dv.min(1, keepdims=True)
    W[Dv > near * 2.2 + 0.03] = 0.0
    thr = -np.sort(-W, axis=1)[:, 3:4]
    W[W < thr] = 0.0
    W /= W.sum(1, keepdims=True)
    np.savez(a.out, weights=W.astype(np.float32))
    print("weights written", W.shape, flush=True)


if __name__ == "__main__":
    main()
