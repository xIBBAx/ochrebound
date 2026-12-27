# fill.py : what no painting ever saw of the near and ext surfaces, made from the paint of the same kind of surface next to it.
#   colour  = the broad colour of the nearest painted places of that material (in the world, not in the atlas)
#   texture = plaster, ashlar and paving: flat sheets painted for this (concepts/out/sheet_*.png), laid on in metres, never stretched;
#             everything else: the same paint, quilted, at the same size in metres; grain runs along a beam
# in: out/_a_*.png, grey/shell.npz   out: out/_a_full.png (8192x4096 bgra)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
import numpy as np, cv2, pickle, os
from scipy.spatial import cKDTree
R='/mnt/d/ochrebound-handoff/menu360/'; PX=150.; rng=np.random.default_rng(7)
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); q=np.load(R+'grey/shell.npz'); W=int(q['size']);H=int(q['height'])
v,uv,n,t,g,isl,mt=[q[k] for k in('v','uv','n','tri','group','island','mat')]; ms=[str(x) for x in q['mats']]
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); ti=isl[t[:,0]]; tm=np.zeros(isl.max()+1,int); tg=tm.copy(); tm[ti]=mt; tg[ti]=g
def side(nr): return 'up' if nr[1]>.7 else 'dn' if nr[1]<-.7 else 'side'
P=pickle.load(open(R+'out/_sw_fixed.pkl','rb'))
def take(key,ix): return [P[key][i][2] for i in ix if i<len(P[key])]
SRC={'plaster':take(('plaster_side',0),(4,5,6)),'floor':take(('stone_dn',0),(1,2,8)),'stone':take(('stone_side',1),(0,1,2,6,7))+take(('stone_side',0),(1,2,3,4)),'cob':take(('cob_dn',1),(0,1,2,4)),'water':take(('water_any',0),(0,1,2,3,4,5)),
     'wood':[p[:,4:-4] for p in take(('wood_up',0),(0,1,2,3,4))]+take(('wood_side',0),(1,2,3)),'leaf':take(('card_any',2),(0,1))}
def cut(e):                                                                  # cheapest seam down a strip of squared differences
    c=e.copy()
    for i in range(1,len(c)): l=np.r_[1e18,c[i-1,:-1]]; r=np.r_[c[i-1,1:],1e18]; c[i]+=np.minimum(np.minimum(l,c[i-1]),r)
    m=np.zeros(e.shape,np.float32); j=int(c[-1].argmin())
    for i in range(len(c)-1,-1,-1):
        m[i,j:]=1
        if i: lo=max(j-1,0); j=lo+int(c[i-1,lo:j+2].argmin())
    return cv2.GaussianBlur(m,(5,5),0)
def flat(p):                                                                 # broad light taken out, so pieces of sun and shade sit together
    p=p.astype(np.float32); s=min(p.shape[:2])*.3; w=cv2.GaussianBlur(p,(0,0),s,borderType=cv2.BORDER_REFLECT); return p-w+w.mean((0,1))
def quilt(src,size,b,o):
    src=[flat(p) for p in src if min(p.shape[:2])>=b+2]; mean=np.mean([p.mean((0,1)) for p in src],0); src=[p-p.mean((0,1))+mean for p in src]; s=b-o; k=int(np.ceil((size-o)/s)); out=np.zeros((k*s+o,k*s+o,3),np.float32)
    for r in range(k):
        for c in range(k):
            y,x=r*s,c*s; best=None
            for _ in range(60):
                p=src[rng.integers(len(src))]; i=rng.integers(p.shape[0]-b+1); j=rng.integers(p.shape[1]-b+1); B=p[i:i+b,j:j+b]; e=0
                if c: e+=((out[y:y+b,x:x+o]-B[:,:o])**2).sum()
                if r: e+=((out[y:y+o,x:x+b]-B[:o])**2).sum()
                if best is None or e<best[0]: best=(e,B)
                if not r and not c: break
            B=best[1]; m=np.ones((b,b),np.float32)
            if c: m[:,:o]=np.minimum(m[:,:o],cut(((out[y:y+b,x:x+o]-B[:,:o])**2).sum(-1)))
            if r: m[:o]=np.minimum(m[:o],cut(((out[y:y+o,x:x+b]-B[:o])**2).sum(-1).T).T)
            out[y:y+b,x:x+b]=out[y:y+b,x:x+b]*(1-m[...,None])+B*m[...,None]
    return out[:size,:size]
SET={'water':(768,80,22),'leaf':(1024,150,40)}
Q={}
for k,(z,b,o) in SET.items(): Q[k]=quilt(SRC[k],z,b,o); Q[k]=Q[k]-cv2.GaussianBlur(Q[k],(0,0),40,borderType=cv2.BORDER_REFLECT)
cv2.imwrite(R+'out/_quilt.jpg',np.clip(np.concatenate([cv2.resize(Q[k],(480,480))+128 for k in Q],1),0,255))
KIND=dict(plaster='plaster',cob='cob',water='water',wood='wood',card='leaf',dark='slab',tile='slab',stone='stone',cloth=None,brass=None,ink=None,paper=None,screen=None)
# painted samples in the world, per material and side
def green(q): q=q.astype(np.float32); return (q[...,1]>q[...,2]*.96)&(q[...,0]<q[...,1]*.72)     # leaves that hang before a wall are not the wall's own colour (b g r)
def hangs(p,c,r):                                                            # leaves, and the shade they throw round them: none of it is the stone's own colour
    q=cv2.GaussianBlur(p,(0,0),1.); m=(((q[...,1]>q[...,2]*.93)|(q[...,0]<q[...,1]*.45))&c).astype(np.uint8); m=cv2.morphologyEx(m,cv2.MORPH_OPEN,np.ones((2,2),np.uint8)); return (cv2.dilate(m,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)))>0) if m.sum()>.004*max(c.sum(),1) else green(cv2.GaussianBlur(p,(0,0),2))
def faraway(m,c): return m=='stone' and c[0]<-13 and 6.2<c[2]<10.6                  # the aqueduct going away: it stands in its own haze
def paved(m,sd,g_,V): return m=='stone' and sd=='dn' and g_==0 and abs(V[...,1].mean()-2.15)<.1      # the loggia's own tiles
pts={};info=[]; REF=cv2.imread(R+'out/_a_ref.png',0) if os.path.exists(R+'out/_a_ref.png') else C      # the legs keep the colour of what was painted on them (piers.py)
for i in range(isl.max()+1):
    idx=order[st[i]:st[i+1]]
    if len(idx)<3: info.append(None); continue
    U=uv[idx]*[W,H]-.5; V=v[idx].astype(np.float64); M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],V,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+3,[W,H]); info.append((M,x0,y0,x1,y1,U.min(0),U.max(0)))
    c=(REF if faraway(ms[tm[i]],V.mean(0)) else C)[y0:y1,x0:x1]>0
    if not c.any(): continue
    w=cv2.GaussianBlur(c.astype(np.float32),(0,0),6); L=cv2.GaussianBlur(A[y0:y1,x0:x1].astype(np.float32)*c[...,None],(0,0),6)/np.maximum(w,1e-3)[...,None]; s=max(4,int(np.sqrt((y1-y0)*(x1-x0)/400.))); yy,xx=np.mgrid[y0+s//2:y1:s,x0+s//2:x1:s]; k=c[yy-y0,xx-x0]
    if not k.any(): yy,xx=np.nonzero(c); yy=yy[::max(1,len(yy)//20)]+y0; xx=xx[::max(1,len(xx)//20)]+x0; k=c[yy-y0,xx-x0]
    yy,xx=yy[k],xx[k]
    if ms[tm[i]]!='card': lf=green(L[yy-y0,xx-x0]); yy,xx=yy[~lf],xx[~lf]
    if not len(yy): continue
    nr=n[idx[0]]; sd=side(nr); e_=int(tg[i])==2; r_=-.75<V[:,0].mean()<12.45 and V[:,2].mean()<-7.4 and V[:,1].mean()>2.1; fc=sd if sd!='side' else 'side%d%d'%(int(np.abs(nr[2])>np.abs(nr[0])),int(nr[np.argmax(np.abs(nr))]>0)); smp=(np.c_[xx,yy,np.ones(len(xx))]@M,L[yy-y0,xx-x0])
    lg=faraway(ms[tm[i]],V.mean(0)); m_='floor' if paved(ms[tm[i]],sd,tg[i],V) else ms[tm[i]]
    for key in((('legs',fc),) if lg else ())+((m_,sd,e_),(m_,sd,e_,r_),(m_,fc,e_,r_)): pts.setdefault(key,[]).append(smp)
def room(c): return -.75<c[0]<12.45 and c[2]<-7.4 and c[1]>2.1
T={}
for k,b in pts.items():
    p=np.concatenate([x[0] for x in b]); c=np.concatenate([x[1] for x in b])
    if k[0]=='plaster': l_=c@np.array([.11,.59,.30]); q_=l_>.66*np.median(l_); p,c=(p[q_],c[q_]) if q_.sum()>8 else (p,c)      # doors and shutters are not the wall's own colour
    T[k]=(cKDTree(p),c,np.median(c,0))
def broad(mat,sd,nr,ext,X):
    fc=sd if sd!='side' else 'side%d%d'%(int(np.abs(nr[2])>np.abs(nr[0])),int(nr[np.argmax(np.abs(nr))]>0))
    if faraway(mat,X.mean(0)) and ('legs',fc) in T and len(T[('legs',fc)][1])>8:      # each leg goes on in the colour its own upper part has
        tr,c,md=T[('legs',fc)]; d,j=tr.query(X,k=min(24,len(c))); w=1/(d+.35)**2; return (c[j]*w[...,None]).sum(-2)/w.sum(-1)[...,None]
    return broad_(mat,sd,nr,ext,X)
def broad_(mat,sd,nr,ext,X):                                             # the light on it: from paint that faces the same way, first; far from any paint, the usual colour of that kind of face
    fc=sd if sd!='side' else 'side%d%d'%(int(np.abs(nr[2])>np.abs(nr[0])),int(nr[np.argmax(np.abs(nr))]>0)); i_=room(X.mean(0)); num=0; den=0
    for key,w0 in(((mat,fc,ext,i_),1.),((mat,sd,ext,i_),.12),((mat,sd,ext),.02),((mat,'side',ext),.002),((mat,'side',not ext),.0004),(('plaster','side',ext),.00001)):
        if key not in T or len(T[key][1])<3: continue
        tr,c,md=T[key]; d,j=tr.query(X,k=min(24,len(c))); w=1/(d+.35)**2; loc=(c[j]*w[...,None]).sum(-2)/w.sum(-1)[...,None]; f=np.exp(-d[...,0]/2.5)[...,None]; q_=loc*f+md*(1-f); g_=w0/(1+d[...,:1]); num=num+q_*g_; den=den+g_
    return num/den
def level(i,soft):                                                        # the sheet's own large blotches kept, its cast taken out
    i=i.astype(np.float32); lab=cv2.cvtColor(i/255,cv2.COLOR_BGR2LAB); m=lab.reshape(-1,3).mean(0); lo=cv2.GaussianBlur(lab,(0,0),18); lab[...,1:]+=(m[1:]-lo[...,1:])*soft; lab[...,0]+=(m[0]-lo[...,0])*soft*.45; return np.clip(cv2.cvtColor(lab,cv2.COLOR_LAB2BGR)*255,0,255)
def joints(i):                                                            # cut a sheet from joint to joint, so its courses go on for ever
    g_=cv2.GaussianBlur(i.mean((1,2))[:,None].astype(np.float32),(0,0),sigmaX=5,sigmaY=5).ravel(); h=len(g_); a=int(g_[:h//9].argmin()); b=h-h//9+int(g_[-h//9:].argmin()); return i[a:b]
def ring(i,o):                                                            # the right end runs into the left end along the cheapest path: no mirror, no seam
    L,R_=i[:,:o].astype(np.float32),i[:,-o:].astype(np.float32); g_=lambda q:cv2.GaussianBlur(q,(0,0),2); m=cut(((g_(L)-g_(R_))**2).sum(-1).astype(np.float64)); m=cv2.GaussianBlur(m,(0,0),1.2)[...,None]; return np.concatenate([R_*(1-m)+L*m,i[:,o:-o].astype(np.float32)],1)
def big(i,size,b_,o_):                                                    # a larger wall out of large pieces of the painted one
    r=np.random.default_rng(11); i=i.astype(np.float32); s_=b_-o_; k=int(np.ceil((size-o_)/s_)); out=np.zeros((k*s_+o_,k*s_+o_,3),np.float32); sm=cv2.resize(i,None,fx=.25,fy=.25,interpolation=cv2.INTER_AREA); used=[]
    for y in range(k):
        for x in range(k):
            Y,X=y*s_,x*s_; best=None; O_=cv2.resize(out[Y:Y+b_,X:X+b_],None,fx=.25,fy=.25,interpolation=cv2.INTER_AREA); q4,b4=o_//4,b_//4
            for _ in range(160):
                f=int(r.integers(2)); a0=int(r.integers(0,sm.shape[0]-b4)); a1=int(r.integers(0,sm.shape[1]-b4)); B_=sm[a0:a0+b4,a1:a1+b4]; B_=B_[:,::-1] if f else B_; e=0.
                if x: e+=((O_[:,:q4]-B_[:,:q4])**2).mean()
                if y: e+=((O_[:q4]-B_[:q4])**2).mean()
                e+=sum(60*np.exp(-((a0-u[0])**2+(a1-u[1])**2)/(b4*.5)**2)*(1+(f==u[2])) for u in used[-(k+2):])
                if best is None or e<best[0]: best=(e,a0*4,a1*4,f)
            _,a0,a1,f=best; used.append((a0//4,a1//4,f)); B_=i[a0:a0+b_,a1:a1+b_]; B_=B_[:,::-1] if f else B_; m=np.ones((b_,b_),np.float32); D=out[Y:Y+b_,X:X+b_]
            if x: m[:,:o_]=np.minimum(m[:,:o_],cut(((D[:,:o_]-B_[:,:o_])**2).sum(-1).astype(np.float64)))
            if y: m[:o_]=np.minimum(m[:o_],cut(((D[:o_]-B_[:o_])**2).sum(-1).T.astype(np.float64)).T)
            out[Y:Y+b_,X:X+b_]=D*(1-m[...,None])+B_*m[...,None]
    return out[:size,:size]
SHEET={}
for k,tall,soft in(('stone',6.6,.55),('cob',6.7,.35),('plaster',2.0,.25)):      # picture, metres per pixel
    i=level(cv2.imread(R+f'up/sheet_{k}.png'),soft); mp_=tall/i.shape[0]
    if k=='plaster': i=cv2.resize(i,None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA); i=big(i,2600,520,170); i=ring(np.ascontiguousarray(ring(i,240).transpose(1,0,2)),240).transpose(1,0,2); mp_*=2
    else: i=ring(joints(i),520)
    SHEET[k]=[np.ascontiguousarray(np.clip(i,0,255).astype(np.uint8)),mp_]
i=level(cv2.imread(R+'up/sheet_tile.png'),.3); SHEET['tile']=[np.clip(i,0,255).astype(np.uint8),3.2/i.shape[0]]      # roofs: made to repeat as it is
def mirror(i,axis=(0,1)):                                                  # there and back: only for stone without courses
    for k in axis: i=np.concatenate([i,np.flip(i,k)],k)
    return np.ascontiguousarray(i)
i=cv2.imread(R+'up/sheet_floor.png'); SHEET['floor']=[i,.516*8/i.shape[1]]                      # eight terracotta tiles each way, joint to joint
i=level(cv2.imread(R+'up/sheet_slab.png'),.35); i=np.clip((i-i.mean((0,1)))*1.7+i.mean((0,1)),0,255).astype(np.uint8); SHEET['slab']=[mirror(i),2.4/i.shape[0]]
i=level(cv2.imread(R+'up/sheet_wood.png'),.12).astype(np.uint8); PLANK=i.shape[0]//6; WOOD=[i[k*PLANK+PLANK//28:(k+1)*PLANK-PLANK//28] for k in range(6)]; SHEET['wood']=[mirror(i[:PLANK*6],(1,)),1.8/i.shape[0]]
for k in range(6): SHEET['wood%d'%k]=[mirror(WOOD[k],(1,)),1.8/i.shape[0]]                      # one plank by itself: for a beam no wider than a plank
# the whole face a cell was cut from: which way a beam runs, how high a stone stands
FACE=np.arange(isl.max()+1); mem={}
def root(i):
    while FACE[i]!=i: FACE[i]=FACE[FACE[i]]; i=FACE[i]
    return i
for i in range(isl.max()+1):
    idx=order[st[i]:st[i+1]]; nn=np.round(n[idx[0]],2); pl=(tm[i],tg[i],*(nn+0.),round(float(n[idx[0]]@v[idx[0]]),2))
    for x in v[idx]:
        key=pl+tuple(np.round(x,3)+0.); j=mem.setdefault(key,i); a_,b_=root(i),root(j)
        if a_!=b_: FACE[a_]=b_
FACE=np.array([root(i) for i in range(isl.max()+1)]); BOX={}
for i in range(isl.max()+1): f=FACE[i]; V=v[order[st[i]:st[i+1]]].astype(np.float64); lo,hi=V.min(0),V.max(0); BOX[f]=(np.minimum(BOX[f][0],lo),np.maximum(BOX[f][1],hi)) if f in BOX else (lo,hi)
PTS={}
for i in range(isl.max()+1): PTS.setdefault(FACE[i],[]).append(v[order[st[i]:st[i+1]]].astype(np.float64))
def beam(i):                                                              # along, across, and how wide
    f=FACE[i]
    if f not in GR:
        Q_=np.concatenate(PTS[f]); nn=n[order[st[i]]].astype(np.float64); c_=Q_.mean(0); best=None; ref=np.cross(nn,[0,1,0] if abs(nn[1])<.9 else [1,0,0]); ref/=np.linalg.norm(ref); oth=np.cross(nn,ref)
        for a_ in np.radians(np.arange(0,180,3)):
            d_=ref*np.cos(a_)+oth*np.sin(a_); w_=np.cross(nn,d_); t_=(Q_-c_)@w_
            if best is None or np.ptp(t_)<best[0]-1e-4: best=(np.ptp(t_),d_,w_,t_.min())
        GR[f]=best+(c_,)
    return GR[f]
GR={}
SHADE=np.load(R+'grey/shade.npz') if os.path.exists(R+'grey/shade.npz') else None
LAID=cv2.imread(R+'out/_a_laid.png',0) if os.path.exists(R+'out/_a_laid.png') else np.zeros((H,W),np.uint8)
MIP={}
def lay(kind,a,b,scale,dens):                                             # a, b: metres across and down; dens: pixels a metre where it goes
    i,mp=SHEET[kind]; mp=mp*scale; lv=max(0,int(round(np.log2(max(1/mp/dens,1))*2))); key=(kind,lv)
    if key not in MIP: f=2**(-lv/2); p=cv2.resize(i,None,fx=f,fy=f,interpolation=cv2.INTER_AREA) if lv else i; MIP[key]=(np.pad(p,((2,2),(2,2),(0,0)),'wrap').astype(np.float32),p.shape,i.reshape(-1,3).mean(0))
    r,(h,w,_),mean=MIP[key]; x=(a/(i.shape[1]*mp))%1; y=(b/(i.shape[0]*mp))%1; mx,my=(x*w-.5+2).astype(np.float32),(y*h-.5+2).astype(np.float32); return cv2.remap(r,mx,my,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE),mean
SILL=np.median(np.concatenate([A[uv_y0:uv_y1,uv_x0:uv_x1][C[uv_y0:uv_y1,uv_x0:uv_x1]>0] for uv_x0,uv_y0,uv_x1,uv_y1 in [info[k][1:5] for k in range(len(info)) if info[k] is not None and ms[tm[k]]=='plaster' and abs(v[order[st[k]:st[k+1]],1].mean()-3.05)<.004 and 6<v[order[st[k]:st[k+1]],0].min() and v[order[st[k]:st[k+1]],0].max()<8.9 and v[order[st[k]:st[k+1]],2].max()<-7.7]]).astype(np.float32),0).astype(np.float32); print('sill colour',SILL)
SHA=SHADE['a'].astype(np.float32) if SHADE is not None else None; F=np.zeros((H,W,3),np.uint8); F[C>0]=A[C>0]; done=0
for i,inf in enumerate(info):
    if inf is None: continue
    M,x0,y0,x1,y1,lo,hi=inf; c=C[y0:y1,x0:x1]>0
    if c.all() and not LAID[y0:y1,x0:x1].any(): continue
    idx=order[st[i]:st[i+1]]; mat=ms[tm[i]]; sd=side(n[idx[0]]); h,w=c.shape; gy=np.linspace(y0,y1-1,max(2,h//24+1)); gx=np.linspace(x0,x1-1,max(2,w//24+1)); X,Y=np.meshgrid(gx,gy); X3=np.stack([X,Y,np.ones_like(X)],-1)@M
    B=broad('floor' if paved(mat,sd,tg[i],X3) else mat,sd,n[idx[0]],bool(tg[i]==2),X3.reshape(-1,3)).reshape(X.shape+(3,)).astype(np.float32); B=cv2.resize(B,(w,h),interpolation=cv2.INTER_LINEAR)
    if mat=='plaster' and sd=='dn' and X3[...,0].min()>-.6 and X3[...,2].max()<-7.6 and np.ptp(X3[...,1])<.02 and abs(X3[...,1].mean()-3.05)<.03: B[:]=SILL[None,None]      # the sills are one stone, in one light
    kind=KIND[mat]
    if paved(mat,sd,tg[i],X3): kind='floor'
    street_=abs(X3[...,2].mean()+7.85)<.03 and np.ptp(X3[...,2])<.02 and X3[...,1].max()<4.7      # the loggia's outer face, on the street: dressed stone, bare
    if mat=='stone' and sd=='side' and room(X3.reshape(-1,3).mean(0)) and not street_: kind='plaster'      # the loggia's walls and piers are limewashed, as they are painted
    if mat=='stone' and kind!='floor' and (sd!='side' or BOX[FACE[i]][1][1]-BOX[FACE[i]][0][1]<.36): kind='slab'     # tops, undersides and small pieces are one stone, not a wall
    if mat=='tile' and sd=='dn': kind='tile'                              # (the block-out's normals look inwards: 'dn' is a top)
    if kind:
        du,dv=M[0],M[1]; lu,lv=np.linalg.norm(du),np.linalg.norm(dv); xx,yy=np.meshgrid(np.arange(x0,x1),np.arange(y0,y1))
        if kind=='wood':
            wide,al_,ac_,b0_,c0_=beam(i); X_=xx[...,None]*du+yy[...,None]*dv+M[2]-c0_; a=X_@al_; b=X_@ac_-b0_; hh=hash((int(FACE[i])*7919)&0xffff); sc=1.
            if wide<.40: kind='wood%d'%(hh%6); hs=SHEET[kind][0].shape[0]*SHEET[kind][1]; sc=max(1.,wide/(hs*.98)); b=b+(hs*sc-wide)*((hh>>4)%97/96.)
            else: k_=max(1,round(wide/.30)); sc=wide/(k_*.30); b=b+.30*sc*(hh%6)
            a=a+(hh%53)*.37
        else:
            o=np.array([M[2][0],M[2][1],M[2][2]]); U3=xx[...,None]*du+yy[...,None]*dv+o; ax=np.abs(n[idx[0]])
            if ax[1]>.7: a,b=U3[...,0]*PX,(-U3[...,2] if kind=="cob" or (kind=='tile' and X3[...,2].mean()>-7.4) else U3[...,2])*PX
            else: a,b=(U3[...,0] if ax[2]>ax[0] else U3[...,2])*PX,-U3[...,1]*PX
        dens=1/max(lu,lv); s=PX*max(lu,lv)
        if kind[:4]=='wood':
            p_,mean=lay(kind,a,b,sc,dens); t_=p_/mean; B=B*(1+(t_-1)*(.8 if mat=='wood' else .5))
        elif kind=='floor':
            wx=xx*du[0]+yy*dv[0]+M[2][0]; ez=-(xx*du[2]+yy*dv[2]+M[2][2]+8.85); west=X3[...,0].mean()<4.2; ex=(wx+.15) if west else (wx-5.55)*.516/.37; ez=ez*.516/(.45 if west else .37); p_,mean=lay('floor',ex,ez,1.,dens); B=B*(p_/mean)
        elif kind in SHEET:
            ax_=int(np.argmax(np.abs(n[idx[0]]))); at_=float(M[2][ax_]+M[0][ax_]*(x0+x1)/2+M[1][ax_]*(y0+y1)/2); in_=room(X3.reshape(-1,3).mean(0)); sc=dict(stone=.62 if in_ else 1.17 if faraway(mat,X3.reshape(-1,3).mean(0)) else 1.,plaster=1. if in_ else 1.7,cob=1.,tile=1.,slab=1.)[kind]; piece=FACE[i]*.618%1 if kind=='slab' else 0.      # the long aqueduct: courses of .7 m, as they are painted over its arches
            p_,mean=lay(kind,a/PX+(at_*7.31 if ax_!=1 else 0)+piece*4,b/PX+(1. if kind=='stone' else 0)+piece*3,sc,dens); t_=p_/mean-1
            B=B*(1+t_*(.45 if mat=='dark' else 1.))
        else:
            z=Q[kind].shape[0]; tri=lambda s:np.abs((s%(2*z-2))-(z-1)); tex=Q[kind]                     # back and forth, never a cut
            if s>1.6: tex=cv2.GaussianBlur(tex,(0,0),s*.4)
            B=B+cv2.remap(tex,(z-1-tri(a)).astype(np.float32),(z-1-tri(b)).astype(np.float32),cv2.INTER_LINEAR)*(.85 if kind!='leaf' else 1)
    keep_=np.zeros((h,w,1),np.float32)
    if c.any() and (c.mean()>.01):                                                    # carry the painted edge's own tone a little way in
        old=A[y0:y1,x0:x1].astype(np.float32); s=min(24.,.08/np.linalg.norm(M[0])); s=max(s,2.); k=(c if mat=='card' else c&~hangs(old,c,max(2,int(.05/np.linalg.norm(M[0]))))).astype(np.float32); b=cv2.GaussianBlur(k,(0,0),s); lowo=cv2.GaussianBlur(old*k[...,None],(0,0),s)/np.maximum(b,1e-3)[...,None]; lowb=cv2.GaussianBlur(B*k[...,None],(0,0),s)/np.maximum(b,1e-3)[...,None]
        d=cv2.distanceTransform((~c).astype(np.uint8),cv2.DIST_L2,5); B+= (lowo-lowb)*(np.clip(b*8,0,1)*np.exp(-d/(3*s)))[...,None]
        m=cv2.GaussianBlur(cv2.erode(c.astype(np.float32),np.ones((3,3))),(0,0),1.6)[...,None]; m=np.where(c[...,None],np.maximum(m,np.clip((cv2.distanceTransform(c.astype(np.uint8),cv2.DIST_L2,5)-1)/5,0,1)[...,None]),0); B=old*m+B*(1-m); keep_=m*(1-LAID[y0:y1,x0:x1,None]/255.)
    if SHADE is not None and SHADE['sh'][i][0]>0:                            # where things meet there is less light: on what is filled in; the paintings have theirs
        ny,nx=SHADE['sh'][i]; o_=int(SHADE['off'][i]); g_=SHA[o_:o_+ny*nx].reshape(ny,nx); mx=((np.arange(x0,x1)-lo[0])/max(hi[0]-lo[0],1e-6)*(nx-1)).clip(0,nx-1).astype(np.float32); my=((np.arange(y0,y1)-lo[1])/max(hi[1]-lo[1],1e-6)*(ny-1)).clip(0,ny-1).astype(np.float32); MX,MY=np.meshgrid(mx,my)
        ao=np.clip(cv2.remap(g_,MX,MY,cv2.INTER_LINEAR),0,1)[...,None]; dark=(1-ao)*(1-.85*keep_); B=B*(1-dark*np.array([.60,.62,.56],np.float32))
    F[y0:y1,x0:x1]=np.clip(B+.5,0,255); done+=1
print('islands filled',done)
cv2.imwrite(R+'out/_a_fill.png',F); cv2.imwrite(R+'out/_fill.jpg',cv2.resize(F,(2000,1000),interpolation=cv2.INTER_AREA),[1,88])
