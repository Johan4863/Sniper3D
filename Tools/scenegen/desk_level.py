"""
Generates Assets/Maps/desk.unity (Level 2 - The Desk) from the base scene (base/table_base.unity,
the original Level 1 setup).

Level 1 provides the working setup (cameras, laser, HUD, NPC components); this script
moves the NPCs and routes, adds a second guard, a route for the target around the book
stack, desk props that block shots and sight lines, and a warmer light.

Run from the repository root:  python Tools/scenegen/desk_level.py
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(__file__))
from ygen import Scene, write, write_material, stable_guid, look_euler, quat_from_euler, v3, q4

ROOT = os.path.join(os.path.dirname(__file__), '..', '..', 'Whispering Death', 'Assets')
MAT_DIR = os.path.join(ROOT, 'Materials', 'Generated')

DOC_RE = re.compile(r'--- !u!(\d+) &(\d+)([^\n]*)\n(.*?)(?=\n--- |\Z)', re.S)

MAT_TOP = 0.3751   # height of the table mat surface
NPC_Y = 0.517
POINT_Y = 0.5


class Doc:
    def __init__(self, type_id, file_id, extra, body):
        self.type, self.id, self.extra, self.body = type_id, file_id, extra, body

    def text(self):
        return '--- !u!%s &%s%s\n%s' % (self.type, self.id, self.extra, self.body)


class SceneFile:
    def __init__(self, path):
        raw = open(path, encoding='utf-8').read().replace('\r\n', '\n')
        first = raw.index('--- !u!')
        self.header = raw[:first]
        self.docs = [Doc(*m.groups()) for m in DOC_RE.finditer(raw)]
        self.by_id = {d.id: d for d in self.docs}

    # ---- Lookup ----

    def gameobjects(self, name):
        return [d for d in self.docs if d.type == '1' and re.search(r'^  m_Name: %s$' % re.escape(name), d.body, re.M)]

    def go(self, name):
        found = self.gameobjects(name)
        assert len(found) == 1, '%s: %d matches' % (name, len(found))
        return found[0]

    def components(self, go):
        return [self.by_id[c] for c in re.findall(r'component: \{fileID: (\d+)\}', go.body)]

    def comp(self, go, type_id, script_guid=None):
        for c in self.components(go):
            if c.type == type_id and (script_guid is None or script_guid in c.body):
                return c
        raise KeyError('%s has no component %s' % (go.id, type_id))

    def transform(self, go):
        for c in self.components(go):
            if c.type in ('4', '224'):
                return c
        raise KeyError(go.id)

    def tr(self, name):
        return self.transform(self.go(name))

    # ---- Edits ----

    @staticmethod
    def set_field(doc, field, value):
        new, n = re.subn(r'^(  %s: ).*$' % re.escape(field), lambda m: m.group(1) + value, doc.body, count=1, flags=re.M)
        assert n == 1, 'field %s not found in %s' % (field, doc.id)
        doc.body = new

    @staticmethod
    def set_list(doc, field, ids):
        items = ''.join('\n  - {fileID: %s}' % i for i in ids) if ids else ' []'
        new, n = re.subn(r'^  %s:(?: \[\])?(?:\n  - \{fileID: \d+\})*' % re.escape(field),
                         '  %s:%s' % (field, items), doc.body, count=1, flags=re.M)
        assert n == 1, 'list %s not found' % field
        doc.body = new

    def set_pos(self, name_or_tr, pos, rot=None):
        t = self.tr(name_or_tr) if isinstance(name_or_tr, str) else name_or_tr
        self.set_field(t, 'm_LocalPosition', v3(pos))
        if rot is not None:
            self.set_field(t, 'm_LocalRotation', q4(quat_from_euler(*rot)))
            self.set_field(t, 'm_LocalEulerAnglesHint', v3(rot))

    def rename(self, go, name):
        self.set_field(go, 'm_Name', name)

    # ---- Cloning ----

    def subtree(self, root_go):
        out = []

        def visit(go):
            out.append(go)
            for c in self.components(go):
                out.append(c)
                if c.type in ('4', '224'):
                    for child in re.findall(r'^  - \{fileID: (\d+)\}', c.body.split('m_Children:')[1].split('m_Father')[0], re.M):
                        child_go = re.search(r'm_GameObject: \{fileID: (\d+)\}', self.by_id[child].body).group(1)
                        visit(self.by_id[child_go])
        visit(root_go)
        return out

    def clone(self, root_go, new_name, id_source):
        docs = self.subtree(root_go)
        mapping = {d.id: str(id_source.new_id('%s/%s' % (new_name, d.id))) for d in docs}
        clones = []
        for d in docs:
            body = re.sub(r'\{fileID: (\d+)\}', lambda m: '{fileID: %s}' % mapping.get(m.group(1), m.group(1)), d.body)
            c = Doc(d.type, mapping[d.id], d.extra, body)
            clones.append(c)
            self.insert(c)
        new_go = clones[0]
        self.rename(new_go, new_name)
        return new_go, mapping

    def insert(self, doc):
        """Adds a document before the SceneRoots document."""
        self.docs.insert(self.docs.index(self.roots_doc()), doc)
        self.by_id[doc.id] = doc

    def new_empty(self, name, id_source):
        """Creates an empty root GameObject at the origin. Returns its transform document."""
        go_id, tr_id = str(id_source.new_id(name + '/go')), str(id_source.new_id(name + '/tr'))
        common = ('  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n'
                  '  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n')
        go = Doc('1', go_id, '', 'GameObject:\n' + common + '  serializedVersion: 6\n  m_Component:\n'
                 '  - component: {fileID: %s}\n  m_Layer: 0\n  m_Name: %s\n  m_TagString: Untagged\n'
                 '  m_Icon: {fileID: 0}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: 0\n  m_IsActive: 1' % (tr_id, name))
        tr = Doc('4', tr_id, '', 'Transform:\n' + common + '  m_GameObject: {fileID: %s}\n  serializedVersion: 2\n'
                 '  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n'
                 '  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n  m_Children: []\n'
                 '  m_Father: {fileID: 0}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}' % go_id)
        self.insert(go)
        self.insert(tr)
        return tr

    def add_child(self, parent_tr, child_tr):
        body = parent_tr.body
        if 'm_Children: []' in body:
            body = body.replace('m_Children: []', 'm_Children:\n  - {fileID: %s}' % child_tr.id)
        else:
            body = re.sub(r'(m_Children:\n(?:  - \{fileID: \d+\}\n)*)', lambda m: m.group(1) + '  - {fileID: %s}\n' % child_tr.id, body, count=1)
        parent_tr.body = body
        self.set_field(child_tr, 'm_Father', '{fileID: %s}' % parent_tr.id)

    def roots_doc(self):
        return next(d for d in self.docs if d.type == '1660057539')

    def add_roots_after(self, after_tr_id, tr_ids):
        roots = self.roots_doc()
        anchor = '  - {fileID: %s}\n' % after_tr_id
        body = roots.body + ('\n' if not roots.body.endswith('\n') else '')
        assert anchor in body
        roots.body = body.replace(anchor, anchor + ''.join('  - {fileID: %s}\n' % i for i in tr_ids), 1).rstrip('\n')

    def text(self):
        return self.header + '\n'.join(d.text() for d in self.docs) + '\n'


def waypoint_cleanup(scene, names, hide):
    """Waypoints must never block shots or sight lines; in Level 2 they are also invisible."""
    for d in list(scene.docs):
        if d.type != '1':
            continue
        name = re.search(r'm_Name: (.*)', d.body).group(1)
        if not any(name.startswith(n) for n in names):
            continue
        for c in scene.components(d):
            if c.type == '135':
                scene.set_field(c, 'm_Enabled', '0')
            if hide and c.type == '23':
                scene.set_field(c, 'm_Enabled', '0')


DESK = (6.0, 9.0)          # playable surface (x, z)
BASE_SCENE = os.path.join(os.path.dirname(__file__), 'base', 'table_base.unity')
TABLE_PREFAB_ROOT = '919132149155446097'   # root GameObject of the IKEA table model


def hide_prefab_table(sc):
    """The small IKEA table model from the original level: hidden under the generated table."""
    prefab = next(d for d in sc.docs if d.type == '1001' and 'Table (IKEA Lack)' in d.body)
    guid = re.search(r'guid: (\w+)', prefab.body).group(1)
    anchor = '    m_Modifications:\n'
    assert anchor in prefab.body
    prefab.body = prefab.body.replace(anchor, anchor +
        '    - target: {fileID: %s, guid: %s, type: 3}\n      propertyPath: m_IsActive\n      value: 0\n      objectReference: {fileID: 0}\n'
        % (TABLE_PREFAB_ROOT, guid), 1)


def script_guid(name):
    path = os.path.join(ROOT, 'Scripts', name + '.cs.meta')
    return re.search(r'guid: (\w+)', open(path, encoding='utf-8').read()).group(1)


def desk_body(used_ids):
    """The big desk, the room floor and the desk lamp, built with ygen."""
    m = {
        'wood': write_material(MAT_DIR, 'Desk Oak', (0.45, 0.29, 0.17), gloss=0.4),
        'wood_dark': write_material(MAT_DIR, 'Wood Dark', (0.2, 0.12, 0.08), gloss=0.3),
        'floor': write_material(MAT_DIR, 'Floor Dark Wood', (0.16, 0.1, 0.07), gloss=0.35),
        'lamp': write_material(MAT_DIR, 'Lamp Shade', (0.08, 0.2, 0.12), gloss=0.6, metal=0.4),
        'bulb': write_material(MAT_DIR, 'Bulb Glow', (1, 0.9, 0.7), emission=(1.6, 1.3, 0.9)),
        'steel': write_material(MAT_DIR, 'Steel', (0.55, 0.56, 0.58), gloss=0.75, metal=0.9),
    }
    s = Scene('desk-body')
    s.used.update(int(i) for i in used_ids)
    y = MAT_TOP
    w, d = DESK[0] + 0.8, DESK[1] + 0.8

    root = s.obj('Desk')
    s.obj('Desk Top', pos=(0, y - 0.065, 0), scale=(w, 0.12, d), parent=root).mesh('Cube', m['wood']).box_collider()
    s.obj('Desk Edge', pos=(0, y - 0.16, 0), scale=(w - 0.1, 0.08, d - 0.1), parent=root).mesh('Cube', m['wood_dark'])
    for i, (lx, lz) in enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)]):
        s.obj('Leg %d' % (i + 1), pos=(lx * (w / 2 - 0.2), y - 0.95, lz * (d / 2 - 0.2)), scale=(0.16, 1.5, 0.16), parent=root).mesh('Cube', m['wood_dark'])
    s.obj('Floor', pos=(0, y - 1.75, 0), scale=(60, 0.1, 60), parent=root).mesh('Cube', m['floor'])

    lamp = s.obj('Desk Lamp', pos=(-DESK[0] / 2 - 0.2, y, DESK[1] / 2 + 0.2), rot=(0, 135, 0), parent=root)
    s.obj('Base', pos=(0, 0.015, 0), scale=(0.45, 0.015, 0.45), parent=lamp).mesh('Cylinder', m['lamp'])
    s.obj('Arm', pos=(0, 0.6, 0.12), rot=(12, 0, 0), scale=(0.05, 1.2, 0.05), parent=lamp).mesh('Cube', m['steel'])
    s.obj('Arm 2', pos=(0, 1.25, 0.5), rot=(70, 0, 0), scale=(0.05, 0.8, 0.05), parent=lamp).mesh('Cube', m['steel'])
    s.obj('Shade', pos=(0, 1.2, 0.9), rot=(-40, 0, 0), scale=(0.4, 0.15, 0.4), parent=lamp).mesh('Cylinder', m['lamp'])
    s.obj('Bulb', pos=(0, 1.13, 0.95), scale=(0.12, 0.12, 0.12), parent=lamp).mesh('Sphere', m['bulb'], shadows=False)
    light_pos = (-DESK[0] / 2 + 0.5, y + 1.15, DESK[1] / 2 - 0.5)
    s.obj('Lamp Light', pos=light_pos, rot=look_euler(light_pos, (0.4, y, 0.6)), parent=root) \
        .light('Spot', (1.0, 0.82, 0.58), 3.0, range_=10, spot_angle=95, shadows=2)
    s.obj('Fill Light', pos=(0, y + 3.5, -1.0), parent=root).light('Point', (0.85, 0.9, 1.0), 0.6, range_=12, shadows=0)

    yaml = ''.join(o.yaml() for o in s.objects)
    return s, yaml, [r.tr_id for r in s.roots]


def build():
    sc = SceneFile(BASE_SCENE)
    ids = Scene('desk-clone')
    hide_prefab_table(sc)
    ids.used.update(int(d.id) for d in sc.docs if d.id.isdigit() and len(d.id) < 12)

    felt = write_material(MAT_DIR, 'Felt Green', (0.12, 0.3, 0.17), gloss=0.05)

    # Mat: a big green felt desk pad (the mat is a 10x10 plane)
    mat_go = sc.go('Table Mat')
    mat_renderer = sc.comp(mat_go, '23')
    mat_renderer.body = re.sub(r'(m_Materials:\n  - )\{[^}]*\}', r'\g<1>{fileID: 2100000, guid: %s, type: 2}' % felt, mat_renderer.body)
    sc.set_field(sc.transform(mat_go), 'm_LocalScale', v3((DESK[0] / 10, 1, DESK[1] / 10)))

    # Warmer evening light
    light = sc.comp(sc.go('Directional Light'), '108')
    sc.set_field(light, 'm_Color', '{r: 1, g: 0.86, b: 0.68, a: 1}')
    sc.set_field(light, 'm_Intensity', '0.8')

    # Static waypoints are replaced at runtime; hide them
    waypoint_cleanup(sc, ['Patrol Point', 'Escape Point'], hide=True)

    # Level generator wired to the scene's NPCs and devices
    def comp_ref(name, script):
        return '{fileID: %s}' % sc.comp(sc.go(name), '114', script_guid(script)).id

    gen_guid = stable_guid('script/LevelGenerator')
    fields = (
        '  size: {x: %s, y: %s}\n  cellSize: 0.5\n  surfaceY: %s\n  clutter: 0.3\n  seed: 0\n'
        '  guards: {x: 3, y: 5}\n  civilians: {x: 3, y: 6}\n  securityCameras: {x: 1, y: 3}\n  decoys: {x: 1, y: 2}\n'
        '  guardSpeed: 0.3\n'
        '  guardTemplate: %s\n  target: %s\n  civilian: %s\n  securityCameraTemplate: %s\n  decoyTemplate: %s\n'
        '  alarmBox: {fileID: %s}\n  cameraSwitcher: %s\n  missionSetup: %s\n'
        '  viewMinDistance: 1.2\n  viewMaxDistance: 2.6\n  viewMinHeight: 1.3\n  viewMaxHeight: 3.6\n'
    ) % (DESK[0], DESK[1], MAT_TOP,
         comp_ref('Soldier', 'EnemyController'), comp_ref('Target', 'EnemyController'), comp_ref('Civilian', 'EnemyController'),
         comp_ref('Security Camera', 'SecurityCamera'), comp_ref('Decoy Car', 'Decoy'),
         sc.tr('Alarm Box').id, comp_ref('Camera Switcher', 'CameraSwitcher'), comp_ref('Mission Setup', 'MissionSetup'))

    body, body_yaml, body_roots = desk_body(ids.used)
    gen = body.obj('Level Generator', pos=(0, 0, 0))
    gen.script(gen_guid, fields)
    body_yaml += gen.yaml()

    text = sc.text()
    roots_at = text.index('--- !u!1660057539')
    text = text[:roots_at] + body_yaml + text[roots_at:]
    environment_anchor = '  - {fileID: %s}\n' % sc.tr('Alarm Box').id
    text = text.replace(environment_anchor, environment_anchor + ''.join('  - {fileID: %d}\n' % r for r in body_roots + [gen.tr_id]), 1)

    write(os.path.join(ROOT, 'Maps', 'desk.unity'), text)
    write(os.path.join(ROOT, 'Maps', 'desk.unity.meta'),
          'fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
          % stable_guid('scene/desk'))
    print('desk.unity written')


if __name__ == '__main__':
    build()
