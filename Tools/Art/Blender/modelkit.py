"""Miniatures for Lawn Fragments. Coordinates in tile units, +Y up, +Z forward.
All surfaces are modelled in local bind space. The same sweeps produce both LODs.
"""
from math import cos, sin, pi, tau, sqrt, radians
from mathutils import Vector as V, Matrix, Quaternion
import bpy

X, Y, Z, O = (V(x) for x in ((1,0,0), (0,1,0), (0,0,1), (0,0,0)))
SIDES = (-1, 1)


def p(x=0, y=0, z=0):
    return V((x, y, z))


def vec(a):
    return p(a['x'], a['y'], a['z'])


def blender(a):
    return p(a.x, -a.z, a.y)


def unity(a):
    return p(a.x, a.z, -a.y)


def frame(axis):
    n = axis.normalized()
    u = (Y if abs(n.y) < .94 else -Z).cross(n).normalized()
    return u, n.cross(u), n


def spokes(count, shift=0, axis=Y):
    u, v, _ = frame(axis)
    for i in range(count):
        a = tau * (i + shift) / count
        yield u * sin(a) - v * cos(a)


def mix(a, b, t):
    return a*(1-t) + b*t


# sRGB pigment, metal fraction, roughness, luminous intensity. Colours stay
# independent of team tint so ivory inlay and copper edges survive mixed decks.
SURFACES = {
    'iron': ('23324a',.63,.38,0), 'rubber': ('10192b',.14,.61,0),
    'steel': ('7b99b0',.74,.27,0), 'silver': ('c5e2e9',.71,.23,0),
    'ivory': ('f4e5b2',.16,.34,0), 'ceramic': ('e6f4ef',.28,.27,0),
    'brass': ('e99e46',.78,.25,0), 'gold': ('ffce70',.74,.22,0),
    'patina': ('286265',.51,.46,0), 'bronze': ('925036',.72,.41,0),
    'navy': ('234780',.38,.29,0), 'cobalt': ('2386d6',.45,.28,0),
    'paint': ('62bbe2',.28,.29,0), 'prism': ('58f1ff',.25,.16,1.25),
    'beam': ('cfffff',.12,.19,2.3), 'lamp': ('ffb82e',.18,.22,1.25),
    'heat': ('ff481a',.07,.25,1.65), 'ember': ('ffe297',.08,.18,1.7),
    'teal': ('12504a',.09,.49,0), 'kelp': ('248953',.06,.44,0),
    'jade': ('39c37b',.07,.36,0), 'mint': ('7ded9a',.04,.39,0),
    'lime': ('c1ec4b',.05,.35,0), 'nectar': ('ffac22',.09,.28,.13),
    'lemon': ('ecff61',.06,.25,1.15), 'sap': ('57ffba',.05,.18,.92),
    'bark': ('743f2a',.01,.69,0), 'wood': ('c0763a',.03,.57,0),
    'petal': ('f47161',.02,.4,0), 'wine': ('852646',.04,.36,0),
    'obsidian': ('201d40',.6,.2,0), 'indigo': ('433887',.45,.27,0),
    'lilac': ('9783e8',.32,.23,0), 'violet': ('8951f2',.36,.17,.19),
    'opal': ('decaff',.44,.25,0), 'flux': ('c697ff',.19,.17,1.15),
    'nova': ('ff79f3',.21,.18,1.25), 'void': ('0c0c22',.06,.11,0),
    'husk': ('411d36',.19,.35,0), 'shell': ('a62e35',.27,.31,0),
    'scarlet': ('ec4734',.32,.26,0), 'sinew': ('9b4359',.03,.46,0),
    'rust': ('ad4f2a',.52,.43,0), 'fang': ('fce6c0',.03,.26,0),
    'venom': ('d4fc54',.12,.24,.65), 'liver': ('591d2b',.04,.51,0),
    'slate': ('37545c',.04,.69,0), 'shale': ('506b70',.04,.6,0),
    'basalt': ('263d48',.04,.7,0), 'moss': ('497832',.02,.73,0),
    'fern': ('81b747',.02,.59,0), 'reed': ('38805b',.04,.51,0),
}


def pigment(name):
    return tuple(i/255 for i in bytes.fromhex(SURFACES[name][0]))


def linear(c):
    return tuple(x/12.92 if x < .04045 else ((x+.055)/1.055)**2.4 for x in c)


def material(name):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    _, metal, rough, glow = SURFACES[name]
    mat.diffuse_color = (*linear(pigment(name)), 1)
    tree = mat.node_tree
    bsdf = tree.nodes.get('Principled BSDF')
    tint = tree.nodes.new('ShaderNodeVertexColor')
    tint.layer_name = 'Pigment'
    tint.location = (-520, 260)
    tree.links.new(tint.outputs[0], bsdf.inputs['Base Color'])
    bsdf.inputs['Metallic'].default_value = metal
    bsdf.inputs['Roughness'].default_value = rough
    if glow:
        tree.links.new(tint.outputs[0], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = glow
    return mat


class Model:
    """Disconnected parts have independent vertex colours and weight islands."""
    def __init__(self, ref, low=False):
        self.ref = ref
        self.key = ref['id']
        self.low = low
        self.points, self.faces, self.slots = [], [], []
        self.colors, self.weights = [], []
        self.joints = ref.get('joints', [])
        self.names = [b['name'] for b in self.joints]
        self.bind(0)
        self.flat = []

    def at(self, bone):
        return vec(self.joints[self.names.index(bone)]['pivot'])

    def axis(self, bone):
        return vec(self.joints[self.names.index(bone)]['axis'])

    def bind(self, bone='Body', fade=None):
        self.bone = self.names.index(bone) if isinstance(bone, str) else bone
        self.fade = fade
        return self.at(bone) if isinstance(bone, str) else O

    def count(self, high, minimum=4):
        return max(minimum, high//2) if self.low else high

    def point(self, v, mat, light=1):
        i = len(self.points)
        self.points.append(blender(v))
        self.colors.append(tuple(min(1,x*light) for x in pigment(mat)))
        t = 1
        if self.fade:
            a, b = self.fade
            t = min(1, max(0, (v.y-a)/(b-a)))
        parent = self.joints[self.bone]['parent'] if self.joints else -1
        self.weights.append((self.bone, parent, t))
        return i

    def face(self, ids, mat, flat=False):
        self.faces.append(tuple(ids))
        self.slots.append(mat)
        self.flat.append(flat)

    def bridge(self, a, b, mat, flat=False):
        for i in range(len(a)):
            self.face((a[i-1], a[i], b[i], b[i-1]), mat, flat)

    def loft(self, rows, mat, flat=False, cap=True):
        """Counter-clockwise closed rings seen looking down the sweep."""
        first = last = None
        for row, light in rows:
            ring = [self.point(q, mat, light) for q in row]
            if last:
                self.bridge(last, ring, mat, flat)
            else:
                first = ring
            last = ring
        if cap:
            self.face(reversed(first), mat, flat)
            self.face(last, mat, flat)
        else:
            self.bridge(last, first, mat, flat)

    def turn(self, origin, axis, profile, mat, n=12, flat=False, scale=(1,1), angle=0):
        u, v, axis = frame(axis)
        u *= scale[0]
        v *= scale[1]
        n = self.count(n, 3 if n < 6 else 4)
        dirs = [u*cos(tau*j/n+angle)+v*sin(tau*j/n+angle) for j in range(n)]
        self.loft([([origin+axis*h+d*r for d in dirs], k[0] if k else 1)
                   for h,r,*k in profile], mat, flat)

    def orb(self, center, size, mat, n=10, levels=6, axis=Y, flat=False):
        if isinstance(size, (int,float)):
            size = (size,)*3
        levels = self.count(levels, 3)
        a = [pi*(i+.28)/(levels-.44) for i in range(levels)]
        self.turn(center, axis, [(-cos(t)*size[1],sin(t),1-.14*cos(t)) for t in a],
                  mat, n, flat, (size[0],size[2]))

    def rod(self, start, end, r, mat, tip=None, n=8, bevel=0, flat=False):
        tip = r if tip is None else tip
        delta = end-start
        h = delta.length
        if h < .00001:
            return
        b = min(bevel, h*.33, min(r,tip)*.55)
        if b and not self.low:
            profile = [(0,r-b,.8), (b,r), (h-b,tip,1.05), (h,tip-b,1.12)]
        else:
            profile = [(0,r,.84), (h,tip)]
        self.turn(start, delta, profile, mat, n, flat)

    def loop(self, center, radius, thickness, mat, axis=Y, n=20, sides=5, scale=(1,1)):
        u, v, axis = frame(axis)
        n = self.count(n, 7)
        sides = self.count(sides, 3)
        rings = []
        for i in range(n):
            d = u*cos(tau*i/n)*scale[0]+v*sin(tau*i/n)*scale[1]
            c = center+d*radius
            rings.append(([c+thickness*(d.normalized()*cos(tau*j/sides)-axis*sin(tau*j/sides))
                           for j in range(sides)], 1))
        self.loft(rings, mat, cap=False)

    def tube(self, points, radii, mat, n=7, flat=False, shade=None):
        n = self.count(n, 3)
        rings = []
        side = None
        for i, center in enumerate(points):
            direction = (points[min(i+1,len(points)-1)]-points[max(0,i-1)]).normalized()
            if side is None or abs(side.dot(direction)) > .985:
                side = frame(direction)[0]
            up = direction.cross(side).normalized()
            side = up.cross(direction).normalized()
            r = radii[i] if isinstance(radii,(tuple,list)) else radii
            rings.append(([center+r*(side*cos(tau*j/n)+up*sin(tau*j/n)) for j in range(n)],
                          shade[i] if shade else .79+.28*i/(len(points)-1)))
        self.loft(rings, mat, flat)

    def plate(self, c, size, mat, chamfer=.15, axis=Z, roll=0, bevel=.014):
        """Octagonal milled panel of full width, height, depth with a recessed edge."""
        u, v, normal = frame(axis)
        u, v = u*cos(roll)+v*sin(roll), v*cos(roll)-u*sin(roll)
        w, h, depth = (q*.5 for q in size)
        cut = min(w,h)*min(.95,chamfer*2)
        edge = min(depth*.42,w*.25,h*.25,bevel)
        rows = []
        rim = [(-depth,edge,.84),(-depth+edge,0,.91),(depth-edge,0,1),(depth,edge,1.06)]
        if self.low or not edge:
            rim = [(-depth,0,.85),(depth,0,1)]
        for z, inset, f in rim:
            x,y = w-inset,h-inset
            k = max(.0001,cut*(1-inset/min(w,h)))
            pairs = [(x-k,y),(-x+k,y),(-x,y-k),(-x,k-y),(k-x,-y),(x-k,-y),(x,k-y),(x,y-k)]
            if self.low:
                pairs = [(x,y),(-x,y),(-x,-y),(x,-y)]
            rows.append(([c+u*i+v*j+normal*z for i,j in pairs],f))
        self.loft(rows, mat, True)

    def gem(self, center, w, h, mat, axis=Y, sides=6):
        self.turn(center, axis, [(-h*.55,w*.05,.61),(-h*.12,w,.77),(h*.1,w*.95,1.1),
                                  (h*.45,w*.06,1.3)], mat, sides, True)

    def leaf(self, start, end, width, arch, mat='jade', vein='lime', normal=Y, curl=0):
        # A folded blade, tapered at both ends with a rolled shoulder and a raised midrib.
        direction = end-start
        side = direction.cross(normal).normalized()
        if side.length < .01:
            side = frame(direction)[0]
        face = side.cross(direction).normalized()
        rows, mid = [], []
        steps = self.count(7,4)
        for i in range(steps):
            t = i/(steps-1)
            c = mix(start,end,t) + face*arch*sin(t*pi) + side*(curl*t*t)
            w = width*(.038+sin(pi*t**1.12)**.82)
            mid.append(c+face*(w*.24))
            rows.append(([c+side*w, c-face*w*.2, c-side*w, mid[-1]],.59+.55*t))
        self.loft(rows, mat, True)
        if vein and not self.low:
            self.tube(mid[:-1], [width*(.087-.045*i/steps) for i in range(steps-1)],vein,4)

    def finish(self, collection):
        mesh = bpy.data.meshes.new(self.key)
        mesh.from_pydata(self.points, [], self.faces)
        mesh.update()
        slots = list(dict.fromkeys(self.slots))
        for name in slots:
            mesh.materials.append(material(name))
        for i, poly in enumerate(mesh.polygons):
            poly.material_index = slots.index(self.slots[i])
            poly.use_smooth = not self.flat[i]
        col = mesh.color_attributes.new(name='Pigment', type='FLOAT_COLOR', domain='POINT')
        for pixel, rgb in zip(col.data, self.colors):
            pixel.color = (*linear(rgb), 1)
        obj = bpy.data.objects.new(self.key, mesh)
        collection.objects.link(obj)
        obj['catalog'] = self.key
        obj['description'] = self.ref.get('title', self.key)
        if self.joints:
            groups = [obj.vertex_groups.new(name=name) for name in self.names]
            blocks = [[] for _ in groups]
            for i,(bone,parent,w) in enumerate(self.weights):
                if w in (0,1):
                    blocks[bone if w else parent].append(i)
                else:
                    groups[bone].add([i],w,'REPLACE')
                    groups[parent].add([i],1-w,'REPLACE')
            for g, inds in zip(groups, blocks):
                if inds:
                    g.add(inds, 1, 'REPLACE')
        return obj
