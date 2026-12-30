"""Build the miniature collection, the armatures, and the compact player library."""
from pathlib import Path
import sys
import argparse
import json
import time
import bpy

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE))
import modelkit as kit
import biology, ark, celestial, hostile, landscape, badges

SOCKETS = json.loads((HERE/'Sockets.json').read_text(encoding='utf-8'))['models']
BUILD = ROOT/'Builds'/'Studio'
BUILD.mkdir(parents=True, exist_ok=True)


def rig_object(obj, ref, group):
    joints = ref['joints']
    arm = bpy.data.armatures.new('Rig · '+obj.name)
    rig = bpy.data.objects.new('Bind · '+obj.name, arm)
    group.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bones = []
    for i, j in enumerate(joints):
        bone = arm.edit_bones.new(j['name'])
        bone.head = kit.blender(kit.vec(j['pivot']))
        axis = kit.vec(j['axis'])
        bone.tail = bone.head + kit.blender(axis.normalized() if axis.length else kit.Y)*.098
        if 0 <= j['parent'] < i:
            bone.parent = bones[j['parent']]
        bones.append(bone)
    bpy.ops.object.mode_set(mode='OBJECT')
    rig.select_set(False)
    arm.display_type = 'STICK'
    rig.hide_render = True
    rig.hide_set(True)
    obj.parent = rig
    obj.modifiers.new('Battle rig','ARMATURE').object = rig
    return rig


def make(ref, low, collection):
    model = kit.Model(ref, low)
    if ref['faction']=='plant':
        biology.build(model, ref['id'].endswith('_dual'))
    elif ref['faction']=='human':
        ark.build(model)
    elif ref['faction'] in ('third','chaos'):
        celestial.build(model)
    elif ref['faction']=='enemy':
        hostile.build(model)
    elif ref['faction']=='shore':
        landscape.build(model)
    elif ref['faction']=='cards':
        badges.build(model)
    else:
        raise KeyError(ref['id'])
    if low:
        model.key += '_lod'
    obj = model.finish(collection)
    carrier = rig_object(obj, ref, collection) if model.joints and not low else obj
    if low:
        obj.hide_render = True
        obj.hide_set(True)
    return obj, carrier


def build(args):
    if args.master:
        bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource'/'Foundry.blend'),use_scripts=False)
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    entries, groups = {}, {}
    refs = []
    for ref in SOCKETS:
        if args.only and ref['faction'] not in args.only and ref['id'] not in args.only:
            continue
        refs.append(ref)
        if ref['id'].startswith('multi_shooter'):
            refs.append(dict(ref,id=ref['id']+'_dual'))
    if not args.only or 'shore' in args.only:
        refs.extend(dict(id=k,faction='shore') for k in landscape.KEYS)
    if not args.only or 'cards' in args.only:
        refs.extend(dict(id=k,faction='cards') for k in badges.KEYS)
    for i,ref in enumerate(refs):
        k = ref['faction']
        if not args.master and k not in groups:
            groups[k] = bpy.data.collections.new(k.capitalize())
            scene.collection.children.link(groups[k])
        for low in ((False,True) if 'joints' in ref else (False,)):
            if args.master:
                # Export the rest mesh. A preview pose in the user's Blender file must
                # never be applied twice by the live Unity rig.
                key = ref['id']+('_lod' if low else '')
                obj = bpy.data.objects[key]
                if obj['catalog']!=key:
                    raise ValueError('Mismatched master record: '+key)
            else:
                obj, carrier = make(ref, low, groups[k])
                carrier.location = ((i%9-4)*2, -(i//9)*2.2, 0)
            entries[obj.name] = (obj, ref)
        print(f"{ref['id']:<32} {len(entries[ref['id']][0].data.vertices):6} / {len(obj.data.vertices):6}", flush=True)
    return entries


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--only', nargs='+')
    parser.add_argument('--test', action='store_true')
    parser.add_argument('--preview', action='store_true')
    parser.add_argument('--pack', action='store_true')
    provenance = parser.add_mutually_exclusive_group()
    provenance.add_argument('--save', action='store_true')
    provenance.add_argument('--master', action='store_true')
    parser.add_argument('--maps', action='store_true')
    parser.add_argument('--cards', action='store_true')
    args = parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    start = time.time()
    entries = build(args)
    if args.maps:
        import surfaces
        surfaces.maps(BUILD if args.test else ROOT/'Assets'/'Resources'/'Art')
    if args.save:
        from portraits import camera, light
        target = BUILD if args.test or args.only else ROOT/'ArtSource'
        target.mkdir(exist_ok=True)
        scene = bpy.context.scene
        scene.unit_settings.system = 'METRIC'
        scene.render.engine = 'CYCLES'
        scene.cycles.samples = 24
        light(kit.p(-.52,-.61,1), (1,.87,.71),3,19)
        light(kit.p(.31,1,.38), (.5,.75,1),4.2,24)
        camera(kit.p(-.21,-1,1.4), 27, kit.p(0,-9.2,.52))
        for screen in bpy.data.screens:
            for area in screen.areas:
                if area.type=='VIEW_3D':
                    space = area.spaces.active
                    space.shading.color_type = 'VERTEX'
                    space.region_3d.view_location = (0,-9.2,.5)
                    space.region_3d.view_distance = 20
                    space.region_3d.view_rotation = scene.camera.rotation_quaternion
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=str(target/'Foundry.blend'), compress=True)
    if args.pack:
        import catalog
        folder = BUILD if args.test or args.only else ROOT/'Assets'/'Resources'/'Art'
        catalog.write({k:v for k,v in entries.items() if v[1]['faction']!='cards'}, folder/'Foundry.bytes')
    if args.cards:
        import re
        from portraits import sheet
        source = (ROOT/'Assets/Game/CardInsignia.cs').read_text(encoding='utf-8')
        keys = re.findall(r'"([a-z_]+)"', source)
        assert len(keys)==len(set(keys))==48
        names = ['multi_shooter_3' if k=='multi_shooter' else k for k in keys]
        folder = BUILD if args.test else ROOT/'ArtSource'
        folder.mkdir(exist_ok=True)
        sheet(entries, names, folder/'Portraits.png', 8, 256, True)
        (folder/'Portraits.txt').write_text('\n'.join(keys)+'\n',encoding='utf-8', newline='\n')
    if args.preview:
        from portraits import sheet
        keys = [k for k in entries if not k.endswith('_lod') and
                (not k.startswith('multi_') or k in ('multi_shooter_3','multi_shooter_7_dual'))]
        sheet(entries, keys, BUILD/((args.only[0] if args.only else 'Collection')+'.png'), 4)
    print(f'Blender library: {len(entries)} meshes in {time.time()-start:.1f}s')


if __name__=='__main__':
    main()
