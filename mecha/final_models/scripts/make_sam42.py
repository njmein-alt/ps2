# blender -b -P sam.py -- <red|blue> <outdir> <width> <samples> <views...>   detailed missile truck; front = +X, left = +Y
import bpy,bmesh,math,sys,os
from mathutils import Vector as V, Matrix, Euler
col,out,W,SM,*VIEWS=sys.argv[sys.argv.index('--')+1:]; W=int(W); SM=int(SM)
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
lin=lambda h:[((int(h[i:i+2],16)/255+.055)/1.055)**2.4 if int(h[i:i+2],16)>10 else int(h[i:i+2],16)/255/12.92 for i in(0,2,4)]
R=col=='red'
C=dict(main='d01414' if R else '1a1ae0',dark='8a0808' if R else '0a0a8c',lite='f4701a' if R else '1a7cf5',band='1a22dc' if R else 'e01616',
 olive='5c5a30',odark='3a391e',bone='c9c8a6',grey='86876a',white='e9e9e4',steel='9b9da0',iron='4a4c50',black='17181a',rubber='26272a',yel='ffc80a',glass='1450c0' if R else '3fb0d8',lamp='fff3c0',tail='ff5a1a')
MT={}
import os as _p
NA=float(_p.environ.get('NA','.8')); NB=float(_p.environ.get('NB','.8'))
import os as _o
WR=float(_o.environ.get('WR','.03')); CS=float(_o.environ.get('CS','30')); SS=float(_o.environ.get('SS','60'))
EXP=VIEWS[0]=='export'; BAKE=VIEWS[0]=='bake'
def mat(k):
    if k in MT: return MT[k]
    m=bpy.data.materials.new(k); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']; c=lin(C[k])
    if EXP:
        b.inputs['Base Color'].default_value=c+[1]; b.inputs['Roughness'].default_value=.3 if k in('glass','lamp') else .65; b.inputs['Metallic'].default_value=0
        if k in('lamp','tail'): b.inputs['Emission Color'].default_value=c+[1]; b.inputs['Emission Strength'].default_value=.35
        MT[k]=m; return m
    ao=t.nodes.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value=.3 if BAKE else .12; ao.samples=16 if BAKE else 8
    rp=t.nodes.new('ShaderNodeValToRGB'); rp.color_ramp.elements[0].position=.3; rp.color_ramp.elements[1].position=.97 if BAKE else .85
    rp.color_ramp.elements[0].color=[x*(.12 if BAKE else .25) for x in c]+[1]; rp.color_ramp.elements[1].color=c+[1]
    # light worn edges: compare the rounded normal with the real one
    bv=t.nodes.new('ShaderNodeBevel'); bv.samples=4; bv.inputs['Radius'].default_value=.045 if BAKE else .018; g=t.nodes.new('ShaderNodeNewGeometry'); d=t.nodes.new('ShaderNodeVectorMath'); d.operation='DOT_PRODUCT'
    r2=t.nodes.new('ShaderNodeMapRange'); r2.inputs[1].default_value=.995; r2.inputs[2].default_value=.9 if BAKE else .93; r2.inputs[3].default_value=0; r2.inputs[4].default_value=((.15 if k in('black','rubber','glass','lamp','tail') else .58) if BAKE else .45)
    mx=t.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.inputs[7].default_value=[min(1,x*1.5+(.22 if BAKE else .12)) for x in c]+[1]
    L=t.links.new; L(ao.outputs['AO'],rp.inputs[0]); L(bv.outputs[0],d.inputs[0]); L(g.outputs['Normal'],d.inputs[1]); L(d.outputs['Value'],r2.inputs[0]); L(r2.outputs[0],mx.inputs[0]); L(rp.outputs[0],mx.inputs[6]); L(mx.outputs[2],b.inputs['Base Color'])
    if BAKE:
        # sharp wear: chipped paint along edges + thin scratch lines, bare metal colour
        dark=k in('black','rubber','glass','lamp','tail'); N=t.nodes.new
        def math(op,x,y=None,z=None):
            q=N('ShaderNodeMath'); q.operation=op
            for i,v in enumerate((x,y,z)):
                if v is None: continue
                if isinstance(v,(int,float)): q.inputs[i].default_value=v
                else: L(v,q.inputs[i])
            return q.outputs[0]
        def step(x,lo,hi):
            q=N('ShaderNodeMapRange'); L(x,q.inputs[0]); q.inputs[1].default_value=lo; q.inputs[2].default_value=hi; q.inputs[3].default_value=0; q.inputs[4].default_value=1; return q.outputs[0]
        def noise(sc_,det,rot=None,scl=None):
            q=N('ShaderNodeTexNoise'); q.inputs['Scale'].default_value=sc_; q.inputs['Detail'].default_value=det
            if rot: mp=N('ShaderNodeMapping'); mp.inputs['Rotation'].default_value=rot; mp.inputs['Scale'].default_value=scl; L(g.outputs['Position'],mp.inputs[0]); L(mp.outputs[0],q.inputs['Vector'])
            else: L(g.outputs['Position'],q.inputs['Vector'])
            return q.outputs[0]
        bv.inputs['Radius'].default_value=WR; r2.inputs[1].default_value=.998; r2.inputs[2].default_value=.93; r2.inputs[4].default_value=.62
        chip=step(math('ADD',r2.outputs[0],math('MULTIPLY',math('SUBTRACT',noise(CS,4),.5),1.3)),.5,.53)
        sc1=math('MULTIPLY',step(math('ABSOLUTE',math('SUBTRACT',noise(1,2,(.9,.5,.3),(SS,SS,SS/40)),.5)),.012,.008),step(noise(CS/9,2),.56,.6))
        sc2=math('MULTIPLY',step(math('ABSOLUTE',math('SUBTRACT',noise(1,2,(-.6,1.2,.8),(SS,SS/40,SS)),.47)),.012,.008),step(noise(CS/7,2,(1,2,3),(1,1,1)),.58,.62))
        w=math('MAXIMUM',chip,math('MULTIPLY',math('MAXIMUM',sc1,sc2),.85)); w=math('MULTIPLY',w,.25 if dark else 1)
        L(w,mx.inputs[0]); mx.inputs[7].default_value=[min(1,x*.35+.5) for x in c]+[1]
    b.inputs['Roughness'].default_value=.25 if k in('glass','lamp') else .62
    if k in('lamp','tail'): b.inputs['Emission Color'].default_value=c+[1]; b.inputs['Emission Strength'].default_value=.35
    MT[k]=m; return m
def obj(bm,k,M=None,bev=0):
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=bpy.data.meshes.new('m'); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new('o',me); sc.collection.objects.link(o); me.materials.append(mat(k))
    if M: o.matrix_world=M
    if bev: b=o.modifiers.new('b','BEVEL'); b.width=bev; b.segments=2; b.limit_method='ANGLE'
    return o
def box(x,y,z,k,bev=.02,rot=(0,0,0)):   # x=(a,b) ranges
    c=V(((x[0]+x[1])/2,(y[0]+y[1])/2,(z[0]+z[1])/2)); s=(abs(x[1]-x[0]),abs(y[1]-y[0]),abs(z[1]-z[0])); bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1,matrix=Matrix.Diagonal((*s,1)))
    return obj(bm,k,Matrix.Translation(c)@Euler(rot).to_matrix().to_4x4(),min(bev,min(s)*.4))
def cyl(p,q,r,k,r2=None,n=32,bev=0):
    p,q=V(p),V(q); d=q-p; bm=bmesh.new(); bmesh.ops.create_cone(bm,cap_ends=True,segments=n,radius1=r,radius2=r if r2 is None else r2,depth=d.length)
    o=obj(bm,k,Matrix.Translation((p+q)/2)@d.to_track_quat('Z','Y').to_matrix().to_4x4(),bev)
    for f in o.data.polygons: f.use_smooth=len(f.vertices)==4
    return o
def prism(P,y0,y1,k,bev=.03):   # P: (x,z) outline pushed from y0 to y1
    bm=bmesh.new(); a=[bm.verts.new((x,y0,z)) for x,z in P]; b=[bm.verts.new((x,y1,z)) for x,z in P]; n=len(P)
    bm.faces.new(a); bm.faces.new(b[::-1])
    for i in range(n): bm.faces.new((a[i],a[(i+1)%n],b[(i+1)%n],b[i]))
    return obj(bm,k,None,bev)
def bolt(p,n,r=.026,k='steel'): p,n=V(p),V(n); cyl(p-n*.01,p+n*.022,r,k,r*.75,10)
def plate(x,y,z,k,ax,b=.026,bk='steel'):   # armour plate with a bolt in each corner of the face looking along ax
    box(x,y,z,k,.018); A='xyz'.index(ax[1]); s=1 if ax[0]=='+' else -1; R_=[sorted(x),sorted(y),sorted(z)]; U=[i for i in range(3) if i!=A]
    if not b: return
    for i in(0,1):
        for j in(0,1):
            p=[0,0,0]; p[A]=R_[A][1 if s>0 else 0]
            for u,e in zip(U,(i,j)): p[u]=R_[u][e]+(-.055 if e else .055)
            n=[0,0,0]; n[A]=s; bolt(p,n,b,bk)
# ---------- tracks
prof=[(2.28,.62),(2.2,.8),(2.0,.88),(-2.0,.88),(-2.2,.8),(-2.28,.62),(-2.2,.4),(-1.85,.1),(-1.7,.06),(1.7,.06),(1.85,.1),(2.2,.4)]
def walk(P,step):
    P=[V((x,0,z)) for x,z in P]; T=[(P[i],P[(i+1)%len(P)]) for i in range(len(P))]; L=sum((b-a).length for a,b in T); n=round(L/step); r=[]
    for i in range(n):
        s=L*i/n
        for a,b in T:
            l=(b-a).length
            if s<=l: r.append((a+(b-a)*s/l,b-a)); break
            s-=l
    return r
for s in(1,-1):
    Y=lambda a,b:(a*s,b*s)
    prism([(x*.965,.47+(z-.47)*.86) for x,z in prof],1.5*s,1.96*s,'black',.02)
    for p,d in walk(prof,.155):
        a=math.atan2(-d.z,d.x); o=box((p.x-.058,p.x+.058),Y(1.46,2.02),(p.z-.04,p.z+.04),'iron',.012,(0,a,0)); o=box((p.x-.02,p.x+.02),Y(1.46,2.02),(p.z-.062,p.z+.062),'rubber',.01,(0,a,0))
    for i in range(6):
        x=-1.5+i*.6; c=lambda a:(x,a*s,.37)
        cyl(c(1.9),c(2.0),.27,'rubber',bev=.02); cyl(c(1.98),c(2.02),.2,'olive',bev=.015); cyl(c(2.0),c(2.05),.085,'steel',bev=.015)
        for k in range(6): an=k*math.pi/3; bolt((x+.14*math.cos(an),2.02*s,.37+.14*math.sin(an)),(0,s,0),.018)
    for x in(2.0,-2.0): cyl((x,1.9*s,.58),(x,2.03*s,.58),.2,'iron',bev=.02); cyl((x,2.0*s,.58),(x,2.06*s,.58),.1,'olive',bev=.015)
    # skirt over the track
    box((-1.5,1.45),Y(1.35,2.0),(.9,1.06),'main',.03); box((-1.45,1.4),Y(1.82,2.03),(1.0,1.12),'lite',.03)
    for a,b in((-1.42,-.95),(-.9,-.5),(.5,.9),(.95,1.38)): plate((a,b),Y(1.98,2.04),(.74,1.0),'main','+y' if s>0 else '-y',.022)
    # walkway beside the missile: plates, vents, grab rails
    for a,b,k in((-1.36,-.98,'dark'),(-.94,-.5,'main'),(.48,.9,'main'),(.94,1.34,'dark')): plate((a,b),Y(1.42,1.78),(1.05,1.1),k,'+z',.02)
    for a in(-.82,.6):
        for k in range(4): box((a+k*.065,a+.035+k*.065),Y(1.5,1.7),(1.09,1.125),'black',.005)
    for a in(-1.17,1.14): cyl((a-.12,1.6*s,1.17),(a+.12,1.6*s,1.17),.022,'steel',n=12); cyl((a-.12,1.6*s,1.08),(a-.12,1.6*s,1.18),.022,'steel',n=12); cyl((a+.12,1.6*s,1.08),(a+.12,1.6*s,1.18),.022,'steel',n=12)
    plate((-.42,.4),Y(1.42,1.72),(1.05,1.13),'grey','+z',.022)
    # yellow and olive side boxes
    plate((.03,.4),Y(1.75,2.12),(.8,1.2),'yel','+y' if s>0 else '-y'); plate((-.42,-.02),Y(1.75,2.12),(.8,1.17),'olive','+y' if s>0 else '-y')
    for k in range(4): box((.1,.33),Y(2.1,2.135),(.89+k*.06,.915+k*.06),'black',.004)
    for a in(-.31,-.13): box((a-.02,a+.02),Y(2.1,2.16),(.9,1.08),'steel',.01)
    # armoured corners, front and rear
    for e in(1,-1):
        P=[(1.4,.86),(2.3,.86),(2.38,1.0),(2.2,1.24),(1.55,1.3),(1.4,1.2)]; P=[(x*e,z) for x,z in P]
        prism(P,.8*s,2.02*s,'main',.04); prism([(1.5*e,1.2),(2.12*e,1.2),(2.14*e,1.29),(1.6*e,1.34),(1.5*e,1.28)],1.62*s,2.06*s,'lite',.03)
        plate((1.52*e,1.98*e),Y(2.0,2.06),(.92,1.15),'main','+y' if s>0 else '-y'); box((1.46*e,1.5*e),Y(1.4,1.62),(1.2,1.36),'steel',.01)
        for k in range(3): box((1.7*e+k*.11*e,1.75*e+k*.11*e),Y(1.36,1.58),(1.2,1.315-k*.012),'black',.005)
        box((2.2*e,2.4*e),Y(1.5,1.94),(.92,1.18),'yel' if e>0 else 'dark',.03)
        if e>0:
            for y in(1.62,1.82): cyl((2.36,y*s,1.05),(2.42,y*s,1.05),.085,'steel',bev=.01); cyl((2.4,y*s,1.05),(2.435,y*s,1.05),.062,'lamp')
        else:
            box((-2.43,-2.36),Y(1.56,1.72),(.98,1.12),'tail',.015); box((-2.43,-2.36),Y(1.75,1.89),(.98,1.12),'yel',.015)
        plate((1.46*e,1.64*e),Y(.86,1.3),(1.2,1.325),'lite','+z',.018); box((2.27*e,2.36*e),Y(.9,1.36),(.92,1.04),'dark',.015)
        for y in(.95,1.3): bolt((2.3*e,y*s,1.12),(.75*e,0,.65),.03)
    # ---------- missile
    y=1.08*s; z=1.56; r=.265; A=lambda x:(x,y,z)
    box((-1.75,1.35),Y(.83,1.33),(1.0,1.2),'olive',.03)
    for x in(-1.35,-.75,.6,1.15): box((x-.03,x+.03),Y(1.31,1.36),(1.02,1.2),'odark',.01); bolt((x+.15,1.33*s,1.1),(0,s,0),.024)
    cyl(A(-1.75),A(1.45),r,'bone',n=48); cyl(A(1.45),A(1.85),r,'bone',r*.62,48); cyl(A(1.85),A(2.2),r*.62,'black',.02,48); cyl(A(1.43),A(1.47),r+.008,'iron',n=48); cyl(A(1.83),A(1.87),r*.62+.01,'steel',n=48)
    cyl(A(1.0),A(1.28),r+.008,'band',n=48); cyl(A(-1.05),A(-.85),r+.008,'grey',n=48)
    for x in(.97,1.31,.55,-.4,-1.1,-.8,-1.5): cyl(A(x-.008),A(x+.008),r+.011,'iron',n=48)
    cyl(A(-1.9),A(-1.75),r*.72,'iron',r,48); cyl(A(-2.12),A(-1.88),r*.8,'black',r*.6,48); cyl(A(-2.135),A(-2.11),r*.62,'iron',n=48)
    for k in range(4):
        a=math.pi/4+k*math.pi/2; u=V((0,math.cos(a),math.sin(a))); c=V(A(-1.55))+u*(r+.085); bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1,matrix=Matrix.Diagonal((.38,.2,.035,1))); obj(bm,'band' if k<2 else 'grey',Matrix.Translation(c)@Matrix.Rotation(a,4,'X'),.01)
    for x in(-.05,-1.28):     # clamps holding the missile
        cyl(A(x-.14),A(x+.14),r+.035,'main',n=48,bev=.02); box((x-.15,x+.15),Y(.76,1.4),(1.16,1.42),'main',.025)
        for d in(-.09,.09): bolt((x+d,1.39*s,1.34),(0,s,0)); bolt((x+d,y,z+r+.032),(0,0,1),.024)
        box((x-.05,x+.05),Y(1.0,1.16),(z+r,z+r+.07),'steel',.012)
    for x in(.15,.35,.75): box((x,x+.1),(y-.05,y+.05),(z+r-.01,z+r+.012),'grey',.004)
    cyl((-.5,.8*s,1.15),(.8,.8*s,1.15),.035,'iron',n=12)
# ---------- hull
box((-2.3,2.3),(-1.45,1.45),(.35,.95),'olive',.05); box((-2.2,1.3),(-.85,.85),(.9,1.1),'dark',.03)
# nose
plate((2.28,2.36),(-.75,.75),(.62,.92),'olive','+x'); plate((2.28,2.35),(-1.4,-.82),(.45,.84),'olive','+x'); plate((2.28,2.35),(.82,1.4),(.45,.84),'olive','+x')
plate((2.34,2.42),(-.26,.26),(.66,.86),'yel','+x'); box((2.26,2.38),(-.72,.72),(.38,.58),'black',.02)
for k in range(11): box((2.34,2.42),(-.65+k*.13-.02,-.65+k*.13+.02),(.39,.57),'iron',.008)
for y in(-1.1,1.1): box((2.33,2.42),(y-.12,y+.12),(.5,.74),'steel',.02); cyl((2.46,y-.09,.6),(2.46,y+.09,.6),.045,'iron',n=16); bolt((2.41,y-.08,.7),(1,0,0)); bolt((2.41,y+.08,.7),(1,0,0))
# cab
prism([(2.32,.9),(2.3,1.18),(1.98,1.3),(1.66,1.82),(.95,1.86),(.86,1.75),(.86,.9)],-.62,.62,'main',.05)
def slope(p,q,y0,y1,t,k,bev=.015):  # plate lying on the line p-q of the cab outline
    p,q=V((p[0],0,p[1])),V((q[0],0,q[1])); d=(q-p).normalized(); n=V((d.z,0,-d.x)); n=n if n.z>0 else -n; prism([((p+n*a)[0],(p+n*a)[2]) for a in(-.02,t)]+[((q+n*a)[0],(q+n*a)[2]) for a in(t,-.02)],y0,y1,k,bev); return p,q,n
p,q,n=slope((1.94,1.365),(1.70,1.755),-.54,.54,.012,'black'); slope((1.925,1.39),(1.715,1.73),-.5,-.03,.026,'glass'); slope((1.925,1.39),(1.715,1.73),.03,.5,.026,'glass')
slope((2.26,1.195),(2.02,1.285),-.5,-.2,.03,'lite'); slope((2.26,1.195),(2.02,1.285),.2,.5,.03,'lite')
for k in range(4): slope((2.25-k*.06,1.2+k*.0225),(2.22-k*.06,1.211+k*.0225),-.14,.14,.03,'black',.004)
for y in(-.36,.36): plate((2.29,2.35),(y-.16,y+.16),(.97,1.13),'yel','+x',0); cyl((2.33,y-.06,1.05),(2.37,y-.06,1.05),.05,'lamp'); cyl((2.33,y+.07,1.05),(2.37,y+.07,1.05),.05,'lamp')
for k in range(3): box((2.29,2.34),(-.15,.15),(.97+k*.06,1.0+k*.06),'black',.005)
for s in(1,-1):
    box((1.12,1.6),(.6*s,.645*s),(1.42,1.7),'black',.02); box((1.16,1.56),(.6*s,.655*s),(1.46,1.66),'glass',.02); plate((1.0,1.62),(.6*s,.64*s),(1.1,1.38),'main','+y' if s>0 else '-y',.02); box((1.1,1.24),(.63*s,.675*s),(1.28,1.32),'steel',.01)
    box((1.68,1.75),(.62*s,.76*s),(1.5,1.54),'iron',.01); box((1.7,1.76),(.72*s,.84*s),(1.42,1.64),'main',.02)
# cab roof: pale hatch with dark sight
plate((1.2,1.58),(-.52,-.1),(1.83,1.885),'lite','+z',.02); plate((1.2,1.58),(.1,.52),(1.83,1.885),'lite','+z',.02)
cyl((1.0,.12,1.84),(1.0,.12,1.95),.21,'bone',bev=.02); cyl((1.0,.12,1.94),(1.0,.12,1.99),.15,'grey',bev=.015); cyl((1.0,.12,1.98),(1.0,.12,2.02),.05,'steel',bev=.01)
for k in range(8): a=k*math.pi/4; bolt((1.0+.18*math.cos(a),.12+.18*math.sin(a),1.95),(0,0,1),.018)
box((.9,1.12),(-.46,-.2),(1.84,2.0),'black',.025); cyl((1.1,-.33,1.93),(1.15,-.33,1.93),.055,'glass')
# centre block
box((-.42,.72),(-.46,.46),(1.08,1.5),'main',.05); box((-.32,.62),(-.36,.36),(1.46,1.6),'main',.04); plate((.18,.58),(-.32,.32),(1.58,1.63),'lite','+z'); plate((-.28,.12),(.02,.32),(1.58,1.63),'main','+z',.02); box((-.28,.12),(-.32,-.02),(1.58,1.61),'black',.01)
for k in range(5): box((-.25+k*.075,-.21+k*.075),(-.31,-.03),(1.6,1.635),'iron',.006)
for s in(1,-1):
    box((.0,.3),(.44*s,.7*s),(1.08,1.4),'white',.025); bolt((.07,.62*s,1.4),(0,0,1)); bolt((.23,.62*s,1.4),(0,0,1)); box((-.34,-.08),(.44*s,.66*s),(1.08,1.26),'grey',.02); box((.42,.66),(.45*s,.62*s),(1.08,1.3),'odark',.02)
# black grille frame, fans, rear deck
box((-.98,-.48),(-.6,.6),(1.08,1.34),'black',.03); box((-.9,-.56),(-.52,.52),(1.32,1.36),'iron',.01)
for k in range(9): box((-.88,-.58),(-.48+k*.12-.022,-.48+k*.12+.022),(1.35,1.385),'black',.006)
plate((-1.62,-1.04),(-.62,.62),(1.08,1.2),'main','+z')
for y in(-.28,.28):
    c=lambda z:(-1.33,y,z); cyl(c(1.18),c(1.25),.23,'steel',bev=.015); cyl(c(1.22),c(1.256),.19,'black')
    for k in range(6): a=k*math.pi/3; box((-1.33+.1*math.cos(a)-.085,-1.33+.1*math.cos(a)+.085),(y+.1*math.sin(a)-.022,y+.1*math.sin(a)+.022),(1.25,1.265),'iron',.004,(0,0,a))
    cyl(c(1.25),c(1.285),.055,'yel',bev=.01)
box((-2.24,-1.7),(-.2,.22),(1.08,1.42),'olive',.035); plate((-2.02,-1.74),(-.12,.14),(1.41,1.46),'yel','+z',.02)
for y in(-.09,.11): cyl((-2.2,y,1.27),(-2.52,y,1.27),.085,'iron',bev=.01); cyl((-2.515,y,1.27),(-2.53,y,1.27),.062,'black')
box((-2.18,-1.74),(.3,.62),(1.08,1.3),'white',.025); box((-2.18,-1.74),(-.64,-.3),(1.08,1.26),'grey',.025); box((-1.98,-1.94),(.29,.63),(1.09,1.315),'steel',.006); box((-1.98,-1.94),(-.65,-.29),(1.09,1.275),'steel',.006)
# tail
plate((-2.36,-2.28),(-.5,.5),(.45,.92),'olive','-x'); plate((-2.42,-2.34),(-.22,.22),(.62,.84),'yel','-x'); box((-2.37,-2.28),(-.95,-.56),(.5,.88),'black',.02); box((-2.37,-2.28),(.56,.95),(.5,.88),'black',.02)
for s in(1,-1):
    for k in range(5): box((-2.41,-2.34),(.58*s,.93*s),(.53+k*.07,.565+k*.07),'iron',.006)
    plate((-2.36,-2.28),(1.0*s,1.42*s),(.45,.84),'olive','-x'); box((-2.43,-2.34),(1.1*s,1.32*s),(.5,.74),'steel',.02); cyl((-2.47,1.12*s,.6),(-2.47,1.3*s,.6),.045,'iron',n=16); box((-2.36,-2.29),(.3*s,.75*s),(.95,1.07),'main',.02)
if EXP or BAKE:
    assert not os.path.exists(out),'exists'
    bpy.context.view_layer.update(); ms=[o for o in sc.objects if o.type=='MESH']
    for o in ms: o.select_set(True)
    bpy.context.view_layer.objects.active=ms[0]; bpy.ops.object.convert(target='MESH'); bpy.ops.object.join(); o=bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    # narrower truck: squeeze the cab and the outer walkways/tracks, keep the missile cradles (|y| .8-1.36) so the missiles stay round
    def ny(y):
        t=abs(y); q=NA*min(t,.8)+max(0,min(t,1.36)-.8)+NB*max(0,t-1.36); return q if y>=0 else -q
    for v in o.data.vertices: v.co.y=ny(v.co.y)
    if BAKE:
        me=o.data; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.0015); bpy.ops.object.mode_set(mode='OBJECT'); print('UV done',flush=True)
        img=bpy.data.images.new('bake',W,W)
        for m in me.materials: n=m.node_tree.nodes.new('ShaderNodeTexImage'); n.image=img; m.node_tree.nodes.active=n
        sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=SM; sc.cycles.use_denoising=False; sc.render.bake.margin=6
        bpy.ops.object.bake(type='DIFFUSE',pass_filter={'COLOR'}); img.filepath_raw=out[:-4]+'_bake.png'; img.file_format='PNG'; img.save(); print('BAKED',flush=True)
        m=bpy.data.materials.new('sam42'); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']; n=t.nodes.new('ShaderNodeTexImage'); n.image=img; t.links.new(n.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=.65; b.inputs['Metallic'].default_value=0
        me.materials.clear(); me.materials.append(m)
        for p in me.polygons: p.material_index=0
    k=.98/max(o.dimensions); o.scale=(k,k,k); bpy.ops.object.transform_apply(scale=True)
    lo=[min(v.co[i] for v in o.data.vertices) for i in range(3)]; hi=[max(v.co[i] for v in o.data.vertices) for i in range(3)]
    for v in o.data.vertices: v.co.x-=(lo[0]+hi[0])/2; v.co.y-=(lo[1]+hi[1])/2; v.co.z-=lo[2]
    o.name=o.data.name='sam42'; me=o.data; me.calc_loop_triangles()
    bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',use_selection=True,export_apply=True,export_image_format='JPEG',export_image_quality=92)
    print('EXPORT',out,'triangles',len(me.loop_triangles),'materials',len(me.materials),'dims',[round(x,3) for x in o.dimensions],flush=True); sys.exit(0)
# ---------- light and camera
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(1,1,1,1); w.node_tree.nodes['Background'].inputs[1].default_value=.5
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=5.6
for e,d,a in((1.75,(-.5,-.45,-1),20),(.6,(.8,.2,-.7),40)):   # lights travel with the camera, so every view is lit the same
    l=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN')); sc.collection.objects.link(l); l.data.energy=e; l.data.angle=math.radians(a); l.parent=cam; l.rotation_euler=V(d).to_track_quat('-Z','Y').to_euler()
r=sc.render; r.engine='CYCLES'; sc.cycles.samples=SM; sc.cycles.use_denoising=True; sc.cycles.device='CPU'; r.use_persistent_data=True
r.film_transparent=True; r.resolution_x=W; r.resolution_y=W*3//4; sc.view_settings.view_transform='Standard'; r.image_settings.color_mode='RGBA'
D={'front':(1,0,25),'rear':(-1,0,25),'left':(0,1,25),'right':(0,-1,25),'top':(0,0,90),'tq':(1,.8,35)}
os.makedirs(out,exist_ok=True)
for v in VIEWS:
    x,y,p=D[v]; a=math.radians(p); d=V((x,y,0)).normalized()*math.cos(a)+V((0,0,math.sin(a))); cam.location=V((0,0,1.05))+d*12
    cam.rotation_euler=(0,0,-math.pi/2) if v=='top' else (-d).to_track_quat('-Z','Y').to_euler(); r.resolution_y=W if v=='top' else W*3//4
    r.filepath=f'{out}/{v}.png'; bpy.ops.render.render(write_still=True); print('VIEW',v,flush=True)
