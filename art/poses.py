"""Every pose, described by the position of the limbs."""
import math
import numpy as np
from bunny import NEUTRAL
def m(a, b, t):
    if isinstance(a, (int, float)): return a + (b - a) * t
    return tuple(m(x, y, t) for x, y in zip(a, b))
def between(p, q, t): p, q = {**NEUTRAL, **p}, {**NEUTRAL, **q}; return {k: m(p[k], q[k], t) for k in p}
def both(k, a, b): return {k + '_l': tuple((x, abs(y), z) for x, y, z in (a, b)), k + '_r': tuple((x, -abs(y), z) for x, y, z in (a, b))}
# run: stretched in flight, then tucked
STRETCHED = dict(rump=(-7.6, 0, 9.2), rump_a=4., belly=(-0.2, 0, 9.0), shoulder=(6.8, 0, 9.3), neck=(10.4, 0, 11.0), head=(13.8, 0, 13.8), head_r=(0., -2., 0.), length=1.08,
             ear_l=(10., 62.), ear_r=(-10., 62.), thigh=(-9.5, 6.8), thigh_a=-28., tail=(-15.6, 0, 10.8), **both('foot', (-11.5, 4.4, 5.0), (-18.6, 4.4, 2.6)), **both('arm', (9.0, 2.6, 7.2), (16.2, 2.3, 4.0)))
TUCKED = dict(rump=(-4.0, 0, 9.6), rump_a=-16., belly=(0.6, 0, 9.6), shoulder=(4.6, 0, 8.6), neck=(7.4, 0, 10.4), head=(10.0, 0, 13.8), head_r=(0., -12., 0.), length=0.92,
               ear_l=(12., 34.), ear_r=(-12., 34.), thigh=(-2.6, 6.2), thigh_a=26., tail=(-11.2, 0, 11.2), **both('foot', (-3.6, 5.0, 2.4), (3.6, 5.2, 1.2)), **both('arm', (5.2, 2.6, 6.2), (3.0, 2.5, 1.6)))
def run(phase):
    """phase from 0 to 1: push-off, stretched flight, landing, tuck."""
    t = (1 - math.cos(2 * math.pi * phase)) / 2; t = t * t * (3 - 2 * t); p = between(TUCKED, STRETCHED, t)
    v = max(0., math.sin(math.pi * min(1., max(0., (phase - 0.12) / 0.76)))); p['lift'] = 6.2 * v  # a real leap at every stride
    b = lambda d: 34 + 40 * math.sin(2 * math.pi * (phase - 0.30 - d))                            # the ears follow with a delay
    p['ear_l'], p['ear_r'] = (13. + 5 * v, b(0.)), (-13. - 5 * v, b(0.07)); return p
SIT = dict(rump=(-4.6, 0, 7.0), rump_a=20., belly=(-2.2, 0, 10.6), shoulder=(0.4, 0, 14.6), neck=(1.8, 0, 17.4), head=(3.6, 0, 21.2), head_r=(0., -4., 0.),
             thigh=(-3.4, 5.2), tail=(-11.8, 0, 5.4), **both('foot', (-4.0, 4.9, 1.2), (4.4, 5.2, 1.1)), **both('arm', (3.0, 2.5, 12.6), (5.8, 1.9, 9.2)))
def look(side, ear=0.): return {**SIT, 'head_r': (38. * side, 0., -6. * side), 'ear_l': (14. + ear, 14.), 'ear_r': (-14., 14. + 20 * abs(ear) / 20)}
def scratch(t):
    """t from -1 to 1: both front paws take turns on the cursor."""
    p = dict(rump=(-6.4, 0, 8.6), belly=(-0.8, 0, 7.4), shoulder=(4.2, 0, 6.2), neck=(7.4, 0, 8.0), head=(10.4, 0, 11.6), head_r=(0., -20., 0.), ear_l=(16., 22.), ear_r=(-16., 22.))
    p['arm_l'] = ((6.4, 2.6, 5.2), (11.6 + 1.7 * t, 2.2, 1.9 + 1.3 * max(0, t))); p['arm_r'] = ((6.4, -2.6, 5.2), (11.6 - 1.7 * t, -2.2, 1.9 + 1.3 * max(0, -t))); return p
def wash(t):
    p = {**SIT, 'eye': 0., 'head_r': (6. * t, -24., 0.), 'head': (4.0, 0, 20.2), 'ear_l': (16., 26.), 'ear_r': (-16., 26.)}
    p['arm_l'] = ((3.0, 2.9, 13.2), (10.6, 2.8, 17.0 + 1.5 * t)); p['arm_r'] = ((3.0, -2.9, 13.2), (10.6, -2.8, 17.0 + 1.5 * t)); return p
def sleep(s):
    """s from 0 to 1: breathing. Curled up, chin down, ears flat."""
    return dict(rump=(-4.4, 0, 6.4 + 0.25 * s), belly=(-0.4, 0, 6.2 + 0.35 * s), shoulder=(3.4, 0, 5.8 + 0.2 * s), neck=(5.4, 0, 6.4), head=(8.0, 0, 7.6 + 0.15 * s), head_r=(0., -16., 0.), length=0.95, eye=0.,
                ear_l=(16., 98.), ear_r=(-16., 98.), thigh=(-3.6, 4.4), tail=(-11.8, 0, 5.6), **both('foot', (-5.0, 5.0, 1.2), (2.2, 5.2, 1.1)), **both('arm', (5.0, 2.6, 3.0), (8.6, 2.4, 1.3)))
def pat(t):
    """One paw, gently: t from 0 (down) to 1 (up)."""
    p = scratch(0.); p['head_r'] = (6., -16., 5. * t); p['arm_l'] = ((6.4, 2.6, 5.2 + t), (11.8 + 1.2 * t, 1.6, 1.8 + 5.0 * t)); p['arm_r'] = ((6.0, -2.6, 5.4), (8.4, -2.6, 1.5)); return p
def sniff(t):
    return dict(rump=(-6.6, 0, 8.2), shoulder=(5.0, 0, 6.6), neck=(8.4, 0, 8.0), head=(12.2 + 0.5 * t, 0, 9.8 + 0.5 * t), head_r=(0., -14. + 4 * t, 0.), ear_l=(12., -6. + 8 * t), ear_r=(-12., -6. + 8 * t))
def stand_up(t):
    """Standing, front paws on the cursor."""
    p = {**SIT, 'rump': (-3.0, 0, 7.4), 'belly': (0.2, 0, 11.4), 'shoulder': (3.8, 0, 15.2), 'neck': (5.4, 0, 17.8), 'head': (7.6, 0, 21.4 + 0.5 * t), 'head_r': (0., -14. + 4 * t, 0.), 'ear_l': (13., 4.), 'ear_r': (-13., 4.)}
    p['arm_l'] = ((6.4, 2.6, 13.6), (13.2, 2.0, 12.2 + 0.9 * t)); p['arm_r'] = ((6.4, -2.6, 13.6), (13.2, -2.0, 12.2 - 0.9 * t)); return p
def ears(t, heading):
    """Pulls one ear forward and smooths it between both paws: t from 0 (middle) to 1 (tip).
    Always the ear closest to the viewer, so the gesture is easy to see."""
    from bunny import rot, K
    s = -1 if heading <= 90 else 1
    p = {**SIT, 'eye': 0., 'head': (3.2, -0.6 * s, 20.8), 'head_r': (-12. * s, -8., 16. * s)}
    far, near = ('ear_l', 'ear_r') if s < 0 else ('ear_r', 'ear_l')
    p[far] = (-14. * s, 18.); p[near] = (16. * s, -132.); p['ear_base'] = {s: (2.6, 4.3 * s, 3.6)}
    T = rot(*p['head_r']); ec, ar = math.radians(p[near][0]), math.radians(p[near][1])
    d = np.array([-math.sin(ar) * math.cos(ec), math.sin(ec), math.cos(ar) * math.cos(ec)])
    m = np.array(p['head']) + T @ ((np.array(p['ear_base'][s]) + d * (4.6 + 3.6 * t)) * K); lat = T @ np.array([0, 1., 0])
    g, dr = m + lat * 2.0 + np.array([.3, 0, -.5]), m - lat * 2.0 + np.array([.3, 0, -.5])
    p['arm_l'] = ((3.2, 3.2, 13.2), tuple(g)); p['arm_r'] = ((3.2, -3.2, 13.2), tuple(dr)); return p
def flop(t, heading, s=0.):
    """Drops onto its side, belly towards the viewer. t: 0 standing, 1 lying. s: breathing."""
    c = -1 if heading <= 90 else 1
    q = dict(rump=(-6.6, 0, 7.6), belly=(-0.4, 0, 7.2 + 0.25 * s), shoulder=(5.4, 0, 7.4), neck=(8.2, 0, 8.6), head=(11.4, 0, 10.6), head_r=(0., -4., -34. * c), length=1.04, eye=0.,
             ear_l=(20., 58.), ear_r=(-20., 58.), thigh=(-6.8, 5.2), tail=(-14.4, 0, 8.0), foot_l=((-9.0, 4.0, 1.6), (-15.4, 4.4, -0.6)), foot_r=((-9.0, -4.0, 1.6), (-15.4, -4.4, -0.6)),
             arm_l=((6.2, 2.6, 4.4), (12.0, 2.6, 0.6)), arm_r=((6.2, -2.6, 4.4), (12.0, -2.6, 0.6)))
    p = between({}, q, t); p['twist'] = (0., 0., 78. * c * t); p['lift'] = -1.9 * t + 3.0 * math.sin(math.pi * t); p['eye'] = 1. if t < .8 else 0.; return p
def stretch(s, eye=1.):
    """Flat on the belly, back legs stretched out. s: breathing."""
    d = eye < .5
    return dict(rump=(-7.6, 0, 5.2 + 0.2 * s), rump_a=-4., belly=(-0.8, 0, 5.0 + 0.3 * s), shoulder=(5.8, 0, 5.6 + 0.2 * s), neck=(8.6, 0, 6.8 if d else 8.2), head=(11.8, 0, 7.2 + 0.1 * s if d else 12.0), head_r=(0., -12. if d else -6., 0.), length=1.08, eye=eye,
                ear_l=(18., 88. if d else 22.), ear_r=(-18., 88. if d else 22.), thigh=(-9.2, 3.9), thigh_a=-14., tail=(-15.2, 0, 6.6), **both('foot', (-11.6, 4.6, 1.8), (-18.8, 5.6, 1.4)), **both('arm', (7.4, 2.9, 3.4), (13.4, 3.2, 1.2)))
def nibble(left, m):
    return {**SIT, 'shoulder': (1.6, 0, 13.4), 'neck': (3.4, 0, 15.8), 'head': (5.8, 0, 18.8 + 0.35 * m), 'head_r': (0., -12. + 3 * m, 0.), 'belly': (-1.6, 0, 10.0), 'leaf': left, 'arm_l': ((4.0, 2.5, 11.6), (8.6, 1.7, 11.6)), 'arm_r': ((4.0, -2.5, 11.6), (8.6, -1.7, 11.6))}
def binky(i):
    """Jump of joy in eight frames: takes off, twists in the air and lands."""
    u = i / 7; v = math.sin(math.pi * u); w = math.sin(2 * math.pi * min(1., u * 1.1))
    p = between(TUCKED, STRETCHED, min(1., 1.25 * v)); p['lift'] = 9.5 * v; p['twist'] = (16. * w, 14. * math.cos(math.pi * u), 30. * w)
    x, y, z = p['head']; p['head_r'] = (34. * w, 6. * v, -14. * w); p['head'] = (x - 1.0 * v, y + 1.4 * w, z + 1.2 * v)
    for k, s in (('foot_l', 1), ('foot_r', -1)): (a, b, c), (d, e, f) = p[k]; p[k] = ((a, b, c), (d, e - 6.5 * w, f + 2.4 * v * (s * w + .5)))
    p['ear_l'], p['ear_r'] = (22. + 24 * v, 30 + 30 * math.cos(math.pi * u)), (-22. - 24 * v, 30 - 34 * math.cos(math.pi * u)); return p
