"""Build seamless Blender data blocks for stone, river, vapour and the effects pass.
All source patterns are synthesised here. Save linear channel values including relief.
"""
import numpy as np
import bpy


def bake(folder, name, channels):
    im = np.stack(np.broadcast_arrays(*channels), axis=-1)
    h,w = im.shape[:2]
    image = bpy.data.images.new(name, width=w, height=h, alpha=True, is_data=True)
    image.alpha_mode = 'CHANNEL_PACKED'
    image.pixels.foreach_set(np.clip(im,0,1).astype('float32').ravel())
    image.filepath_raw = str(folder/(name+'.png'))
    image.file_format = 'PNG'
    image.save()
    image.pack()
    image.use_fake_user = True


def maps(folder):
    rng = np.random.default_rng(31415)
    n = 512
    y,x = (v/n for v in np.indices((n,n)))
    # Periodic, low-pass noise in tile space. Matching slopes on opposite edges
    # also makes the animated normal field continuous across the river.
    def band(cutoff, skew=1):
        f = np.fft.fftfreq(n)*n/cutoff
        weight = np.exp(-.5*((f[:,None]*skew)**2+f**2))
        a = np.fft.ifft2(np.fft.fft2(rng.normal(size=(n,n)))*weight).real
        return (a-a.mean())/a.std()

    def sm(t):
        q = np.clip(t,0,1)
        return q*q*(3-2*q)

    fine = band(87)
    wear = band(23)+fine*.48
    body = band(6)+.24*wear
    pores = sm((fine+band(152)*.48-1.47)*1.9)
    # A fine mineral vein branches away from the die-cut chamfer.
    vein = sm(1-np.abs(band(3)+.19*band(12)+.033*wear)*31)
    vein *= sm(.4+body)
    edge = np.minimum(np.minimum(x,1-x), np.minimum(y,1-y))
    pit = sm(1-(edge+wear*.004)*12)
    rail = sm(1-abs(edge-.085)*228)
    diagonals = abs(abs(x-.5)+abs(y-.5)-.76)
    marks = sm(1-diagonals*94)*sm((edge-.091)*95)
    line = np.maximum(rail,marks)
    v = .792+.043*body+.021*wear-.068*pores-.17*pit-.22*line-.185*vein
    height = .64+.054*body+.021*wear-.027*pores-.13*pit-.112*line-.083*vein
    bake(folder,'Limestone',(v*.921+.218*marks, v+.134*marks, v+.016*marks, height))

    # Split strata with light copper and calcite seams.
    layer = np.sin((y+.021*band(2)+.004*band(8))*np.pi*30)
    seam = sm(1-abs(layer+.17*body)*6)
    v = .694+.079*body+.032*wear+.061*layer-.118*seam-.052*pores
    bake(folder,'Basalt',(v*.86+.187*vein,v+.052*vein,v*1.03-.06*vein,
                          .53+.039*body+.009*wear+.063*layer-.083*seam-.042*pores))
    waves = .52*band(7,.41)+.327*band(13,.38)+.12*band(36,.46)+.042*band(69,.6)
    dx = np.roll(waves,1,axis=1)-np.roll(waves,-1,axis=1)
    dy = np.roll(waves,1,axis=0)-np.roll(waves,-1,axis=0)
    caustic = sm(.94-abs(band(7,.61)+band(23)*.22)*4.85)
    bake(folder,'Flow',(.5+dx*.502,.5+dy*.409,.5+.19*waves,caustic))
    leaves = sm((band(4)+.63*band(12)+.32*band(26)+.128*wear-.49)*1.87)
    bake(folder,'Canopy',(1.,1.,1.,1-.43*leaves))
    cloud = sm(.72+.31*band(4)+.17*body+.035*wear)
    falloff = sm(1-((x-.5)**2+(y-.5)**2)*4)
    bake(folder,'Breath',(.68,.87,.925,.253*cloud*falloff))

    # Four different footprints for quads in the single GPU effects mesh.
    u = x*2-1
    v = y*2-1
    r = np.sqrt(u*u+v*v)
    mote = np.exp(-r*r*4.65)*sm(1.68-1.68*r)
    lance = sm((1-abs(u))*1.23)
    star = np.exp(-np.minimum(abs(u),abs(v))*23.0) * sm(1-r)*.77
    core = sm(1.16-abs(u)*3.62)
    rays = np.arctan2(u,v)
    burst = sm(1.12-r*2.15+.145*np.sin(rays*11+body*.1))*sm(1.2-r)
    bake(folder,'FlareMasks',(mote,lance,star+.693*mote,burst+.362*core*mote))
