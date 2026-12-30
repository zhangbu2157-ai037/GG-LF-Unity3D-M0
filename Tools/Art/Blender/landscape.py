"""Shoreline dressing and the bronze protocol wall. All pieces share bind units."""
import random
from modelkit import O, X,Y,Z, p,spokes, mix, SIDES, cos, sin, pi, tau
from biology import flower


def cliff(m, seed):
    rng = random.Random(77+seed)
    n = 8+seed
    spokes0 = [p(cos(a),0,-sin(a)) for a in (tau*i/n for i in range(n))]
    spokes0 = [d*rng.uniform(.81,1.04) for d in spokes0]
    tilt = p(rng.uniform(-.11,.11),0,rng.uniform(-.14,.14))
    height = [-1,-.36,.17,.58,.97]
    # Fault lines carry across the separate bands. Small ledges catch light from above.
    for k in range(4):
        low,high = height[k:k+2]
        offset = p(rng.uniform(-.073,.073),0,rng.uniform(-.082,.082))
        width = (1.035,.988,.92,.833)[k]*rng.uniform(.97,1.073)
        rows = []
        for h,r,t in ((low-.044,.94,.55),(low+.012,1,.82),(high-.089,1,1),(high,.913,1.08)):
            points = [offset+d*(r*width*rng.uniform(.977,1.025))+Y*(h+tilt.dot(d))+h*tilt
                      for d in spokes0]
            rows.append((points,t))
        m.loft(rows, ('basalt','slate','slate','shale')[k],True)
    for i in range(4):
        d = spokes0[rng.randrange(n)]
        c = d*.739+Y*(height[i+1]-.025+tilt.dot(d))
        m.orb(c,(.34,.076,.218),'moss',8,4,flat=True)
        if i==3 or seed%2:
            for j in range(4):
                m.leaf(c,c+p(rng.uniform(-.218,.218),rng.uniform(.095,.299),
                             rng.uniform(-.238,.235)),.047,.042,'fern' if j%2 else 'reed',None)
    if seed in (0,3):
        d = -Z
        a = d*.763+Y*.074
        for i in range(-1,2):
            m.gem(a+X*(i*.122),.067,.412-.091*abs(i),'patina',Y+d*.624+X*i*.46)
            m.gem(a+X*(i*.122)-Z*.044,.029,.196-.065*abs(i),'sap',Y+d*.624+X*i*.46)


def foliage(m,key):
    if key=='fern':
        for i,d in enumerate(spokes(8)):
            start = d*.032
            tip = d*(.346+.086*(i%2))+Y*(.415-.162*(i%3))
            m.leaf(start,tip,.074,.196,'fern' if i%3==0 else 'reed',None,curl=.094)
        m.leaf(O,p(.116,.596,.017),.083,.036,'mint',None,X)
    elif key=='reeds':
        for i,d in enumerate(spokes(8)):
            m.leaf(d*.104,d*(.224+.065*(i%3))+Y*(.814-.127*(i%4)),.034,.109,
                   'moss' if i%3 else 'fern',None,d)
        for s in SIDES:
            tip = p(.101*s,.758+s*.12,.025)
            m.rod(O,tip,.011,'moss',n=4)
            m.rod(tip-Y*.082,tip+Y*.065,.031,'wood',.023,5)
    elif key=='vine':
        path = [p(.059*sin(j*1.25),-j/8,.038*cos(j*1.25)) for j in range(9)]
        m.tube(path,[.028-.002*i for i in range(9)],'teal',5)
        for i,c in enumerate(path[1:-1]):
            s = (-1)**i
            m.leaf(c,c+p(.126*s,-.113,-.056),.055,.024,'reed' if i%3 else 'fern',None,-Z)
    elif key=='trail':
        for d in spokes(5):
            m.leaf(Y*.035,d*.182-Y*.172,.072,.034,'fern' if d.z<0 else 'reed',None,d)
    elif key=='moss':
        for i,d in enumerate(spokes(5)):
            m.orb(d*.44+Y*.059,(.559,.245,.41),'moss' if i%2 else 'reed',6,4,flat=True)
            m.leaf(d*.35,d*.783+Y*.754,.192,.188,'fern',None)
    elif key=='lotus':
        for i,d in enumerate(spokes(3)):
            m.orb(d*.132,(.159,.018,.147),'jade' if i==1 else 'kelp',9,3)
        flower(m,Y*.069,Y,.17,'petal','ember')


def tablet(m):
    m.plate(Y*-.102,(.954,.954,.796),'basalt',.065,Y,bevel=.045)
    m.plate(Y*.229,(1,1,.229),'bronze',.058,Y,bevel=.036)
    m.plate(Y*.375,(.993,.993,.25),'shale',.063,Y,bevel=.044)


def base(m):
    m.plate(Y*-.088,(.99,.99,.824),'basalt',.026,Y,bevel=.018)
    m.plate(Y*.201,(1,1,.171),'patina',.02,Y,bevel=.017)
    m.plate(Y*.296,(.989,.989,.066),'brass',.024,Y,bevel=.014)
    m.plate(Y*.404,(1,1,.192),'slate',.02,Y,bevel=.017)


def reliquary(m, protocol):
    # -Z faces the menu camera. Engraved figures are actual solids, including their bevels.
    face = -Z
    hue, glow = {'plant':('jade','sap'), 'human':('cobalt','prism'),
                 'third':('lilac','flux'), 'chaos':('gold','lamp')}[protocol]
    m.turn(O,face,[(-.017,.457),(.009,.49,.72),(.041,.474),(.052,.446)],'bronze',48)
    m.rod(face*.049,face*.057,.446,'rubber',n=48)
    m.loop(face*.054,.454,.014,'gold',face,48,6)
    m.loop(face*.059,.401,.006,'brass',face,48,4)
    m.rod(face*.057,face*.063,.381,'obsidian',n=48)
    for i,d in enumerate(spokes(32,axis=face)):
        m.rod(face*.061+d*.412,face*.061+d*.433,.006,'brass' if i%4 else glow,n=4)
    for d in spokes(4,axis=face):
        m.gem(face*.074+d*.427,.024,.084,'gold',d)
    c = face*.089

    def stroke(points, r):
        for a,b in zip(points,points[1:]+points[:1]):
            m.rod(a,b,r*1.37,'gold',n=7,bevel=.004)
            m.rod(a+face*.021,b+face*.021,r,hue,n=8,bevel=.005)
            m.orb(a+face*.021,r,glow,8,4)

    def ring(center,r,t):
        m.loop(center,r,t*1.41,'gold',face,36,6)
        m.loop(center+face*.021,r,t,hue,face,36,8)

    def poly(center,n,r,angle):
        return [center+X*(r*cos(angle+i*tau/n))+Y*(r*sin(angle+i*tau/n)) for i in range(n)]

    if protocol=='plant':
        ring(c,.326,.026)
        ring(c,.15,.021)
        for d in spokes(8,axis=face):
            m.leaf(c+d*.172,c+d*.279,.044,.011,'kelp','mint',face,.023)
    elif protocol=='human':
        stroke(poly(c,4,.342,pi*.25),.026)
        stroke(poly(c,4,.184,0),.022)
        for d in spokes(4,.5,face):
            m.rod(c+d*.163,c+d*.253,.012,'steel',n=6)
    elif protocol=='third':
        stroke(poly(c,3,.352,pi*.5),.026)
        stroke(poly(c,3,.175,-pi*.5),.021)
        for d in spokes(3,0,face):
            m.gem(c+d*.246,.017,.068,'opal',d)
    elif protocol=='chaos':
        ring(c+p(-.123,.084,0),.184,.018)
        stroke(poly(c+p(.122,.084,-.01),4,.217,pi*.25),.018)
        stroke(poly(c+p(0,-.101,-.025),3,.233,pi*.5),.018)
    if protocol!='chaos':
        m.orb(face*.107,.041,glow,12,7)
    m.loop(face*.067,.392,.004,hue,face,44,4)


def arch(m):
    # Recessed struts and an inset copper rail on the protocol wall.
    m.plate(O,(.683,2.91,.128),'basalt',.19)
    m.plate(-Z*.079,(.514,2.63,.078),'slate',.172)
    for s in SIDES:
        m.plate(p(s*.159,0,-.12),(.035,2.421,.055),'brass')
        m.plate(p(0,s*1.271,-.134),(.484,.244,.076),'patina')
        m.plate(p(0,s*1.241,-.179),(.384,.034,.033),'gold')
    m.plate(p(0,0,-.151),(.332,.332,.068),'bronze',.064,Z,pi/4)
    m.plate(p(0,0,-.191),(.249,.249,.062),'iron',.068,Z,pi/4)
    m.gem(-Z*.243,.068,.311,'lamp')


def airborne(m):
    # Flight meshes face Unity +Z. The amber pickup rotates around its vertical axis.
    if m.key=='mote':
        m.gem(Y*.012,.094,.308,'lamp',Y,8)
        for d in spokes(4,pi/4):
            m.tube([Y*-.134,d*.128-Y*.055,d*.111+Y*.069,Y*.155],
                   [.012,.016,.012,.008],'gold',5)
        m.loop(O,.125,.012,'bronze',Y,16,5)
        for d in spokes(4):
            m.gem(d*.125,.019,.054,'ember',Y,4)
        for s in SIDES:
            m.rod(Y*(s*.122),Y*(s*.162),.047,'brass',.016,n=8)
    elif m.key=='seed':
        m.orb(Z*.016,(.068,.082,.068),'lemon',8,5,Z)
        m.rod(-Z*.028,Z*.013,.052,'mint',.068,n=7)
        for d in spokes(4,axis=Z):
            m.rod(-Z*.026+d*.039,-Z*.087+d*.061,.026,'kelp',.004,n=4)
        m.orb(Z*.082,.026,'sap',6,4)
    elif m.key=='round':
        m.turn(O,Z,[(-.076,.023),(-.064,.029),(.034,.029),(.079,.015),(.09,.006)],'gold',7)
        m.rod(-Z*.074,-Z*.044,.032,'heat',n=7)
        m.rod(Z*.013,Z*.032,.032,'ember',n=7)
    elif m.key=='blight':
        m.gem(O,.061,.187,'rust',Z)
        m.gem(Z*.038,.044,.172,'heat',Z)
        for d in spokes(3,axis=Z):
            m.rod(d*.038,d*.055-Z*.103,.032,'scarlet',.004,n=5)


FLIGHT = ['mote','seed','round','blight']
KEYS = ['cliff_'+str(i) for i in range(4)] + [
    'fern','reeds','vine','trail','moss','lotus','tablet','base','arch','cursor','masonry',
    'crest_plant','crest_human','crest_third','crest_chaos'] + FLIGHT


def build(m):
    key = m.key
    if key.startswith('cliff_'):
        cliff(m,int(key[-1]))
    elif key in FLIGHT:
        airborne(m)
    elif key=='tablet':
        tablet(m)
    elif key=='base':
        base(m)
    elif key=='cursor':
        for a in SIDES:
            for b in SIDES:
                path = [p(.244*a,0,.48*b),p(.407*a,0,.48*b),
                        p(.48*a,0,.407*b),p(.48*a,0,.244*b)]
                m.tube(path,[.012,.024,.024,.012],'sap',6)
                m.gem(p(.447*a,.002,.447*b),.028,.082,'ivory',X*a+Z*b)
        m.loop(O,.089,.011,'mint',Y,4)
        m.gem(O,.032,.06,'sap')
    elif key=='masonry':
        m.plate(O,(1,1,1),'slate',.023,X,bevel=.021)
    elif key=='arch':
        arch(m)
    elif key.startswith('crest_'):
        reliquary(m,key.split('_')[1])
    else:
        foliage(m,key)
