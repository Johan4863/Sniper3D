"""
Generates Assets/Maps/sample.unity (Level 1 - The Table): a hand-designed dinner party.

A 4 x 6 dining table with a red runner. Dishes and decorations give cover; five of them are
hazards placed along the routes (they topple onto or electrocute whoever is next to them):
the three-tier cake, the wine bottles, the candelabra, the old radio and the toaster.

- Guard 1 walks the outer edge of the table (bodies there fall off the table).
- Guard 2 circles the cake, passing the wine bottles and the candelabra.
- The target walks between the bread and the candelabra, past the toaster.
- The sniper's viewpoints are placed around the table by ViewpointRing (fixed seed).

Run from the repository root:  python Tools/scenegen/table_level.py
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(__file__))
from ygen import Scene, write, write_material, stable_guid, look_euler, v3, color, fmt
from desk_level import (SceneFile, waypoint_cleanup, script_guid, hide_prefab_table,
                        BASE_SCENE, ROOT, MAT_DIR, MAT_TOP)

TABLE = (4.0, 6.0)        # playable surface (x, z)
POINT_Y = 0.5
NPC_Y = 0.517
WALLS = 9                  # "Walls" layer: blocks shots and sight
AI_GUID = '1991df3b84c5b2843aeddc9aaac6b49d'

GUARD_LOOP = [(1.75, -2.75), (1.75, 2.75), (-1.75, 2.75), (-1.75, -2.75)]
INNER_LOOP = [(-0.6, -0.6), (0.6, -0.6), (0.6, 0.6), (-0.6, 0.6)]
TARGET_LOOP = [(-1.1, -1.9), (1.2, -1.9), (1.2, -1.0), (-1.1, -1.0)]
ESCAPE = [(1.9, -0.6), (1.9, 1.0), (1.9, 2.9)]
CIVILIAN = (0.45, 2.55)
CIVILIAN_SPOTS = [(-1.2, 2.3), (1.15, 1.25), (-0.3, -2.45)]


def hazard_fields(kind, reach, width, label):
    return '  kind: %d\n  reach: %s\n  width: %s\n  label: %s\n' % (kind, fmt(reach), fmt(width), label)


def build_props(used_ids):
    m = {
        'wood': write_material(MAT_DIR, 'Table Walnut', (0.3, 0.17, 0.1), gloss=0.5),
        'wood_dark': write_material(MAT_DIR, 'Wood Dark', (0.2, 0.12, 0.08), gloss=0.3),
        'floor': write_material(MAT_DIR, 'Floor Dark Wood', (0.16, 0.1, 0.07), gloss=0.35),
        'porcelain': write_material(MAT_DIR, 'Porcelain', (0.93, 0.92, 0.88), gloss=0.85),
        'icing': write_material(MAT_DIR, 'Icing', (0.98, 0.9, 0.92), gloss=0.4),
        'icing_pink': write_material(MAT_DIR, 'Icing Pink', (0.95, 0.55, 0.65), gloss=0.4),
        'bottle': write_material(MAT_DIR, 'Bottle Glass', (0.08, 0.25, 0.12), gloss=0.95, metal=0.2),
        'label': write_material(MAT_DIR, 'Paper', (0.9, 0.87, 0.78), gloss=0.05),
        'brass': write_material(MAT_DIR, 'Brass', (0.75, 0.58, 0.25), gloss=0.8, metal=0.9),
        'candle': write_material(MAT_DIR, 'Candle Wax', (0.95, 0.93, 0.85), gloss=0.3),
        'flame': write_material(MAT_DIR, 'Candle Flame', (1, 0.7, 0.3), emission=(2.0, 1.2, 0.4)),
        'radio': write_material(MAT_DIR, 'Radio Bakelite', (0.35, 0.18, 0.1), gloss=0.7),
        'grille': write_material(MAT_DIR, 'Radio Grille', (0.85, 0.78, 0.6), gloss=0.2),
        'chrome': write_material(MAT_DIR, 'Chrome', (0.8, 0.8, 0.82), gloss=0.9, metal=1.0),
        'vase': write_material(MAT_DIR, 'Vase Blue', (0.15, 0.3, 0.6), gloss=0.85),
        'flower': write_material(MAT_DIR, 'Flower Yellow', (1.0, 0.8, 0.2), gloss=0.3),
        'flower2': write_material(MAT_DIR, 'Flower Red', (0.85, 0.15, 0.2), gloss=0.3),
        'stem': write_material(MAT_DIR, 'Leaf Green', (0.2, 0.45, 0.2), gloss=0.3),
        'gift': write_material(MAT_DIR, 'Gift Red', (0.75, 0.1, 0.12), gloss=0.5),
        'ribbon': write_material(MAT_DIR, 'Ribbon Gold', (1.0, 0.8, 0.3), gloss=0.8, metal=0.6),
        'bread': write_material(MAT_DIR, 'Bread Crust', (0.7, 0.45, 0.2), gloss=0.2),
        'cheese': write_material(MAT_DIR, 'Cheese', (1.0, 0.82, 0.35), gloss=0.3),
        'board': write_material(MAT_DIR, 'Wood', (0.42, 0.27, 0.16), gloss=0.35),
        'glass': write_material(MAT_DIR, 'Glass Clear', (0.75, 0.85, 0.9), gloss=0.95),
        'black': write_material(MAT_DIR, 'Gunmetal', (0.12, 0.12, 0.13), gloss=0.7, metal=0.8),
    }
    hazard = stable_guid('script/Hazard')
    s = Scene('table-props')
    s.used.update(int(i) for i in used_ids)
    y = MAT_TOP
    w, d = TABLE[0] + 0.6, TABLE[1] + 0.6

    # ---- Table, floor and light ----
    root = s.obj('Dining Table')
    s.obj('Table Top', pos=(0, y - 0.055, 0), scale=(w, 0.1, d), parent=root).mesh('Cube', m['wood']).box_collider()
    s.obj('Apron', pos=(0, y - 0.15, 0), scale=(w - 0.2, 0.1, d - 0.2), parent=root).mesh('Cube', m['wood_dark'])
    for i, (lx, lz) in enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)]):
        s.obj('Leg %d' % (i + 1), pos=(lx * (w / 2 - 0.2), y - 0.75, lz * (d / 2 - 0.2)), scale=(0.14, 1.3, 0.14), parent=root).mesh('Cube', m['wood_dark'])
    s.obj('Floor', pos=(0, y - 1.45, 0), scale=(60, 0.1, 60), parent=root).mesh('Cube', m['floor'])
    s.obj('Chandelier Light', pos=(0, y + 2.6, 0), parent=root).light('Point', (1.0, 0.8, 0.55), 1.3, range_=7, shadows=2)

    props = s.obj('Dinner')

    # ---- Hazards ----
    cake = s.obj('Three-tier Cake', pos=(0, y, 0), parent=props, layer=WALLS)
    s.obj('Stand', pos=(0, 0.01, 0), scale=(0.62, 0.01, 0.62), parent=cake).mesh('Cylinder', m['porcelain'])
    for i, (r, h, base, mat) in enumerate([(0.25, 0.13, 0.02, 'icing'), (0.18, 0.11, 0.15, 'icing_pink'), (0.11, 0.09, 0.26, 'icing')]):
        s.obj('Tier %d' % (i + 1), pos=(0, base + h / 2, 0), scale=(r * 2, h / 2, r * 2), parent=cake, layer=WALLS).mesh('Cylinder', m[mat]).box_collider()
    s.obj('Topper', pos=(0, 0.39, 0), scale=(0.02, 0.04, 0.02), parent=cake).mesh('Cylinder', m['candle'])
    s.obj('Topper Flame', pos=(0, 0.44, 0), scale=(0.025, 0.035, 0.025), parent=cake).mesh('Sphere', m['flame'], shadows=False)
    cake.script(hazard, hazard_fields(0, 0.5, 0.5, 'Three-tier cake'))

    wine = s.obj('Wine Bottles', pos=(-0.9, y, 1.2), parent=props, layer=WALLS)
    for i, (bx, bz) in enumerate([(-0.06, 0.0), (0.06, 0.03), (0.0, -0.08)]):
        s.obj('Bottle %d' % (i + 1), pos=(bx, 0.15, bz), scale=(0.09, 0.15, 0.09), parent=wine, layer=WALLS).mesh('Cylinder', m['bottle']).box_collider()
        s.obj('Neck %d' % (i + 1), pos=(bx, 0.35, bz), scale=(0.03, 0.06, 0.03), parent=wine).mesh('Cylinder', m['bottle'])
        s.obj('Label %d' % (i + 1), pos=(bx, 0.14, bz), scale=(0.092, 0.05, 0.092), parent=wine).mesh('Cylinder', m['label'])
    wine.script(hazard, hazard_fields(0, 0.6, 0.3, 'Wine bottles'))

    candelabra = s.obj('Candelabra', pos=(0.9, y, -1.2), parent=props, layer=WALLS)
    s.obj('Base', pos=(0, 0.015, 0), scale=(0.18, 0.015, 0.18), parent=candelabra).mesh('Cylinder', m['brass'])
    s.obj('Stem', pos=(0, 0.2, 0), scale=(0.03, 0.4, 0.03), parent=candelabra, layer=WALLS).mesh('Cube', m['brass']).box_collider()
    s.obj('Arms', pos=(0, 0.38, 0), scale=(0.34, 0.025, 0.025), parent=candelabra, layer=WALLS).mesh('Cube', m['brass']).box_collider()
    for i, cx in enumerate((-0.16, 0.0, 0.16)):
        top = 0.48 if cx == 0 else 0.44
        s.obj('Candle %d' % (i + 1), pos=(cx, top - 0.05, 0), scale=(0.035, 0.05, 0.035), parent=candelabra).mesh('Cylinder', m['candle'])
        s.obj('Flame %d' % (i + 1), pos=(cx, top + 0.025, 0), scale=(0.03, 0.045, 0.03), parent=candelabra).mesh('Sphere', m['flame'], shadows=False)
    s.obj('Candle Light', pos=(0, 0.6, 0), parent=candelabra).light('Point', (1.0, 0.7, 0.35), 0.8, range_=1.6, shadows=0)
    candelabra.script(hazard, hazard_fields(0, 0.6, 0.25, 'Candelabra'))

    radio = s.obj('Old Radio', pos=(1.5, y, 2.3), rot=(0, -20, 0), parent=props, layer=WALLS)
    s.obj('Case', pos=(0, 0.1, 0), scale=(0.3, 0.2, 0.15), parent=radio, layer=WALLS).mesh('Cube', m['radio']).box_collider()
    s.obj('Grille', pos=(-0.05, 0.1, -0.076), scale=(0.15, 0.13, 0.004), parent=radio).mesh('Cube', m['grille'])
    s.obj('Dial', pos=(0.09, 0.11, -0.08), rot=(90, 0, 0), scale=(0.05, 0.008, 0.05), parent=radio).mesh('Cylinder', m['brass'])
    s.obj('Cable', pos=(0.1, 0.005, 0.18), rot=(0, 25, 0), scale=(0.012, 0.01, 0.3), parent=radio).mesh('Cube', m['black'])
    radio.script(hazard, hazard_fields(1, 0.55, 0, 'Old radio'))

    toaster = s.obj('Toaster', pos=(-1.5, y, -2.2), rot=(0, 15, 0), parent=props, layer=WALLS)
    s.obj('Body', pos=(0, 0.09, 0), scale=(0.25, 0.18, 0.15), parent=toaster, layer=WALLS).mesh('Cube', m['chrome']).box_collider()
    for i, sx in enumerate((-0.05, 0.05)):
        s.obj('Slot %d' % (i + 1), pos=(sx, 0.181, 0), scale=(0.03, 0.004, 0.11), parent=toaster).mesh('Cube', m['black'])
    s.obj('Lever', pos=(0.13, 0.12, 0), scale=(0.02, 0.02, 0.04), parent=toaster).mesh('Cube', m['black'])
    toaster.script(hazard, hazard_fields(1, 0.55, 0, 'Toaster'))

    # ---- Cover ----
    vase = s.obj('Flower Vase', pos=(0, y, 2.2), parent=props, layer=WALLS)
    s.obj('Vase', pos=(0, 0.16, 0), scale=(0.18, 0.16, 0.18), parent=vase, layer=WALLS).mesh('Cylinder', m['vase']).box_collider()
    for i, (fx, fy, fz, mat) in enumerate([(0, 0.46, 0, 'flower'), (0.07, 0.42, 0.04, 'flower2'), (-0.06, 0.43, -0.03, 'flower'), (0.02, 0.4, -0.08, 'flower2')]):
        s.obj('Stem %d' % (i + 1), pos=(fx * 0.5, 0.36, fz * 0.5), scale=(0.012, 0.06, 0.012), parent=vase).mesh('Cylinder', m['stem'])
        s.obj('Flower %d' % (i + 1), pos=(fx, fy, fz), scale=(0.08, 0.06, 0.08), parent=vase).mesh('Sphere', m[mat])

    gift = s.obj('Gift Box', pos=(1.4, y, 0.3), rot=(0, 12, 0), parent=props, layer=WALLS)
    s.obj('Box', pos=(0, 0.14, 0), scale=(0.28, 0.28, 0.28), parent=gift, layer=WALLS).mesh('Cube', m['gift']).box_collider()
    s.obj('Ribbon A', pos=(0, 0.141, 0), scale=(0.285, 0.285, 0.04), parent=gift).mesh('Cube', m['ribbon'])
    s.obj('Ribbon B', pos=(0, 0.141, 0), scale=(0.04, 0.285, 0.285), parent=gift).mesh('Cube', m['ribbon'])
    s.obj('Bow', pos=(0, 0.3, 0), scale=(0.1, 0.05, 0.1), parent=gift).mesh('Sphere', m['ribbon'])

    teapot = s.obj('Teapot', pos=(-1.3, y, 0.2), rot=(0, 30, 0), parent=props, layer=WALLS)
    s.obj('Pot', pos=(0, 0.11, 0), scale=(0.24, 0.2, 0.24), parent=teapot, layer=WALLS).mesh('Sphere', m['porcelain']).box_collider()
    s.obj('Lid', pos=(0, 0.22, 0), scale=(0.08, 0.03, 0.08), parent=teapot).mesh('Sphere', m['porcelain'])
    s.obj('Spout', pos=(0.15, 0.13, 0), rot=(0, 0, -50), scale=(0.03, 0.07, 0.03), parent=teapot).mesh('Cylinder', m['porcelain'])
    s.obj('Handle', pos=(-0.14, 0.12, 0), scale=(0.03, 0.1, 0.06), parent=teapot).mesh('Cube', m['porcelain'])

    bread = s.obj('Bread Loaf', pos=(-0.4, y, -1.6), rot=(0, 8, 0), parent=props, layer=WALLS)
    s.obj('Loaf', pos=(0, 0.07, 0), rot=(0, 0, 90), scale=(0.14, 0.18, 0.16), parent=bread, layer=WALLS).mesh('Capsule', m['bread']).box_collider()

    cheese = s.obj('Cheese Board', pos=(0.5, y, 1.6), rot=(0, -15, 0), parent=props, layer=WALLS)
    s.obj('Board', pos=(0, 0.012, 0), scale=(0.42, 0.024, 0.26), parent=cheese).mesh('Cube', m['board'])
    s.obj('Wedge', pos=(-0.06, 0.07, 0), rot=(0, 20, 0), scale=(0.16, 0.1, 0.12), parent=cheese, layer=WALLS).mesh('Cube', m['cheese']).box_collider()
    s.obj('Wheel', pos=(0.11, 0.06, 0.02), scale=(0.12, 0.04, 0.12), parent=cheese).mesh('Cylinder', m['cheese'])

    # ---- Table setting (decoration, no collision) ----
    setting = s.obj('Table Setting', parent=props)
    for i, (px, pz) in enumerate([(-1.55, -1.2), (-1.55, 1.2), (1.55, -1.2), (1.55, 1.2), (0, -2.65), (0, 2.75)]):
        s.obj('Plate %d' % (i + 1), pos=(px, y + 0.006, pz), scale=(0.26, 0.006, 0.26), parent=setting).mesh('Cylinder', m['porcelain'])
        gx = px - 0.2 if px > 0 else px + 0.2
        s.obj('Glass %d' % (i + 1), pos=(gx, y + 0.06, pz + 0.18), scale=(0.06, 0.06, 0.06), parent=setting).mesh('Cylinder', m['glass'])
    s.obj('Salt', pos=(0.3, y + 0.04, -0.3), scale=(0.04, 0.04, 0.04), parent=setting).mesh('Cylinder', m['porcelain'])
    s.obj('Pepper', pos=(0.36, y + 0.04, -0.3), scale=(0.04, 0.04, 0.04), parent=setting).mesh('Cylinder', m['black'])

    return s, ''.join(o.yaml() for o in s.objects), [r.tr_id for r in s.roots]


def build():
    sc = SceneFile(BASE_SCENE)
    ids = Scene('table-clone')
    ids.used.update(int(d.id) for d in sc.docs if d.id.isdigit() and len(d.id) < 12)
    hide_prefab_table(sc)

    # Bigger runner on a bigger table (the mat is a 10 x 10 plane)
    sc.set_field(sc.tr('Table Mat'), 'm_LocalScale', v3((TABLE[0] / 10, 1, TABLE[1] / 10)))

    # Warm dinner light
    light = sc.comp(sc.go('Directional Light'), '108')
    sc.set_field(light, 'm_Color', '{r: 1, g: 0.9, b: 0.78, a: 1}')
    sc.set_field(light, 'm_Intensity', '0.75')

    # Guard 1: outer edge of the table
    for i, (x, z) in enumerate(GUARD_LOOP):
        sc.set_pos('Patrol Point %d' % (i + 1), (x, POINT_Y, z))
    sc.set_pos('Soldier', (GUARD_LOOP[0][0], NPC_Y, GUARD_LOOP[0][1]))
    soldier_go = sc.go('Soldier')
    soldier_ai = sc.comp(soldier_go, '114', AI_GUID)
    sc.set_list(soldier_ai, 'alertedRoute', [])   # a wounded guard runs his patrol backwards

    # The target's escape route
    escape_ids = []
    for i, (x, z) in enumerate(ESCAPE):
        sc.set_pos('Escape Point %d' % (i + 1), (x, POINT_Y, z))
        escape_ids.append(sc.tr('Escape Point %d' % (i + 1)).id)

    point_template = sc.go('Patrol Point 1')

    def route(container_name, prefix, points, after_root):
        container_tr = sc.new_empty(container_name, ids)
        point_ids = []
        for i, (x, z) in enumerate(points):
            p, _ = sc.clone(point_template, '%s %d' % (prefix, i + 1), ids)
            ptr = sc.transform(p)
            sc.add_child(container_tr, ptr)
            sc.set_pos(ptr, (x, POINT_Y, z))
            point_ids.append(ptr.id)
        sc.add_roots_after(after_root, [container_tr.id])
        return container_tr, point_ids

    escape_tr = sc.tr('Escape Route')
    inner_tr, inner_ids = route('Patrol Points B', 'Patrol Point B', INNER_LOOP, escape_tr.id)
    target_tr, target_ids = route('Target Route', 'Target Point', TARGET_LOOP, inner_tr.id)
    # Cloned points were also added to the original container: remove those links
    original = sc.tr('Patrol Points')
    for pid in inner_ids + target_ids:
        original.body = original.body.replace('  - {fileID: %s}\n' % pid, '')

    target_go = sc.go('Target')
    sc.set_pos('Target', (TARGET_LOOP[0][0], 0.535, TARGET_LOOP[0][1]))
    target_ai = sc.comp(target_go, '114', AI_GUID)
    sc.set_list(target_ai, 'waypoints', target_ids)
    sc.set_list(target_ai, 'alertedRoute', escape_ids)

    # Guard 2 circles the cake
    guard2, mapping = sc.clone(soldier_go, 'Soldier 2', ids)
    guard2_tr = sc.transform(guard2)
    sc.set_pos(guard2_tr, (INNER_LOOP[0][0], NPC_Y, INNER_LOOP[0][1]))
    ai2 = sc.comp(guard2, '114', AI_GUID)
    sc.set_list(ai2, 'waypoints', inner_ids)
    sc.set_list(ai2, 'alertedRoute', [])
    for d in sc.docs:
        if d.id in mapping.values() and d.type == '1' and re.search(r'm_Name: NamePlate', d.body):
            sc.rename(d, 'NamePlate Brock Ironside')
        if d.id in mapping.values() and d.type == '114' and 'm_text:' in d.body:
            d.body = re.sub(r'(  m_text: ).*', r'\1Brock Ironside', d.body)
    # Clone was added under the original's parent list only if it had one; Soldier is a root
    sc.add_roots_after(sc.tr('Soldier').id, [guard2_tr.id])

    # Civilians
    sc.set_pos('Civilian', (CIVILIAN[0], 0.504, CIVILIAN[1]))
    setup = sc.comp(sc.go('Mission Setup'), '114')
    setup.body = re.sub(r'  extraCivilianSpots:\n(?:  - \{[^}]*\}\n)+',
                        '  extraCivilianSpots:\n' + ''.join('  - %s\n' % v3((x, 0.504, z)) for x, z in CIVILIAN_SPOTS),
                        setup.body)

    # Devices
    sc.set_pos('Alarm Box', (-1.45, 0.476, 0.9))
    cam_pos = (1.95, 0.8, -2.95)
    _, yaw, _ = look_euler(cam_pos, (0.0, 0.4, 0.0))
    sc.set_pos('Security Camera', cam_pos, (12, yaw, 0))
    sc.set_pos('Decoy Car', (-0.55, MAT_TOP, 2.35), (0, 70, 0))

    waypoint_cleanup(sc, ['Patrol Point', 'Escape Point', 'Target Point'], hide=True)

    # Props and the viewpoint ring
    body, props_yaml, props_roots = build_props(ids.used)
    ring = body.obj('Viewpoint Ring')
    ring.script(stable_guid('script/ViewpointRing'),
                '  cameraSwitcher: {fileID: %s}\n  size: {x: %s, y: %s}\n  surfaceY: %s\n'
                '  minDistance: 1\n  maxDistance: 2.2\n  minHeight: 1.1\n  maxHeight: 3\n  seed: 7\n'
                % (sc.comp(sc.go('Camera Switcher'), '114', script_guid('CameraSwitcher')).id, TABLE[0], TABLE[1], MAT_TOP))
    props_yaml += ring.yaml()

    text = sc.text()
    roots_at = text.index('--- !u!1660057539')
    text = text[:roots_at] + props_yaml + text[roots_at:]
    anchor = '  - {fileID: %s}\n' % sc.tr('Alarm Box').id
    text = text.replace(anchor, anchor + ''.join('  - {fileID: %d}\n' % r for r in props_roots + [ring.tr_id]), 1)

    write(os.path.join(ROOT, 'Maps', 'sample.unity'), text)
    print('sample.unity written')


if __name__ == '__main__':
    build()
