# strip.py : the street front as a set of real pieces. Every pixel of the painting belongs to one thing; every thing stands at a depth of its own (metres behind the quay's front), keeps the paint
#   it always had on its face, and gets the sides, the underside and the wall behind it that the painter could not show. At rest (w 0) all lies flat in the picture; with the turn (w 1) it stands.
#   A stretch of the street is a list of things from far to near (stretches in scene.py); this file cuts them out, paints what was hidden and builds their shapes.
import sys,os,hashlib; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street','/mnt/d/ochrebound-handoff/menu360/tools/relief','/mnt/d/ochrebound-handoff/menu360/tools']
from kit import *; from find import *
import kit,shapely
from strow import PPU,TOP,X0,STALLS,FP
_tri=kit.tri
def tri(p):
    """a face in triangles; where the quick way leaves a part of it out (outlines that touch themselves), the slow one"""
    V,t=_tri(p); a=V[t]; ar=np.abs((a[:,1,0]-a[:,0,0])*(a[:,2,1]-a[:,0,1])-(a[:,1,1]-a[:,0,1])*(a[:,2,0]-a[:,0,0])).sum()/2 if len(t) else 0.
    if abs(ar-p.area)<.3+.0005*p.area: return V,t
    q=p if p.is_valid else safe(lambda k:k.buffer(0),p); c=np.concatenate([shapely.get_coordinates(k)[:3] for z in shapely.get_parts(shapely.constrained_delaunay_triangles(q)) for k in shapely.get_parts(z)]); V,i=np.unique(np.round(c,4),axis=0,return_inverse=True); return V,i.reshape(-1,3)
NOTCH=([(26.383,4.13),(26.383,4.32),(26.62,4.32),(26.62,4.13)],[(34.79,2.88),(34.79,3.74),(34.932,3.74),(34.932,2.88)])      # torn places of the painting that open into the sky: a crack in the bakery's wall, the end of the wall with the arch behind the well
_img={}
def pic(n):
    if n not in _img:
        f=f'/tmp/w/street_{n}.npy'; g=R+f'street/{n}.png'
        if not os.path.exists(f) or os.path.getmtime(f)<os.path.getmtime(g): os.makedirs('/tmp/w',exist_ok=True); t=f'{f}.{os.getpid()}.npy'; np.save(t,cv2.imread(g,-1)); os.replace(t,f)      # (two stretches may be at work side by side)
        _img[n]=np.load(f,mmap_mode='r')                                     # only the stretch one works on is read
    return _img[n]
def outside():
    """for the whole row: 0 the painting itself, 1 past its outline (the soft glow round roofs and leaves counts as outside: it goes with the old picture), 2 a small hole in it, or the one behind the washing (x 40.3): closed as the street stands up"""
    if 'out' not in _img:
        f='/tmp/w/street_out.npy'; g=R+'street/bare.png'
        if not os.path.exists(f) or os.path.getmtime(f)<os.path.getmtime(g):
            a=np.asarray(pic('bare')[...,3]); q=a<=190; l,n=nd.label(q,np.ones((3,3))); has=np.zeros(n+1,bool); has[np.unique(l[a<=40])]=True; has[0]=False; o=has[l]; l,n=nd.label(o,np.ones((3,3))); c=np.bincount(l.ravel(),minlength=n+1); k=c<900; k[0]=False; k[l[int((TOP-3.85)*PPU),int((40.27-X0)*PPU)]]=True; k[0]=False; r=u8(o)+u8(k[l])
            for q in NOTCH: p=np.array([((x-X0)*PPU,(TOP-y)*PPU) for x,y in q]); a0=np.floor(p.min(0)).astype(int)-1; b0=np.ceil(p.max(0)).astype(int)+2; g=inside(Polygon(p-a0),b0[1]-a0[1],b0[0]-a0[0]); z=r[a0[1]:b0[1],a0[0]:b0[0]]; z[g&(z==1)]=2
            t=f'{f}.{os.getpid()}.npy'; np.save(t,r); os.replace(t,f)
        _img['out']=np.load(f,mmap_mode='r')
    return _img['out']
LEVEL,EDGE=1.84,.42                                                         # the terrace: how high it was painted at its front edge, and how far behind the quay's front that edge is
FALL=.08                                                                    # it sheds its rain towards the quay
QUAY=1.475                                                                  # the quay's own top, where the paper stall stands (and the yard beside it)
FY=lambda d:LEVEL+FALL*(np.asarray(d,float)-EDGE)
def safe(f,*a):
    """a cut of outlines; where two lines of a hand cross in no point at all, once more on a fine grid"""
    try: return f(*a)
    except shapely.errors.GEOSException: g=lambda q:shapely.make_valid(shapely.set_precision(shapely.make_valid(q),1e-3)); return f(*[[g(p) for p in q] if isinstance(q,list) else g(q) for q in a])
diff=lambda a,b:safe(lambda p,q:p.difference(q),a,b); both=lambda a,b:safe(lambda p,q:p.intersection(q),a,b); one=lambda L:safe(unary_union,list(L))
def ss_(a,b,x): t=np.clip((np.asarray(x,float)-a)/(b-a),0,1); return t*t*(3-2*t)
def ground(x,d):
    """how high the floor lies at that place, d metres behind the quay's front"""
    x,d=np.broadcast_arrays(np.asarray(x,float),np.asarray(d,float)); g=FY(d)+(2.07-FY(1.45))*ss_(14.6,15.4,x)*(1-ss_(17.55,18.05,x))*np.clip((d-EDGE)/(1.45-EDGE),0,1.3); return np.where(x<8.6,QUAY,g)
_skin={}
def skin(kind,h,w,at=(0,0)):
    """painted masonry ('stone': gen/street/stone_big.png, 5.4 m wide, see skins.py), even plaster for what goes on behind things ('lime': the tall house's side without its foot), old plaster with ochre places
    for the sides ('plaster': gen/street/plaster_big.png, 6.2 m wide) or boards that run back ('wood') as light and dark round 1, at the street's own fineness; it goes on by turning over"""
    if kind not in _skin:
        t,f=(cv2.imread(R+'gen/street/stone_big.png'),PPU/426.7) if kind=='stone' else (cv2.imread(R+'gen/street/plaster_big.png'),PPU/320) if kind=='plaster' else (cv2.imread(R+'gen/street/wood_out.png'),PPU/426.7) if kind=='wood' else (cv2.imread(R+'relief/side_clean.png')[:1660],PPU/301); t=cv2.resize(t,None,fx=f,fy=f,interpolation=cv2.INTER_AREA).astype(np.float32)
        lo=np.median(t.reshape(-1,3),0) if kind in('plaster','wood') else cv2.GaussianBlur(t,(0,0),70.,borderType=cv2.BORDER_REFLECT); _skin[kind]=(t/lo)**(.80 if kind=='plaster' else 1.)
    t=_skin[kind]; f=lambda n,a,m:(lambda q:np.where(q>=m,2*m-1-q,q))((np.arange(n)+int(a))%(2*m)); return t[np.ix_(f(h,at[1],t.shape[0]),f(w,at[0],t.shape[1]))]
def leafgreen(im):
    """where a picture shows leaves or moss"""
    lab=cv2.cvtColor((np.asarray(im)/255).astype(np.float32),cv2.COLOR_BGR2Lab); return cv2.dilate(u8((lab[...,1]<-1.5)&(lab[...,2]>20)&(lab[...,0]<86)),disc(1))>0
class Dome:
    """a round lump: its middle at base, its edge that much further back; its foot is not an edge"""
    def __init__(s,base,deep,reach=None,foot=True,soft=3.,into=None): s.base,s.deep,s.reach,s.foot,s.soft,s.into,s.m=base,deep,reach,foot,soft,into,None      # into: the ground it lies in: it never goes further back than that
    def bind(s,S,T): s.S,s.T=S,T
    def map(s):
        m=s.T.mask; q=u8(m[::2,::2]); pad=60; q=np.pad(q,((1,pad),(1,1)))
        if s.foot: b=np.where(q.any(0),q.shape[0]-1-np.argmax(q[::-1],0),q.shape[0]); y=np.arange(q.shape[0])[:,None]; low=np.median(b[b<q.shape[0]]) if (b<q.shape[0]).any() else 0; q=u8((q>0)|((y>b[None])&(b[None]>low-14)))
        D=nd.distance_transform_edt(q)*2/PPU; R_=s.reach or max(D.max()*.95,.02); e=np.clip(D/R_,0,1); s.m=G((s.deep*(1-np.sqrt(np.maximum(1-(1-e)**2,0)))).astype(np.float32),s.soft)[1:-pad,1:-1]
    def __call__(s,x,y):
        if s.m is None: s.map()
        p=s.S.W.px(np.asarray(x,float),np.asarray(y,float)); b=s.base(x,y) if callable(s.base) else s.base; o=b+nd.map_coordinates(s.m,[(p[1]-.5)/2-.25,(p[0]-.5)/2-.25],order=1,mode='nearest'); return o if s.into is None else np.minimum(o,np.asarray(s.into(x,y))+.012)
def ramp(ys,ds): return lambda x,y:np.interp(y,ys,ds)
def along(xs,ds): return lambda x,y:np.interp(x,xs,ds)
def jamb(F,B,d0,d1):
    """the inner side of an opening as it is painted: from the front edge F back to the edge B (lines in metres)"""
    F,B=shapely.LineString(F),shapely.LineString(B)
    def f(x,y): p=shapely.points(np.asarray(x,float),np.asarray(y,float)); a,b=shapely.distance(p,F),shapely.distance(p,B); return d0+(d1-d0)*np.clip((a/(a+b+1e-6)-.12)/.76,0,1)
    f.jamb=True; return f
def dp(q,tol):
    """which points of a line (any number of columns) one must keep for it to stay within tol"""
    keep=np.zeros(len(q),bool); keep[[0,-1]]=True; todo=[(0,len(q)-1)]
    while todo:
        a,b=todo.pop()
        if b-a<2: continue
        e=q[b]-q[a]; L2=float(e@e); p=q[a+1:b]-q[a]; t=np.clip(p@e/L2,0,1) if L2>1e-9 else np.zeros(len(p)); d=np.linalg.norm(p-t[:,None]*e,axis=1); i=int(np.argmax(d))
        if d[i]>tol: keep[a+1+i]=True; todo+=[(a,a+1+i),(a+1+i,b)]
    return np.flatnonzero(keep)
def runs(ring,edge,q,tol,reach=9.):
    """an outline as a few straight runs, each laid where the painted edge lies: edge: that outline; q: how much of it may lie inside of the run (percent); ring: the corners, counter-clockwise (px)"""
    c=np.asarray(ring,float); n=len(c); e=np.roll(c,-1,0)-c; L=np.maximum(np.linalg.norm(e,axis=1),1e-9); u=e/L[:,None]; N=np.stack([u[:,1],-u[:,0]],-1); b=shapely.boundary(edge); o=np.full(n,np.nan); shapely.prepare(edge); shapely.prepare(b)
    for i in range(n):
        m=min(6.,L[i]*.22); t=np.arange(m,L[i]-m+.01,2.) if L[i]>8 else np.array([L[i]/2]); P=shapely.points(c[i]+u[i]*t[:,None]); d=shapely.distance(P,b)*np.where(shapely.contains_properly(edge,P),1,-1); k=np.abs(d)<reach
        if k.mean()>.35: o[i]=np.percentile(d[k],q)
    if np.isnan(o).all(): o[:]=0
    k=~np.isnan(o); o=np.where(k,o,0.)
    if (L<16).any():                                                         # along a curve the short runs move together
        w=np.minimum(L,30.)*k; z=sum(np.roll(o*w,j) for j in(-2,-1,0,1,2)); w_=sum(np.roll(w,j) for j in(-2,-1,0,1,2)); o=np.where((L<16)&(w_>0),z/np.maximum(w_,1e-9),o)
    r=[]
    for i in range(n):
        j=i-1; cr=u[j][0]*u[i][1]-u[j][1]*u[i][0]
        if abs(cr)>.2: a=c[j]+N[j]*o[j]; b_=c[i]+N[i]*o[i]; t=((b_-a)[0]*u[i][1]-(b_-a)[1]*u[i][0])/cr; p=a+u[j]*t; p=p if np.linalg.norm(p-c[i])<3*reach else c[i]+(N[j]*o[j]+N[i]*o[i])/2
        else: p=c[i]+(N[j]*o[j]+N[i]*o[i])/2
        r.append(p)
    return np.array(r)
def fitted(p,full=None,q=24,tol=None):
    """the outline the painter meant for a thing's sides: straight runs without the teeth of the picture's pixels, a hair inside the painted edge (q>50: outside of it, for an opening)"""
    p=orient(p,1.); s=-1 if q<50 else 1
    if full is not None and full.geom_type=='Polygon' and not full.interiors and full.is_valid:
        f=orient(full,1.); b=shapely.boundary(p); c=np.array(f.exterior.coords); far=shapely.distance(shapely.points(shapely.get_coordinates(shapely.segmentize(f.exterior,4.))),b)
        if (far<9).mean()>.72:
            r=Polygon(runs(c[:-1],p,q,0)); r=r if r.is_valid else r.buffer(0); g=p.buffer(3.) if q<50 else p.buffer(9.)
            if r.geom_type=='Polygon' and .8<r.area/p.area<1.25: r=both(r,g) if (far>=9).any() and q<50 else r; return [k for k in Strip.parts_(r) if k.area>30]
    w=2*p.area/max(p.length,1e-6); t=tol or float(np.clip(.14*w,1.1,3.6)); o=[]
    for i,ring in enumerate([p.exterior]+list(p.interiors)):
        c=np.array(ring.coords)[:-1]
        if len(c)<4: continue
        k=int(np.argmax(np.linalg.norm(c-c.mean(0),axis=1))); c=np.roll(c,-k,0); d=np.r_[c,c[:1]]; k=dp(d,t); k=k[:-1]
        if len(k)<3: continue
        o.append(runs(c[k],p,q,t,reach=2.5*t+1))
    if not o: return []
    r=Polygon(o[0],[h for h in o[1:]]); r=r if r.is_valid else shapely.make_valid(r); return [k for k in Strip.parts_(r) if k.area>30]
def goes_on(im,m,v,ax):
    """a post or a beam behind what crosses it: its own paint from above and below (ax 'y') or from both sides ('x'), turned over at the edge and led from one to the other"""
    if ax=='x': return goes_on(im.transpose(1,0,2),m.T,v.T,'y').transpose(1,0,2)
    v=cv2.erode(u8(v),disc(1),borderValue=1)>0; h,w=v.shape; Y=np.arange(h)[:,None]+np.zeros((1,w),int); X=np.arange(w)[None]+np.zeros((h,1),int); e=np.pad(v,((1,1),(0,0))); st=v&~e[:-2]; en=v&~e[2:]; rs=np.maximum.accumulate(np.where(st,Y,-1),0); re_=np.minimum.accumulate(np.where(en,Y,h)[::-1],0)[::-1]; v=v&(re_-rs+1>=9); st=np.where(v,rs,-1); en=np.where(v,re_,h)
    a=np.maximum.accumulate(np.where(v,Y,-1),0); b=np.minimum.accumulate(np.where(v,Y,h)[::-1],0)[::-1]; la=np.where(a>=0,a-st[np.maximum(a,0),X]+1,1); lb=np.where(b<h,en[np.minimum(b,h-1),X]-b+1,1); f=lambda k,l:(lambda q:np.where(q<l,q,2*l-1-q))(np.maximum(k,0)%(2*l)); ya=np.clip(a-f(Y-a-1,la),0,h-1); yb=np.clip(b+f(b-Y-1,lb),0,h-1); A=im[ya,X].astype(np.float32); B=im[yb,X].astype(np.float32); t=ss_(.15,.85,(Y-a)/np.maximum(b-a,1)); t=np.where(a<0,1.,np.where(b>=h,0.,t)); o=A*(1-t[...,None])+B*t[...,None]; ok=(a>=0)|(b<h)
    if not ok.all(): o=bleed(o,ok|v)
    return np.where(m[...,None],o,im).clip(0,255)
def lengthways(T):
    """which way a drawn thing runs: 'y' upright, 'x' lying, a number of degrees when it leans, None when it is no post, beam or brace"""
    if T.full is None or T.kind!='flat' or T.opt.get('open'): return None
    c=shapely.get_coordinates(T.full.minimum_rotated_rectangle); a,b=c[1]-c[0],c[2]-c[1]; la,lb=np.linalg.norm(a),np.linalg.norm(b); e,l,q=(a,la,lb) if la>=lb else (b,lb,la)
    if l<2.6*q or q<4 or T.full.area<.55*l*q: return None
    g=np.degrees(np.arctan2(e[0],-e[1])); g=(g+90)%180-90; return 'y' if abs(g)<7 else 'x' if abs(g)>83 else float(g)      # degrees it leans from upright, to the right
def goes_along(im,m,v,how):
    """the same for one that leans: turned upright, led on, turned back"""
    if how in('x','y'): return goes_on(im,m,v,how)
    h,w=v.shape; n=int(np.ceil(np.hypot(h,w)))+4; A=cv2.getRotationMatrix2D((w/2,h/2),float(how),1.); A[:,2]+=[(n-w)/2,(n-h)/2]; f=lambda a,i:cv2.warpAffine(a,A,(n,n),flags=i,borderMode=cv2.BORDER_REPLICATE if a.ndim==3 else cv2.BORDER_CONSTANT); vv=f(u8(v),cv2.INTER_NEAREST)>0; o=goes_on(f(im,cv2.INTER_CUBIC),~vv,vv,'y'); return np.where(m[...,None],cv2.warpAffine(o.astype(np.float32),A,(w,h),flags=cv2.INTER_LINEAR|cv2.WARP_INVERSE_MAP),im).clip(0,255)
def turned(img,mask,ring,deep,inset=3.5,back=.30,low=.50,gain=.55,flip=1.,tone=None,most=170):
    """the sides of an outline laid flat: along it, and from the front edge back. The outline counts as the few straight runs the hand meant; along each the front's paint goes on round the corner
    like a page turned over, and back again where the thing is narrow. What lies (the top of a table) has the colour of its own edge, with the front's grain in it"""
    a,b=ring[:-1],ring[1:]; e=b-a; L=np.linalg.norm(e,axis=1); S=np.r_[0,np.cumsum(L)]; w=max(2,int(np.ceil(S[-1]))); h=max(2,int(np.ceil(np.max(deep)))+1); t=(np.arange(w)+.5)*S[-1]/w; i=np.clip(np.searchsorted(S,t,side='right')-1,0,len(a)-1); P=a[i]+e[i]*((t-S[i])/np.maximum(L[i],1e-9))[:,None]
    c=shapely.get_coordinates(shapely.LineString(ring).simplify(3.)); k=[0]
    for q in c[1:]: k.append(min(k[-1]+1+int(np.argmin(np.linalg.norm(ring[k[-1]+1:]-q,axis=1))),len(ring)-1) if k[-1]+1<len(ring) else len(ring)-1)
    g=np.clip(np.searchsorted(S[k],t,side='right')-1,0,len(c)-2); ce=np.diff(c,axis=0); n=(np.stack([ce[:,1],-ce[:,0]],-1)/np.maximum(np.linalg.norm(ce,axis=1),1e-9)[:,None])[g]
    if w>9: n=np.stack([nd.gaussian_filter1d(n[:,q],1.5,mode='nearest') for q in(0,1)],-1); n/=np.maximum(np.linalg.norm(n,axis=1),1e-6)[:,None]
    J=np.arange(min(h+2,most)); Q=P[None]-flip*n[None]*(inset+J)[:,None,None]; H_,W_=img.shape[:2]; ix=np.clip(np.floor(Q).astype(int),0,[W_-1,H_-1]); ok=mask[ix[...,1],ix[...,0]]; ok[:3]=True; run=np.where(ok.all(0),len(J),np.argmin(ok,0)).astype(float)-inset
    for q in np.unique(g): run[g==q]=np.percentile(run[g==q],30)              # along one run all turn back together
    run=np.clip(nd.gaussian_filter1d(run,1.,mode='nearest'),5.,most); j=np.arange(h)[:,None]; per=2*run[None]; q=j%per; q=np.where(q>run[None],per-q,q); at=lambda q_: (lambda Q_:cv2.remap(img,(Q_[...,0]-.5).astype(np.float32),(Q_[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32))(P[None]-flip*n[None]*q_[...,None]); o=at(inset+q); up=n*[1,-1]*(1 if flip>0 else -1); lies=ss_(.78,.92,np.abs(up[:,1]))
    if lies.any(): e_=at(1.6+np.arange(6)[:,None]+0*t[None]).mean(0); e_=np.stack([nd.gaussian_filter1d(e_[:,q],2.,mode='nearest') for q in range(3)],-1); lo=cv2.GaussianBlur(o,(0,0),8.); d_=np.clip((o+10)/(lo+10),.82,1.18); o=o*(1-lies[None,:,None])+e_[None]*d_*lies[None,:,None]
    lum=o@np.float32([.114,.587,.299]); ref=np.stack([np.median(lum[:max(3,min(h,int(r_)+1)),i]) for i,r_ in enumerate(run)]); ref=nd.gaussian_filter1d(ref,4.,mode='nearest')[None]; o=o*np.minimum(1.,(1.22*ref+9)/np.maximum(lum,1.))[...,None]
    o=o*shade(up,low,gain)[None]*(1-back*(j/max(h-1,1))**1.5)[...,None]; return (o*tone if tone is not None else o),S*w/max(S[-1],1e-9),w,h
def rim(M,W,p,front,rear,img,mask,at=(0,0),res=1.,flip=1.,inset=3.5,back=.30,low=.50,gain=.55,tone=None,most=1400,skip=None,snap=None,over=None,reach=11.):
    """all the way round an outline (px), from front (metres off the wall, at each place) back to rear. img, mask: a piece of the picture that starts at the px `at`.
    snap: the outline as it is painted: there the sides begin, whatever its teeth; behind it they come to the straight line as the street stands up"""
    f=lambda k,P:np.asarray(k(*W.m(P).T) if callable(k) else np.full(len(P),float(k))); b_=shapely.boundary(snap.buffer(-1.6 if flip>0 else 1.6)) if snap is not None else None; b_=None if b_ is not None and b_.is_empty else b_
    if b_ is not None: shapely.prepare(b_)
    for r in kit.ringed(p):
        if skip is not None or snap is not None: r=shapely.get_coordinates(shapely.segmentize(shapely.LineString(r),9. if snap is None else 5.))
        L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(r,axis=0),axis=1))]; cut=[0]
        for i in range(1,len(r)):
            if L[i]-L[cut[-1]]>most: cut.append(i-1 if i-1>cut[-1] else i)
        if cut[-1]!=len(r)-1: cut.append(len(r)-1)
        if skip is not None: s_=np.asarray(skip(r[:,0],r[:,1])); e_=s_[:-1]&s_[1:]; cut=sorted(set(cut)|{i for i in range(1,len(r)-1) if e_[i-1]!=e_[i]})
        for a,b in zip(cut[:-1],cut[1:]):
            if skip is not None and e_[a:b].all(): continue
            q=r[a:b+1]; d0,d1=f(front,q),f(rear,q); deep=np.abs(d0-d1)*W.d
            if deep.max()<.3: continue
            c,S,w,h=turned(img,mask,q-np.asarray(at,float),deep,inset,back,low,gain,flip,tone); c=over(c,q-np.asarray(at,float),S,w,h) if over else c; it=M.item(c,res=res); e=q.copy()
            if b_ is not None: z=shapely.get_coordinates(shapely.shortest_line(shapely.points(q),b_)).reshape(-1,2,2)[:,1]; g=np.linalg.norm(z-q,axis=1); e=np.where((g<reach)[:,None],z,q)
            k=dp(np.c_[q,(e-q)*.22,d0*W.d,d1*W.d],.2); q,e,d0,d1,S,deep=q[k],e[k],d0[k],d1[k],S[k],deep[k]; n=len(q); V=np.r_[W.world(e,d0),W.world(e,d1)]; P=np.r_[np.c_[S,np.zeros(n)+.5],np.c_[S,np.maximum(deep,1.)]]; i=np.arange(n-1); M.add(W,0,V,it,P,np.r_[np.c_[i,i+1,n+i+1],np.c_[i,n+i+1,n+i]])
            if b_ is not None and hasattr(M,'now'): z=(q-e)/W.d*[1,-1]; M.parts[-1]['dx'][n:]+=z[:,0]; M.parts[-1]['dy'][n:]+=z[:,1]
def tiled(im,m,seed=1):
    """the top of a roof whose painted edge is its verge: barrel tiles (gen/street/tile_out.png) lie down the slope, so along that edge, with their mouths at the low end; the roof itself runs level from front to back"""
    if 'tile' not in _skin: t=cv2.imread(R+'gen/street/tile_out.png'); _skin['tile']=cv2.resize(t,None,fx=PPU/384,fy=PPU/384,interpolation=cv2.INTER_AREA).astype(np.float32)
    t=_skin['tile']; H_,W_=t.shape[:2]; top=lambda a:(lambda l:np.median(a[l>np.percentile(l,45)],0))(a@np.float32([.114,.587,.299])); k=top(np.asarray(im[m],np.float32))/top(t.reshape(-1,3)); l_=float(np.clip(k@np.float32([.114,.587,.299]),.55,1.1)); k=l_*np.clip(k/max(float(k[2]),1e-3),(.86,1.0,1.),(1.12,1.10,1.)); mid=np.where(m.any(0),(np.argmax(m,0)+m.shape[0]-1-np.argmax(m[::-1],0))/2,1e9)
    def over(c,q,S,w,h):
        e=np.diff(q,axis=0); L=np.maximum(np.linalg.norm(e,axis=1),1e-9); n=np.stack([e[:,1],-e[:,0]],-1)/L[:,None]; g=(q[:-1]+q[1:])/2; up=(n[:,1]<-.45)&(g[:,1]<mid[np.clip(g[:,0].astype(int),0,len(mid)-1)]+1); i=np.clip(np.searchsorted(S,np.arange(w)+.5)-1,0,len(e)-1); u=up[i]
        if u.sum()<6: return c
        sl=nd.gaussian_filter1d((-e[:,1]/L)[i],25.,mode='nearest'); r=np.where(sl>=0,1,-1); row=(H_-1-r*np.arange(w)).astype(int)%H_; j=np.arange(h); o=t[row][:,(j+seed*137)%W_].transpose(1,0,2)*k*(1-.16*np.clip(nd.gaussian_filter1d(n[i,0],25.,mode='nearest')/.5,-.3,1.))[None,:,None]*(1-.10*j/max(h-1,1))[:,None,None]
        a=(ss_(2,7,j)[:,None]*nd.gaussian_filter1d(u.astype(np.float32),1.5))[...,None]; return c*(1-a)+o*a
    return over
class Thing:
    def __init__(s,name,**k): s.name=name; s.__dict__.update(dict(mask=None,full=None,d=0.,t=None,foot=None,dy=None,kind='flat',res=1.,back=.30,low=.50,gain=.55,tone=None,skip=None,deep=None,wall=None,on=None,base=None,xc=0.,seed=1,opt={})); s.__dict__.update(k)
    def at(s,x,y): v=s.d(x,y) if callable(s.d) else s.d; return np.broadcast_to(np.asarray(v,float),np.shape(x)).copy()
    def shift(s,x,y):
        """how far it comes down (up) when the street stands: its foot to the floor"""
        if callable(s.dy): v=s.dy(x,y)
        elif s.dy is not None: v=s.dy
        elif s.on is not None: return s.on.shift(x,y)
        elif s.foot is not None: v=float(ground(s.xc,s.base if s.base is not None else (s.d if not callable(s.d) else 1.45)))-s.foot
        else: v=0.
        return np.broadcast_to(np.asarray(v,float),np.shape(x)).copy()
class Relief(Model):
    """as the kit's, but each corner knows where it lies in the flat picture and how far it goes from there"""
    def __init__(s): super().__init__(); s.now=None
    def add(s,W,kind,V,item,P,T,**k):
        V=np.asarray(V,float).reshape(-1,3); super().add(W,kind,V,item,P,T,**k); p=s.parts[-1]; t=s.now; p['dy']=t.shift(V[:,0],V[:,1]) if t is not None else np.zeros(len(V)); f_=t.opt.get('dx') if t is not None else None; p['dx']=np.asarray(f_(V[:,0],V[:,1]),float).copy() if f_ is not None and t.kind!='leaf' else np.zeros(len(V)); p['sh']=np.ones(len(V)); p['who']=t.name if t is not None else ''; p['night']=bool(t is not None and t.opt.get('night'))
        if 'rest' in k: p['rest']=k['rest']
    def live(s,W,xy,paint,dz,T,dy=None,shade=None):
        """a face that carries the street's own picture. xy: metres in the flat picture; paint: from where in it its colour comes (px of the whole row)"""
        xy=np.asarray(xy,float); n=len(xy); t=s.now; V=np.c_[xy,np.broadcast_to(dz,n)]; s.parts.append(dict(night=bool(t.opt.get('night')),g='live',k=0,v=V,i=-1,p=np.asarray(paint,float),t=np.asarray(T,int).reshape(-1,3),st=np.zeros(n),ph=np.zeros(n),sort=0.,wall=W.name,flat=False,dx=np.asarray(t.opt['dx'](xy[:,0],xy[:,1]),float).copy() if t.opt.get('dx') and t.kind!='leaf' else np.zeros(n),dy=t.shift(xy[:,0],xy[:,1]) if dy is None else np.asarray(dy,float),who=t.name,sh=np.ones(n) if shade is None else np.asarray(shade,float)))
def label_all(L):
    """every island of every thing has a number of its own"""
    o=np.zeros(L.shape,np.int32); n=0
    for i in np.unique(L):
        if i==0: continue
        k,l=cv2.connectedComponents(u8(L==i),connectivity=4); o=np.where(l>0,l+n,o); n+=k-1
    return o
class Strip:
    def __init__(s,name,xa,xb,ya=1.43,yb=8.4,left=None,right=None):
        """left, right: where the next stretch begins, as a line of places from the foot up, if it is no upright line"""
        s.name,s.xa,s.xb=name,xa,xb; s.u0,s.u1=int(round((xa-X0)*PPU)),int(round((xb-X0)*PPU)); s.v0,s.v1=max(int(round((TOP-yb)*PPU)),0),int(round((TOP-ya)*PPU)); r=pic('bare')[s.v0:s.v1,s.u0:s.u1]; s.h,s.w=r.shape[:2]; o=np.asarray(outside()[s.v0:s.v1,s.u0:s.u1]); s.ok=o==0; s.fill=o==2; s.glow_=(o>0)&(r[...,3]>4); s.im=r[...,:3]      # the street with nobody in it (empties.py): the people are cards of their own (people.py)
        s.day=np.asarray(pic('day')[s.v0:s.v1,s.u0:s.u1,:3]); s.im=bleed(s.im,r[...,3]>200).astype(np.uint8); s.W=Wall(name,s.im,PPU,X0+s.u0/PPU,TOP-s.v0/PPU,(0,0,0)); s.T=[]; s.ask={}; s.more=[]; s.own=[]; s.floors=[]; s.yy,s.xx=np.mgrid[0:s.h,0:s.w]
        s.cutm=np.zeros((s.h,s.w),bool); X_,Y_=s.W.x0+(s.xx+.5)/PPU,s.W.y1-(s.yy+.5)/PPU
        for ln,sg in((left,-1),(right,1)):
            if ln: q=np.array(ln,float); s.cutm|=(X_-np.interp(Y_,q[:,1],q[:,0]))*sg>0
        s.ok&=~s.cutm; s.fill&=~s.cutm; s.glow_&=~s.cutm; s.nearcut=cv2.dilate(u8(s.cutm),disc(2))>0; s.okw=s.ok|s.fill; s.fillp=one([p.buffer(1.) for p in polys(s.fill,.8,6)]) if s.fill.any() else Polygon()
    def P(s,*pts): return Polygon([s.W.px(x,y) for x,y in pts])
    def box(s,x0,y0,x1,y1): a,b=s.W.px(x0,y1),s.W.px(x1,y0); return Box(a[0],a[1],b[0],b[1])
    def tie(s,k):
        if isinstance(k.get('on'),str): k=dict(k); k['on']=[q for q in s.T if q.name==k['on']][0]
        if 'opt' in k: k['opt']=dict(k['opt'])
        return k
    def put(s,name,shape,d,t=None,**k):
        """shape: a polygon in px or a mask; painted over what was there before"""
        T=Thing(name,d=d,t=t,**s.tie(k))
        if isinstance(shape,np.ndarray): T.mask=shape
        else: T.full=shape; T.mask=inside(shape,s.h,s.w)
        a,b=(np.flatnonzero(T.mask.any(0))[[0,-1]] if T.mask.any() else (0,0)); T.xc=s.W.x0+(a+b)/2/PPU
        if hasattr(d,'bind'): d.bind(s,T)
        s.T.append(T); return T
    def none(s,name,pts,d=0.,**k):
        """a leftover of the old picture: it goes as the street stands up"""
        return s.put(name,s.P(*pts),d,None,kind='none',**k)
    def lip(s,y=1.447):
        """the last hand's breadth of the quay's front, up to where the walk on it begins"""
        return s.put('lip',s.P((s.xa-1,1.38),(s.xa-1,y),(s.xb+1,y),(s.xb+1,1.38)),0.,None,kind='wall',opt=dict(hard=True))
    def paving(s,name,pts,y0,y1,d1=0,d0=EDGE,**k):
        """the painted band of the floor: laid down on the ground, from its front edge (painted at height y0) back to d1 (painted at y1); or y0, y1: a list of heights and one of depths"""
        ys,ds=([y0,y1],[d0,d1]) if np.isscalar(y0) else (y0,y1); d=lambda x,y:np.interp(y,ys,ds); return s.put(name,s.P(*pts),d,None,kind='ground',dy=lambda x,y:ground(x,d(x,y))-np.asarray(y,float),**k)
    def again(s,name,pts):
        """what was painted over by an opening's side shows inside these lines after all"""
        T=s.of(name); s.T.remove(T); s.T.append(T); T.mask=T.mask&inside(s.P(*pts),s.h,s.w)
    def of(s,n): return [q for q in s.T if q.name==n][0]
    def flank(s,name,x,pts,of,src,face=1,tone=None,**k):
        """a wall that runs back from the street at x. pts: its outline (d, y); of: whose cleaned paint it carries, from src=(x where it starts, 1 or -1: which way)"""
        s.more.append(('flank',name,x,pts,of,src,face,(.98 if face<0 else .74) if tone is None else tone,k))
    def reveal(s,name,of,pts,d0,d1,inn,tone=1.,**k):
        """the inner side of an opening: along its edge (pts, metres), from d0 back to d1, of the wall's own stone or plaster. inn: a place inside of it"""
        s.more.append(('reveal',name,None,pts,of,None,(d0,d1),tone,dict(inn=inn,**k)))
    def back(s,name,d,pts,of,tone=1.,**k):
        """a wall along the street that the painter never showed: at depth d, inside pts (metres), wherever something nearer stands before it, or a leftover that goes (over: their names); of the stone or plaster of another"""
        s.more.append(('back',name,float(d),pts,of,None,1,tone,k))
    def lie(s,name,pts,y,of,src,tone,**k):
        """a board that lies: pts (x, d) at height y (a number or by (x,d)); of, src=(x0,y0): whose paint, from where on (d runs up the picture)"""
        s.more.append(('lie',name,None,pts,of,src,y,tone,k))
    def wall(s,name,d,pts,**k): k.setdefault('kind','wall'); return s.put(name,s.P(*pts),d,**k)
    def rect(s,name,x0,y0,x1,y1,d,t=None,**k): T=s.put(name,s.box(x0,y0,x1,y1),d,t,**k); T.box=T.kind=='flat'; return T
    def bar(s,name,x0,y0,x1,y1,w,d,t=None,**k): a,b=np.array([x0,y0]),np.array([x1,y1]); e=(b-a)/np.linalg.norm(b-a); n=np.array([-e[1],e[0]])*w/2; T=s.put(name,s.P(a+n,b+n,b-n,a-n),d,t,**k); T.box=T.kind=='flat'; return T
    def poly(s,name,pts,d,t=None,**k): return s.put(name,s.P(*pts),d,t,**k)
    def slab(s,name,x0,x1,rear,ys,ds,d0=EDGE,y=None,**k):
        """a real floor: from d0 back to rear (each a number, or places (x, d)). ys, ds: how it was painted, height by depth; y: its own height if it is not the terrace"""
        s.floors.append((name,x0,x1,rear,ys,ds,d0,y,k))
    def ivy(s,name,pts,d,flowers=None,t=None,**k):
        """the leaves in that place (or in several: a list of outlines), found by their colour"""
        o=k.setdefault('opt',{}); rg=inside(s.P(*pts) if np.isscalar(pts[0][0]) else one([s.P(*z) for z in pts]),s.h,s.w)&s.ok; fl=pale(s.im,rg) if flowers else None; keep=o.get('strict'); st=inside(s.P(*keep),s.h,s.w)&rg if keep else None
        if keep: rg=rg&~st
        m=foliage(s.im,rg,fl,amax=o.get('amax',9),lmax=o.get('lmax',185),bmin=o.get('bmin',10),ink=o.get('ink',70),grow=o.get('grow',3),least=o.get('least_',60),hole=o.get('hole',120)); 
        if keep: lab=cv2.cvtColor((s.im/255).astype(np.float32),cv2.COLOR_BGR2Lab); g=sift(st&(lab[...,2]>20)&(lab[...,1]<8)&(lab[...,0]>30),40,60); m=m|(cv2.dilate(u8(g),disc(2))>0)&st
        if o.get('shade'): lab=cv2.cvtColor((s.im/255).astype(np.float32),cv2.COLOR_BGR2Lab); z=(rg|st if keep else rg)&~m&(lab[...,0]<o['shade'])&(cv2.dilate(u8(m),disc(9))>0); s.put(name+'Sh',sift(z,10,8),d,None,kind='none',**{q:v for q,v in k.items() if q!='opt'})
        return s.put(name,m,d,None,kind='leaf',**k)
    def sam(s,name,x0,y0,x1,y1,d,t=None,inn=(),out=(),grow=0,hole=0,**k):
        """what SAM finds in that box (metres); inn, out: places that belong to it, that do not"""
        T=Thing(name,d=d,t=t,**s.tie(k)); a,b=s.W.px(x0,y1),s.W.px(x1,y0); s.ask[name]=(a[0],a[1],b[0],b[1],[tuple(s.W.px(*q)) for q in inn],[tuple(s.W.px(*q)) for q in out]); T.opt=dict(grow=grow,hole=hole,**T.opt); T.xc=(x0+x1)/2
        if hasattr(d,'bind'): d.bind(s,T)
        s.T.append(T); return T
    def piece(s,name,of,pts,d,t=None,**k):
        """a leg, a rail, a board of a thing found in the picture, at a depth of its own. pts: a box (x0,y0,x1,y1) or an outline round it (metres)"""
        T=Thing(name,d=d,t=t,**s.tie(k)); q=s.box(*pts) if len(pts)==4 and np.isscalar(pts[0]) else s.P(*pts); T.opt=dict(T.opt,piece=(of,q)); T.full=q if T.opt.get('whole') else None; a,b=q.bounds[0],q.bounds[2]; T.xc=s.W.x0+(a+b)/2/PPU; s.T.append(T); return T
    def fresh(s,b):
        """outlines asked for when people still stood in the picture hold where nobody did"""
        q=(slice(max(int(b[1]),0)+s.v0,int(b[3])+s.v0,3),slice(max(int(b[0]),0)+s.u0,int(b[2])+s.u0,3)); return '' if np.abs(pic('still')[q][...,:3].astype(np.float32)-pic('bare')[q][...,:3]).mean()<1.2 else 'b'
    def seen(s):
        """SAM's outlines, asked once"""
        os.makedirs(R+'street/masks',exist_ok=True); todo={}; key=lambda n:R+f'street/masks/{s.name}_{n}_'+hashlib.md5(repr([np.round(np.array(q,float).ravel(),1).tolist() if not isinstance(q,float) else round(q,1) for q in s.ask[n]]).encode()).hexdigest()[:8]+s.fresh(s.ask[n])+'.png'
        for n in s.ask:
            if not os.path.exists(key(n)): todo[n]=s.ask[n]
        if todo:
            from masks import ask
            for n,m in ask(s.im,todo,pad=.35,least=420).items(): cv2.imwrite(key(n),u8(m)*255)
        for T in s.T:
            if T.name in s.ask and T.mask is None:
                m=cv2.imread(key(T.name),0)>127; m=np.pad(m,((0,max(s.h-m.shape[0],0)),(0,max(s.w-m.shape[1],0))))[:s.h,:s.w]; b=s.ask[T.name]; g=8; z=np.zeros_like(m); z[max(int(b[1])-g,0):int(b[3])+g,max(int(b[0])-g,0):int(b[2])+g]=True; m&=z; m=cv2.morphologyEx(u8(m),cv2.MORPH_OPEN,disc(1))>0; m=sift(m,60,T.opt.get('hole',0) or 40); T.mask=(cv2.dilate(u8(m),disc(T.opt['grow']))>0) if T.opt.get('grow') else m
                for p in T.opt.get('plus',()): T.mask|=inside(s.P(*p),s.h,s.w)
                for p in T.opt.get('less',()): T.mask&=~inside(s.P(*p),s.h,s.w)
        for T in s.T:
            if 'piece' in T.opt and T.mask is None: of,q=T.opt['piece']; T.mask=s.of(of).mask&inside(q,s.h,s.w)
    def cut(s,reach=8):
        """one owner for every pixel; edges drawn to the ink the painter put there; the ink itself goes with the nearer thing"""
        s.seen(); L=np.zeros((s.h,s.w),np.int32)
        for i,T in enumerate(s.T): L[T.mask]=i+1
        L[~s.ok]=0; miss=s.ok&(L==0); s.sub=np.zeros_like(L)
        for i,T in enumerate(s.T):                                              # (what lies under the things that are there by night only)
            if not T.opt.get('night'): s.sub[T.mask]=i+1
        nt=np.isin(L,[i+1 for i,T in enumerate(s.T) if T.opt.get('night')])
        if nt.any():                                                         # shadow and ink of what lies there by night only
            z=(np.abs(s.im.astype(np.int16)-s.day).max(-1)>7)&s.ok&(cv2.dilate(u8(nt),disc(45))>0)&~nt; z=sift(cv2.morphologyEx(u8(z),cv2.MORPH_CLOSE,disc(1))>0,8,6)&~nt&s.ok
            if z.any():
                u,v=s.W.m(np.stack([s.xx+.5,s.yy+.5],-1)).transpose(2,0,1); A=np.zeros(L.shape,np.float32); Y=A.copy()
                for i,T in enumerate(s.T):
                    k=(s.sub==i+1)&z
                    if k.any(): A[k]=T.at(u[k],v[k])-.003; Y[k]=T.shift(u[k],v[k])
                j=nd.distance_transform_edt(~z,return_distances=False,return_indices=True); g=lambda a:(lambda x,y:(lambda p:a[np.clip(np.floor(p[1]).astype(int),0,s.h-1),np.clip(np.floor(p[0]).astype(int),0,s.w-1)])(s.W.px(np.asarray(x,float),np.asarray(y,float)))); s.T.append(Thing('dusk',d=g(A[j[0],j[1]]),dy=g(Y[j[0],j[1]]),kind='flat',mask=z,opt=dict(night=True,hard=True,open=True,fine=True,tidy=False))); L[z]=len(s.T); print('   the night\'s shadows: %d px'%z.sum())
        if miss.any(): print(s.name,'not named: %d px'%miss.sum()); j=nd.distance_transform_edt(L==0,return_distances=False,return_indices=True); L=np.where(miss,L[j[0],j[1]],L)
        g=s.im.astype(np.float32)@np.float32([.114,.587,.299]); ink=cv2.morphologyEx(G(g,.7),cv2.MORPH_BLACKHAT,disc(5)); D=np.zeros((s.h,s.w),np.float32); u,v=s.W.m(np.stack([s.xx+.5,s.yy+.5],-1)).transpose(2,0,1)
        for i,T in enumerate(s.T): k=L==i+1; D[k]=T.at(u[k],v[k])
        rim=np.zeros(L.shape,bool); rim[:-1]|=L[:-1]!=L[1:]; rim[1:]|=L[:-1]!=L[1:]; rim[:,:-1]|=L[:,:-1]!=L[:,1:]; rim[:,1:]|=L[:,:-1]!=L[:,1:]; far=nd.distance_transform_edt(~rim); size=np.zeros(L.shape,np.float32); far=far.astype(np.float32)
        for i in np.unique(L):                                                # how thick each thing is just there
            if i==0: continue
            y,x=np.nonzero(L==i); q=(slice(max(y.min()-10,0),y.max()+11),slice(max(x.min()-10,0),x.max()+11)); k=L[q]==i; size[q]=np.where(k,cv2.dilate(far[q]*k,disc(9)),size[q])
        core=(far>np.minimum(reach,size*.55))|(~s.ok); mk=np.where(core&s.ok,L,0); mk[~s.ok]=len(s.T)+5; W_=watershed(ink+far*.02,mk); W_[~s.ok]=0; z=s.ok&((W_>len(s.T))|(W_<=0)); j=nd.distance_transform_edt((W_<=0)|(W_>len(s.T)),return_distances=False,return_indices=True); W_=np.where(z,W_[j[0],j[1]],W_); hid=[i+1 for i,T in enumerate(s.T) if T.opt.get('hard')]; hard=np.isin(L,hid); W_=np.where(hard|np.isin(W_,hid),L,W_)
        for i in np.unique(W_):                                               # an island that holds nothing the thing had of its own goes back to whose it was
            if i==0: continue
            y,x=np.nonzero(W_==i); q=(slice(y.min(),y.max()+1),slice(x.min(),x.max()+1)); m=W_[q]==i; n,l=cv2.connectedComponents(u8(m),connectivity=4)
            g=m&(L[q]!=i)
            if g.any(): far_=cv2.distanceTransform(u8(L[q]!=i),cv2.DIST_L2,5)>reach+1.5; g&=far_; W_[q][g]=L[q][g]; m&=~g; n,l=cv2.connectedComponents(u8(m),connectivity=4)      # nobody takes what lies further off than a hand's error
            if n>2: a=np.bincount(l.ravel(),minlength=n); b=np.bincount(l[(L[q]==i)],minlength=n); z=np.flatnonzero(b<.30*a); z=z[z>0]; k=np.isin(l,z); W_[q][k]=L[q][k]
        near=np.array([9.]+[0.]*len(s.T)); lim=max(8.,float(np.percentile(ink[rim&s.ok],35)) if (rim&s.ok).any() else 8.)
        Dn=np.full(L.shape,99.,np.float32)
        for i,T in enumerate(s.T): k=W_==i+1; Dn[k]=T.at(u[k],v[k])
        for _ in range(3):                                                   # ink on the far side of an edge
            for dy,dx in((0,1),(0,-1),(1,0),(-1,0)):
                A=np.roll(W_,(dy,dx),(0,1)); B=np.roll(Dn,(dy,dx),(0,1)); k=(A!=W_)&(A>0)&(W_>0)&(B<Dn-.02)&(ink>lim)&~hard&~np.isin(A,hid); W_=np.where(k,A,W_); Dn=np.where(k,B,Dn)
        # crumbs go to the neighbour round them
        for i in np.unique(W_):
            if i==0: continue
            n,l,st,_=cv2.connectedComponentsWithStats(u8(W_==i),connectivity=4)
            for j in range(1,n):
                if st[j,4]<24:
                    z=l==j; q=(slice(max(st[j,1]-1,0),st[j,1]+st[j,3]+1),slice(max(st[j,0]-1,0),st[j,0]+st[j,2]+1)); r=(cv2.dilate(u8(z[q]),np.ones((3,3),np.uint8))>0)&~z[q]; nb=W_[q][r]; nb=nb[nb>0]
                    if len(nb): W_[q][z[q]]=np.bincount(nb).argmax()
        s.D=np.full(L.shape,-1.,np.float32)                                   # how far back what one sees there stands; of what goes away with the old picture, and of people, nothing is known
        for i,T in enumerate(s.T):
            if T.kind!='none': k=W_==i+1; s.D[k]=T.at(u[k],v[k])
            elif T.opt.get('gap',T.name in('sky','white','pale','beyond')): s.D[W_==i+1]=99.      # sky, or an opening: there is nothing behind it that it hides
        s.D[~s.okw&~s.cutm]=99.                                                # past the painting's own outline nothing goes on
        s.L=W_; s.ink=ink; return W_
    def tidy(s,reach=7):
        """the pale sky left round roofs goes with the sky; and what still clings of a near thing (its ink, a scrap of a sleeve) to the wall behind it goes away as the street stands, for the wall is painted clean there"""
        lab=cv2.cvtColor((s.im/255).astype(np.float32),cv2.COLOR_BGR2Lab); K=[T.kind for T in s.T]; sky=[i for i,T in enumerate(s.T) if T.kind=='none' and T.name in('sky','white')]; n0=0
        if sky:
            pal=(lab[...,0]>58)&(np.abs(lab[...,1])<8)&(lab[...,2]<11)&(lab[...,2]>-30); out=(~s.ok)|np.isin(s.L,[i+1 for i in sky]); can=np.isin(s.L,[i+1 for i,T in enumerate(s.T) if T.kind in('wall','flat','corner') and T.opt.get('sky',True)])&(s.W.y1-s.yy/PPU>getattr(s,'low_sky',4.2)); z=cv2.morphologyEx(u8((pal&can)|out),cv2.MORPH_CLOSE,disc(1))>0; k,l=cv2.connectedComponents(u8(z),connectivity=4); hit=np.unique(l[out]); hit=hit[hit>0]; g=np.isin(l,hit)&can&(pal|(cv2.dilate(u8(np.isin(l,hit)&pal&can),disc(1))>0)); a_=np.isin(s.L,[i+1 for i,T in enumerate(s.T) if T.opt.get('airy')]); g|=a_&(cv2.dilate(u8(sift(a_&(lab[...,0]>55)&(lab[...,2]<7)&(lab[...,2]>-30)&(np.abs(lab[...,1])<9),12,1)),disc(1))>0); s.L[g]=sky[0]+1; n0=int(g.sum())
        u,v=s.W.m(np.stack([s.xx+.5,s.yy+.5],-1)).transpose(2,0,1); D=np.full(s.L.shape,99.,np.float32); Y=np.zeros(s.L.shape,np.float32); st=np.zeros(s.L.shape,bool); dm=np.zeros(s.L.shape,np.float32)
        for i,T in enumerate(s.T):
            k=s.L==i+1
            if T.kind!='none': D[k]=T.at(u[k],v[k]); Y[k]=T.shift(u[k],v[k])
        for i,T in enumerate(s.T):
            if T.kind not in('wall','flat') or T.opt.get('hard') or T.opt.get('tidy') is False or T.name in('riser','lip'): continue
            m=s.L==i+1; c=int(m.sum())
            if c<1800: continue
            y,x=np.nonzero(m); q=(slice(max(y.min()-30,0),y.max()+31),slice(max(x.min()-30,0),x.max()+31)); m=m[q]; me=np.where(m,D[q],0); j=nd.distance_transform_edt(~m,return_distances=False,return_indices=True); me=me[j[0],j[1]]; my=np.where(m,Y[q],0)[j[0],j[1]]; near=~m&(s.L[q]>0)&((D[q]<me-.03)|((D[q]<me+.02)&(np.abs(Y[q]-my)>.05)))
            if not near.any(): continue
            if T.kind=='wall':                                               # a scrap of wall between the legs of a table: the wall is painted whole behind them
                n_,l_,a_,_=cv2.connectedComponentsWithStats(u8(m),connectivity=4); nr=near&(D[q]<me-.05)
                for z_ in range(1,n_):
                    if a_[z_,4]>=1500: continue
                    b_=(slice(max(a_[z_,1]-3,0),a_[z_,1]+a_[z_,3]+3),slice(max(a_[z_,0]-3,0),a_[z_,0]+a_[z_,2]+3)); i_=l_[b_]==z_; r_=(cv2.dilate(u8(i_),disc(2))>0)&~m[b_]
                    if r_.any() and nr[b_][r_].mean()>=.85: st[q][b_]|=i_; dm[q][b_]=np.where(i_,me[b_],dm[q][b_])
            d=nd.distance_transform_edt(~near); w=(m&(d>5)).astype(np.float32); L_=lab[q]; o=np.zeros_like(L_); got=np.zeros(m.shape,np.float32)
            for sg in(9,28):
                A=cv2.GaussianBlur(L_*w[...,None],(0,0),sg); B=cv2.GaussianBlur(w,(0,0),sg); t=np.clip(B/.10,0,1)*(1-got); o+=A/(B[...,None]+1e-4)*t[...,None]; got+=t
            e=(L_-o)*np.float32([1,1.15,1.15]); df=np.linalg.norm(e,axis=2); f=m&(got>.5)&(d<reach)&((e[...,0]<-11)|(df>19)); k,l=cv2.connectedComponents(u8(cv2.morphologyEx(u8(f),cv2.MORPH_CLOSE,disc(1)))*u8(m),connectivity=8); hit=np.unique(l[d<2.6]); f=np.isin(l,hit[hit>0]); f=cv2.dilate(u8(f),disc(1))*u8(m)>0; f=sift(f,10,1); g=cv2.morphologyEx(np.pad(u8(f),8),cv2.MORPH_CLOSE,disc(6))[8:-8,8:-8]>0; f=sift(f|(g&m&(d<reach*.6)),T.opt.get('crumb',34),12); st[q]|=f; dm[q]=np.where(f,me,dm[q])
        if st.any():
            j=nd.distance_transform_edt(~st,return_distances=False,return_indices=True); dm=dm[j[0],j[1]]; at=lambda x,y,dm=dm: (lambda p:dm[np.clip(np.floor(p[1]).astype(int),0,s.h-1),np.clip(np.floor(p[0]).astype(int),0,s.w-1)])(s.W.px(np.asarray(x,float),np.asarray(y,float))); by=s.L.copy(); T=Thing('stray',d=at,kind='none',mask=st); T.from_=by; s.T.append(T); s.D[st]=dm[st]; s.L[st]=len(s.T)
        print('   tidy: sky %d px, crumbs %d px'%(n0,st.sum()))
    def glow(s):
        """the soft glow the painter's colours have towards the open sky: it goes as the street stands up, and until then with whatever it lies round"""
        if not s.glow_.any(): return
        u,v=s.W.m(np.stack([s.xx+.5,s.yy+.5],-1)).transpose(2,0,1); D=np.zeros(s.L.shape,np.float32); Y=D.copy(); k=np.zeros(s.L.shape,bool)
        for i,T in enumerate(s.T):
            if T.kind!='none': m=(s.L==i+1)&s.ok; D[m]=T.at(u[m],v[m]); Y[m]=T.shift(u[m],v[m]); k|=m
        j=nd.distance_transform_edt(~k,return_distances=False,return_indices=True); f=lambda a:(lambda x,y:(lambda p:a[np.clip(np.floor(p[1]).astype(int),0,s.h-1),np.clip(np.floor(p[0]).astype(int),0,s.w-1)])(s.W.px(np.asarray(x,float),np.asarray(y,float)))); D,Y=D[j[0],j[1]],Y[j[0],j[1]]; s.T.append(Thing('glow',d=f(D),dy=f(Y),kind='none',mask=s.glow_.copy())); s.L[s.glow_]=len(s.T)
    def outlines(s,tol=1.7):
        """the things' outlines, each edge shared by the two that meet there: a line of the painter's hand, without the pixels' teeth (leaves and small things keep theirs closer)"""
        L=np.pad(s.L,1); a=L[:-1]!=L[1:]; b=L[:,:-1]!=L[:,1:]; y,x=np.nonzero(a); h_=np.stack([np.c_[x,y+1],np.c_[x+1,y+1]],1); y,x=np.nonzero(b); v_=np.stack([np.c_[x+1,y],np.c_[x+1,y+1]],1); e=np.r_[h_,v_].astype(float)-1; ln=shapely.get_parts(shapely.line_merge(shapely.multilinestrings(shapely.linestrings(e))))
        fine=np.array([True]+[T.kind in('leaf',) or T.opt.get('fine',False) for T in s.T]); area=np.bincount(s.L.ravel(),minlength=len(s.T)+1); p0=shapely.get_coordinates(shapely.get_point(ln,0)); p1=shapely.get_coordinates(shapely.get_point(ln,1)); mid=(p0+p1)/2; flat=np.abs(p1[:,1]-p0[:,1])<.5; g=lambda x,y:L[np.clip(np.floor(y).astype(int)+1,0,L.shape[0]-1),np.clip(np.floor(x).astype(int)+1,0,L.shape[1]-1)]
        A=np.where(flat,g(mid[:,0],mid[:,1]-.5),g(mid[:,0]-.5,mid[:,1])); B=np.where(flat,g(mid[:,0],mid[:,1]+.5),g(mid[:,0]+.5,mid[:,1])); small=np.minimum(np.where(A>0,area[A],1e9),np.where(B>0,area[B],1e9)); t=np.where(fine[A]&(A>0)|fine[B]&(B>0),.7,np.where(small<900,.9,tol)); ln=np.array([shapely.simplify(q,k) for q,k in zip(ln,t)]); g_=shapely.get_parts(shapely.polygonize(shapely.get_parts(shapely.unary_union(ln)))); c=shapely.get_coordinates(shapely.point_on_surface(g_)); i=s.L[np.clip(np.floor(c[:,1]).astype(int),0,s.h-1),np.clip(np.floor(c[:,0]).astype(int),0,s.w-1)]; inn=(c[:,0]>=0)&(c[:,1]>=0)&(c[:,0]<s.w)&(c[:,1]<s.h); k=(i>0)&inn; q,i=g_[k],i[k]
        for n,T in enumerate(s.T): T.see=[Polygon(p.exterior,p.interiors) for p in q[i==n+1] if p.area>6]
        return q,i
    # ---- what was hidden ----------------------------------------------------------------------------------------------------------------
    def whole_ok(s,margin=1.):
        if not hasattr(s,'okp'): s.okp={}
        if margin not in s.okp: s.okp[margin]=one([p.buffer(-margin) for p in polys(s.okw,1.,200)])
        return s.okp[margin]
    def m_of(s,ps): 
        m=np.zeros((s.h,s.w),bool)
        for p in ps: m|=inside(p,s.h,s.w)
        return m
    def away(s,T):
        """how far back everything stands. An opening that this thing goes on behind (opt through) does not count"""
        n=[j+1 for j,q in enumerate(s.T) if q.name in T.opt.get('through',())]; return np.where(np.isin(s.L,n),-1.,s.D) if n else s.D
    def hidden(s):
        """how each thing goes on behind the ones before it: a thing drawn by hand by its own outline, one that was found in the picture across what crosses it, and a little way in behind what hides its end"""
        ok=one([p.buffer(-1.5) for p in polys(s.ok,1.,200)]); okw=one([p.buffer(-1.5) for p in polys(s.okw,1.,200)])
        solid=[j+1 for j,q in enumerate(s.T) if q.kind in('wall','corner','hole') and q.name not in('lip','riser')]
        for i,T in enumerate(s.T):
            v=one([p.buffer(0) for p in T.see]) if T.see else Polygon(); T.v=v
            if v.is_empty: T.h=[]; T.f=[]; continue
            if T.full is not None: h=diff(T.full.buffer(.03*PPU,join_style='mitre') if T.kind=='hole' else T.full,v)      # (a pane goes on a little way under the wall it is cut in)
            elif T.kind in('leaf','hole','none','ground') or T.opt.get('open'): h=Polygon()
            else: hull=v.convex_hull; near=one([p.buffer(0) for q in s.T[i+1:] for p in q.see if p.intersects(hull)] or [Polygon()]); r=T.opt.get('bridge',20); h=diff(both(one([v.buffer(r).buffer(-r),both(hull,v.buffer(T.opt.get('guess',12)))]),near),v)
            if T.kind=='wall' and T.name not in('riser','lip') and T.opt.get('skirt',True):
                m=s.m_of(s.parts_(v)); y,x=np.nonzero(m); q=(slice(max(y.min()-200,0),y.max()+201),slice(max(x.min()-200,0),x.max()+201)); far=nd.distance_transform_edt(~m[q])/PPU; Dq=s.D[q]; u,v_=s.W.m(np.stack([s.xx[q]+.5,s.yy[q]+.5],-1)).transpose(2,0,1); at=T.at(u,v_); g=~m[q]&(Dq>=0)&(Dq<at-.015)&(Dq>at-.27)&(far<1.65*(at-Dq)+.03)&np.isin(s.L[q],solid); g=sift(cv2.morphologyEx(u8(g),cv2.MORPH_OPEN,disc(1))>0,60,30)
                if g.any(): k_=np.zeros_like(m); k_[q]=g; T.sk=k_; h=one([h]+[p.buffer(.8) for p in polys(k_,1.2,30)]); h=diff(h,v)
            if not h.is_empty and h.area>6:
                k=s.m_of(s.parts_(h)); y,x=np.nonzero(k); u,v_=s.W.m(np.stack([x+.5,y+.5],-1)).T; z=np.zeros_like(k); z[y,x]=s.away(T)[y,x]>T.at(u,v_)+T.opt.get('under',.004)-.0005; z=cv2.morphologyEx(u8(z),cv2.MORPH_OPEN,disc(1))>0
                if z.any(): h=diff(h,one([p.buffer(.4) for p in polys(z,.8,6)]))
            h=both(h,Box(0,0,s.w,s.h)); h=both(h,okw if T.kind=='wall' else one([ok,T.full]) if T.full is not None and not T.opt.get('open') and not T.opt.get('inside') else ok); h=h.buffer(-.6).buffer(.6); T.h=[p for p in s.parts_(h) if p.area>7]; f=one([v]+[p.buffer(.8) for p in T.h]).buffer(0); T.f=[Polygon(p.exterior,[r for r in p.interiors if Polygon(r).area>60]) for p in s.parts_(f) if p.area>30]
    def paint(s,T):
        """the picture of that thing alone: its own paint where one sees it, and what it must look like where one does not"""
        if getattr(T,'pic',None) is not None: return T.pic
        src=s.im; m=s.m_of(T.h)
        if not m.any(): T.pic=src; return src
        v=cv2.erode(u8(s.m_of([p.buffer(0) for p in T.see])),disc(1))>0; m&=~v; i=s.T.index(T)+1; n=[j+1 for j,q in enumerate(s.T) if q.opt.get('night')]; n=cv2.dilate(u8(np.isin(s.L,n)&(s.sub==i)),disc(4))>0 if n else np.zeros_like(m); n&=(s.sub==i)|(s.L==i)
        if n.any(): src=np.where(n[...,None],s.day,src); m&=~n; v=v|n         # by day the place under a tool the night's painting shows
        if not m.any(): T.pic=src; return src
        os.makedirs(R+'street/clean',exist_ok=True); how=T.opt.get('fill') or ('wall' if T.kind=='wall' else lengthways(T) or 'lama'); lead=how in('x','y') or not isinstance(how,str); k=hashlib.md5(np.packbits(m).tobytes()+np.packbits(v).tobytes()+str(how).encode()+str((T.opt.get('skin'),T.opt.get('feather'),T.seed)).encode()+src[::16,::16].tobytes()).hexdigest()[:10]; f=R+f'street/clean/{s.name}_{T.name}_{k}.png'; 
        if not m.any(): T.pic=src; return src
        y,x=np.nonzero(m); b=(slice(max(y.min()-8,0),y.max()+9),slice(max(x.min()-8,0),x.max()+9))
        if not os.path.exists(f):
            for o in os.listdir(R+'street/clean'):
                if o.startswith(f'{s.name}_{T.name}_') and len(o)==len(os.path.basename(f)): os.remove(R+'street/clean/'+o)
            g=cv2.dilate(u8(m),disc(2))>0
            if how=='wall' and v.sum()>9000:
                try: a=plain(src,g,~v,grow=2,seed=T.seed,block=T.opt.get('block',96),lap=26)[0]
                except SystemExit: a=clean(bleed(src,v).astype(np.uint8) if v.sum()<3000 else src,g|(~v&(cv2.dilate(u8(g),disc(40))>0)),grow=0,fine=False)
            elif how=='bleed': a=G(bleed(src,v),2.); a=a.clip(0,255).astype(np.uint8)
            elif lead and v[b].sum()>60: a=src.copy(); a[b]=goes_along(np.asarray(src[b]),g[b]|~v[b],v[b],how).astype(np.uint8)
            elif (how=='lama' or lead) and max(2*nd.distance_transform_edt(m).max(),0)<T.opt.get('small',26): h_=u8(g|(~v&(cv2.dilate(u8(g),disc(7))>0))); a=src.copy(); a[b]=cv2.inpaint(bleed(src[b],v[b]|(h_[b]>0)&False if not v[b].any() else v[b]).astype(np.uint8) if (v[b]).sum()>30 else src[b],h_[b],4,cv2.INPAINT_TELEA)
            else: a=clean(src,g|(~v&(cv2.dilate(u8(g),disc(9))>0)&s.m_of([p.buffer(6) for p in T.f])),grow=0,fine=False)
            sk=T.opt.get('skin')
            if sk:
                cl=v&~leafgreen(src); e_=cv2.erode(u8(cl),disc(2))>0; cl=e_ if e_.sum()>400 else cl; hb,wb=a[b].shape[:2]; c_=np.zeros((hb,wb,3),np.float32); got=np.zeros((hb,wb),np.float32); sr=np.asarray(src[b],np.float32); w_=cl[b].astype(np.float32); med=np.median(np.asarray(src)[cl if cl.any() else v],0).astype(np.float32); lum=sr@np.float32([.114,.587,.299]); w_*=lum>.55*float(med@np.float32([.114,.587,.299]))
                for sg in(14,45,140): A=cv2.GaussianBlur(sr*w_[...,None],(0,0),sg); B=cv2.GaussianBlur(w_,(0,0),sg); t=np.clip(B/.12,0,1)*(1-got); c_+=A/(B[...,None]+1e-4)*t[...,None]; got+=t
                c_+=med*(1-got)[...,None]; t=skin(sk,hb,wb,(b[1].start+s.u0+T.seed*137,b[0].start+T.seed*61)); z=c_*t; k_=T.opt.get('feather',(4,16)); far=ss_(k_[0],k_[1],nd.distance_transform_edt(~v[b]))[...,None]; a=a.copy(); a[b]=(a[b]*(1-far)+z*far).clip(0,255).astype(np.uint8)
            cv2.imwrite(f,a[b])
        o=src.copy(); o[b]=np.where(m[b][...,None]|(~v[b][...,None]),cv2.imread(f),o[b]); T.pic=o; return o
    # ---- the shapes ---------------------------------------------------------------------------------------------------------------------
    def split(s,ps,T):
        """a face that bends is cut where it does"""
        c=T.opt.get('bend'); g=T.opt.get('grid'); o=list(ps)
        if c:
            xs=[-1e3]+sorted(float(s.W.px(x,0)[0]) for x in c)+[1e6]; o=[q for p in o for a,b in zip(xs[:-1],xs[1:]) for q in s.parts_(p.intersection(Box(a,-1e4,b,1e5)))]
        if g:
            r=[]
            for p in o:
                x0,y0,x1,y1=p.bounds; bx=[Box(a,b,a+g,b+g) for a in np.arange(np.floor(x0/g)*g,x1,g) for b in np.arange(np.floor(y0/g)*g,y1,g)]
                for q in shapely.intersection(p,np.array(bx)): r+=s.parts_(q)
            o=r
        return o
    @staticmethod
    def parts_(q): return [k for k in(q.geoms if hasattr(q,'geoms') else [q]) if k.geom_type=='Polygon' and k.area>.05]
    def build(s,M):
        s.byday()
        for T in s.T:
            M.now=T
            if not T.see: continue
            k=getattr(s,'_'+T.kind,None); (k or s._flat)(M,T)
        for q in s.more: s.extra(M,*q)
        for f in s.own: f(s,M)                                               # what is built by a hand of its own (scene.py)
        for q in s.floors: s._slab(M,*q)
        s.backing(M)
        M.now=None
    def backing(s,M,n=16,q=4,off=.05,low=1.45):
        """behind it all one coarse sheet in the colours of what stands there, a hand's breadth behind the deepest thing that is built at each place of the street as it stands (w 1): where two things
        do not quite meet one sees it and not the sky. It ends well inside of every outline"""
        from embreex import rtcore_scene as rs; from embreex.mesh_construction import TriangleMesh
        airy={'arm','crown','hbush','bloom','bushT','wv4','cypress','trunk','glow','ldrops'}|{T.name for T in s.T if T.kind=='leaf'}; P=[]; Y=[]
        for p in M.parts:
            if p['k'] or p['night'] or (p['sh']==-1).any() or p['who'] in airy or not len(p['t']): continue
            P.append(np.c_[p['v'][:,0]+p['dx'],p['v'][:,1]+p['dy'],p['v'][:,2]][p['t']]); Y.append(p['dy'][p['t']].mean(1))
        P,Y=np.concatenate(P),np.concatenate(Y); gh,gw=-(-s.h//q),-(-s.w//q); xx,yy=np.meshgrid(s.W.x0+(np.arange(gw)+.5)*q/PPU,s.W.y1-(np.arange(gh)+.5)*q/PPU); S_=rs.EmbreeScene(robust=True); TriangleMesh(S_,P.astype(np.float32))
        r=S_.run(np.stack([xx,yy,np.full(xx.shape,30.)],-1).reshape(-1,3).astype(np.float32),np.tile(np.float32([0,0,-1]),(gh*gw,1)),output=1); i=np.asarray(r['primID']).astype(int); hit=(i>=0).reshape(gh,gw); Z=np.where(hit,30-np.asarray(r['tfar']).reshape(gh,gw),-1.); YS=np.where(hit,Y[np.maximum(i,0)].reshape(gh,gw),0.)      # seen from behind: the deepest thing at each place
        cm=s.cutm[np.minimum(np.arange(gh)*q+q//2,s.h-1)][:,np.minimum(np.arange(gw)*q+q//2,s.w-1)]; op=sift(cv2.morphologyEx(u8(~hit&~cm),cv2.MORPH_OPEN,disc(2))>0,40)      # slits do not count as open: they are what it is for
        N=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); a3=np.linalg.norm(N,axis=1); fl=np.flatnonzero((np.abs(N[:,2])<.3*a3)&(a3>1e-5)); mm=np.clip(np.ceil(np.linalg.norm(P[fl][:,[1,2,0]]-P[fl],axis=2).max(1)/.04),1,120).astype(int); H,W_=-(-s.h//n),-(-s.w//n); g=np.flatnonzero(hit.ravel()); I=[(g//gw*q//n)*W_+g%gw*q//n]; ZZ=[Z.ravel()[g]]; YY=[YS.ravel()[g]]
        for u in np.unique(mm):                                              # what runs back shows no face to such an eye
            f=fl[mm==u]; a,b=np.array([(i,j) for i in range(u+1) for j in range(u+1-i)],float).T/u
            for k in range(0,len(f),max(1,2000000//len(a))):
                z=f[k:k+max(1,2000000//len(a))]; q3=P[z][:,None,0]*(1-a-b)[None,:,None]+P[z][:,None,1]*a[None,:,None]+P[z][:,None,2]*b[None,:,None]; q3=q3.reshape(-1,3); cx,cy=np.floor((q3[:,0]-s.W.x0)*PPU/n).astype(int),np.floor((s.W.y1-q3[:,1])*PPU/n).astype(int); w=(cx>=0)&(cy>=0)&(cx<W_)&(cy<H); I.append((cy*W_+cx)[w]); ZZ.append(q3[w,2]); YY.append(np.repeat(Y[z],len(a))[w])
        I,ZZ,YY=np.concatenate(I),np.concatenate(ZZ),np.concatenate(YY); o=np.argsort(ZZ,kind='stable'); B=np.full(H*W_,-1.); B[I[o]]=ZZ[o]; F=np.zeros(H*W_); F[I[o]]=YY[o]; B,F=B.reshape(H,W_),F.reshape(H,W_)
        for r_ in range(max(int((s.W.y1-2.2)*PPU/n),0)+1,H): k=B[r_-1]>B[r_]; B[r_]=np.where(k,B[r_-1],B[r_]); F[r_]=np.where(k,F[r_-1],F[r_])      # at the foot of the walls it goes straight down
        def deepest(A,G_,h_,w_,sh):                                          # the deepest of the places round each
            S4=np.stack([A[y:y+h_,x:x+w_] for y,x in sh],-1); F4=np.stack([G_[y:y+h_,x:x+w_] for y,x in sh],-1); j=S4.argmax(-1)[...,None]; return np.take_along_axis(S4,j,-1)[...,0],np.take_along_axis(F4,j,-1)[...,0]
        pd=lambda A,v:np.pad(A,1,constant_values=v); B,F=deepest(pd(B,-1.),pd(F,0.),H,W_,[(y,x) for y in(0,1,2) for x in(0,1,2)]); z,dy=deepest(pd(B,-1.),pd(F,0.),H+1,W_+1,[(0,0),(0,1),(1,0),(1,1)])
        gy,gx=np.mgrid[0:H+1,0:W_+1]; py,px=np.minimum(gy*n//q,gh-1),np.minimum(gx*n//q,gw-1); gr=np.clip(gy*n+(dy*PPU).round().astype(int),0,s.h-1); gc=np.minimum(gx*n,s.w-1); far=nd.distance_transform_edt(s.cutm)[gr,gc] if s.cutm.any() else np.zeros(z.shape); ok=(z>=0)&(far<=n*1.5)&(s.W.y1-gy*n/PPU>low)
        if op.any(): t,jo=nd.distance_transform_edt(~op,return_indices=True); jh=nd.distance_transform_edt(~hit,return_distances=False,return_indices=True); E=nd.maximum_filter(Z,3)[jh[0],jh[1]]; De=E[jo[0],jo[1]][py,px]; ok&=t[py,px]*q/PPU>=1.3*np.maximum(z+off-De,0)+.03
        k=sift(ok[:-1,:-1]&ok[1:,:-1]&ok[:-1,1:]&ok[1:,1:],12,conn=4); y,x=np.nonzero(k)
        if not len(y): return
        pe=lambda a:np.pad(a,((0,H*n-s.h),(0,W_*n-s.w)),mode='edge').reshape(H,n,W_,n).mean((1,3)); w=s.ok.astype(np.float32)+1e-4; c=np.stack([pe(s.im[...,e].astype(np.float32)*w) for e in range(3)],-1); w=pe(w); c=cv2.GaussianBlur(c,(0,0),1.6)/cv2.GaussianBlur(w,(0,0),1.6)[...,None]*.70
        i=lambda y,x:y*(W_+1)+x; T_=np.r_[np.c_[i(y,x),i(y,x+1),i(y+1,x+1)],np.c_[i(y,x),i(y+1,x+1),i(y+1,x)]]; us,T_=np.unique(T_,return_inverse=True); T_=T_.reshape(-1,3); gX,gY=gx*n*1.,gy*n*1.
        if s.cutm.any(): jy,jx=nd.distance_transform_edt(s.cutm,return_distances=False,return_indices=True)[:,gr,gc]; gX,gY=np.where(far>0,jx+.5,gX),np.where(far>0,jy+.5-dy*PPU,gY)      # not a finger's breadth into the neighbour's openings
        X_,Y_=s.W.m(np.stack([gX,gY],-1)).transpose(2,0,1)
        M.now=Thing('backing',dy=0.); M.add(s.W,0,np.c_[X_.ravel(),(Y_-dy).ravel(),(z+off).ravel()][us],M.item(c.clip(0,255),res=1.),np.c_[gx.ravel(),gy.ravel()][us].astype(float),T_); M.parts[-1]['dy']=dy.ravel()[us].astype(float); print('    the sheet behind it all: %d triangles, %.0f %% of the picture, %.0f %% open'%(len(T_),100*k.mean(),100*op.mean()))
    def feet(s,X,D,px,pz):
        """what stands on the floor keeps the light from it: close about its foot, and softly under all that is over it"""
        a=np.zeros((len(D),len(X)),np.float32); b=a.copy(); ix=lambda v:int(np.clip(np.searchsorted(X,v),0,len(X))); iz=lambda v:int(np.clip(np.searchsorted(D,v),0,len(D)))
        for T in s.T:
            if T.foot is None or T.on is not None or T.kind in('none','ground','leaf','hole') or callable(T.d) or not T.see: continue
            m=s.m_of(T.see); y,x=np.nonzero(m); low=s.W.y1-y/PPU<T.foot+.10; d=T.d; u=s.W.x0+x/PPU
            if T.kind=='round':
                if low.any(): c,r=(u[low].min()+u[low].max())/2,(u[low].max()-u[low].min())/2; XX,DD=np.meshgrid(X,D); a[((XX-c)**2+(DD-d-r)**2)<r*r]=1; b[((XX-c)**2+(DD-d-r)**2)<(1.25*r)**2]=1
                continue
            if low.any():
                h=np.zeros(len(X),bool); h[np.clip(np.searchsorted(X,np.unique(np.round(u[low],2))),0,len(X)-1)]=True; h=nd.binary_closing(h,iterations=2); a[iz(d):max(iz(d+min((T.opt.get('deep',.1) if callable(T.t) else T.t or .1),.12)),iz(d)+1),h]=1
                t_=T.opt.get('deep',0) if callable(T.t) else T.t or 0
                if t_>.3: a[iz(d+t_-.1):iz(d+t_)+1,h]=1
            b[iz(d):max(iz(d+((T.opt.get('deep',.1) if callable(T.t) else T.t or .1))),iz(d)+1),ix(u.min()):ix(u.max())]=1
        g=lambda m,q:cv2.GaussianBlur(m,(0,0),sigmaX=q*px,sigmaY=q*pz); return np.clip(.75*g(a,.035)+.60*g(a,.13)+.34*g(b,.16),0,.72)
    def _slab(s,M,name,x0,x1,rear,ys,ds,d0,y,k):
        fr=(lambda x,v=d0:np.full(np.shape(x),float(v))) if np.isscalar(d0) else (lambda x,v=d0:np.interp(x,*zip(*v))); d0=d0 if np.isscalar(d0) else float(min(q[1] for q in d0)); px,pz=k.get('px',200),k.get('pz',170); f=(lambda x:np.full(np.shape(x),float(rear))) if np.isscalar(rear) else (lambda x:np.interp(x,*zip(*rear))); n=max(2,int(np.ceil((x1-x0)/.21))+1); xs=np.linspace(x0,x1,n); dm=float(f(np.linspace(x0,x1,400)).max()); w,h=int(np.ceil((x1-x0)*px)),int(np.ceil((dm-d0)*pz)); X,D=x0+(np.arange(w)+.5)/px,d0+(np.arange(h)+.5)/pz
        q=k.get('scale',350.); t=cv2.imread(R+'gen/street/floor_out.png'); t=cv2.resize(t,None,fx=px/q,fy=pz/q,interpolation=cv2.INTER_AREA); H_,W_=t.shape[:2]; u=((X+k.get('at',0.))*px).astype(int)%(2*W_); u=np.where(u>=W_,2*W_-1-u,u); v=((D+k.get('off',0.))*pz).astype(int)%(2*H_); v=np.where(v>=H_,2*H_-1-v,v); im=t[np.ix_(v,u)].astype(np.float32)
        yp=(lambda d:np.interp(d,ds,ys)+np.maximum(np.asarray(d)-ds[-1],0)*(ys[-1]-ys[-2])/(ds[-1]-ds[-2])) if y is None or callable(y) else (lambda d:np.full(np.shape(d),float(ys[0])))
        fl=[T for T in s.T if (T.kind=='ground' or T.name=='floor2') and T.opt.get('light',True)]; m=s.m_of([p for T in fl for p in T.see]) if fl else np.zeros((s.h,s.w),bool); yq=lambda x,d:yp(d)
        if y is None and m.any():                                            # painted, the floor ends at the foot of the wall behind it: so it lies at rest
            c_=np.arange(s.w); t_=np.argmax(m,0); xc_=s.W.x0+(c_+.5)/PPU; ab=s.D[np.clip(t_-5,0,s.h-1),c_]; ok_=m.any(0)&(ab>.70*f(xc_))&(ab<90)&(xc_>x0-.3)&(xc_<x1+.3)
            if ok_.sum()>40: yt_=nd.median_filter(s.W.y1-t_[ok_]/PPU,41,mode='nearest'); xo_=xc_[ok_]; a_=float(yp(d0)); yq=lambda x,d:a_+(np.interp(x,xo_,yt_)-.006-a_)*np.clip((yp(d)-a_)/np.maximum(yp(f(x))-a_,1e-3),0,1)
            print('   ',name,'the painted floor ends at %.2f..%.2f (%d of %d columns)'%(*(np.percentile(s.W.y1-t_[ok_]/PPU,(5,95)) if ok_.any() else (0,0)),ok_.sum(),(m.any(0)).sum()))
        if m.sum()>4000:                                                     # the light that lies on the painted floor: its shadows, not its joints
            lo_=lambda z,q:cv2.GaussianBlur(z,(0,0),q*PPU); im_=s.im.astype(np.float32); m_=m.astype(np.float32); e=1e-3; A=lo_(im_*m_[...,None],.09)+lo_(im_*m_[...,None],.5)*.02; B_=lo_(m_,.09)+lo_(m_,.5)*.02; c=A/(B_[...,None]+1e-5); g=c@np.float32([.114,.587,.299]); ref=np.array([np.median(c[...,i][m&(g>np.percentile(g[m],70))]) for i in range(3)]); P=s.W.px(X[None]+0*D[:,None],np.minimum(yq(X[None]+0*D[:,None],D[:,None]+0*X[None]),ys[-1])); L_=cv2.remap((c/ref).astype(np.float32),(P[0]-.5).astype(np.float32),(P[1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); L_=G(L_,6.); deep=ss_(ds[-1],ds[-1]+.7,D)[:,None,None]; L_=np.clip(L_,.50,1.10)*(1-deep)+deep*np.clip(L_,.62,.92); mt=np.array([np.median(t[...,i]) for i in range(3)]); im=im*L_*(.5+.5*np.clip(ref/mt,.7,1.2))
        im=im*k.get('tone',1.); sh=s.feet(X,D,px,pz)[...,None]; im=im*(1-sh*np.float32([.80,1.,.98])); it=M.item(im,res=1.); m_=k.get('rows',5); G0=np.linspace(0,1,m_+1); Xg,J=np.meshgrid(xs,G0); Dg=fr(Xg)+(f(Xg)-fr(Xg))*J; yr=yq(Xg,Dg); yt=ground(Xg,Dg) if y is None else (y(Xg,Dg) if callable(y) else np.full(Xg.shape,float(y))); V=np.stack([Xg,yr,Dg],-1).reshape(-1,3); P=np.stack([(Xg-x0)*px,(Dg-d0)*pz],-1).reshape(-1,2); i=(np.arange(m_)[:,None]*n+np.arange(n-1)[None]).ravel(); M.now=Thing(name,dy=0.); M.add(s.W,0,V,it,P,np.r_[np.c_[i,i+1,i+n+1],np.c_[i,i+n+1,i+n]]); M.parts[-1]['dy']=(yt-yr).reshape(-1); M.parts[-1]['floor']=True
    def extra(s,M,how,name,x,pts,of,src,face,tone,k):
        T=s.of(of) if of!='wood' else s.T[0]; im=s.wood(k.get('across',False)) if of=='wood' else s.paint(T) if T.see else s.im; k={q:z for q,z in k.items() if q!='across'}; lime=k.pop('lime',None); sk=k.pop('skin','plaster' if how=='flank' and lime is not None else 'lime'); hue=k.pop('hue',None); inn=k.pop('inn',None); rear=k.pop('rear',None); own=k.pop('img',None); over=k.pop('over',()); slant=how=='flank' and not np.isscalar(x); now=Thing(name,**s.tie({**(dict(foot=T.foot,base=T.base,on=T.on,dy=T.dy,xc=T.xc,d=T.d) if of!='wood' else dict(xc=float(np.mean([q[0] for q in pts])) if how=='lie' else float(x if np.isscalar(x) else x[0]),d=float(min(q[1] if how=='lie' else q[0] for q in pts)))),**{q:z for q,z in k.items() if q!='res'}})); M.now=now; p=np.array(pts,float); X_=lambda d:np.full(len(d),float(x)) if np.isscalar(x) else x[0]+(np.asarray(d)-x[1])/(x[3]-x[1])*(x[2]-x[0])
        if how=='back':
            m=inside(s.P(*pts),s.h,s.w)&(((s.D>=0)&(s.D<x-.012))|np.isin(s.L,[j+1 for j,z in enumerate(s.T) if z.name in over])); m=cv2.erode(u8(m),disc(1))>0
            if not m.any(): print('   ',name,'has no room'); return
            g=s.m_of(T.see)&~leafgreen(s.im); md=np.median(im[g if g.any() else s.ok].reshape(-1,3).astype(np.float32),0) if hue is None else np.float32(hue); y_,x_=np.nonzero(m); x0,y0=x_.min()-2,y_.min()-2; c=skin(sk,y_.max()+3-y0,x_.max()+3-x0,(x0+s.u0,y0+s.v0))*md*tone; it=M.item(c.clip(0,255),res=k.get('res',.7))
            for q in polys(m,.9,30): V,t=tri(q); M.add(s.W,0,s.W.world(V,-x),it,V-[x0,y0],t)
            return
        if how=='reveal':
            d0,d1=face; c=shapely.get_coordinates(shapely.segmentize(shapely.LineString(p),.16)); d0,d1=[np.broadcast_to(np.asarray(z(c[:,0],c[:,1]) if callable(z) else z,float),(len(c),)) for z in(d0,d1)]; L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(c,axis=0),axis=1))]; g=np.gradient(c,L,axis=0); n=np.stack([-g[:,1],g[:,0]],-1)/np.linalg.norm(g,axis=1)[:,None]; n*=np.sign(((np.asarray(inn,float)-c)*n).sum(1).mean())
            m=s.m_of(T.see)&~leafgreen(s.im); md=np.median(im[m if m.any() else s.ok].reshape(-1,3).astype(np.float32),0) if hue is None else np.float32(hue); w,h=int(np.ceil(L[-1]*PPU))+2,int(np.ceil((d1-d0).max()*PPU))+2; u=(np.arange(w)-1)/PPU; N=np.stack([np.interp(u,L,n[:,i]) for i in(0,1)],-1); q=skin(sk,w,h,(int(c[0,1]*PPU),int(c[0,0]*PPU))).transpose(1,0,2)*md*tone*shade(N,k.get('low',.5),k.get('gain',.55))[None]*(1-.24*np.arange(h)/h)[:,None,None]
            it=M.item(q.clip(0,255),res=k.get('res',1.)); e=len(c); cr=c
            if rear is not None: r_=np.asarray(rear,float); l_=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]; cr=np.stack([np.interp(L,l_,r_[:,0]),np.interp(L,l_,r_[:,1])],-1)      # its inner edge lies on a line of its own from the first: a line at rest left the band between them empty once the painted one had gone
            V3=np.r_[np.c_[c,d0],np.c_[cr,d1]]; P=np.r_[np.c_[L*PPU+1,np.full(e,1.)],np.c_[L*PPU+1,1+(d1-d0)*PPU*(h-2)/max((d1-d0).max()*PPU,1.)]]; i=np.arange(e-1); M.add(s.W,0,V3,it,P,np.r_[np.c_[i,i+1,e+i+1],np.c_[i,e+i+1,e+i]])
            return
        if own is not None:                                                   # a wall with a picture of its own: (file, px a metre, the depth and the height at which it begins)
            t_=cv2.imread(R+own[0]); t_=cv2.resize(t_,None,fx=PPU/own[1],fy=PPU/own[1],interpolation=cv2.INTER_AREA).astype(np.float32)*tone; a=p[:,0].min(); P=np.stack([(p[:,0]-own[2])*PPU if face>0 else t_.shape[1]-1-(p[:,0]-own[2])*PPU,(own[3]-p[:,1])*PPU],-1); P=np.clip(P,0,[t_.shape[1]-1,t_.shape[0]-1]); V,t=tri(Polygon(P)); j=np.argmin(np.linalg.norm(V[:,None]-P[None],axis=2),1); x0,y0=np.floor(P.min(0)).astype(int); x1,y1=np.ceil(P.max(0)).astype(int)+1; it=M.item(t_[y0:y1,x0:x1].clip(0,255),res=k.get('res',.9)); M.add(s.W,0,np.c_[np.full(len(p),float(x[0] if slant else x)),p[:,1],p[:,0]][j],it,V-[x0,y0],t)
            if slant: M.parts[-1]['dx']+=(X_(p[:,0])-x[0])[j]
            return
        if lime is not None:                                                  # a long wall that runs back, plastered or of rough stone (skin='stone'), in the colours of the wall it belongs to. lime: (where along it one begins, 1 or -1)
            m=s.m_of(T.see)&~leafgreen(s.im) if of!='wood' else s.ok; md=np.median(im[m if m.any() else s.ok].reshape(-1,3).astype(np.float32),0) if hue is None else np.float32(hue); a=p[:,0].min(); ln=p[:,0].max()-a; wd=skin(sk,1,1) is not None and _skin[sk].shape[1]/PPU-.03; l0=max(min(lime[0],wd-ln),.01) if lime[1]>0 else min(max(lime[0],ln+.01),max(wd,ln+.01)); P=np.stack([(l0+lime[1]*(p[:,0]-a))*PPU,(p[:,1].max()+.03-p[:,1])*PPU],-1); V3=np.c_[np.full(len(p),float(x[0])) if slant else X_(p[:,0]),p[:,1],p[:,0]]; V,t=tri(Polygon(P)); j=np.argmin(np.linalg.norm(V[:,None]-P[None],axis=2),1); x0,y0=np.floor(P.min(0)).astype(int)-2; x1,y1=np.ceil(P.max(0)).astype(int)+2; c=skin(sk,y1-y0,x1-x0,(x0,y0+(int(hashlib.md5(name.encode()).hexdigest()[:4],16)/65535*max(_skin[sk].shape[0]-(y1-y0),0) if sk=='plaster' else 0)))*md*tone; it=M.item(c.clip(0,255),res=k.get('res',.8)); M.add(s.W,0,V3[j],it,V-[x0,y0],t)
            if slant: M.parts[-1]['dx']+=(X_(p[:,0])-x[0])[j]                 # (lying flat it is a line at the street's own edge)
            return
        if how=='flank': a=p[:,0].min(); P=np.stack([(src[0]+src[1]*(p[:,0]-a)-s.W.x0)*PPU,(s.W.y1-p[:,1])*PPU],-1); V3=np.c_[np.full(len(p),float(x[0])) if slant else X_(p[:,0]),p[:,1],p[:,0]]
        else: a=p[:,1].min(); y=face(p[:,0],np.full(len(p),a)) if callable(face) else np.full(len(p),float(face)); y=np.broadcast_to(np.asarray(y,float),(len(p),)).copy(); P=np.stack([(p[:,0]-p[:,0].min()+src[0]-s.W.x0)*PPU,(s.W.y1-src[1]-(p[:,1]-a))*PPU],-1); V3=np.c_[p[:,0],y,p[:,1]]
        if of=='wood': P=np.stack([(p[:,0]-p[:,0].min()+src[0])*PPU,(p[:,1]-a+src[1])*PPU],-1)      # (src: where on the planks one begins)
        poly=Polygon(P); 
        if not poly.is_valid: print('   ',name,'crosses itself'); return
        V,t=tri(poly); j=np.argmin(np.linalg.norm(V[:,None]-P[None],axis=2),1); x0,y0=np.floor(P.min(0)).astype(int)-2; x1,y1=np.ceil(P.max(0)).astype(int)+2; yy=np.clip(np.arange(y0,y1),0,s.h-1); xx=np.arange(x0,x1); w2=2*s.w-2; xx=np.abs(((xx%w2)+w2)%w2); xx=np.where(xx>=s.w,w2-xx,xx); c=im[np.ix_(yy,xx)].astype(np.float32)*tone; it=M.item(c,res=k.get('res',.8)); M.add(s.W,0,V3[j],it,V-[x0,y0],t)
        if slant: M.parts[-1]['dx']+=(X_(p[:,0])-x[0])[j]
        if how=='lie' and callable(face): M.parts[-1]['dy']+=(face(p[:,0],p[:,1])-y)[j]
    def wood(s,across=False):
        """planks (gen/street/wood_out.png, 3.6 m wide) as large as the stretch, at its own fineness; they run along the street or from front to back"""
        t=cv2.imread(R+'gen/street/wood_out.png'); f=PPU/426.7; t=cv2.resize(t,None,fx=f,fy=f,interpolation=cv2.INTER_AREA); t=t.transpose(1,0,2) if across else t; return np.pad(t,((0,max(s.h-t.shape[0],0)),(0,max(s.w-t.shape[1],0)),(0,0)),mode='symmetric')[:s.h,:s.w]
    def byday(s):
        """what lies under the things that are there by night only: by day the painting itself shows it"""
        i=s.T
        for n,N in enumerate(s.T):
            if not N.opt.get('night') or not N.see: continue
            m=s.L==n+1
            for j in np.unique(s.sub[m]):
                if j>0: s.T[j-1].day=getattr(s.T[j-1],'day',[])+[k for p in polys(m&(s.sub==j),.8,12) for k in s.parts_(p.buffer(1.).intersection(Box(0,0,s.w,s.h)))]
    def face(s,M,T):
        im=None
        for p in getattr(T,'day',[]):
            for q in s.split([p],T): V,t=tri(q); xy=s.W.m(V); M.live(s.W,xy,V+[s.u0,s.v0],T.at(*xy.T)+.002,t); M.parts[-1]['day']=True
        for p in s.split(T.see,T): V,t=tri(p); xy=s.W.m(V); M.live(s.W,xy,V+[s.u0,s.v0],T.at(*xy.T),t)
        if T.h:
            im=s.paint(T); all_=one(T.f) if T.kind=='wall' and not T.opt.get('under') and T.f else None
            for p in T.h:
                p0=p
                p=p.buffer(1.6+T.opt.get('under',0.)*PPU*1.7,join_style='mitre') if not T.opt.get('under') else s.behind(both(p.buffer(1.6+T.opt['under']*PPU*1.7),s.whole_ok(1.+T.opt['under']*PPU*1.1)),T)
                if all_ is not None: p=safe(lambda a_,b_:a_.union(b_),p,both(p0.buffer(5.),all_)).buffer(0)
                p=s.clear(p,T); L_=[k for k in s.parts_(p) if k.area>3]
                for p in L_:
                    c,m,x0,y0=crop(s.W,p,img=im,core=0); it=M.item(c,res=T.opt.get('hres',.7)); g=both(p,s.fillp); a=diff(p,s.fillp.buffer(-1.2)) if g.area>4 else p
                    for z,o_ in((a,0),(g,1)):
                        if z.area>4:
                            for q in s.split(s.parts_(z),T): V,t=tri(q); M.add(s.W,0,s.W.world(V,-T.at(*s.W.m(V).T)-T.opt.get('under',.004)),it,V-[x0,y0],t); M.parts[-1]['sh']=M.parts[-1]['sh']*0-2. if o_ else M.parts[-1]['sh']
    def clear(s,p,T):
        """without the hair's breadth in which it would lie before what stands further back beside it"""
        if not hasattr(s,'tree'): s.all_=[(q,k,q.kind=='none' and (q.name=='glow' or q.opt.get('gap',q.name in('sky','white','pale','beyond')))) for q in s.T for k in q.see]; s.tree=shapely.STRtree([k for _,k,_ in s.all_])
        e=T.opt.get('under',.004)-.0005
        for j in s.tree.query(p):
            q,k,gap=s.all_[j]
            if q is T or q.kind=='none' and not gap or q.name in T.opt.get('through',()): continue
            c=both(p,k)
            if c.is_empty or c.area<.05: continue
            x=s.W.m(shapely.get_coordinates(c)).T
            if getattr(q.d,'jamb',False):
                if (q.at(*x)-T.at(*x)).max()>e: p=diff(p,k.buffer(-.8))
                continue
            z=None if gap else q.at(*x)-T.at(*x)
            if gap and not c.intersects(s.fillp) or not gap and z.min()>e: p=diff(p,k)
            elif not gap and z.max()>3*e:                                    # what slants (a jamb, a ramp): only where it stands further back
                g=s.m_of(s.parts_(c.buffer(.7))); y_,x_=np.nonzero(g)
                if not len(y_): continue
                m_=s.W.m(np.stack([x_+.5,y_+.5],-1)).T; far=np.zeros_like(g); far[y_,x_]=q.at(*m_)>T.at(*m_)+e
                if far.any(): p=diff(p,one([h.buffer(.3) for h in polys(far,.6,2)]))
        return both(p,one([s.whole_ok(.3),s.fillp]))
    def behind(s,p,T):
        """that part of a patch only where what one sees there is no further back than the thing itself"""
        k=s.m_of(s.parts_(p)); y,x=np.nonzero(k)
        if not len(y): return p
        u,v=s.W.m(np.stack([x+.5,y+.5],-1)).T; z=np.zeros_like(k); z[y,x]=s.D[y,x]>T.at(u,v)+T.opt.get('under',.004)-.0005; z=cv2.morphologyEx(u8(z),cv2.MORPH_OPEN,disc(1))>0; return diff(p,one([q.buffer(.6) for q in polys(z,.8,6)])) if z.any() else p
    def colours(s,T,grow=8):
        """a thing's own paint, a piece of the picture only: (picture, mask, where it starts); close to the open sky the pale rim the painter left is not its colour"""
        if not hasattr(s,'far'): lab=cv2.cvtColor((s.im/255).astype(np.float32),cv2.COLOR_BGR2Lab); s.far=(~s.ok&~s.cutm)|np.isin(s.L,[i+1 for i,q in enumerate(s.T) if q.kind=='none' and q.name in('sky','white','pale','beyond')]); s.far=(cv2.dilate(u8(s.far),disc(3))>0)|((lab[...,0]>58)&(np.abs(lab[...,1])<8)&(lab[...,2]<13)&(lab[...,2]>-30)&(cv2.dilate(u8(s.far),disc(13))>0)); s.far|=(lab[...,1]>12)&(lab[...,2]<.8*lab[...,1]+8)&(cv2.dilate(u8(s.far),disc(6))>0)
        im=s.paint(T); m=s.m_of(T.f); y,x=np.nonzero(m); q=(slice(max(y.min()-grow,0),y.max()+grow+1),slice(max(x.min()-grow,0),x.max()+grow+1)); m=m[q]; c=m&~s.far[q]; g=c&~leafgreen(im[q]) if T.kind in('wall','hole') or 'roof' in T.name else c; c=g if g.sum()>.25*m.sum() else c; c=c if c.sum()>.25*m.sum() else m; return bleed(im[q],c),m,(q[1].start,q[0].start)
    def edge(s,M,T,t=None,skip=None):
        t=T.t if t is None else t; t=T.opt.get('tiles') or t
        if t is None: return
        im,m,at=s.colours(T); over=tiled(im,m,T.seed+int(T.xc*3)) if T.opt.get('tiles') else None; lev=s.W.px(0,(T.foot if T.foot is not None else 0)+.02)[1]; low=(lambda x,y:y>lev) if T.foot is not None and T.kind!='wall' else (lambda x,y:np.zeros(np.shape(x),bool)); sk=T.skip or skip; J=np.zeros((s.h,s.w),bool)
        if T.kind=='wall':                                                   # an opening shows the wall's thickness by its own sides (jamb, hole)
            for q in s.T:
                if (getattr(q.d,'jamb',False) or q.kind=='hole' and(q.wall==T.name or q.wall is T)) and not q.opt.get('rimless'): J|=s.m_of(q.see) if q.see else q.mask
            J=cv2.dilate(u8(J),disc(7))>0
            if getattr(T,'sk',None) is not None: J|=cv2.dilate(u8(T.sk),disc(4))>0      # where it only goes on behind the next wall it shows no end
        box=getattr(T,'box',False) and T.opt.get('box',True) and len(T.f)>0      # a post, a step, a crate: its sides follow the hand's straight lines, also where leaves hang over its edge
        for p in ([one(T.f)] if box else T.f):
            if p.area<60: continue
            r=lambda x,y:-T.at(x,y)-(t(x,y) if callable(t) else t); fr=lambda x,y:-T.at(x,y)-.002; on=lambda k,x,y:k[np.clip(np.asarray(y).astype(int),0,s.h-1),np.clip(np.asarray(x).astype(int),0,s.w-1)]; lo_=lambda x,y:low(x,y)|(np.asarray(x)<=.6)|(np.asarray(x)>=s.w-.6)|(np.asarray(y)>=s.h-.6)|on(s.nearcut,x,y)|on(J,x,y)
            for q in ([orient(k_,1.) for k_ in s.parts_(both(T.full,Box(0,0,s.w,s.h)))] if box else fitted(Polygon(p.exterior,[h for h in p.interiors if Polygon(h).area>400 and(T.kind!='wall' or T.opt.get('holes'))]),T.full if len(T.f)==1 else None)): rim(M,s.W,q,fr,r,im,m,at,snap=p,res=T.res*T.opt.get('sres',.6),inset=T.opt.get('inset',3.5),back=T.back,low=T.low,gain=T.gain,tone=T.tone,over=over,reach=45. if T.opt.get('tiles') else 11.,skip=(lambda x,y:lo_(x,y)|sk(*s.W.m(np.stack([x,y],-1)).T)) if sk else lo_)
    def _flat(s,M,T): s.face(M,T); s.edge(M,T)
    def _wall(s,M,T): s.face(M,T); s.edge(M,T)
    def _ground(s,M,T):
        T.opt.setdefault('grid',44)
        for p in s.split(T.see,T): V,t=tri(p); xy=s.W.m(V); M.live(s.W,xy,V+[s.u0,s.v0],T.at(*xy.T),t,shade=np.full(len(V),-1.))
    def film(s,M,T,dz=.01):
        """over what is made of cards, and over what is round, lies the painting itself; it goes as the street stands up"""
        for p in s.parts_(both(one([p.buffer(2.) for p in T.see]),Box(0,0,s.w,s.h))): V,t=tri(p); xy=s.W.m(V); M.live(s.W,xy,V+[s.u0,s.v0],T.at(*xy.T)-dz,t,shade=np.full(len(V),-1.))
        for p in getattr(T,'day',[]): V,t=tri(p); xy=s.W.m(V); M.live(s.W,xy,V+[s.u0,s.v0],T.at(*xy.T)-dz+.002,t,shade=np.full(len(V),-1.)); M.parts[-1]['day']=True
    def _none(s,M,T):
        if not hasattr(s,'hid'): s.hid=[(q,k) for q in s.T for k in q.h]; s.hidt=shapely.STRtree([k for _,k in s.hid])
        for p in T.see:
            rest=p; m=s.W.m(np.array([[p.centroid.x,p.centroid.y]])).T; own=float(T.at(*m)[0])
            for q,k in sorted((s.hid[j] for j in s.hidt.query(p)),key=lambda a:float(a[0].at(*m)[0])):
                if rest.is_empty or float(q.at(*m)[0])>own: break
                c=both(rest,k.buffer(1.7))
                if c.area<4: continue
                for z in s.parts_(c): V,t=tri(z); xy=s.W.m(V); M.live(s.W,xy,V+[s.u0,s.v0],np.minimum(T.at(*xy.T),q.at(*xy.T)-.012),t,shade=np.full(len(V),-1.))
                rest=diff(rest,k.buffer(1.7))
            for z in s.parts_(rest): V,t=tri(z); xy=s.W.m(V); M.live(s.W,xy,V+[s.u0,s.v0],T.at(*xy.T),t,shade=np.full(len(V),-1.))
    def whole(s,T,ax):
        """a round thing made whole: where something nearer covers one side of it, the other side turned over"""
        i=s.T.index(T)+1; v=s.m_of(T.see); v=sift(v,int(v.sum()*.12)+1); im=s.paint(T).astype(np.float32); L=s.L; old=s.m_of(T.f); hand=T.full is not None and len(T.full.exterior.coords)>7
        if hand: old=inside(T.full,s.h,s.w)
        if ax: v,L,old,im=v.T,L.T,old.T,im.transpose(1,0,2)
        ys=np.flatnonzero(v.any(1)); W_=v.shape[1]; a=np.argmax(v,1)[ys].astype(float); b=(W_-np.argmax(v[:,::-1],1))[ys].astype(float); hid=lambda x:L[ys,np.clip(x.astype(int),0,W_-1)]>i; la,lb=hid(a-2)|hid(a-4),hid(b+1)|hid(b+3); free=~la&~lb
        if hand: m=old; Y=np.flatnonzero(m.any(1)); c=float(np.median([np.flatnonzero(m[y])[[0,-1]].mean() for y in Y]))
        elif free.sum()<max(6,.12*len(ys)): m=sift(old,int(old.sum()*.3)+1); c=None
        else:
            c=float(np.median((a+b)[free]/2)); r=np.where(free,(b-a)/2,np.where(la&~lb,b-c,np.where(lb&~la,c-a,np.nan))); k=np.isfinite(r)&(r>2); r=np.interp(ys,ys[k],r[k]); r=np.where(free,r,np.maximum(r,np.maximum(b-c,c-a)*(la&lb))); cc=np.where(free,(a+b)/2,c); Y=np.arange(ys[0],ys[-1]+1); r=np.interp(Y,ys,r); cc=np.interp(Y,ys,cc); X=np.arange(W_)[None]+.5; m=np.zeros_like(v); m[Y]=np.abs(X-cc[:,None])<=r[:,None]
        if c is not None:                                                    # what nobody painted: each course in its own colour, with a trace of the other side's drawing
            e_=cv2.erode(u8(v),disc(1)).astype(bool); z=m&~e_; y,x=np.nonzero(z); w=np.clip((2*c-1-x).round().astype(int),0,W_-1); k=e_[y,w]; Y=np.flatnonzero(m.any(1)); lo=np.full((v.shape[0],3),np.nan); 
            gr=e_&~leafgreen(im); gr=gr if gr.sum()>.3*e_.sum() else e_
            for q in Y:
                if gr[q].sum()>5: lo[q]=np.median(im[q][gr[q]],0)
            r_=np.flatnonzero(np.isfinite(lo[:,0]))
            if len(r_)>2: lo=np.stack([nd.gaussian_filter1d(np.interp(np.arange(len(lo)),r_,lo[r_,q]),2.,mode='nearest') for q in range(3)],-1); im=im.copy(); a_=np.where(x>c,.84,1.02)[:,None]; mir=im[y,w]; im[y,x]=lo[y]*a_*skin(T.opt['skin'],*v.shape,(T.seed*137,0))[y,x] if T.opt.get('skin') else lo[y]*a_+np.where((k&gr[y,w])[:,None],.30*(mir-lo[y]),0)
        if ax: m,im=m.T,im.transpose(1,0,2)
        return im.clip(0,255),m
    def tuck(s,parts,T):
        """as long as the picture lies flat nothing of a thing lies where one sees what is further back: its corners there wait at its own edge"""
        i=s.T.index(T)+1; d=float(T.at(np.array([T.xc]),np.array([2.]))[0]); ok=cv2.erode(u8((s.L==i)|((s.D>=0)&(s.D<d-.003))),disc(1))>0
        if not ok.any(): return
        j=nd.distance_transform_edt(~ok,return_distances=False,return_indices=True)
        for p in parts:
            v=p['v']; q=s.W.px(v[:,0],v[:,1]); x,y=np.clip(np.floor(q[0]).astype(int),0,s.w-1),np.clip(np.floor(q[1]).astype(int),0,s.h-1); b=~ok[y,x]; n=s.W.m(np.stack([j[1][y,x]+.5,j[0][y,x]+.5],-1)); p['dx']=p['dx']+np.where(b,v[:,0]-n[:,0],0); p['dy']=p['dy']+np.where(b,v[:,1]-n[:,1],0); v=v.copy(); v[b,:2]=n[b]; p['v']=v
    def tuckline(s,parts,T):
        """a pot's mouth is a line as long as the picture lies flat: where that line would cross what stands in it or behind it, it waits below, inside the pot"""
        i=s.T.index(T)+1; own=s.L==i
        for p in parts:
            v=p['v'].copy(); q=s.W.px(v[:,0],v[:,1]); x=np.clip(np.floor(q[0]).astype(int),0,s.w-1); y=np.clip(np.floor(q[1]).astype(int),0,s.h-1); lo=int(y.min()); xs=np.arange(max(x.min(),0),min(x.max()+1,s.w)); c=own[lo:,xs].argmax(0)[own[lo:,xs].any(0)]; c=c[c<14]       # (further down something nearer covers it anyway)
            if not len(c): continue
            dy=(np.percentile(c,96)+2)/PPU; n=v[:,1]-dy; p['dy']=p['dy']+dy; v[:,1]=n; p['v']=v
    def _round(s,M,T):
        """a pot, a basket, a stump: round about an upright axis (axis 1: about one that lies)"""
        ax=T.opt.get('axis',0); n0=len(M.parts); im,m=s.whole(T,ax)
        sk=T.opt.get('sink',0)
        if sk and ax==0:
            y0=int(np.flatnonzero(m.any(1))[0])
            m[:y0+sk]=False
        q=m if ax==0 else m.T; ys=np.flatnonzero(q.any(1)); w=q.sum(1)[ys]; r=np.percentile(w,92)/2/PPU; fl=T.opt.get('flat',1.); d=float(T.at(np.array([T.xc]),np.array([2.]))[0]); tube(M,s.W,m,flat=fl,most=9.,step=T.opt.get('step',int(np.clip(len(ys)/30,3,7))),n=T.opt.get('n',11),img=im,centre=-(d+r*fl),smooth=T.opt.get('smooth',1.2),dark=0.,res=T.res,axis=ax,core=float(np.clip(1-8/max(np.percentile(w,92),1),.80,.95))); n=T.opt.get('n',11)
        for p,ph in((M.parts[-2],np.linspace(-np.pi/2,np.pi/2,n)),(M.parts[-1],np.linspace(np.pi/2,np.pi*1.5,n))): p['sh']=np.tile(1-T.opt.get('dark',.34)*.6*ss_(.55,1.,np.abs(np.sin(ph))),len(p['v'])//n)
        n1=len(M.parts)
        if ax==0 and T.opt.get('lid','open'): s.lid(M,T,im,m,d+r*fl,fl,T.opt.get('lid','open'))
        s.tuck(M.parts[n0:n1],T); s.tuckline(M.parts[n1:],T); s.film(M,T)
    def lid(s,M,T,im,m,dc,fl,how):
        """what one sees from above: a rim and the dark inside (open), or what fills it (a colour bgr, or 'full': its own paint)"""
        ys=np.flatnonzero(m.any(1)); y=int(ys[0]+max(2,T.opt.get('lip',3))); xs=np.flatnonzero(m[y]); x0,x1=xs[0],xs[-1]+1; c,r=(x0+x1)/2,(x1-x0)/2
        if r<4: return
        n=22; a=np.linspace(0,2*np.pi,n,endpoint=False); y0=float(ys[0]); w=T.opt.get('rim',.80); row=im[max(y-1,0):y+3,x0:x1].reshape(-1,3).astype(np.float32); col=np.median(row,0); ring=lambda q,dy,do=0.: (np.stack([c+q*r*np.cos(a),np.full(n,y0+dy)],-1),-(dc-fl*q*r/PPU*np.sin(a)*1.+do))
        rng=np.random.default_rng(T.seed+int(c)); tex=np.full((24,96,3),col,np.float32)*(1.06+.05*nd.gaussian_filter(rng.normal(0,1,(24,96)),1.6)[...,None]*3); it=M.item(tex.clip(0,255)); u=np.r_[np.arange(n),n]/n*94+1; P0,o0=ring(1.,0.); P1,o1=ring(w,0.); V=np.r_[s.W.world(np.r_[P0,P0[:1]],np.r_[o0,o0[:1]]),s.W.world(np.r_[P1,P1[:1]],np.r_[o1,o1[:1]])]; i=np.arange(n); M.add(s.W,0,V,it,np.r_[np.c_[u,np.full(n+1,2.)],np.c_[u,np.full(n+1,21.)]],np.r_[np.c_[i,i+1,n+1+i+1],np.c_[i,n+1+i+1,n+1+i]])
        deep=T.opt.get('fill_at',.10 if how=='open' else .03)*PPU; P2,o2=ring(w,deep); cc=col*.22 if isinstance(how,str) and how=='open' else col if isinstance(how,str) else np.float32(how); g=np.full((32,32,3),cc,np.float32)*(1+.10*nd.gaussian_filter(rng.normal(0,1,(32,32)),3.)[...,None]*3); it=M.item(g.clip(0,255)); wl=M.item((np.full((8,96,3),col*(.45 if how=='open' else .8),np.float32)).clip(0,255)); V=np.r_[s.W.world(np.r_[P1,P1[:1]],np.r_[o1,o1[:1]]),s.W.world(np.r_[P2,P2[:1]],np.r_[o2,o2[:1]])]; down=lambda V:(np.c_[V[:,0],np.full(len(V),V1y),V[:,2]],V[:,1]-V1y); V1y=float(s.W.world(P1[:1],o1[:1])[0,1]); V,y_=down(V); M.add(s.W,0,V,wl,np.r_[np.c_[u,np.full(n+1,1.)],np.c_[u,np.full(n+1,7.)]],np.r_[np.c_[i,i+1,n+1+i+1],np.c_[i,n+1+i+1,n+1+i]]); M.parts[-1]['dy']=M.parts[-1]['dy']+y_; V=np.r_[s.W.world(P2,o2),s.W.world(np.array([[c,y0+deep]]),np.array([-dc]))]; V,y_=down(V); M.add(s.W,0,V,it,np.r_[np.stack([16+14*np.cos(a),16+14*np.sin(a)],-1),[[16,16]]],np.c_[i,(i+1)%n,np.full(n,n)]); M.parts[-1]['dy']=M.parts[-1]['dy']+y_
    def _corner(s,M,T):
        """a square tower with a corner towards us (opt at: x of that corner, wide: how far its sides go back)"""
        s.face(M,T); c=T.opt['at']; w=T.opt['wide']; im=s.paint(T); m=s.m_of(T.f); m=sift(m,int(m.sum()*.3)+1); ys=np.flatnonzero(m.any(1)); st=np.unique(np.r_[ys[0],np.arange(ys[0],ys[-1],6),ys[-1]]); L=np.array([np.flatnonzero(m[y])[[0,-1]] for y in st],float)+[0,1]; xc=float(s.W.px(c,0)[0])
        for sd in(0,1):
            e=L[:,sd]; n=len(st); mid=(L[:,0]+L[:,1])/2; P=np.r_[np.c_[e,st],np.c_[mid,st]]; at=lambda q:T.at(*s.W.m(q).T); o=np.r_[-at(P[:n]),-(at(P[:n])+w)]; k=np.arange(n-1); a=xc if sd else L[:,0].min(); b=L[:,1].max() if sd else xc; x0,x1=int(min(a,b)),int(max(a,b)); it=M.item(im[st[0]:st[-1]+1,x0:x1][:,::-1].astype(np.float32)*(.62 if sd else .8)); W_=x1-x0-2; u=np.r_[np.full(n,1. if sd else W_),np.full(n,W_ if sd else 1.)]; M.add(s.W,0,s.W.world(P,o),it,np.c_[u,np.r_[st,st]-st[0]],np.r_[np.c_[k,k+1,n+k+1],np.c_[k,n+k+1,n+k]]); s.tuck(M.parts[-1:],T)
    def _leaf(s,M,T):
        o=T.opt; s.film(M,T,o.get('hi',.16)+.01); far=callable(T.d); d=0. if far else float(np.median(T.at(*s.W.m(np.argwhere(T.mask)[::50,::-1]+.5).T))); m=s.L==s.T.index(T)+1; n0=len(M.parts); leaves(M,s.W,m,o.get('lo',.02),o.get('hi',.16),size=o.get('size',30),seed=T.seed,tilt=o.get('tilt',.24),under=o.get('under',.44),stir=o.get('stir',.008),img=s.im,rest=-d,least=o.get('least',.16),bulge=o.get('bulge',.12))
        if far:
            for p in M.parts[n0:]:
                if o.get('dx'): c_=p['v'][4,:2] if len(p['v'])==9 else p['v'][:,:2].mean(0); p['dx']+=float(o['dx'](c_[0],c_[1]))
                if len(p['v'])==9: z=float(T.at(*p['v'][4,:2])); p['v'][:,2]+=z; p['sort']-=z
                else: z=T.at(p['v'][:,0],p['v'][:,1]); p['v'][:,2]+=z; p['sort']-=float(z.mean())
    def _hole(s,M,T):
        """an opening: what one sees in it stands further back, and the wall shows how thick it is all round. wall: the thing it is cut in"""
        s.face(M,T); w=[q for q in s.T if q.name==T.wall][0] if isinstance(T.wall,str) else T.wall; im,_,at=s.colours(w,60)
        for p in T.see:
            if p.area<200: continue
            f=lambda x,y:-w.at(x,y)-.002; r=lambda x,y:-T.at(x,y)-.003; keep=M.now; M.now=w
            for q in fitted(Polygon(p.exterior),T.full if len(T.see)==1 else None,q=80): rim(M,s.W,q,f,r,im,~inside(shapely.affinity.translate(q,-at[0],-at[1]),*im.shape[:2]),at,snap=p,flip=-1.,inset=3.5,back=.25,low=T.low,gain=T.gain,tone=T.tone,res=.6,skip=(lambda x,y:T.skip(*s.W.m(np.stack([x,y],-1)).T)) if T.skip else None)
            M.now=keep
    def make(s,M=None,tol=1.7):
        import time; t0=time.time(); s.cut(); s.tidy(); s.glow(); s.outlines(tol); s.hidden(); print(s.name,'cut into',len(s.T),'things, %.0f s'%(time.time()-t0)); M=M or Relief(); s.build(M); print('   built %.0f s, %d parts, %d triangles'%(time.time()-t0,len(M.parts),sum(len(p['t']) for p in M.parts))); return M
    def overlay(s,out,f=1.,tint=0.):
        q=(s.im*.8+40).clip(0,255).astype(np.uint8).copy(); q[~s.ok]=(150,110,150)
        if tint: rng=np.random.default_rng(4); c=rng.integers(30,255,(len(s.T)+1,3)); q=np.where((s.L>0)[...,None],q*(1-tint)+c[s.L]*tint,q).astype(np.uint8)
        q=cv2.resize(q,None,fx=f,fy=f,interpolation=cv2.INTER_CUBIC)
        for T in s.T:
            for p in T.see:
                for r in [p.exterior]+list(p.interiors): cv2.polylines(q,[np.round(np.array(r.coords)*f*8).astype(np.int32)],True,(0,0,255),1,cv2.LINE_AA,3)
        for T in s.T:
            if not T.see: continue
            p=max(T.see,key=lambda a:a.area); c=p.representative_point(); d=float(T.at(*s.W.m(np.array([[c.x,c.y]])).T)[0]); t='%s %.2f'%(T.name,d); a=(int(c.x*f)-14,int(c.y*f)+4); cv2.putText(q,t,a,0,.36,(255,255,255),3); cv2.putText(q,t,a,0,.36,(0,0,0),1)
        cv2.imwrite(out,q,[1,90])
