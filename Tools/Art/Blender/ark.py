"""Ark protocol. Enamel plate, pressure vessels and brass fasteners."""
from math import pi, tau, sin, cos
from modelkit import X, Y, Z, O, SIDES, p, spokes, mix
from biology import legs


def plinth(m):
    m.bind('Anchor')
    m.plate(Y*.068,(.733,.688,.136),'iron',.21,Y)
    m.plate(Y*.147,(.694,.651,.097),'cobalt',.18,Y)
    m.turn(O,Y,[(.17,.3),(.205,.29),(.228,.255)],'steel',8,True)
    for i,d in enumerate(spokes(4,.5)):
        c = d*.369+Y*.101
        m.plate(c,(.174,.132,.184),'navy',.13,Y,pi*.25)
        if not m.low:
            m.plate(c+Y*.096,(.102,.063,.023),'lamp',.09,Y,pi*.25)
    m.bind()


def helmet(m, h):
    m.rod(Y*(h-.047),Y*(h+.066),.099,'rubber')
    m.turn(Y*h,Y,[(0,.15,.66),(.042,.171),(.161,.167),(.225,.126),(.248,.068)],
           'cobalt',12,False,(1,.953))
    m.plate(p(0,h+.119,.105),(.319,.145,.118),'iron',.28,bevel=.023)
    m.plate(p(0,h+.121,.164),(.23,.061,.021),'prism',.275)
    m.plate(p(0,h+.189,.111),(.345,.06,.174),'ceramic',.241)
    m.plate(p(0,h+.219,.009),(.075,.068,.226),'ceramic')
    for s in SIDES:
        m.rod(p(.139*s,h+.102,0),p(.191*s,h+.102,0),.083,'steel',n=8,bevel=.016)
        if not m.low:
            m.rod(p(.191*s,h+.102,0),p(.198*s,h+.102,0),.043,'brass',n=8)
    m.rod(p(-.169,h+.109,-.031),p(-.192,h+.317,-.073),.014,'iron',.008,5)
    m.orb(p(-.192,h+.318,-.073),.024,'lamp',6,4)


def infantry(m):
    regular = m.key=='ark_infantry'
    legs(m,'boots')
    m.bind()
    m.turn(O,Y,[(.385,.14),(.51,.17),(.716,.186)],'rubber',9)
    m.plate(p(0,.508,0),(.336,.104,.229),'steel')
    m.plate(p(0,.714,0),(.401,.336,.311),'navy',.232,bevel=.04)
    m.plate(p(0,.755,.114),(.356,.2,.134),'cobalt',.22,bevel=.028)
    m.plate(p(0,.73,.187),(.151,.064,.02),'prism',.23)
    m.plate(p(0,.72,-.191),(.283,.363,.118),'iron',.141)
    for sign in SIDES:
        m.rod(p(sign*.106,.562,-.216),p(sign*.106,.875,-.216),.062,'steel',n=8,bevel=.018)
        if not m.low:
            m.plate(p(sign*.124,.572,.14),(.088,.102,.055),'brass')
        arm = 'Arm_'+str(sign)
        top = m.bind(arm) if regular else p(sign*.231,.782,0)
        elbow = m.at('Elbow_'+str(sign)) if regular else p(sign*.286,.6,.017)
        m.rod(top,elbow,.079,'rubber',.073)
        m.plate(top+X*(sign*.04),(.203,.198,.269),'cobalt',.28,bevel=.033)
        m.plate(top+p(sign*.041,.076,.009),(.181,.073,.249),'ceramic',.146)
        if regular:
            m.bind('Elbow_'+str(sign))
        hand = elbow+p(-.043*sign,.057,.203)
        m.rod(elbow,hand,.089,'steel',.072,8,bevel=.021)
        m.plate(hand,(.137,.123,.106),'iron')
    if regular:
        m.bind('Helmet')
    helmet(m,.909 if regular else .86)
    if regular:
        gun(m,m.bind('Carbine')+Y*.03,False)
    elif m.key=='ark_shieldman':
        c = m.bind('Buckler')
        m.plate(c,(.779,.888,.105),'iron',.18)
        m.plate(c+Z*.051,(.718,.811,.061),'paint',.23)
        m.plate(c+Z*.074,(.614,.713,.042),'navy',.26)
        m.loop(c+Z*.097,.19,.019,'prism',Z,6,4)
        m.gem(c+Z*.112,.096,.327,'ceramic')
        for s in SIDES:
            m.plate(c+X*(s*.362)+Z*.049,(.114,.604,.11),'steel',.227)
            m.plate(c+X*(s*.361)+Z*.11,(.036,.472,.014),'prism')
    else:
        c = m.bind('ArcFork')+Y*.16
        m.plate(c-Y*.096,(.49,.194,.286),'cobalt',.24)
        for s in SIDES:
            rail = c+X*(.294*s)
            m.tube([c-Y*.128,rail-Y*.074,rail+Z*.307,rail+Z*.406,
                    c+p(.075*s,.001,.536)],[.104,.11,.087,.071,.026],'steel',7,True)
            m.plate(rail+Z*.23,(.151,.166,.29),'navy',.24)
            m.plate(rail+p(0,.083,.246),(.068,.026,.246),'prism')
            for j in range(3):
                m.loop(rail+Z*(.098+j*.114),.106,.017,'brass',Z,8,4)
        m.orb(c+Z*.558,.065,'prism')
        m.rod(c+Z*.046,c+Z*.524,.026,'beam',.009)


def gun(m,c,long):
    length = .85 if long else .52
    depth = length*.54
    m.plate(c+Z*.056,(.139,.166,depth+.123),'iron',.18)
    m.plate(c+Y*.061+Z*.076,(.161,.055,depth+.099),'steel',.13)
    for s in SIDES:
        m.plate(c+p(.07*s,.016,.097),(.027,.084,depth),'cobalt')
        m.plate(c+p(.087*s,.021,.116),(.011,.029,depth*.68),'prism')
    m.rod(c+Z*.181,c+Z*length,.047,'rubber',n=9)
    for i in range(3 if long else 2):
        a = length*(.492+i*.108)
        m.rod(c+Z*a,c+Z*(a+.03),.062,'brass',n=8,bevel=.006)
    m.rod(c+Z*(length-.106),c+Z*length,.069,'iron',n=8,bevel=.009)
    m.loop(c+Z*length,.054,.008,'silver',Z,10,4)
    m.rod(c+Z*length,c+Z*(length+.004),.032,'lamp',n=8)
    if long:
        m.plate(c+Z*.192+Y*.092,(.083,.102,.158),'iron')
        m.rod(c+Y*.153-Z*.014,c+Y*.153+Z*.276,.069,'navy',.082,10,bevel=.01)
        m.orb(c+Y*.153+Z*.28,(.059,.023,.059),'heat',9,5,Z)
        m.plate(c-Y*.06+Z*.264,(.224,.131,.489),'ceramic',.19)


def walker(m):
    legs(m,'mech')
    m.bind()
    m.turn(O,Y,[(.267,.123,.65),(.386,.206),(.48,.228),(.58,.174)],'iron',10,True)
    m.rod(Y*.415,Y*.475,.241,'brass',n=10)
    if m.key=='ark_sniper':
        m.plate(p(0,.641,-.03),(.385,.257,.489),'cobalt',.24,bevel=.04)
        for s in SIDES:
            m.plate(p(.171*s,.734,-.026),(.091,.148,.42),'ceramic')
            m.plate(p(.21*s,.729,-.02),(.018,.063,.31),'navy')
        gun(m,m.bind('Railgun')+Y*.08,True)
    else:
        m.rod(Y*.5,Y*.844,.14,'steel',n=10,bevel=.022)
        for i,d in enumerate(spokes(4,.5)):
            m.plate(Y*.61+d*.212,(.194,.332,.117),'cobalt',.18,d,bevel=.023)
            m.plate(Y*.611+d*.28,(.078,.258,.031),'prism',.24,d)
        for i in range(3):
            m.loop(Y*(.803+i*.062),.18-i*.018,.02,'brass',n=16)
        c = m.bind('Orbit_A')
        m.orb(c,.14,'prism')
        m.loop(c,.202,.026,'ceramic',Z+Y*.27)
        for d in spokes(3):
            m.tube([c-Y*.128,d*.24+c-Y*.126,d*.329+c,d*.312+c+Y*.152],
                   [.022,.033,.045,.031],'iron',6)
            m.orb(d*.312+c+Y*.152,.05,'prism',7,5)


def build(m):
    key = m.key
    if key in ('ark_infantry','ark_shieldman','arc_scatterer'):
        infantry(m)
        return
    if key in ('ark_sniper','ark_rad'):
        walker(m)
        return
    if key=='ark_wall':
        m.bind('Anchor')
        for s in SIDES:
            m.plate(p(.374*s,.093,0),(.177,.194,.31),'iron')
        m.bind()
        m.plate(Y*.573,(.833,1.021,.14),'navy',.128)
        for s in SIDES:
            m.plate(p(.37*s,.594,0),(.153,1.122,.221),'cobalt',.21)
            m.plate(p(.369*s,.596,.116),(.048,.874,.031),'prism')
            m.plate(p(.362*s,1.089,0),(.185,.151,.244),'steel')
        c = m.bind('Emitter')
        for j in range(-2,3):
            m.plate(c+p(0,.177*j,-.052),(.57,.152,.092),'steel',.125)
            m.plate(c+p(0,.177*j,0),(.47,.061,.022),'paint')
        m.loop(c+Z*.033,.171,.054,'iron',Z,6)
        m.rod(c+Z*.015,c+Z*.092,.123,'prism',n=6,flat=True)
        return
    plinth(m)
    if key=='ark_oil':
        m.plate(Y*.323-Z*.189,(.521,.253,.219),'navy',.231)
        for s in SIDES:
            a = p(s*.131,.98,-.1)
            for t in SIDES:
                m.rod(p(.213*s,.187,t*.24),a,.051,'cobalt',.038,6,flat=True)
            m.rod(p(.26*s,.287,.219),p(.26*s,.744,.219),.063,'steel',.052)
            m.plate(p(.259*s,.499,.223),(.142,.22,.15),'brass')
        m.rod(p(-.202,.981,-.1),p(.202,.981,-.1),.089,'steel')
        c = m.bind('Beam')
        m.plate(c+Z*.076,(.171,.109,.847),'cobalt',.128)
        m.plate(c+Z*.425,(.254,.284,.144),'brass',.22)
        m.rod(c+Z*.411,c+Z*.411-Y*.723,.023,'steel')
        m.plate(c-Z*.31,(.289,.157,.171),'iron')
        for i in range(3):
            m.plate(c+Z*(.071+.087*i)+Y*.057,(.138,.01,.046),'lamp',.084)
    elif key=='ark_accel':
        m.bind('Anchor')
        m.turn(O,Y,[(.213,.214),(.331,.184),(.392,.279)],'navy')
        m.loop(Y*.392,.242,.026,'prism')
        m.bind()
        m.loop(Y*.85,.223,.027,'steel',Z)
        for i,bone in enumerate(('Orbit_A','Orbit_B')):
            c = m.bind(bone)
            n = p(1 if i else -1,.46,.22)
            m.loop(c,.366-i*.049,.031,'cobalt' if i else 'ceramic',n,22)
            for d in spokes(3,axis=n):
                m.orb(c+d*(.366-i*.049),.059,'brass',7,4)
        m.orb(m.bind('Core'),.138,'prism',14,7)
    elif key=='ark_amp':
        m.rod(Y*.196,Y*1.306,.139,'iron',.084,10)
        for d in spokes(4,.5):
            m.rod(Y*.19+d*.236,Y*.667+d*.217,.088,'cobalt',.056,7,flat=True)
        m.bind('Coils')
        for j in range(5):
            h = .67+j*.132
            m.loop(Y*h,.284-.026*j,.045,'brass',n=16)
            m.rod(Y*h,Y*(h+.057),.182-.013*j,'prism',n=9)
        m.orb(m.bind('Core'),.139,'beam')
    elif key=='ark_guard':
        m.rod(Y*.218,Y*.776,.178,'cobalt',.113,8,flat=True)
        m.rod(Y*.676,Y*.846,.181,'steel',.239,8,bevel=.031)
        c = m.bind('Orbit_A')
        for i,d in enumerate(spokes(5)):
            m.plate(c+d*.355,(.323,.604,.103),'navy',.36,d,bevel=.036)
            m.plate(c+d*.402,(.242,.55,.054),'ceramic',.34,d)
            m.plate(c+d*.43,(.076,.337,.028),'prism',.34,d)
        m.orb(m.bind('Core'),.152,'prism')
    elif key=='silicon_foundry':
        for s in SIDES:
            c = m.bind('Piston'+str(s))
            m.rod(c-Y*.386,c+Y*.407,.126,'iron',n=9,bevel=.045)
            for j in range(3):
                m.loop(c+Y*(.17*j-.171),.13,.026,'brass',n=12)
            m.rod(c+Y*.395,c+Y*.493,.112,'cobalt',n=9,bevel=.022)
        m.bind()
        m.plate(p(0,.396,.091),(.639,.372,.392),'navy')
        m.plate(p(0,.571,.104),(.601,.1,.372),'brass')
        for i in range(-2,3):
            m.plate(p(.102*i,.396,.294),(.046,.192,.031),'heat')
        c = m.bind('Press')
        m.plate(c,(.621,.168,.436),'cobalt',.15,bevel=.04)
        m.rod(c,c-Y*.283,.151,'steel')
        m.plate(c-Y*.274,(.419,.1,.324),'iron')
        m.plate(c-Y*.327,(.386,.041,.297),'lamp')
    else:
        raise KeyError(key)
