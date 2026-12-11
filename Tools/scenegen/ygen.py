"""
Tiny Unity scene YAML writer used to generate Sniper3D scenes without the editor.

Objects are built from built-in primitives, lights, cameras and MonoBehaviours.
File IDs and asset GUIDs are derived from names, so regenerating a scene gives the
same IDs (references from other files stay valid).
"""
import hashlib
import math
import os

BUILTIN_MESH = {
    'Cube': 10202, 'Cylinder': 10206, 'Sphere': 10207, 'Capsule': 10208, 'Plane': 10209, 'Quad': 10210,
}


def stable_guid(name):
    return hashlib.md5(('sniper3d:' + name).encode()).hexdigest()


def quat_from_euler(x, y, z):
    """Unity euler angles (degrees, applied Z, X, Y) to quaternion (x, y, z, w)."""
    hx, hy, hz = (math.radians(a) * 0.5 for a in (x, y, z))
    cx, sx = math.cos(hx), math.sin(hx)
    cy, sy = math.cos(hy), math.sin(hy)
    cz, sz = math.cos(hz), math.sin(hz)
    # q = qy * qx * qz
    qw = cy * cx * cz + sy * sx * sz
    qx = cy * sx * cz + sy * cx * sz
    qy = sy * cx * cz - cy * sx * sz
    qz = cy * cx * sz - sy * sx * cz
    return (qx, qy, qz, qw)


def look_euler(frm, to):
    """Euler angles (pitch, yaw, 0) for a camera at frm looking at to."""
    dx, dy, dz = to[0] - frm[0], to[1] - frm[1], to[2] - frm[2]
    yaw = math.degrees(math.atan2(dx, dz))
    pitch = -math.degrees(math.atan2(dy, math.hypot(dx, dz)))
    return (pitch, yaw, 0.0)


def v3(v):
    return '{x: %s, y: %s, z: %s}' % tuple(fmt(c) for c in v)


def q4(q):
    return '{x: %s, y: %s, z: %s, w: %s}' % tuple(fmt(c) for c in q)


def color(c):
    r, g, b = c[:3]
    a = c[3] if len(c) > 3 else 1
    return '{r: %s, g: %s, b: %s, a: %s}' % (fmt(r), fmt(g), fmt(b), fmt(a))


def fmt(x):
    if isinstance(x, (int,)) and not isinstance(x, bool):
        return str(x)
    s = ('%.6f' % x).rstrip('0').rstrip('.')
    return '0' if s in ('-0', '') else s


def ref(file_id):
    return '{fileID: %s}' % (file_id or 0)


def asset_ref(guid, file_id=11500000, type_=3):
    return '{fileID: %d, guid: %s, type: %d}' % (file_id, guid, type_)


HEADER = '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'

SCENE_SETTINGS = '''--- !u!29 &1
OcclusionCullingSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_OcclusionBakeSettings:
    smallestOccluder: 5
    smallestHole: 0.25
    backfaceThreshold: 100
  m_SceneGUID: 00000000000000000000000000000000
  m_OcclusionCullingData: {fileID: 0}
--- !u!104 &2
RenderSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 9
  m_Fog: %(fog)d
  m_FogColor: %(fog_color)s
  m_FogMode: 3
  m_FogDensity: %(fog_density)s
  m_LinearFogStart: 0
  m_LinearFogEnd: 300
  m_AmbientSkyColor: %(ambient_sky)s
  m_AmbientEquatorColor: %(ambient_equator)s
  m_AmbientGroundColor: %(ambient_ground)s
  m_AmbientIntensity: 1
  m_AmbientMode: 1
  m_SubtractiveShadowColor: {r: 0.42, g: 0.478, b: 0.627, a: 1}
  m_SkyboxMaterial: {fileID: 0}
  m_HaloStrength: 0.5
  m_FlareStrength: 1
  m_FlareFadeSpeed: 3
  m_HaloTexture: {fileID: 0}
  m_SpotCookie: {fileID: 10001, guid: 0000000000000000e000000000000000, type: 0}
  m_DefaultReflectionMode: 0
  m_DefaultReflectionResolution: 128
  m_ReflectionBounces: 1
  m_ReflectionIntensity: 0.5
  m_CustomReflection: {fileID: 0}
  m_Sun: {fileID: 0}
  m_IndirectSpecularColor: {r: 0, g: 0, b: 0, a: 1}
  m_UseRadianceAmbientProbe: 0
--- !u!157 &3
LightmapSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 12
  m_GIWorkflowMode: 1
  m_GISettings:
    serializedVersion: 2
    m_BounceScale: 1
    m_IndirectOutputScale: 1
    m_AlbedoBoost: 1
    m_EnvironmentLightingMode: 0
    m_EnableBakedLightmaps: 0
    m_EnableRealtimeLightmaps: 0
  m_LightmapEditorSettings:
    serializedVersion: 12
    m_Resolution: 2
    m_BakeResolution: 40
    m_AtlasSize: 1024
    m_AO: 0
    m_AOMaxDistance: 1
    m_CompAOExponent: 1
    m_CompAOExponentDirect: 0
    m_ExtractAmbientOcclusion: 0
    m_Padding: 2
    m_LightmapParameters: {fileID: 0}
    m_LightmapsBakeMode: 1
    m_TextureCompression: 1
    m_FinalGather: 0
    m_FinalGatherFiltering: 1
    m_FinalGatherRayCount: 256
    m_ReflectionCompression: 2
    m_MixedBakeMode: 2
    m_BakeBackend: 1
    m_PVRSampling: 1
    m_PVRDirectSampleCount: 32
    m_PVRSampleCount: 512
    m_PVRBounces: 2
    m_PVREnvironmentSampleCount: 256
    m_PVREnvironmentReferencePointCount: 2048
    m_PVRFilteringMode: 1
    m_PVRDenoiserTypeDirect: 1
    m_PVRDenoiserTypeIndirect: 1
    m_PVRDenoiserTypeAO: 1
    m_PVRFilterTypeDirect: 0
    m_PVRFilterTypeIndirect: 0
    m_PVRFilterTypeAO: 0
    m_PVREnvironmentMIS: 1
    m_PVRCulling: 1
    m_PVRFilteringGaussRadiusDirect: 1
    m_PVRFilteringGaussRadiusIndirect: 5
    m_PVRFilteringGaussRadiusAO: 2
    m_PVRFilteringAtrousPositionSigmaDirect: 0.5
    m_PVRFilteringAtrousPositionSigmaIndirect: 2
    m_PVRFilteringAtrousPositionSigmaAO: 1
    m_ExportTrainingData: 0
    m_TrainingDataDestination: TrainingData
    m_LightProbeSampleCountMultiplier: 4
  m_LightingDataAsset: {fileID: 0}
  m_LightingSettings: {fileID: 0}
--- !u!196 &4
NavMeshSettings:
  serializedVersion: 2
  m_ObjectHideFlags: 0
  m_BuildSettings:
    serializedVersion: 3
    agentTypeID: 0
    agentRadius: 0.5
    agentHeight: 2
    agentSlope: 45
    agentClimb: 0.4
    ledgeDropHeight: 0
    maxJumpAcrossDistance: 0
    minRegionArea: 2
    manualCellSize: 0
    cellSize: 0.16666667
    manualTileSize: 0
    tileSize: 256
    buildHeightMesh: 0
    maxJobWorkers: 0
    preserveTilesOutsideBounds: 0
    debug:
      m_Flags: 0
  m_NavMeshData: {fileID: 0}
'''

COMMON = '''  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
'''


class Obj:
    """A GameObject being built: holds its transform values, children and components."""

    def __init__(self, scene, name, pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), parent=None,
                 layer=0, tag='Untagged', active=True):
        self.scene = scene
        self.name = name
        self.go_id = scene.new_id(name + '/go')
        self.tr_id = scene.new_id(name + '/tr')
        self.pos, self.rot, self.scale = pos, rot, scale
        self.parent = parent
        self.layer, self.tag, self.active = layer, tag, active
        self.children = []
        self.components = []  # (id, yaml text)
        if parent is not None:
            parent.children.append(self)
        else:
            scene.roots.append(self)
        scene.objects.append(self)

    def add(self, type_id, cls, body, key):
        cid = self.scene.new_id('%s/%s' % (self.name, key))
        text = '--- !u!%d &%d\n%s:\n%s  m_GameObject: {fileID: %d}\n%s' % (type_id, cid, cls, COMMON, self.go_id, body)
        self.components.append((cid, text))
        return cid

    def yaml(self):
        comps = ''.join('  - component: {fileID: %d}\n' % self.tr_id for _ in [0])
        comps += ''.join('  - component: {fileID: %d}\n' % cid for cid, _ in self.components)
        rot = self.rot if len(self.rot) == 4 else quat_from_euler(*self.rot)
        euler = self.rot if len(self.rot) == 3 else (0, 0, 0)
        out = ('--- !u!1 &%d\nGameObject:\n%s  serializedVersion: 6\n  m_Component:\n%s'
               '  m_Layer: %d\n  m_Name: %s\n  m_TagString: %s\n  m_Icon: {fileID: 0}\n'
               '  m_NavMeshLayer: 0\n  m_StaticEditorFlags: 0\n  m_IsActive: %d\n') % (
            self.go_id, COMMON, comps, self.layer, self.name, self.tag, 1 if self.active else 0)
        children = ''.join('  - {fileID: %d}\n' % c.tr_id for c in self.children)
        out += ('--- !u!4 &%d\nTransform:\n%s  m_GameObject: {fileID: %d}\n  serializedVersion: 2\n'
                '  m_LocalRotation: %s\n  m_LocalPosition: %s\n  m_LocalScale: %s\n'
                '  m_ConstrainProportionsScale: 0\n  m_Children:%s\n  m_Father: {fileID: %d}\n'
                '  m_LocalEulerAnglesHint: %s\n') % (
            self.tr_id, COMMON, self.go_id, q4(rot), v3(self.pos), v3(self.scale),
            (' []' if not self.children else '\n' + children.rstrip('\n')),
            self.parent.tr_id if self.parent else 0, v3(euler))
        for _, text in self.components:
            out += text
        return out

    # ---- Components ----

    def mesh(self, mesh, material_guid, shadows=True):
        self.add(33, 'MeshFilter', '  m_Mesh: {fileID: %d, guid: 0000000000000000e000000000000000, type: 0}\n' % BUILTIN_MESH[mesh], 'mf')
        self.add(23, 'MeshRenderer', MESH_RENDERER % {
            'shadows': 1 if shadows else 0,
            'material': '{fileID: 2100000, guid: %s, type: 2}' % material_guid}, 'mr')
        return self

    def box_collider(self, size=(1, 1, 1), center=(0, 0, 0)):
        self.add(65, 'BoxCollider', COLLIDER_HEAD + '  serializedVersion: 3\n  m_Size: %s\n  m_Center: %s\n' % (v3(size), v3(center)), 'bc')
        return self

    def capsule_collider(self, radius=0.5, height=2, direction=1):
        self.add(136, 'CapsuleCollider', COLLIDER_HEAD + '  serializedVersion: 2\n  m_Radius: %s\n  m_Height: %s\n  m_Direction: %d\n  m_Center: {x: 0, y: 0, z: 0}\n' % (fmt(radius), fmt(height), direction), 'cc')
        return self

    def sphere_collider(self, radius=0.5):
        self.add(135, 'SphereCollider', COLLIDER_HEAD + '  serializedVersion: 3\n  m_Radius: %s\n  m_Center: {x: 0, y: 0, z: 0}\n' % fmt(radius), 'sc')
        return self

    def light(self, kind='Point', col=(1, 1, 1), intensity=1.0, range_=10, spot_angle=30, shadows=2):
        type_id = {'Spot': 0, 'Directional': 1, 'Point': 2}[kind]
        self.add(108, 'Light', LIGHT % {
            'type': type_id, 'color': color(col), 'intensity': fmt(intensity), 'range': fmt(range_),
            'spot': fmt(spot_angle), 'inner': fmt(spot_angle * 0.7), 'shadows': shadows}, 'light')
        return self

    def camera(self, background=(0, 0, 0), fov=60, near=0.05):
        self.add(20, 'Camera', CAMERA % {'bg': color(background), 'fov': fmt(fov), 'near': fmt(near)}, 'cam')
        self.add(81, 'AudioListener', '  m_Enabled: 1\n', 'listener')
        return self

    def script(self, guid, fields='', key='mb'):
        body = ('  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: %s\n  m_Name: \n  m_EditorClassIdentifier: \n%s'
                % (asset_ref(guid), fields))
        return self.add(114, 'MonoBehaviour', body, key)


COLLIDER_HEAD = '''  m_Material: {fileID: 0}
  m_IncludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_ExcludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_LayerOverridePriority: 0
  m_IsTrigger: 0
  m_ProvidesContacts: 0
  m_Enabled: 1
'''

MESH_RENDERER = '''  m_Enabled: 1
  m_CastShadows: %(shadows)d
  m_ReceiveShadows: 1
  m_DynamicOccludee: 1
  m_StaticShadowCaster: 0
  m_MotionVectors: 1
  m_LightProbeUsage: 1
  m_ReflectionProbeUsage: 1
  m_RayTracingMode: 2
  m_RayTraceProcedural: 0
  m_RenderingLayerMask: 1
  m_RendererPriority: 0
  m_Materials:
  - %(material)s
  m_StaticBatchInfo:
    firstSubMesh: 0
    subMeshCount: 0
  m_StaticBatchRoot: {fileID: 0}
  m_ProbeAnchor: {fileID: 0}
  m_LightProbeVolumeOverride: {fileID: 0}
  m_ScaleInLightmap: 1
  m_ReceiveGI: 1
  m_PreserveUVs: 0
  m_IgnoreNormalsForChartDetection: 0
  m_ImportantGI: 0
  m_StitchLightmapSeams: 1
  m_SelectedEditorRenderState: 3
  m_MinimumChartSize: 4
  m_AutoUVMaxDistance: 0.5
  m_AutoUVMaxAngle: 89
  m_LightmapParameters: {fileID: 0}
  m_SortingLayerID: 0
  m_SortingLayer: 0
  m_SortingOrder: 0
  m_AdditionalVertexStreams: {fileID: 0}
'''

LIGHT = '''  m_Enabled: 1
  serializedVersion: 10
  m_Type: %(type)d
  m_Shape: 0
  m_Color: %(color)s
  m_Intensity: %(intensity)s
  m_Range: %(range)s
  m_SpotAngle: %(spot)s
  m_InnerSpotAngle: %(inner)s
  m_CookieSize: 10
  m_Shadows:
    m_Type: %(shadows)d
    m_Resolution: -1
    m_CustomResolution: -1
    m_Strength: 1
    m_Bias: 0.05
    m_NormalBias: 0.4
    m_NearPlane: 0.1
    m_CullingMatrixOverride:
      e00: 1
      e01: 0
      e02: 0
      e03: 0
      e10: 0
      e11: 1
      e12: 0
      e13: 0
      e20: 0
      e21: 0
      e22: 1
      e23: 0
      e30: 0
      e31: 0
      e32: 0
      e33: 1
    m_UseCullingMatrixOverride: 0
  m_Cookie: {fileID: 0}
  m_DrawHalo: 0
  m_Flare: {fileID: 0}
  m_RenderMode: 0
  m_CullingMask:
    serializedVersion: 2
    m_Bits: 4294967295
  m_RenderingLayerMask: 1
  m_Lightmapping: 4
  m_LightShadowCasterMode: 0
  m_AreaSize: {x: 1, y: 1}
  m_BounceIntensity: 1
  m_ColorTemperature: 6570
  m_UseColorTemperature: 0
  m_BoundingSphereOverride: {x: 0, y: 0, z: 0, w: 0}
  m_UseBoundingSphereOverride: 0
  m_UseViewFrustumForShadowCasterCull: 1
  m_ShadowRadius: 0
  m_ShadowAngle: 0
'''

CAMERA = '''  m_Enabled: 1
  serializedVersion: 2
  m_ClearFlags: 2
  m_BackGroundColor: %(bg)s
  m_projectionMatrixMode: 1
  m_GateFitMode: 2
  m_FOVAxisMode: 0
  m_Iso: 200
  m_ShutterSpeed: 0.005
  m_Aperture: 16
  m_FocusDistance: 10
  m_FocalLength: 50
  m_BladeCount: 5
  m_Curvature: {x: 2, y: 11}
  m_BarrelClipping: 0.25
  m_Anamorphism: 0
  m_SensorSize: {x: 36, y: 24}
  m_LensShift: {x: 0, y: 0}
  m_NormalizedViewPortRect:
    serializedVersion: 2
    x: 0
    y: 0
    width: 1
    height: 1
  near clip plane: %(near)s
  far clip plane: 100
  field of view: %(fov)s
  orthographic: 0
  orthographic size: 5
  m_Depth: 0
  m_CullingMask:
    serializedVersion: 2
    m_Bits: 4294967295
  m_RenderingPath: -1
  m_TargetTexture: {fileID: 0}
  m_TargetDisplay: 0
  m_TargetEye: 3
  m_HDR: 1
  m_AllowMSAA: 1
  m_AllowDynamicResolution: 0
  m_ForceIntoRT: 0
  m_OcclusionCulling: 1
  m_StereoConvergence: 10
  m_StereoSeparation: 0.022
'''


class Scene:
    def __init__(self, name):
        self.name = name
        self.roots = []
        self.objects = []
        self.used = set()

    def new_id(self, key):
        h = int(hashlib.md5(('%s:%s' % (self.name, key)).encode()).hexdigest()[:8], 16)
        i = 100000000 + h % 2000000000
        while i in self.used:
            i += 1
        self.used.add(i)
        return i

    def obj(self, *args, **kwargs):
        return Obj(self, *args, **kwargs)

    def yaml(self, ambient=((0.2, 0.2, 0.22), (0.12, 0.12, 0.13), (0.05, 0.05, 0.05)),
             fog=False, fog_color=(0, 0, 0), fog_density=0.02):
        out = HEADER + SCENE_SETTINGS % {
            'fog': 1 if fog else 0, 'fog_color': color(fog_color), 'fog_density': fmt(fog_density),
            'ambient_sky': color(ambient[0]), 'ambient_equator': color(ambient[1]), 'ambient_ground': color(ambient[2])}
        for o in self.objects:
            out += o.yaml()
        out += '--- !u!1660057539 &9223372036854775807\nSceneRoots:\n  m_ObjectHideFlags: 0\n  m_Roots:\n'
        out += ''.join('  - {fileID: %d}\n' % r.tr_id for r in self.roots)
        return out


# ---- Materials ----

MATERIAL = '''%%YAML 1.1
%%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: %(name)s
  m_Shader: {fileID: 46, guid: 0000000000000000f000000000000000, type: 0}
  m_Parent: {fileID: 0}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords:%(keywords)s
  m_InvalidKeywords: []
  m_LightmapFlags: %(lightmap_flags)d
  m_EnableInstancingVariants: 0
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap: {}
  disabledShaderPasses: []
  m_LockedProperties:
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs: []
    m_Ints: []
    m_Floats:
    - _Glossiness: %(gloss)s
    - _Metallic: %(metal)s
    - _Mode: 0
    m_Colors:
    - _Color: %(color)s
    - _EmissionColor: %(emission)s
  m_BuildTextureStacks: []
  m_AllowLocking: 1
'''


def write_material(folder, name, col, gloss=0.3, metal=0.0, emission=None):
    """Writes a Standard material (with .meta) and returns its GUID."""
    os.makedirs(folder, exist_ok=True)
    guid = stable_guid('material/' + name)
    keywords = '\n  - _EMISSION' if emission else ' []'
    text = MATERIAL % {
        'name': name, 'color': color(col), 'gloss': fmt(gloss), 'metal': fmt(metal),
        'emission': color(emission or (0, 0, 0)), 'keywords': keywords,
        'lightmap_flags': 2 if emission else 4}
    write(os.path.join(folder, name + '.mat'), text)
    write(os.path.join(folder, name + '.mat.meta'),
          'fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n'
          '  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % guid)
    return guid


def write(path, text):
    with open(path, 'w', encoding='utf-8', newline='') as f:
        f.write(text.replace('\r\n', '\n').replace('\n', '\r\n'))


def ensure_folder_meta(path):
    meta = path.rstrip('/\\') + '.meta'
    if not os.path.exists(meta):
        write(meta, 'fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n'
              '  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % stable_guid('folder/' + os.path.basename(path.rstrip('/\\'))))
