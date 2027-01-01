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
 'Steel':('#D5D9DD',.28,.5),'Mirror':('#C9DCE6',.10,.3),'Sage':('#8FAE95',.8,0),'Terracotta':('#D08A66',.8,0),'Mustard':('#E2B75A',.8,0),'Night blue':('#2F4A6B',.8,0),'Sky wash':('#BFD8E8',.9,0),
 'Rug blue':('#7D97B5',1,0),'Rug sand':('#DDD3C2',1,0),'Rug sage':('#A9BBA4',1,0),'Rug dark':('#4A5563',1,0),'Rug cream':('#F0EBE1',1,0),'Tile':('#E4E8EA',.35,0),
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
# An open cabinet with empty shelves: one shelf is .185 high and the first starts at .12.
# RackView.cs in the game uses the same two numbers to put the bought units on their shelves.
RU,RB=.185,.12
def rack(h,units,name):
    w,d,t=.58,.56,.03
    for x in(-w/2+.006,w/2-.006): box((x,h/2+.01,0),(.012,h-.06,d-.04),'Matte black',.002)
    for x in(-w/2+t/2,w/2-t/2):
        for z in(-d/2+t/2,d/2-t/2): box((x,h/2+.01,z),(t,h-.04,t),'Matte black',.004)
    box((0,h/2+.01,-d/2+.012),(w-.05,h-.08,.008),'Felt grey',0)
    top=RB+units*RU
    box((0,(top+h)/2,0),(w,h-top,d),'Matte black',.008); box((0,(RB+.03)/2+.005,0),(w,RB-.04,d),'Matte black',.008)
    for x in(-.22,.22):
        for z in(-.21,.21): cyl((x,.015,z),.022,.03,'Rubber')
    for x in(-w/2+.042,w/2-.042): box((x,(RB+top)/2,d/2-.028),(.020,top-RB,.008),'Aluminium',.001)
    for k in range(units+1):
        y=RB+k*RU
        for x in(-w/2+.042,w/2-.042): box((x,y-.004,0),(.050,.008,d-.07),'Graphite',.001)
        box((0,y-.004,.205),(w-.09,.008,.014),'Felt grey',.001); box((0,y-.004,-d/2+.030),(w-.09,.008,.014),'Graphite',.001)
    for x in(-.14,.14):
        for q in range(5): box((x,h-.004,-.12+q*.06),(.16,.006,.020),'Vent dark',0)
    save(name)
rack(.93,4,'rack_compact'); rack(1.65,8,'rack_industrial')
# Rack units: front face at +z, the left end (-x) stays free for the status light the game adds.
def unit(u,face='Light grey'):
    h=RU*u-.02
    box((0,h/2,0),(.47,h,.46),'Matte black',.004); box((0,h/2,.232),(.470,h,.012),face,.004)
    for x in(-.222,.222): box((x,h/2,.2415),(.010,h*.62,.007),'Aluminium',.002)
    return h
def bay(x,y,w,h,m='Light grey',tab='Calm blue'):
    box((x,y,.239),(w,h,.008),'Vent dark',.002); box((x,y,.2405),(w-.010,h-.010,.007),m,.002); box((x-w/2+.014,y,.242),(.008,h-.022,.006),tab,.001)
h=unit(1)
for i in range(3): bay(-.100+i*.100,h/2,.094,h-.040,'Graphite')
for q in range(4): box((.200,h/2-.036+q*.024,.240),(.022,.010,.006),'Vent dark',0)
save('unit_server_1u')
h=unit(2)
for r in range(3):
    for i in range(3): bay(-.100+i*.100,.066+r*.109,.094,.098,'Graphite')
for q in range(9): box((.200,.070+q*.026,.240),(.022,.010,.006),'Vent dark',0)
save('unit_server_2u')
h=unit(1,'Steel')
for i in range(6): bay(-.125+i*.058,h/2,.053,h-.028,'Warm white','Mustard')
save('unit_nas_1u')
h=unit(2,'Warm white')
box((.02,h*.68,.239),(.17,.090,.008),'Black glass',.004)
for i in range(4): box((-.030+i*.032,h*.68-.008,.2425),(.022,.040+i*.0,.004),'Sage',.001)
for q in range(5): box((.02,.050+q*.022,.239),(.30,.010,.006),'Vent dark',0)
save('unit_ups_2u')
h=unit(1,'Night blue')
for r in range(2):
    for i in range(8): box((-.120+i*.040,h/2-.030+r*.056,.239),(.032,.036,.008),'Black glass',.002)
for i,c in enumerate(('Mustard','Calm blue','Terracotta','Sage')):
    box((-.120+i*.080,h/2+.026,.2425),(.018,.018,.005),c,.001)
save('unit_switch_1u')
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

# ---------- decoration, kitchen and toilet ----------
def flat(pts,z,m): # filled outline in x,y that faces +z
    poly([(x,y,z) for x,y in pts],[tuple(range(len(pts)))],m)
def disc(cx,cy,r,z,m,a0=0,a1=360,n=28):
    flat([(cx+r*math.cos(math.radians(a0+(a1-a0)*i/n)),cy+r*math.sin(math.radians(a0+(a1-a0)*i/n))) for i in range(n+(a1-a0<360))],z,m)
def rect(x0,x1,y0,y1,z,m): flat([(x0,y0),(x1,y0),(x1,y1),(x0,y1)],z,m)
def painting(tier): # back on the wall at z=0, .54 x .74
    W,H=.54,.74; fr=('Light oak','Matte black','Light oak')[tier]; b=.022
    for x in(-W/2+b/2,W/2-b/2): box((x,H/2,.016),(b,H,.032),fr,.003)
    for y in(b/2,H-b/2): box((0,y,.016),(W,b,.032),fr,.003)
    box((0,H/2,.010),(W-.02,H-.02,.016),'Paper',0); z=.0190; x0,x1,y0,y1=-.195,.195,.085,.655
    if tier==0: # mountains
        rect(x0,x1,y0,y1,z,'Sky wash'); disc(.07,.50,.062,z+.0008,'Mustard')
        flat([(x0,y0),(x1,y0),(x1,.36),(.10,.44),(.02,.37),(-.08,.47),(x0,.34)],z+.0016,'Calm blue')
        flat([(x0,y0),(x1,y0),(x1,.25),(.06,.33),(-.05,.25),(x0,.30)],z+.0024,'Night blue')
        flat([(x0,y0),(x1,y0),(x1,.20),(.02,.16),(x0,.19)],z+.0032,'Sage')
    elif tier==1: # arches
        rect(x0,x1,y0,y1,z,'Rug cream')
        for k,(r,m) in enumerate(((.165,'Terracotta'),(.125,'Rug cream'),(.095,'Mustard'),(.058,'Rug cream'))):
            flat([(-r,y0+.05),(r,y0+.05)]+[(r*math.cos(math.radians(180*i/24)),.33+r*math.sin(math.radians(180*i/24))) for i in range(25)],z+.0008*(k+1),m)
        disc(.10,.575,.045,z+.0008,'Night blue')
    else: # calm composition
        rect(x0,x1,y0,y1,z,'Sage'); disc(-.05,.42,.13,z+.0008,'Rug cream'); disc(.06,.30,.11,z+.0016,'Calm blue'); disc(-.05,.42,.13,z+.0024,'Night blue',200,340)
        for i in range(3): rect(-.15,.15-.05*i,.150-i*.020,.158-i*.020,z+.0008,'Rug cream')
    save(f'painting_{tier}',1,True)
for t in range(3): painting(t)
def rug(tier): # 2.4 x 1.8
    W,D=2.34,1.74
    if tier==0:
        slab(rrect(W,D,.05,5),0,.012,'Rug dark',.003); slab(rrect(W-.10,D-.10,.04,5),.010,.0145,'Rug blue',0); slab(rrect(W-.34,D-.34,.03,5),.012,.0160,'Rug cream',0); slab(rrect(W-.38,D-.38,.03,5),.013,.0172,'Rug blue',0)
    elif tier==1:
        slab(rrect(W,D,.03,5),0,.012,'Rug sand',.003)
        for i in range(9): box((-W/2+.20+i*(W-.40)/8,.0125,0),(.045 if i%2 else .09,.004,D-.10),'Rug cream' if i%2 else 'Rug dark',0)
        for s in(-1,1):
            for i in range(29): box((s*(W/2+.012),.006,-D/2+.04+i*(D-.08)/28),(.05,.006,.014),'Rug cream',0)
    else:
        slab([(W/2*math.cos(math.pi*i/32),D/2*math.sin(math.pi*i/32)) for i in range(64)],0,.012,'Rug sage',.003)
        for k,(s,m) in enumerate(((.86,'Rug cream'),(.82,'Rug sage'),(.50,'Rug cream'),(.46,'Rug sage'))):
            slab([(s*W/2*math.cos(math.pi*i/32),s*D/2*math.sin(math.pi*i/32)) for i in range(64)],.008,.0140+.0012*k,m,0)
    save(f'rug_{tier}')
for t in range(3): rug(t)
def bookshelf(): # 1.16 x .34 x 1.72, stands against the back of its cells
    random.seed(11); z=-.10
    for x in(-.565,.565): box((x,.86,z),(.03,1.72,.32),'Light oak',.004)
    box((0,.86,z-.152),(1.10,1.68,.012),'Warm white',0); ys=(.05,.47,.88,1.29,1.705)
    for y in ys: box((0,y,z),(1.12,.028,.315),'Light oak',.004)
    for x in(-.28,.28): box((x,.26,z+.150),(.545,.385,.018),'Warm white',.004); box((x+(.19 if x<0 else -.19),.38,z+.166),(.10,.010,.012),'Graphite',.003)
    def books(x,end,y,hmax):
        while x<end-.05:
            w=random.uniform(.024,.046); h=random.uniform(.20,.30)*hmax/.30
            box((x+w/2,y+.014+h/2,z+.02),(w*.94,h,.20),random.choice(('Calm blue','Night blue','Terracotta','Mustard','Sage','Paper','Felt grey','Warm white')),.003); x+=w
    books(-.52,-.05,.47,.30); books(.18,.52,.88,.28); books(-.52,-.20,1.29,.30)
    for i,c in enumerate(('Felt grey','Calm blue')): box((.14+i*.26,.60,z+.02),(.22,.22,.24),c,.012); box((.14+i*.26,.62,z+.142),(.07,.022,.006),'Paper',.002)
    cyl((-.36,.96,z+.02),.055,.13,'Ceramic',v=24,bev=.006,r2=.07)
    for i in range(9):
        a=i*2.4; tube([(-.36,1.02,z+.02),(-.36+.05*math.cos(a),1.09+.02*(i%3),z+.02+.05*math.sin(a)),(-.36+.10*math.cos(a),1.07+.05*(i%3),z+.02+.09*math.sin(a))],.011,'Leaf' if i%2 else 'Leaf light',6)
    box((-.06,.955,z+.03),(.13,.12,.02),'Graphite',.004,(-8,0,0)); box((-.06,.956,z+.0415),(.105,.095,.003),'Mustard',.001,(-8,0,0))
    cyl((.10,1.375,z+.02),.05,.14,'Terracotta',v=24,bev=.01,r2=.03); cyl((.34,1.345,z+.02),.075,.08,'Ceramic',v=28,bev=.01,r2=.095)
    save('bookshelf',1,True)
bookshelf()
def kitchen(): # 1.76 x .56: fridge, worktop with sink, microwave, open shelf
    box((-.60,.86,-.01),(.54,1.68,.52),'Steel',.016); box((-.60,.03,0),(.50,.06,.46),'Graphite',.004)
    box((-.60,1.11,.256),(.53,1.15,.016),'Steel',.006); box((-.60,.285,.256),(.53,.46,.016),'Steel',.006)
    for y,h in((.96,.44),(.40,.16)): box((-.385,y,.278),(.018,h,.018),'Graphite',.005)
    box((-.72,1.38,.266),(.10,.13,.004),'Mustard',0,(0,0,4)); box((-.60,1.43,.266),(.08,.08,.004),'Calm blue',0,(0,0,-5))
    X,W=.285,1.19
    box((X,.45,-.015),(W,.78,.49),'Warm white',.006); box((X,.035,-.03),(W-.04,.07,.43),'Graphite',.003)
    for i in range(3):
        x=X-W/2+W*(i+.5)/3; box((x,.455,.236),(W/3-.010,.75,.018),'Warm white',.004); box((x,.800,.250),(.13,.012,.014),'Graphite',.003)
    slab(rrect(W+.02,.56,.012,3,X,0),.845,.880,'Light oak',.004)
    box((X,1.06,-.262),(W+.01,.36,.014),'Tile',.002)
    for i in range(1,8): box((X-W/2+W*i/8,1.06,-.2545),(.004,.36,.002),'Light grey',0)
    for y in(.97,1.06,1.15): box((X,y,-.2545),(W,.004,.002),'Light grey',0)
    sx=.16; box((sx,.882,.02),(.40,.008,.34),'Steel',.003); box((sx,.8868,.02),(.34,.003,.28),'Graphite',.001); cyl((sx,.889,.02),.022,.003,'Steel')
    tube([(sx,.88,-.185),(sx,1.12,-.185),(sx,1.165,-.150),(sx,1.165,-.070),(sx,1.12,-.045)],.011,'Graphite',10); cyl((sx+.07,.905,-.185),.011,.05,'Graphite')
    box((.64,1.005,-.07),(.44,.25,.34),'Matte black',.010); box((.595,1.005,.1015),(.31,.20,.006),'Black glass',.002); box((.800,1.045,.1015),(.07,.03,.004),'Status blue',.001)
    for i in range(3): box((.800,1.000-i*.03,.1015),(.07,.014,.004),'Graphite',.001)
    cyl((-.20,.965,-.03),.062,.16,'Warm white',v=28,bev=.012,r2=.048); tube([(-.14,1.02,-.03),(-.095,1.0,-.03),(-.10,.93,-.03),(-.14,.91,-.03)],.009,'Graphite',8); cyl((-.20,1.052,-.03),.012,.02,'Graphite')
    box((X,1.50,-.155),(W,.030,.23),'Light oak',.004)
    for x in(X-.50,X+.50): box((x,1.44,-.23),(.016,.11,.05),'Graphite',.003)
    for i in range(4): cyl((-.20+i*.095,1.557,-.15),.034,.08,('Ceramic','Calm blue','Ceramic','Mustard')[i],v=20,bev=.005,r2=.037)
    for i in range(4): cyl((.32,1.522+i*.011,-.15),.085-.004*i,.009,'Ceramic',v=28,bev=.003)
    cyl((.56,1.575,-.15),.045,.12,'Terracotta',v=22,bev=.006,r2=.055)
    for i in range(9):
        a=i*2.4; tube([(.56,1.62,-.15),(.56+.045*math.cos(a),1.70+.015*(i%3),-.15+.04*math.sin(a)),(.56+.10*math.cos(a),1.66+.05*(i%3),-.15+.07*math.sin(a))],.011,'Leaf' if i%2 else 'Leaf light',6)
    for i in range(2): cyl((.74+i*.075,1.57,-.15),.030,.11,('Light oak','Graphite')[i],v=20,bev=.004)
    save('kitchen',1,True)
kitchen()
def toilet(): # closed cabin 1.16 x 1.16 x 1.90 with its door at +z; the leaf is a separate model
    W,H,T=1.16,1.90,.045; e=W/2-T/2
    box((0,.010,0),(W,.020,W),'Tile',0)
    for i in range(1,4):
        box((-W/2+W*i/4,.0205,0),(.006,.002,W-.06),'Light grey',0); box((0,.0205,-W/2+W*i/4),(W-.06,.002,.006),'Light grey',0)
    box((-e,H/2,0),(T,H,W),'Warm white',.006); box((e,H/2,0),(T,H,W),'Warm white',.006); box((0,H/2,-e),(W-2*T+.01,H,T),'Warm white',.006)
    for s in(-1,1): box((s*.4775,H/2,e),(.205-T+.0,H,T),'Light oak',.005)
    for s in(-1,1):
        for i in range(3): box((s*(.420+i*.052),H/2,e+T/2+.003),(.006,H-.10,.006),'Oak edge',0)
    box((0,H-.10,e),(.80,.20,T),'Light oak',.005)
    for x in(-e,e): box((x,H+.008,0),(T+.014,.022,W+.014),'Graphite',.003)
    for z in(-e,e): box((0,H+.008,z),(W,.022,T+.014),'Graphite',.003)
    # WC sign above the door
    box((0,H-.10,e+T/2+.006),(.24,.135,.012),'Night blue',.006); z=e+T/2+.0135
    for a,b in(((-.085,.035),(-.066,-.035)),((-.066,-.035),(-.047,.015)),((-.047,.015),(-.028,-.035)),((-.028,-.035),(-.009,.035))): tube([(a[0],H-.10+a[1],z),(b[0],H-.10+b[1],z)],.0065,'Paper',6)
    tube([(.060+.034*math.cos(math.radians(50+26*i)),H-.10+.034*math.sin(math.radians(50+26*i)),z) for i in range(11)],.0065,'Paper',6)
    # bowl at the back left, basin and mirror at the back right
    slab(rrect(.30,.42,.13,7,-.27,-.22),.02,.36,'Ceramic',.02); slab(rrect(.35,.46,.16,7,-.27,-.21),.36,.40,'Warm white',.010); box((-.27,.60,-.465),(.36,.40,.13),'Ceramic',.020); box((-.27,.806,-.465),(.09,.010,.05),'Steel',.003)
    box((.27,.70,-.40),(.38,.13,.27),'Ceramic',.030); box((.27,.7655,-.38),(.27,.004,.17),'Light grey',.001); tube([(.27,.765,-.495),(.27,.90,-.495),(.27,.90,-.42)],.011,'Graphite',8); cyl((.27,.33,-.44),.030,.62,'Steel')
    box((.27,1.33,-e+T/2+.008),(.36,.56,.014),'Graphite',.004); box((.27,1.33,-e+T/2+.016),(.33,.53,.003),'Mirror',0); box((.27,1.65,-e+T/2+.03),(.36,.03,.05),'Lamp glow',.006)
    cyl((-.47,.62,-.10),.055,.10,'Paper','x',20); box((.46,1.05,-.05),(.05,.24,.22),'Steel',.010)
    save('toilet',1,True)
    # leaf: hinge on the origin, closed along +x seen from behind, front at -z after the turn
    box((-.385,.845,0),(.765,1.665,.034),'Night blue',.006); box((-.385,1.20,.0178),(.16,.62,.002),'Sky wash',0)
    for s in(-1,1): box((-.70,.86,s*.030),(.020,.16,.026),'Steel',.006); cyl((-.70,1.0,s*.018),.016,.010,'Steel','z')
    save('toilet_door',1,True)
toilet()
