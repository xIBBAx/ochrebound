# eastsolid.py : what stands out from the houses at the street's end (awnings, window boxes and their flowers, the shelf of pots, the balcony,
# climbing plants, the washing, pots, the bench, the fig), each a solid of its own. The first painting shows all of it, flat on the walls.
#   Every thing is one layer, listed from the back to the front: its outline in the painting, and the surfaces it is made of. Its paint is the painting's
#   own, laid from the painter's eye, so that from there nothing has changed. Taken off from the front to the back, each leaves the picture without
#   it: what stood behind it has its own paint filled in, and at the end the walls are bare.
#   peel(I) -> the bare painting, {name: rgba}; corners(name) -> triangles in the world.  'python eastsolid.py look' draws outlines and wires (/tmp/w/es_*.png)
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools']
import numpy as np,cv2,os,hashlib,pickle
R='/mnt/d/ochrebound-handoff/menu360/'; W_,H_=3840,2160
e=np.array([56.04,3.3,-7.3]); yw,pt,fv=[np.radians(q) for q in(64,-16,54)]
fw=np.array([np.sin(yw)*np.cos(pt),-np.sin(pt),np.cos(yw)*np.cos(pt)]); rt=np.array([np.cos(yw),0,-np.sin(yw)]); up=np.cross(fw,rt); th=np.tan(fv/2); AR=1.7778; PX=H_/2/th      # px of the painting for a metre one metre off
def ray(x,y):
    x,y=np.broadcast_arrays(np.asarray(x,float),np.asarray(y,float)); return fw+rt*((2*x/W_-1)*th*AR)[...,None]+up*((1-2*y/H_)*th)[...,None]
def px(P): v=np.asarray(P,float)-e; z=v@fw; return np.stack([(v@rt)/z/th/AR*.5*W_+.5*W_,.5*H_-(v@up)/z/th*.5*H_],-1)
# surfaces: how deep (m along the view) the painter's ray through a pixel meets them
def Z(z): return lambda x,y:(z-e[2])/ray(x,y)[...,2]
def X(k): return lambda x,y:(k-e[0])/ray(x,y)[...,0]
def Y(k): return lambda x,y:(k-e[1])/ray(x,y)[...,1]
def near(*f): return lambda x,y:np.min([q(x,y) for q in f],0)
def far(*f): return lambda x,y:np.max([q(x,y) for q in f],0)
def down(f,g,a,b): return lambda x,y:(lambda t:f(x,y)*(1-t)+g(x,y)*t)(np.clip((np.asarray(y,float)-a)/(b-a),0,1))      # f above line a, g below line b
def at(x,y,f): return e+ray(x,y)*np.asarray(f(x,y))[...,None]                                                      # the world's place of a pixel on a surface
def flat(x,y,f): t=float(f(x,y)); return lambda a,b:np.full(np.broadcast(np.asarray(a,float),np.asarray(b,float)).shape,t)      # a plane square to the view, through that place
# --- outlines
SAM=dict(np.load(R+'east/cut.npz'))
def poly(p,win,soft=.7):
    x0,y0,w,h=win; m=np.zeros((h,w),np.uint8)
    for q in (p if isinstance(p[0],list) else [p]): cv2.fillPoly(m,[np.round((np.array(q,float)-[x0,y0]-.5)*16).astype(np.int32)],255,cv2.LINE_AA,4)
    return cv2.GaussianBlur(m.astype(np.float32)/255,(0,0),soft)
def line(p,w_,win):
    x0,y0,w,h=win; m=np.zeros((h*4,w*4),np.uint8); cv2.polylines(m,[np.round((np.array(p,float)-[x0,y0])*4*16).astype(np.int32)],False,255,int(round(w_*4)),cv2.LINE_AA,4); return cv2.GaussianBlur(cv2.resize(m,(w,h),interpolation=cv2.INTER_AREA).astype(np.float32)/255,(0,0),.5)
def sam(n,win):
    x0,y0,w,h=win; a=SAM[n].astype(np.float32)/255; X0,Y0=SAM[n+'_at']; o=np.zeros((h,w),np.float32); u0,v0,u1,v1=max(x0,X0),max(y0,Y0),min(x0+w,X0+a.shape[1]),min(y0+h,Y0+a.shape[0]); o[v0-y0:v1-y0,u0-x0:u1-x0]=a[v0-Y0:v1-Y0,u0-X0:u1-X0]; return o
def guided(I,p,r=3,eps=6e-4):
    """the outline follows the painting's own edges (He, guided filter, in colour)"""
    I=I.astype(np.float32)/255; b=lambda a:cv2.blur(a,(2*r+1,)*2); mI=b(I); mp=b(p); cov=b(I*p[...,None])-mI*mp[...,None]; S=np.zeros(p.shape+(3,3),np.float32)
    for i in range(3):
        for j in range(3): S[...,i,j]=b(I[...,i]*I[...,j])-mI[...,i]*mI[...,j]+(eps if i==j else 0)
    a=np.linalg.solve(S,cov[...,None])[...,0]; c=mp-(a*mI).sum(-1); return np.clip((b(a)*I).sum(-1)+b(c),0,1)
def tidy(a,least=40,hole=30):
    """no crumbs, no pin holes"""
    k=(a>.5).astype(np.uint8); n,l,s,_=cv2.connectedComponentsWithStats(k); bad=np.isin(l,[i for i in range(1,n) if s[i,4]<least]); a=np.where(cv2.dilate(bad.astype(np.uint8),np.ones((5,5)))>0,np.where((k>0)&~bad,a,0),a)
    n,l,s,_=cv2.connectedComponentsWithStats(1-(a>.5).astype(np.uint8),connectivity=4); return np.where(np.isin(l,[i for i in range(1,n) if s[i,4]<hole]),1.,a)
class Layer:
    def __init__(s,n,box,mask,make,leaf=0,fill=True): s.n,s.box,s.mask,s.make,s.leaf,s.fill=n,box,mask,make,leaf,fill; s.win=(box[0],box[1],box[2]-box[0],box[3]-box[1])
    def alpha(s,I): x,y,w,h=s.win; return np.clip(s.mask(s.win,I[y:y+h,x:x+w]),0,1)
L=[]; AFTER=[]                                                                     # AFTER: places on the bare walls filled once more, all at once
def lay(n,box,mask,make,**k): L.append(Layer(n,box,mask,make,**k))
def grown(n,keep=None,fine=True,hole=30,least=40,more=None,less=None):
    """what grows: SAM's outline, inside 'keep', with 'more' and without 'less', drawn to the painting's edges"""
    def f(win,I):
        a=np.max([sam(q,win) for q in n.split()],0); a=np.clip((a-.5)*2+.5,0,1)
        if more is not None: a=np.maximum(a,poly(more,win))
        if keep is not None: a=a*poly(keep,win,.5)
        if less is not None: a=a*(1-poly(less,win,.5))
        a=tidy(a,least,hole); return tidy(np.clip((guided(I,a)-.12)/.76,0,1),least,0) if fine else a
    return f
# --- what a thing is made of -> list of triangles (n, 3, 3) in the world
def sheet(p,f):
    """a flat piece: its outline's hull, a little larger, on one surface"""
    q=cv2.convexHull(np.array([k for s in (p if isinstance(p[0],list) else [p]) for k in s],np.float32))[:,0]; c=q.mean(0); d=q-c; q=c+d*(1+3./np.maximum(np.linalg.norm(d,axis=1,keepdims=True),1)); P=at(q[:,0],q[:,1],f); return lambda a,win:np.array([[P[0],P[i],P[i+1]] for i in range(1,len(P)-1)])
def quads(*Q): return lambda a,win:np.concatenate([[[q[0],q[1],q[2]],[q[0],q[2],q[3]]] for q in (np.array(k,float) for k in Q)])
def box(x0,x1,y0,y1,zf,zb,under=True,over=False,g=.02):
    """left end, front, and what is seen of it from below or above; every outer edge a finger's breadth further than the outline"""
    a,b,c,d=y0-g,y1+g,x1+g,zb; F=[[(x0,a,d),(x0,b,d),(x0,b,zf),(x0,a,zf)],[(x0,a,zf),(x0,b,zf),(c,b,zf),(c,a,zf)]]
    if under: F.append([(x0,y0,d),(x0,y0,zf),(c,y0,zf),(c,y0,d)]); F[0][0]=(x0,y0,d); F[0][3]=(x0,y0,zf); F[1][0]=(x0,y0,zf); F[1][3]=(c,y0,zf)
    if over: F.append([(x0,y1,d),(x0,y1,zf),(c,y1,zf),(c,y1,d)]); F[0][1]=(x0,y1,d); F[0][2]=(x0,y1,zf); F[1][1]=(x0,y1,zf); F[1][2]=(c,y1,zf)
    return quads(*F)
_wall={}
def wall(x,y,skip=()):
    """how deep the block-out stands behind a pixel (skip: pieces of it that stand before the thing)"""
    if skip not in _wall:
        from eastsee import raster,Eye; P=pickle.load(open(R+'grey/eastend_polys.pkl','rb')); V=Eye(list(e),64,-16,54,AR); _wall[skip]=cv2.erode(raster([(p[0].astype(float),p[1]) for i,p in enumerate(P) if i not in skip],V,1920,1080)[0],np.ones((3,3),np.uint8))
    return _wall[skip][np.clip((np.asarray(y)/2).astype(int),0,1079),np.clip((np.asarray(x)/2).astype(int),0,1919)]
def grid(a,win,step,f,b,skip=()):
    """a surface over the outline, 'b' metres nearer than f"""
    x0,y0,w,h=win; k=cv2.dilate((a>.03).astype(np.uint8),np.ones((3,3))); ys,xs=np.nonzero(k); u0,u1,v0,v1=xs.min(),xs.max()+1,ys.min(),ys.max()+1; nx=max(int(np.ceil((u1-u0)/step)),1); ny=max(int(np.ceil((v1-v0)/step)),1); gx=np.linspace(u0,u1,nx+1); gy=np.linspace(v0,v1,ny+1); GX,GY=np.meshgrid(gx,gy); r=ray(x0+GX,y0+GY); t=f(x0+GX,y0+GY)-b(GX,GY)/np.linalg.norm(r,axis=-1); t=np.minimum(t,wall(x0+GX,y0+GY,skip)-.02); P=e+r*t[...,None]; T=[]
    for j in range(ny):
        for i in range(nx):
            if not k[int(gy[j]):int(np.ceil(gy[j+1])),int(gx[i]):int(np.ceil(gx[i+1]))].any(): continue
            q=P[j,i],P[j,i+1],P[j+1,i+1],P[j+1,i]; T+=[[q[0],q[1],q[2]],[q[0],q[2],q[3]]]
    return np.array(T)
def dome(f,high,step=9,round_=None,skip=(),over=None):
    """round like a bush: 'high' metres out over f in the middle, down to f along its outline. over: the edge of a wall that stands before it (a line x0, y0, x1, y1): it comes out over
       that only from there up, by and by"""
    def g(a,win):
        k=cv2.morphologyEx((a>.4).astype(np.uint8),cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(13,13))); d=cv2.GaussianBlur(cv2.distanceTransform(np.pad(k,1),cv2.DIST_L2,5)[1:-1,1:-1],(0,0),4); R_=round_ or max(d.max(),3); q=high*np.sqrt(np.clip(1-(1-np.clip(d/R_,0,1))**2,0,1))
        if over: yy,xx=np.mgrid[0:win[3],0:win[2]]; t=np.clip((over[1]+(xx+win[0]-over[0])*(over[3]-over[1])/(over[2]-over[0])-yy-win[1]-6)/90.,0,1); q=q*t*t*(3-2*t)
        b=lambda x,y:cv2.remap(q.astype(np.float32),np.float32(np.clip(x-.5,0,q.shape[1]-1)),np.float32(np.clip(y-.5,0,q.shape[0]-1)),cv2.INTER_LINEAR); return grid(a,win,step,f,b,skip)
    return g
def turned(x,y,f,step=6,top=None,plant=.0):
    """thrown on a wheel: as deep as it is broad, line by line; above line 'top' it is a plant, a bush 'plant' metres deep"""
    F=flat(x,y,f); t0=float(f(x,y))
    def g(a,win):
        x0,y0,w,h=win; k=a>.5; r=np.array([k[j].sum()/2 if k[j].any() else 0 for j in range(h)],float); c=np.array([np.nonzero(k[j])[0].mean() if k[j].any() else x-x0 for j in range(h)]); s=lambda v:cv2.GaussianBlur(v.astype(np.float32).reshape(-1,1),(1,0),0,sigmaY=4,borderType=cv2.BORDER_REPLICATE)[:,0] if False else np.convolve(np.pad(v,6,mode='edge'),np.ones(13)/13,'valid'); r,c=s(r),s(c); yy,xx=np.mgrid[0:h,0:w]; q=np.sqrt(np.clip(r[:,None]**2-(xx-c[:,None])**2,0,None))*t0/PX
        if top is not None:
            m=(k&(yy+y0<top)).astype(np.uint8); m=cv2.morphologyEx(m,cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(13,13))); d=cv2.GaussianBlur(cv2.distanceTransform(np.pad(m,1),cv2.DIST_L2,5)[1:-1,1:-1],(0,0),4); p=plant*np.sqrt(np.clip(1-(1-np.clip(d/max(d.max(),3),0,1))**2,0,1)); z=np.clip((yy+y0-top)/10.+.5,0,1); q=p*(1-z)+q*z
        q=q.astype(np.float32); b=lambda x,y:cv2.remap(q,np.float32(np.clip(x-.5,0,w-1)),np.float32(np.clip(y-.5,0,h-1)),cv2.INTER_LINEAR); return grid(a,win,step,F,b)
    return g
exec(open(R+'tools/eastthings.py').read())
# --- taking them off
class Fills:
    """lama, and what it once gave for the same hole in the same surroundings"""
    def __init__(s,n): s.f=R+f'east/{n}.pkl'; s.old=pickle.load(open(s.f,'rb')) if os.path.exists(s.f) else {}; s.new={}
    def __call__(s,cur,m,k):
        import lama
        ys,xs=np.nonzero(m); r=int(max(np.ptp(xs),np.ptp(ys))*1.0)+40; u0,v0,u1,v1=max(xs.min()-r,0),max(ys.min()-r,0),xs.max()+r,ys.max()+r; q=hashlib.md5(cur[v0:v1,u0:u1].tobytes()+np.packbits(m[v0:v1,u0:u1]).tobytes()+b'%.1f'%k).hexdigest(); z=(slice(max(ys.min()-12,0),ys.max()+13),slice(max(xs.min()-12,0),xs.max()+13))
        if q not in s.old: s.old[q]=lama.fill(cur,m,pad=k,grow=4)[z].copy(); print('  filled',int(m.sum()),'px',flush=True)
        s.new[q]=s.old[q]; o=cur.copy(); o[z]=s.old[q]; return o
    def keep(s): pickle.dump(s.new,open(s.f,'wb'))
def spread(c,a):
    """the colour of what is wholly there runs on under its outline and past it"""
    w=(a>.93).astype(np.float32)
    if w.sum()<30: w=(a>.6).astype(np.float32)
    G=lambda q,s:cv2.GaussianBlur(q,(0,0),s); col=c*w[...,None]; tot=w.copy()
    for k in range(8): s_=.9*1.8**k; q=G(w,s_); f=(1-tot)*(q>1e-4); col+=G(c*w[...,None],s_)/np.maximum(q,1e-6)[...,None]*f[...,None]; tot+=f
    return col/np.maximum(tot,1e-6)[...,None]
def own(p,b,a):
    """a thing's own colour: along its outline the painting has it mixed with what lies behind it (b)"""
    p,b=p.astype(np.float32),b.astype(np.float32); s=spread(p,a); f=np.clip((p-(1-a[...,None])*b)/np.maximum(a,.1)[...,None],s-55,s+55); k=np.clip((a-.05)/.25,0,1)[...,None]; f=np.where(a[...,None]>.985,p,s*(1-k)+f*k)
    return np.dstack([np.clip(f+.5,0,255).astype(np.uint8),np.round(a*255).astype(np.uint8)])
def peel(I,keep=()):
    """I: the painting, float bgr -> the painting without them, {name: (h, w, 4) uint8}"""
    T={}; cur=np.clip(I,0,255).astype(np.uint8); key=hashlib.md5(open(R+'tools/eastthings.py','rb').read()+open(R+'tools/eastsolid.py','rb').read()+cur[::7,::7].tobytes()+open(R+'east/cut.npz','rb').read()).hexdigest(); f=R+'east/peel.pkl'
    if os.path.exists(f):
        q=pickle.load(open(f,'rb'))
        if q[0]==key: return q[1].astype(np.float32),q[2]
    first=cur.copy(); fill=Fills('fills'); back=[]
    for l in L[::-1]:
        a=l.alpha(first); x,y,w,h=l.win; p=cur[y:y+h,x:x+w].copy()
        if l.fill is None: back.append((l.win,a[...,None],p.astype(np.float32).copy()))       # it stays: only what stands behind it has to do without
        m=np.zeros(cur.shape[:2],bool); m[y:y+h,x:x+w]=a>.03; cur=fill(cur,m,.9)
        if l.fill is not None: T[l.n]=own(p,cur[y:y+h,x:x+w],a)
    for (x,y,w,h),a,p in back: q=cur[y:y+h,x:x+w]; q[:]=np.clip(q*(1-a)+p*a+.5,0,255).astype(np.uint8)
    for p in AFTER: m=np.zeros(cur.shape[:2],np.uint8); cv2.fillPoly(m,[np.int32(p)],1); cur=fill(cur,m>0,.5)
    fill.keep(); pickle.dump((key,cur,T),open(f,'wb')); return cur.astype(np.float32),T
# what the second painting (another eye) shows of them that has no solid: the jasmine's top at the house's corner, the ivy past the pier's edge, the fig's leaves beside it (3840 x 2160)
ALSO=[[(930,1300),(1000,1040),(1100,1030),(1112,1290),(1040,1310)],[(136,530),(256,556),(256,700),(136,690)],[(136,710),(230,710),(230,1390),(136,1390)]]
def bare(J,V,T):
    """another painting of the same place without the things: each is taken off where its solid stands from that eye V, from the front to the back"""
    from embreex import rtcore_scene as rs; from embreex.mesh_construction import TriangleMesh
    f=R+'east/peel2.pkl'; P=placed(T); key=hashlib.md5(J[::7,::7].tobytes()+b''.join(p[1].tobytes()+p[3].tobytes() for p in P)+repr(ALSO).encode()+repr((list(V.e),V.B.tolist(),V.t)).encode()).hexdigest()
    if os.path.exists(f):
        q=pickle.load(open(f,'rb'))
        if q[0]==key: return q[1]
    fill=Fills('fills2'); cur=J.copy(); h,w=J.shape[:2]
    for n,v,i,im,x0,y0 in P[::-1]:
        a,b,z=V.project(v); u0,u1=int(np.clip(a.min()*w-2,0,w)),int(np.clip(a.max()*w+3,0,w)); v0,v1=int(np.clip(b.min()*h-2,0,h)),int(np.clip(b.max()*h+3,0,h))
        if z.min()<.1 or u1-u0<2 or v1-v0<2: continue
        X_,Y_=np.meshgrid((np.arange(u0,u1)+.5)/w,(np.arange(v0,v1)+.5)/h); d=(np.stack([(2*X_-1)*V.t*V.ar,(1-2*Y_)*V.t,np.ones_like(X_)],-1)@V.B.T).reshape(-1,3).astype(np.float32); d/=np.linalg.norm(d,axis=1,keepdims=True); s=rs.EmbreeScene(); TriangleMesh(s,v[i].astype(np.float32)); r=s.run(np.repeat(V.e[None].astype(np.float32),len(d),0),d,output=1); k=r['primID'].astype(int)>=0
        q=px(V.e+d*np.where(k,r['tfar'],1)[:,None])-[x0,y0]; al=cv2.remap(im[...,3],(q[:,0]-.5).astype(np.float32).reshape(X_.shape),(q[:,1]-.5).astype(np.float32).reshape(X_.shape),cv2.INTER_LINEAR,borderValue=0)*k.reshape(X_.shape); m=np.zeros((h,w),np.uint8); m[v0:v1,u0:u1]=al>10
        if m.any(): cur=fill(cur,cv2.dilate(m,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(19,19)))>0,.9)
    for p in ALSO: m=np.zeros((h,w),np.uint8); cv2.fillPoly(m,[np.int32(p)],1); cur=fill(cur,m>0,.6)
    fill.keep(); pickle.dump((key,cur),open(f,'wb')); return cur
def solids(T):
    """{name: triangles (n, 3, 3)}, back to front"""
    return [(l.n,l.make(T[l.n][...,3].astype(np.float32)/255,l.win),l) for l in L if l.make is not None]
def piece(im,win,w_):
    """a layer's paint in a larger window w_ (x0, y0, x1, y1): its colour runs on, nothing of it is there"""
    x,y,w,h=win; x0,y0,x1,y1=w_; l,t,r,b=max(x-x0,0),max(y-y0,0),max(x1-x-w,0),max(y1-y-h,0); o=cv2.copyMakeBorder(im,t,b,l,r,cv2.BORDER_REPLICATE); o[:t,:,3]=0; o[o.shape[0]-b:,:,3]=0; o[:,:l,3]=0; o[:,o.shape[1]-r:,3]=0; u,v=x0-min(x,x0),y0-min(y,y0); return o[v:v+y1-y0,u:u+x1-x0]
def placed(T):
    """[(name, corners, triangles, paint, x0, y0)]: each thing with a window of its own that no corner leaves, twelve pixels of nothing round it"""
    O_=[]
    for n,t,l in solids(T):
        v,i=np.unique(np.round(t.reshape(-1,3),5),axis=0,return_inverse=True); i=i.reshape(-1,3); i=i[(i[:,0]!=i[:,1])&(i[:,1]!=i[:,2])&(i[:,0]!=i[:,2])]; q=px(v); ys,xs=np.nonzero(T[n][...,3]>4); x,y=l.win[:2]
        lo=np.floor(np.minimum(q.min(0),[x+xs.min(),y+ys.min()])).astype(int)-12; hi=np.ceil(np.maximum(q.max(0),[x+xs.max()+1,y+ys.max()+1])).astype(int)+12; O_.append((n,v,i,piece(T[n],l.win,(lo[0],lo[1],hi[0],hi[1])),int(lo[0]),int(lo[1])))
    return O_
if __name__=='__main__':
    from eastcut import painting
    I=painting(); how=sys.argv[1] if len(sys.argv)>1 else 'look'
    if how=='look':                                                             # outlines (red) and wires (blue) over the painting, twice its size
        for n,(x0,y0,x1,y1) in dict(first=(1640,1290,2000,1910),rose=(1980,1350,2350,1880),third=(2290,1440,2560,1840),low=(990,1690,1640,2010),fig=(1050,1120,1660,1760)).items():
            k=3 if n!='low' and n!='fig' else 2; c=cv2.resize(I[y0:y1,x0:x1],None,fx=k,fy=k,interpolation=cv2.INTER_CUBIC); d=c.copy()
            for l in L:
                a=l.alpha(I); x,y,w,h=l.win
                if x+w<x0 or x>x1 or y+h<y0 or y>y1: continue
                m=np.zeros(I.shape[:2],np.float32); m[y:y+h,x:x+w]=a; m=cv2.resize(m[y0:y1,x0:x1],None,fx=k,fy=k,interpolation=cv2.INTER_LINEAR); cs=cv2.findContours((m>.5).astype(np.uint8),cv2.RETR_LIST,cv2.CHAIN_APPROX_NONE)[0]; cv2.drawContours(c,cs,-1,(0,0,255),1)
                if l.make is None: continue
                T=l.make(a,l.win); q=(px(T.reshape(-1,3)).reshape(-1,3,2)-[x0,y0])*k
                for t in q: cv2.polylines(d,[np.round(t*16).astype(np.int32)],True,(255,60,0),1,cv2.LINE_AA,4)
            cv2.imwrite('/tmp/w/es_%s.png'%n,np.concatenate([c,d],1))
