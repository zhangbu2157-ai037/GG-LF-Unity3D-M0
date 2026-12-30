"""Still-life pieces for tactical cards, the four class tabs and the assistant."""
from modelkit import X, Y, Z, O, p, SIDES, spokes, pi
from celestial import orbit, crescent

KEYS = ['solar_strike','purge_spore','ark_barrage','ark_heal','emp_beacon','gravity_lens',
        'mirror_shard','chaos_singularity_activation','chaos_emp_activation',
        'cat_build','cat_tactic','cat_regular','cat_elite','adjutant']


def bolt(m,c,mat):
    m.tube([c+p(.179,.391,0),c+p(-.131,.027,0),c+p(.131,-.027,0),c+p(-.179,-.391,0)],
           [.011,.105,.105,.011],mat,5,True)


def build(m):
    c = Y*.53
    face = (Z+Y*.43-X*.18).normalized()
    if m.key=='solar_strike':
        m.orb(c+Y*.128,.187,'ember',15,7)
        m.loop(c+Y*.128,.214,.039,'nectar',face)
        for d in spokes(9,axis=face):
            m.gem(c+Y*.128+d*.307,.041,.144,'gold',d)
        m.rod(Y*.083,c,.027,'lemon',.118)
        m.loop(Y*.083,.26,.031,'jade')
    elif m.key=='purge_spore':
        m.orb(c,(.258,.301,.259),'sap',15,8)
        for d in spokes(5):
            m.leaf(c-Y*.365,c+d*.318,.132,.107,'jade','lime',d)
            m.orb(c+d*.217+Y*.193,.043,'lemon',8,5)
        m.plate(c+Z*.264,(.084,.303,.048),'ceramic')
        m.plate(c+Z*.264,(.314,.086,.05),'ceramic')
    elif m.key=='ark_barrage':
        for k in range(-1,2):
            a = c+p(.231*k,.139*k,0)
            d = (Y+X*.314).normalized()
            m.rod(a-d*.247,a+d*.192,.083,'steel',.096,9,bevel=.018)
            m.rod(a+d*.156,a+d*.32,.099,'heat',.013,9)
            m.rod(a-d*.21,a-d*.139,.094,'cobalt')
            m.gem(a-d*.296,.064,.322,'lamp',d)
    elif m.key=='ark_heal':
        m.plate(c,(.707,.536,.326),'cobalt',.183,bevel=.048)
        m.plate(c+Z*.156,(.58,.461,.056),'navy')
        m.plate(c+Y*.28,(.356,.193,.174),'steel')
        m.plate(c+Z*.213,(.128,.357,.059),'prism')
        m.plate(c+Z*.213,(.384,.134,.068),'prism')
    elif m.key=='emp_beacon':
        m.gem(c,.083,.774,'opal')
        m.orb(c+Y*.312,.128,'flux')
        for i in range(3):
            m.loop(c+Y*(.14-.116*i),.302-i*.056,.026,'violet')
        m.rod(Y*.112,Y*.224,.235,'indigo',.161,6,flat=True)
    elif m.key=='gravity_lens':
        m.orb(c,.239,'void')
        orbit(m,c,face,.342,'lilac','nova',6)
        m.loop(c,.439,.019,'flux',Y+X*.163,24,5)
    elif m.key=='mirror_shard':
        for i in range(-1,2):
            q=c+p(.166*i,.121*i,0)
            m.gem(q,.139,.693,'opal' if i==0 else 'violet',Y-X*.343)
            m.gem(q+Z*.114,.049,.344,'flux',Y-X*.343)
    elif m.key=='chaos_singularity_activation':
        for d in spokes(6,axis=face):
            m.gem(c+d*.123,.084,.583,'gold',d)
        m.orb(c,.14,'void')
        m.loop(c,.152,.03,'nova',face)
    elif m.key=='chaos_emp_activation':
        for s in SIDES:
            crescent(m,c,Z*s,.368,.063,'gold',-1.22,2.44)
        bolt(m,c,'prism')
    elif m.key=='cat_build':
        for i in range(-1,2):
            m.plate(c+p(.248*i,-abs(i)*.123,0),(.223,.735-abs(i)*.246,.284),'ceramic')
            m.plate(c+p(.248*i,.342-abs(i)*.246,0),(.249,.082,.326),'silver')
    elif m.key=='cat_tactic':
        bolt(m,c,'ember')
    elif m.key=='cat_regular':
        for s in SIDES:
            a = c+X*(s*.201)+Y*(s*.086)
            m.orb(a+Y*.139,.157,'silver')
            m.rod(a-Y*.244,a-Y*.027,.218,'ceramic',.113)
    elif m.key=='cat_elite':
        m.loop(c,.364,.044,'gold',face,4,6)
        m.gem(c,.164,.549,'ceramic',Y-Z*.243)
    elif m.key=='adjutant':
        m.plate(c,(.739,.557,.463),'ceramic',.253,bevel=.056)
        m.plate(c+Z*.21,(.634,.335,.147),'iron',.249,bevel=.036)
        for s in SIDES:
            m.orb(c+p(.138*s,0,.274),(.055,.086,.041),'prism')
            m.rod(c+X*(s*.324),c+X*(s*.422),.134,'brass')
        m.rod(c,c+Y*.428,.022,'steel')
        m.orb(c+Y*.424,.063,'lamp')
    else:
        raise KeyError(m.key)
