"""Export Blender colour attributes, skinned meshes and socket metadata to Unity.
Small independent records let the player read just the model/LOD it needs.
"""
from io import BytesIO
from struct import pack, Struct
from math import cos, sin, sqrt, tau
from mathutils.bvhtree import BVHTree
from modelkit import unity, vec, frame, blender


VERTEX = Struct('<3h3b4B3B3B')
JOINT = Struct('<bB7f')


def octet(v):
    return max(0, min(255, round(v*255)))


def utf8(value):
    b = value.encode('utf8')
    if len(b)>127:
        raise ValueError('LFMA v1 names must fit a one-byte BinaryReader.ReadString prefix')
    return pack('B',len(b))+b


def srgb(v):
    return 12.92*v if v < .0031308 else 1.055*v**(1/2.4)-.055


def hemisphere(tree, point, normal, rays, radius):
    """Cosine-weighted local visibility. Leave long-range shadows to the sun."""
    u, v, n = frame(normal)
    origin = point + n*.002
    lost = 0
    for i in range(rays):
        a = i * 2.399963
        t = (i+.45)/rays
        d = n*sqrt(1-t) + (u*cos(a)+v*sin(a))*sqrt(t)
        distance = tree.ray_cast(origin,d,radius)[3]
        if distance is not None:
            lost += (1-distance/radius)**2
    return 1-.71*lost/rays


def finish(mat):
    # Read the editable master. The recipes are only used to seed new materials.
    node = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    def scalar(name):
        socket = node.inputs[name]
        if socket.is_linked:
            raise ValueError((mat.name, name, 'use a constant for the game surface'))
        return round(socket.default_value, 6)
    emission = scalar('Emission Strength') if node.inputs['Emission Color'].is_linked else 0
    return scalar('Metallic'), scalar('Roughness'), emission


def check_bind(obj, joints):
    rig = obj.parent
    if not rig or rig.type != 'ARMATURE' or len(rig.data.bones) != len(joints):
        raise ValueError((obj.name,'missing or incomplete armature'))
    for i, j in enumerate(joints):
        bone = rig.data.bones.get(j['name'])
        parent = joints[j['parent']]['name'] if 0 <= j['parent'] < i else None
        if (bone is None or (bone.head_local - blender(vec(j['pivot']))).length > .0001 or
                (bone.parent.name if bone.parent else None) != parent):
            raise ValueError((obj.name,j['name'],'joint differs from Sockets.json'))


def record(obj, ref):
    mesh = obj.data
    mesh.calc_loop_triangles()
    tri = list(mesh.loop_triangles)
    tree = BVHTree.FromPolygons([v.co for v in mesh.vertices],
                                [list(t.vertices) for t in tri], all_triangles=True)
    vertices, seen, indices = bytearray(), {}, []
    attrs = mesh.color_attributes['Pigment']
    assert attrs.domain=='POINT'
    # Accessing a previously unweighted vertex can initialise a deform layer and
    # invalidate a Blender RNA attribute handle. Snapshot pigments before the loop.
    pigments = [tuple(octet(srgb(c)) for c in value.color[:3]) for value in attrs.data]
    if len(pigments)!=len(mesh.vertices) or any(not any(rgb) for rgb in pigments):
        raise ValueError((obj.name, 'missing pigment'))
    joints = ref.get('joints', [])
    lookup = {j['name']: i for i,j in enumerate(joints)}
    bone_map = {g.index: lookup[g.name] for g in obj.vertex_groups if g.name in lookup}
    active = set()
    low = obj.name.endswith('_lod')
    if joints and not low:
        check_bind(obj, joints)
    finishes = [finish(slot.material) for slot in obj.material_slots]
    for t in tri:
        for i in t.vertices:
            vert = mesh.vertices[i]
            # Share corner normals on distant meshes. A bevel covering less than
            # a pixel doesn't need six copies of the same skinned vertex.
            normal = vert.normal if low or t.use_smooth else t.normal
            if low and normal.length_squared < 1e-6:
                normal = t.normal
            if normal.length_squared < 1e-6:
                raise ValueError((obj.name,'degenerate surface',i))
            ns = tuple(round(a*127) for a in unity(normal))
            key = (i,ns,t.material_index)
            if key not in seen:
                metal,rough,emission = finishes[t.material_index]
                color = pigments[i]
                weights = sorted(((g.weight,bone_map[g.group]) for g in vert.groups
                                  if g.weight>0 and g.group in bone_map), reverse=True) if joints else []
                if joints and not weights:
                    raise ValueError((obj.name,'vertex without joint',i))
                active.update(k for _,k in weights[:2])
                (w0,i0),(w1,i1) = ((weights or [(1,0)])+[(0,0)])[:2]
                ao = hemisphere(tree,vert.co,normal,5 if low else 11,.19 if joints else .32)
                xyz = [round(a*4096) for a in unity(vert.co)]
                seen[key] = len(seen)
                vertices.extend(VERTEX.pack(*xyz,*ns,*color,octet(ao),
                                octet(metal),octet(1-rough),octet(emission/3),
                                i0,i1,min(127,octet(w1/(w0+w1)))))
            indices.append(seen[key])
    if not 0 < len(seen) <= 65535:
        raise ValueError(obj.name)
    if joints:
        unused = [j['name'] for i,j in enumerate(joints) if i not in active and j['name']!='Anchor']
        if unused:
            raise ValueError((obj.name, 'empty vertex groups', unused))
    data = BytesIO()
    data.write(pack('<BHI',len(joints),len(seen),len(indices)))
    for j in joints:
        data.write(utf8(j['name']))
        data.write(JOINT.pack(j['parent'],j['code'],*vec(j['pivot']),*vec(j['axis']),j['phase']))
    data.write(vertices)
    data.write(pack('<%dH'%len(indices),*indices))
    return data.getvalue()


def write(entries, path):
    stream = BytesIO()
    stream.write(b'LFMA')
    stream.write(pack('<HH',1,len(entries)))
    for key,(obj,ref) in entries.items():
        data = record(obj, ref)
        stream.write(utf8(key))
        stream.write(pack('<I',len(data)))
        stream.write(data)
        if not key.endswith('_lod'):
            print(f'Packed {key} ({len(data):,} bytes)', flush=True)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(stream.getvalue())
    print(f'{path}: {stream.tell():,} bytes')
