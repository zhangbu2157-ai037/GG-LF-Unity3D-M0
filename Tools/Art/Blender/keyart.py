"""Cycles hero photography and launcher app icon. Reads the editable master."""
import sys
import math
from pathlib import Path
from random import Random
import bpy
from mathutils import Quaternion
from math import cos, sin, pi, tau

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0,str(HERE))
sys.dont_write_bytecode=True
from modelkit import Model, V, p, X, Y, Z, O, SIDES, spokes
from portraits import photo, light, camera, choose_device

OUT = ROOT/'ArtSource'
if '--draft' in sys.argv:
    OUT = ROOT/'Builds'/'Studio'
OUT.mkdir(parents=True,exist_ok=True)
DRAFT = '--draft' in sys.argv
R = Random(8547)
RANGE = R.uniform
angle = .546
across = p(cos(angle),sin(angle),0)
toward = p(sin(angle),-cos(angle),0)
group = None


def place(key,x,y,z,s=1,yaw=0,tilt=0):
    mesh = bpy.data.objects[key].data
    obj = bpy.data.objects.new('Set · '+key, mesh)
    group.objects.link(obj)
    obj.location = across*x+toward*y+Z*z
    obj.scale = (s,)*3 if isinstance(s,(int,float)) else s
    obj.rotation_euler = (tilt,0,yaw)
    return obj


def collect():
    global group
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource'/'Foundry.blend'),use_scripts=False)
    for item in bpy.context.scene.objects:
        item.hide_render = True
        item.hide_set(True)
    group = bpy.data.collections.new('Photography')
    bpy.context.scene.collection.children.link(group)


def glimmer(scene):
    scene.use_nodes=True
    tree = scene.node_tree
    tree.nodes.clear()
    layer=tree.nodes.new('CompositorNodeRLayers')
    bloom=tree.nodes.new('CompositorNodeGlare')
    bloom.glare_type='FOG_GLOW'
    bloom.quality='HIGH'
    if 'Threshold' in bloom.inputs:
        bloom.inputs['Threshold'].default_value=1.21
        bloom.inputs['Strength'].default_value=.47
    else:
        bloom.threshold=1.21
    final=tree.nodes.new('CompositorNodeComposite')
    layer.location=(-320,0)
    final.location=(320,0)
    tree.links.new(layer.outputs['Image'],bloom.inputs['Image'])
    tree.links.new(bloom.outputs['Image'],final.inputs['Image'])


def surface():
    bpy.ops.mesh.primitive_plane_add(size=46, location=(0,0,-.472))
    plane=bpy.context.object
    plane.name='Estuary'
    mat=bpy.data.materials.new('Lagoon · ripples')
    plane.data.materials.append(mat)
    mat.use_nodes=True
    tree=mat.node_tree
    shader=tree.nodes['Principled BSDF']
    shader.inputs['Base Color'].default_value=(.009,.086,.109,1)
    shader.inputs['Roughness'].default_value=.24
    shader.inputs['Metallic'].default_value=.32
    coords=tree.nodes.new('ShaderNodeTexCoord')
    noise=tree.nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value=2.8
    noise.inputs['Detail'].default_value=5
    bump=tree.nodes.new('ShaderNodeBump')
    bump.inputs['Strength'].default_value=.31
    bump.inputs['Distance'].default_value=.118
    tree.links.new(coords.outputs['Object'],noise.inputs['Vector'])
    tree.links.new(noise.outputs['Fac'],bump.inputs['Height'])
    tree.links.new(bump.outputs['Normal'],shader.inputs['Normal'])
    coords.location=(-1100,0)
    noise.location=(-900,0)
    bump.location=(-535,0)


def halo():
    c=p(0,.92,0)
    model=Model({'id':'Filigree'})
    for r,thick,mat in [(1.412,.012,'brass'),(1.484,.031,'gold'),(1.578,.005,'sap')]:
        model.loop(c,r,thick,mat,Z,128,8)
    for i,d in enumerate(spokes(64,axis=Z)):
        model.rod(c+d*1.509,c+d*(1.68 if i%8==0 else 1.551),.008,'brass',.005,5)
        if i%8==0:
            model.gem(c+d*1.612,.046,.163,'gold',d)
            model.orb(c+d*1.616+Z*.036,.028,'ember',8,4)
    for i in range(64):
        size=RANGE(.004,.019)
        model.orb(p(RANGE(-2.66,2.58),RANGE(.21,2.664),RANGE(-1.62,.26)),size,
                  'ember' if i%3 else 'sap',6,4)
    obj=model.finish(group)
    obj.location = -toward*1.067
    obj.rotation_euler=(0,0,angle)


def cover():
    collect()
    scene=photo(OUT/'Cover.png',1008 if DRAFT else 1440,574 if DRAFT else 820,9 if DRAFT else 96)
    scene.view_settings.exposure=-.56
    scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.024,.08,.121,1)
    surface()
    halo()
    # Island cut from a single basalt column. The characters all use their game bind pose.
    place('cliff_2',0,0,-.481,(1.987,1.848,.556),.512)
    place('base',0,0,.073,(2.86,2.517,.206),angle)
    for sign in SIDES:
        for j in SIDES:
            place('tablet',sign*.662,j*.57,.188,(1.296,1.12,.174),angle)
    place('sprout',.046,.218,.267,1.673,-.046)
    place('ark_infantry',-.914,-.122,.269,1.056,.17)
    place('observer',1.094,-.269,.272,1.24,.144)
    for j in range(28):
        a=RANGE(0,tau)
        h=RANGE(.066,.217)
        posx=1.513*cos(a)
        posy=1.321*sin(a)
        s=RANGE(.37,.856)
        place('fern' if j%3 else 'moss',posx,posy,h,s if j%3 else (s*.51,s*.31,s*.266),a)
        if posy>.71 and j%3:
            place('vine',posx,posy+.064,h,s,a)
    for j in range(7):
        place('lotus',RANGE(-1.945,2.7),RANGE(.78,2.69),-.451,RANGE(.734,1.27),RANGE(0,6))
    for j in range(29):
        x=RANGE(-8,5)
        y=RANGE(-7,-3.45)
        s=RANGE(.87,2.26)
        place('cliff_'+str(j%4),x,y,1.276,(s,s,s*2.62),RANGE(-1.25,1.21))
        if j%2:
            place('vine',x,y+1.31,3.157,RANGE(1.2,3.24),angle)
    for j in range(13):
        x=RANGE(-6,3.17)
        place('reeds',x,-2.632,-.468,RANGE(1.14,2.98),angle)
    for j in range(9):
        place('fern',RANGE(-5.7,2.96),RANGE(2.341,3.724),-.473,RANGE(.739,1.253),RANGE(0,6))

    focus=Z*.89-across*1.683
    rot=camera(toward+Z*.468,7.675,focus,14)
    cam=scene.camera
    cam.data.dof.use_dof=True
    cam.data.dof.focus_distance=13.54
    cam.data.dof.aperture_fstop=2.75
    light(-across*2.38+toward*2.713+Z*4.369,(1,.828,.564),421,2.86,'AREA','Morning')
    light(across*2.51-toward*1.988+Z*3.241,(.326,.87,1),548,1.77,'AREA','Sky')
    light(across*.17-toward*1.82+Z*2.508,(1,.579,.174),193,.91,'AREA','Rim')
    light(across*2.6+toward*3.105+Z*1.557,(.33,.644,.86),104,3.27,'AREA','Cool fill')
    glimmer(scene)
    if not DRAFT:
        for screen in bpy.data.screens:
            for area in screen.areas:
                if area.type=='VIEW_3D':
                    space=area.spaces.active
                    space.region_3d.view_perspective='CAMERA'
                    space.overlay.show_overlays=False
        bpy.context.preferences.filepaths.save_version=0
        scene.render.filepath='//Cover.png'
        bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Lagoon.blend'),compress=True)
        scene.render.filepath=str(OUT/'Cover.png')
    bpy.ops.render.render(write_still=True)


def emblem():
    collect()
    scene=photo(OUT/'Leaf.png',256,256,32,True)
    scene.view_settings.exposure=-.42
    obj=place('crest_plant',0,0,0)
    camera(Y,1.012,O)
    light(p(.31,1,.51),(1,.857,.61),3.91,25)
    light(p(-1,.47,.1),(.4,.61,.95),2.34,32)
    bpy.ops.render.render(write_still=True)


if __name__=='__main__':
    if '--master' in sys.argv:
        # The miniature set is editable separately from the game catalogue.
        bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource'/'Lagoon.blend'),use_scripts=False)
        scene=bpy.context.scene
        choose_device(scene)
        scene.render.filepath=str(OUT/'Cover.png')
        bpy.ops.render.render(write_still=True)
    else:
        cover()
    if not DRAFT:
        emblem()
