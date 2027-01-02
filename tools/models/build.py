"""Builds the American colour light signal set. Usage: python build.py OUTDIR
Metres. Blender -Y is the lit face (Unity +Z). Z=0 is top of rail."""
import bpy, bmesh, sys, os, json, math
from math import pi, sin, cos
from mathutils import Vector, Matrix, geometry
OUT=os.path.abspath(sys.argv[1]); TEX=OUT+'/Textures'
IN=.0254
# ---- sizes to tweak ----------------------------------------------------
HI=dict(lens=8.375*IN/2, pitch=11*IN, w=11*IN, d=8*IN, bg=12*IN, hood=14*IN, lens_scale=.784)      # high head
DW=dict(lens=6.375*IN/2, pitch=10*IN, w=9*IN,  d=8*IN, bg=0,     hood=6.5*IN, lens_scale=.7)     # dwarf unit 10x9x8 in
MAST_R=5.563*IN/2                 # 5 in pipe
MAST_RAISE=.3                     # every mast is this much taller, from in game feedback, as Rendering/Styles.cs has it
HEAD_Z=[15*.3048-.2+MAST_RAISE, 10*.3048-.2+MAST_RAISE] # one head: centre 15 ft over rail. Several: lowest 10 ft. Both 20 cm shorter from in game feedback
HEAD_STEP=5*.3048                 # spacing of head centres on one mast
MARKER_DROP=.95                   # marker mount under the lowest head centre
MAST_OVER=.75                     # mast above the top head centre, so the pointed cap shows
SEMA_Z=7.6+MAST_RAISE             # upper semaphore arm pivot
SEMA_STEP=2.0                     # between the two arm pivots
FOUND_TOP,FOUND_BOT=0,-2.0        # 2 m, entirely below the origin, for unknown terrain
# ------------------------------------------------------------------------
BLACK,STEEL,CONC=0,1,2
SEG={0:24,1:12,2:6}
COL=dict(G=('Green',(.0,.55,.28)),Y=('Yellow',(.75,.38,.0)),R=('Red',(.6,.01,.01)),L=('Lunar',(.55,.65,.8)),B=('Blue',(.02,.05,.6)),P=('Violet',(.22,.02,.5)),C=('Clear',(.09,.11,.13)))
LIT=dict(G=(.0,1,.42),Y=(1,.40,.0),R=(1,.03,.02),L=(.75,.88,1),B=(.03,.12,1),P=(.3,.02,1))

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    global MATS; MATS=[tex_mat(n) for n in('SignalBlack','SignalSteel','SignalConcrete')]
def img(n,cs):
    i=bpy.data.images.load(f'{TEX}/{n}.png',check_existing=True); i.colorspace_settings.name=cs; return i
def tex_mat(n):
    m=bpy.data.materials.new(n); m.use_nodes=True; t=m.node_tree; b=next(x for x in t.nodes if x.type=='BSDF_PRINCIPLED')
    def T(s,cs): x=t.nodes.new('ShaderNodeTexImage'); x.image=img(f'{n}_{s}',cs); return x
    t.links.new(T('Albedo','sRGB').outputs[0],b.inputs['Base Color'])
    nm=t.nodes.new('ShaderNodeNormalMap'); t.links.new(T('Normal','Non-Color').outputs[0],nm.inputs['Color']); t.links.new(nm.outputs[0],b.inputs['Normal'])
    if n!='SignalLens':
        ms=T('MetallicSmoothness','Non-Color'); iv=t.nodes.new('ShaderNodeMath'); iv.operation='SUBTRACT'; iv.inputs[0].default_value=1
        t.links.new(ms.outputs[1],iv.inputs[1]); t.links.new(iv.outputs[0],b.inputs['Roughness']); t.links.new(ms.outputs[0],b.inputs['Metallic'])
    return m
def lens_mat(c):
    n='SignalLens_'+COL[c][0]; m=bpy.data.materials.get(n)
    if not m:
        m=bpy.data.materials.new(n); m.use_nodes=True; b=next(x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED')
        b.inputs['Base Color'].default_value=(*[v*.35 for v in COL[c][1]],1); b.inputs['Roughness'].default_value=.12
    return m

class Part:
    """Collects geometry for one mesh object."""
    def __init__(s,q=0): s.bm=bmesh.new(); s.q=q; s.seg=SEG[q]
    def quad(s,vs,mat):
        f=s.bm.faces.new(vs); f.material_index=mat; return f
    def loft(s,rings,mat,caps=(True,True),closed=True):
        R=[[s.bm.verts.new(p) for p in r] for r in rings]; n=len(R[0])
        for a,b in zip(R,R[1:]):
            for i in range(n if closed else n-1): s.quad([a[i],a[(i+1)%n],b[(i+1)%n],b[i]],mat)
        if caps[0]: s.quad(R[0][::-1],mat)
        if caps[1]: s.quad(R[-1],mat)
    def cyl(s,a,b,r,mat,r2=None,seg=None,caps=(True,True)):
        a,b=Vector(a),Vector(b); q=(b-a).to_track_quat('Z','Y'); n=seg or s.seg; r2=r if r2 is None else r2
        s.loft([[c+q@Vector((rr*cos(2*pi*i/n),rr*sin(2*pi*i/n),0)) for i in range(n)] for c,rr in((a,r),(b,r2))],mat,caps)
    def tube(s,pts,r,mat,seg=8):
        pts=[Vector(p) for p in pts]; rings=[]
        for i,p in enumerate(pts):
            d=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized(); u=Vector((1,0,0)); v=d.cross(u).normalized()
            rings.append([p+u*r*cos(2*pi*k/seg)+v*r*sin(2*pi*k/seg) for k in range(seg)])
        s.loft(rings,mat)
    def box(s,x0,x1,y0,y1,z0,z1,mat,bev=0):
        if s.q or not bev: bev=0
        g=bmesh.ops.create_cube(s.bm,size=1,matrix=Matrix.LocRotScale(((x0+x1)/2,(y0+y1)/2,(z0+z1)/2),None,(x1-x0,y1-y0,z1-z0)))
        fs={f for v in g['verts'] for f in v.link_faces}
        for f in fs: f.material_index=mat
        if bev:
            r=bmesh.ops.bevel(s.bm,geom=list({e for f in fs for e in f.edges}),offset=bev,segments=1,affect='EDGES',profile=.5)
            for f in r['faces']: f.material_index=mat
    def finish(s,name,mats=None):
        bm=s.bm; bmesh.ops.recalc_face_normals(bm,faces=[f for f in bm.faces if not f.tag])
        uv=bm.loops.layers.uv.new('UVMap')
        for f in bm.faces:
            f.smooth=True; n=f.normal; k=max(range(3),key=lambda i:abs(n[i]))
            for l in f.loops:
                p=l.vert.co; l[uv].uv=((p.y,p.z),(p.x,p.z),(p.x,p.y))[k]
        me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        for m in (mats or MATS): me.materials.append(m)
        me.set_sharp_from_angle(angle=math.radians(40))
        o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o)
        return o

TUNNEL=False                 # export.py sets it for the models of tunnel masts
TUNNEL_HOOD=.035

def hood(p,cx,yf,cz,r,L):
    """Cutaway visor: long at the top, short at the bottom, open underneath. Closed thin shell. In a tunnel there is no
    rain or sun to keep out, so there every lamp has the same very short one."""
    if TUNNEL: L=TUNNEL_HOOD
    n={0:20,1:10,2:6}[p.q]; a0=math.radians(-55); a1=pi-a0; t=.004
    def ln(a): return L*(.42+.58*(sin(a)-sin(a0))/(1-sin(a0)))
    secs=[]
    for i in range(n+1):
        a=a0+(a1-a0)*i/n; c,s_=cos(a),sin(a)
        secs.append([(cx+R*c,y,cz+R*s_) for R,y in((r,yf),(r,yf-ln(a)),(r-t,yf-ln(a)),(r-t,yf))])
    p.loft(secs,BLACK)

def shared_hood(p,yf,zs,r,bg):
    """One visor over all chambers of a high head: deep at the top, shallow and wider at the bottom, open below."""
    n=len(zs); m={0:12,1:6,2:3}[p.q]; t=.004
    wt,wb=r+.035,r+.070                              # half width at top lens / at bottom edge
    zt,zb=zs[0],zs[-1]-r-.03
    Lt,Lb=(.32,.37,.44,.48)[n-1],.15
    def depth(z): return Lb+(Lt-Lb)*(z-zb)/(zt+wt-zb)
    def path(d):                                      # (x,z), d = wall offset inwards
        arc=[((wt-d)*cos(pi*i/m),zt+(wt-d)*sin(pi*i/m)) for i in range(m+1)]
        return [(wb-d,zb)]+arc+[(-wb+d,zb)]
    p.loft([[(x,yf,z),(x,yf-depth(Z),Z),(xi,yf-depth(Z),zi),(xi,yf,zi)] for (x,z),(xi,zi),Z in
            ((o,i,o[1]) for o,i in zip(path(0),path(t)))],BLACK)
    if p.q==0:                                        # side braces to the background plate
        z=zb+(zt-zb)*.35; x=wb+(wt-wb)*(z-zb)/(zt-zb)
        for k in(-1,1): p.cyl((k*(x-.002),yf-depth(z)*.55,z),(k*(bg-.03),yf,z-.02),.006,BLACK,seg=6)

def head(p,lenses,z,S,cols,tag,y_back):
    """One head of len(cols) chambers centred at height z. Lens list gets (name, colour, centre, radius)."""
    n=len(cols); P=S['pitch']; top=z+(n-1)*P/2; yf=y_back-S['d']; w=S['w']/2; H=n*P/2
    back=y_back if S['bg'] else y_back-.02       # mast heads reach the mast brackets
    if p.q==0:
        for i in range(n):
            c=top-i*P; p.box(-w,w,yf,back,c-P/2,c+P/2,BLACK,.010)   # flush: no gap between chambers
        for i in range(n):
            c=top-i*P
            for x in(-w+.025,w-.025):
                for dz in(-P/2+.03,P/2-.03): screw(p,(x,back,c+dz),(0,1,0))
        # The whole front (lenses, and the background plate where there is one) swings open: hinges and latch sit behind it.
        reach=(n-1)*P/2 if n>1 else .07
        for sz in(-reach,reach): p.cyl((w+.006,yf+.012,z+sz-.03),(w+.006,yf+.012,z+sz+.03),.012,STEEL,seg=8)
        p.box(-w-.012,-w+.002,yf,yf+.03,z-.025,z+.025,STEEL)                           # latch
    else: p.box(-w,w,yf,y_back,z-H,z+H,BLACK)
    if S['bg']:                                    # background plate, rounded ends, folded rim
        R=S['bg']; m={0:16,1:8,2:4}[p.q]; hs=(n-1)*P/2
        def outline(r,y): return [(r*cos(pi*i/m),y,z+hs+r*sin(pi*i/m)) for i in range(m+1)]+[(r*cos(pi+pi*i/m),y,z-hs+r*sin(pi+pi*i/m)) for i in range(m+1)]
        if p.q==0: p.loft([outline(R-.012,yf-.001),outline(R,yf-.001),outline(R,yf-.012),outline(R-.006,yf-.012),outline(R-.006,yf-.005)],BLACK)
        else: p.loft([outline(R,yf-.001),outline(R,yf-.008)],BLACK)
        yf-=.006
    elif p.q==0:                                   # dwarf: the front is bare, screw its corners
        for i in range(n):
            c=top-i*P
            for x in(-w+.018,w-.018):
                for dz in(-P/2+.022,P/2-.022): screw(p,(x,yf,c+dz),(0,-1,0),.006)
    for i,cc in enumerate(cols):
        c=top-i*P; r=S['lens']*S['lens_scale']    # lens and bezel only; hoods and backgrounds keep their size
        if p.q<2: p.cyl((0,yf+.002,c),(0,yf-.018,c),r+.018*S['lens_scale'],BLACK,r2=r+.012*S['lens_scale'])   # bezel
        if not S['bg']: hood(p,0,yf,c,S['lens']+.022,S['hood'] if n==1 else .20+(.07-.20)*i/(n-1))
        lenses.append((f'{tag}_{COL[cc][0]}',cc,(0,yf-.019,c),r))
    if S['bg']: shared_hood(p,yf,[top-i*P for i in range(n)],S['lens'],S['bg'])

def lens(name,cc,c,r):
    bm=bmesh.new(); n=24; rings=[]
    for k,f in enumerate((1,.8,.5)):
        rings.append([bm.verts.new((r*f*cos(2*pi*i/n),-.022*(1-f*f),r*f*sin(2*pi*i/n))) for i in range(n)])
    tip=bm.verts.new((0,-.022,0))
    for a,b in zip(rings,rings[1:]):
        for i in range(n): bm.faces.new([a[i],a[(i+1)%n],b[(i+1)%n],b[i]])
    for i in range(n): bm.faces.new([rings[-1][i],rings[-1][(i+1)%n],tip])
    uv=bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        f.smooth=True
        if f.normal.length==0: f.normal_update()
        for l in f.loops: p=l.vert.co; l[uv].uv=(.5+p.x/r/2,.5+p.z/r/2)
    bm.normal_update()
    if sum(f.normal.y for f in bm.faces)>0: bmesh.ops.reverse_faces(bm,faces=bm.faces)
    me=bpy.data.meshes.new('Lens_'+name); bm.to_mesh(me); bm.free(); me.materials.append(lens_mat(cc))
    o=bpy.data.objects.new('Lens_'+name,me); o.location=c; bpy.context.collection.objects.link(o)
    e=bpy.data.objects.new('Glare_'+name,None); e.empty_display_size=.05; e.location=(c[0],c[1]-.05,c[2]); bpy.context.collection.objects.link(e)

def ladder(p,z0,z1,y):
    w=.2
    for x in(-w,w): p.box(x-.006,x+.006,y-.022,y+.022,z0,z1,STEEL)
    k=int((z1-z0-.15)/.3048)
    for i in range(k+1):
        z=z0+.2+i*.3048
        if z<z1-.03: p.cyl((-w,y,z),(w,y,z),.0095,STEEL,seg=6 if p.q==0 else 4,caps=(False,False))
    b=max(2,round((z1-z0)/1.8)+1)
    for i in range(b):                               # standoffs clamped on the mast
        z=z0+.35+(z1-z0-.6)*i/(b-1)
        for x in(-1,1): p.box(x*w-.005,x*w+.005,.0,y,z-.02,z+.02,STEEL)
        p.box(-w,w,-.004+MAST_R*.7,MAST_R*.7+.004,z-.02,z+.02,STEEL)
        p.cyl((0,0,z-.03),(0,0,z+.03),MAST_R+.008,STEEL,seg=max(8,p.seg//2))

def screw(p,pos,axis,r=.007,h=.005,mat=STEEL):
    """Hex head on a washer, sitting on the surface at pos and pointing along axis. Full detail only."""
    if p.q: return
    a,d=Vector(pos),Vector(axis).normalized()
    p.cyl(a-d*.001,a+d*h*.35,r*1.45,mat,seg=8)
    p.cyl(a+d*h*.35,a+d*h*1.35,r,mat,seg=6)

def anchors(q,x,z):
    """Foundation bolts, a separate object with its own darker rusty material so that they stand out."""
    if q: return
    p=Part(q)
    for sx in(-x,x):
        for sy in(-x,x):
            screw(p,(sx,sy,z),(0,0,1),.022,.018,0); p.cyl((sx,sy,z+.02),(sx,sy,z+.055),.012,0,seg=8)
    p.finish(f'Anchors_LOD{q}',[tex_mat('SignalBolt')])

def foundation(p,half):
    p.box(-half,half,-half,half,FOUND_BOT,FOUND_TOP,CONC,.02)

def mast(p,ztop):
    foundation(p,.32); b=FOUND_TOP
    if p.q<2:
        p.box(-.23,.23,-.23,.23,b,b+.025,STEEL)
        anchors(p.q,.19,b+.025)
    p.box(-.165,.165,-.165,.165,b+.02,b+.62,STEEL,.015)           # base junction box
    if p.q==0:
        p.box(-.135,.135,.160,.180,b+.09,b+.55,STEEL,.006)       # door at the back
        p.box(.085,.115,.178,.200,b+.29,b+.35,STEEL,.004)
        for x in(-.11,.11):
            for z in(b+.12,b+.52): screw(p,(x,.180,z),(0,1,0))
    p.cyl((0,0,b+.60),(0,0,b+.72),.135,STEEL,r2=MAST_R+.012)
    p.cyl((0,0,b+.70),(0,0,ztop),MAST_R,STEEL)
    if p.q<2:
        p.cyl((0,0,ztop),(0,0,ztop+.05),MAST_R+.008,STEEL,r2=.02)
        p.cyl((0,0,ztop+.04),(0,0,ztop+.3),.035,STEEL,r2=.004)          # finial

def bracket(p,z,n,y_back,inlet=None):
    """inlet is where the conduit enters a case too small to reach the usual place."""
    if p.q==2: return
    for dz in(-1,1):
        zz=z+dz*.10                     # same clamp spacing on every head
        p.cyl((0,0,zz-.035),(0,0,zz+.035),MAST_R+.012,STEEL,seg=p.seg)
        p.box(-.045,.045,y_back-.005,-MAST_R*.8,zz-.03,zz+.03,STEEL)
        for k in(-1,1): screw(p,(k*(MAST_R+.012),0,zz),(k,0,0),.009,.008)
    if p.q==0:                                        # flexible conduit, head to mast
        x=.085; zz=z-n*HI['pitch']/2
        start=inlet or (x,y_back-.08,zz+.03)
        p.tube([start,(x,y_back-.08,zz-.05),(x,y_back-.05,zz-.11),(x*.8,y_back+.02,zz-.14),(x*.5,-.03,zz-.13),(0,0,zz-.12)],.014,BLACK)

YB=-(MAST_R+.045)
def build_mast(n):
    """Bare mast. Mount_* empties sit on the mast axis at each head centre."""
    base=HEAD_Z[0] if n==1 else HEAD_Z[1]
    zs=[base+HEAD_STEP*(n-1-i) for i in range(n)]; tags={1:['Top'],2:['Top','Bottom'],3:['Top','Middle','Bottom']}[n]
    for q in(0,1,2):
        p=Part(q); mast(p,zs[0]+MAST_OVER); p.finish(f'Body_LOD{q}')
        l=Part(q)
        if q<2: ladder(l,FOUND_TOP+.02,zs[0]-.1,.42); l.finish(f'Ladder_LOD{q}')
        else: l.bm.free()
    for z,t in zip(zs+[zs[-1]-MARKER_DROP],tags+['Marker']):
        e=bpy.data.objects.new('Mount_'+t,None); e.empty_display_size=.15; e.location=(0,0,z); bpy.context.collection.objects.link(e)
def build_semaphore_mast(n):
    """Tall mast for semaphore arms. Mount_* empties sit on the mast axis at each arm pivot."""
    top=SEMA_Z+SEMA_STEP*(max(n,1)-2)    # the lowest arm is as high on every mast, and clears cars
    zs=[top-SEMA_STEP*i for i in range(n)]; tags={1:['Top'],2:['Top','Bottom'],3:['Top','Middle','Bottom']}[n]
    for q in(0,1,2):
        p=Part(q); mast(p,top+MAST_OVER); p.finish(f'Body_LOD{q}')
        l=Part(q)
        if q<2: ladder(l,FOUND_TOP+.02,top-.3,.42); l.finish(f'Ladder_LOD{q}')
        else: l.bm.free()
    mounts([(t,(0,0,z)) for z,t in zip(zs,tags)]+[('Marker',(0,0,zs[-1]-MARKER_DROP))])
def build_head(h):
    """Standalone head. Origin = mount point. Lenses are numbered from the top; h is only the default colouring."""
    for q in(0,1,2):
        p=Part(q); L=[]; head(p,L,0,HI,h,'Head',YB); bracket(p,0,len(h),YB); p.finish(f'Body_LOD{q}')
    for i,(_,cc,c,r) in enumerate(L): lens(str(i+1),cc,c,r)
    for cc in COL: lens_mat(cc)
def build_dwarf(heads):
    P=DW['pitch']; gap=5*IN; yb=DW['d']/2; b=FOUND_TOP
    tags=['Top'] if len(heads)==1 else ['Top','Bottom']
    for q in(0,1,2):
        p=Part(q); L=[]; foundation(p,.24); ped=4*IN; z=b+ped                # short pole under the lowest chamber
        p.box(-.14,.14,-.14,.14,b,b+.02,STEEL)
        anchors(q,.11,b+.02)
        p.cyl((0,0,b+.01),(0,0,b+ped),.075,STEEL,r2=.065)
        if q<2: p.cyl((0,0,b+ped-.02),(0,0,b+ped),.095,STEEL)
        pos=[]
        for h in reversed(heads):
            pos.append(z+len(h)*P/2); z+=len(h)*P
            if len(pos)<len(heads): p.cyl((0,0,z-.005),(0,0,z+gap+.005),.06,STEEL); z+=gap
        for h,c,t in zip(heads,reversed(pos),tags): head(p,L,c,DW,h,t,yb)
        p.finish(f'Body_LOD{q}')
    for x in L: lens(*x)
def build_dwarf_base():
    """What a dwarf of stacked units stands on: the foundation and short pole of build_dwarf."""
    b=FOUND_TOP; ped=4*IN
    for q in(0,1,2):
        p=Part(q); foundation(p,.24); p.box(-.14,.14,-.14,.14,b,b+.02,STEEL)
        anchors(q,.11,b+.02)
        p.cyl((0,0,b+.01),(0,0,b+ped),.075,STEEL,r2=.065)
        if q<2: p.cyl((0,0,b+ped-.02),(0,0,b+ped),.095,STEEL)
        p.finish(f'Body_LOD{q}')
def build_plate():
    """Blank number plate for intermediate signals; the number can be put on in game."""
    for q in(0,1,2):
        p=Part(q); p.box(-.29,.29,-.105,-.101,-.115,.115,STEEL)
        if q<2:
            p.cyl((0,0,-.03),(0,0,.03),MAST_R+.01,STEEL); p.box(-.03,.03,-.102,-MAST_R*.8,-.025,.025,STEEL)
        p.finish(f'Body_LOD{q}')

# ---- bracket mast and dolls ----------------------------------------------
BR_Z=5.0            # platform deck over the origin
BR_X=1.0            # doll offset each side of the main mast
DOLL_LOW=1.2        # lowest head centre over the deck on stacked dolls

def mounts(pairs):
    for name,loc in pairs:
        e=bpy.data.objects.new('Mount_'+name,None); e.empty_display_size=.15; e.location=loc; bpy.context.collection.objects.link(e)

def build_bracket():
    """Bracket post. Mounts are named as seen by the approaching driver."""
    X=BR_X+.35; Y0,Y1=-.3,.6; R=.11
    for q in(0,1,2):
        p=Part(q); foundation(p,.38)
        p.box(-.27,.27,-.27,.27,0,.03,STEEL)
        if q<2:
            for x in(-.22,.22):
                for y in(-.22,.22): p.cyl((x,y,.02),(x,y,.09),.018,STEEL,seg=6)
        p.cyl((0,0,0),(0,0,BR_Z-.05),R,STEEL)
        p.box(-X,X,Y0,Y1,BR_Z-.05,BR_Z,STEEL)
        for k in(-1,1): p.cyl((0,0,BR_Z-1.1),(k*(X-.2),0,BR_Z-.05),.05,STEEL,seg=8)
        if q<2:
            for y in(Y0,Y1-.08): p.box(-X,X,y,y+.08,BR_Z-.17,BR_Z-.05,STEEL)       # deck beams
            posts=[(k*(X-.02),y) for k in(-1,1) for y in(Y0+.02,.15,Y1-.02)]+[(k*.35,Y1-.02) for k in(-1,1)]
            for x,y in posts: p.cyl((x,y,BR_Z),(x,y,BR_Z+1.05),.022,STEEL,seg=6)
            for z in(BR_Z+.55,BR_Z+1.05):
                for k in(-1,1):
                    p.cyl((k*(X-.02),Y0+.02,z),(k*(X-.02),Y1-.02,z),.022,STEEL,seg=6)
                    p.cyl((k*(X-.02),Y1-.02,z),(k*.35,Y1-.02,z),.022,STEEL,seg=6)
        p.finish(f'Body_LOD{q}')
        l=Part(q)
        if q<2: ladder(l,.02,BR_Z+1.05,.74); l.finish(f'Ladder_LOD{q}')
        else: l.bm.free()
    mounts([('Left',(-BR_X,0,BR_Z)),('Middle',(0,0,BR_Z)),('Right',(BR_X,0,BR_Z))])

def flange(p):
    p.cyl((0,0,0),(0,0,.025),.14,STEEL)
    if p.q==0:
        for i in range(6): p.cyl((.11*cos(i*pi/3),.11*sin(i*pi/3),.02),(.11*cos(i*pi/3),.11*sin(i*pi/3),.05),.011,STEEL,seg=6)

def build_doll(n):
    """Signal mast that stands on the bracket deck. Origin = its base."""
    zs=[DOLL_LOW+HEAD_STEP*(max(n,2)-1-i) for i in range(n)]; tags={1:['Top'],2:['Top','Bottom'],3:['Top','Middle','Bottom']}[n]
    for q in(0,1,2):
        p=Part(q); flange(p); p.cyl((0,0,0),(0,0,zs[0]+.16),MAST_R,STEEL)
        if q<2: p.cyl((0,0,zs[0]+.16),(0,0,zs[0]+.21),MAST_R+.008,STEEL,r2=.02)
        p.finish(f'Body_LOD{q}')
        l=Part(q)
        if q<2: ladder(l,.03,zs[0]-.1,.42); l.finish(f'Ladder_LOD{q}')
        else: l.bm.free()
    mounts([(t,(0,0,z)) for z,t in zip(zs,tags)]+[('Marker',(0,0,zs[-1]-MARKER_DROP))])

def build_marker():
    """Doll (dummy) post with a small blue or violet lamp, for a track without its own signal."""
    z=1.25; r=DW['lens']*.75; yb=.08
    for q in(0,1,2):
        p=Part(q); flange(p); p.cyl((0,0,0),(0,0,z-.1),.05,STEEL)
        p.box(-.095,.095,-.09,yb,z-.1,z+.1,BLACK,.02)
        hood(p,0,-.09,z,r+.02,.13)
        if q<2: p.cyl((0,-.088,z),(0,-.108,z),r+.016,BLACK,r2=r+.01)
        p.finish(f'Body_LOD{q}')
    lens('1','B',(0,-.109,z),r); lens_mat('P')

# ---- lineside signs -------------------------------------------------------
YEL,WHT=3,4
def paint(n,c):
    m=bpy.data.materials.get(n)
    if not m:
        m=bpy.data.materials.new(n); m.use_nodes=True; b=next(x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED')
        b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=.45
    return m
def sign_mats(): return MATS+[paint('SignYellow',(.85,.55,.0)),paint('SignWhite',(.8,.8,.78))]
def flat(p,pts,y,mat):
    """Painted polygon on the front of a board, points are (x,z)."""
    f=p.bm.faces.new([p.bm.verts.new((x,y,z)) for x,z in pts]); f.material_index=mat; f.tag=True; f.normal_update()
    if f.normal.y>0: f.normal_flip()
def plate(p,pts,y,mat,t=.012):
    p.loft([[(x,y,z) for x,z in pts],[(x,y+t,z) for x,z in pts]],mat)
def lettering(p,text,size,cx,cz,ang,y):
    c=bpy.data.curves.new('t','FONT'); c.body=text; c.size=size; c.align_x='CENTER'; c.align_y='CENTER'; c.offset=size*.018; c.resolution_u=4 if p.q==0 else 2
    o=bpy.data.objects.new('t',c); bpy.context.collection.objects.link(o)
    me=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    ca,sa=cos(ang),sin(ang); v=[p.bm.verts.new((cx+a.co.x*ca-a.co.y*sa,y,cz+a.co.x*sa+a.co.y*ca)) for a in me.vertices]
    for poly in me.polygons:
        f=p.bm.faces.new([v[i] for i in poly.vertices]); f.material_index=BLACK; f.tag=True; f.normal_update()
        if f.normal.y>0: f.normal_flip()
    bpy.data.objects.remove(o); bpy.data.curves.remove(c); bpy.data.meshes.remove(me)
def post(p,top):
    foundation(p,.15); p.cyl((0,0,0),(0,0,top),.038,STEEL,seg=max(6,p.seg//2))
def anchor(name,z,y):
    e=bpy.data.objects.new(name,None); e.empty_display_size=.1; e.location=(0,y,z); bpy.context.collection.objects.link(e)

YF=-.056                                   # front face of a board mounted on the post
def rounded(w,h,r,cz,n):
    """Outline of a rectangle of half sides w and h with corners of radius r, in n steps each."""
    corners=((w-r,h-r,0),(r-w,h-r,90),(r-w,r-h,180),(w-r,r-h,270))
    return [(x+r*cos(math.radians(a+90*i/n)),cz+z+r*sin(math.radians(a+90*i/n))) for x,z,a in corners for i in range(n+1)]
def clamps(p,r,back,zs):
    """Holds a board on a round post of radius r: at each height a band around the post, bolted to a saddle on the board's back."""
    for z in zs: band(p,r,z); saddle(p,r,back,z)
def band(p,r,z):
    p.cyl((0,0,z-.012),(0,0,z+.012),r+.006,STEEL,seg=max(8,p.seg))
def saddle(p,r,back,z):
    p.box(-r-.022,r+.022,back-.001,-r*.4,z-.012,z+.012,STEEL,.002)
    for x in(-r-.014,r+.014): screw(p,(x,-r*.4,z),(0,1,0),.005,.004)
def turn(p,keep):
    """Turns what the part got since it had the faces in keep half around the post, to face the other direction."""
    for v in {v for f in p.bm.faces if f not in keep for v in f.verts}: v.co.x,v.co.y=-v.co.x,-v.co.y
    for f in p.bm.faces: f.normal_update()
def build_yardlimit():
    """A4 sheets on their side, one on each side of the post: white with a black border, rounded corners and black capitals.
    The front, towards the train that arrives, reads YARD LIMIT; the back, towards the yard, END YARD."""
    w,h,r,edge,z=.1485,.105,.017,.01,1.35
    for q in(0,1,2):
        p=Part(q); n={0:6,1:3,2:2}[q]
        post(p,z+h+.02)
        for c in(z-.057,z+.057): band(p,.038,c)
        def sheet(top,bottom):
            for c in(z-.057,z+.057): saddle(p,.038,YF+.012,c)
            plate(p,rounded(w,h,r,z,n),YF,BLACK); flat(p,rounded(w-edge,h-edge,r-edge,z,n),YF-.001,WHT)
            if q<2:
                lettering(p,top,.084,0,z+.04,0,YF-.002); lettering(p,bottom,.084,0,z-.04,0,YF-.002)
        # The back is built first, where the front goes, and then turned out of its way.
        keep=set(p.bm.faces)
        sheet('END','YARD')
        turn(p,keep)
        sheet('YARD','LIMIT')
        p.finish(f'Body_LOD{q}',sign_mats())
def build_endoftrack():
    """Stands between the rails: a thin post that runs down into the gravel, without a foundation."""
    h=.3; z=1.0; n=4; c=2*h/n; y=-.032
    for q in(0,1,2):
        p=Part(q); p.cyl((0,0,-.6),(0,0,z+h-.03),.02,STEEL,seg=max(6,p.seg//2)); clamps(p,.02,y+.012,(z-.18,z+.18)); plate(p,[(-h,z-h),(h,z-h),(h,z+h),(-h,z+h)],y,BLACK)
        for i in range(n):
            for j in range(n):
                if (i+j)%2: x0,z0=-h+i*c,z-h+j*c; flat(p,[(x0,z0),(x0+c,z0),(x0+c,z0+c),(x0,z0+c)],y-.001,YEL)
        p.finish(f'Body_LOD{q}',sign_mats())
def build_speed(shape):
    z=2.0
    def outline(k):
        if shape=='Diamond': h=.5*k; return [(0,z-h),(h,z),(0,z+h),(-h,z)]
        w,h=(.3,.375) if shape=='Single' else (.3,.55); d=(1-k)*.3
        return [(-w+d,z-h+d),(w-d,z-h+d),(w-d,z+h-d),(-w+d,z+h-d)]
    face=YEL if shape=='Diamond' else WHT
    for q in(0,1,2):
        p=Part(q); post(p,z); plate(p,outline(1),YF,BLACK)
        flat(p,outline(.88),YF-.001,face)
        if shape=='Dual': flat(p,[(-.26,z-.012),(.26,z-.012),(.26,z+.012),(-.26,z+.012)],YF-.002,BLACK)
        p.finish(f'Body_LOD{q}',sign_mats())
    if shape=='Dual': anchor('Text_1',z+.25,YF-.004); anchor('Text_2',z-.25,YF-.004)
    else: anchor('Text_1',z,YF-.004)

def build_marker_plate(kind):
    """L (limited: right triangle) and D (distant: disc) plaques, shaped as in the CROR and INRR charts."""
    yf=-(MAST_R+.04)
    for q in(0,1,2):
        p=Part(q)
        if q<2:
            p.cyl((0,0,-.03),(0,0,.03),MAST_R+.01,STEEL); p.box(-.03,.03,yf+.01,-MAST_R*.8,-.025,.025,STEEL)
        if kind=='L':                                  # right angle at bottom left
            out=[(-.19,-.20),(.19,-.20),(-.19,.20)]; k=.022
            ix,iz=-.19+k,-.20+k; h=(.38*.40-k*(math.hypot(.38,.40)+.40+.38))/(.38*.40)
            inner=[(ix,iz),(ix+.38*h,iz),(ix,iz+.40*h)]; tx,tz,size=-.085,-.075,.24
        else:
            n={0:32,1:16,2:10}[q]
            out,inner=[[(r*cos(2*pi*i/n),r*sin(2*pi*i/n)) for i in range(n)] for r in(.19,.168)]; tx,tz,size=0,0,.25
        plate(p,out,yf,BLACK); flat(p,inner,yf-.001,YEL)
        lettering(p,kind,size,tx,tz,0,yf-.002)
        p.finish(f'Body_LOD{q}',sign_mats())

# ---- searchlight style: one lens per head, the colour is changed in game ----
# The mod stacks dwarfs of three heads, and of tunnel masts of three heads, from unit heads and stems, so that not every
# mix of chamber counts needs a model of its own.
def build_dwarf_head(cols):
    """One dwarf unit. Origin = its centre, on the post's axis."""
    for q in(0,1,2):
        p=Part(q); L=[]; head(p,L,0,DW,cols,'Top',DW['d']/2); p.finish(f'Body_LOD{q}')
    for x in L: lens(*x)
def build_dwarf_stem():
    """The piece of post below a unit, as long as the gap between units. Origin = its lower end."""
    for q in(0,1,2):
        p=Part(q); p.cyl((0,0,-.005),(0,0,5*IN+.005),.06,STEEL); p.finish(f'Body_LOD{q}')

def searchlight(p,z,yf,yb,r,case,hl):
    """Mechanism case, bezel and hood. The black background plate is made by the caller."""
    seg={0:32,1:16,2:8}[p.q]
    p.cyl((0,yf,z),(0,yb,z),case,BLACK,seg=seg//2 if p.q else seg)
    if p.q==0:
        p.cyl((0,yb,z),(0,yb+.02,z),case*.82,BLACK,seg=seg)
        for k in(-1,1): p.box(k*case*.55-.012,k*case*.55+.012,yb+.015,yb+.03,z-.03,z+.03,STEEL)
    if p.q<2: p.cyl((0,yf-.01,z),(0,yf-.03,z),r+.02,BLACK,r2=r+.012)
    hood(p,0,yf-.012,z,r+.024,hl)
SL_BG,SL_DWARF_BG=.39,.20                                                       # background radius
def build_searchlight():
    yf=YB-HI['d']
    for q in(0,1,2):
        p=Part(q); p.cyl((0,yf,0),(0,yf-.012,0),SL_BG,BLACK,seg={0:48,1:24,2:12}[q])
        searchlight(p,0,yf,YB,HI['lens'],.17,.34); bracket(p,0,1,YB); p.finish(f'Body_LOD{q}')
    lens('1','C',(0,yf-.031,0),HI['lens'])
def build_searchlight_dwarf(n):
    ped=4*IN; case=.125; yb=.11; yf=-.07; r=DW['lens']; P=.30
    # A one-head dwarf stands as high as the top head of a two-head one. Hung in a tunnel it has no post to lengthen.
    low=ped+SL_DWARF_BG+(P if n==1 and not TUNNEL else 0); zs=[low+i*P for i in range(n)][::-1]
    for q in(0,1,2):
        p=Part(q); foundation(p,.24); p.box(-.14,.14,-.14,.14,0,.02,STEEL)
        p.cyl((0,0,.01),(0,0,low-case),.075,STEEL,r2=.065)                     # up to the lowest case
        # A post behind the heads, with an arm under each case, clear of the rear covers.
        post=yb+.08; seg={0:16,1:8,2:6}[q]
        p.box(-.07,.07,.14,post+.06,0,.02,STEEL)                               # its foot
        p.cyl((0,post,.01),(0,post,zs[0]-case+.008),.042,STEEL,seg=seg)
        for z in zs:
            p.box(-.05,.05,0,post,z-case-.022,z-case+.008,STEEL,.006)
            if q==0: p.box(-.075,.075,-.02,.08,z-case-.006,z-case+.022,STEEL,.006)   # saddle the case sits in
        m={0:16,1:8,2:4}[q]; R=SL_DWARF_BG                                     # one plate behind all lamps
        out=[(R*cos(pi*i/m),zs[0]+R*sin(pi*i/m)) for i in range(m+1)]+[(R*cos(pi+pi*i/m),zs[-1]+R*sin(pi+pi*i/m)) for i in range(m+1)]
        if n==1: out=out[:m]+out[m+1:-1]
        plate(p,out,yf-.012,BLACK)
        for i,z in enumerate(zs): searchlight(p,z,yf,yb,r,case,.17-(.10*i/(n-1) if n>1 else 0))   # shorter downwards
        p.finish(f'Body_LOD{q}')
    for i,z in enumerate(zs): lens(str(i+1),'C',(0,yf-.031,z),r)

def circle(x,z,r,n): return [(x+r*cos(2*pi*i/n),z+r*sin(2*pi*i/n)) for i in range(n)]
def hull(circles,n):
    """Outline around several circles (x,z,r): a solid casting with big rounded corners."""
    pts=[Vector(q) for x,z,r in circles for q in circle(x,z,r,n)]
    return [tuple(pts[i]) for i in geometry.convex_hull_2d(pts)]
def extrude(p,outline,holes,y0,y1,mat):
    """Plate with holes, closed, between depths y0 and y1."""
    loops=[outline]+holes; flatpts=[q for l in loops for q in l]
    front=[p.bm.verts.new((x,y0,z)) for x,z in flatpts]; back=[p.bm.verts.new((x,y1,z)) for x,z in flatpts]
    for t in geometry.tessellate_polygon([[Vector((x,z,0)) for x,z in l] for l in loops]):
        p.quad([front[i] for i in t],mat); p.quad([back[i] for i in t][::-1],mat)
    k=0
    for l in loops:
        for i in range(len(l)):
            a,b=k+i,k+(i+1)%len(l); p.quad([front[a],front[b],back[b],back[a]],mat)
        k+=len(l)
def bolt(p,x,z,y,r=.014):
    if p.q==0: p.cyl((x,y,z),(x,y-.012,z),r,STEEL,seg=6)

# ---- colour position light style (B&O): lit pairs give the colour and angle --
CPL_PAIRS=(('G',90),('Y',45),('R',0),('L',135))      # degrees from the driver's right, anticlockwise
CPL_R=.46
CPL_BAR=1.35                 # speed bars above and below the target centre
BAR_DX,BAR_R=.36,.14         # spacing and target radius of the three speed lamps
CPL_SETS=('GYRL','GYR','YR','RL')      # lit pairs; the other positions get a metal cover
def cpl_lamps(p,out,z,yf,ring,r,hl,colours):
    for c,a in CPL_PAIRS:
        for i,ang in enumerate((a,a+180)):
            x,zz=ring*cos(math.radians(ang)),z+ring*sin(math.radians(ang))
            if c not in colours:
                p.cyl((x,yf-.01,zz),(x,yf-.022,zz),r+.022,BLACK)
                for k in range(3): bolt(p,x+(r+.006)*cos(k*2*pi/3+.5),zz+(r+.006)*sin(k*2*pi/3+.5),yf-.022,.006 if r<.06 else .009)
                continue
            if p.q<2:
                p.cyl((x,yf-.01,zz),(x,yf-.028,zz),r+.014,BLACK,r2=r+.008,seg=p.seg)
                hood(p,x,yf-.012,zz,r+.017,hl)
            out[f'{c}{i+1}']=(c,(x,yf-.029,zz),r)
def build_cpl(colours):
    yf=YB-.12; L={}
    for q in(0,1,2):
        p=Part(q); seg={0:48,1:24,2:12}[q]
        p.cyl((0,yf,0),(0,yf-.012,0),CPL_R,BLACK,seg=seg)
        p.cyl((0,yf,0),(0,YB,0),.21,BLACK,seg=seg//2)
        cpl_lamps(p,L,0,yf,.31,5.5*IN/2,.12,colours); bracket(p,0,1,YB); p.finish(f'Body_LOD{q}')
    for n,(c,at,r) in L.items(): lens(n,c,at,r)
def build_cpl_bar(lamps='LMR'):
    """Speed marker lamps above or below the target: L and M lunar, R (slow) yellow. A signal that can never show a speed is
    built without that lamp. Lenses are numbered 1 left, 2 middle, 3 right. Origin = mount point on the mast axis."""
    yf=YB-.12; r=5.5*IN/2
    xs=[BAR_DX*('LMR'.index(k)-1) for k in lamps]; x0,x1=min(xs+[0]),max(xs+[0])
    for q in(0,1,2):
        p=Part(q); seg={0:32,1:16,2:8}[q]
        for x in xs:
            p.cyl((x,yf,0),(x,yf-.012,0),BAR_R,BLACK,seg=seg)
            p.cyl((x,yf,0),(x,yf+.085,0),.095,BLACK,seg=seg//2)
            if q<2: p.cyl((x,yf-.01,0),(x,yf-.028,0),r+.014,BLACK,r2=r+.008); hood(p,x,yf-.012,0,r+.018,.19)
        if x1>x0:
            for z in(-.09,.09): p.box(x0,x1,yf+.03,yf+.06,z-.015,z+.015,BLACK)
        p.cyl((0,0,-.11),(0,0,.11),MAST_R+.012,STEEL)
        p.box(-.04,.04,yf+.05,-MAST_R*.8,-.1,.1,BLACK)
        if q<2:
            for x in(x0,x1):
                if x: p.cyl((0,-MAST_R,-.32),(x*.8,yf+.045,-.09),.016,BLACK,seg=6)
        p.finish(f'Body_LOD{q}')
    for k,x in zip(lamps,xs): lens(str('LMR'.index(k)+1),'Y' if k=='R' else 'L',(x,yf-.029,0),r)
def build_cpl_mast():
    z=HEAD_Z[0]; top=z+CPL_BAR+.2
    for q in(0,1,2):
        p=Part(q); mast(p,top)
        p.finish(f'Body_LOD{q}')
        l=Part(q)
        if q<2: ladder(l,.02,z+CPL_BAR-.3,.42); l.finish(f'Ladder_LOD{q}')
        else: l.bm.free()
    mounts([('Top',(0,0,z)),('Bar_Top',(0,0,z+CPL_BAR)),('Bar_Bottom',(0,0,z-CPL_BAR)),('Marker',(0,0,z+.7))])
DWARF_DX=.22
def dwarf_speed(p,L,z,yf,tag,lamps,in_body):
    """Speed lamps on a pipe, L, M, R as on the mast bars. With in_body the middle one is part of the target casting."""
    r=.055
    xs=[DWARF_DX*('LMR'.index(k)-1) for k in lamps]
    if max(xs+[0])>min(xs+[0]): p.cyl((min(xs+[0]),.02,z),(max(xs+[0]),.02,z),.022,STEEL,seg=8)
    for k,x in zip(lamps,xs):
        if not (x==0 and in_body): p.box(x-.085,x+.085,yf,yf+.11,z-.085,z+.085,BLACK,.012)
        if p.q<2: p.cyl((x,yf,z),(x,yf-.018,z),r+.012,BLACK,r2=r+.007); hood(p,x,yf-.002,z,r+.014,.10)
        L[f'{tag}{"LMR".index(k)+1}']=('Y' if k=='R' else 'L',(x,yf-.019,z),r)
def build_cpl_dwarf(colours,top,bottom,apart=False):
    """With apart, as tunnel masts have it, the bottom middle lamp is a lamp of its own on a neck below a round target."""
    ped=4*IN; R=.27; yf=-.06; gap=.08 if apart else 0; z=ped+R+(.18+gap if bottom else 0); L={}; zb=z-R-.085-gap
    for q in(0,1,2):
        p=Part(q); seg={0:40,1:20,2:10}[q]
        foundation(p,.24); p.box(-.14,.14,-.14,.14,0,.02,STEEL); p.cyl((0,.03,.01),(0,.03,(zb if bottom else z)-.02),.06,STEEL)
        merged=bottom and not apart
        shape=[(0,z,R)]+([(k*.07,zb-.055,.035) for k in(-1,1)] if merged else [])   # one body incl. middle speed lamp
        extrude(p,hull(shape,seg),[],yf-.012,yf+.02,BLACK)
        p.cyl((0,yf+.02,z),(0,.1,z),.19,BLACK,seg=seg//2)
        if merged: p.box(-.095,.095,yf+.02,.07,zb-.075,zb+.09,BLACK,.012)
        cpl_lamps(p,L,z,yf,.18,.05,.07,colours)
        if top:
            dwarf_speed(p,L,z+R+.09,yf,'T',top,False)
            xs=[DWARF_DX*('LMR'.index(k)-1) for k in top]       # the shelf only reaches under the lamps that are there
            p.box(min(xs)-.09,max(xs)+.09,yf+.02,yf+.09,z+R-.012,z+R+.015,BLACK,.006)
            p.box(-.055,.055,yf+.02,.07,z+.15,z+R+.05,BLACK,.012)  # neck from the target casing to the lamps
        if bottom:
            dwarf_speed(p,L,zb,yf-.012,'B',bottom,merged)
            p.box(-.055,.055,yf+.02,.07,zb+.06,z-.15,BLACK,.012)   # the same neck downwards
            xs=[DWARF_DX*('LMR'.index(k)-1) for k in bottom]
            if max(xs+[0])>min(xs+[0]): p.box(min(xs+[0]),max(xs+[0]),-.005,.045,zb-.03,zb+.03,BLACK,.006)
        p.finish(f'Body_LOD{q}')
    for n,(c,at,r) in L.items(): lens(n,c,at,r)

# ---- PRR position light style: a blank head, with a lamp model put on each place that can light ----
# Places are Mount_* empties. Pairs are lit across the head: G upright, Y "/", R level, L "\\", and C is the centre lamp.
PRR_R,PRR_RING,PRR_CUT=.50,.28,.36      # head radius, lamp circle, half width of the cut sided lower head
PRR_DW=.095                              # half side of the square of dwarf lamps
PRR_CASE=.80                             # the case behind a mast head, against its outline: it covers every lens
PRR_LAMP=dict(Mast=(5.5*IN/2,.12),Dwarf=(.048,.07))   # lens radius, hood length
PRR_DEG=(('G',90),('Y',45),('R',0),('L',135))
def build_prr_head(lower):
    yf=YB-.12
    for q in(0,1,2):
        p=Part(q); seg={0:48,1:24,2:12}[q]
        if lower:
            a=math.acos(PRR_CUT/PRR_R); m=seg//4
            arc=[a+(pi-2*a)*i/m for i in range(m+1)]
            out=[(PRR_R*cos(t),PRR_R*sin(t)) for t in arc]+[(PRR_R*cos(t+pi),PRR_R*sin(t+pi)) for t in arc]
        else: out=circle(0,0,PRR_R,seg)
        plate(p,out,yf-.012,BLACK)
        case=[(x*PRR_CASE,z*PRR_CASE) for x,z in out]
        extrude(p,case,[],yf,YB,BLACK)
        bracket(p,0,1,YB); p.finish(f'Body_LOD{q}')
    at=[('C',0,0)]
    for c,deg in PRR_DEG:
        if lower and c=='R': continue
        for i,ang in enumerate((deg,deg+180)):
            at.append((f'{c}{i+1}',PRR_RING*cos(math.radians(ang)),PRR_RING*sin(math.radians(ang))))
    mounts([(n,(x,yf-.012,z)) for n,x,z in at])
def build_prr_dot():
    """In place of a lower head that only has the dot: a small round case for the one lamp."""
    yf=YB-.12
    for q in(0,1,2):
        p=Part(q); seg={0:32,1:16,2:8}[q]
        plate(p,circle(0,0,.14,seg),yf-.012,BLACK)
        p.cyl((0,yf,0),(0,YB,0),.10,BLACK,seg=seg//2)
        bracket(p,0,1,YB,inlet=(.04,YB-.07,-.05)); p.finish(f'Body_LOD{q}')
    mounts([('C',(0,yf-.012,0))])
def build_prr_lamp(kind):
    """Bezel, hood and lens. Origin = the face of the head it sits on."""
    r,hl=PRR_LAMP[kind]
    for q in(0,1,2):
        p=Part(q)
        if q<2: p.cyl((0,.002,0),(0,-.016,0),r+.014,BLACK,r2=r+.008); hood(p,0,0,0,r+.017,hl)
        else: p.cyl((0,.002,0),(0,-.004,0),r+.012,BLACK)
        p.finish(f'Body_LOD{q}')
    lens('1','L',(0,-.017,0),r)
def build_prr_cover(kind):
    """The metal cover of a place that never lights, as a B&O head has it. Origin = the face of the head it sits on."""
    r=PRR_LAMP[kind][0]; big=kind=='Mast'
    for q in(0,1,2):
        p=Part(q)
        p.cyl((0,.002,0),(0,-.012,0),r+(.022 if big else .018),BLACK)
        for k in range(3): bolt(p,(r+.006)*cos(k*2*pi/3+.5),(r+.006)*sin(k*2*pi/3+.5),-.012,.009 if big else .006)
        p.finish(f'Body_LOD{q}')
def prr_square(tag,z,y):
    d=PRR_DW
    at=[('BL',-d,-d),('BR',d,-d),('UL',-.4*d,.4*d),('UR',d,d)]      # the shape of the pot's lamps
    return [(f'{tag}_{n}',(x,y,z+dz)) for n,x,dz in at]
# Outline of the "pot" seen from the front, as fractions of its width from the left and of its height from the top:
# straight on the right, sloping in a curve from the top right down to the lower left.
PRR_POT=((1,.08),(.95,.02),(.81,0),(.55,.03),(.36,.13),(.21,.32),(.10,.55),(.02,.77),(0,.90),(.05,1),(.97,1),(1,.93))
def build_prr_dwarf1():
    """The small signal with one set of lamps, after the PRR "pot"."""
    yf=-.10; z=4*IN+.02; x0,w,h=-.22,.40,.38; c=z+h/2
    shape=[(x0+u*w,z+h-v*h) for u,v in PRR_POT]
    for q in(0,1,2):
        p=Part(q); seg={0:16,1:8,2:4}[q]; foundation(p,.24); p.box(-.14,.14,-.14,.14,0,.02,STEEL); anchors(q,.11,.02)
        foot=[(x0+.13*w,.02),(x0+.95*w,.02),(x0+.91*w,z+.005),(x0+.16*w,z+.005)]
        plate(p,foot,yf+.02,BLACK,.11)
        p.loft([[(x,yf,t) for x,t in shape],[(x,.04,t) for x,t in shape],[(x*.65,.12,c+(t-c)*.7) for x,t in shape]],BLACK)
        p.finish(f'Body_LOD{q}')
    # As in the PRR chart, the upper left lamp sits in from the corner of the square, which the slope cuts off.
    d=PRR_DW
    mounts([(f'Top_{n}',(x*d,yf,c+t*d)) for n,x,t in(('BL',-1,-1),('BR',1,-1),('UL',-.4,.4),('UR',1,1))])
def build_prr_dwarf2():
    """Two sets of lamps on one upright backboard."""
    ped=4*IN; w=.24; h=.92; yf=-.06
    for q in(0,1,2):
        p=Part(q); seg={0:6,1:3,2:1}[q]; foundation(p,.24); p.box(-.14,.14,-.14,.14,0,.02,STEEL); anchors(q,.11,.02)
        p.cyl((0,.03,.01),(0,.03,ped+.1),.06,STEEL)
        c=.06; shape=[]
        for cx,cz,a0 in((w-c,ped+h-c,0),(-w+c,ped+h-c,90),(-w+c,ped+c,180),(w-c,ped+c,270)):
            shape+=[(cx+c*cos(math.radians(a0+90*i/seg)),cz+c*sin(math.radians(a0+90*i/seg))) for i in range(seg+1)]
        plate(p,shape,yf,BLACK,.02)
        p.box(-.17,.17,yf+.02,.09,ped+.08,ped+h-.08,BLACK,.02)     # lamp case behind
        p.finish(f'Body_LOD{q}')
    mounts(prr_square('Top',ped+h-.24,yf)+prr_square('Bottom',ped+.24,yf))

# ---- tunnel wall bracket: pieces that Rendering/WallBracket.cs puts together. +x is towards the wall, +y is back ----
def piece(p_fn):
    def build():
        for q in(0,1,2):
            p=Part(q); p_fn(p); p.finish(f'Body_LOD{q}')
    return build
def wall_beam(p):
    """I-section, 1 m long; the mod stretches it."""
    for z in(-.05,.038): p.box(0,1,-.04,.04,z,z+.012,STEEL)
    p.box(0,1,-.008,.008,-.04,.04,STEEL)
def wall_plate(p):
    """Bolted to the rock. Origin = where the beam meets it."""
    p.box(-.022,.02,-.1,.1,-.15,.15,STEEL,.004)
    p.box(-.04,-.02,-.055,.055,-.068,.068,STEEL)                              # weld collar
    for y in(-.068,.068):
        for z in(-.112,.112): screw(p,(-.022,y,z),(-1,0,0),.016,.014)
def wall_gusset(p):
    """Corner plate below a beam. Origin = the corner, the legs go towards the wall and down."""
    extrude(p,[(0,0),(.24,0),(.24,-.035),(.035,-.24),(0,-.24)],[],-.007,.007,STEEL)
def wall_shelf(p):
    """The plate a unit stands on, 1 m from back to front; the mod stretches it. Origin = top, back edge."""
    p.box(-.18,.18,-1,0,-.022,0,STEEL)
def wall_strap(p):
    """Holds a unit to the post: lies on the back of its case. Origin = the middle of the face that touches it."""
    p.box(-.15,.15,0,.014,-.028,.028,STEEL,.003)
    for x in(-.115,.115): screw(p,(x,.014,0),(0,1,0),.013,.011)
def wall_pipe(p):
    """Post for a plate below the signal, 1 m up; the mod stretches it."""
    p.cyl((0,0,0),(0,0,1),.055,STEEL,seg={0:16,1:8,2:6}[p.q])
def wall_plate_clamp(p):
    """Carries a number plate, whose back is 96 mm in front of the pipe."""
    p.cyl((0,0,-.045),(0,0,.045),.07,STEEL,seg={0:16,1:8,2:6}[p.q])
    p.box(-.06,.06,-.085,-.03,-.035,.035,STEEL)
    p.box(-.13,.13,-.096,-.082,-.05,.05,STEEL)
    for x in(-.098,.098): screw(p,(x,-.082,0),(0,1,0),.011,.009)
def wall_bolt():
    p=Part(0); screw(p,(0,0,0),(0,0,1),.016,.012); p.finish('Body_LOD0')

# ---- upper quadrant semaphores ---------------------------------------------
# Arm angle from horizontal, to the driver's right: stop 0, approach +45, clear +90, restricting -45.
ASPECT_ANGLE=dict(Stop=0,Approach=45,Clear=90,Restricting=-45)
# The lamp is fixed down and to the right of the pivot (-45 deg), as in the ATSF chart. Each roundel
# reaches it in its own arm position.
LAMP_DEG=-45
ROUNDEL_COL=dict(Stop='R',Approach='Y',Clear='G',Restricting='L')
MAST_ASPECTS={'2':('Stop','Clear'),'3':('Stop','Approach','Clear'),'4':('Stop','Approach','Clear','Restricting')}
DISTANT_ASPECTS={'2':('Approach','Clear'),'3':('Stop','Approach','Clear'),'4':('Stop','Approach','Clear','Restricting')}
DWARF_ASPECTS={'2':('Stop','Approach'),'3':('Stop','Approach','Clear'),
               '4':('Stop','Approach','Clear','Restricting')}
ARMRED,ARMWHT,ARMYEL,GLASS0=3,4,5,6
def glass(c):
    n='SignalGlass_'+COL[c][0]; m=bpy.data.materials.get(n)
    if not m:
        m=bpy.data.materials.new(n); m.use_nodes=True; b=next(x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED')
        col=dict(R=(.8,.01,.01),Y=(.9,.45,.0),G=(.0,.55,.28),L=(.35,.5,1.0))[c]
        b.inputs['Base Color'].default_value=(*col,1); b.inputs['Alpha'].default_value=.6; b.inputs['Roughness'].default_value=.1
    return m
def arm_mats(aspects):
    return MATS+[paint('SignalArmRed',(.55,.015,.01)),paint('SignWhite',(.8,.8,.78)),paint('SignYellow',(.85,.55,.0))]+[glass(ROUNDEL_COL[a]) for a in aspects]
def ring(p,x,z,y,ri,ro,t=.016):
    n={0:24,1:12,2:8}[p.q]
    def c(r,yy): return [(x+r*cos(2*pi*i/n),yy,z+r*sin(2*pi*i/n)) for i in range(n)]
    p.loft([c(ro,y),c(ri,y),c(ri,y+t),c(ro,y+t),c(ro,y)],BLACK,caps=(False,False))
def polar(r,deg): return (r*cos(math.radians(deg)),r*sin(math.radians(deg)))
def casting(p,aspects,rs,rr,x0,w,k):
    """One solid casting: pivot boss, roundel frames and the sleeve that grips the blade root."""
    n={0:32,1:16,2:10}[p.q]; angles={a:LAMP_DEG-ASPECT_ANGLE[a] for a in ASPECT_ANGLE}
    centres=[polar(rs,angles[a]) for a in aspects]
    shape=[(0,0,.115*k)]+[(x,z,rr+.052*k) for x,z in centres]+[(x0+.10*k,s*(w-.035*k),.055*k) for s in(-1,1)]
    holes=[circle(x,z,rr,n) for x,z in centres]
    extrude(p,hull(shape,n),holes,-.026,-.002,BLACK)
    for i,(x,z) in enumerate(centres):
        ring(p,x,z,-.038-.0004*i,rr,rr+.022*k,.014)                       # raised bezel
        flat(p,circle(x,z,rr,n),-.014,GLASS0+i)
        back=p.bm.faces.new([p.bm.verts.new((bx,-.012,bz)) for bx,bz in circle(x,z,rr,n)])   # the glass also shows from behind
        back.material_index=GLASS0+i; back.tag=True; back.normal_update()
        if back.normal.y<0: back.normal_flip()
        for j in range(3):
            a=math.radians(angles[aspects[i]]+120*j); bx,bz=x+(rr+.036*k)*cos(a),z+(rr+.036*k)*sin(a)
            # The roundels sit close together: no bolt where it would stick over a neighbouring lens or its frame.
            if all(math.hypot(bx-ox,bz-oz)>rr+.035*k for n2,(ox,oz) in enumerate(centres) if n2!=i): bolt(p,bx,bz,-.026,.011*k)
    p.cyl((0,-.045,0),(0,.012,0),.075*k,BLACK,seg=n); p.cyl((0,-.066,0),(0,-.045,0),.038*k,STEEL,seg=6)
    for dx in(.035,.10):
        for s in(-1,1): bolt(p,x0+dx*k,s*(w-.035*k),-.026,.016*k)
def blade(p,kind,x0,L,w,y=-.016):
    if kind=='Square': pts=[(x0,-w),(L,-w),(L,w),(x0,w)]
    elif kind=='Pointed': pts=[(x0,-w),(L-w,-w),(L,0),(L-w,w),(x0,w)]
    else: pts=[(x0,-w),(L,-w),(L-w,0),(L,w),(x0,w)]
    plate(p,pts,y,ARMYEL if kind=='Fishtail' else ARMRED)
    a,b=x0+(L-x0)*.68,x0+(L-x0)*.68+w*1.1
    if kind=='Square': flat(p,[(a,-w),(b,-w),(b,w),(a,w)],y-.001,ARMWHT)
    else:
        d=w*(1 if kind=='Pointed' else -1)
        flat(p,[(a-d/2,-w),(b-d/2,-w),(b+d/2,0),(b-d/2,w),(a-d/2,w),(a+d/2,0)],y-.001,BLACK if kind=='Fishtail' else ARMWHT)
def build_arm(kind,aspects,dim,k,tag=''):
    """Moving part: casting and blade. Origin = pivot, modelled at 0 degrees (stop)."""
    rs,rr,L,w=dim
    x0=(rs+rr+.06*k) if 'Restricting' in aspects else (rs*.75+rr+.07*k)
    for q in(0,1,2):
        p=Part(q); casting(p,aspects,rs,rr,x0,w,k)
        blade(p,kind,x0,L,w)
        o=p.finish(f'Arm{"_"+tag if tag else ""}_LOD{q}',arm_mats(aspects)); o.location=PIVOT
def motor_case(p,ya,z,k):
    """Cast motor housing on the mast, behind the pivot and above the lamp: rounded top, bolted door at the back,
    and a side extension that reaches out over the lamp."""
    n={0:32,1:16,2:10}[p.q]; w=.13*k; z0=z-.07*k; zc=z+.09*k; y0=ya+.016; y1=MAST_R+.05*k
    def outline(i): return hull([(s*(w-.025*k),z0+.025*k,.025*k-i) for s in(-1,1)]+[(0,zc,w-i)],n)
    extrude(p,outline(0),[],y0,y1,BLACK)
    lx=polar(SEMA[0]*k if k==1 else SEMA_DWARF[0],LAMP_DEG)[0]; x1=lx+(.10 if k==1 else .09); r=.04*k
    side=hull([(0,z0+r,r),(x1-r,z0+r,r),(0,zc-r,r),(x1-r,zc-r,r)],n)
    extrude(p,side,[],y0+.004,y1-.035*k,BLACK)                                # over the lamp
    for a,b in((y0+.02,y0+.045),(y1-.045,y1-.02)):                          # raised ribs
        extrude(p,outline(-.008*k),[],a,b,BLACK)
    if p.q<2: extrude(p,outline(.018*k),[],y1,y1+.018,BLACK)                  # door
    if p.q==0:
        for x in(-1,1):
            for zz in(z0+.045*k,zc+.035*k): p.cyl((x*(w-.045*k),y1+.014,zz),(x*(w-.045*k),y1+.03,zz),.012*k,STEEL,seg=6)
SEMA=(.25,.08,1.40,.12)                                                       # roundel orbit, radius, arm length, half width
SEMA_DWARF=(.21,.068,.66,.065)
def build_semaphore(kind,n):
    """Ground/doll mast head. Origin = mount point; the pivot is in front of the mast."""
    global PIVOT
    aspects=n if isinstance(n,tuple) else (DISTANT_ASPECTS if kind=='Fishtail' else MAST_ASPECTS)[n]
    rs=SEMA[0]; rl=.07; ya=-(MAST_R+.13); PIVOT=(0,ya,0); lx,lz=polar(rs,LAMP_DEG)
    for q in(0,1,2):
        p=Part(q); seg={0:24,1:12,2:8}[q]
        for z in(0,lz): p.cyl((0,0,z-.07),(0,0,z+.07),MAST_R+.022,BLACK,seg=seg)        # heavy mast clamps
        p.box(-.085,.085,ya+.014,-MAST_R*.6,lz-.07,.085,BLACK,.035)                     # cast pivot bracket
        p.box(.02,lx+.03,-MAST_R-.06,-MAST_R+.02,lz-.06,lz+.06,BLACK,.025)              # lamp arm
        p.cyl((lx,ya+.025,lz),(lx,-MAST_R+.03,lz),rl+.03,BLACK,seg=seg)                 # lamp housing
        if q<2: p.cyl((lx,-MAST_R+.03,lz),(lx,-MAST_R+.06,lz),rl+.008,BLACK,seg=seg)
        for x in(-.055,.055): bolt(p,x,.05,ya+.014)
        motor_case(p,ya,0,1)
        p.finish(f'Body_LOD{q}')
    build_arm(kind,aspects,SEMA,1)
    mounts([('Pivot',PIVOT)])
    lens('1','C',(lx,ya+.024,lz),rl)
def red_lamp(p,y_back,z,r,L):
    """A plain hooded lamp, for a semaphore head that can only ever show red. y_back is the back of its case."""
    n={0:24,1:12,2:8}[p.q]; yf=y_back-.11
    p.cyl((0,yf,z),(0,y_back,z),r+.028,BLACK,seg=n)
    if p.q<2: p.cyl((0,yf+.002,z),(0,yf-.016,z),r+.016,BLACK,r2=r+.012,seg=n)      # bezel
    hood(p,0,yf,z,r+.022,L)
    return (0,yf-.017,z)                               # in front of the bezel, which is a solid disc
def build_semaphore_lamp():
    """Stands in for a mast arm that would only ever show red. Origin = mount point, where the arm's pivot would be."""
    rl=SEMA[1]; y_back=-(MAST_R+.05)
    for q in(0,1,2):
        p=Part(q); seg={0:24,1:12,2:8}[q]
        p.cyl((0,0,-.07),(0,0,.07),MAST_R+.022,BLACK,seg=seg)                        # mast clamp
        p.box(-.055,.055,y_back-.01,-MAST_R*.6,-.06,.06,BLACK,.02)
        at=red_lamp(p,y_back,0,rl,.18)
        p.finish(f'Body_LOD{q}')
    lens('1','R',at,rl)
def beam_clamp(p,z):
    """Holds a tunnel semaphore to the bracket's beam: a plate on each face of it, drawn together by two bolts."""
    for y in(-.068,.05): p.box(-.09,.09,y,y+.018,z-.03,z+.03,STEEL,.004)
    if p.q==0:
        for x in(-.068,.068):
            p.cyl((x,-.068,z),(x,.068,z),.007,STEEL,seg=6)
            for y in(-.068,.068): screw(p,(x,y,z),(0,1 if y>0 else -1,0),.014,.013)
def build_semaphore_dwarf(n,arms=1,plain=()):
    """Short post with ball finial and flange, after the Campbell Hall dwarf semaphore. With two arms the post is taller
    and each arm has its own lamp; the upper arm and lamp are the Top head. In a tunnel there is no post: each head is
    clamped to the beam of the wall bracket, which Rendering/WallBracket.cs puts where the post would be."""
    global PIVOT
    aspects=DWARF_ASPECTS[n]; rs=SEMA_DWARF[0]; rl=.06; ya=-.12; step=1.05
    heads=[.56+step*i for i in range(arms)][::-1]; top=heads[0]; tags={1:[''],2:['Top','Bottom'],3:['Top','Middle','Bottom']}[arms]
    lamps=[(polar(rs,LAMP_DEG)[0],polar(rs,LAMP_DEG)[1]+z) for z in heads]
    for q in(0,1,2):
        p=Part(q); seg={0:24,1:12,2:8}[q]
        if TUNNEL:
            for z in heads: beam_clamp(p,z+.2); beam_clamp(p,z-.275)
        else:
            foundation(p,.24)
            p.cyl((0,0,0),(0,0,.045),.17,BLACK,seg=seg)
            if q<2: p.cyl((0,0,.045),(0,0,.12),.11,BLACK,r2=.07,seg=seg)
            if q==0:
                for k in range(4): a=k*pi/2+pi/4; p.cyl((.135*cos(a),.135*sin(a),.04),(.135*cos(a),.135*sin(a),.07),.017,STEEL,seg=6)
            p.cyl((0,0,.02),(0,0,top+.22),.068,BLACK,seg=seg)
            p.cyl((0,0,top+.19),(0,0,top+.23),.088,BLACK,seg=seg)
            if q<2: bmesh.ops.create_icosphere(p.bm,subdivisions=2 if q==0 else 1,radius=.075,matrix=Matrix.Translation((0,0,top+.28)))
        for z,(lx,lz) in zip(heads,lamps):
            if heads.index(z) in plain:
                p.box(-.05,.05,-.085,-.03,z-.055,z+.055,BLACK,.02); red_lamp(p,-.08,z,SEMA_DWARF[1],.13)
                continue
            p.box(-.075,.075,ya+.014,-.02,z-.085,z+.085,BLACK,.035); motor_case(p,ya,z,.75)
            p.cyl((lx,ya+.025,lz),(lx,.04,lz),rl+.03,BLACK,seg=seg); p.box(0,lx,-.045,.045,lz-.055,lz+.055,BLACK,.025)
        for f in p.bm.faces:
            if not TUNNEL and f.calc_center_median().z>top+.23: f.material_index=BLACK
        p.finish(f'Body_LOD{q}')
    for i,(z,tag,(lx,lz)) in enumerate(zip(heads,tags,lamps)):
        if i in plain:
            lens(str(i+1),'R',(0,-.207,z),SEMA_DWARF[1]); continue
        # Only the lowest head can show restricting, so the arm above it has no lunar roundel.
        own=DWARF_ASPECTS['3'] if tag in('Top','Middle') and 'Restricting' in aspects else aspects
        PIVOT=(0,ya,z); build_arm('Square',own,SEMA_DWARF,.72,tag); mounts([('Pivot'+('_'+tag if tag else ''),PIVOT)])
        lens(str(i+1),'C',(lx,ya+.024,lz),rl)

MODELS={}
def A(kind,name,fn,*a): MODELS[name]=(kind,fn,a)
for n in(1,2,3): A('Masts',f'Mast_{n}Head',build_mast,n)
for n,v in enumerate(('R','YR','GYR','GYRL'),1): A('Heads',f'Head_{n}Light',build_head,v)
for v in('GYR','YR','RL','GYRL'): A('Dwarfs',f'Dwarf1_{v}',build_dwarf,[v])
for v in('GYR_GYR','GYR_R'): A('Dwarfs',f'Dwarf2_{v}',build_dwarf,v.split('_'))
A('Parts','NumberPlate_Blank',build_plate)
for n in(1,2): A('Semaphore',f'SemaphoreMast_{n}Head',build_semaphore_mast,n)
A('Masts','Mast_Bracket',build_bracket)
for n in(1,2,3): A('Masts',f'Doll_{n}Head',build_doll,n)
A('Masts','Doll_Marker',build_marker)
A('Signs','Sign_YardLimit',build_yardlimit)
for v in('L','D'): A('Parts',f'Marker_{v}',build_marker_plate,v)
A('Signs','Sign_EndOfTrack',build_endoftrack)
for v in('Single','Dual','Diamond'): A('Signs',f'Sign_Speed{v}',build_speed,v)

A('Searchlight','Searchlight_Head',build_searchlight)
for n in(1,2): A('Searchlight',f'Searchlight_Dwarf{n}',build_searchlight_dwarf,n)
for c in CPL_SETS: A('CPL',f'CPL_Head_{c}',build_cpl,c)
for v in('M','LM','MR','LMR'): A('CPL',f'CPL_SpeedBar_{v}',build_cpl_bar,v)
A('CPL','CPL_Mast',build_cpl_mast)
A('PRR','PRR_Head_Top',build_prr_head,False)
A('PRR','PRR_Head_Bottom',build_prr_head,True)
for v in('Mast','Dwarf'): A('PRR',f'PRR_Lamp_{v}',build_prr_lamp,v)
A('PRR','PRR_Dwarf1',build_prr_dwarf1)
A('PRR','PRR_Dwarf2',build_prr_dwarf2)
for c in CPL_SETS:
    for t,b in(('',''),('M',''),('','M'),('M','M'),('LMR','LMR')): A('CPL',f'CPL_Dwarf_{c}_{t or "0"}_{b or "0"}',build_cpl_dwarf,c,t,b)
for v in('Square','Pointed','Fishtail'):
    for n in('2','3','4'): A('Semaphore',f'Semaphore_{v}_{n}Aspect',build_semaphore,v,n)
for n in('2','3','4'): A('Semaphore',f'Semaphore_Dwarf_{n}Aspect',build_semaphore_dwarf,n)
A('Semaphore','Semaphore_Dwarf2_4Aspect',build_semaphore_dwarf,'4',2)

if __name__=='__main__':
    rep={}
    for n,(k,fn,a) in MODELS.items():
        reset(); fn(*a)
        for d in(f'{OUT}/Unity/{k}',f'{OUT}/Blender/{k}'): os.makedirs(d,exist_ok=True)
        bpy.ops.export_scene.fbx(filepath=f'{OUT}/Unity/{k}/US_{n}.fbx',object_types={'MESH','EMPTY'},apply_scale_options='FBX_SCALE_ALL',
            axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=False,bake_anim=False,path_mode='STRIP')
        def tri(o): return sum(len(p.vertices)-2 for p in o.data.polygons)
        M=[o for o in bpy.data.objects if o.type=='MESH']
        rep[n]=dict(kind=k,**{f'lod{q}':sum(tri(o) for o in M if o.name.endswith(f'LOD{q}') or o.name.startswith('Lens')) for q in(0,1,2)},
            lenses=[o.name for o in M if o.name.startswith('Lens')],height=round(max((o.matrix_world@v.co).z for o in M for v in o.data.vertices),2))
        for o in bpy.data.objects:
            if o.name.endswith(('LOD1','LOD2')): o.hide_set(True); o.hide_render=True
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/Blender/{k}/US_{n}.blend',relative_remap=True,compress=True)
    json.dump(rep,open(OUT+'/models.json','w'),indent=1)
    for n,r in rep.items(): print(n,r['lod0'],r['lod1'],r['lod2'],r['height'],r['lenses'])
