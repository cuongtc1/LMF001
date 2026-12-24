"""Second-pass motion for Lumi: seven clips written as poses in world space, then solved and curve-fitted into Spine keys.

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

    def idle(self):
        """The first tick of the idle clip, in pose channels."""
        return dict(hx=0, hy=0, hr=0, torso=0, sq=0, tw=0, head=0, arm=self.arm0['R'] + 18, fore=self.fore0['R'] + 40, sword=50, sl=1,
                    al=self.arm0['L'] - 6, fl=self.fore0['L'] - 12, rx=self.stand['R'], ry=0, ra=0, lx=self.stand['L'], ly=0, la=0)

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
        place('neck', (c['head'] - c['torso']) * 0.4, tw * 5, 0)
        place('head', (c['head'] - c['torso']) * 0.6, tw * 6, 0, 1, 1)
        for s, first, second, shoulder in (('R', 'arm', 'fore', 34 * tw), ('L', 'al', 'fl', -20 * tw)):
            place(f'upperarm_{s}', self._aim(mats, f'upperarm_{s}', c[first], self.arm0[s]), shoulder, -5 * abs(tw))
            place(f'forearm_{s}', self._aim(mats, f'forearm_{s}', c[second], self.fore0[s]))
            place(f'hand_{s}', 0)
        place('weapon', self._aim(mats, 'weapon', c['sword'], 90), 0, 0, 1, c['sl'])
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
        """root_speed: rig units per tick that the game moves the whole body."""
        for n, (bone, at, stiff, damp, react, trail, limit) in self.PARTS.items():
            here = body.point(bone, *at)
            before = self.last.get(n, here)
            v = here - before + np.array([root_speed, 0.0])
            a = v - self.velocity.get(n, v)
            self.last[n], self.velocity[n] = here, v
            sign = -1 if n == 'ahoge' else 1  # the ahoge stands up: its tip trails the other way round
            rest = -trail * v[0] + 0.25 * trail * -v[1] * (1 if n != 'skirt' else 0)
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


def add_parts(rig):
    """What the new clips need besides the old rig: a hurt face, and boots that ignore the shortening of the leg."""
    for bone in rig['bones']:
        if bone['name'].startswith('boot_'):
            bone['inherit'] = 'noScale'
    heads = rig['skins'][0]['attachments']['head']
    heads['head_hurt'] = dict(heads['head'])


def draw_order(slots, changes):
    """changes: [(tick, True = sword arm in front of the body)]"""
    names = [s['name'] for s in slots]
    top = names.index('head')
    keys = []
    for tick, front in changes:
        key = {'time': round(tick * TICK, 4)}
        if front:
            moved = sorted(FRONT, key=names.index)
            order = [n for n in names if n not in moved]
            at = order.index('head')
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
        """root_speed(tick): game pixels per tick. start: springs carried over from the clip before."""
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
            angle, tip = springs.step(self.body, root_speed(tick) / VIEW_SCALE)
            hang(out, pose, angle, tip)
            samples.append(out)
            saved[tick] = springs.copy()
        extra = {'drawOrder': draw_order(self.slots, order)} if order else {}
        if slots:
            extra['slots'] = slots
        self.clips[name] = write(samples, extra, breaks)
        self.poses[name], self.springs[name] = poses, saved

    # Z1: over the shoulder, down in front. Contact 8, live 8-11, next slash from 18, ends 26.
    def z1(self):
        i = self.idle
        p = Poses(i)
        p.at(4, 'out', hx=-46, hy=-34, torso=9, tw=-1, head=3, arm=118, fore=146, sword=150, sq=-0.02, rx=100, ry=46, ra=14, lx=-134, al=-52, fl=-12)
        p.at(6, 'io', hx=-40, hy=-40, torso=10, arm=124, fore=154, sword=168, rx=130, ry=54, ra=16)
        p.at(7, 'lin', hx=6, hy=-46, torso=-4, tw=0, head=0, arm=62, fore=70, sword=92, rx=215, ry=24, ra=10, al=-100, fl=-90)
        p.at(8, 'lin', hx=52, hy=-66, torso=-20, tw=1, head=-4, sq=-0.03, arm=-2, fore=6, sword=6, rx=262, ry=0, ra=0, lx=-196, la=-20, al=-160, fl=-176)
        p.at(11, 'out', hx=70, hy=-74, torso=-24, head=-6, arm=-30, fore=-22, sword=-30, sq=0, lx=-206, la=-26, al=-172, fl=-194)
        p.at(18, 'io', hx=64, hy=-70, torso=-21, arm=-34, fore=-26, sword=-35, al=-166, fl=-186)
        self.recover(p, 26)
        self.play('z1', p, 26, lambda t: 5 if 0 < t <= 12 else 0)

    def recover(self, p, end):
        p.at(end - 3, 'io', ry=0)
        p.at(end, 'io', **{k: v for k, v in self.idle.items() if k != 'ry'})

    # Z2: from the low end of Z1, back past the knee and up. Contact 9, live 9-12, next from 19, ends 27.
    def z2(self):
        start = self.poses['z1'].get(18)
        p = Poses(start)
        p.at(3, 'io', sword=-96, sl=0.42, arm=-70, fore=-84)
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
        p.at(4, 'io', hx=40, hy=-78, torso=2, tw=-0.3, head=0, sq=-0.05, arm=92, fore=112, sword=128, rx=250, ry=0, lx=-140, ly=0, la=0, al=-90, fl=-70)
        p.at(9, 'out', hx=30, hy=96, torso=15, tw=-1, head=7, sq=0.05, arm=122, fore=158, sword=196, rx=210, ry=120, ra=16, lx=-130, ly=96, la=-34, al=-30, fl=15)
        p.at(11, 'io', hx=40, hy=104, torso=17, arm=126, fore=164, sword=206, ry=150, ly=110)
        p.at(12, 'lin', hx=80, hy=10, torso=-4, tw=0.2, head=0, arm=66, fore=74, sword=104, sq=0.02, rx=290, ry=50, ly=40, al=-110, fl=-100)
        p.at(13, 'lin', hx=118, hy=-104, torso=-32, tw=1, head=-10, arm=-12, fore=-2, sword=-4, sq=-0.06, rx=345, ry=0, ra=0, lx=-230, ly=0, la=-34, al=-168, fl=-186)
        p.at(16, 'out', hx=128, hy=-128, torso=-36, head=-13, arm=-34, fore=-24, sword=-25, sq=-0.03, lx=-240, al=-196, fl=-214)
        p.at(24, 'io', hx=122, hy=-118, torso=-31, head=-10, arm=-36, fore=-26, sword=-28, sq=0, al=-186, fl=-202)
        p.at(33, 'io', hx=20, hy=-14, torso=-3, tw=0.2, head=-1, arm=-60, fore=-14, sword=36, rx=150, lx=-150, la=0, al=-126, fl=-150)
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

    # Hurt: 22 ticks. The hop lands around tick 14.
    def hurt(self):
        i = dict(self.idle, torso=10, head=12, hx=-20, arm=-50, fore=0, sword=20, al=-80, fl=-60)
        p = Poses(i)
        p.at(2, 'snap', hx=-66, hy=-10, torso=22, tw=0.6, head=30, sq=-0.03, arm=-22, fore=14, sword=-6, rx=190, ry=70, ra=24, lx=-60, ly=30, la=-14, al=-28, fl=8)
        p.at(9, 'io', hx=-58, hy=4, torso=18, head=24, arm=-30, fore=4, sword=-16, rx=180, ry=56, lx=-90, ly=24, al=-40, fl=-6)
        p.at(14, 'in', hx=-24, hy=-74, torso=-8, head=-10, sq=-0.04, arm=-62, fore=-34, sword=-24, rx=150, ry=0, ra=0, lx=-190, ly=0, la=0, al=-110, fl=-120)
        p.at(16, 'io', hx=-18, hy=-80, torso=-10, head=-12)
        self.recover(p, 22)
        shut, open_again = 0, round(17 * TICK, 4)
        face = {n: {'attachment': [{'time': shut, 'name': None}, {'time': open_again, 'name': n}]} for n in FACE}
        face['head'] = {'attachment': [{'time': shut, 'name': 'head_hurt'}, {'time': open_again, 'name': 'head'}]}
        self.play('hurt', p, 22, lambda t: -620 / 60 * 0.88 ** t, slots=face)

    # Run: 24 ticks for two steps at 430 px/s, feet locked to the floor while they carry her.
    def run(self):
        cycle, speed = 24, 430 / 60 / VIEW_SCALE
        stance = 0.36
        reach = speed * cycle * stance
        front = reach * 0.54

        def foot(phase, centre):
            phase %= 1
            if phase < stance:
                u = phase / stance
                return centre + front - reach * u, 0, 9 * max(0, 1 - 4 * u) - 30 * max(0, (u - 0.55) / 0.45) ** 1.5
            u = (phase - stance) / (1 - stance)
            x = centre + front - reach + reach * (0.5 - 0.5 * math.cos(math.pi * u)) + 24 * math.sin(2 * math.pi * u) * -1
            lift = 132 * math.sin(math.pi * u ** 0.8) ** 1.1
            angle = -30 + 39 * u - 36 * math.sin(math.pi * min(1, u * 1.15)) ** 1.2 * (1 - u * 0.4) if u < 0.87 else -30 + 39 * u
            return x, lift, angle

        i = self.idle

        def pose(tick):
            w = (tick / cycle) % 1
            c = dict(i)
            c['rx'], c['ry'], c['ra'] = foot(w, 40)
            c['lx'], c['ly'], c['la'] = foot(w + 0.5, -30)
            bob = math.cos(4 * math.pi * (w - 0.18))  # lowest in the middle of each step
            swing = math.cos(2 * math.pi * (w - 0.04))  # plus = right foot in front
            c.update(hx=10, hy=-34 - 24 * bob, hr=0, torso=-11 - 2.5 * bob, sq=-0.014 * bob, head=-3 + 2 * bob, tw=-0.55 - 0.25 * swing)
            c.update(arm=-140 - 5 * swing, fore=-164 - 6 * swing, sword=-166 - 3 * swing + 2 * bob, sl=1)
            c.update(al=-108 + 40 * swing, fl=-52 + 74 * swing)
            return c

        class Loop:
            get = staticmethod(pose)

        springs = Springs()
        for tick in range(cycle * 8):
            self.body.solve(pose(tick))
            springs.step(self.body, speed)
        samples = []
        for tick in range(cycle + 1):
            c = pose(tick)
            out = self.body.solve(c)
            angle, tip = springs.step(self.body, speed)
            hang(out, c, angle, tip)
            samples.append(out)
        samples[-1] = {n: list(v) for n, v in samples[0].items()}
        self.clips['run'] = write(samples, {})
        self.poses['run'] = Loop


def build(rig):
    add_parts(rig)
    moves = Moves(rig)
    for step in (moves.z1, moves.z2, moves.z3, moves.x_pass, moves.dash, moves.hurt, moves.run):
        step()
    return moves.clips
