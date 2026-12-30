"""Invasive strains. Thorned carapaces with hot seams and dark trailing edges."""
from modelkit import p, X,Y,Z,O, SIDES, spokes, mix, pi, sin, cos
from biology import legs
from celestial import crescent, orbit


def eye(m, center, r, tint='lamp', axis=Z):
    m.orb(center,(r*1.3,r*.98,r*1.24),'husk',9,5,axis)
    m.orb(center+axis*r*.48,(r,r*.74,r*.98),tint,9,5,axis)
    if not m.low:
        m.orb(center+axis*r*1.11,(r*.32,r*.193,r*.61),'void',7,4,axis)
        m.orb(center+axis*r*1.249+Y*(.277*r)+X*(r*.17),r*.16,'beam',5,3)


def pincers(m, c, side, length, color='fang'):
    curve = [p(0,0,0),p(side*.31,.024,.26),p(side*.27,-.023,.71),p(-side*.24,.061,1)]
    m.tube([c+q*length for q in curve],[length*a for a in (.26,.278,.135,.009)],color,6,True)
    m.orb(c,length*.292,'shell',7,4)


def carapace(m, center, w=.287, h=.192, length=.332, tint='scarlet'):
    m.orb(center,(w,h,length),'husk',11,6)
    for i in range(3):
        pos = center+p(0,h*(.481-i*.053),length*(.37-.487*i))
        r = w*(1-.099*i)
        m.orb(pos,(r,h*.894,length*.488),tint if i%2==0 else 'shell',10,5)
        if not m.low:
            m.gem(pos+Y*(h*.817),w*.144,w*.364,'heat',Y-Z*.45)
    for s in SIDES:
        m.leaf(center,center+X*(s*w*1.07)-Z*(length*.76)+Y*h*.7,h*.633,.044,
               'shell',None,Y)


def cog(m,c,axis,r,n):
    m.loop(c,r*.741,r*.185,'rust',axis,16,5)
    for i,d in enumerate(spokes(n,axis=axis)):
        m.rod(c+d*(r*.794),c+d*r,r*.146,'brass' if i%2 else 'rust',r*.126,5,flat=True)
        if i%2==0:
            m.rod(c,c+d*(r*.77),r*.082,'iron',n=5)
    eye(m,c,r*.303,'heat',axis)


def tendrils(m):
    for bone in m.names:
        if not bone.startswith('Tendril_'):
            continue
        i = int(bone.split('_')[1])
        c = m.bind(bone)
        d = Y.cross(m.axis(bone))
        side = d.cross(Y)
        floating = m.key in ('mender','biter')
        shift = sin(i*2.74)
        tip = c+d*.302+side*(.133*shift)+Y*(.063*shift-.241)
        if not floating:
            tip.y = .061
        m.tube([c,c+d*.139+Y*(.095*shift),c+d*.265+side*.077-Y*.169,tip,
                tip+d*.071+Y*.082],[.074,.057,.04,.031,.005],'sinew' if i%2 else 'husk',6)
        if not m.low:
            m.orb(tip,.039,'heat' if i%2 else 'scarlet',6,4)


def maw(m,c,n,r):
    m.loop(c,r,.061,'shell',n,16,6)
    m.rod(c-n*.128,c-n*.002,r,'void',n=12)
    for i,d in enumerate(spokes(9,axis=n)):
        a = c+d*r
        m.rod(a, a-d*r*.61+n*.073,.042,'fang',.004,5,flat=True)
    m.orb(c,.061,'heat',8,5)


def build(m):
    key = m.key
    if key.startswith('crest_'):
        crest(m,int(key.split('_')[-1]))
        return
    legs(m,'enemy')
    tendrils(m)
    c = m.bind()
    if key=='crawler':
        carapace(m,p(0,.349,-.051),.251,.222,.345)
        for s in SIDES:
            eye(m,p(.093*s,.441,.242),.073)
            pincers(m,m.bind('Fang_'+str(s)),s,.263)
            m.bind()
    elif key=='biter':
        m.orb(c,(.249,.242,.231),'liver')
        for i,d in enumerate(spokes(6)):
            m.orb(c+d*.122+Y*.132,(.151,.137,.147),'sinew' if i%2 else 'scarlet',8,5)
        eye(m,c+Z*.17+Y*.106,.118)
        jaw = m.bind('Fangs')
        for s in SIDES:
            pincers(m,jaw+X*(s*.122),s,.242)
    elif key=='gearhost':
        carapace(m,p(0,.531,-.081),.28,.241,.291,'rust')
        c = m.bind('Cog')
        cog(m,c+Z*.186,Z,.417,12)
        for s in SIDES:
            m.rod(c,c-Z*.212+X*(s*.226),.073,'iron',.098,6)
    elif key=='blightlord':
        for i,d in enumerate(spokes(6)):
            m.tube([Y*.79,Y*.42+d*.22,Y*.142+d*.266,Y*.036+d*.481],
                   [.078,.116,.083,.014],'husk' if i%2 else 'shell')
            m.gem(Y*.624+d*.199,.09,.436,'scarlet',Y+d*.54)
        m.turn(O,Y,[(.056,.214),(.411,.159),(.83,.235),(.963,.144)],'liver')
        for i in range(3):
            m.loop(Y*(.51+i*.155),.218,.031,'rust' if i!=1 else 'heat',n=14)
        maw(m,m.bind('Maw'),(Z+Y*.562).normalized(),.211)
    elif key=='wallbreaker':
        carapace(m,p(0,.617,0),.318,.327,.266,'rust')
        m.plate(p(0,.712,.182),(.486,.317,.207),'iron',.16)
        for s in SIDES:
            m.plate(p(.189*s,.851,.258),(.112,.171,.151),'heat')
        c = m.bind('Ram')
        m.plate(c,(.469,.772,.177),'husk',.237)
        m.gem(c+Y*.152+Z*.097,.148,1.294,'steel')
        m.gem(c+Y*.152+Z*.17,.087,.99,'heat')
        for s in SIDES:
            m.gem(c+p(s*.203,.069,.076),.098,.867,'rust',Y+X*(.186*s))
    elif key=='silencer':
        m.turn(O,Y,[(.029,.138),(.248,.253),(.729,.083),(.948,.174),(1.204,.052)],
               'obsidian',7,True)
        for d in spokes(5):
            m.gem(Y*.832+d*.192,.091,.772,'shell',Y+d*.173)
        eye(m,Y*1.032+Z*.071,.129,'nova')
        c = m.bind('Orbit_A')
        orbit(m,c,Y,.347,'scarlet','nova',5,15)
        m.rod(c-Y*.059,c+Y*.045,.082,'heat',.013)
    elif key=='acid_spitter':
        carapace(m,p(0,.471,-.077),.269,.192,.314)
        for s in SIDES:
            m.orb(p(.187*s,.619,-.087),(.116,.169,.184),'venom')
        m.orb(m.bind('Core'),.159,'venom')
        c = m.bind('Siphon')
        axis = p(0,.08,.44)
        m.turn(c-Z*.129,axis,[(0,.105),(.147,.183),(.39,.073),(.549,.104)],
               'shell',10)
        m.loop(c+axis,.099,.023,'fang',axis,12)
        m.orb(c+axis,.075,'venom',8,4)
    elif key=='mod_forger':
        m.plate(p(0,.671,0),(.542,.518,.45),'iron',.259,bevel=.065)
        m.plate(p(0,.924,-.042),(.441,.281,.396),'rust',.242)
        eye(m,p(0,.906,.141),.111)
        for i in range(3):
            m.plate(p(0,.531+i*.084,.225),(.303,.037,.018),'heat')
        m.rod(p(.16,.691,0),p(.401,.951,0),.108,'rust')
        cog(m,m.bind('Cog'),X,.228,8)
        c = m.bind('ForgeArm')
        m.rod(c,c+p(-.167,0,.392),.081,'steel')
        c = c+p(-.146,0,.374)
        m.plate(c,(.303,.436,.214),'rust')
        m.plate(c-Y*.18,(.381,.172,.268),'iron')
        m.plate(c-Y*.261,(.334,.039,.233),'heat')
    elif key=='parasite':
        m.orb(c,(.198,.232,.227),'husk')
        for i,d in enumerate(spokes(5)):
            m.leaf(c-Y*.261,c+d*.236+Y*.326,.126,.108,
                   'sinew' if i%2 else 'shell','heat',d)
        eye(m,c+Y*.136+Z*.209,.099)
        for s in SIDES:
            pincers(m,m.bind('Hook'+str(s)),s,.426,'scarlet')
    elif key=='fission':
        m.orb(c,.273,'shell')
        for i in range(5):
            a = m.bind('Spindle'+str(i))
            d = p(a.x,0,a.z).normalized()
            m.orb(a,(.115,.179,.123),'scarlet' if i%2 else 'sinew',9,5)
            m.orb(a+d*.081+Y*.078,.058,'lamp',7,4)
        m.bind()
        m.orb(c+Y*.256,.112,'heat')
    elif key=='mimic':
        m.gem(c,.136,.517,'obsidian')
        eye(m,c+Z*.077,.087,'nova')
        for i,d in enumerate(spokes(3)):
            a = m.bind('Shard'+str(i))
            m.gem(a+d*.229,.137,.714,'shell' if i==1 else 'lilac',Y+d.cross(Y)*.31)
            m.gem(a+d*.327,.043,.391,'heat',Y+d.cross(Y)*.31)
    elif key=='commander':
        carapace(m,Y*.568,.316,.253,.32)
        m.rod(Y*.544,Y*.877,.227,'husk')
        c = m.bind('Crown')
        for i,d in enumerate(spokes(7)):
            m.gem(c+d*.214+Y*.122,.089,.541+(i%2)*.196,'brass',Y+d*.32)
        m.loop(c,.238,.039,'gold',n=14)
        m.orb(c+Y*.084,.218,'shell')
        eye(m,c+Z*.217,.137,'lamp')
    elif key=='capacitor':
        m.rod(Y*.262,Y*.848,.177,'iron',.144,8,flat=True)
        for i in range(3):
            m.loop(Y*(.33+.15*i),.203,.041,'rust',n=12)
        c = m.bind('Capacitor')
        m.orb(c+Y*.302,.227,'heat')
        for d in spokes(4):
            m.gem(c+d*.183+Y*.362,.055,.563,'brass',Y+d*.334)
        m.loop(c+Y*.293,.235,.023,'lamp',n=12)
    elif key=='mender':
        m.orb(c,.187,'husk')
        eye(m,c+Z*.123,.116,'venom')
        for i,d in enumerate(spokes(4,axis=Z)):
            a = m.bind('Suture'+str(i))
            m.tube([a,a+.312*d,a+.397*d-Z*.158,a+.447*d-Z*.264],
                   [.087,.108,.062,.016],'scarlet',7)
            m.gem(a+.292*d+Z*.092,.043,.264,'venom',d)
    elif key=='shade':
        m.gem(c-Y*.141,.205,.977,'obsidian')
        for s in SIDES:
            m.leaf(c+Y*.174,c+p(.293*s,-.594,-.283),.21,.098,'husk','shell',Z)
        m.orb(c+Y*.172,(.193,.226,.192),'husk')
        m.plate(c+p(0,.191,.163),(.204,.037,.043),'heat')
        for s in SIDES:
            a = m.bind('Sickle'+str(s))
            m.tube([a,a+p(.102*s,-.216,.158),a+p(.139*s,-.128,.426),a+p(.022*s,.114,.631)],
                   [.05,.084,.064,.007],'silver',5,True)
            m.gem(a+Z*.213,.044,.256,'scarlet',Z)
    elif key=='wing':
        m.orb(c+Y*.146,(.13,.128,.348),'shell')
        for s in SIDES:
            eye(m,c+p(.069*s,.174,.288),.05)
            for i in range(2):
                a = m.bind('Wing_'+str(s)+'_'+str(i))
                end = a+p(s*(.595-.116*i),.19-.089*i,-.05-.229*i)
                m.leaf(a,end,.17-.031*i,.061,'scarlet' if not i else 'sinew','lamp',Y,.025)
                m.rod(a,end,.026,'husk',.005,5)
                if not m.low:
                    m.gem(mix(a,end,.64)+Y*.093,.026,.181,'heat',end-a)
    else:
        raise KeyError(key)


def crest(m, index):
    """Add-on pieces use a single local joint, reparented to Body in Unity."""
    c = m.at(m.names[0])
    for s in SIDES:
        a = c+p(.258*s,.027,-.036)
        d = Y+X*(.45*s)
        m.rod(c-Y*.124,a,.043,'husk',.029,5)
        if index==1:
            m.gem(a,.074,.427,'scarlet',d)
            m.orb(a+d*.132,.05,'heat',6,4)
        elif index==2:
            m.plate(a,(.204,.291,.092),'steel',.224,Z,-s*.34)
            m.plate(a+Z*.044,(.132,.177,.038),'rust',.212,Z,-s*.34)
        elif index==3:
            for j in SIDES:
                m.gem(a+Z*(.073*j),.063,.443,'lamp',d+Z*(.371*j))
        elif index==4:
            m.leaf(a-Y*.094,a+d*.232,.113,.039,'sinew','venom',Z)
        elif index==5:
            m.orb(a,.127,'obsidian',8,5)
            m.loop(a,.144,.019,'nova',Y+Z*.473,10,4)
        elif index==6:
            crescent(m,a,Z*s,.101,.049,'ivory',-2.7,5.1)
        elif index==7:
            m.loop(a,.119,.033,'gold',Z,6,4)
            m.gem(a,.046,.182,'heat')
        elif index==8:
            for i in range(3):
                m.plate(a+Y*(.075*i),(.169-i*.027,.052,.091),'heat' if i==2 else 'rust')
        elif index==9:
            m.gem(a,.098,.384,'lilac',d)
            m.loop(a,.129,.021,'flux',Y,9,4)
        elif index==10:
            m.rod(a-Z*.023,a+Z*.024,.131,'gold',n=8,flat=True)
            m.gem(a+Z*.041,.043,.172,'rust')
        elif index==11:
            for i in SIDES:
                m.rod(a,a+Y*(i*.126),.014,'flux',.111,6,flat=True)
        else:
            raise KeyError(index)
