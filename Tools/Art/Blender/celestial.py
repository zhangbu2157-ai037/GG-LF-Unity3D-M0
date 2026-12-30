"""Observer and Chaos. Cut amethyst, engraved orbital instruments and sun metal."""
from modelkit import X,Y,Z,O,p,spokes,frame,SIDES,cos,sin,pi,tau


def dais(m, chaos=False):
    m.bind('Anchor')
    radius = .423 if chaos else .367
    m.turn(O,Y,[(.007,radius*.932,.61),(.059,radius),(.154,radius*.823),
                (.172,radius*.651)],'obsidian',8 if chaos else 6,True)
    m.rod(Y*.084,Y*.113,radius*.96,'gold' if chaos else 'lilac',n=8 if chaos else 6,flat=True)
    m.loop(Y*.17,radius*.647,.016,'lamp' if chaos else 'flux',n=16)
    m.rod(Y*.132,Y*.338,.167,'indigo',.091,6,flat=True)
    for d in spokes(4 if chaos else 3,.5):
        m.gem(Y*.252+d*(radius*.725),.066,.331,'gold' if chaos else 'opal',Y+d*.34)
        if not m.low:
            m.orb(Y*.125+d*(radius*.874),.031,'lamp' if chaos else 'flux',6,4)
    m.bind()


def orbit(m,c,n,r,outer='lilac',inner='flux',nails=3,side=24):
    m.loop(c,r,.028,outer,n,side,6)
    if not m.low:
        m.loop(c,r-.036,.008,inner,n,side,3)
    for i,d in enumerate(spokes(nails,.5,axis=n)):
        m.gem(c+d*r,.046,.164,'gold' if i%2==0 else inner,d)


def crescent(m,c,axis,r,width,mat,start=-2.1,arc=4.2):
    u,v,n = frame(axis)
    steps = m.count(13,6)
    rows = []
    for i in range(steps):
        t = i/(steps-1)
        a = start+t*arc
        d = u*cos(a)+v*sin(a)
        mid = c+d*r
        w = width*(.07+sin(t*pi)**.8)
        rows.append(([mid+d*w,mid-n*w*.65,mid-d*w,mid+n*w*.65],.8+.32*t))
    m.loft(rows,mat,True)


def build(m):
    key = m.key
    if key=='phase_anchor':
        m.bind('Anchor')
        m.plate(Y*.071,(.83,.142,.237),'obsidian',.27)
        m.bind()
        for s in SIDES:
            m.gem(p(.385*s,.566,0),.105,1.187,'indigo')
            m.gem(p(.385*s,1.059,0),.061,.276,'gold')
            m.plate(p(.324*s,.602,.073),(.027,.821,.041),'flux')
        c = m.bind('Field')
        m.plate(c+Y*.029,(.628,.854,.041),'lilac',.264)
        m.plate(c+Y*.029,(.571,.742,.057),'indigo',.3)
        for s in SIDES:
            m.loop(c+Y*.026+Z*(s*.039),.194,.021,'opal',Z,4,5,(1,1.43))
            m.gem(c+Z*(s*.046)+Y*.026,.077,.362,'flux')
            if not m.low:
                m.plate(c+Y*.217+Z*(s*.041),(.041,.414,.011),'nova',.18,Z,-.72)
        return
    chaos = key.startswith('chaos_')
    dais(m,chaos)
    if key=='space_accumulator':
        c = m.bind()
        m.gem(c,.196,.75,'indigo')
        for s in SIDES:
            m.gem(c+X*(.205*s),.105,.411,'opal',Y-X*(.38*s))
        o = m.bind('Orbit_A')
        orbit(m,o,Z+Y*.4,.343,'brass','flux',4,8)
        m.orb(m.bind('Core'),.111,'flux')
    elif key=='protocol_tower':
        m.turn(O,Y,[(.343,.034),(.511,.116),(.585,.083)],'indigo',6,True)
        for i,d in enumerate(spokes(3)):
            m.tube([Y*.441,Y*.54+d*.164,Y*.677+d*.241,Y*.948+d*.301],
                   [.077,.071,.053,.012],'lilac',5,True)
        c = m.bind('Orbit_A')
        orbit(m,c,Z,.327,'opal','lilac',3)
        m.loop(c,.232,.028,'gold',Z,3,4)
        c = m.bind('Core')
        m.orb(c,.161,'obsidian',11,7)
        for s in SIDES:
            m.orb(c+Z*(s*.118),(.099,.051,.099),'flux',11,6,Z)
            m.orb(c+Z*(s*.162),.048,'beam',7,5)
    elif key=='curvature_amp':
        m.gem(Y*.46,.146,.284,'lilac')
        for i in range(2):
            c = m.bind('Orbit_'+'AB'[i])
            n = p(.667*(1-2*i),.926,.37)
            orbit(m,c,n,.364-i*.074,'opal' if not i else 'brass','flux',4)
        c = m.bind('Core')
        m.gem(c,.173,.484,'violet')
        m.loop(c,.167,.027,'nova')
    elif key=='gravity_controller':
        m.loop(Y*.39,.161,.04,'brass')
        for d in spokes(3):
            m.tube([Y*.32+d*.097,Y*.55+d*.294,Y*.796+d*.31,Y*.942+d*.19],
                   [.041,.07,.065,.011],'indigo',6,True)
            m.gem(Y*.684+d*.332,.061,.192,'opal')
        c = m.bind('Orbit_B')
        orbit(m,c,Y,.344,'lilac','flux',6,12)
        m.rod(c-Y*.251,c+Y*.082,.022,'beam',.016)
        m.orb(m.bind('Core'),.181,'flux',12,7)
    elif key=='observer':
        c = m.bind()
        m.orb(c,(.211,.213,.201),'obsidian',12,7,Z)
        m.loop(c+Z*.127,.181,.043,'lilac',Z,16)
        m.gem(c-Y*.256,.084,.34,'opal')
        eye = m.bind('Iris')
        m.orb(eye,(.127,.091,.127),'flux',12,6,Z)
        m.loop(eye+Z*.068,.085,.017,'gold',Z,16)
        m.orb(eye+Z*.083,(.056,.031,.069),'void',9,5,Z)
        m.orb(eye+Z*.107,.024,'beam',6,4)
        c = m.bind('Orbit_A')
        for sign in SIDES:
            crescent(m,c,Z*sign,.342,.072,'opal',-1.15,2.3)
            m.gem(c+X*(.387*sign),.045,.22,'violet')
    elif key=='gravity_well':
        m.gem(Y*.493,.147,.374,'indigo')
        for i in range(3):
            c = m.bind('Orbit_'+str(i))
            n = list(spokes(3))[i]*.55+Y
            orbit(m,c,n,.409-i*.064,['opal','brass','violet'][i],'flux',2,18)
        c = m.bind('Core')
        m.orb(c,.158,'void',12,6)
        m.loop(c,.172,.022,'nova',Y-Z*.616)
    elif key=='chrono_anchor':
        c = m.bind('Orbit_A')
        orbit(m,c,Z,.342,'brass','opal',4)
        for i,d in enumerate(spokes(12,axis=Z)):
            m.rod(c+d*.252,c+d*.291,.012,'flux' if i%3 else 'gold',n=4)
        m.bind()
        for s in SIDES:
            m.rod(c+Y*(s*.179),c+Y*(s*.207),.148,'lilac')
            m.rod(c,c+Y*(s*.162),.017,'flux',.116,7,flat=True)
        m.orb(m.bind('Core'),.056,'beam')
    elif key=='overclock':
        m.gem(Y*.834,.174,.854,'indigo')
        c = m.bind('Orbit_B')
        for d in spokes(3):
            m.gem(c+d*.258,.099,.714,'opal',Y+d.cross(Y)*.43)
        m.orb(m.bind('Core'),.111,'nova')
        c = m.bind('Orbit_A')
        orbit(m,c,Y,.386,'brass','flux',3,12)
        m.loop(c-Y*.183,.213,.019,'lilac',Y,12)
    elif key=='chaos_infinite_energy':
        m.gem(Y*.64,.167,.66,'brass')
        for i in range(2):
            c = m.bind('Orbit_'+'AB'[i])
            n = p(-1+2*i,.31,.64)
            orbit(m,c,n,.428-i*.084,'gold','prism' if i else 'sap',4)
            for d in spokes(4,axis=n):
                m.orb(c+d*(.428-i*.084),.048,'prism' if i else 'sap',7,4)
        c = m.bind('Core')
        m.orb(c,.18,'ember')
        m.loop(c,.194,.024,'gold')
    elif key=='chaos_singularity_device':
        c = m.bind()
        m.orb(c,.231,'void',18,9)
        m.loop(c,.241,.024,'heat',Z+Y*.29)
        for i in range(2):
            o = m.bind('Orbit_'+'AB'[i])
            n = p(.277,i*.79+.3,-.88+i*1.17)
            for s in SIDES:
                crescent(m,o,n*s,.366+i*.076,.044,'gold' if i else 'lamp',-1.68,3.18)
        m.loop(c,.309,.013,'nova',Y-Z*.14)
    elif key=='chaos_curvature_collector':
        m.loop(Y*.389,.297,.046,'brass')
        c = m.bind('Orbit_A')
        for d in spokes(4):
            m.tube([c,d*.36+c,d*.468+c+Y*.169,d*.424+c+Y*.434],
                   [.049,.064,.064,.01],'gold',6,True)
            m.plate(d*.37+c+Y*.279,(.325,.487,.073),'indigo',.34,d)
            m.plate(d*.372+c+Y*.282,(.271,.386,.087),'prism',.34,d)
            m.gem(d*.428+c+Y*.343,.071,.356,'gold')
        c = m.bind('Core')
        m.gem(c,.169,.693,'ember')
        m.loop(c+Y*.234,.188,.014,'prism')
    else:
        raise KeyError(key)
