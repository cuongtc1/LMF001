"""Write Lumi's animations into the rig JSON, import it into Spine and export for Godot.
lumi_motion.py writes the clips of the combat test and all movement (posed, sprung and curve-fitted); the attacks here are first-pass clips of the old run.
Run from the repo root: python tools/art/build_lumi_spine.py
This rebuilds the project from scratch, so do not run it after animations were edited by hand in Spine."""
import json
import os
import subprocess

import lumi_motion
import paint_hurt_face

SPINE = r'C:\Program Files\Spine\Spine.com'
FOLDER = 'art_source/characters/lumi/spine/'
RIG = FOLDER + 'lumi_rig_v3.json'
PROJECT = FOLDER + 'lumi_prototype.spine'
EXPORT = 'assets/characters/lumi/spine/'
TICK = 1 / 60
SWORD_SCALE = 0.95  # 1.25 reached 40-60 px past the Z1 hitbox
WEAPON_X, WEAPON_Y = 62, -18

REST = {}  # bone -> degrees of the ready stance, filled in main()


def rotate(ticks_and_degrees):
    return {'rotate': [{'time': round(t * TICK, 4), 'value': v} for t, v in ticks_and_degrees]}


def clip(rotations, hip_y=None):
    bones = {name: rotate(keys) for name, keys in rotations.items()}
    if hip_y:
        bones['hip'] = {'translate': [{'time': round(t * TICK, 4), 'y': y} for t, y in hip_y]}
    return {'bones': bones}


def swing(total, arm, fore, sword, torso, front_leg, back_leg, left_arm, hip_y=None):
    """Each list holds (tick, degrees). Every swing starts and ends on the ready stance."""
    rest = lambda bone, keys: [(0, REST[bone])] + keys + [(total, REST[bone])]
    return clip({
        'upperarm_R': rest('upperarm_R', arm),
        'forearm_R': rest('forearm_R', fore),
        'weapon': rest('weapon', sword),
        'torso': rest('torso', torso),
        'leg_R': rest('leg_R', front_leg),
        'leg_L': rest('leg_L', back_leg),
        'boot_L': rest('boot_L', [(t, -abs(v) * 0.6) for t, v in back_leg]),
        'boot_R': rest('boot_R', []),
        'upperarm_L': rest('upperarm_L', left_arm),
        'head': rest('head', [(t, -v * 0.4) for t, v in torso]),
        'skirt': rest('skirt', [(t, v * 0.5) for t, v in torso]),
        'tail_L': rest('tail_L', [(t, -v) for t, v in torso]),
        'tail_R': rest('tail_R', [(t, -v * 0.7) for t, v in torso]),
    }, hip_y=hip_y)


def x1():
    return swing(46,
                 arm=[(12, 165), (16, 95), (20, 35), (30, 35)], fore=[(12, 20), (16, 5), (20, -10), (30, -10)],
                 sword=[(12, -130), (16, -150), (20, -140), (30, -140)], torso=[(12, 12), (16, -12), (20, -20), (30, -18)],
                 front_leg=[(12, -10), (16, 24), (20, 30), (30, 30)], back_leg=[(12, 10), (16, -22), (20, -28), (30, -28)],
                 left_arm=[(12, -150), (16, -40), (20, -30), (30, -30)], hip_y=[(0, 0), (12, 8), (20, -30), (30, -30), (46, 0)])


def xx():
    return swing(49,
                 arm=[(12, 20), (16, 60), (20, 120), (30, 120)], fore=[(12, -20), (16, 0), (20, 30), (30, 30)],
                 sword=[(12, 80), (16, -150), (20, -175), (30, -175)], torso=[(12, 14), (16, -16), (20, -24), (30, -22)],
                 front_leg=[(12, -12), (16, 30), (20, 36), (30, 36)], back_leg=[(12, 12), (16, -28), (20, -34), (30, -34)],
                 left_arm=[(12, 30), (16, -50), (20, -70), (30, -70)], hip_y=[(0, 0), (12, -14), (20, -34), (30, -34), (49, 0)])


def zx():
    return swing(46,
                 arm=[(12, 0), (16, 90), (20, 150), (30, 150)], fore=[(12, -10), (16, 10), (20, 25), (30, 25)],
                 sword=[(12, -160), (16, -125), (20, -120), (30, -120)], torso=[(12, -12), (16, 6), (20, 14), (30, 12)],
                 front_leg=[(12, 20), (16, 12), (20, 2), (30, 2)], back_leg=[(12, -18), (16, -8), (20, 4), (30, 4)],
                 left_arm=[(12, -35), (16, 15), (20, 30), (30, 30)], hip_y=[(0, 0), (12, -26), (20, 12), (30, 8), (46, 0)])


AIR_LEGS = {'front_leg': [(5, 34), (11, 30), (17, 26)], 'back_leg': [(5, -12), (11, -14), (17, -12)]}


def a1():
    return swing(23, arm=[(5, 120), (8, 65), (11, 30)], fore=[(5, 30), (8, 5), (11, -5)],
                 sword=[(5, -95), (8, -160), (11, -140)], torso=[(5, 8), (8, -10), (11, -14)],
                 left_arm=[(5, 15), (8, -40), (11, -55)], **AIR_LEGS)


def au():
    return swing(23, arm=[(5, 40), (8, 130), (11, 165)], fore=[(5, 10), (8, 20), (11, 25)],
                 sword=[(5, -130), (8, -120), (11, -120)], torso=[(5, -8), (8, 8), (11, 14)],
                 left_arm=[(5, -30), (8, 20), (11, 30)], **AIR_LEGS)


def ax():
    return swing(50, arm=[(10, 165), (14, 165), (18, 60), (46, 60)], fore=[(10, 25), (14, 25), (18, 0), (46, 0)],
                 sword=[(10, -120), (14, -120), (18, -165), (46, -165)], torso=[(10, 12), (14, 14), (18, -16), (46, -16)],
                 front_leg=[(10, 36), (14, 40), (18, 14), (46, 14)], back_leg=[(10, -16), (14, -18), (18, -20), (46, -20)],
                 left_arm=[(10, -120), (14, -130), (18, -30), (46, -30)])


def counter():
    return swing(26, arm=[(3, 130), (6, 65), (10, 15), (16, 15)], fore=[(3, 30), (6, 5), (10, -8), (16, -8)],
                 sword=[(3, -110), (6, -160), (10, -130), (16, -130)], torso=[(3, 10), (6, -18), (10, -24), (16, -20)],
                 front_leg=[(3, -6), (6, 30), (10, 36), (16, 36)], back_leg=[(3, 8), (6, -28), (10, -32), (16, -32)],
                 left_arm=[(3, 30), (6, -60), (10, -75), (16, -70)], hip_y=[(0, 0), (6, -26), (16, -26), (26, 0)])


def z_dash():
    return swing(29,
                 arm=[(6, -10), (9, 75), (13, 85)], fore=[(6, 30), (9, 10), (13, 5)],
                 sword=[(6, -60), (9, -170), (13, -175)], torso=[(6, 10), (9, -20), (13, -24)],
                 front_leg=[(6, -8), (9, 34), (13, 38)], back_leg=[(6, 8), (9, -30), (13, -34)],
                 left_arm=[(6, 20), (9, -60), (13, -70)])


def main():
    changed = subprocess.run(['git', 'status', '--porcelain', PROJECT], capture_output=True, text=True).stdout.strip()
    if changed:
        raise SystemExit(f'{PROJECT} has uncommitted edits. Save them first; this script rebuilds the project.')

    rig = json.load(open(RIG, encoding='utf-8'))
    next(b for b in rig['bones'] if b['name'] == 'weapon').update(x=WEAPON_X, y=WEAPON_Y)
    sword = rig['skins'][0]['attachments']['weapon']['weapon_sword']
    sword.update(scaleX=SWORD_SCALE, scaleY=SWORD_SCALE, y=round(sword['height'] * SWORD_SCALE * 0.34))
    REST.update(lumi_motion.stance(rig))
    rig['animations'] = {
        's1': z_dash(),
        'x1': x1(), 'xx': xx(), 'zx': zx(), 'a1': a1(), 'au': au(), 'ax': ax(), 'counter': counter(),
    }
    paint_hurt_face.main()
    rig['animations'].update(lumi_motion.build(rig))
    json.dump(rig, open(RIG, 'w', encoding='utf-8', newline='\n'), indent=1)
    if os.path.exists(PROJECT):
        os.remove(PROJECT)
    subprocess.run([SPINE, '-i', RIG, '-o', PROJECT, '-r'], check=True)
    subprocess.run([SPINE, '-i', PROJECT, '-o', EXPORT, '-e', 'binary+pack'], check=True)


if __name__ == '__main__':
    main()
