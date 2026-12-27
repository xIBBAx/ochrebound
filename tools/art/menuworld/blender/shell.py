# shell.py -- <greybox.blend> <out.npz> : the blockout as one closed, seen-only shell with a texture atlas (Unity coordinates)
# Every polygon is cut into cells no wider than a share of their distance from the eye, cells no eye can ever see are dropped,
# the rest are packed flat (no stretching: one density for each cell, set by its distance).
import bpy, sys, json, math, os, random
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; here=os.path.dirname(os.path.abspath(__file__)); N=json.load(open(here+'/nodes.json')); SH=int(a[2]) if len(a)>2 else 4096; SIZE=2*SH; random.seed(3); np.random.seed(3)
bpy.ops.wm.open_mainfile(filepath=a[0]); dg=bpy.context.evaluated_depsgraph_get()
V=['wander','story','options','sound','films']; E=[np.array(N[v]['eye']) for v in V]; hub=E[0]
path=json.load(open(here+'/path.json')) if os.path.exists(here+'/path.json') else {'ways':[]}
P=E+[np.array(w) for w in path['ways']]
eyes=[e for e in P]
eyes+=[np.array(m) for m in path['mixes']] if 'mixes' in path else [(np.array(E)*w[:,None]).sum(0)+np.random.uniform(-.12,.12,3) for w in np.random.dirichlet([.45]*len(E),60)]      # turns broken off half way: the menu's own blend of the five eyes
polys=[]; low=set(); spur=set(); yard=set()                                                       # (group, [corner xyz], normal, material); low: what the row of houses hides of the long aqueduct
for g,cl_ in(('near','near'),('mid','mid'),('ext','ext'),('ext','yard')):
    for o in bpy.data.collections[cl_].objects:
        if o.name.startswith('crown'): continue
        me=o.evaluated_get(dg).to_mesh(); M=o.matrix_world; MN=M.to_3x3().inverted().transposed()
        for f in me.polygons:
            c=[M@me.vertices[i].co for i in f.vertices]; n=(MN@f.normal).normalized()
            if o.name.startswith('spurlow'): low.add(len(polys))
            if o.name.startswith('spur'): spur.add(len(polys))
            if o.name.startswith('yard'): yard.add(len(polys))      # the yard behind the street's first arch: seen from along the street, never from its start
            polys.append((g,np.array([(p.x,p.z,p.y) for p in c]),np.array((n.x,n.z,n.y)),me.materials[f.material_index].name))
polys.append(('ext',np.array([(11.8,6.2,.02),(21.9,6.2,.02),(21.9,11.0,.02),(11.8,11.0,.02)]),np.array((0,0,-1.)),'card'))      # the oak's crown: a painted card on the street's own plane
print('polygons',len(polys))
def tree(keep):
    vv=[];ff=[]
    for i,(g,c,n,m) in enumerate(polys):
        if keep(i,g): b=len(vv); vv+= [tuple(p) for p in c]; ff.append(tuple(range(b,b+len(c))))
    return BVHTree.FromPolygons(vv,ff,epsilon=0.0)
HERE=tree(lambda i,g:True); AWAY=tree(lambda i,g:g!='ext')      # at the start of the street, and anywhere else along it, where its houses stay behind
def clip(poly,ax,lo,hi):                                                 # polygon in 2D between two lines
    for s,k in((1,lo),(-1,-hi)):
        out=[]
        for i in range(len(poly)):
            p,q=poly[i],poly[(i+1)%len(poly)]; dp,dq=s*p[ax]-k,s*q[ax]-k
            if dp>=0: out.append(p)
            if (dp>=0)!=(dq>=0): t=dp/(dp-dq); out.append(p+(q-p)*t)
        poly=out
        if len(poly)<3: return []
    return poly
cells=[]
def seen(c,n,T):
    ctr=c.mean(0); pts=[ctr]+[ctr+((c[i]*(1-k)+c[(i+1)%len(c)]*k)-ctr)*s for s in(.985,.92,.75,.5,.25) for i in range(len(c)) for k in(0,.25,.5,.75)]
    for e in eyes:
        for p in pts:
            d=e-p; L=np.linalg.norm(d)
            if L<1e-6: continue
            s=float(d@n)
            q=p+n*(1e-3 if s>0 else -1e-3)
            if T.ray_cast(Vector(q),Vector(d/L),L-2e-3)[0] is None: return True
    return False
def cut(g,c,n,m,u,v,o,lo_=False,depth=0):
    q=np.stack([(c-o)@u,(c-o)@v],1); lo,hi=q.min(0),q.max(0); ext=hi-lo; ctr=c.mean(0)
    near=min(np.linalg.norm(np.maximum(np.maximum(c.min(0)-e,e-c.max(0)),0)) for e in P)
    lim=max(.35,.55*max(near,.4))
    ax=int(np.argmax(ext))
    if ext[ax]>lim*1.5 and depth<14:
        mid=(lo[ax]+hi[ax])/2
        for a0,b0 in((lo[ax]-1,mid),(mid,hi[ax]+1)):
            r=clip([x for x in q],ax,a0,b0)
            if len(r)>=3: r=np.array(r); cut(g,o+r[:,:1]*u+r[:,1:]*v,n,m,u,v,o,lo_,depth+1)
        return
    if ext.min()<1e-5: return
    if seen(c,n,HERE) or (g!='ext' and seen(c,n,AWAY)):
        ds=[e-ctr for e in P]; cosm=max(abs(float(d@n))/max(np.linalg.norm(d),1e-6) for d in ds)
        cells.append((g,c,n,m,q-lo,ext,max(near,.45)/max(.12,cosm)**.5/(1.8 if m=='card' else 1),lo_))      # leaves are cut out by their paint: finer
for i,(g,c,n,m) in enumerate(polys):
    e=c[1]-c[0]; k=1
    while np.linalg.norm(e)<1e-6 and k<len(c)-1: k+=1; e=c[k]-c[0]
    if np.linalg.norm(e)<1e-6 or np.linalg.norm(n)<.5: continue
    u=e/np.linalg.norm(e); v=np.cross(n,u); cut(g,c,n,m,u,v,c[0],(i in low)+2*(i in spur)+4*(i in yard))
print('cells seen',len(cells))
def pack(rho,ids,SIZE,SH):                                                # shelves, tallest first; 3 px of gutter all round
    G=3; it=[]
    for i in ids:
        cl=cells[i]; d=rho/cl[6]; w,h=cl[5]*d; w=max(2,math.ceil(w))+2*G; h=max(2,math.ceil(h))+2*G; r=h>w; it.append((min(w,h),max(w,h),i,r,d))
    it.sort(key=lambda t:-t[0]); x=y=row=0; out={}
    for h,w,i,r,d in it:
        if w>SIZE: return None
        if x+w>SIZE: x=0; y+=row; row=0
        if y+h>SH: return None
        row=max(row,h); out[i]=(x+G,y+G,r,d); x+=w
    return out
def fit(ids,W,H):
    lo,hi=50.,9000.
    for _ in range(24):
        m=(lo+hi)/2
        if pack(m,ids,W,H): lo=m
        else: hi=m
    return lo,pack(lo,ids,W,H)
# two pages on one canvas: the loggia (painted at twice the size it ships at), and under it all that stands out in the street
near=[i for i,c in enumerate(cells) if c[0]=='near' and c[1][:,2].max()<=-7.0]; out=[i for i in range(len(cells)) if i not in set(near)]
lo,at=fit(near,SIZE,SH); l2,a2=fit(out,SIZE//2,SH//2); at.update({i:(x,y+SH,r,d) for i,(x,y,r,d) in a2.items()}); PAGE=[0]*len(cells)
for i in out: PAGE[i]=1
print('px per radian: loggia %.0f (half that shipped), street %.0f'%(lo,l2),len(near),len(out)); SH0=SH; SH=SH+SH//2
VX=[];UV=[];NR=[];TR=[];GR=[];PG=[];IS=[];LW=[]; SP=[]; YD=[]; names=['near','mid','ext']; mats=sorted({c[3] for c in cells}); MT=[]
for i,(g,c,n,m,q,ext,near,lo_) in enumerate(cells):
    x,y,r,d=at[i]; b=len(VX); t=q*d+.5
    if r: t=t[:,::-1]
    for p,w in zip(c,t): VX.append(p); UV.append(((x+w[0])/SIZE,(y+w[1])/SH)); NR.append(n); IS.append(i)
    for k in range(1,len(c)-1): TR.append((b,b+k,b+k+1)); GR.append(names.index(g)); PG.append(PAGE[i]); LW.append(lo_&1); SP.append((lo_>>1)&1); YD.append(lo_>>2); MT.append(mats.index(m))
far=[]                                                                    # the far shapes keep their own triangles
fv=[];ft=[]
for o in bpy.data.collections['far'].objects:
    me=o.evaluated_get(dg).to_mesh(); M=o.matrix_world; b=len(fv); fv+=[(p.x,p.z,p.y) for p in (M@v.co for v in me.vertices)]
    for f in me.polygons:
        for k in range(1,len(f.vertices)-1): ft.append((b+f.vertices[0],b+f.vertices[k],b+f.vertices[k+1]))
np.savez_compressed(a[1],v=np.float32(VX),uv=np.float32(UV),n=np.float32(NR),tri=np.int32(TR),group=np.int8(GR),page=np.int8(PG),island=np.int32(IS),mat=np.int8(MT),low=np.bool_(LW),spur=np.bool_(SP),yard=np.bool_(YD),mats=np.array(mats),size=SIZE,height=SH,density=lo,far_v=np.float32(fv),far_t=np.int32(ft),eyes=np.float32(eyes))
print('verts',len(VX),'tris',len(TR),'far tris',len(ft),{names[k]:GR.count(k) for k in range(3)})
