"""Symbiosis. A garden of translucent seed pods, open calyces and grafted wood."""
from modelkit import X, Y, Z, O, SIDES, p, spokes, frame, mix, sin, cos, pi, tau


def legs(m, style):
    for name in m.names:
        if not name.startswith('Hip_'):
            continue
        index = name[4:]
        hip = m.bind(name)
        knee = m.at('Knee_'+index)
        foot = m.at('Foot_'+index)
        d = p(foot.x,0,foot.z).normalized()
        if style == 'boots':
            m.rod(hip,knee,.085,'iron',.073,7)
            if not m.low:
                m.plate(mix(hip,knee,.51)+Z*.046,(.145,.154,.13),'navy')
            m.bind('Knee_'+index)
            m.rod(knee,foot,.082,'rubber',.064,7)
            m.plate(knee+Z*.04,(.137,.14,.11),'ceramic',.22)
            m.plate(mix(knee,foot,.56)+Z*.028,(.14,.15,.13),'cobalt',.12)
            m.bind('Foot_'+index)
            m.plate(foot+p(0,.021,.039),(.164,.103,.222),'iron',.2)
            if not m.low:
                m.plate(foot+p(0,.048,.092),(.165,.062,.124),'steel',.16)
            continue
        plant = style=='plant'
        mech = style=='mech'
        material = 'teal' if plant else 'iron' if mech else 'husk'
        shield = 'jade' if plant else 'cobalt' if mech else 'shell'
        tip = 'mint' if plant else 'ceramic' if mech else 'scarlet'
        high = knee+Y*(.05 if mech else .075)
        m.tube([hip,mix(hip,high,.68)+Y*.038,high],[.053,.073,.041],shield,6)
        m.bind('Knee_'+index)
        m.tube([high,knee+d*.012,mix(knee,foot,.72)+d*.045,foot],
               [.052,.064,.033,.019],material,6)
        if not m.low:
            m.orb(high,.054,tip,6,4,flat=mech)
            m.rod(knee+d*.039, mix(knee,foot,.59)+d*.063,.044,shield,.024,6,flat=mech)
        m.bind('Foot_'+index)
        m.rod(foot+Y*.048,foot+d*.051-Y*.026,.041,tip,.01,5,flat=True)


def rosette(m, count=6, radius=.38, rise=.12):
    m.bind('Anchor')
    m.turn(O,Y,[(.012,.21,.48),(.048,.277,.77),(.108,.233),(.18,.109)],'teal',10)
    for i,d in enumerate(spokes(count,.35)):
        m.leaf(Y*.104, d*radius+Y*(rise+.061*(i%2)), .112, .076,
               'kelp' if i%2 else 'jade',None,curl=.024)
        if not m.low:
            m.tube([Y*.121,d*.195+Y*.085,d*.315+Y*.034,d*.379+Y*.021],
                   [.092,.058,.035,.004],'teal',5)
    m.bind('Body', (.07,.34))
    m.turn(O,Y,[(.077,.147,.64),(.233,.105),(.358,.082),(.506,.097,1.08)],'kelp',9)


def foliage(m):
    for bone in m.names:
        if not bone.startswith('Leaf_'):
            continue
        i = int(bone[-1])
        pivot = m.bind(bone)
        d = m.axis(bone).cross(Y)
        core = m.key=='sym_core'
        roof = m.key in ('wood_wall','sym_rooter')
        height = (.53 if core else -.115 if roof else .042)+.064*(i%2)
        m.leaf(pivot-d*.059, pivot+d*(.348 if core else .318)+Y*height,
               .137 if not core else .167, .138 if roof else .076,
               ('jade','mint','kelp')[i%3], 'lime', Y-d*.44, .038)
        if not m.low:
            m.orb(pivot+d*.195+Y*(height*.54+.121),.025,'lemon',6,4)


def flower(m, c, axis, size, outer='nectar', inner='lemon'):
    n = axis.normalized()
    m.orb(c,(.55*size,.34*size,.55*size),'teal',10,5,n)
    for i,d in enumerate(spokes(9,axis=n)):
        m.leaf(c, c+d*size+n*(size*(.18+.19*(i%2))),size*.256,size*.13,
               outer,None,n,.026)
    m.loop(c+n*(size*.25),size*.43,size*.063,'ivory',n,16)
    m.orb(c+n*(size*.29), (size*.43,size*.235,size*.43),inner,12,5,n)
    if not m.low:
        for d in spokes(8,axis=n):
            m.orb(c+n*(size*.49)+d*(size*.272),size*.048,'nectar',6,3)


def shooter(m, idx=None, dual=False):
    small = idx is not None
    suffix = '_'+str(idx) if small else ''
    base = m.at('Bud'+suffix)
    tip = m.at('Spore'+suffix)
    scale = .524 if small else 1
    axis = m.axis('Spore'+suffix) if small else p(0,.27,1).normalized()
    side, up, axis = frame(axis)
    pod = tip-axis*(.282*scale)
    if small:
        neck = m.bind('Neck'+suffix)
        mid = mix(neck,base,.51)+p(base.x*.24,.03,base.z*.27)
        m.tube([neck,mid,base,pod],[.048,.045,.042,.05],'jade',7)
        m.leaf(mid-Y*.032,mid+side*.17+Y*.051,.066,.054,'kelp',None)
    m.bind('Bud'+suffix)
    if not small:
        m.tube([base-Y*.095,base,base+Y*.18-Z*.06,pod],
               [.096,.109,.089,.127],'jade',9)
    m.orb(pod,(.229*scale,.259*scale,.218*scale),'mint' if not dual else 'lime',
          10 if small else 15,6 if small else 9,axis)
    # Three sweeping bracts form a ridged hood around the launcher.
    for j in SIDES:
        d = side*j
        m.leaf(pod-axis*.225*scale, pod+(d*.184+up*.16+axis*.064)*scale,
               .111*scale,.084*scale,'kelp',None,d)
        if not small or not m.low:
            m.orb(pod+(d*.171+up*.079+axis*.138)*scale,
                  (.039*scale,.029*scale,.054*scale),'teal',7,5,d)
            m.orb(pod+(d*.193+up*.092+axis*.157)*scale,.018*scale,'beam',5,3)
    m.leaf(pod-up*.053*scale, pod+(.311*up-.214*axis)*scale,
           .092*scale,.078*scale,'jade',None,axis)
    m.turn(pod,axis,[(.113*scale,.156*scale),(.217*scale,.099*scale,.85),
                    (.267*scale,.146*scale)],'teal',10)
    m.loop(tip-axis*.026*scale,.135*scale,.033*scale,'nectar' if dual else 'jade',
           axis,12 if small else 16)
    m.rod(tip-axis*.03*scale,tip,.116*scale,'teal',n=10)
    if dual:
        for sign in SIDES:
            m.gem(pod+(side*.19*sign+up*.19)*scale,.044*scale,.268*scale,
                  'gold',up+side*.46*sign)
            m.orb(tip+(side*.155*sign+axis*.012)*scale,.046*scale,'lemon',6,4)
    m.bind('Spore'+suffix)
    m.orb(tip,(.094*scale,.084*scale,.094*scale),'lemon',10,5,axis)


def build(m, dual=False):
    key = m.key
    if key=='spore_reclaimer':
        legs(m,'plant')
        m.bind()
        m.orb(Y*.405,(.276,.206,.335),'teal',12,7)
        for k in range(3):
            m.orb(p(0,.48-.027*k,.13-.15*k),(.247,.164,.115),
                  ['jade','kelp','mint'][k],10,6)
        for side in SIDES:
            m.leaf(p(side*.175,.376,0),p(side*.34,.87,-.24),.144,.13,
                   'jade','lime',X*side)
            m.orb(p(side*.091,.506,.29),.061,'lemon',8,5)
            m.tube([p(side*.13,.396,.201),p(side*.214,.351,.414),
                    p(side*.177,.365,.589),p(side*.083,.468,.68)],
                   [.062,.074,.04,.008],'mint')
        flower(m,p(0,.742,-.12),Y+Z*.47,.264,'petal','ember')
        return
    rosette(m)
    if key=='sprout':
        shooter(m)
    elif key.startswith('multi_shooter'):
        m.turn(O,Y,[(.215,.148),(.333,.168),(.445,.182),(.512,.144)],'teal')
        m.loop(Y*.44,.167,.022,'gold' if dual else 'lime')
        for i in range(int(key.split("_")[2])):
            shooter(m,i,dual)
    elif key=='sym_amp':
        m.tube([Y*.35,p(.031,.568,-.041),Y*.86],[.09,.074,.123],'jade',9)
        c = m.bind('SunCup')
        flower(m,c,Y+Z*.55,.418,'nectar','ember')
        for d in spokes(5):
            m.rod(c+d*.08,c+d*.103+Y*.255,.012,'ivory',n=4)
            m.orb(c+d*.103+Y*.26,.029,'lemon',6,4)
    elif key=='sym_converter':
        m.turn(O,Y,[(.23,.14,.67),(.47,.265),(.668,.194),(.785,.092)],'jade')
        for d in spokes(3):
            m.tube([Y*.249,d*.317+Y*.32,d*.351+Y*.53,d*.27+Y*.66,Y*.68],
                   [.081,.069,.055,.043,.033],'teal')
            m.orb(d*.324+Y*.527,.102,'nectar',9,5)
        c = m.bind('Impeller')
        for d in spokes(5):
            m.leaf(c-Y*.064,c+d*.373+Y*.091,.117,.04,'mint','ivory',Y,.174)
        m.orb(c,.126,'sap')
    elif key=='sym_core':
        m.turn(O,Y,[(.38,.126),(.695,.184),(.97,.113),(1.06,.171)],'jade')
        for d in spokes(6):
            m.tube([Y*.244,Y*.55+d*.235,Y*.91+d*.26,Y*1.165+d*.344],
                   [.09,.06,.036,.01],'kelp')
            m.gem(Y*1.15+d*.336,.074,.294,'nectar',Y+d*.351)
        m.loop(Y*1.04,.223,.029,'lime')
        c = m.bind('Core')
        m.orb(c,.188,'ember',14,8)
        m.loop(c,.245,.012,'lemon',Y-Z*.51)
    elif key=='sym_rooter':
        m.turn(O,Y,[(.098,.239),(.272,.19),(.634,.146),(.943,.113)],'bark')
        for i,d in enumerate(spokes(7)):
            curve = [Y*.9,d*.178+Y*.679,d*.253+Y*.27,d*.386+Y*.026]
            m.tube(curve,[.051,.071,.085,.024],'wood' if i%2 else 'kelp')
            m.orb(curve[1],.061,'sap',7,5)
        m.orb(Y*.963,.107,'lemon')
    elif key=='devourer':
        m.rod(Y*.33,Y*.738-Z*.135,.112,'teal',.153)
        for s in SIDES:
            c = m.bind('UpperTrap' if s>0 else 'LowerTrap')
            n = (Y*s-Z*.46).normalized()
            jaw = c+Z*.211+Y*(.128*s)
            m.orb(jaw+n*.042,(.347,.145,.285),'petal' if s>0 else 'jade',14,7,n)
            m.orb(jaw-n*.054,(.301,.078,.26),'wine',12,6,n)
            m.loop(jaw-n*.024,.298,.039,'lime',n,20,5,(1.1,.91))
            for i in range(7):
                a = (i-3)*.47
                base = jaw+X*(.297*sin(a))+p(0,s*.38,1)*(.252*cos(a))
                m.rod(base,base-n*.155-Z*.016,.042,'fang',.003,5)
            if s>0:
                for j in SIDES:
                    m.orb(jaw+p(j*.147,.157,.042),.061,'lemon',7,4)
    elif key=='wood_wall':
        for i in range(-2,3):
            c = p(i*.179,.038,-.031+.062*(abs(i)%2))
            height = 1.085-.175*abs(i)
            m.turn(c,Y,[(0,.153,.61),(height*.76,.121), (height,.12),
                        (height+.114,.022,1.21)], 'wood' if i%2==0 else 'bark',8,True)
            if not m.low:
                m.rod(c+Z*.097,c+Y*height*.92+Z*.106,.017,'teal',.009,4)
        for i in range(2):
            m.tube([p(-.412+j*.137,.366+.284*i+.07*sin(j*1.44),.147-.031*(j%2))
                    for j in range(7)],.038,'kelp')
        m.gem(p(0,.61,.165),.109,.41,'sap')
    elif key=='weaver':
        for d in spokes(5):
            m.tube([Y*.187,d*.321+Y*.337,d*.381+Y*.635,d*.272+Y*.948],
                   [.071,.061,.043,.012],'jade')
        c = m.bind('Web')
        for i in range(3):
            m.loop(c,.293,.014,'sap',list(spokes(3))[i]+Y*.65,15,4,(1,.65))
        m.orb(c,.119,'nectar')
    elif key=='gene_lab':
        m.orb(Y*.594,(.252,.377,.252),'teal')
        for i,d in enumerate(spokes(6)):
            start = m.bind('Sepal_'+str(i))
            m.leaf(start-Y*.049,start+Y*.712-d*.076,.153,.112,
                   'jade' if i%2 else 'mint','lime',d)
        c = m.bind('Culture')
        m.orb(c,(.191,.257,.191),'sap',11,7)
        for s in SIDES:
            m.tube([c+p(.173*sin(j*.52)*s,j*.041-.253,.173*cos(j*.52)*s)
                    for j in range(13)], .018,'ivory',5)
    else:
        raise KeyError(key)
    foliage(m)
