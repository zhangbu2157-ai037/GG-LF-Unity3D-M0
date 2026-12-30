"""Cycles light tent and orthographic catalogue photography."""
from math import ceil, radians
import bpy
from modelkit import V, p, O, X,Y,Z


def photo(path, w, h, samples=12, transparent=False):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.render.resolution_percentage = 100
    scene.render.resolution_x, scene.render.resolution_y = w, h
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA' if transparent else 'RGB'
    scene.render.filepath = str(path)
    scene.render.film_transparent = transparent
    scene.render.threads_mode = 'FIXED'
    scene.render.threads = 6
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.view_settings.exposure = -.58
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.cycles.use_adaptive_sampling = True
    choose_device(scene)
    if scene.world is None:
        scene.world = bpy.data.worlds.new('Overcast')
    scene.world.use_nodes = True
    scene.world.node_tree.nodes.get('Background').inputs[0].default_value = (.24,.32,.42,1)
    return scene


def choose_device(scene):
    scene.cycles.device = 'CPU'
    pref = bpy.context.preferences.addons['cycles'].preferences
    for backend in ('OPTIX','CUDA','HIP','METAL','ONEAPI'):
        try:
            pref.compute_device_type = backend
            pref.refresh_devices()
            if not any(d.type==backend for d in pref.devices):
                continue
            for d in pref.devices:
                d.use = d.type==backend
            scene.cycles.device = 'GPU'
            print('Cycles:', backend, flush=True)
            break
        except (RuntimeError,TypeError):
            continue


def light(direction, color, watts, soft, kind='SUN', name='Softbox'):
    data = bpy.data.lights.new(name,kind)
    data.color = color
    data.energy = watts
    if kind=='SUN':
        data.angle = radians(soft)
    elif kind=='AREA':
        data.size = soft
    lamp = bpy.data.objects.new(name,data)
    bpy.context.scene.collection.objects.link(lamp)
    lamp.location = direction
    lamp.rotation_euler = (-direction).to_track_quat('-Z','Y').to_euler()
    return lamp


def camera(normal, width, focus=O, distance=30):
    scene = bpy.context.scene
    data = bpy.data.cameras.new('Contact sheet')
    data.type = 'ORTHO'
    data.ortho_scale = width
    obj = bpy.data.objects.new('View', data)
    scene.collection.objects.link(obj)
    scene.camera = obj
    obj.location = focus+normal.normalized()*distance
    obj.rotation_mode = 'QUATERNION'
    obj.rotation_quaternion = (-normal).to_track_quat('-Z','Y')
    return obj.rotation_quaternion


def sheet(entries, keys, path, columns=5, size=280, cards=False):
    rows = ceil(len(keys)/columns)
    scene = photo(path, columns*size, rows*size, 32 if cards else 9, True)
    for obj in scene.objects:
        obj.hide_render = True
    rot = camera(p(-.59,-1,.65), max(columns,rows))
    light(rot@p(-.43,.72,1), (1,.86,.64),4.6,25)
    light(rot@p(.8,.62,-.52),(.47,.86,1),5.2,20)
    light(rot@p(.27,-.56,.48),(.56,.72,1),1.11,40)
    for index, key in enumerate(keys):
        obj = entries[key][0]
        obj.hide_render = False
        carrier = obj.parent or obj
        verts = [rot.inverted()@v.co for v in obj.data.vertices]
        lo = p(*(min(v[i] for v in verts) for i in range(3)))
        hi = p(*(max(v[i] for v in verts) for i in range(3)))
        scale = (.865 if cards else .90) / max(hi.x-lo.x,hi.y-lo.y)
        carrier.scale = (scale,)*3
        x = index%columns-(columns-1)*.5
        y = (rows-1)*.5-index//columns
        carrier.location = rot@(p(x,y,0)-(lo+hi)*(.5*scale))
    bpy.ops.render.render(write_still=True)
