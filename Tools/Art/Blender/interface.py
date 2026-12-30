"""Orthographic UI plates. Preserve a flat stretch area for UI Toolkit nine-slicing."""
from pathlib import Path
import sys
import bpy
HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode=True
sys.path.insert(0,str(HERE))
from modelkit import Model, X,Y,Z,O,p, SIDES
from portraits import photo, camera, light
ROOT=HERE.parents[2]
OUT=ROOT/'Assets'/'Resources'/'Art'


def plate(panel):
    name = 'Console' if panel else 'Keycap'
    width=3.2 if panel else 2.56
    height=2.84 if panel else .96
    x,y=width/2,height/2
    m=Model({'id':name})
    m.plate(O,(width-.008,height-.008,.094),'patina',.038,Z,bevel=.024)
    m.plate(Z*.043,(width-.043,height-.043,.079),'iron',.036,Z,bevel=.027)
    if panel:
        m.plate(Z*.079,(width-.093,height-.093,.057),'rubber',.042,Z,bevel=.014)
        for s in SIDES:
            for t in SIDES:
                m.rod(p(s*(x-.228),t*(y-.053),.106),p(s*(x-.127),t*(y-.053),.106),.011,'brass')
                m.rod(p(s*(x-.127),t*(y-.053),.106),p(s*(x-.053),t*(y-.127),.106),.011,'brass')
                m.rod(p(s*(x-.053),t*(y-.127),.106),p(s*(x-.053),t*(y-.228),.106),.011,'brass')
    else:
        for s in SIDES:
            m.plate(p(s*(x-.092),y-.056,.091),(.098,.013,.008),'silver')
            m.plate(p(s*(x-.092),-y+.056,.091),(.098,.013,.008),'steel')
    return m.finish(bpy.context.scene.collection)


def render():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for panel in (False,True):
        item=plate(panel)
        name=item.name
        w,h = (320,284) if panel else (256,96)
        scene=photo(OUT/(name+'.png'),w,h,36,True)
        scene.view_settings.exposure=-.53
        rot=camera(-Y, w*.01)
        if not panel:
            light(p(-.472,-.531,.923),(1,.857,.73),1.81,25)
            light(p(1,-.677,.38),(.394,.792,.98),1.67,19)
            light(p(-.77,-1,1.19),(.54,.79,.94),13,2.48,'AREA')
        bpy.ops.render.render(write_still=True)
        item.hide_render=True


def marks():
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource'/'Foundry.blend'),use_scripts=False)
    for item in bpy.context.scene.objects:
        item.hide_render=True
    camera(Y,1.024)
    light(p(.31,1,.51),(1,.857,.61),3.91,25)
    light(p(-1,.47,.1),(.4,.61,.95),2.34,32)
    for key in ('plant','human','third','chaos'):
        item=bpy.data.objects.new('HUD · '+key,bpy.data.objects['crest_'+key].data)
        bpy.context.scene.collection.objects.link(item)
        scene=photo(OUT/('Mark_'+key+'.png'),128,128,18,True)
        scene.view_settings.exposure=-.18
        bpy.ops.render.render(write_still=True)
        item.hide_render=True


if __name__=='__main__':
    render()
    marks()
