"""Draws the bunny from every angle. The body is sculpted in 3D from ellipsoids blended together, the coat is
painted once in the neutral pose, then every frame is drawn again with pen strokes on top.
Axes: x forward, y to its left, z up."""
import numpy as np, math
from numba import njit, prange
import skia

def rot(yaw=0, pitch=0, roll=0):
    a, b, c = np.radians([yaw, pitch, roll])
    Rz = np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])
    Ry = np.array([[math.cos(b), 0, -math.sin(b)], [0, 1, 0], [math.sin(b), 0, math.cos(b)]])  # pitch > 0: nose up
    Rx = np.array([[1, 0, 0], [0, math.cos(c), -math.sin(c)], [0, math.sin(c), math.cos(c)]])
    return Rz @ Ry @ Rx

def axis_frame(a, b):
    """Rotation whose z axis goes from a to b."""
    d = np.asarray(b, float) - np.asarray(a, float); n = np.linalg.norm(d); z = d / n
    y = np.array([0, 1.0, 0]) - z * z[1]
    if np.linalg.norm(y) < 1e-3: y = np.array([1.0, 0, 0]) - z * z[0]
    y /= np.linalg.norm(y); x = np.cross(y, z)
    return np.stack([x, y, z], 1), n

RUMP, BELLY, SHOULDER, NECK, HEAD, MUZZLE, CHEEK_L, CHEEK_R, EAR_L, EAR_R, THIGH_L, THIGH_R, FOOT_L, FOOT_R, ARM_L, ARM_R, PAW_L, PAW_R, TAIL = range(19)
SOFTNESS = np.array([3.2, 3.2, 3.2, 3.0, 2.4, 1.6, 1.6, 1.6, 0.7, 0.7, 1.9, 1.9, 0.9, 0.9, 1.5, 1.5, 0.9, 0.9, 1.0])

NEUTRAL = dict(rump=(-6.2, 0, 7.6), rump_a=0., belly=(-0.5, 0, 7.0), shoulder=(4.6, 0, 7.4), neck=(7.6, 0, 9.6), head=(10.4, 0, 13.8),
              head_r=(0., -8., 0.), length=1.0, ear_l=(14., 14.), ear_r=(-14., 14.), thigh=(-5.6, 5.0), thigh_a=0.,
              foot_l=((-7.0, 4.9, 1.2), (0.2, 5.3, 1.1)), foot_r=((-7.0, -4.9, 1.2), (0.2, -5.3, 1.1)),
              arm_l=((6.0, 2.6, 5.6), (8.2, 2.5, 1.5)), arm_r=((6.0, -2.6, 5.6), (8.2, -2.5, 1.5)), tail=(-14.0, 0, 8.4), eye=1.0)

K = 1.13  # head scale, slightly larger than life for a cute look
def shapes(p):
    """Turns a pose into ellipsoids: centers, rotations, radii."""
    C, R, A = [None] * 19, [None] * 19, [None] * 19
    L = p['length']; I = np.eye(3)
    C[RUMP], R[RUMP], A[RUMP] = p['rump'], rot(0, p['rump_a']), (8.0 * L, 6.4, 7.0)
    m = np.asarray(p['shoulder'], float) - np.asarray(p['rump'], float)
    slope = math.degrees(math.atan2(m[2], math.hypot(m[0], m[1]))); heading = math.degrees(math.atan2(m[1], m[0]))
    C[BELLY], R[BELLY], A[BELLY] = p['belly'], rot(heading, slope), (7.6 * L, 5.6, 5.9)
    C[SHOULDER], R[SHOULDER], A[SHOULDER] = p['shoulder'], rot(heading, slope * 0.8), (5.6, 5.0, 5.7)
    n = np.asarray(p['head'], float) - np.asarray(p['shoulder'], float)
    C[NECK], R[NECK], A[NECK] = p['neck'], rot(math.degrees(math.atan2(n[1], n[0])) if math.hypot(n[0], n[1]) > 1 else 0, 0), (4.0, 3.9, 4.5)
    T = rot(*p['head_r']); t = np.asarray(p['head'], float)
    def h(x, y, z): return t + T @ (np.array([x, y, z]) * K)
    def kk(*a): return tuple(v * K for v in a)
    C[HEAD], R[HEAD], A[HEAD] = t, T, kk(5.7, 5.2, 5.2)
    C[MUZZLE], R[MUZZLE], A[MUZZLE] = h(4.1, 0, -1.6), T, kk(2.7, 2.8, 2.35)
    C[CHEEK_L], R[CHEEK_L], A[CHEEK_L] = h(1.0, 2.6, -1.9), T, kk(3.4, 2.6, 3.0)
    C[CHEEK_R], R[CHEEK_R], A[CHEEK_R] = h(1.0, -2.6, -1.9), T, kk(3.4, 2.6, 3.0)
    for i, s, o in ((EAR_L, 1, p['ear_l']), (EAR_R, -1, p['ear_r'])):
        ec, ar = np.radians(o)  # spread, backward tilt
        d = np.array([-math.sin(ar) * math.cos(ec), math.sin(ec), math.cos(ar) * math.cos(ec)])
        # ear x axis = towards the open side
        z = d; x = np.array([1., 0.45 * s, 0]); x -= z * (x @ z); x /= np.linalg.norm(x); y = np.cross(z, x)
        C[i] = h(*(np.array(p.get('ear_base', {}).get(s, (-1.6, 2.2 * s, 3.8))) + d * 4.3)); R[i] = T @ np.stack([x, y, z], 1); A[i] = kk(1.0, 2.25, 5.1)
    cx, cz = p['thigh']
    for i, s in ((THIGH_L, 1), (THIGH_R, -1)):
        C[i], R[i], A[i] = (cx, 4.5 * s, cz), rot(0, p['thigh_a']), (5.2, 2.9, 4.7)
    for i, k, r in ((FOOT_L, 'foot_l', 1.35), (FOOT_R, 'foot_r', 1.35), (ARM_L, 'arm_l', 1.75), (ARM_R, 'arm_r', 1.75)):
        a, b = p[k]; M, n = axis_frame(a, b); C[i] = (np.asarray(a, float) + np.asarray(b, float)) / 2; R[i] = M; A[i] = (r * 0.95, r * 1.1, n / 2 + r * 0.8)
    for i, k in ((PAW_L, 'arm_l'), (PAW_R, 'arm_r')):
        a, b = np.asarray(p[k][0], float), np.asarray(p[k][1], float); u = (b - a) / np.linalg.norm(b - a)
        av = np.array([1., 0, 0]) if u[2] < -0.75 else u
        C[i], R[i], A[i] = b + av * 0.6, axis_frame(b, b + av)[0], (1.25, 1.45, 1.9)
    C[TAIL], R[TAIL], A[TAIL] = p['tail'], I, (2.3, 2.0, 2.5)
    return np.array(C, float), np.array(R, float), np.array(A, float)

@njit(fastmath=True)
def dist(x, y, z, C, R, A, F):
    d = 1e9
    for i in range(len(C)):
        a = x - C[i, 0]; b = y - C[i, 1]; c = z - C[i, 2]
        u = (R[i, 0, 0] * a + R[i, 1, 0] * b + R[i, 2, 0] * c) / A[i, 0]
        v = (R[i, 0, 1] * a + R[i, 1, 1] * b + R[i, 2, 1] * c) / A[i, 1]
        w = (R[i, 0, 2] * a + R[i, 1, 2] * b + R[i, 2, 2] * c) / A[i, 2]
        k0 = math.sqrt(u * u + v * v + w * w) + 1e-9
        k1 = math.sqrt((u / A[i, 0]) ** 2 + (v / A[i, 1]) ** 2 + (w / A[i, 2]) ** 2) + 1e-9
        e = k0 * (k0 - 1.0) / k1
        k = F[i]; h = max(k - abs(d - e), 0.0) / k
        d = min(d, e) - h * h * k * 0.25
    return d

@njit(parallel=True, fastmath=True)
def cast_rays(N, scale, ox, oy, D, U, V, C, R, A, F):
    """Orthographic ray casting. Returns position and depth."""
    P = np.full((N, N, 4), np.nan)
    for j in prange(N):
        for i in range(N):
            sx = (i + 0.5) / scale - ox; sy = oy - (j + 0.5) / scale
            px = U[0] * sx + V[0] * sy - D[0] * 60; py = U[1] * sx + V[1] * sy - D[1] * 60; pz = U[2] * sx + V[2] * sy - D[2] * 60
            t = 0.0
            for _ in range(90):
                d = dist(px + D[0] * t, py + D[1] * t, pz + D[2] * t, C, R, A, F)
                if d < 0.02:
                    P[j, i, 0] = px + D[0] * t; P[j, i, 1] = py + D[1] * t; P[j, i, 2] = pz + D[2] * t; P[j, i, 3] = t; break
                t += d * 0.85
                if t > 120: break
    return P

@njit(parallel=True, fastmath=True)
def to_neutral(P, C, R, A, C0, R0):
    """Brings points of the current pose back to the neutral pose (each shape carries its own skin)."""
    n = len(P); Q = np.empty((n, 3)); W = np.empty(n, np.int64)
    for q in prange(n):
        s = 0.0; x = y = z = 0.0; best = -1.0; bi = 0
        for i in range(len(C)):
            a = P[q, 0] - C[i, 0]; b = P[q, 1] - C[i, 1]; c = P[q, 2] - C[i, 2]
            u = R[i, 0, 0] * a + R[i, 1, 0] * b + R[i, 2, 0] * c; v = R[i, 0, 1] * a + R[i, 1, 1] * b + R[i, 2, 1] * c; w = R[i, 0, 2] * a + R[i, 1, 2] * b + R[i, 2, 2] * c
            k = math.sqrt((u / A[i, 0]) ** 2 + (v / A[i, 1]) ** 2 + (w / A[i, 2]) ** 2)
            g = math.exp(-7.0 * max(k - 0.6, 0.0))
            if g > best: best = g; bi = i
            s += g
            x += g * (C0[i, 0] + R0[i, 0, 0] * u + R0[i, 0, 1] * v + R0[i, 0, 2] * w)
            y += g * (C0[i, 1] + R0[i, 1, 0] * u + R0[i, 1, 1] * v + R0[i, 1, 2] * w)
            z += g * (C0[i, 2] + R0[i, 2, 0] * u + R0[i, 2, 1] * v + R0[i, 2, 2] * w)
        Q[q, 0] = x / s; Q[q, 1] = y / s; Q[q, 2] = z / s; W[q] = bi
    return Q, W

C0, R0, A0 = shapes(NEUTRAL)
def normals(P, C, R, A):
    e = 0.05; g = []
    for ax in range(3):
        d = np.zeros(3); d[ax] = e
        g.append(field(P + d, C, R, A) - field(P - d, C, R, A))
    n = np.stack(g, 1); return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-9)
@njit(parallel=True, fastmath=True)
def _field(P, C, R, A, F):
    o = np.empty(len(P))
    for i in prange(len(P)): o[i] = dist(P[i, 0], P[i, 1], P[i, 2], C, R, A, F)
    return o
def field(P, C, R, A): return _field(P, C, R, A, SOFTNESS)

# ---------------------------------------------------------------- coat, painted in the neutral pose
def h2(*c): return np.array(c, float) / 255
BLACK, CHARCOAL, GREY, ASH = h2(44, 42, 46), h2(68, 65, 70), h2(112, 108, 112), h2(158, 151, 148)
CREAM, PEACH, SAND, PINK, INNER_EAR = h2(247, 230, 205), h2(238, 206, 172), h2(201, 170, 138), h2(222, 150, 142), h2(176, 134, 128)

def noise(P, f, g=0):
    x, y, z = (P * f).T
    return (np.sin(x * 1.7 + 1.3 * np.sin(y * 1.1 + g) + g) + np.sin(y * 2.1 + 1.7 * np.sin(z * 1.3 - g)) + np.sin(z * 1.9 + 1.5 * np.sin(x * 0.9 + 2 * g))) / 3
def ramp(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return (t * t * (3 - 2 * t))[:, None]
def mix(a, b, t): return a * (1 - t) + b * t

def coat(Q, W, stroke=None):
    """Color of every point: charcoal back, full peach collar, dark head, off-center blaze, cream muzzle and feet."""
    x, y, z = Q.T; n1, n2, n3 = noise(Q, 0.55), noise(Q, 1.5, 2), noise(Q, 3.2, 5)
    # back and sides
    c = np.tile(CHARCOAL, (len(Q), 1)); c = mix(c, BLACK, ramp(9, 13.5, z + 1.5 * n1) * 0.75)
    band = 0.45 * np.sin(x * 0.9 + 2.6 * n1 + 0.8 * n2) + 0.9 * noise(Q * np.array([1.0, 0.7, 0.45]), 0.95, 3); c = mix(c, GREY, ramp(-0.2, 0.9, band + 0.5 * n2) * 0.6); c = mix(c, ASH, ramp(0.45, 1.1, band + 0.5 * n3) * 0.35); c = mix(c, SAND, ramp(0.35, 0.9, n1) * ramp(-9, -2, x) * 0.45)
    c = mix(c, ASH, (1 - ramp(1.5, 5.5, z + n2)) * 0.6)
    # collar
    border = 1.6 + 0.9 * n2 + 0.35 * n3
    collar = ramp(border - 0.7, border + 0.7, x + 0.10 * (z - 7)); pc = mix(np.tile(PEACH, (len(Q), 1)), CREAM, ramp(-0.3, 0.6, n1 + 0.3 * n3))
    c = np.where((W <= NECK)[:, None] | (W == ARM_L)[:, None] | (W == ARM_R)[:, None], mix(c, pc, collar), c)
    # legs
    grey_leg = mix(np.tile(ASH, (len(Q), 1)), CHARCOAL, ramp(-0.1, 0.5, n3 + 0.5 * n2))
    m = np.isin(W, (ARM_R, PAW_R))[:, None]; c = np.where(m, mix(c, mix(grey_leg, CREAM, (1 - ramp(0.8, 2.2, z)) * 0.5), 1 - ramp(3.6, 5.6, z + n2)), c)
    m = np.isin(W, (ARM_L, PAW_L))[:, None]; c = np.where(m, mix(c, CREAM, 1 - ramp(3, 6, z)), c)
    m = np.isin(W, (FOOT_L, FOOT_R))[:, None]; c = np.where(m, mix(mix(np.tile(SAND, (len(Q), 1)), ASH, ramp(-.2, .6, n3)), CREAM, ramp(-5.5, -2.5, x + n2)), c)
    c = np.where((W == TAIL)[:, None], np.where((z < 7.4)[:, None], mix(np.tile(CHARCOAL, (len(Q), 1)), ASH, 0.5), BLACK), c)
    # head, in its own frame
    t = (Q - C0[HEAD]) @ R0[HEAD] / K; u, v, w = t.T
    tt = np.tile(BLACK, (len(Q), 1)); tt = mix(tt, CHARCOAL, ramp(-0.3, 0.6, n2)); tt = mix(tt, GREY, ramp(0.25, 0.8, n3) * 0.45)
    tt = mix(tt, GREY, ramp(1.4, 3.6, np.abs(v)) * (1 - ramp(-2.2, -0.2, w)) * 0.5)
    def patch(cv, cw, rv, rw, blur=0.22, a=0.0):
        ca, sa = math.cos(a), math.sin(a); dv, dw = v - cv, w - cw
        r = np.sqrt(((dv * ca + dw * sa) / rv) ** 2 + ((-dv * sa + dw * ca) / rw) ** 2) + 0.12 * n3
        return (1 - ramp(1 - blur, 1 + blur, r)) * (u > 0.3)[:, None]
    tt = mix(tt, CREAM, patch(0.85, 2.9, 1.5, 2.1, a=-0.3))                      # blaze
    tt = mix(tt, CREAM, patch(1.5, 0.3, 0.75, 1.8, 0.4, a=0.3) * 0.9)              # thin line towards the left eye
    tt = mix(tt, CREAM, patch(0.0, -1.1, 2.7, 1.9)); tt = mix(tt, PEACH, patch(0.1, -0.6, 1.1, 1.5, 0.5) * 0.75)  # muzzle
    tt = mix(tt, CREAM, patch(-2.4, -0.6, 1.2, 0.9, 0.4) * 0.8)                    # below the right eye
    tt = mix(tt, CHARCOAL, patch(0.0, -3.7, 2.2, 0.7, 0.4) * 0.45)
    c = np.where(np.isin(W, (HEAD, MUZZLE, CHEEK_L, CHEEK_R))[:, None], tt, c)
    # ears
    for i in (EAR_L, EAR_R):
        o = (Q - C0[i]) @ R0[i]; outer = mix(mix(np.tile(CHARCOAL, (len(Q), 1)), BLACK, ramp(-1, 4, o[:, 2])), ASH, ramp(0.2, 0.8, n3 + (0.35 if i == EAR_L else -0.1)) * 0.55)
        inner = (ramp(0.1, 0.35, o[:, 0])) * (1 - ramp(0.62, 0.86, np.sqrt((o[:, 1] / 2.3) ** 2 + ((o[:, 2] + 0.2) / 5.9) ** 2)))
        c = np.where((W == i)[:, None], mix(outer, mix(np.tile(INNER_EAR, (len(Q), 1)), CHARCOAL, ramp(1.5, 4.5, o[:, 2]) * 0.35), inner), c)
    return c

# ---------------------------------------------------------------- fur: strokes attached to the skin
def sow_fur(n=9000, seed=4):
    r = np.random.default_rng(seed); P = r.uniform((-17, -8, 0), (18, 8, 26), (400000, 3))
    P = P[np.abs(field(P, C0, R0, A0)) < 0.35]
    for _ in range(3): P = P - normals(P, C0, R0, A0) * field(P, C0, R0, A0)[:, None]
    P = P[r.permutation(len(P))[:n]]; Q, W = to_neutral(P, C0, R0, A0, C0, R0)
    d = np.tile(np.array([-1., 0, -0.35]), (len(P), 1)); d[np.isin(W, (EAR_L, EAR_R))] = (-0.1, 0, 1)
    d[np.isin(W, (ARM_L, ARM_R, PAW_L, PAW_R))] = (0.1, 0, -1); d[W == HEAD] = (-1, 0, 0.25)
    d += r.normal(0, 0.16, d.shape); N = normals(P, C0, R0, A0); d -= N * (d * N).sum(1, keepdims=True); d /= np.linalg.norm(d, axis=1, keepdims=True)
    return P, W, d, r.uniform(0.7, 1.7, len(P)), r.normal(0, 1, len(P)), coat(P, W)
FUR = None

# ---------------------------------------------------------------- drawing one frame
SIZE, SS = 200, 3
def draw(pose, heading, elev=34., size=SIZE, unit=4.1, ground=0.70):
    """heading: running direction on screen, 0 is right, 90 is down (towards the viewer)."""
    global FUR
    if FUR is None: FUR = sow_fur()
    p = {**NEUTRAL, **pose}; C, R, A = shapes(p); N = size * SS; scale = unit * SS * size / SIZE
    Bz = rot(*p.get('twist', (0, 0, 0))); pv = np.array([0, 0, 8.0]); C = (C - pv) @ Bz.T + pv; R = np.einsum('ij,njk->nik', Bz, R); lift = p.get('lift', 0.); C[:, 2] += lift
    Z = rot(-heading); C = C @ Z.T; R = np.einsum('ij,njk->nik', Z, R)
    e = math.radians(elev); D = np.array([0, math.cos(e), -math.sin(e)]); U = np.array([1., 0, 0]); V = np.array([0, math.sin(e), math.cos(e)])
    ox = SIZE / 2 / unit; oy = SIZE * ground / unit
    H = cast_rays(N, scale, ox, oy, D, U, V, C, R, A, SOFTNESS); mask = ~np.isnan(H[..., 0])
    P = H[mask][:, :3]; Q, W = to_neutral(P, C, R, A, C0, R0); n = normals(P, C, R, A); alb = coat(Q, W)
    light = n @ np.array([-0.35, -0.45, 0.82]); ao = np.clip((P[:, 2] - lift + 1.5) / 7, 0.0, 1)
    shade = np.clip((light + 0.30) / 0.42, 0, 1); shade = shade * shade * (3 - 2 * shade)
    f = (0.80 + 0.20 * shade) * (0.90 + 0.10 * ao); tint = np.array([1.0, 0.985, 1.02]) ** (1 - shade)[:, None]
    color = np.clip(alb * f[:, None] * tint + 0.035 * shade[:, None], 0, 1)
    img = np.zeros((N, N, 4), np.uint8); img[mask, :3] = (color * 255).astype(np.uint8); img[mask, 3] = 255
    surf = skia.Surface(N, N); cv = surf.getCanvas(); cv.clear(0)
    # ground shadow
    body = np.array([(p['rump'][0] + p['shoulder'][0]) / 2, 0, 0]) @ Z.T; lg = abs(p['shoulder'][0] - p['rump'][0]) / 2 + 8.2
    def project(q): q = np.atleast_2d(q); return np.stack([(q @ U + ox) * scale, (oy - q @ V) * scale], 1)
    a = math.radians(heading); s0 = project(body)[0]; rx = math.hypot(lg * math.cos(a), 6.2 * math.sin(a)) * scale; ry = math.hypot(lg * math.sin(a), 6.2 * math.cos(a)) * scale * math.sin(e); vol = min(1, lift / 9); rx *= 1 - .28 * vol; ry *= 1 - .28 * vol
    po = skia.Paint(AntiAlias=True, Color=skia.Color(38, 40, 66, int(66 - 26 * vol)), MaskFilter=skia.MaskFilter.MakeBlur(skia.kNormal_BlurStyle, 1.0 * scale / 3))
    cv.drawOval(skia.Rect.MakeLTRB(s0[0] - rx + scale * .5, s0[1] - ry + scale * .3, s0[0] + rx + scale * 1.1, s0[1] + ry + scale * .6), po)
    bunny_img = skia.Image.fromarray(img, colorType=skia.kRGBA_8888_ColorType)
    layer = skia.Surface(N, N); k = layer.getCanvas(); k.clear(0); k.drawImage(bunny_img, 0, 0)
    # inner outlines: depth breaks
    depth = np.where(mask, H[..., 3], 1e3); dx = np.abs(np.diff(depth, axis=1, prepend=depth[:, :1])); dy = np.abs(np.diff(depth, axis=0, prepend=depth[:1]))
    edges = ((np.maximum(dx, dy) > 1.1) & (np.maximum(dx, dy) < 60) & mask)
    from scipy.ndimage import gaussian_filter, maximum_filter
    b = np.clip(gaussian_filter(maximum_filter(edges.astype(float), 3), 1.1), 0, 1) * 0.55; lb = np.zeros((N, N, 4), np.uint8); lb[..., 0], lb[..., 1], lb[..., 2] = 34, 28, 32; lb[..., 3] = (b * 255 * mask).astype(np.uint8)
    k.drawImage(skia.Image.fromarray(lb, colorType=skia.kRGBA_8888_ColorType), 0, 0)
    # fur
    Pg, Wg, dg, lo, va, cg = FUR
    loc = np.einsum('nji,nj->ni', R0[Wg], Pg - C0[Wg]); Pp = C[Wg] + np.einsum('nij,nj->ni', R[Wg], loc)
    dl = np.einsum('nji,nj->ni', R0[Wg], dg); dd = np.einsum('nij,nj->ni', R[Wg], dl)
    for _ in range(2): Pp = Pp - normals(Pp, C, R, A) * field(Pp, C, R, A)[:, None]
    ng = normals(Pp, C, R, A); face = -(ng @ D); S = project(Pp); E = project(Pp + dd * lo[:, None])
    ix = np.clip(S.astype(int), 0, N - 1); vis = (face > 0.12) & mask[ix[:, 1], ix[:, 0]] & (np.abs((Pp + D * -0 ) @ D + 60 - H[ix[:, 1], ix[:, 0], 3]) < 0.9)
    lg_ = np.clip((ng @ np.array([-0.35, -0.45, 0.82]) + 0.30) / 0.42, 0, 1)
    for i in np.nonzero(vis)[0]:
        c = cg[i]; is_light = c.mean() > 0.6; amp = 0.035 if is_light else 0.075
        cc = np.clip(c * (0.82 + 0.18 * lg_[i]) + (amp * va[i] if not is_light else -abs(va[i]) * amp) * np.array([1, .97, .92]), 0, 1); w_ = (0.17 if Wg[i] in (HEAD, MUZZLE, CHEEK_L, CHEEK_R) else 0.22) * scale
        pt = skia.Paint(AntiAlias=True, Style=skia.Paint.kStroke_Style, StrokeWidth=w_, StrokeCap=skia.Paint.kRound_Cap, Color4f=skia.Color4f(*map(float, cc), 0.55))
        kf = 0.55 if Wg[i] in (HEAD, MUZZLE, CHEEK_L, CHEEK_R) else 1.0
        tip = np.clip((S[i] + (E[i] - S[i]) * kf).astype(int), 0, N - 1)
        if not mask[tip[1], tip[0]]: kf *= 0.35
        k.drawLine(float(S[i, 0]), float(S[i, 1]), float(S[i, 0] + (E[i, 0] - S[i, 0]) * kf), float(S[i, 1] + (E[i, 1] - S[i, 1]) * kf), pt)
    draw_face(k, p, C, R, A, D, project, scale, H, mask, N)
    if p.get('leaf'): leaf(k, p['leaf'], C, R, D, project, scale)
    final = np.array(layer.makeImageSnapshot().toarray(colorType=skia.kRGBA_8888_ColorType))
    # light rim around the silhouette
    from scipy.ndimage import distance_transform_edt
    al = final[..., 3] > 100; dt = distance_transform_edt(~al); rim = np.clip((0.62 * scale - dt) / 1.5 + 0.5, 0, 1); rim_img = np.zeros((N, N, 4), np.uint8); rim_img[..., :3] = (255, 249, 238); rim_img[..., 3] = (rim * 245).astype(np.uint8)
    cv.drawImage(skia.Image.fromarray(rim_img, colorType=skia.kRGBA_8888_ColorType), 0, 0); cv.drawImage(skia.Image.fromarray(final, colorType=skia.kRGBA_8888_ColorType), 0, 0)
    from PIL import Image
    o = np.array(surf.makeImageSnapshot().toarray(colorType=skia.kRGBA_8888_ColorType))
    f4 = o.astype(float); f4[..., :3] *= f4[..., 3:] / 255; f4 = f4.reshape(size, SS, size, SS, 4).mean((1, 3)); al = np.maximum(f4[..., 3:], 1e-6); f4[..., :3] = f4[..., :3] * 255 / al
    return Image.fromarray(np.clip(f4 + 0.5, 0, 255).astype(np.uint8), 'RGBA')

def leaf(k, length, C, R, D, project, scale):
    """A dandelion leaf held in the mouth. It gets shorter as the bunny nibbles."""
    T, t = R[HEAD], C[HEAD]; b = t + T @ (np.array([6.6, 0.2, -2.6]) * K)
    d = T @ np.array([0.5, 0.75, 0]) + np.array([0, 0, -0.45]); d /= np.linalg.norm(d); c = np.cross(d, D); c /= np.linalg.norm(c)  # always facing the viewer
    L = 9.0 * length; g, dr = [], []
    for i in range(13):
        u = i / 12; x = L * u; l = (0.35 + 1.55 * math.sin(math.pi * min(1, u * 0.85 + 0.12))) * (0.72 if i % 3 == 2 else 1.0) * (1 if u < .97 else .2)
        m = b + d * x + np.array([0, 0, -0.9 * u * u * length]); g.append(project(m + c * l)[0]); dr.append(project(m - c * l)[0])
    ch = skia.Path(); ch.moveTo(*map(float, g[0])); [ch.lineTo(*map(float, q)) for q in g[1:] + dr[::-1]]; ch.close()
    k.drawPath(ch, skia.Paint(AntiAlias=True, Color=skia.Color(122, 176, 92))); k.drawPath(ch, skia.Paint(AntiAlias=True, Style=skia.Paint.kStroke_Style, StrokeWidth=0.28 * scale, StrokeJoin=skia.Paint.kRound_Join, Color=skia.Color(78, 128, 62)))
    a, z = (g[0] + dr[0]) / 2, (g[-1] + dr[-1]) / 2; k.drawLine(*map(float, (*a, *z)), skia.Paint(AntiAlias=True, Style=skia.Paint.kStroke_Style, StrokeWidth=0.3 * scale, Color=skia.Color(214, 232, 178)))

def eyeball(k, o, X, Y, rx, ry, scale):
    """Dark round eye: almost black at the top, warm brown at the bottom, like a marble."""
    k.save(); M = skia.Matrix(); M.setAll(float(X[0]), float(Y[0]), float(o[0]), float(X[1]), float(Y[1]), float(o[1]), 0, 0, 1); k.concat(M)
    sh = skia.GradientShader.MakeRadial(center=(0.05 * scale, -0.75 * ry * scale), radius=1.75 * ry * scale, colors=[skia.Color(142, 92, 66), skia.Color(84, 52, 41), skia.Color(33, 22, 23), skia.Color(16, 11, 14)], positions=[0, .34, .68, 1])
    k.drawOval(skia.Rect.MakeLTRB(-rx * scale, -ry * scale, rx * scale, ry * scale), skia.Paint(AntiAlias=True, Shader=sh)); k.restore()

def draw_face(k, p, C, R, A, D, project, scale, H, mask, N):
    T, t = R[HEAD], C[HEAD]
    def on_skin(q):
        """Projects a face point onto the skin. Returns position and normal."""
        q = np.atleast_2d(t + T @ (np.array(q, float) * K))
        for _ in range(4): q = q - normals(q, C, R, A) * field(q, C, R, A)[:, None]
        return q, normals(q, C, R, A)[0]
    def local_frame(q, n):
        lift = T[:, 2] - n * (T[:, 2] @ n); lift /= np.linalg.norm(lift); side = np.cross(lift, n)
        o, h_, c_ = project(q)[0], project(q + lift)[0], project(q + side)[0]; return o, (c_ - o) / scale, (h_ - o) / scale
    def visible(q): s = project(q)[0].astype(int); return 0 <= s[0] < N and 0 <= s[1] < N and mask[s[1], s[0]] and abs(float(q[0] @ D) + 60 - H[s[1], s[0], 3]) < 1.0
    def oval(o, X, Y, cx, cy, rx, ry, fill, stroke=0):
        k.save(); M = skia.Matrix(); M.setAll(float(X[0]), float(Y[0]), float(o[0]), float(X[1]), float(Y[1]), float(o[1]), 0, 0, 1); k.concat(M)
        pt = skia.Paint(AntiAlias=True, Color=skia.Color(*fill))
        if stroke: pt.setStyle(skia.Paint.kStroke_Style); pt.setStrokeWidth(stroke * scale); pt.setStrokeCap(skia.Paint.kRound_Cap)
        r = skia.Rect.MakeLTRB((cx - rx) * scale, (cy - ry) * scale, (cx + rx) * scale, (cy + ry) * scale)
        if stroke: k.drawArc(r, 200, 140, False, pt)
        else: k.drawOval(r, pt)
        k.restore()
    for s in (1, -1):  # pink cheeks
        q, n = on_skin((3.9, 4.3 * s, -1.75))
        if -(n @ D) > 0.2 and visible(q):
            o, X, Y = local_frame(q, n)
            for i in range(5): oval(o, X, Y, 0, 0, 1.75 - 0.25 * i, 1.15 - 0.16 * i, (246, 150, 146, 23))
    for s in (1, -1):
        q, n = on_skin((3.35, 3.9 * s, 0.75))
        if -(n @ D) < 0.16 or not visible(q): continue
        o, X, Y = local_frame(q, n); O = p['eye']
        l = np.linalg.norm(X); X = X * max(1.0, 0.74 / max(l, 1e-6))  # an eye is round: it does not flatten in side view
        if O > 0.35:
            r_ = 1.42; oval(o, X, Y, 0, -0.05, r_ + 0.36, (r_ + 0.34) * O, (188, 176, 166, 235)); eyeball(k, o, X, Y, r_, r_ * 1.04 * O, scale)
            f = min(1, abs(-(n @ D)) + 0.5); g = skia.Paint(AntiAlias=True, Color=skia.Color(255, 255, 255, 250), MaskFilter=skia.MaskFilter.MakeBlur(skia.kNormal_BlurStyle, 0.05 * scale))
            k.drawOval(skia.Rect.MakeXYWH(float(o[0] - (0.42 + 0.42 * f) * scale), float(o[1] - 0.98 * scale * O), 0.84 * f * scale, 0.72 * scale), g)
            k.drawCircle(float(o[0] + 0.42 * scale * f), float(o[1] + 0.55 * scale * O), 0.17 * scale, skia.Paint(AntiAlias=True, Color=skia.Color(255, 240, 225, 190)))
            oval(o, X, Y, 0, -0.12, r_ + 0.12, (r_ + 0.1) * O, (20, 14, 16, 255), 0.30)  # eyelid
        else: oval(o, X, Y, 0, 0.2, 1.45, 0.95, (250, 232, 208, 255), 0.40)
    q, n = on_skin((6.9, 0, -0.9))
    if -(n @ D) > -0.05 and visible(q):
        o, X, Y = local_frame(q, n); oval(o, X, Y, 0, 0.1, 0.72, 0.46, (214, 138, 132, 255)); oval(o, X, Y, 0, 0.22, 0.4, 0.16, (240, 178, 170, 200))
        pt = skia.Paint(AntiAlias=True, Style=skia.Paint.kStroke_Style, StrokeWidth=0.24 * scale, StrokeCap=skia.Paint.kRound_Cap, Color=skia.Color(112, 78, 74, 215))
        a, b = o - Y * 0.35 * scale, o - Y * 0.95 * scale; k.drawLine(*map(float, (*a, *b)), pt)
        for s in (1, -1):  # small smile
            c, m = b + X * 1.05 * s * scale + Y * 0.12 * scale, b + X * 0.5 * s * scale - Y * 0.55 * scale; ch = skia.Path(); ch.moveTo(*map(float, b)); ch.quadTo(*map(float, (*m, *c))); k.drawPath(ch, pt)
