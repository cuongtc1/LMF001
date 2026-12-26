"""Second-pass motion for Lumi: clips written as poses in world space, then solved and curve-fitted into Spine keys.

A pose says where the body leans, where the arm and the blade point (degrees, 0 = forward, 90 = up, 180 = back) and
where the feet stand (rig units, floor = 0). The legs are solved from the feet, hair and skirt are springs that react
to the body, and every channel ends as a few keys with bezier curves, so the clips stay editable in Spine Essential."""
import math

import numpy as np

TICK = 1 / 60
VIEW_SCALE = 0.192  # game pixels per rig unit
FLOOR = 0
SLIDE_UP, SLIDE_DOWN = 34, 70  # how far a leg may move under the skirt before its cut top shows

# ---------------------------------------------------------------- small helpers
EASE = {
    'lin': lambda u: u,
    'io': lambda u: u * u * (3 - 2 * u),
    'in': lambda u: u ** 2.2,
    'out': lambda u: 1 - (1 - u) ** 2.4,
    'snap': lambda u: 1 - (1 - u) ** 4,
    'step': lambda u: 0 if u < 1 else 1,
}


def turn(v):
    return math.degrees(math.atan2(v[1], v[0]))


def unit(deg):
    return np.array([math.cos(math.radians(deg)), math.sin(math.radians(deg))])


def near(deg, ref):
    return deg - 360 * round((deg - ref) / 360)


class Poses:
    """Key poses. A channel that a pose leaves out keeps travelling to the next pose that names it."""

    def __init__(self, start):
        self.keys = {name: [(0, value, 'lin')] for name, value in start.items()}

    def at(self, tick, ease='io', **channels):
        for name, value in channels.items():
            if name not in self.keys:
                raise KeyError(name)
            self.keys[name].append((tick, value, ease))
        return self

    def get(self, tick):
        out = {}
        for name, keys in self.keys.items():
            value = keys[-1][1]
            for (t0, v0, _), (t1, v1, ease) in zip(keys, keys[1:]):
                if tick < t1:
                    value = v0 + (v1 - v0) * EASE[ease]((tick - t0) / (t1 - t0)) if tick >= t0 else v0
                    break
            out[name] = value
        return out


# ---------------------------------------------------------------- the body
class Body:
    def __init__(self, rig):
        self.bones = {b['name']: b for b in rig['bones']}
        p = lambda n: np.array([self.bones[n].get('x', 0), self.bones[n].get('y', 0)], float)
        self.p = p
        self.arm0 = {s: turn(p(f'forearm_{s}')) for s in 'LR'}
        self.fore0 = {s: turn(p(f'hand_{s}')) for s in 'LR'}
        # sole corners seen from the ankle joint: heel, toe, middle
        self.sole = {'R': ((-56, -196), (108, -200), (27, -199)), 'L': (( -68, -206), (76, -207), (4.5, -207))}
        ankle = {s: p('hip') + p(f'leg_{s}') + p(f'boot_{s}') for s in 'LR'}
        self.stand = {s: ankle[s][0] + self.sole[s][2][0] for s in 'LR'}

    def idle(self, phase=0.0):
        """The ready stance: weight on the back leg, the sword low in front. phase 0..1 is one breath; every clip starts from and returns to phase 0."""
        breath, late, last = (math.sin(2 * math.pi * (phase - lag)) - math.sin(-2 * math.pi * lag) for lag in (0, 0.10, 0.18))
        return dict(hx=-30 + 3 * late, hy=-30 + 8 * breath, hr=-3, torso=-5 + 1.4 * breath, sq=0.02 * breath, tw=0, head=-1 - 1.4 * late,
                    arm=-60 + 3 * late, fore=-22 + 4 * last, sword=-27 + 3.5 * last, sl=1, al=-116 + 3 * late, fl=-144 + 5 * last,
                    rx=self.stand['R'] + 42, ry=0, ra=0, lx=self.stand['L'] - 16, ly=0, la=0,
                    duck=0, reach=1, free=0, wx=0, wy=0)

    def solve(self, c):
        """Pose channels to local bone values: name -> [rotation, x, y, scaleX, scaleY, shearY], offsets from the setup pose."""
        out = {n: [0, 0, 0, 1, 1, 0] for n in self.bones}
        mats = {}

        def place(name, rot=0, dx=0, dy=0, sx=1, sy=1):
            b = self.bones[name]
            out[name] = [rot, dx, dy, sx, sy, 0]
            a = math.radians(rot)
            m = np.array([[math.cos(a) * sx, -math.sin(a) * sy, b.get('x', 0) + dx], [math.sin(a) * sx, math.cos(a) * sy, b.get('y', 0) + dy], [0, 0, 1]])
            mats[name] = mats[b['parent']] @ m if b.get('parent') in mats else m

        place('hip', c['hr'], c['hx'], c['hy'])
        tw = c['tw']
        # leaning opens the waist: the vest sinks into the belt and the skirt follows a little
        place('torso', c['torso'] - c['hr'], 0, -0.5 * abs(c['torso']), 1 - 0.6 * c['sq'] - 0.05 * abs(tw), 1 + c['sq'])
        place('neck', (c['head'] - c['torso']) * 0.4, tw * 5, -0.5 * c['duck'])
        place('head', (c['head'] - c['torso']) * 0.6, tw * 6, -0.5 * c['duck'], 1, 1)
        for s, first, second, shoulder in (('R', 'arm', 'fore', 34 * tw), ('L', 'al', 'fl', -20 * tw)):
            place(f'upperarm_{s}', self._aim(mats, f'upperarm_{s}', c[first], self.arm0[s]), shoulder, -5 * abs(tw) + 40 * (c['reach'] - 1), c['reach'], c['reach'])
            place(f'forearm_{s}', self._aim(mats, f'forearm_{s}', c[second], self.fore0[s]))
            place(f'hand_{s}', 0, 0, 0, 1 / c['reach'], 1 / c['reach'])
        away = [0, 0]
        if c['free'] > 0:  # the sword leaves the hand for a place of its own, for example stuck in the ground
            held = self.bones['weapon']
            there = (np.linalg.inv(mats['hand_R']) @ np.array([c['wx'], c['wy'], 1]))[:2]
            away = c['free'] * (there - np.array([held.get('x', 0), held.get('y', 0)]))
        place('weapon', self._aim(mats, 'weapon', c['sword'], 90), *away, 1, c['sl'])
        for s, foot in (('R', 'r'), ('L', 'l')):
            a = math.radians(c[foot + 'a'])
            rot = np.array([[math.cos(a), -math.sin(a)], [math.sin(a), math.cos(a)]])
            corners = [rot @ np.array(q, float) for q in self.sole[s]]
            low = min(corners[0][1], corners[1][1])
            ankle = np.array([c[foot + 'x'] - corners[2][0], FLOOR + c[foot + 'y'] - low])
            inv = np.linalg.inv(mats['hip'])
            target = (inv @ np.array([*ankle, 1]))[:2] - self.p(f'leg_{s}')
            rest = self.p(f'boot_{s}')
            length = np.linalg.norm(target)
            # no knee: the leg first slides under the skirt a little, then shortens; the boot ignores that scale
            full = np.linalg.norm(rest)
            slide = max(-SLIDE_UP, min(SLIDE_DOWN, length - full))
            place(f'leg_{s}', near(turn(target) - turn(rest), 0), *(target / length * slide), 1, 1)
            out[f'leg_{s}'][4] = (length - slide) / full
            place(f'boot_{s}', near(c[foot + 'a'] - c['hr'] - out[f'leg_{s}'][0], 0))
        self.mats = mats
        return out

    def _aim(self, mats, name, world_deg, setup_deg):
        parent = mats[self.bones[name]['parent']][:2, :2]
        return near(turn(np.linalg.inv(parent) @ unit(world_deg)) - setup_deg, 0)

    def point(self, bone, x=0, y=0):
        return (self.mats[bone] @ np.array([x, y, 1]))[:2]


# ---------------------------------------------------------------- hair and skirt
class Springs:
    """Hanging parts. Angles are degrees from hanging straight down; plus = swung forward."""
    # name: (bone, point, stiffness, damping, reaction to acceleration, trail per unit of speed, limit)
    PARTS = {
        'tail_L': ('head', (-200, 35), 0.050, 0.26, 0.50, 0.55, 46),
        'tail_R': ('head', (90, 35), 0.060, 0.28, 0.42, 0.50, 40),
        'skirt': ('hip', (4, -100), 0.110, 0.34, 0.22, 0.14, 11),
        'ahoge': ('head', (-10, 360), 0.200, 0.24, 0.28, 0.22, 24),
        'hair_back': ('head', (0, 170), 0.140, 0.36, 0.07, 0.06, 5),
        'front_hair': ('head', (0, 320), 0.170, 0.36, 0.06, 0.05, 4),
    }

    SPREAD = {'tail_L': -1, 'tail_R': 0.6}

    def __init__(self):
        self.angle = {n: 0.0 for n in self.PARTS}
        self.speed = {n: 0.0 for n in self.PARTS}
        self.tip = {n: 0.0 for n in self.PARTS}
        self.last = {}
        self.velocity = {}

    def copy(self):
        other = Springs()
        for name in ('angle', 'speed', 'tip', 'last', 'velocity'):
            setattr(other, name, dict(getattr(self, name)))
        return other

    def step(self, body, root_speed):
        """root_speed: rig units per tick that the game moves the whole body, a number or (x, y)."""
        root = np.array(root_speed if isinstance(root_speed, tuple) else (root_speed, 0.0), float)
        for n, (bone, at, stiff, damp, react, trail, limit) in self.PARTS.items():
            here = body.point(bone, *at)
            before = self.last.get(n, here)
            v = here - before + root
            a = v - self.velocity.get(n, v)
            self.last[n], self.velocity[n] = here, v
            sign = -1 if n == 'ahoge' else 1  # the ahoge stands up: its tip trails the other way round
            rest = -trail * v[0] + 0.25 * trail * -v[1] * (1 if n != 'skirt' else 0)
            if n in self.SPREAD:  # falling lifts the tails away from the body, rising presses them to it
                rest += self.SPREAD[n] * max(-10, -0.15 * root[1])
            rest = max(-limit, min(limit, rest))
            push = -react * a[0] * 0.8
            self.speed[n] += stiff * (rest - self.angle[n]) - damp * self.speed[n] + push * 0.5
            self.angle[n] += self.speed[n]
            if abs(self.angle[n]) > limit:
                self.angle[n] = math.copysign(limit, self.angle[n])
                self.speed[n] *= 0.3
            self.tip[n] += 0.38 * (self.angle[n] - self.tip[n])
        return dict(self.angle), dict(self.tip)


def hang(out, pose, angle, tip):
    """Writes spring angles into bones. Half the swing is a shear, so the bow and the belt stay level and the ends trail."""
    for n in ('tail_L', 'tail_R'):
        out[n][0] = 0.5 * angle[n] - pose['head']
        out[n][5] = 0.6 * tip[n]
    out['skirt'][0] = 0.25 * angle['skirt'] + 0.16 * pose['torso']
    out['skirt'][5] = 0.9 * tip['skirt']
    out['skirt'][3] = 1 + 0.004 * abs(tip['skirt'])
    out['ahoge'][0] = -angle['ahoge']
    out['hair_back'][0] = angle['hair_back']
    out['front_hair'][0] = angle['front_hair']


# ---------------------------------------------------------------- samples to keys
def fit(ticks, values, tolerance):
    """Fewest cubic pieces that stay inside the tolerance. Returns [(tick, value, y1, y2)]; y1, y2 = None on the last key."""
    n = len(ticks) - 1
    t = np.array(ticks, float)
    u = (t - t[0]) / (t[-1] - t[0])
    v = np.array(values, float)
    line = (1 - u) ** 3 * v[0] + u ** 3 * v[-1]
    basis = np.stack([3 * (1 - u) ** 2 * u, 3 * (1 - u) * u ** 2], 1)
    if n >= 3:
        ys = np.linalg.lstsq(basis[1:-1], (v - line)[1:-1], rcond=None)[0]
    else:
        ys = np.array([v[0] + (v[-1] - v[0]) / 3, v[0] + (v[-1] - v[0]) * 2 / 3])
    error = np.abs(line + basis @ ys - v)
    worst = int(error.argmax())
    if error[worst] <= tolerance or n == 1:
        return [(ticks[0], v[0], ys[0], ys[1]), (ticks[-1], v[-1], None, None)]
    cut = min(max(worst, 1), n - 1)
    return fit(ticks[:cut + 1], values[:cut + 1], tolerance)[:-1] + fit(ticks[cut:], values[cut:], tolerance)


def timeline(samples, columns, names, default, tolerance, breaks):
    """One Spine timeline out of per-tick samples. All its columns share their key times."""
    data = np.array([[s[c] for c in columns] for s in samples], float)
    if np.abs(data - default).max() < tolerance * 0.5:
        return None
    keys = []
    edges = [0, *breaks, len(samples)]
    for start, end in zip(edges, edges[1:]):
        ticks = list(range(start, end))
        if len(ticks) == 1:
            times = {start}
        else:
            times = set()
            for column in range(len(columns)):
                times |= {round(k[0]) for k in fit(ticks, list(data[start:end, column]), tolerance)}
        times = sorted(times)
        for a, b in zip(times, times[1:]):
            curve = []
            for column in range(len(columns)):
                piece = fit(list(range(a, b + 1)), list(data[a:b + 1, column]), 1e9)[0]
                width = (b - a) * TICK / 3
                curve += [round(a * TICK + width, 4), round(piece[2], 3), round(a * TICK + 2 * width, 4), round(piece[3], 3)]
            keys.append({'time': round(a * TICK, 4), **{n: round(float(data[a, i]), 3) for i, n in enumerate(names)}, 'curve': curve})
        last = {'time': round(times[-1] * TICK, 4), **{n: round(float(data[times[-1], i]), 3) for i, n in enumerate(names)}}
        if end != len(samples):
            last['curve'] = 'stepped'
        keys.append(last)
    return keys


def smooth_turns(samples):
    for name in samples[0]:
        for before, now in zip(samples, samples[1:]):
            now[name][0] = near(now[name][0], before[name][0])


def write(samples, extra, breaks=()):
    smooth_turns(samples)
    bones = {}
    for name in samples[0]:
        rows = [s[name] for s in samples]
        parts = {
            'rotate': timeline(rows, [0], ['value'], 0, 0.45, breaks),
            'translate': timeline(rows, [1, 2], ['x', 'y'], 0, 1.2, breaks),
            'scale': timeline(rows, [3, 4], ['x', 'y'], 1, 0.006, breaks),
        }
        shear = timeline(rows, [5], ['y'], 0, 0.45, breaks)
        if shear:
            parts['shear'] = [{**k, 'x': 0, **({'curve': [k['time'], 0, k['time'], 0] + k['curve']} if isinstance(k.get('curve'), list) else {})} for k in shear]
        parts = {k: v for k, v in parts.items() if v}
        if parts:
            bones[name] = parts
    return {'bones': bones, **extra}


# ---------------------------------------------------------------- the clips
FACE = ['eyewhite_L', 'eyewhite_R', 'iris_L', 'iris_R', 'eyelash_L', 'eyelash_R', 'eyebrow_L', 'eyebrow_R']
FRONT = ['forearm_R', 'upperarm_R', 'weapon', 'hand_R']
EATING = ['forearm_L', 'hand_L']


def add_parts(rig):
    """What the clips need besides the old rig: more faces, the sword in the ground, and boots that ignore the shortening of the leg."""
    for bone in rig['bones']:
        if bone['name'].startswith('boot_'):
            bone['inherit'] = 'noScale'
    parts = rig['skins'][0]['attachments']
    for face in ('head_hurt', 'head_happy', 'head_calm'):
        parts['head'][face] = dict(parts['head']['head'])
    parts['weapon']['weapon_stuck'] = dict(parts['weapon']['weapon_sword'])


def draw_order(slots, changes):
    """changes: [(tick, True = sword arm in front of the body, 'eat' = left hand in front of the face)]"""
    names = [s['name'] for s in slots]
    keys = []
    for tick, front in changes:
        key = {'time': round(tick * TICK, 4)}
        if front:
            moved = sorted(EATING if front == 'eat' else FRONT, key=names.index)
            order = [n for n in names if n not in moved]
            at = len(order) if front == 'eat' else order.index('head')
            order[at:at] = moved
            key['offsets'] = [{'slot': n, 'offset': order.index(n) - names.index(n)} for n in moved]
        keys.append(key)
    return keys


class Moves:
    def __init__(self, rig):
        self.body = Body(rig)
        self.slots = rig['slots']
        self.idle = self.body.idle()
        self.clips = {}
        self.poses = {}
        self.springs = {}

    def play(self, name, poses, total, root_speed, start=None, breaks=(), order=None, flip=None, slots=None):
        """root_speed(tick): game pixels per tick, a number or (x, y). start: springs carried over from the clip before."""
        springs = start.copy() if start else Springs()
        springs.last = {}
        samples, saved = [], {}
        for tick in range(total + 1):
            pose = poses.get(tick)
            out = self.body.solve(pose)
            if tick in breaks or tick == flip:
                springs.last = {}
                springs.velocity = {}
                if tick == flip:
                    for part in springs.angle:
                        for store in (springs.angle, springs.speed, springs.tip):
                            store[part] *= -1
            speed = root_speed(tick)
            speed = tuple(v / VIEW_SCALE for v in speed) if isinstance(speed, tuple) else speed / VIEW_SCALE
            angle, tip = springs.step(self.body, speed)
            hang(out, pose, angle, tip)
            samples.append(out)
            saved[tick] = springs.copy()
        self.clips[name] = write(samples, self.extra(order, slots), breaks)
        self.poses[name], self.springs[name] = poses, saved

    def extra(self, order, slots):
        return {**({'drawOrder': draw_order(self.slots, order)} if order else {}), **({'slots': slots} if slots else {})}

    # Z1: over the shoulder, down in front. Contact 8, live 8-11, next slash from 18, ends 26.
    def z1(self, name='z1', start=None):
        p = Poses(start or self.idle)
        p.at(4, 'out', hx=-46, hy=-34, torso=9, tw=-0.4, head=3, arm=50, fore=70, sword=138, sq=-0.02, rx=100, ry=46, ra=14, lx=-134, al=-52, fl=-12)
        p.at(6, 'io', hx=-40, hy=-40, torso=10, arm=52, fore=74, sword=152, rx=130, ry=54, ra=16)
        p.at(7, 'lin', hx=6, hy=-46, torso=-4, tw=0, head=0, arm=36, fore=50, sword=88, rx=215, ry=24, ra=10, al=-100, fl=-90)
        p.at(8, 'lin', hx=52, hy=-66, torso=-20, tw=1, head=-4, sq=-0.03, arm=-2, fore=6, sword=6, rx=262, ry=0, ra=0, lx=-196, la=-20, al=-160, fl=-176)
        p.at(11, 'out', hx=70, hy=-74, torso=-24, head=-6, arm=-30, fore=-22, sword=-30, sq=0, lx=-206, la=-26, al=-172, fl=-194)
        p.at(18, 'io', hx=64, hy=-70, torso=-21, arm=-34, fore=-26, sword=-35, al=-166, fl=-186)
        self.recover(p, 26)
        self.play(name, p, 26, lambda t: 5 if 0 < t <= 12 else 0)

    def recover(self, p, end):
        p.at(end - 3, 'io', ry=0)
        p.at(end, 'io', **{k: v for k, v in self.idle.items() if k != 'ry'})

    # Z2: from the low end of Z1, back past the knee and up. Contact 9, live 9-12, next from 19, ends 27.
    def z2(self):
        start = self.poses['z1'].get(18)
        p = Poses(start)
        p.at(3, 'io', sword=-96, arm=-70, fore=-84).at(2, 'out', sl=0.34).at(4, 'lin', sl=0.36)
        p.at(6, 'out', hx=14, hy=-104, torso=-22, tw=-0.8, head=-2, arm=-128, fore=-146, sword=-160, sl=0.95, sq=-0.03, rx=250, lx=-190, la=-10, al=-60, fl=-30)
        p.at(7, 'lin', hx=16, hy=-104, sword=-164)
        p.at(8, 'lin', hx=52, hy=-76, torso=-14, tw=0.3, arm=-66, fore=-58, sword=-74, sl=0.45, rx=290, ry=16, al=-120, fl=-110)
        p.at(9, 'lin', hx=84, hy=-44, torso=-6, tw=1, head=0, arm=-6, fore=10, sword=14, sl=1, sq=0.03, rx=300, ry=0, lx=-160, la=-24, al=-168, fl=-190)
        p.at(12, 'out', hx=92, hy=8, torso=11, head=6, arm=48, fore=58, sword=72, sq=0.045, lx=-150, la=-36, al=-150, fl=-160)
        p.at(19, 'io', hx=86, hy=0, torso=10, arm=54, fore=66, sword=82, sq=0.02, la=-30, al=-144, fl=-152)
        self.recover(p, 27)
        self.play('z2', p, 27, lambda t: 75 / 13 if 0 < t <= 13 else 0, self.springs['z1'][18], order=[(0, False), (2, True), (9, False)])

    # Z3: gather, hop, slam. Contact 13, live 13-17, next from 32, ends 38.
    def z3(self):
        start = self.poses['z2'].get(19)
        p = Poses(start)
        p.at(4, 'io', hx=40, hy=-78, torso=2, tw=-0.3, head=0, sq=-0.05, arm=50, fore=66, sword=112, rx=250, ry=0, lx=-140, ly=0, la=0, al=-90, fl=-70)
        p.at(9, 'out', hx=30, hy=96, torso=15, tw=-0.4, head=7, sq=0.05, arm=62, fore=74, sword=146, rx=210, ry=120, ra=16, lx=-130, ly=96, la=-34, al=-30, fl=15)
        p.at(11, 'io', hx=40, hy=104, torso=17, arm=64, fore=80, sword=162, ry=150, ly=110)
        p.at(12, 'lin', hx=80, hy=10, torso=-4, tw=0.2, head=0, arm=42, fore=52, sword=92, sq=0.02, rx=290, ry=50, ly=40, al=-110, fl=-100)
        p.at(13, 'lin', hx=118, hy=-104, torso=-32, tw=1, head=-10, arm=-12, fore=-2, sword=-4, sq=-0.06, rx=345, ry=0, ra=0, lx=-230, ly=0, la=-34, al=-168, fl=-186)
        p.at(16, 'out', hx=128, hy=-128, torso=-36, head=-13, arm=-34, fore=-24, sword=-25, sq=-0.03, lx=-240, al=-196, fl=-214)
        p.at(24, 'io', hx=122, hy=-118, torso=-31, head=-10, arm=-36, fore=-26, sword=-28, sq=0, al=-186, fl=-202)
        p.at(33, 'io', hx=20, hy=-14, torso=-3, tw=0.2, head=-1, arm=-56, fore=-20, sword=-20, rx=165, lx=-150, la=0, al=-126, fl=-150)
        self.recover(p, 38)
        self.play('z3', p, 38, lambda t: 5 if 0 < t <= 18 else 0, self.springs['z2'][19])

    # Z Z X: cut while going through. Contact 5, live 5-14, the game turns her round on 15, next from 18, ends 25.
    def x_pass(self):
        start = self.poses['z2'].get(19)
        p = Poses(start)
        p.at(3, 'out', hx=0, hy=-96, torso=-4, tw=-1, head=0, sq=-0.05, arm=112, fore=140, sword=142, rx=190, ry=0, lx=-150, la=-20, al=-60, fl=-20)
        p.at(4, 'lin', hx=50, hy=-110, torso=-18, tw=0, arm=52, fore=60, sword=78, rx=230, ry=40)
        p.at(5, 'lin', hx=96, hy=-122, torso=-36, tw=1, head=-10, sq=0.03, arm=-8, fore=0, sword=2, sl=1, rx=300, ry=36, ra=6, lx=-280, ly=16, la=-46, al=-150, fl=-170)
        p.at(6, 'lin', arm=-50, fore=-46, sword=-62, sl=0.44)
        p.at(7, 'lin', arm=-104, fore=-112, sword=-128, sl=0.44)
        p.at(8, 'lin', hx=104, hy=-130, torso=-41, tw=-0.6, arm=-146, fore=-164, sword=-172, sl=1, rx=310, ry=20, lx=-320, ly=24, la=-56, al=-40, fl=-6)
        p.at(14, 'io', hx=100, hy=-124, torso=-37, arm=-150, fore=-170, sword=-184, ry=8, lx=-310, ly=6, al=-46, fl=-14)
        # tick 15: the game mirrors her, so the pose mirrors back and the blade stays on the monster behind her
        p.at(15, 'step', hx=-60, hy=-112, torso=9, tw=0.9, head=-2, sq=-0.02, arm=-24, fore=-6, sword=-352 + 360, rx=250, ry=0, ra=8, lx=-270, ly=0, la=0, al=-150, fl=-176)
        p.at(19, 'out', hx=-30, hy=-92, torso=3, arm=-30, fore=-10, sword=14, ra=0, sq=0)
        self.recover(p, 25)
        self.play('x_pass', p, 25, lambda t: 20 if 0 < t <= 15 else -20 * 0.7 ** (t - 15) if 0 < t else 0, self.springs['z2'][19],
                  breaks=(15,), flip=15, order=[(0, False), (5, True), (8, False)])

    # Dash: 15 ticks at 1150 px/s. The view adds 8 degrees of lean and a stretch.
    def dash(self):
        i = dict(self.idle, hx=10, hy=-60, torso=-12, head=-2, tw=-0.4, arm=-120, fore=-140, sword=-162, sl=0.9, rx=180, ry=20, lx=-190, la=-30, al=-70, fl=-30)
        p = Poses(i)
        p.at(3, 'io', sl=1).at(2, 'out', hx=40, hy=-92, torso=-34, tw=-1, head=-12, sq=0.03, arm=-146, fore=-168, sword=-179, rx=235, ry=112, ra=-12, lx=-330, ly=70, la=-62, al=-24, fl=24)
        p.at(11, 'io', hx=46, hy=-84, torso=-31, head=-11, arm=-150, fore=-172, sword=-184, rx=245, ry=96, lx=-318, ly=58, al=-30, fl=14)
        p.at(12, 'io', sl=1).at(15, 'io', sl=0.6, hx=10, hy=-64, torso=-6, tw=-0.4, head=-2, sq=-0.02, arm=-128, fore=-146, sword=-168, rx=220, ry=0, ra=6, lx=-190, ly=0, la=-20, al=-70, fl=-40)
        springs = Springs()
        self.play('dash', p, 15, lambda t: 1150 / 60, springs, order=[(0, False)])

    @staticmethod
    def face(*changes):
        """changes: (tick, picture of the head). 'head' is the usual face with its own eyes, the others have theirs painted in."""
        when = [(round(tick * TICK, 4), name) for tick, name in changes]
        eyes = {n: {'attachment': [{'time': t, 'name': n if name == 'head' else None} for t, name in when]} for n in FACE}
        return {**eyes, 'head': {'attachment': [{'time': t, 'name': name} for t, name in when]}}

    # Hurt: 22 ticks. The hop lands around tick 14.
    def hurt(self):
        i = dict(self.idle, torso=10, head=12, hx=-20, arm=-50, fore=0, sword=20, al=-80, fl=-60)
        p = Poses(i)
        p.at(2, 'snap', hx=-66, hy=-10, torso=22, tw=0.6, head=30, sq=-0.03, arm=-22, fore=14, sword=-6, rx=190, ry=70, ra=24, lx=-60, ly=30, la=-14, al=-28, fl=8)
        p.at(9, 'io', hx=-58, hy=4, torso=18, head=24, arm=-30, fore=4, sword=-16, rx=180, ry=56, lx=-90, ly=24, al=-40, fl=-6)
        p.at(14, 'in', hx=-24, hy=-74, torso=-8, head=-10, sq=-0.04, arm=-62, fore=-34, sword=-24, rx=150, ry=0, ra=0, lx=-190, ly=0, la=0, al=-110, fl=-120)
        p.at(16, 'io', hx=-18, hy=-80, torso=-10, head=-12)
        self.recover(p, 22)
        self.play('hurt', p, 22, lambda t: -620 / 60 * 0.88 ** t, slots=self.face((0, 'head_hurt'), (17, 'head')))

    def loop(self, name, pose, cycle, speed=0, sway=0, order=None, slots=None):
        """pose(tick) repeats after cycle ticks. sway: degrees of air moving hair and skirt, for poses that hardly move."""
        def swayed(tick, angle, tip):
            w = 2 * math.pi * tick / cycle
            wave = {'tail_L': math.sin(w), 'tail_R': 0.8 * math.sin(w - 0.7), 'skirt': 0.45 * math.sin(w - 1.2), 'ahoge': 0.7 * math.sin(w - 0.4)}
            return tuple({n: v + sway * wave.get(n, 0) for n, v in part.items()} for part in (angle, tip))

        springs = Springs()
        for tick in range(cycle * 8):
            self.body.solve(pose(tick))
            springs.step(self.body, speed)
        samples = []
        for tick in range(cycle):
            c = pose(tick)
            out = self.body.solve(c)
            hang(out, c, *swayed(tick, *springs.step(self.body, speed)))
            samples.append(out)
        samples.append({n: list(v) for n, v in samples[0].items()})
        self.clips[name] = write(samples, self.extra(order, slots))

    def stand(self):
        self.loop('idle', lambda tick: self.body.idle(tick / 96), 96, sway=4)

    def gait(self, name, pixels_per_second, cycle, stance, lean, lift):
        """Two steps per cycle, feet locked to the floor while they carry her."""
        speed = pixels_per_second / 60 / VIEW_SCALE
        reach = speed * cycle * stance
        front = reach * 0.54

        def foot(phase, centre):
            phase %= 1
            if phase < stance:
                u = phase / stance
                return centre + front - reach * u, 0, 9 * max(0, 1 - 4 * u) - 30 * max(0, (u - 0.55) / 0.45) ** 1.5
            u = (phase - stance) / (1 - stance)
            x = centre + front - reach + reach * (0.5 - 0.5 * math.cos(math.pi * u)) + 24 * math.sin(2 * math.pi * u) * -1
            height = lift * math.sin(math.pi * u ** 0.8) ** 1.1
            angle = -30 + 39 * u - 36 * math.sin(math.pi * min(1, u * 1.15)) ** 1.2 * (1 - u * 0.4) if u < 0.87 else -30 + 39 * u
            return x, height, angle

        def pose(tick):
            w = (tick / cycle) % 1
            c = dict(self.idle)
            c['rx'], c['ry'], c['ra'] = foot(w, 40)
            c['lx'], c['ly'], c['la'] = foot(w + 0.5, -30)
            bob = math.cos(4 * math.pi * (w - 0.18))  # lowest in the middle of each step
            swing = math.cos(2 * math.pi * (w - 0.04))  # plus = right foot in front
            c.update(hx=10, hy=-34 - 24 * bob, hr=0, torso=lean - 2.5 * bob, sq=-0.014 * bob, head=0.3 * lean + 2 * bob, tw=-0.55 - 0.25 * swing)
            c.update(arm=-140 - 5 * swing, fore=-164 - 6 * swing, sword=-166 - 3 * swing + 2 * bob, sl=1)
            c.update(al=-108 + 40 * swing, fl=-52 + 74 * swing)
            return c

        self.loop(name, pose, cycle, speed)
        return pose

    def runs(self):
        self.running = self.gait('run', 430, 24, 0.36, -11, 132)
        self.gait('sprint', 720, 22, 0.27, -17, 150)

    def sword_behind(self):
        """The first pose of the run, its sword arm counted so that it moves on over the top."""
        run = self.running(0)
        return dict(run, arm=run['arm'] + 360, fore=run['fore'] + 360, sword=run['sword'] + 360)

    # Between the low sword in front and the sword trailing behind the blade must pass her feet, so it turns side-on on the way.
    def starts_and_stops(self):
        end = self.running(0)
        for name, start in {'idle_run': self.idle, 'guard_run': self.braced}.items():
            p = Poses(start)
            p.at(3, 'io', hx=-6, hy=-58, torso=-14, tw=-0.5, arm=-86, fore=-92, sword=-98, ry=60, ra=8, al=-70, fl=-20)
            p.at(2, 'lin', sl=0.36).at(4, 'lin', sl=0.42)
            p.at(5, 'lin', arm=-122, fore=-142, sword=-152, sl=0.85)
            p.at(8, 'io', **end)
            self.play(name, p, 8, lambda t: min(430, 100 * t) / 60)
        stops = {'run_idle': self.running(0), 'sprint_idle': self.running(0), 'dash_idle': self.poses['dash'].get(15)}
        for name, start in stops.items():
            p = Poses(dict(start, ry=0, ly=0, ra=0, la=-14, rx=self.idle['rx'] + 30, lx=self.idle['lx'] - 20))
            p.at(3, 'out', hx=-54, hy=-74, hr=0, torso=6, tw=-0.3, head=4, sq=-0.02, arm=-118, fore=-128, sword=-136, sl=0.75, al=-60, fl=-20)
            p.at(5, 'lin', arm=-88, fore=-78, sword=-84, sl=0.42)
            p.at(8, 'out', hx=-40, hy=-58, torso=-3, tw=0.2, head=0, arm=-56, fore=-16, sword=-16, sl=1, al=-112, fl=-136)
            self.recover(p, 15)
            self.play(name, p, 15, lambda t: 430 / 60 * 0.4 ** t)
        # out of a run the blade is behind her already: it goes up over the back instead of down past the feet
        behind = self.sword_behind()
        for name in ('run_z1', 'sprint_z1', 'dash_z1'):
            self.z1(name, behind)

    # Jump: 1500 px/s up, about 20 ticks to the top; the last pose holds. The sword trails, like in the run.
    def jump(self):
        p = Poses(dict(self.idle, hy=0, torso=-10, sq=0.05, head=2, arm=-104, fore=-116, sword=-126, sl=0.65, rx=140, ry=20, ra=-30, lx=-120, ly=-10, la=-46))
        p.at(4, 'out', hx=6, hy=40, torso=-9, tw=-0.6, sl=1, arm=-122, fore=-140, sword=-154, rx=165, ry=130, ra=-10, lx=-160, ly=20, la=-52, al=-30, fl=10)
        p.at(12, 'io', hy=50, torso=-6, head=0, sq=0.02, arm=-132, fore=-150, sword=-168, rx=180, ry=205, ra=4, lx=-150, ly=80, la=-48, al=-14, fl=34)
        p.at(22, 'io', torso=-1, head=-3, sq=0, arm=-152, fore=-170, sword=-192, rx=172, ry=165, ra=-8, lx=-136, ly=95, la=-40, al=0, fl=26)
        self.play('jump', p, 22, lambda t: (0, max(0, 1500 - 73 * t) / 60))

    def fall(self):
        def pose(tick):
            wave, late = math.sin(2 * math.pi * tick / 24), math.sin(2 * math.pi * tick / 24 - 0.8)
            return dict(self.idle, hx=6, hy=50 + 3 * wave, hr=0, torso=3 + wave, tw=-0.5, head=-6 - wave, sq=0.02,
                        arm=-178 + 3 * wave, fore=-194 + 4 * late, sword=-212 + 4 * late, al=4 + 6 * late, fl=36 + 10 * wave,
                        rx=172, ry=96 + 6 * late, ra=-14, lx=-126, ly=40 + 6 * wave, la=-34)

        self.loop('fall', pose, 24, (0.0, -1500 / 60 / VIEW_SCALE))
        self.falling = pose(0)

    # Landing: the knees take it, the blade comes round to the front while she stands up.
    def land(self):
        p = Poses(dict(self.falling, hx=0, hy=-40, ry=0, ra=0, ly=0, la=-10, rx=185, lx=-180))
        p.at(3, 'out', hx=2, hy=-112, torso=-17, tw=-0.4, head=-12, sq=-0.05, arm=-150, fore=-164, sword=-184, al=-46, fl=-6)
        p.at(6, 'io', hy=-104, torso=-15, arm=-136, fore=-150, sword=-160)
        p.at(9, 'lin', hy=-74, arm=-92, fore=-84, sword=-90, sl=0.42, al=-90, fl=-90)
        p.at(12, 'out', hy=-36, torso=-4, tw=0.2, head=0, sq=0.01, arm=-56, fore=-16, sword=-18, sl=1)
        self.recover(p, 20)
        self.play('land', p, 20, lambda t: 0)

    # Guard: the first 12 ticks can parry, so the blade is pushed out at the monster; after that she braces behind it.
    def guard(self):
        p = Poses(dict(self.idle, hy=-50, arm=-46, fore=0, sword=40))
        p.at(3, 'snap', hx=2, hy=-66, torso=-12, tw=0.9, head=-4, arm=-12, fore=26, sword=84, rx=205, lx=-196, la=-18, al=-30, fl=10)
        p.at(12, 'io', hx=-4, hy=-68, torso=-10, sword=88)
        p.at(18, 'io', hx=-44, hy=-80, torso=5, tw=0.4, head=-2, arm=-20, fore=58, sword=102, al=-20, fl=22, la=-10)
        self.play('guard_raise', p, 18, lambda t: 0)
        braced = self.braced = p.get(18)

        def hold(tick):
            breath = 0.5 - 0.5 * math.cos(2 * math.pi * tick / 72)
            return dict(braced, hy=braced['hy'] - 8 * breath, torso=braced['torso'] - 1.5 * breath, arm=braced['arm'] - 2 * breath,
                        fore=braced['fore'] - 3 * breath, sword=braced['sword'] - 3 * breath)

        self.loop('guard', hold, 72, sway=3)

    # Guard hit: 14 ticks. The blade rings back, the body gives way, then stands behind it again.
    def guard_hit(self):
        p = Poses(dict(self.braced, hx=-62, torso=13, head=8, arm=-2, fore=74, sword=126, al=-6, fl=40))
        p.at(3, 'out', hx=-76, hy=-94, torso=16, head=10, sq=-0.03, arm=4, fore=78, sword=132, rx=212)
        p.at(14, 'io', **{**self.braced, 'sq': 0})
        self.play('guard_hit', p, 14, lambda t: -7 * 0.88 ** t)

    # The sign of the game: the huge sword held over her head like an umbrella, one hand on the grip, one under the blade.
    def guard_high(self):
        front = [(0, True)]
        roof = dict(self.idle, hx=-6, hy=-84, hr=0, torso=0, head=0, sq=0, duck=66, reach=1.4, arm=42, fore=60, sword=173, sl=1,
                    al=126, fl=95, rx=196, lx=-196, la=-8)
        self.roof = roof
        p = Poses(self.idle)
        p.at(2, 'io', hy=-92, torso=-3, arm=10, fore=48, sword=84, reach=1.1, al=-60, fl=30, duck=20)
        p.at(5, 'out', **dict(roof, hy=-40, sq=0.05, duck=30, reach=1.46, sword=166))
        p.at(8, 'io', **roof)
        self.play('guard_high_in', p, 8, lambda t: 0, order=[(0, False), (2, True)])
        # out of a run the blade is behind her: it only has to go up
        behind = self.sword_behind()
        for name in ('run_guard_high', 'sprint_guard_high', 'dash_guard_high'):
            p = Poses(behind)
            p.at(3, 'io', hx=-30, hy=-96, torso=7, sq=-0.04, arm=130, fore=150, sword=186, sl=1, reach=1.25, duck=20, al=20, fl=60, rx=150, ry=0, ra=0, ly=0)
            p.at(5, 'out', **dict(roof, hy=-44, sq=0.05, duck=30, reach=1.46, sword=178))
            p.at(8, 'io', **roof)
            self.play(name, p, 8, lambda t: 430 / 60 * 0.4 ** t, order=[(0, False), (3, True)])
        p = Poses(roof)
        p.at(3, 'io', hy=-30, duck=10, reach=1.2, torso=-6, arm=130, fore=150, sword=184, al=20, fl=0, ry=40, ra=8, rx=150)
        p.at(8, 'io', **behind)
        self.play('guard_high_run', p, 8, lambda t: min(430, 100 * t) / 60, order=[(0, True), (3, False)])

        def hold(tick):
            breath = 0.5 - 0.5 * math.cos(2 * math.pi * tick / 60)
            return dict(roof, hy=roof['hy'] - 9 * breath, sq=-0.015 * breath, duck=roof['duck'] + 6 * breath, sword=roof['sword'] + 1.5 * breath)

        self.loop('guard_high', hold, 60, sway=3, order=front)

        p = Poses(roof)
        p.at(2, 'snap', hy=-136, sq=-0.05, duck=84, reach=1.26, torso=3, sword=178, rx=204, lx=-206)
        p.at(6, 'io', hy=-128, sq=-0.03, sword=175)
        p.at(14, 'io', **roof)
        self.play('guard_high_hit', p, 14, lambda t: 0, order=front)

        p = Poses(roof)
        p.at(4, 'io', hy=-60, duck=10, reach=1.1, arm=30, fore=46, sword=86, al=20, fl=0)
        self.recover(p, 12)
        self.play('guard_high_out', p, 12, lambda t: 0, order=[(0, True), (5, False)])

    # The loaded slash out of the umbrella: 30 ticks, contact 10. Up on her toes, then everything comes down in front.
    def guard_release(self):
        p = Poses(self.roof)
        p.at(3, 'out', hx=-46, hy=-128, torso=8, tw=-0.3, head=4, sq=-0.06, duck=60, reach=1.25, arm=60, fore=84, sword=186, rx=170, lx=-210, al=90, fl=60)
        p.at(7, 'out', hx=10, hy=92, torso=17, tw=-0.4, head=9, sq=0.07, duck=0, reach=1.12, arm=64, fore=86, sword=196, sl=1.04, rx=240, ry=150, ra=20, lx=-120, ly=86, la=-40, al=-24, fl=20)
        p.at(8, 'lin', hx=60, hy=70, torso=6, arm=54, fore=66, sword=138, sl=1.12, ry=110)
        p.at(9, 'lin', hx=120, hy=-10, torso=-14, tw=0.4, head=-2, arm=30, fore=38, sword=66, rx=360, ry=50, lx=-190, ly=30, al=-120, fl=-110)
        p.at(10, 'lin', hx=164, hy=-116, torso=-36, tw=1, head=-14, sq=-0.07, reach=1, arm=-6, fore=2, sword=0, sl=1.12, rx=420, ry=0, ra=0, lx=-250, ly=0, la=-38, al=-170, fl=-190)
        p.at(13, 'out', hx=178, hy=-150, torso=-42, head=-20, sq=-0.04, arm=-30, fore=-18, sword=-19, sl=1, lx=-262, la=-44, al=-206, fl=-226)
        p.at(21, 'io', hx=172, hy=-142, torso=-39, head=-17, sq=-0.02, arm=-32, fore=-20, sword=-21, al=-198, fl=-216)
        self.recover(p, 30)
        self.play('guard_release', p, 30, lambda t: 6 if 5 < t <= 13 else 0, order=[(0, True), (8, False)])

    FLOOR_SEAT = dict(hx=-60, hy=-392, hr=8, torso=2, tw=0, head=-8, sq=-0.02, arm=-62, fore=-38, sword=-3, sl=1, al=-112, fl=-94,
                      rx=325, ry=0, ra=74, lx=235, ly=0, la=68)

    # Knocked down or out of health: a wobble, then she sits down with a small bounce and catches her breath.
    def sit(self):
        p = Poses(dict(self.idle, torso=9, head=12, hx=-50, arm=-46, fore=-6, sword=-12, al=-60, fl=-20))
        p.at(5, 'io', hx=-20, hy=-70, torso=-9, head=-12, arm=-66, fore=-40, sword=-24, al=-100, fl=-100)
        p.at(11, 'io', hx=-50, hy=-80, torso=7, head=8, arm=-40, fore=-14, sword=-14, al=-70, fl=-50)
        p.at(20, 'in', **dict(self.FLOOR_SEAT, sq=-0.07, torso=8, head=8, al=-80, fl=-40, arm=-60, fore=-30, sword=2))
        p.at(24, 'out', hy=-372, sq=0.02, ra=84, la=80, sword=3)
        p.at(29, 'in', **dict(self.FLOOR_SEAT, sq=-0.04))
        p.at(42, 'io', torso=-7, head=-20, sq=0)
        breath = 104
        for start in range(42, 42 + 3 * breath, breath):
            p.at(start + breath // 2, 'io', torso=-2, head=-15, sq=0.03).at(start + breath, 'io', torso=-7, head=-20, sq=0)
        self.play('knockdown', p, 42 + 3 * breath, lambda t: -300 / 60 * 0.85 ** t, slots=self.face((0, 'head_hurt')))

        p = Poses({**self.idle, **self.FLOOR_SEAT, 'torso': -7, 'head': -20, 'sq': 0})
        p.at(7, 'io', hx=-20, hy=-330, hr=0, torso=-22, head=-12, sq=-0.03, rx=230, ra=20, lx=-40, la=-20, arm=-50, fore=-30, sword=-6, al=-150, fl=-170)
        p.at(16, 'io', hx=-16, hy=-70, torso=-12, head=-4, sq=0.02, rx=190, ra=0, lx=-150, la=0, arm=-50, fore=-14, sword=-12, al=-100, fl=-110)
        p.at(20, 'out', hy=-14, torso=-2, head=2)
        self.recover(p, 26)
        self.play('getup', p, 26, lambda t: 0, slots=self.face((0, 'head_hurt'), (9, 'head')))

    # Campfire: she plants the sword behind her, sits down, warms her hands; camp_sit_out pulls it out again.
    SWORD_SPOT = dict(wx=-335, wy=655, sword=-94)

    @staticmethod
    def held_or_planted(*changes):
        """changes: (tick, True = the sword stands in the ground)"""
        return {'weapon': {'attachment': [{'time': round(t * TICK, 4), 'name': 'weapon_stuck' if stuck else 'weapon_sword'} for t, stuck in changes]}}

    def camp(self):
        spot = self.SWORD_SPOT
        seat = {**self.idle, **self.FLOOR_SEAT, **spot, 'hx': 34, 'hr': 6, 'free': 1, 'torso': -4, 'head': -5, 'sq': 0,
                'arm': -26, 'fore': 8, 'al': -62, 'fl': -8, 'rx': 425, 'lx': 325}

        def warm(tick):
            w = 2 * math.pi * tick / 192
            rub, kick = math.sin(4 * w), math.sin(6 * w)
            breath = math.sin(2 * w)
            return dict(seat, hy=seat['hy'] + 3 * breath, sq=0.018 * breath, torso=seat['torso'] + 1.5 * math.sin(w), head=seat['head'] + 5 * math.sin(w - 0.5),
                        arm=seat['arm'] + 5 * rub, fore=seat['fore'] + 7 * rub, al=seat['al'] - 4 * rub, fl=seat['fl'] - 8 * rub,
                        ra=seat['ra'] + 5 * kick, la=seat['la'] - 5 * kick)

        faces = self.face((0, 'head'), (30, 'head_calm'), (34, 'head'), (92, 'head_calm'), (150, 'head'))
        self.loop('camp_sit', warm, 192, sway=4, slots={**faces, **self.held_or_planted((0, True))})

        p = Poses(dict(self.idle, wx=-60, wy=900))
        p.at(7, 'io', hx=-70, hy=6, torso=9, tw=-0.7, head=5, arm=108, fore=132, sword=-90, sq=0.03, free=0.55, wx=-300, wy=1010, al=-70, fl=-30, rx=110, lx=-190)
        p.at(2, 'lin', sl=0.8).at(5, 'lin', sl=0.6).at(8, 'lin', sl=1)
        p.at(12, 'in', **spot, hx=-84, hy=-70, torso=12, head=2, arm=196, fore=214, sq=-0.04, free=1)
        p.at(14, 'out', sword=-91).at(17, 'io', sword=-94)
        p.at(18, 'io', hx=-50, hy=-40, torso=4, tw=-0.3, arm=208, fore=230, sq=0, al=-90, fl=-70, ry=0, ra=0, ly=0, la=0)
        p.at(30, 'in', hx=34, hy=-398, hr=6, torso=6, tw=0, head=8, sq=-0.06, arm=300, fore=330, rx=425, lx=325, ra=74, la=68, al=-90, fl=-60)
        p.at(34, 'out', hy=-376, sq=0.02, ra=84, la=80)
        p.at(38, 'in', hy=-394, sq=-0.02, ra=74, la=68, torso=-2)
        first = warm(0)
        p.at(46, 'io', **{**first, 'arm': first['arm'] + 360, 'fore': first['fore'] + 360})
        self.play('camp_sit_in', p, 46, lambda t: 0, slots=self.held_or_planted((0, False), (12, True)))

        p = Poses({**first, 'arm': first['arm'] + 360, 'fore': first['fore'] + 360})
        p.at(7, 'io', hx=10, hy=-330, hr=0, torso=-20, head=-10, sq=-0.03, rx=230, ra=20, lx=0, la=-10, arm=300, fore=300, al=-140, fl=-160)
        p.at(16, 'io', hx=-60, hy=-50, torso=6, tw=-0.6, head=3, sq=0.02, rx=130, ra=0, lx=-190, la=0, arm=206, fore=222, al=-80, fl=-50)
        p.at(20, 'io', hx=-80, hy=-84, torso=9, sq=-0.04, arm=200, fore=216, free=1, wx=spot['wx'], wy=spot['wy'], sword=-94)
        p.at(24, 'out', hx=-50, hy=-6, torso=4, sq=0.03, arm=100, fore=120, wx=-250, wy=1010, sword=-86, free=0.6)
        p.at(21, 'lin', sl=1).at(27, 'lin', sl=0.6).at(31, 'lin', sl=1)
        p.at(29, 'io', free=0, tw=0, arm=6, fore=30, sword=-40)
        self.recover(p, 36)
        self.play('camp_sit_out', p, 36, lambda t: 0, slots=self.held_or_planted((0, True), (22, False)))

    # A dish in two bites, 28 ticks. Only the left arm and the head move, so it plays on top of standing and running.
    EATS_WITH = ('upperarm_L', 'forearm_L', 'hand_L', 'neck', 'head')

    def pickup(self):
        lean = self.running(0)['torso']  # half way between the stand and the run
        p = Poses(dict(self.idle, hr=0, torso=lean / 2, head=2))
        p.at(5, 'out', al=-52, fl=38, head=6)
        p.at(8, 'io', al=-34, fl=54, head=-5)
        p.at(10, 'in', al=-30, fl=58, head=-9, duck=10).at(13, 'out', al=-38, fl=46, head=3, duck=0)
        p.at(16, 'in', al=-30, fl=58, head=-9, duck=10).at(20, 'out', al=-70, fl=0, head=7, duck=-4)
        p.at(23, 'io', head=8).at(28, 'io', al=self.idle['al'], fl=self.idle['fl'], head=2, duck=0)
        self.play('pickup', p, 28, lambda t: 0, order=[(0, False), (3, 'eat'), (21, False)], slots=self.face((0, 'head'), (4, 'head_happy'), (27, 'head')))
        clip = self.clips['pickup']
        clip['bones'] = {name: keys for name, keys in clip['bones'].items() if name in self.EATS_WITH}

    # The end of a run: a hop with the sword up, then she beams and bounces on the spot.
    def victory(self):
        cheer = dict(self.idle, hx=0, hy=-20, hr=0, torso=4, tw=-0.2, head=4, sq=0, arm=58, fore=80, sword=74, reach=1.15, al=-200, fl=-236, rx=140, lx=-125)

        def bounce(tick):
            w = 2 * math.pi * tick / 56
            up = abs(math.sin(w))
            side = math.sin(w)
            return dict(cheer, hy=-34 + 34 * up, sq=0.03 * up - 0.015, hx=10 * side, torso=4 + 3 * side, head=4 + 6 * math.sin(w - 0.4),
                        arm=58 + 4 * up, fore=80 + 5 * up, sword=74 + 7 * side, al=-200 + 5 * side, fl=-236 + 14 * math.sin(2 * w),
                        ry=60 * max(0, side) ** 1.5, ra=14 * max(0, side), ly=60 * max(0, -side) ** 1.5, la=-24 * max(0, -side))

        self.loop('victory', bounce, 56, sway=3, slots=self.face((0, 'head_happy')))
        p = Poses(self.idle)
        p.at(6, 'out', hx=-10, hy=-120, torso=-8, head=-8, sq=-0.06, arm=-70, fore=-36, sword=-26, sl=0.9, al=-140, fl=-170, ry=0, ra=0, ly=0, la=0)
        p.at(8, 'lin', hy=-10, sq=0.04, arm=-10, fore=20, sword=20, sl=1, ry=0, ra=0, ly=0, la=-20)
        p.at(12, 'out', hx=4, hy=170, torso=6, head=8, sq=0.06, arm=62, fore=84, sword=84, reach=1.2, tw=-0.2, al=-202, fl=-236, rx=150, ry=230, ra=10, lx=-150, ly=170, la=-46)
        p.at(16, 'io', hy=184, ry=236, ly=180)
        p.at(22, 'in', hy=0, sq=0, ry=0, ra=0, ly=0, la=0, rx=140, lx=-125)
        p.at(25, 'out', hy=-84, sq=-0.05, torso=1, head=-2, arm=50, fore=70, sword=66)
        p.at(32, 'io', **bounce(0))
        self.play('victory_in', p, 32, lambda t: 0, slots=self.face((0, 'head'), (8, 'head_happy')))
        p = Poses(bounce(0))
        p.at(5, 'io', arm=36, fore=56, sword=40, al=-150, fl=-170, hy=-60)
        self.recover(p, 16)
        self.play('victory_out', p, 16, lambda t: 0, slots=self.face((0, 'head_happy'), (10, 'head')))


def stance(rig):
    """The ready stance as local rotations: bone -> degrees."""
    body = Body(rig)
    return {name: round(values[0], 2) for name, values in body.solve(body.idle()).items()}


def build(rig):
    add_parts(rig)
    moves = Moves(rig)
    for step in (moves.stand, moves.z1, moves.z2, moves.z3, moves.x_pass, moves.dash, moves.hurt, moves.runs, moves.guard, moves.guard_hit,
                 moves.starts_and_stops, moves.jump, moves.fall, moves.land, moves.sit,
                 moves.guard_high, moves.guard_release, moves.camp,
                 moves.pickup, moves.victory):
        step()
    return moves.clips
