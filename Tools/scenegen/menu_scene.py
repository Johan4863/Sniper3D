"""
Generates Assets/Maps/menu.unity: the main menu room (a sniper's hideout).

Run from the repository root:  python Tools/scenegen/menu_scene.py
The menu logic is in Assets/Scripts/MenuScene/MainMenu.cs; this file only builds the room,
the camera shot anchors and the labels.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
from ygen import Scene, write, write_material, ensure_folder_meta, stable_guid, look_euler, fmt, color

ROOT = os.path.join(os.path.dirname(__file__), '..', '..', 'Whispering Death', 'Assets')
MAT_DIR = os.path.join(ROOT, 'Materials', 'Generated')

MAIN_MENU = stable_guid('script/MainMenu')
WORLD_LABEL = stable_guid('script/WorldLabel')


def materials():
    m = {}
    m['floor'] = write_material(MAT_DIR, 'Floor Dark Wood', (0.16, 0.1, 0.07), gloss=0.35)
    m['wall'] = write_material(MAT_DIR, 'Wall Plaster', (0.18, 0.19, 0.21), gloss=0.1)
    m['rug'] = write_material(MAT_DIR, 'Rug', (0.25, 0.06, 0.05), gloss=0.05)
    m['wood'] = write_material(MAT_DIR, 'Wood', (0.42, 0.27, 0.16), gloss=0.35)
    m['wood_dark'] = write_material(MAT_DIR, 'Wood Dark', (0.2, 0.12, 0.08), gloss=0.3)
    m['mat_red'] = write_material(MAT_DIR, 'Mat Red', (0.55, 0.05, 0.05), gloss=0.15)
    m['felt'] = write_material(MAT_DIR, 'Felt Green', (0.12, 0.3, 0.17), gloss=0.05)
    m['guard'] = write_material(MAT_DIR, 'Figure Guard', (0.75, 0.12, 0.1), gloss=0.6)
    m['target'] = write_material(MAT_DIR, 'Figure Target', (0.95, 0.75, 0.15), gloss=0.7, metal=0.3)
    m['civilian'] = write_material(MAT_DIR, 'Figure Civilian', (0.2, 0.4, 0.85), gloss=0.6)
    m['figure'] = write_material(MAT_DIR, 'Figure White', (0.92, 0.9, 0.86), gloss=0.6)
    m['metal'] = write_material(MAT_DIR, 'Gunmetal', (0.12, 0.12, 0.13), gloss=0.7, metal=0.8)
    m['metal_light'] = write_material(MAT_DIR, 'Steel', (0.55, 0.56, 0.58), gloss=0.75, metal=0.9)
    m['cork'] = write_material(MAT_DIR, 'Cork', (0.55, 0.4, 0.24), gloss=0.05)
    m['paper'] = write_material(MAT_DIR, 'Paper', (0.9, 0.87, 0.78), gloss=0.05)
    m['pin'] = write_material(MAT_DIR, 'Pin Red', (0.85, 0.08, 0.06), gloss=0.8)
    m['lamp'] = write_material(MAT_DIR, 'Lamp Shade', (0.08, 0.2, 0.12), gloss=0.6, metal=0.4)
    m['bulb'] = write_material(MAT_DIR, 'Bulb Glow', (1, 0.9, 0.7), emission=(1.6, 1.3, 0.9))
    m['window'] = write_material(MAT_DIR, 'Window Night', (0.05, 0.08, 0.14), emission=(0.08, 0.13, 0.25))
    m['screen'] = write_material(MAT_DIR, 'Radio Screen', (0.1, 0.3, 0.15), emission=(0.25, 0.9, 0.4))
    m['exit'] = write_material(MAT_DIR, 'Exit Glow', (0.6, 0.05, 0.05), emission=(1.5, 0.1, 0.08))
    m['book1'] = write_material(MAT_DIR, 'Book Red', (0.5, 0.08, 0.08), gloss=0.2)
    m['book2'] = write_material(MAT_DIR, 'Book Blue', (0.1, 0.18, 0.45), gloss=0.2)
    m['book3'] = write_material(MAT_DIR, 'Book Cream', (0.85, 0.8, 0.65), gloss=0.2)
    return m


def box(scene, name, pos, size, mat, parent=None, rot=(0, 0, 0), collider=False, shadows=True):
    o = scene.obj(name, pos=pos, rot=rot, scale=size, parent=parent).mesh('Cube', mat, shadows)
    if collider:
        o.box_collider()
    return o


def cyl(scene, name, pos, radius, height, mat, parent=None, rot=(0, 0, 0)):
    return scene.obj(name, pos=pos, rot=rot, scale=(radius * 2, height / 2, radius * 2), parent=parent).mesh('Cylinder', mat)


def sphere(scene, name, pos, radius, mat, parent=None):
    return scene.obj(name, pos=pos, scale=(radius * 2,) * 3, parent=parent).mesh('Sphere', mat)


def figure(scene, name, pos, mat, parent, height=0.16):
    """A toy figure (capsule body, sphere head) standing at pos (feet)."""
    r = height * 0.22
    body = scene.obj(name, pos=(pos[0], pos[1] + height / 2, pos[2]), scale=(r * 2, height / 2, r * 2), parent=parent).mesh('Capsule', mat)
    sphere(scene, name + ' Head', (pos[0], pos[1] + height + r * 0.7, pos[2]), r * 0.95, mat, parent)
    return body


def label(scene, name, pos, text, rot=(0, 0, 0), line=0.08, col=(0.85, 0.82, 0.75), anchor=4, align=1, bold=False, parent=None):
    o = scene.obj(name, pos=pos, rot=rot, parent=parent)
    text = text.replace('\\', '\\\\').replace('"', '\\"').replace('\n', '\\n')
    o.script(WORLD_LABEL, '  text: "%s"\n  color: %s\n  lineHeight: %s\n  anchor: %d\n  alignment: %d\n  bold: %d\n'
             % (text, color(col), fmt(line), anchor, align, 1 if bold else 0))
    return o


def shot(scene, parent, name, frm, to):
    return scene.obj(name, pos=frm, rot=look_euler(frm, to), parent=parent)


def build():
    m = materials()
    s = Scene('menu')

    # ---- Camera ----
    title_from, title_to = (-1.95, 1.45, -1.75), (-0.45, 0.9, 0.95)
    cam = s.obj('Main Camera', pos=title_from, rot=look_euler(title_from, title_to), tag='MainCamera')
    cam.camera(background=(0.01, 0.012, 0.018), fov=45, near=0.02)

    # ---- Lights ----
    lights = s.obj('Lights')
    s.obj('Moonlight', rot=(38, 200, 0), parent=lights).light('Directional', (0.55, 0.65, 1.0), 0.35, shadows=2)
    lamp_light_pos = (0.72, 1.13, 0.9)
    s.obj('Desk Lamp Light', pos=lamp_light_pos, rot=look_euler(lamp_light_pos, (0.05, 0.78, 0.45)), parent=lights) \
        .light('Spot', (1.0, 0.82, 0.58), 4.0, range_=3.0, spot_angle=75, shadows=2)
    s.obj('Room Fill', pos=(0, 2.9, -0.8), parent=lights).light('Point', (1.0, 0.85, 0.7), 0.7, range_=8, shadows=0)
    shelf_light = (2.35, 2.3, 1.5)
    s.obj('Shelf Spot', pos=shelf_light, rot=look_euler(shelf_light, (3.1, 1.05, 1.5)), parent=lights) \
        .light('Spot', (1.0, 0.9, 0.75), 3.5, range_=4, spot_angle=60, shadows=2)
    board_light = (-2.7, 2.6, 0.45)
    s.obj('Board Spot', pos=board_light, rot=look_euler(board_light, (-3.88, 1.55, 0.45)), parent=lights) \
        .light('Spot', (1.0, 0.88, 0.7), 3.0, range_=4, spot_angle=65, shadows=0)
    s.obj('Bench Light', pos=(-2.3, 1.7, 2.85), parent=lights).light('Point', (0.6, 1.0, 0.7), 0.6, range_=2.2, shadows=0)
    s.obj('Exit Light', pos=(2.4, 2.25, 3.6), parent=lights).light('Point', (1.0, 0.2, 0.15), 0.9, range_=2.5, shadows=0)

    # ---- Room ----
    room = s.obj('Room')
    box(s, 'Floor', (0, -0.05, 0.5), (8.2, 0.1, 8.2), m['floor'], room, collider=True)
    box(s, 'Wall Back', (0, 2, 4), (8.2, 4, 0.2), m['wall'], room)
    box(s, 'Wall Left', (-4, 2, 0.5), (0.2, 4, 8.2), m['wall'], room)
    box(s, 'Wall Right', (4, 2, 0.5), (0.2, 4, 8.2), m['wall'], room)
    box(s, 'Ceiling', (0, 4, 0.5), (8.2, 0.1, 8.2), m['wall'], room)
    box(s, 'Rug', (0, 0.006, 0.5), (3.2, 0.012, 2.2), m['rug'], room)
    window = s.obj('Window', pos=(0, 2.0, 3.89), parent=room)
    box(s, 'Pane', (0, 0, 0), (1.5, 1.0, 0.02), m['window'], window, shadows=False)
    for i, (px, py, sx, sy) in enumerate([(0, 0.52, 1.6, 0.06), (0, -0.52, 1.6, 0.06), (-0.77, 0, 0.06, 1.1), (0.77, 0, 0.06, 1.1), (0, 0, 0.04, 1.0), (0, 0, 1.5, 0.04)]):
        box(s, 'Frame %d' % (i + 1), (px, py, -0.02), (sx, sy, 0.05), m['wood_dark'], window)

    # ---- Table with the sniper's toys (title shot) ----
    table = s.obj('Table', pos=(0, 0, 0.5))
    box(s, 'Top', (0, 0.75, 0), (2.2, 0.06, 1.3), m['wood'], table, collider=True)
    for i, (lx, lz) in enumerate([(-1.0, -0.55), (1.0, -0.55), (-1.0, 0.55), (1.0, 0.55)]):
        box(s, 'Leg %d' % (i + 1), (lx, 0.36, lz), (0.07, 0.72, 0.07), m['wood'], table)
    box(s, 'Mat', (0, 0.783, 0), (1.7, 0.006, 0.75), m['mat_red'], table)
    toys = s.obj('Figures', parent=table)
    figure(s, 'Guard', (-0.5, 0.786, 0.1), m['guard'], toys)
    figure(s, 'Guard 2', (0.48, 0.786, -0.2), m['guard'], toys)
    figure(s, 'Target', (0.12, 0.786, 0.22), m['target'], toys, height=0.18)
    figure(s, 'Civilian', (-0.18, 0.786, -0.15), m['civilian'], toys)
    figure(s, 'Civilian 2', (0.62, 0.786, 0.28), m['civilian'], toys)

    rifle = s.obj('Rifle', pos=(-0.15, 0.8, -0.47), rot=(0, 8, 0), parent=table)
    cyl(s, 'Barrel', (0.12, 0.012, 0), 0.011, 0.75, m['metal'], rifle, rot=(0, 0, 90))
    box(s, 'Body', (-0.3, 0.012, 0), (0.22, 0.045, 0.04), m['metal'], rifle)
    box(s, 'Stock', (-0.52, 0.005, 0), (0.24, 0.06, 0.035), m['wood_dark'], rifle)
    cyl(s, 'Scope', (-0.27, 0.058, 0), 0.018, 0.2, m['metal'], rifle, rot=(0, 0, 90))
    cyl(s, 'Scope Mount', (-0.27, 0.035, 0), 0.008, 0.03, m['metal_light'], rifle)
    box(s, 'Magazine', (-0.28, -0.02, 0), (0.05, 0.05, 0.025), m['metal'], rifle)

    lamp = s.obj('Desk Lamp', pos=(0.88, 0.78, 0.55), parent=table)
    cyl(s, 'Base', (0, 0.008, 0), 0.08, 0.016, m['lamp'], lamp)
    box(s, 'Arm', (-0.03, 0.17, 0.0), (0.015, 0.34, 0.015), m['metal_light'], lamp, rot=(0, 0, 12))
    cyl(s, 'Shade', (-0.15, 0.35, 0), 0.07, 0.1, m['lamp'], lamp, rot=(0, 0, 35))
    sphere(s, 'Bulb', (-0.16, 0.33, 0.0), 0.025, m['bulb'], lamp)

    books = s.obj('Book Stack', pos=(-0.85, 0.78, 0.45), rot=(0, 18, 0), parent=table)
    box(s, 'Book 1', (0, 0.02, 0), (0.24, 0.04, 0.17), m['book1'], books)
    box(s, 'Book 2', (0.01, 0.055, 0), (0.22, 0.03, 0.16), m['book3'], books, rot=(0, 6, 0))
    box(s, 'Book 3', (0, 0.085, 0.01), (0.23, 0.03, 0.16), m['book2'], books, rot=(0, -5, 0))

    # ---- Mission shelf with level dioramas (play page) ----
    shelf = s.obj('Mission Shelf', pos=(3.25, 0, 1.5))
    box(s, 'Cabinet', (0, 0.5, 0), (0.7, 1.0, 2.3), m['wood_dark'], shelf, collider=True)
    box(s, 'Cabinet Top', (0, 1.01, 0), (0.76, 0.03, 2.36), m['wood'], shelf)
    sign_play = label(s, 'Sign Missions', (0.56, 2.05, 0), 'MISSIONS', rot=(0, 90, 0), line=0.18, bold=True, parent=shelf)

    d1 = s.obj('Diorama Level 1', pos=(-0.05, 1.025, -0.5), parent=shelf)
    box(s, 'Plinth', (0, 0.02, 0), (0.5, 0.04, 0.5), m['wood'], d1)
    box(s, 'Mini Table Top', (0, 0.13, 0), (0.36, 0.025, 0.36), m['figure'], d1)
    for i, (lx, lz) in enumerate([(-0.16, -0.16), (0.16, -0.16), (-0.16, 0.16), (0.16, 0.16)]):
        box(s, 'Mini Leg %d' % (i + 1), (lx, 0.08, lz), (0.025, 0.08, 0.025), m['figure'], d1)
    box(s, 'Mini Mat', (0, 0.145, 0), (0.14, 0.004, 0.34), m['mat_red'], d1)
    figure(s, 'Mini Guard', (0.02, 0.147, -0.08), m['guard'], d1, height=0.04)
    figure(s, 'Mini Target', (-0.03, 0.147, 0.06), m['target'], d1, height=0.045)
    figure(s, 'Mini Civilian', (0.04, 0.147, 0.12), m['civilian'], d1, height=0.04)
    label(s, 'Title', (-0.27, 0.34, 0), 'LEVEL 1\n<size=40>THE TABLE</size>', rot=(0, 90, 0), line=0.05, bold=True, parent=d1)

    d2 = s.obj('Diorama Level 2', pos=(-0.05, 1.025, 0.5), parent=shelf)
    box(s, 'Plinth', (0, 0.02, 0), (0.5, 0.04, 0.5), m['wood'], d2)
    box(s, 'Mini Desk Top', (0, 0.13, 0), (0.4, 0.025, 0.34), m['wood'], d2)
    box(s, 'Mini Desk Side L', (0, 0.08, -0.15), (0.38, 0.08, 0.025), m['wood_dark'], d2)
    box(s, 'Mini Desk Side R', (0, 0.08, 0.15), (0.38, 0.08, 0.025), m['wood_dark'], d2)
    box(s, 'Mini Felt', (0, 0.145, 0), (0.3, 0.004, 0.26), m['felt'], d2)
    box(s, 'Mini Books', (0.02, 0.165, -0.02), (0.07, 0.04, 0.05), m['book1'], d2)
    box(s, 'Mini Books 2', (0.02, 0.192, -0.02), (0.065, 0.015, 0.045), m['book3'], d2)
    box(s, 'Mini Laptop', (-0.07, 0.15, 0.07), (0.08, 0.006, 0.06), m['metal'], d2)
    box(s, 'Mini Laptop Screen', (-0.1, 0.175, 0.07), (0.005, 0.05, 0.06), m['metal'], d2, rot=(0, 0, -12))
    figure(s, 'Mini Guard', (0.09, 0.147, 0.08), m['guard'], d2, height=0.04)
    figure(s, 'Mini Guard 2', (-0.08, 0.147, -0.09), m['guard'], d2, height=0.04)
    figure(s, 'Mini Target', (0.08, 0.147, -0.07), m['target'], d2, height=0.045)
    label(s, 'Title', (-0.27, 0.34, 0), 'LEVEL 2\n<size=40>THE DESK</size>', rot=(0, 90, 0), line=0.05, bold=True, parent=d2)

    # ---- Corkboard with controls (controls page) ----
    board = s.obj('Corkboard', pos=(-3.87, 1.6, 0.45), rot=(0, -90, 0))
    box(s, 'Board', (0, 0, 0), (1.9, 1.15, 0.04), m['cork'], board)
    for i, (fx, fy, sx, sy) in enumerate([(0, 0.6, 1.98, 0.05), (0, -0.6, 1.98, 0.05), (-0.97, 0, 0.05, 1.25), (0.97, 0, 0.05, 1.25)]):
        box(s, 'Frame %d' % (i + 1), (fx, fy, -0.01), (sx, sy, 0.06), m['wood_dark'], board)
    sign_controls = label(s, 'Sign Controls', (0, 0.78, -0.03), 'CONTROLS', line=0.12, bold=True, parent=board)
    notes = [
        ((-0.58, 0.22), 'MOUSE\n\nAim\nLeft: shoot\nRight: steady'),
        ((0.0, 0.25), 'KEYBOARD\n\nA / D  walk\nV  intel\nR  reload\nF5  restart'),
        ((0.58, 0.2), 'CONTROLLER\n\nRight stick  aim\nRT  shoot   LT  steady\nLB / RB  walk\nY intel   X reload'),
        ((-0.35, -0.33), 'Wounded guards\ncall it in.\nFinish them.'),
        ((0.38, -0.32), 'Dead spies talk.\nCheck the intel.'),
    ]
    for i, ((nx, ny), text) in enumerate(notes):
        tilt = (-3, 2, -2, 4, -4)[i]
        note = s.obj('Note %d' % (i + 1), pos=(nx, ny, -0.03), rot=(0, 0, tilt), parent=board)
        w = 0.5 if i < 3 else 0.46
        h = 0.42 if i < 3 else 0.26
        box(s, 'Paper', (0, 0, 0), (w, h, 0.004), m['paper'], note)
        sphere(s, 'Pin', (0, h / 2 - 0.03, -0.01), 0.012, m['pin'], note)
        label(s, 'Text', (0, 0, -0.004), text, line=0.032, col=(0.12, 0.1, 0.08), parent=note)

    # ---- Radio workbench (settings page) ----
    bench = s.obj('Workbench', pos=(-2.45, 0, 3.35))
    box(s, 'Top', (0, 0.88, 0), (1.5, 0.05, 0.65), m['wood'], bench, collider=True)
    for i, (lx, lz) in enumerate([(-0.7, -0.28), (0.7, -0.28), (-0.7, 0.28), (0.7, 0.28)]):
        box(s, 'Leg %d' % (i + 1), (lx, 0.43, lz), (0.06, 0.86, 0.06), m['wood_dark'], bench)
    radio = s.obj('Radio', pos=(-0.15, 0.905, 0.05), parent=bench)
    box(s, 'Case', (0, 0.14, 0), (0.5, 0.28, 0.22), m['metal'], radio)
    box(s, 'Screen', (-0.1, 0.19, -0.111), (0.2, 0.07, 0.004), m['screen'], radio, shadows=False)
    for i, dx in enumerate((0.08, 0.17)):
        cyl(s, 'Dial %d' % (i + 1), (dx, 0.17, -0.12), 0.03, 0.02, m['metal_light'], radio, rot=(90, 0, 0))
    for i in range(5):
        box(s, 'Grille %d' % (i + 1), (-0.1, 0.06 + i * 0.016, -0.111), (0.22, 0.006, 0.004), m['metal_light'], radio)
    cyl(s, 'Antenna', (0.2, 0.45, 0.05), 0.004, 0.36, m['metal_light'], radio, rot=(0, 0, -10))
    box(s, 'Ammo Box', (0.45, 0.965, 0.05), (0.2, 0.12, 0.12), m['felt'], bench)
    sign_settings = label(s, 'Sign Settings', (-2.45, 1.75, 3.88), 'SETTINGS', rot=(0, 0, 0), line=0.14, bold=True)

    # ---- Door (quit page) ----
    door = s.obj('Door', pos=(2.45, 0, 3.87))
    box(s, 'Leaf', (0, 1.05, 0), (0.95, 2.1, 0.05), m['wood_dark'], door)
    for i, (fx, fy, sx, sy) in enumerate([(-0.52, 1.07, 0.08, 2.18), (0.52, 1.07, 0.08, 2.18), (0, 2.18, 1.12, 0.08)]):
        box(s, 'Frame %d' % (i + 1), (fx, fy, -0.02), (sx, sy, 0.08), m['wood'], door)
    sphere(s, 'Knob', (0.35, 1.0, -0.05), 0.03, m['metal_light'], door)
    box(s, 'Exit Sign', (0, 2.42, -0.02), (0.42, 0.15, 0.04), m['exit'], door, shadows=False)
    sign_quit = label(s, 'Sign Exit', (0, 2.42, -0.045), 'EXIT', line=0.09, col=(1, 0.9, 0.85), bold=True, parent=door)

    # ---- Shots ----
    shots = s.obj('Shots')
    title = shot(s, shots, 'Shot Title', title_from, title_to)
    play = shot(s, shots, 'Shot Missions', (1.45, 1.6, 1.05), (3.25, 1.15, 1.95))
    l1 = shot(s, shots, 'Shot Level 1', (2.3, 1.42, 0.55), (3.2, 1.12, 1.25))
    l1_launch = shot(s, shots, 'Shot Level 1 Launch', (2.98, 1.22, 0.97), (3.2, 1.17, 1.0))
    l2 = shot(s, shots, 'Shot Level 2', (2.3, 1.42, 1.55), (3.2, 1.12, 2.25))
    l2_launch = shot(s, shots, 'Shot Level 2 Launch', (2.98, 1.22, 1.97), (3.2, 1.17, 2.0))
    controls = shot(s, shots, 'Shot Controls', (-2.25, 1.62, 0.05), (-3.9, 1.55, -0.1))
    settings = shot(s, shots, 'Shot Settings', (-2.0, 1.55, 1.95), (-2.85, 1.0, 3.35))
    quit_ = shot(s, shots, 'Shot Exit', (1.55, 1.55, 1.95), (2.05, 1.25, 3.9))

    # ---- Menu logic ----
    def ref(o):
        return '{fileID: %d}' % o.tr_id

    def lref(o):
        # A WorldLabel component on o (its only MonoBehaviour)
        return '{fileID: %d}' % o.components[0][0]

    levels = [
        ('sample', 'Level 1  -  The Table',
         'A small side table, a red mat and a guard who never stops walking. Find the target, keep the room quiet.', l1, l1_launch),
        ('desk', 'Level 2  -  The Desk',
         'A cluttered work desk. Books, a laptop and a mug break the sight lines - for you and for the two guards on patrol.', l2, l2_launch),
    ]
    fields = ('  titleShot: %s\n  playShot: %s\n  controlsShot: %s\n  settingsShot: %s\n  quitShot: %s\n  levels:\n'
              % (ref(title), ref(play), ref(controls), ref(settings), ref(quit_)))
    for scene, name, desc, shot_o, launch_o in levels:
        fields += '  - scene: %s\n    title: %s\n    description: %s\n    shot: %s\n    launchShot: %s\n' % (
            scene, name, desc, ref(shot_o), ref(launch_o))
    fields += ('  blendTime: 1.6\n  launchBlendTime: 1.4\n  fadeTime: 0.7\n  driftPosition: 0.008\n  driftDegrees: 0.35\n'
               '  playSign: %s\n  controlsSign: %s\n  settingsSign: %s\n  quitSign: %s\n'
               % (lref(sign_play), lref(sign_controls), lref(sign_settings), lref(sign_quit)))
    s.obj('Main Menu').script(MAIN_MENU, fields)

    ambient = ((0.07, 0.075, 0.09), (0.05, 0.05, 0.055), (0.03, 0.025, 0.02))
    write(os.path.join(ROOT, 'Maps', 'menu.unity'), s.yaml(ambient=ambient))
    ensure_folder_meta(MAT_DIR)
    print('menu.unity written,', len(s.objects), 'objects')


if __name__ == '__main__':
    build()
