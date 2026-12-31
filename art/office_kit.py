"""SaaSGame office kit. Builds every model in glTF space (x right, y up, z depth), metres."""
import bpy, math, sys, os
from mathutils import Vector, Matrix
OUT=sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'out'
def lin(h):
    h=h.lstrip('#'); c=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return [x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in c]+[1]
PAL={ # name: colour, roughness, metallic
 'Light oak':('#D8B488',.55,0),'Oak edge':('#C39C6C',.6,0),'Warm white':('#EEF0F1',.5,0),'Light grey':('#C6CBD1',.55,0),
 'Graphite':('#34383F',.55,.1),'Dark mesh':('#25282D',.8,0),'Rubber':('#1E2024',.85,0),'Aluminium':('#B9BFC6',.35,.6),
 'Felt grey':('#5B626C',.95,0),'Calm blue':('#5B8DC4',.55,0),'Black glass':('#14171C',.12,0),'Matte black':('#24272C',.6,.15),
 'Vent dark':('#15171A',.9,0),'Fabric grey':('#AEB4BB',.95,0),'Fabric light':('#C9CDD1',.95,0),'Leaf':('#4F8A4C',.6,0),'Leaf light':('#6FA85D',.6,0),
 'Soil':('#4A382B',1,0),'Ceramic':('#F2F1ED',.35,0),'Lamp glow':('#FFE3B0',.6,0),'Status blue':('#7FB4EA',.5,0),'Paper':('#F7F6F2',.9,0),'Coffee':('#3A2418',.4,0),
 'ScreenFace':('#152940',.25,0),'ScreenFaceChart':('#152940',.25,0)}
M={}
def mat(n):
    if n in M: return M[n]
    c,r,m=PAL[n]; x=bpy.data.materials.new(n); x.use_nodes=True; b=x.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value=lin(c); b.inputs['Roughness'].default_value=r; b.inputs['Metallic'].default_value=m
    if n in('Lamp glow','Status blue'): b.inputs['Emission Color'].default_value=lin(c); b.inputs['Emission Strength'].default_value=1.0
    M[n]=x; return x
def G(p): return Vector((p[0],-p[2],p[1]))
parts=[]
def finish(o,m,bev=0,seg=2,smooth=True):
    o.data.materials.clear(); o.data.materials.append(mat(m))
    if bev>0:
        d=o.modifiers.new('b','BEVEL'); d.width=bev; d.segments=seg; d.limit_method='ANGLE'; d.angle_limit=math.radians(40); d.harden_normals=False
    if smooth:
        for f in o.data.polygons: f.use_smooth=True
    parts.append(o); return o
def rot(rx=0,ry=0,rz=0): # degrees about glTF x,y,z
    r=math.radians; C=Matrix(((1,0,0),(0,0,-1),(0,1,0)))
    R=Matrix.Rotation(r(ry),3,'Y')@Matrix.Rotation(r(rx),3,'X')@Matrix.Rotation(r(rz),3,'Z')
    return (C@R@C.inverted()).to_4x4()
def box(c,s,m,bev=.006,r=(0,0,0),seg=2):
    bpy.ops.mesh.primitive_cube_add(size=1); o=bpy.context.object
    o.data.transform(Matrix.Diagonal((s[0],s[2],s[1],1))); o.matrix_world=Matrix.Translation(G(c))@rot(*r)
    return finish(o,m,min(bev,min(s)*.49),seg)
def cyl(c,rad,h,m,axis='y',v=20,bev=.003,r2=None,r=(0,0,0)):
    bpy.ops.mesh.primitive_cone_add(vertices=v,radius1=rad,radius2=rad if r2 is None else r2,depth=h); o=bpy.context.object
    A={'y':(0,0,0),'x':(0,0,-90),'z':(90,0,0)}[axis]
    o.matrix_world=Matrix.Translation(G(c))@rot(*r)@rot(*A)
    return finish(o,m,bev,2)
def tube(pts,rad,m,v=10):
    cu=bpy.data.curves.new('t','CURVE'); cu.dimensions='3D'; cu.bevel_depth=rad; cu.bevel_resolution=max(1,v//4); cu.use_fill_caps=True
    s=cu.splines.new('POLY'); s.points.add(len(pts)-1)
    for q,p in zip(s.points,pts): q.co=(*G(p),1)
    o=bpy.data.objects.new('t',cu); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active=o
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.ops.object.convert(target='MESH'); return finish(bpy.context.object,m)
def poly(verts,faces,m,uv=None,smooth=False,solid=0,bev=0):
    me=bpy.data.meshes.new('p'); me.from_pydata([G(v) for v in verts],[],faces); me.update()
    if uv:
        l=me.uv_layers.new(name='UVMap')
        for lp in me.loops: l.data[lp.index].uv=uv[lp.vertex_index]
    o=bpy.data.objects.new('p',me); bpy.context.collection.objects.link(o)
    if solid:
        d=o.modifiers.new('s','SOLIDIFY'); d.thickness=solid; d.offset=0
    return finish(o,m,bev,2,smooth)
def slab(outline,y0,y1,m,bev=.006): # outline in x,z, extruded in y
    n=len(outline); vs=[(x,y0,z) for x,z in outline]+[(x,y1,z) for x,z in outline]
    fs=[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[(i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n)]
    o=poly(vs,fs,m,smooth=True,bev=bev)
    import bmesh; b=bmesh.new(); b.from_mesh(o.data); bmesh.ops.recalc_face_normals(b,faces=b.faces); b.to_mesh(o.data); b.free(); return o
def rrect(w,d,r,n=5,cx=0,cz=0):
    out=[]
    for sx,sz,a0 in((1,1,0),(-1,1,90),(-1,-1,180),(1,-1,270)):
        for i in range(n+1):
            a=math.radians(a0+90*i/n); out.append((cx+sx*(w/2-r)+r*math.cos(a),cz+sz*(d/2-r)+r*math.sin(a)))
    return out
def screen(x0,x1,y0,y1,zf,m,seg=1,span=None):
    """zf(x)->z of the visible face, seen from -z. u runs from +x to -x across span."""
    a,b=span or(x0,x1); vs=[];uv=[];fs=[]
    for i in range(seg+1):
        x=x0+(x1-x0)*i/seg; u=(b-x)/(b-a)
        vs+=[(x,y0,zf(x)),(x,y1,zf(x))]; uv+=[(u,0),(u,1)]
    for i in range(seg): k=2*i; fs.append((k,k+1,k+3,k+2))
    return poly(vs,fs,m,uv)
def save(name,k=1,turn=False):
    """turn: front ends up at -z, the side the game treats as the front of placed items."""
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]; bpy.ops.object.convert(target='MESH')
    for o in parts:
        o.data.transform(o.matrix_world); o.matrix_world=Matrix.Identity(4)
        if not o.data.uv_layers: o.data.uv_layers.new(name='UVMap')
        else: o.data.uv_layers[0].name='UVMap'
    bpy.ops.object.join(); o=bpy.context.object; o.name=name; o.data.name=name
    if turn or k!=1: o.data.transform(Matrix.Rotation(math.pi if turn else 0,4,'Z')@Matrix.Scale(k,4))
    bpy.ops.object.shade_auto_smooth(angle=math.radians(35)); bpy.ops.object.convert(target='MESH')
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,name+'.glb'),use_selection=True,export_format='GLB',export_yup=True,export_apply=True,export_animations=False)
    tri=sum(len(p.vertices)-2 for p in o.data.polygons); xs=[v.co for v in o.data.vertices]
    print(f'KIT {name:16} tri={tri:6} x[{min(v.x for v in xs):.2f},{max(v.x for v in xs):.2f}] y[{min(v.z for v in xs):.2f},{max(v.z for v in xs):.2f}] z[{min(-v.y for v in xs):.2f},{max(-v.y for v in xs):.2f}]')
    bpy.data.objects.remove(o); parts.clear()
bpy.ops.wm.read_factory_settings(use_empty=True)

# ---------- desks (top surface y=.76) ----------
def top(w=1.16,d=.56): slab(rrect(w,d,.022),.732,.76,'Light oak',.005)
top()
for x in(-.55,.55):
    for z in(-.25,.25): box((x,.366,z),(.032,.732,.032),'Graphite',.004)
for z in(-.25,.25): box((0,.715,z),(1.08,.03,.022),'Graphite',.003)
for x in(-.55,.55): box((x,.715,0),(.022,.03,.48),'Graphite',.003)
save('desk_0')
top()
for x in(-.55,.55):
    for z in(-.25,.25): box((x,.366,z),(.034,.732,.034),'Graphite',.004)
    box((x,.715,0),(.022,.03,.48),'Graphite',.003)
for z in(-.25,.25): box((0,.715,z),(1.08,.03,.022),'Graphite',.003)
box((0,.52,.262),(1.0,.34,.012),'Felt grey',.004)      # modesty panel
box((.36,.36,.02),(.30,.44,.40),'Warm white',.008)      # pedestal
for i in range(3): box((.36,.50-i*.14,-.186),(.284,.128,.014),'Warm white',.005); box((.36,.545-i*.14,-.196),(.10,.008,.010),'Graphite',.002)
save('desk_1')
o=[]
N=14
for i in range(N+1): # contoured user edge (-z)
    x=-.44+.88*i/N; o.append((x,-.28+.045*math.sin(math.pi*i/N)**2))
arc=lambda cx,cz,a0:[(cx+.03*math.cos(math.radians(a0+18*i)),cz+.03*math.sin(math.radians(a0+18*i))) for i in range(6)]
slab([(-.55,-.28)]+o+[(.55,-.28)]+arc(.555,-.25,-90)+arc(.555,.25,0)+arc(-.555,.25,90)+arc(-.555,-.25,180),.734,.76,'Light oak',.006)
for x in(-.44,.44):
    box((x,.42,.03),(.075,.62,.05),'Graphite',.008); box((x,.20,.03),(.09,.32,.064),'Graphite',.008)
    box((x,.018,0),(.075,.036,.54),'Graphite',.012); box((x,.725,0),(.06,.022,.46),'Graphite',.004)
box((0,.712,.03),(.86,.04,.06),'Graphite',.006); box((0,.66,.17),(.70,.06,.12),'Graphite',.01)
box((.30,.728,-.235),(.10,.014,.03),'Matte black',.004)
save('desk_2')

# ---------- computers (sit on the desk, user at -z) ----------
def keyboard(x,z,w,body,key):
    box((x,.009,z),(w,.012,.115),body,.005); rows=4; cols=int(w/.032)
    for r in range(rows):
        for c in range(cols):
            if r==0 and 2<c<cols-3: continue
            box((x-w/2+.017+c*(w-.02)/cols+.004,.0175,z-.042+r*.028),((w-.02)/cols-.004,.007,.023),key,0)
    box((x,.0175,z-.042),((cols-6)*(w-.02)/cols-.004,.007,.023),key,0)
def mouse(x,z,m):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=8,radius=1); s=bpy.context.object
    s.data.transform(Matrix.Diagonal((.030,.050,.022,1))); s.matrix_world=Matrix.Translation(G((x,.012,z))); finish(s,m)
def mat_(x,z,w,d): slab(rrect(w,d,.012,4,x,z),0,.004,'Felt grey',0)
def monitor(cx,cy,w,h,z,face,bez,yaw=0,back='Graphite'):
    k=len(parts); box((cx,cy,z+.012),(w,h,.018),back,.006); box((cx,cy,z+.027),(w*.5,h*.45,.018),back,.008)
    screen(cx-w/2+bez,cx+w/2-bez,cy-h/2+bez,cy+h/2-bez,lambda x:z+.0022,face)
    if yaw:
        T=Matrix.Translation(G((cx,cy,z)))
        for p in parts[k:]: p.matrix_world=T@rot(0,yaw,0)@T.inverted()@p.matrix_world
# Every tier is split in two, so a desk can also carry a separately bought display.
def arm(xs,y,z):
    cyl((0,.012,z+.075),.045,.024,'Graphite'); cyl((0,y/2,z+.075),.013,y,'Graphite')
    for x in xs: tube([(0,y,z+.075),(x*.5,y,z+.085),(x,y,z+.045)],.011,'Graphite')
def base_small():
    mat_(0,-.13,.62,.20); keyboard(.03,-.135,.34,'Aluminium','Warm white'); mouse(-.225,-.135,'Warm white')
    box((-.40,.045,.09),(.15,.09,.17),'Aluminium',.016); box((-.40,.045,.0035),(.11,.05,.003),'Graphite',.001); box((-.352,.022,.002),(.010,.010,.003),'Status blue',.001)
def base_tower():
    mat_(0,-.13,.70,.21); keyboard(.03,-.135,.38,'Graphite','Felt grey'); mouse(-.245,-.135,'Graphite')
    box((-.475,.12,.06),(.115,.24,.26),'Matte black',.012)
    for i in range(6): box((-.475,.19-i*.022,-.0715),(.080,.008,.004),'Vent dark',.001)
    box((-.475,.035,-.0715),(.010,.010,.004),'Status blue',.001)
def base_mini():
    mat_(0,-.13,.74,.21); keyboard(.03,-.135,.40,'Matte black','Graphite'); mouse(-.26,-.135,'Matte black')
    box((.44,.055,.10),(.17,.11,.17),'Aluminium',.026); box((.44,.022,.0138),(.05,.006,.003),'Graphite',.001); box((.385,.022,.0138),(.008,.008,.003),'Status blue',.001)
def display_single():
    monitor(0,.292,.52,.31,.105,'ScreenFace',.010,0,'Aluminium')
    slab(rrect(.20,.15,.02,4,0,.135),0,.007,'Aluminium',.002); box((0,.085,.145),(.055,.16,.010),'Aluminium',.004,(6,0,0))
def display_twin(): # outer edges come toward the user
    arm((-.235,.235),.285,.09)
    monitor(.236,.300,.455,.275,.095,'ScreenFace',.007,11); monitor(-.236,.300,.455,.275,.095,'ScreenFace',.007,-11)
def display_ultrawide():
    W,cy,H=.86,.305,.30; R=.95
    zf=lambda x:.150-(R-math.sqrt(R*R-x*x)) # edges come toward the user
    SEG=16; v=[];f=[]
    for i in range(SEG+1):
        x=-W/2+W*i/SEG; z=zf(x); v+=[(x,cy-H/2,z),(x,cy+H/2,z),(x,cy+H/2,z+.02),(x,cy-H/2,z+.02)]
    for i in range(SEG):
        a,b=4*i,4*i+4
        for k in range(4): f.append((a+k,a+(k+1)%4,b+(k+1)%4,b+k))
    f+=[(0,3,2,1),(4*SEG,4*SEG+1,4*SEG+2,4*SEG+3)]
    o=poly(v,f,'Matte black',smooth=True,bev=.004)
    import bmesh; b=bmesh.new(); b.from_mesh(o.data); bmesh.ops.recalc_face_normals(b,faces=b.faces); b.to_mesh(o.data); b.free()
    zs=lambda x:zf(x)-.0015; e=W/2-.009
    screen(0,e,cy-H/2+.010,cy+H/2-.008,zs,'ScreenFace',8); screen(-e,0,cy-H/2+.010,cy+H/2-.008,zs,'ScreenFaceChart',8)
    cyl((0,.010,.205),.05,.020,'Graphite'); cyl((0,.15,.205),.014,.29,'Graphite'); tube([(0,.29,.205),(0,.305,.172)],.018,'Graphite')
for tier,(base,display) in enumerate(((base_small,display_single),(base_tower,display_twin),(base_mini,display_ultrawide))):
    base(); display(); save(f'pc_{tier}')
    base(); save(f'pc_base_{tier}')
# separately sold displays: single, wide, dual
for tier,display in enumerate((display_single,display_ultrawide,display_twin)): display(); save(f'monitor_{tier}')

# ---------- chairs (seat faces -z, back at +z) ----------
def chair(tier):
    n=5
    for i in range(n):
        a=math.radians(90+72*i); dx,dz=math.cos(a),math.sin(a)
        tube([(0,.085,0),(dx*.13,.075,dz*.13),(dx*.225,.055,dz*.225)],.014,'Graphite' if tier<2 else 'Aluminium')
        cyl((dx*.222,.024,dz*.222),.024,.030,'Rubber','x',14,.004,r=(0,-math.degrees(a),0))
    cyl((0,.10,0),.032,.06,'Graphite'); cyl((0,.23,0),.020,.26,'Aluminium'); box((0,.385,.01),(.20,.04,.20),'Graphite',.012)
    w=.42 if tier==0 else .48
    # seat pan, slightly waterfall
    slab(rrect(w,.44,.085,6,0,-.01),.405,.455,'Dark mesh',.020)
    # back: curved mesh shell in a frame
    H0,H1=(.53,.89) if tier==0 else (.52,1.03); bw=.40 if tier==0 else .46
    def P(u,t): # u -1..1, t 0..1
        ww=bw/2*(.86+.22*math.sin(math.pi*min(1,t*.9+.12))); y=H0+(H1-H0)*t
        return(u*ww,y,.205+.045*t+.03*math.sin(math.pi*t)*-1-.035*u*u*-1*-1)
    U,V=10,10; vs=[P(-1+2*i/U,j/V) for j in range(V+1) for i in range(U+1)]
    fs=[(j*(U+1)+i,j*(U+1)+i+1,(j+1)*(U+1)+i+1,(j+1)*(U+1)+i) for j in range(V) for i in range(U)]
    poly(vs,fs,'Dark mesh',smooth=True,solid=.010)
    rim=[P(-1,j/V) for j in range(V+1)]+[P(-1+2*i/U,1) for i in range(1,U+1)]+[P(1,1-j/V) for j in range(1,V+1)]+[P(1-2*i/U,0) for i in range(1,U+1)]
    tube(rim+[rim[1]],.012,'Graphite',8)
    tube([(0,.385,.08),(0,.40,.20),(0,.55,.235),(0,H0+.18,.232)],.020,'Graphite')
    if tier>=1:
        for s in(-1,1):
            tube([(s*.20,.40,.05),(s*.265,.45,.05),(s*.268,.62,.04)],.014,'Graphite'); box((s*.268,.635,-.01),(.055,.026,.24),'Rubber',.012)
        box((0,.66,.196),(.30,.07,.018),'Graphite',.009)
    if tier==2:
        tube([(0,1.0,.235),(0,1.12,.225)],.012,'Graphite'); box((0,1.165,.205),(.27,.12,.035),'Dark mesh',.017)
for t in range(3): chair(t); save(f'chair_{t}')

# ---------- room equipment ----------
box((0,0,0),(1.9,.96,.46),'Warm white',.10,seg=5)
for k in range(5): box((0,.482,-.13+k*.055),(1.55,.006,.016),'Light grey',.002)
box((0,-.30,.222),(1.62,.13,.04),'Vent dark',.012); box((0,-.375,.275),(1.66,.024,.16),'Warm white',.010,(28,0,0))
box((0,.10,.2305),(1.78,.006,.004),'Light grey',.001); box((.70,-.10,.232),(.14,.035,.004),'Status blue',.001)
save('cooler_wall')
box((0,.03,0),(1.10,1.90,.66),'Warm white',.05,seg=3); box((0,-.44,.335),(.98,.86,.02),'Light grey',.012); box((0,.70,.335),(.94,.36,.02),'Vent dark',.012)
for i in range(6): box((0,.835-i*.054,.348),(.90,.026,.022),'Light grey',.004,(24,0,0))
for i in range(12): box((0,-.12-i*.058,.348),(.86,.020,.010),'Graphite',.003)
box((0,.28,.336),(.34,.15,.016),'Graphite',.012); box((-.05,.28,.346),(.16,.07,.004),'Black glass',.002); box((.11,.28,.346),(.03,.03,.004),'Status blue',.002)
for x in(-.42,.42):
    for z in(-.24,.24): cyl((x,-.955,z),.045,.07,'Rubber')
save('cooler_floor')
def rack(w,h,d,name,fans):
    t=.028
    for x in(-w/2+t/2,w/2-t/2):
        for z in(-d/2+t/2,d/2-t/2): box((x,h/2+.02,z),(t,h-.04,t),'Matte black',.004)
        box((x*1.0,h/2+.02,0),(.010,h-.08,d-.05),'Matte black',.002)
        for k in range(int(h/.16)): box((x+(.007 if x>0 else -.007),.12+k*.16,0),(.004,.020,d*.55),'Vent dark',.001)
    box((0,h-.018,0),(w,.036,d),'Matte black',.008); box((0,.055,0),(w,.036,d),'Matte black',.008); box((0,h/2+.02,-d/2+.012),(w-.05,h-.08,.008),'Vent dark',.001)
    for i in range(fans):
        for j in range(2): 
            x=(i-(fans-1)/2)*w*.42; z=(j-.5)*d*.42
            for q in range(4): box((x,h+.001,z-.045+q*.03),(w*.30,.004,.012),'Vent dark',.001)
    for x in(-w/2+.045,w/2-.045):
        box((x,h/2+.02,d/2-.045),(.018,h-.12,.012),'Graphite',.002)
    for x in(-w/2+.06,w/2-.06):
        for z in(-d/2+.07,d/2-.07): cyl((x,.018,z),.022,.036,'Rubber')
    # open frameless door swung flat would hide the servers, so only the slim frame is modelled
    for x in(-w/2+.010,w/2-.010): box((x,h/2+.02,d/2+.004),(.018,h-.06,.012),'Graphite',.003)
    for y in(.07,h-.02): box((0,y,d/2+.004),(w-.004,.018,.012),'Graphite',.003)
    save(name)
rack(.60,.80,.64,'rack_compact',2); rack(.68,1.94,.84,'rack_industrial',2)
def server(h,name,units):
    box((0,h/2,-.01),(.47,h,.46 if h<.05 else .56),'Matte black',.004); z=.222 if h<.05 else .272
    box((0,h/2,z),(.478,h*.94,.010),'Graphite',.003)
    n=6
    for r in range(units):
        y=h*(r+.5)/units
        for i in range(n): box((-.165+i*.056,y,z+.0065),(.050,h/units*.66,.006),'Vent dark',.001)
        for k in range(2): box((.185+k*.018,y,z+.0065),(.007,.007,.005),'Status blue',.001)
    save(name)
server(.044,'server_1u',1); server(.088,'server_2u',2)

# ---------- comfort ----------
import random
def plant():
    random.seed(4)
    cyl((0,.12,0),.105,.24,'Ceramic',v=28,bev=.010,r2=.135); cyl((0,.236,0),.122,.012,'Soil',v=28,bev=0)
    def leaf(a,tilt,L,y,m,sc=1):
        n=9; ca,sa=math.cos(a),math.sin(a); base=(ca*.02,.24,sa*.02); tip=(ca*tilt*.12,y,sa*tilt*.12); tube([base,(ca*.03,(.24+y)/2+.03,sa*.03),tip],.0055,'Leaf',6)
        vs=[];fs=[]
        for i in range(n+1):
            t=i/n; w=L*.40*math.sin(math.pi*min(1,t**.72))*(1 if i%2 else .80); r=tilt*.12+L*t*.62; dy=y+.05*math.sin(t*2.2)-.17*t*t*L/.25
            for s in(-1,0,1): vs.append((ca*r-sa*w*s,dy+abs(s)*.014,sa*r+ca*w*s))
        for i in range(n):
            for s in range(2): k=3*i+s; fs.append((k,k+1,k+4,k+3))
        poly(vs,fs,m,smooth=True,solid=.004)
    for i in range(11):
        a=i*2.399; leaf(a,.55+.35*random.random(),.17+.06*random.random(),.36+.26*(1-i/11)+.03*random.random(),'Leaf' if i%3 else 'Leaf light')
    save('plant')
plant()
def meeting():
    slab(rrect(1.60,.86,.035,5),.725,.76,'Light oak',.006)
    for x in(-.68,.68):
        for z in(-.34,.34): box((x,.362,z),(.04,.724,.04),'Graphite',.005)
        box((x,.70,0),(.03,.04,.66),'Graphite',.004)
    for z in(-.34,.34): box((0,.70,z),(1.34,.04,.03),'Graphite',.004)
    for x in(-.40,.40):
        for s in(-1,1):
            z0=s*.44
            for dx in(-.15,.15):
                for dz in(-.10,.12): tube([(x+dx*.85,.42,z0+dz*.8*s*1.0),(x+dx*1.1,0.008,z0+dz*1.15*s)],.011,'Graphite',8)
            slab(rrect(.40,.30,.08,6,x,z0),.415,.445,'Matte black',.013)
            vs=[];fs=[];U,V=8,5
            for j in range(V+1):
                for i in range(U+1):
                    u=-1+2*i/U;t=j/V; vs.append((x+u*.19*(1-.12*t),.50+.35*t,z0+s*(.115+.045*t-.035*u*u)))
            for j in range(V):
                for i in range(U): k=j*(U+1)+i; fs.append((k,k+1,k+U+2,k+U+1))
            poly(vs,fs,'Matte black',smooth=True,solid=.016); 
            for dx in(-.10,.10): tube([(x+dx,.43,z0+s*.10),(x+dx,.56,z0+s*.125)],.011,'Graphite',8)
    box((.10,.768,-.08),(.26,.012,.18),'Aluminium',.005,(0,12,0)); box((-.42,.764,.14),(.15,.006,.21),'Paper',.001,(0,-14,0)); cyl((-.12,.80,.20),.032,.075,'Ceramic'); save('meeting')
meeting()
def sofa():
    for x in(-.78,.78):
        for z in(-.22,.22): cyl((x,.06,z),.016,.12,'Oak edge',bev=0,r2=.022)
    box((0,.19,0),(1.72,.14,.56),'Fabric grey',.045,seg=4)
    for s in(-1,1): box((s*.375,.32,-.035),(.735,.17,.47),'Fabric light',.055,seg=4); box((s*.375,.60,.17),(.72,.40,.17),'Fabric light',.065,(-9,0,0),4); box((s*.80,.37,0),(.13,.38,.57),'Fabric grey',.050,seg=4)
    box((0,.47,.222),(1.66,.56,.10),'Fabric grey',.045,seg=4); box((-.55,.52,.03),(.30,.30,.10),'Calm blue',.045,(-16,14,8),4); save('sofa')
sofa()
def coffee():
    box((0,.03,0),(.30,.06,.36),'Graphite',.012); box((0,.25,-.08),(.30,.40,.20),'Aluminium',.018); box((0,.385,.03),(.30,.11,.24),'Graphite',.016)
    box((0,.385,.152),(.27,.075,.008),'Aluminium',.003); cyl((-.07,.385,.160),.022,.010,'Warm white','z'); cyl((.0,.385,.160),.010,.012,'Graphite','z'); cyl((.05,.385,.160),.010,.012,'Graphite','z'); box((.105,.385,.158),(.012,.012,.004),'Status blue',.001)
    cyl((0,.315,.075),.032,.04,'Aluminium'); tube([(0,.305,.075),(0,.300,.19)],.010,'Graphite'); box((0,.064,.09),(.22,.010,.15),'Aluminium',.003)
    cyl((0,.115,.075),.036,.085,'Ceramic',v=24,bev=.004,r2=.042); cyl((0,.156,.075),.036,.003,'Coffee',v=24,bev=0); tube([(.040,.140,.075),(.064,.130,.075),(.060,.095,.075),(.037,.090,.075)],.006,'Ceramic',6)
    for i in range(3): cyl((-.08+i*.08,.478,-.08),.034,.06,'Ceramic',v=20,r2=.038)
    save('coffee',.76,True)
coffee()

# ---------- remaining equipment ----------
def workstation():
    box((0,.245,0),(.21,.47,.44),'Aluminium',.022,seg=3); box((0,.245,.212),(.186,.435,.02),'Graphite',.010)
    for i in range(14): box((0,.075+i*.024,.2235),(.156,.010,.004),'Vent dark',.001)
    box((.060,.435,.2235),(.012,.012,.004),'Status blue',.001); box((-.03,.435,.2235),(.05,.008,.004),'Vent dark',.001)
    for x in(-.075,.075):
        for z in(-.16,.16): cyl((x,.006,z),.016,.012,'Rubber')
    save('workstation')
workstation()
def snack():
    box((0,.42,0),(.56,.80,.50),'Warm white',.018); box((0,.42,.252),(.50,.70,.012),'Graphite',.006); box((0,.42,.259),(.44,.64,.006),'Black glass',.002)
    for y in(.26,.44,.60):
        box((0,y,.264),(.42,.008,.004),'Aluminium',.001)
        for i in range(6): box((-.175+i*.07,y+.055,.2635),(.036,.085,.004),('Calm blue','Leaf light','Warm white')[i%3],.002)
    box((.225,.42,.268),(.012,.30,.014),'Aluminium',.004); box((0,.835,0),(.58,.030,.52),'Light oak',.006)
    for x in(-.255,.255): box((x,1.10,-.20),(.022,.50,.05),'Graphite',.004)
    for y in(1.08,1.34): box((0,y,-.12),(.55,.022,.24),'Light oak',.005)
    for i in range(4): cyl((-.18+i*.12,1.145,-.12),.036,.10,'Ceramic',v=18,bev=.006); cyl((-.18+i*.12,1.200,-.12),.033,.014,('Light oak','Graphite')[i%2],v=18,bev=.003)
    slab([(.13*math.cos(a*math.pi/9),.02+.09*math.sin(a*math.pi/9)) for a in range(18)],.850,.885,'Ceramic',.008)
    for x,z,c in((-.04,.0,'Leaf light'),(.045,.02,'Lamp glow'),(.0,.07,'Leaf')):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=14,ring_count=8,radius=.038); s=bpy.context.object; s.matrix_world=Matrix.Translation(G((x,.915,z))); finish(s,'Leaf light' if c=='Lamp glow' else c)
    box((-.18,1.375,-.12),(.10,.055,.12),'Calm blue',.006); box((.02,1.373,-.12),(.13,.050,.12),'Paper',.006); box((.18,1.373,-.12),(.09,.050,.12),'Light grey',.006)
    save('snack',1,True)
snack()
def board():
    for x in(-.50,.50): box((x,.86,0),(.03,1.62,.03),'Graphite',.005); box((x,.05,0),(.035,.035,.36),'Graphite',.008); [cyl((x,.02,z),.02,.03,'Rubber','x',14) for z in(-.15,.15)]
    box((0,.42,0),(.98,.025,.02),'Graphite',.004); box((0,1.17,0),(1.0,.98,.022),'Aluminium',.006); box((0,1.17,.012),(.96,.94,.006),'Paper',.002)
    for i in range(1,4): box((-.48+i*.24,1.13,.0158),(.004,.80,.002),'Light grey',0)
    for i in range(4): box((-.36+i*.24,1.575,.0158),(.14,.020,.002),'Graphite',0)
    cols=('Calm blue','Lamp glow2','Leaf light','Light grey'); 
    for i,n in enumerate((4,3,2,3)):
        for k in range(n): box((-.36+i*.24+(.02 if k%2 else -.02),1.47-k*.15,.0165),(.13,.095,.004),('Calm blue','Leaf light','Light grey','Light oak')[(i+k)%4],.001)
    box((0,.665,.04),(.50,.014,.06),'Aluminium',.004)
    for i in range(3): cyl((-.10+i*.09,.68,.045),.008,.07,('Calm blue','Graphite','Leaf')[i],'x',10)
    save('project_board',1,True)
board()
def kiosk():
    slab(rrect(.62,.42,.04),0,.03,'Graphite',.006); box((0,.50,-.05),(.09,.95,.05),'Graphite',.010); box((0,1.22,0),(.92,.56,.030),'Matte black',.010)
    box((0,1.22,.0158),(.88,.52,.003),'Black glass',.001); z=.0182
    for i,h in enumerate((.10,.16,.13,.22,.19,.26)): box((-.37+i*.055,1.06+h/2,z),(.034,h,.002),'Calm blue',0)
    for i in range(4): box((.20,1.40-i*.085,z),(.36-(i%2)*.07,.030,.002),('Status blue','Light grey','Leaf light','Light grey')[i],0)
    for i in range(3): box((-.36+i*.13,1.42,z),(.10,.045,.002),('Light grey','Leaf light','Light grey')[i],0)
    box((0,.80,.10),(.60,.025,.26),'Light oak',.006); box((0,.822,.12),(.32,.012,.11),'Aluminium',.004); box((0,.829,.115),(.29,.004,.075),'Graphite',.001)
    save('ops_kiosk',1,True)
kiosk()

# ---------- area lamps (replace desk lamp and headset) ----------
def floor_lamp():
    cyl((0,.012,0),.150,.024,'Graphite',v=40,bev=.006); cyl((0,.66,0),.011,1.28,'Graphite',v=16)
    cyl((0,.90,0),.017,.10,'Light oak',v=18,bev=.004)
    cyl((0,1.415,0),.165,.27,'Warm white',v=44,bev=.006,r2=.135)
    cyl((0,1.282,0),.150,.008,'Lamp glow',v=40,bev=0); cyl((0,1.549,0),.118,.006,'Lamp glow',v=40,bev=0)
    save('floor_lamp')
floor_lamp()
def wall_lamp():
    box((0,.13,-.008),(.085,.20,.016),'Graphite',.006); box((0,.13,-.040),(.022,.030,.060),'Graphite',.004)
    cyl((0,.13,-.105),.048,.21,'Warm white',v=32,bev=.006); cyl((0,.13,-.105),.0495,.018,'Light oak',v=32,bev=.002)
    cyl((0,.2365,-.105),.040,.004,'Lamp glow',v=28,bev=0); cyl((0,.0235,-.105),.040,.004,'Lamp glow',v=28,bev=0)
    save('wall_lamp')
wall_lamp()
