#!/usr/bin/env python3
# Nurmadog procedural character generator.
# Builds skinned humanoid meshes (no cubes): lathe torso, tube limbs with muscle
# profiles, shaped head with nose/brow displacement, hair/beard shells, gloves,
# shorts, shoes. Exports:
#   Assets/Resources/Models/<id>.bytes   custom binary skinned mesh for Unity loader
#   Assets/Resources/Textures/<id>*.png  2048px texture atlases (base/hurt/angry/smile)
#   Tools/ObjModels/<id>.obj + skeleton json  (for Blender / external editing)
import json, math, os, struct
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODELS_DIR = os.path.join(ROOT, "Assets/Resources/Models")
TEX_DIR = os.path.join(ROOT, "Assets/Resources/Textures")
OBJ_DIR = os.path.join(ROOT, "Tools/ObjModels")
for d in (MODELS_DIR, TEX_DIR, OBJ_DIR):
    os.makedirs(d, exist_ok=True)

# ---------------------------------------------------------------- skeleton ---
# name, parent, rest world position (model faces +Z, arms hanging slightly bent)
BONES = [
    ("root",      -1, ( 0.00, 1.02, 0.00)),
    ("spine",      0, ( 0.00, 1.16, 0.00)),
    ("chest",      1, ( 0.00, 1.34, 0.00)),
    ("neck",       2, ( 0.00, 1.50, 0.00)),
    ("head",       3, ( 0.00, 1.60, 0.00)),
    ("shoulderL",  2, (-0.20, 1.45, 0.00)),
    ("elbowL",     5, (-0.29, 1.22, 0.03)),
    ("wristL",     6, (-0.25, 1.04, 0.11)),
    ("shoulderR",  2, ( 0.20, 1.45, 0.00)),
    ("elbowR",     8, ( 0.29, 1.22, 0.03)),
    ("wristR",     9, ( 0.25, 1.04, 0.11)),
    ("hipL",       0, (-0.11, 0.98, 0.00)),
    ("kneeL",     11, (-0.13, 0.53, 0.01)),
    ("ankleL",    12, (-0.13, 0.09, 0.02)),
    ("toeL",      13, (-0.13, 0.07, 0.17)),
    ("hipR",       0, ( 0.11, 0.98, 0.00)),
    ("kneeR",     15, ( 0.13, 0.53, 0.01)),
    ("ankleR",    16, ( 0.13, 0.09, 0.02)),
    ("toeR",      17, ( 0.13, 0.07, 0.17)),
]
B = {n: i for i, (n, _, _) in enumerate(BONES)}

def scaled_joints(hs):
    return {n: np.array(p, float) * hs for n, _, p in BONES}

# ------------------------------------------------------------------- atlas ---
# UV rectangles (u0,v0,u1,v1), v origin at bottom
RECT = {
    "limbs":  (0.00, 0.55, 0.10, 0.95),
    "torso":  (0.12, 0.30, 0.37, 0.72),
    "face":   (0.40, 0.60, 0.64, 0.90),
    "hair":   (0.40, 0.905, 0.64, 0.99),
    "beard":  (0.66, 0.80, 0.74, 0.95),
    "glove":  (0.66, 0.50, 0.86, 0.72),
    "shorts": (0.66, 0.28, 0.86, 0.44),
    "shoes":  (0.88, 0.55, 1.00, 0.80),
}
W = H = 2048

def px(u, v):
    return (u * W, (1.0 - v) * H)

def rect_px(r):
    # returns [x0, y_top, x1, y_bottom] in PIL image coords (y grows downward)
    return [r[0] * W, (1.0 - r[3]) * H, r[2] * W, (1.0 - r[1]) * H]

# ------------------------------------------------------------- mesh builder --
class Mesh:
    def __init__(self):
        self.pos, self.uv, self.bw, self.tris = [], [], [], []

    def vert(self, p, uv, weights):
        self.pos.append(tuple(p)); self.uv.append(tuple(uv))
        w = sorted(weights.items(), key=lambda kv: -kv[1])[:4]
        tot = sum(v for _, v in w) or 1.0
        bi = [0, 0, 0, 0]; bw_ = [0.0, 0.0, 0.0, 0.0]
        for i, (k, v) in enumerate(w):
            bi[i] = k; bw_[i] = v / tot
        self.bw.append((tuple(bi), tuple(bw_)))
        return len(self.pos) - 1

    def quad_strip(self, ring_a, ring_b):
        n = len(ring_a)
        for i in range(n - 1):
            a, b, c, d = ring_a[i], ring_a[i + 1], ring_b[i], ring_b[i + 1]
            self.tris.append((a, c, b)); self.tris.append((b, c, d))

    def cap(self, ring, center, weights, uv_center):
        c = self.vert(center, uv_center, weights)
        for i in range(len(ring) - 1):
            self.tris.append((ring[i], ring[i + 1], c))
        return c

def smoothstep(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a))) if b > a else 0.0
    return t * t * (3 - 2 * t)

def profile_weights(profile, t):
    """profile: list of (t, boneIdx). Returns dict bone->weight."""
    if t <= profile[0][0]:
        return {profile[0][1]: 1.0}
    if t >= profile[-1][0]:
        return {profile[-1][1]: 1.0}
    for i in range(len(profile) - 1):
        t0, b0 = profile[i]; t1, b1 = profile[i + 1]
        if t0 <= t <= t1:
            u = smoothstep(t0, t1, t)
            if b0 == b1:
                return {b0: 1.0}
            return {b0: 1 - u, b1: u}
    return {profile[-1][1]: 1.0}

def add_tube(m, centers, radii, profile, rect, radial=14, frame="auto",
             cap_a=False, cap_b=False, v_range=(0.0, 1.0)):
    """centers: list of Vector3; radii: list of (r1,r2) aligned with frame axes."""
    rings = []
    n = len(centers)
    for i, c in enumerate(centers):
        c = np.asarray(c, float)
        if n == 1:
            tang = np.array([0.0, -1.0, 0.0])
        elif i == 0:
            tang = np.asarray(centers[1], float) - c
        elif i == n - 1:
            tang = c - np.asarray(centers[n - 2], float)
        else:
            tang = np.asarray(centers[i + 1], float) - np.asarray(centers[i - 1], float)
        tang = tang / (np.linalg.norm(tang) + 1e-9)
        if frame == "yz":  # torso lathe: width X, depth Z
            ua = np.array([1.0, 0.0, 0.0]); va = np.cross(ua, tang)
            va = va / (np.linalg.norm(va) + 1e-9)
            ua = np.cross(tang, va)
        else:
            ref = np.array([0.0, 0.0, 1.0])
            if abs(np.dot(tang, ref)) > 0.9:
                ref = np.array([1.0, 0.0, 0.0])
            ua = np.cross(tang, ref); ua = ua / (np.linalg.norm(ua) + 1e-9)
            va = np.cross(ua, tang)
        t = i / (n - 1) if n > 1 else 0.0
        w = profile_weights(profile, t)
        r1, r2 = radii[i]
        ring = []
        for j in range(radial + 1):
            th = j / radial * 2 * math.pi
            p = c + ua * (math.cos(th) * r1) + va * (math.sin(th) * r2)
            uu = rect[0] + (j / radial) * (rect[2] - rect[0])
            vv = rect[1] + (v_range[0] + (v_range[1] - v_range[0]) * t) * (rect[3] - rect[1])
            ring.append(m.vert(p, (uu, vv), w))
        rings.append(ring)
    for i in range(n - 1):
        m.quad_strip(rings[i], rings[i + 1])
    if cap_a:
        m.cap(rings[0], np.asarray(centers[0]) - (np.asarray(centers[1]) - np.asarray(centers[0])) * 0.0,
              profile_weights(profile, 0.0), (rect[0] + 0.5 * (rect[2] - rect[0]),
              rect[1] + v_range[0] * (rect[3] - rect[1])))
    if cap_b:
        last = n - 1
        m.cap(rings[last], np.asarray(centers[last], float),
              profile_weights(profile, 1.0), (rect[0] + 0.5 * (rect[2] - rect[0]),
              rect[1] + v_range[1] * (rect[3] - rect[1])))
    return rings

def add_ellipsoid(m, center, radii, weights_fn, rect, lon=20, lat=14,
                  el_range=(0.0, math.pi), az_range=(0.0, 2 * math.pi),
                  displace=None, cap_poles=True):
    """weights_fn(local_pos)->dict. az=0 faces +Z; uv front at rect center."""
    center = np.asarray(center, float); radii = np.asarray(radii, float)
    rings = []
    for i in range(lat + 1):
        el = el_range[0] + (el_range[1] - el_range[0]) * i / lat
        ring = []
        for j in range(lon + 1):
            az = az_range[0] + (az_range[1] - az_range[0]) * j / lon
            d = np.array([math.sin(el) * math.sin(az), math.cos(el), math.sin(el) * math.cos(az)])
            p = center + d * radii
            if displace:
                p = p + displace(d, p - center)
            uu = rect[0] + (((az + math.pi) % (2 * math.pi)) / (2 * math.pi)) * (rect[2] - rect[0])
            vv = rect[3] - ((el - el_range[0]) / max(1e-6, (el_range[1] - el_range[0]))) * (rect[3] - rect[1])
            ring.append(m.vert(p, (uu, vv), weights_fn(p)))
        rings.append(ring)
    for i in range(lat):
        m.quad_strip(rings[i], rings[i + 1])
    return rings

def add_glove(m, wrist, elbow, side_sign, cfg, bone_idx):
    hs = cfg["hs"]
    d = np.asarray(wrist, float) - np.asarray(elbow, float)
    d = d / (np.linalg.norm(d) + 1e-9)
    center = np.asarray(wrist, float) + d * 0.085 * hs
    # frame: axis along d; perp radii 0.078 / along-axis half-length 0.115
    ref = np.array([1.0, 0.0, 0.0])
    ua = np.cross(d, ref)
    if np.linalg.norm(ua) < 1e-4:
        ua = np.array([0.0, 0.0, 1.0])
    ua = ua / np.linalg.norm(ua)
    va = np.cross(ua, d)
    rect = RECT["glove"]
    rings = []
    steps = 10; radial = 16
    for i in range(steps + 1):
        s = -1.0 + 2.0 * i / steps
        rr = math.sqrt(max(0.0, 1 - s * s)) * 0.080 * hs
        c = center + d * (s * 0.115 * hs)
        # cuff (back part) slightly flattened
        ring = []
        for j in range(radial + 1):
            th = j / radial * 2 * math.pi
            p = c + ua * (math.cos(th) * rr) + va * (math.sin(th) * rr * 0.92)
            uu = rect[0] + (j / radial) * (rect[2] - rect[0])
            vv = rect[1] + ((s + 1) / 2) * (rect[3] - rect[1])
            ring.append(m.vert(p, (uu, vv), {bone_idx: 1.0}))
        rings.append(ring)
    for i in range(steps):
        m.quad_strip(rings[i], rings[i + 1])
    # thumb nub toward body midline
    thumb_c = center + np.array([-side_sign * 0.055, -0.01, 0.03]) * hs + d * 0.02
    add_ellipsoid(m, thumb_c, (0.032 * hs, 0.038 * hs, 0.045 * hs),
                  lambda p: {bone_idx: 1.0}, rect, lon=10, lat=8)

# ------------------------------------------------------------ character -----
def build_character(cfg):
    hs = cfg["hs"]; J = scaled_joints(hs)
    arm_m = cfg["arm"]; leg_m = cfg["leg"]; tor_m = cfg["torso"]
    m = Mesh()
    root, spine, chest, neck, head = B["root"], B["spine"], B["chest"], B["neck"], B["head"]

    def torso_weights_y(y):
        # y in unscaled model space
        if y < 1.04: return {root: 1.0}
        if y < 1.22:
            u = smoothstep(1.04, 1.22, y); return {root: 1 - u, spine: u}
        if y < 1.42:
            u = smoothstep(1.22, 1.42, y); return {spine: 1 - u, chest: u}
        return {chest: 1.0}

    # pelvis / shorts mass
    add_ellipsoid(m, (0, 0.97 * hs, 0), (0.162 * tor_m * hs, 0.135 * hs, 0.118 * hs),
                  lambda p: {root: 1.0}, RECT["shorts"], lon=20, lat=12)
    # torso lathe (skin above waist, shorts below via separate v rects per ring)
    profile_y = [0.86, 0.94, 1.02, 1.10, 1.20, 1.30, 1.40, 1.47, 1.52]
    prof_rx   = [0.150, 0.158, 0.152, 0.154, 0.162, 0.180, 0.172, 0.140, 0.095]
    prof_rz   = [0.110, 0.116, 0.112, 0.114, 0.118, 0.126, 0.118, 0.100, 0.072]
    centers = [np.array([0, y * hs, 0]) for y in profile_y]
    radii = [(rx * tor_m * hs, rz * tor_m * hs) for rx, rz in zip(prof_rx, prof_rz)]
    # single profile by index t: map y->weights manually via boneProfile on t index
    # t_i = i/8 ; y ranges: root till i2, spine i3-4, chest i5+
    bone_prof = [(0.0, root), (0.28, root), (0.40, spine), (0.58, spine), (0.72, chest), (1.0, chest)]
    # lower rings (shorts waist) use shorts rect: split into two tubes
    add_tube(m, centers[2:], radii[2:], [(0.0, root), (0.25, spine), (0.55, spine), (0.8, chest), (1.0, chest)],
             RECT["torso"], radial=22, frame="yz", v_range=(0.06, 1.0))
    add_tube(m, centers[:3], radii[:3], bone_prof[:2] + [(1.0, root)],
             RECT["shorts"], radial=22, frame="yz", v_range=(0.35, 1.0))
    # neck
    add_tube(m, [J["neck"] + np.array([0, -0.06 * hs, 0]), J["neck"] + np.array([0, 0.045 * hs, 0])],
             [(0.062 * hs, 0.058 * hs), (0.052 * hs, 0.050 * hs)],
             [(0.0, chest), (0.55, neck), (1.0, neck)], RECT["limbs"],
             radial=12, v_range=(0.55, 0.75))

    # head with nose/brow/chin displacement
    hc = J["head"] + np.array([0, 0.095 * hs, 0.012 * hs])
    hr = np.array([0.103, 0.129, 0.112]) * hs * cfg.get("headw", 1.0)
    def head_displace(d, rel):
        off = np.zeros(3)
        # nose bump: direction near (0,-0.08,1)
        nd = np.array([0.0, -0.10, 1.0]); nd = nd / np.linalg.norm(nd)
        a = max(0.0, float(np.dot(d, nd)))
        off += nd * (a ** 14) * 0.020 * hs
        # brow ridge
        bd = np.array([0.0, 0.38, 0.92]); bd = bd / np.linalg.norm(bd)
        a2 = max(0.0, float(np.dot(d, bd)))
        off += bd * (a2 ** 10) * 0.008 * hs
        # chin
        cd = np.array([0.0, -0.85, 0.45]); cd = cd / np.linalg.norm(cd)
        a3 = max(0.0, float(np.dot(d, cd)))
        off += cd * (a3 ** 8) * 0.010 * hs
        # jaw taper: pull lower-front sides inward slightly
        if d[1] < -0.25:
            k = (-d[1] - 0.25) * 0.10
            off[0] -= rel[0] * k
        return off
    def head_weights(p):
        y = p[1] / hs
        if y > 1.66: return {head: 1.0}
        u = smoothstep(1.58, 1.66, y)
        return {neck: 1 - u, head: u}
    add_ellipsoid(m, hc, hr, head_weights, RECT["face"], lon=28, lat=20, displace=head_displace)

    # hair shell
    if cfg.get("hair") != "bald":
        hrad = hr * cfg.get("hair_thick", 1.045) + 0.0025
        hcenter = hc + np.array([0, 0.016 * hs, -0.013 * hs])
        maxpol_cache = {}
        def hair_weights(p):
            return {head: 1.0}
        rings = []
        lats, lons = 9, 28
        for i in range(lats + 1):
            ring = []
            for j in range(lons + 1):
                az = j / lons * 2 * math.pi
                mp = 1.42 - 0.47 * math.cos(az)  # front 0.95, back 1.89
                if cfg.get("hair") == "short":
                    mp = min(mp, 1.38)
                el = mp * i / lats
                d = np.array([math.sin(el) * math.sin(az), math.cos(el), math.sin(el) * math.cos(az)])
                p = hcenter + d * hrad
                uu = RECT["hair"][0] + (((az + math.pi) % (2 * math.pi)) / (2 * math.pi)) * (RECT["hair"][2] - RECT["hair"][0])
                vv = RECT["hair"][3] - (i / lats) * (RECT["hair"][3] - RECT["hair"][1])
                ring.append(m.vert(p, (uu, vv), hair_weights(p)))
            rings.append(ring)
        for i in range(lats):
            m.quad_strip(rings[i], rings[i + 1])
    # beard shell
    if cfg.get("beard"):
        bs = cfg["beard"]  # (elStart, thicknessMul)
        bc = hc + np.array([0, -0.045 * hs, 0.010 * hs])
        brad = hr * (1.028 * bs[1]) + 0.002
        add_ellipsoid(m, bc, brad, lambda p: {head: 1.0}, RECT["beard"], lon=24, lat=8,
                      el_range=(bs[0], 2.85), az_range=(-2.25, 2.25))
    # ears
    for sgn in (-1, 1):
        add_ellipsoid(m, hc + np.array([sgn * hr[0] * 0.98, -0.005 * hs, 0.0]),
                      (0.020 * hs, 0.034 * hs, 0.026 * hs), lambda p: {head: 1.0},
                      RECT["limbs"], lon=10, lat=8)

    # arms
    for side, sgn in (("L", -1), ("R", 1)):
        sh, el_b, wr = (B[f"shoulder{side}"], B[f"elbow{side}"], B[f"wrist{side}"])
        ps, pe, pw = J[f"shoulder{side}"], J[f"elbow{side}"], J[f"wrist{side}"]
        # deltoid
        add_ellipsoid(m, ps + np.array([sgn * 0.015 * hs, 0.01 * hs, 0]),
                      (0.082 * arm_m * hs, 0.092 * arm_m * hs, 0.084 * arm_m * hs),
                      lambda p, sh=sh: {chest: 0.35, sh: 0.65} if abs(p[0]) < 0.22 * hs else {sh: 1.0},
                      RECT["torso"] if cfg.get("suit") else (0.005, 0.555, 0.095, 0.605), lon=14, lat=10)
        # upper arm with bicep bulge
        ua_centers = [ps, ps + (pe - ps) * 0.3, ps + (pe - ps) * 0.62, pe]
        ua_radii = [(0.056, 0.056), (0.062, 0.060), (0.052, 0.050), (0.043, 0.043)]
        ua_radii = [(a * arm_m * hs, b * arm_m * hs) for a, b in ua_radii]
        add_tube(m, ua_centers, ua_radii, [(0.0, sh), (0.72, sh), (1.0, el_b)],
                 RECT["torso"] if cfg.get("suit") else RECT["limbs"], radial=14,
                 v_range=(0.02, 0.55))
        # elbow sphere
        add_ellipsoid(m, pe, (0.044 * arm_m * hs,) * 3,
                      lambda p, el_b=el_b: {el_b: 1.0},
                      RECT["torso"] if cfg.get("suit") else (0.005, 0.555, 0.095, 0.605), lon=12, lat=9)
        # forearm with bulge
        fa_centers = [pe, pe + (pw - pe) * 0.28, pe + (pw - pe) * 0.66, pw]
        fa_radii = [(0.047, 0.047), (0.052, 0.050), (0.042, 0.041), (0.037, 0.037)]
        fa_radii = [(a * arm_m * hs, b * arm_m * hs) for a, b in fa_radii]
        add_tube(m, fa_centers, fa_radii, [(0.0, el_b), (0.78, el_b), (1.0, wr)],
                 RECT["torso"] if cfg.get("suit") else RECT["limbs"], radial=14,
                 v_range=(0.55, 0.92))
        if cfg.get("suit"):
            # bare hand fist (skin rect on limbs)
            add_ellipsoid(m, pw + np.array([0, -0.01, 0.045]) * hs,
                          (0.042 * hs, 0.05 * hs, 0.062 * hs), lambda p, wr=wr: {wr: 1.0},
                          (0.01, 0.56, 0.09, 0.66), lon=12, lat=9)
        else:
            add_glove(m, pw, pe, sgn, cfg, wr)

    # legs
    for side, sgn in (("L", -1), ("R", 1)):
        hip, knee, ank, toe = B[f"hip{side}"], B[f"knee{side}"], B[f"ankle{side}"], B[f"toe{side}"]
        ph, pk, pa, pt = J[f"hip{side}"], J[f"knee{side}"], J[f"ankle{side}"], J[f"toe{side}"]
        pants = cfg.get("suit")
        thigh_c = [ph, ph + (pk - ph) * 0.32, ph + (pk - ph) * 0.68, pk]
        thigh_r = [(a * leg_m * hs, b * leg_m * hs) for a, b in
                   [(0.080, 0.082), (0.084, 0.086), (0.066, 0.068), (0.053, 0.054)]]
        # shorts cover top ~38% of thigh (non-suit): two tubes
        if pants:
            add_tube(m, thigh_c, thigh_r, [(0.0, hip), (0.8, hip), (1.0, knee)],
                     RECT["shorts"], radial=14, v_range=(0.0, 1.0))
        else:
            add_tube(m, thigh_c[:2] + [ph + (pk - ph) * 0.42], thigh_r[:2] + [thigh_r[2]],
                     [(0.0, hip), (1.0, hip)], RECT["shorts"], radial=14, v_range=(0.55, 1.0))
            add_tube(m, [ph + (pk - ph) * 0.38, thigh_c[2], pk],
                     [thigh_r[2], thigh_r[2], thigh_r[3]],
                     [(0.0, hip), (0.75, hip), (1.0, knee)], RECT["limbs"], radial=14,
                     v_range=(0.5, 0.95))
        add_ellipsoid(m, pk, (0.051 * leg_m * hs,) * 3, lambda p, knee=knee: {knee: 1.0},
                      RECT["shorts"] if pants else RECT["limbs"], lon=12, lat=9)
        shin_c = [pk, pk + (pa - pk) * 0.24, pk + (pa - pk) * 0.62, pa]
        shin_r = [(a * leg_m * hs, b * leg_m * hs) for a, b in
                  [(0.054, 0.055), (0.058, 0.060), (0.045, 0.046), (0.037, 0.038)]]
        add_tube(m, shin_c, shin_r, [(0.0, knee), (0.8, knee), (1.0, ank)],
                 RECT["shorts"] if pants else RECT["limbs"], radial=14,
                 v_range=(0.05, 0.9) if pants else (0.05, 0.5))
        # shoe
        add_ellipsoid(m, pa + np.array([0, -0.032 * hs, 0.055 * hs]),
                      (0.047 * hs, 0.042 * hs, 0.122 * hs),
                      lambda p, ank=ank, toe=toe: {ank: 0.65, toe: 0.35} if p[2] > pa[2] else {ank: 1.0},
                      RECT["shoes"], lon=14, lat=10)
    return m

# --------------------------------------------------------------- painting ----
def hex2rgb(c):
    c = c.lstrip("#"); return tuple(int(c[i:i + 2], 16) for i in (0, 2, 4))

def shade(c, f):
    return tuple(max(0, min(255, int(v * f))) for v in c)

def noise_array(w, h, amp, seed=7, blur=2):
    rng = np.random.default_rng(seed)
    a = rng.random((h, w)).astype(np.float32)
    img = Image.fromarray((a * 255).astype(np.uint8)).resize((w // blur, h // blur))
    img = img.resize((w, h))
    return (np.asarray(img).astype(np.float32) / 255.0 - 0.5) * 2 * amp

def fill_rect(draw, r, color):
    draw.rectangle(rect_px(r), fill=color)

def paint_atlas(cfg, variant="base"):
    skin = hex2rgb(cfg["skin"]); rng = np.random.default_rng(hash(cfg["id"]) % 9999)
    arr = np.zeros((H, W, 3), np.float32)
    # skin limbs rect: vertical muscle shading + noise
    r = RECT["limbs"]; x0, y0, x1, y1 = [int(v) for v in rect_px(r)]
    grad = np.linspace(0.92, 1.05, y1 - y0)[:, None, None]
    arr[y0:y1, x0:x1] = np.array(skin, float) * grad
    if cfg.get("suit"):
        arr[y0:y1, x0:x1] = np.array(hex2rgb("#17181c"), float) * grad
        # white shirt cuffs near v=0.92.. (bottom of tube rect rows) painter: cuff band
        cuff_y = int(y0 + (y1 - y0) * 0.06)
        arr[y0:cuff_y, x0:x1] = (235, 235, 238)
        # hand skin block (u 0.01..0.09, v 0.56..0.66)
        hx0, hy1 = px(0.01, 0.66); hx1, hy0 = px(0.09, 0.56)
        arr[int(hy0):int(hy1), int(hx0):int(hx1)] = np.array(skin, float)
    if cfg.get("tattoo"):
        # dark tribal band painted later with draw on limbs region (forearm zone)
        pass
    # torso
    r = RECT["torso"]; x0, y0, x1, y1 = [int(v) for v in rect_px(r)]
    grad = np.linspace(1.03, 0.90, y1 - y0)[:, None, None]
    base = hex2rgb("#141519") if cfg.get("suit") else skin
    # horizontal shading: darker at u edges (sides/back wrap seams)
    uu = np.linspace(0, 1, x1 - x0)[None, :, None]
    side = 1.0 - 0.18 * np.abs(uu - 0.25) * 2 - 0.10 * np.abs(uu - 0.75) * 2
    arr[y0:y1, x0:x1] = np.array(base, float) * grad * side
    if cfg.get("suit"):
        # white shirt triangle at front center (u = 0.25 of rect => x = x0+0.25w), tie
        fx = x0 + int(0.25 * (x1 - x0))
        top_y = y0 + int(0.06 * (y1 - y0)); bot_y = y0 + int(0.52 * (y1 - y0))
        half_top = int(0.055 * (x1 - x0)); half_bot = int(0.012 * (x1 - x0))
        for yy in range(top_y, bot_y):
            t = (yy - top_y) / max(1, (bot_y - top_y))
            hw = int(half_top * (1 - t) + half_bot * t)
            arr[yy, fx - hw:fx + hw] = (238, 238, 240)
        # tie
        tie_top = y0 + int(0.10 * (y1 - y0)); tie_bot = y0 + int(0.62 * (y1 - y0))
        arr[tie_top:tie_bot, fx - 5:fx + 5] = hex2rgb(cfg.get("tie", "#5a1220"))
        # lapels shading lines
        # back text "Судья" at back center (u=0.75 of rect)
        bx = x0 + int(0.75 * (x1 - x0))
        img_tmp = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
        dr = ImageDraw.Draw(img_tmp)
        try:
            font = ImageFont.truetype(os.path.join(ROOT, "Assets/Resources/Fonts/DejaVuSans-Bold.ttf"), 92)
        except Exception:
            font = ImageFont.load_default()
        txt = "Судья"
        tw = dr.textlength(txt, font=font)
        ty = y0 + int(0.30 * (y1 - y0))
        dr.text((bx - tw / 2, ty), txt, font=font, fill=(240, 240, 245))
        arr = np.asarray(img_tmp).astype(np.float32)
    # shorts / pants
    r = RECT["shorts"]; x0, y0, x1, y1 = [int(v) for v in rect_px(r)]
    sc = hex2rgb("#101116" if cfg.get("suit") else cfg["shorts"])
    arr[y0:y1, x0:x1] = np.array(sc, float) * np.linspace(0.95, 1.05, y1 - y0)[:, None, None]
    # waistband + side stripe + logo patch
    wb = int((y1 - y0) * 0.10)
    arr[y0:y0 + wb, x0:x1] = tuple(shade(sc, 1.7)) if not cfg.get("suit") else (60, 60, 68)
    if not cfg.get("suit"):
        stripe = hex2rgb(cfg["shorts_stripe"])
        sy0 = y0 + int(0.30 * (y1 - y0)); sy1 = y1 - int(0.30 * (y1 - y0))
        sx = x0 + int(0.24 * (x1 - x0))
        arr[sy0:sy1, sx - 7:sx + 7] = stripe
        sx2 = x0 + int(0.74 * (x1 - x0))
        arr[sy0:sy1, sx2 - 7:sx2 + 7] = stripe
        # hem line near bottom of rect (v low = y1 side)
        arr[y1 - 10:y1, x0:x1] = tuple(shade(sc, 0.7))
    else:
        # pants crease lines
        for f in (0.25, 0.75):
            cx = x0 + int(f * (x1 - x0))
            arr[y0:y1, cx - 3:cx + 3] = (52, 52, 60)
    # gloves
    r = RECT["glove"]; x0, y0, x1, y1 = [int(v) for v in rect_px(r)]
    gc = hex2rgb(cfg.get("glove", "#8a1f24"))
    arr[y0:y1, x0:x1] = np.array(gc, float) * np.linspace(0.85, 1.12, y1 - y0)[:, None, None]
    # cuff band near v low (s=-1 end is v0 -> bottom rows y1)
    cuff_h = int((y1 - y0) * 0.16)
    arr[y1 - cuff_h:y1, x0:x1] = tuple(shade(gc, 0.62))
    # lace cross near cuff
    # shoes
    r = RECT["shoes"]; x0, y0, x1, y1 = [int(v) for v in rect_px(r)]
    shc = hex2rgb(cfg.get("shoes", "#22242c"))
    arr[y0:y1, x0:x1] = np.array(shc, float) * np.linspace(1.15, 0.75, y1 - y0)[:, None, None]
    arr[y1 - int((y1 - y0) * 0.18):y1, x0:x1] = (30, 30, 34)  # sole
    # beard rect base (painted with noise speckle on image pass)
    r = RECT["beard"]; x0, y0, x1, y1 = [int(v) for v in rect_px(r)]
    bc = hex2rgb(cfg.get("beard_color", "#2a2019"))
    arr[y0:y1, x0:x1] = np.array(bc, float) * 0.9
    # hair rect
    r = RECT["hair"]; x0, y0, x1, y1 = [int(v) for v in rect_px(r)]
    hc_ = hex2rgb(cfg.get("hair_color", "#1c1611"))
    arr[y0:y1, x0:x1] = np.array(hc_, float) * np.linspace(1.12, 0.8, y1 - y0)[:, None, None]
    # face base skin
    r = RECT["face"]; x0, y0, x1, y1 = [int(v) for v in rect_px(r)]
    fv = np.linspace(1.02, 0.94, y1 - y0)[:, None, None]
    fu = np.linspace(0, 1, x1 - x0)[None, :, None]
    fside = 1.0 - 0.22 * np.maximum(0, np.abs(fu - 0.5) - 0.28) * 2.2
    arr[y0:y1, x0:x1] = np.array(skin, float) * fv * fside
    # global subtle noise
    nz = noise_array(W, H, 7, seed=hash(cfg["id"] + variant) % 10_000, blur=3)
    arr += nz[:, :, None]
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    draw = ImageDraw.Draw(img, "RGBA")

    def P(u, v):
        return px(u, v)
    fr = RECT["face"]
    fu_c = fr[0] + 0.5 * (fr[2] - fr[0])          # front center u = 0.52
    def fv_at(el_frac):
        # el_frac: 0 top of head .. 1 chin bottom -> v
        return fr[3] - el_frac * (fr[3] - fr[1])
    eye_v = fv_at(0.47); brow_v = fv_at(0.40); mouth_v = fv_at(0.665); chin_v = fv_at(0.86)
    nose_v = fv_at(0.57)
    eye_du = 0.0235
    # --- beard texture (Belya / referee stubble density) ---
    if cfg.get("beard"):
        bc = cfg.get("beard_color", "#2a2019")
        bc_t = hex2rgb(bc)
        bw_frac_w = 0.36 if cfg["id"] == "referee" else 0.30
        topv = mouth_v - 0.030
        # jaw region polygon-ish: many small strokes
        rng2 = np.random.default_rng(42)
        max_half_u = (0.058 if cfg["id"] == "referee" else 0.05)
        total = 3600 if cfg["id"] == "referee" else 2100
        for _ in range(total):
            tv = rng2.random()
            shape = math.sin(math.pi * min(1.0, 0.12 + tv * 0.95)) ** 0.8
            du = (rng2.random() * 2 - 1) * max_half_u * shape
            v = topv - tv * (topv - chin_v + 0.01)
            x, y = P(fu_c + du, v)
            edgefade = max(0.25, 1.0 - (abs(du) / (max_half_u * shape + 1e-6)) ** 2)
            a = int(105 * (1 - tv * 0.35) * edgefade)
            draw.ellipse([x - 2.0, y - 1.3, x + 2.0, y + 1.3], fill=bc_t + (a,))
        # mustache above mouth
        mx, my = P(fu_c, mouth_v + 0.014)
        mw = (fr[2] - fr[0]) * W * 0.042
        draw.ellipse([mx - mw, my - 7, mx + mw, my + 6], fill=bc_t + (95,))
    # --- soft facial shading (sockets, cheeks, jaw) on blurred layer ---
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ldraw = ImageDraw.Draw(layer)
    def soft_ellipse(cu, cv, ru, rv, color, alpha):
        cx_, cy_ = P(cu, cv)
        rx_, ry_ = ru * (fr[2] - fr[0]) * W, rv * (fr[3] - fr[1]) * H
        ldraw.ellipse([cx_ - rx_, cy_ - ry_, cx_ + rx_, cy_ + ry_], fill=color + (alpha,))
    dk = shade(skin, 0.76); lt = shade(skin, 1.10)
    for sgn in (-1, 1):
        soft_ellipse(fu_c + sgn * eye_du, eye_v + 0.010, 0.30, 0.20, dk, 58)
        soft_ellipse(fu_c + sgn * eye_du * 1.9, fv_at(0.60), 0.34, 0.26, lt, 40)
        soft_ellipse(fu_c + sgn * eye_du * 2.6, fv_at(0.50), 0.30, 0.34, dk, 38)
    soft_ellipse(fu_c, fv_at(0.30), 0.55, 0.30, lt, 34)
    soft_ellipse(fu_c, fv_at(0.80), 0.52, 0.30, dk, 50)
    soft_ellipse(fu_c, fv_at(0.74), 0.34, 0.16, dk, 34)
    layer = layer.filter(ImageFilter.GaussianBlur(28))
    img = Image.alpha_composite(img.convert("RGBA"), layer).convert("RGB")
    draw = ImageDraw.Draw(img, "RGBA")
    # --- eyes ---
    iris = hex2rgb(cfg.get("eye_color", "#4a3520"))
    for sgn in (-1, 1):
        ex, ey = P(fu_c + sgn * eye_du, eye_v)
        ew, eh = 30, 12
        if variant == "angry":
            eh = 10
        if variant == "hurt":
            eh = 11
        draw.ellipse([ex - ew, ey - eh, ex + ew, ey + eh], fill=(242, 240, 235, 255))
        ix, iy = ex, ey + (3 if variant != "angry" else 1)
        draw.ellipse([ix - 10, iy - 10, ix + 10, iy + 10], fill=iris + (255,))
        draw.ellipse([ix - 5, iy - 5, ix + 5, iy + 5], fill=(12, 10, 10, 255))
        draw.ellipse([ix + 2, iy - 7, ix + 7, iy - 2], fill=(255, 255, 255, 230))
        # upper lid line
        draw.arc([ex - ew - 2, ey - eh - 6, ex + ew + 2, ey + eh + 4], start=180, end=360,
                 fill=(30, 22, 18, 255), width=5)
        if variant == "angry":
            ey2 = ey - 14
            draw.line([ex - ew - 4, ey2 - (10 if sgn < 0 else -2), ex + ew + 4, ey2 + (-2 if sgn < 0 else 10)],
                      fill=(28, 20, 16, 255), width=6)
    # --- brows ---
    brow_c = hex2rgb(cfg.get("brow_color", cfg.get("hair_color", "#241a12")))
    for sgn in (-1, 1):
        bx, by = P(fu_c + sgn * eye_du, brow_v)
        bw_, bh = 31, 7
        if variant == "angry":
            # angled down toward center
            draw.line([bx - sgn * bw_, by + 13, bx + sgn * bw_, by - 13], fill=brow_c + (235,), width=11)
        else:
            draw.line([bx - bw_, by + 2, bx - bw_ * 0.3, by - 5, bx + bw_ * 0.4, by - 4, bx + bw_, by + 3],
                      fill=brow_c + (235,), width=10)
    # --- nose shading ---
    nx, ny = P(fu_c, nose_v)
    draw.ellipse([nx - 21, ny - 58, nx - 6, ny + 30], fill=shade(skin, 0.84) + (150,))
    draw.ellipse([nx + 6, ny - 58, nx + 21, ny + 30], fill=shade(skin, 0.84) + (150,))
    draw.ellipse([nx - 5, ny - 62, nx + 5, ny - 6], fill=shade(skin, 1.10) + (130,))
    draw.ellipse([nx - 15, ny + 20, nx - 4, ny + 30], fill=shade(skin, 0.74) + (190,))
    draw.ellipse([nx + 4, ny + 20, nx + 15, ny + 30], fill=shade(skin, 0.74) + (190,))
    draw.ellipse([nx - 7, ny + 16, nx + 7, ny + 29], fill=shade(skin, 1.05) + (120,))
    # --- mouth per variant ---
    mx, my = P(fu_c, mouth_v)
    lip = shade(skin, 0.62)
    if variant == "smile":
        draw.arc([mx - 33, my - 20, mx + 33, my + 17], start=15, end=165, fill=lip + (255,), width=8)
        draw.arc([mx - 30, my - 20, mx + 30, my + 12], start=20, end=160, fill=(255, 255, 255, 235), width=7)
    elif variant == "angry":
        # gritted teeth
        draw.rectangle([mx - 27, my - 6, mx + 27, my + 9], fill=(238, 234, 228, 255), outline=(90, 60, 55, 255), width=3)
        for i in range(-2, 3):
            draw.line([mx + i * 13, my - 6, mx + i * 13, my + 10], fill=(120, 100, 95, 200), width=2)
    elif variant == "hurt":
        draw.arc([mx - 26, my - 12, mx + 26, my + 18], start=200, end=330, fill=lip + (255,), width=7)
        # swollen lower lip
        draw.ellipse([mx - 14, my + 9, mx + 16, my + 20], fill=shade(skin, 0.8) + (160,))
    else:
        draw.line([mx - 24, my + 2, mx + 24, my + 2], fill=lip + (230,), width=5)
        draw.line([mx - 17, my - 3, mx + 17, my - 3], fill=shade(skin, 0.85) + (140,), width=3)
    # --- scar (Shram): jagged line across left cheek (viewer right of face center? fighter left = sgn +) ---
    if cfg.get("scar"):
        s_points = []
        u0s, v0s = fu_c + 0.034, fv_at(0.52)
        u1s, v1s = fu_c + 0.004, fv_at(0.68)
        for i in range(17):
            t = i / 16
            u = u0s + (u1s - u0s) * t + (0.0011 if i % 2 else -0.0011)
            v = v0s + (v1s - v0s) * t
            s_points.append(P(u, v))
        draw.line(s_points, fill=(126, 58, 52, 255), width=11)
        draw.line(s_points, fill=(232, 190, 178, 255), width=5)
    # --- hurt extras: bruised eye + cut brow ---
    if variant == "hurt":
        ex, ey = P(fu_c + eye_du, eye_v)
        for rr, al in ((66, 110), (48, 130), (30, 120)):
            draw.ellipse([ex - rr, ey - rr * 0.72, ex + rr, ey + rr * 0.72], fill=(96, 62, 130, al))
        bx, by = P(fu_c - eye_du, brow_v + 0.004)
        draw.line([bx - 26, by - 4, bx + 24, by + 2], fill=(150, 40, 36, 255), width=6)
        draw.line([bx + 8, by + 1, bx + 10, by + 16], fill=(150, 40, 36, 220), width=4)
    # --- hair streak (Belya white round strand) ---
    if cfg.get("hair_streak"):
        hr_ = RECT["hair"]
        sx, sy = px(hr_[0] + 0.56 * (hr_[2] - hr_[0]), hr_[3] - 0.30 * (hr_[3] - hr_[1]))
        srr = 54
        draw.ellipse([sx - srr, sy - srr, sx + srr, sy + srr], fill=(238, 238, 240, 255))
        draw.ellipse([sx - srr * 0.7, sy - srr * 0.8, sx + srr * 0.5, sy + srr * 0.6], fill=(255, 255, 255, 220))
    # beard strand noise
    if cfg.get("beard"):
        br = RECT["beard"]; bx0, by0, bx1, by1 = rect_px(br)
        rng3 = np.random.default_rng(77)
        bc_base = hex2rgb(cfg.get("beard_color", "#2a2019"))
        for _ in range(2600):
            xx = rng3.uniform(bx0, bx1); yy = rng3.uniform(by0, by1)
            ln = rng3.uniform(4, 11)
            tone = rng3.uniform(0.55, 1.5)
            cc = tuple(max(0, min(255, int(c * tone))) for c in bc_base)
            draw.line([xx, yy, xx + rng3.uniform(-2, 2), yy + ln], fill=cc + (int(rng3.uniform(90, 200)),), width=2)
    # glove brand patch + laces
    if not cfg.get("suit"):
        r = RECT["glove"]; gx0, gy0, gx1, gy1 = rect_px(r)
        cxg, cyg = (gx0 + gx1) // 2, (gy0 + gy1) // 2
        draw.rectangle([cxg - 60, cyg - 26, cxg + 60, cyg + 26], fill=(240, 238, 232, 230))
        try:
            f2 = ImageFont.truetype(os.path.join(ROOT, "Assets/Resources/Fonts/DejaVuSans-Bold.ttf"), 34)
        except Exception:
            f2 = ImageFont.load_default()
        draw.text((cxg - 52, cyg - 18), "NRMDG", font=f2, fill=(24, 24, 28, 255))
        # laces near cuff (bottom rows)
        for i in range(6):
            lx = gx0 + int((i + 0.5) * (gx1 - gx0) / 6)
            draw.line([lx - 14, gy1 - 46, lx + 14, gy1 - 30], fill=(235, 232, 225, 220), width=6)
            draw.line([lx - 14, gy1 - 30, lx + 14, gy1 - 46], fill=(235, 232, 225, 220), width=6)
    if cfg.get("tattoo"):
        r = RECT["limbs"]; lx0, ly0, lx1, ly1 = rect_px(r)
        # tribal band across forearm v-zone (painted rows)
        ty = int(ly0 + (ly1 - ly0) * 0.30)
        for i in range(9):
            tx = lx0 + int(i * (lx1 - lx0) / 9)
            draw.polygon([(tx, ty + 34), (tx + 22, ty - 30), (tx + 44, ty + 34)], fill=(32, 28, 34, 210))
    img = img.filter(ImageFilter.GaussianBlur(0.7))
    return img

# ---------------------------------------------------------------- export -----
def smooth_normals(pos, tris):
    n = np.zeros((len(pos), 3))
    P = np.array(pos)
    for a, b, c in tris:
        fn = np.cross(P[b] - P[a], P[c] - P[a])
        n[a] += fn; n[b] += fn; n[c] += fn
    ln = np.linalg.norm(n, axis=1, keepdims=True); ln[ln == 0] = 1
    return n / ln

def write_bytes(m, path, hs):
    J = scaled_joints(hs)
    parents = {n: p for n, p, _ in BONES}
    with open(path, "wb") as f:
        f.write(b"NMESH1\0\0")
        f.write(struct.pack("<III", 1, len(BONES), len(m.pos)))
        f.write(struct.pack("<I", len(m.tris)))
        for name, par, _ in BONES:
            nb = name.encode()
            f.write(struct.pack("<B", len(nb))); f.write(nb)
            f.write(struct.pack("<i", par))
            lp = J[name] if par < 0 else (J[name] - J[BONES[par][0]])
            f.write(struct.pack("<3f", *lp))
            f.write(struct.pack("<4f", 0, 0, 0, 1))
        for i, p in enumerate(m.pos):
            bi, bw_ = m.bw[i]
            f.write(struct.pack("<3f", *p))
            f.write(struct.pack("<2f", *m.uv[i]))
            f.write(struct.pack("<4B", *bi))
            f.write(struct.pack("<4f", *bw_))
        idx = np.array(m.tris, np.int32).ravel()
        f.write(idx.astype("<i4").tobytes())

def write_obj(m, path, tex_name, hs):
    nor = smooth_normals(m.pos, m.tris)
    with open(path, "w") as f:
        f.write(f"mtllib {os.path.basename(path).replace('.obj', '.mtl')}\n")
        for p in m.pos: f.write(f"v {p[0]:.5f} {p[1]:.5f} {p[2]:.5f}\n")
        for u, v in m.uv: f.write(f"vt {u:.5f} {v:.5f}\n")
        for n_ in nor: f.write(f"vn {n_[0]:.5f} {n_[1]:.5f} {n_[2]:.5f}\n")
        f.write("usemtl body\n")
        for a, b, c in m.tris:
            f.write(f"f {a+1}/{a+1}/{a+1} {b+1}/{b+1}/{b+1} {c+1}/{c+1}/{c+1}\n")
    with open(path.replace(".obj", ".mtl"), "w") as f:
        f.write("newmtl body\nKa 1 1 1\nKd 1 1 1\nKs 0.25 0.25 0.25\nmap_Kd " + tex_name + "\n")

CHARACTERS = [
    dict(id="belya", display="Беля", hs=0.98, arm=0.80, leg=0.86, torso=0.88, headw=0.97,
         skin="#c99b78", hair="long", hair_color="#17110c", hair_thick=1.07,
         brow_color="#17110c", eye_color="#3b2716",
         beard=(2.02, 0.92), beard_color="#211912",
         glove="#e8e6e0", shorts="#20242e", shorts_stripe="#d8d8dc", shoes="#e8e6e0",
         hair_streak=True),
    dict(id="shram", display="Шрам", hs=0.96, arm=1.26, leg=1.08, torso=1.16, headw=1.06,
         skin="#cf9a72", hair="short", hair_color="#c8a24a", hair_thick=1.04,
         brow_color="#8a6a2c", eye_color="#5b6e7d",
         glove="#a01e26", shorts="#5e141c", shorts_stripe="#e8c33c", shoes="#1c1e24",
         scar=True, tattoo=True),
    dict(id="seriy", display="Серый", hs=1.00, arm=1.0, leg=1.0, torso=1.0, headw=1.0,
         skin="#cfa07c", hair="short", hair_color="#8d8d90", hair_thick=1.045,
         brow_color="#6e6e72", eye_color="#54604f",
         glove="#23356e", shorts="#1d2c56", shorts_stripe="#c8ccd4", shoes="#8e1f28"),
    dict(id="referee", display="Судья", hs=1.01, arm=1.02, leg=1.0, torso=1.08, headw=1.02,
         skin="#c69771", hair="bald", hair_color="#777777",
         brow_color="#7a7a7c", eye_color="#3a2a1c",
         beard=(1.98, 0.97), beard_color="#8b8b8e",
         suit=True, tie="#4a1020", shoes="#121216"),
]

def main():
    for cfg in CHARACTERS:
        print("building", cfg["id"])
        m = build_character(cfg)
        write_bytes(m, os.path.join(MODELS_DIR, cfg["id"] + ".bytes"), cfg["hs"])
        variants = ["base", "angry"] if cfg["id"] == "referee" else ["base", "hurt", "angry", "smile"]
        for var in variants:
            img = paint_atlas(cfg, var)
            name = cfg["id"] + ("" if var == "base" else "_" + var) + ".png"
            img.save(os.path.join(TEX_DIR, name), optimize=True)
            print("  tex", name, len(m.pos), "verts")
        write_obj(m, os.path.join(OBJ_DIR, cfg["id"] + ".obj"), cfg["id"] + ".png", cfg["hs"])
        J = scaled_joints(cfg["hs"])
        skel = {"bones": [{"name": n, "parent": p, "pos": [float(x) for x in J[n]]} for n, p, _ in BONES]}
        with open(os.path.join(OBJ_DIR, cfg["id"] + "_skeleton.json"), "w") as f:
            json.dump(skel, f, indent=1)

if __name__ == "__main__":
    main()
