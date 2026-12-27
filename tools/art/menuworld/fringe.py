# fringe.py : what the painters let stick out past the walls they were given: the tiles along an eave, the ivy on a coping, a creeper's
#   outer leaves. The block-out is straight there and the sky lies behind it, so those few hand's breadths belonged to the sky and stayed
#   behind when the wall moved. They are pictures, and they get what a picture needs: a place of their own, at the depth of the wall they grow from.
# in:  out/sound.png, out/story.png and out/_story_own.npy (storyfar.py), cond/*.npz     out: Art/MenuWorld/fringe.png (cells of the painting, packed), out/fringe.bin (near, ext), cond/<view>_fringe.png
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
from dome import pushpull
import struct
CELL,TILE=48,64; GUT=(TILE-CELL)//2; G=lambda a,s:cv2.GaussianBlur(a,(0,0),s); el=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)); u8=lambda m:m.astype(np.uint8); ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1))
cells=[]                                                                    # (layer, four corners, tile rgba, painting's uv of the corners, how much it stirs)
def spread(c,a):
    w=np.where(a>.9,1.,0.).astype(np.float32); col=c*w[...,None]; tot=w.copy()
    for k in range(6): s_=1.1*1.9**k; q=G(w,s_); fl=(1-tot)*(q>1e-4); col+=G(c*w[...,None],s_)/np.maximum(q,1e-6)[...,None]*fl[...,None]; tot+=fl
    return col/np.maximum(tot,1e-6)[...,None]
DEEP={}
def given(V,h,w,ids=None):
    """where the painting looks at a wall that has given way to one with things on it (ids: only these)"""
    sys.path[:0]=[R+'tools/light',R+'tools/relief']; from page import solid; import relief_pieces as RP
    q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; S,_=solid(q); g=np.isin(q['island'][q['tri'][:,0]],RP.gone() if ids is None else ids); r=V.rays(w,h).reshape(-1,3).astype(np.float32); p=S.run(np.repeat(V.e[None].astype(np.float32),len(r),0),r,output=1)['primID'].astype(int); return ((p>=0)&g[np.maximum(p,0)]).reshape(h,w)
given.n=0
def unrailed(V,L,sol,box):
    """to the pixel what the walls cover there, with the balcony's rail left out: the eaves' foot shows over its bar and has to hang on the eaves, not on the bar"""
    sys.path.insert(0,R+'tools/light'); from page import solid
    q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; T=q['v'][q['tri']]; lo,hi=T.min(1),T.max(1); m=[str(x) for x in q['mats']]
    rail=(q['group']==0)&(q['mat']==m.index('dark'))&(lo[:,0]>13.39)&(hi[:,0]<15.21)&(lo[:,1]>5.13)&(hi[:,1]<5.64); q['tri']=q['tri'][~rail]; g=q['group'][~rail]; S,_=solid(q)
    x0,y0,x1,y1=box; xx,yy=np.meshgrid(np.arange(x0,x1)+.5,np.arange(y0,y1)+.5); H,W=sol.shape; d=np.stack([(xx/W*2-1)*V.t*V.ar,(1-yy/H*2)*V.t,np.ones_like(xx)],-1)@V.B.T; n=np.linalg.norm(d,axis=-1)
    r=S.run(np.repeat(V.e[None].astype(np.float32),d.shape[0]*d.shape[1],0),(d/n[...,None]).reshape(-1,3).astype(np.float32),output=1); p=r['primID'].reshape(n.shape); near=(p>=0)&(g[np.maximum(p,0)]==0); print('rail left out: %d triangles; the walls cover %.1f%% of the place'%(rail.sum(),100*near.mean()))
    sol[y0:y1,x0:x1]=near|((p>=0)&(g[np.maximum(p,0)]!=0)&sol[y0:y1,x0:x1]); h,w=L['near'].shape; k=W//w; dep=np.where(near,r['tfar'].reshape(n.shape)/n,1e9)
    a0,b0,a1,b1=-(-x0//k),-(-y0//k),x1//k,y1//k; c=dep[b0*k-y0:b1*k-y0,a0*k-x0:a1*k-x0].reshape(b1-b0,k,a1-a0,k).min((1,3)); DEEP['sl']=(slice(b0,b1),slice(a0,a1)); DEEP['near']=c
def page_matte(v,box):
    """the Story page knows its own things from what lies behind them (storyfar.py traced them along the ink: the eaves to the last tile, the gable, the end of the wall)"""
    V=View(v); L=V.layers(); p=cv2.imread(R+f'out/{v}.png',-1).astype(np.float32); H,W=p.shape[:2]; up=lambda m:cv2.resize(u8(m),(W,H),interpolation=cv2.INTER_LINEAR)>.5; c=p[...,:3]; own=np.load(R+f'out/_{v}_own.npy').astype(np.float32); assert own.shape==(H,W)
    sol=up(L['near']|L['ext']); x0,y0,x1,y1=box; inside=np.zeros((H,W),bool); inside[y0:y1,x0:x1]=True; unrailed(V,L,sol,(x0,y0,min(x1+160,W),min(y1+160,H))); din=cv2.distanceTransform(u8(sol),cv2.DIST_L2,5); off=cv2.distanceTransform(u8(~sol),cv2.DIST_L2,5); a=np.where(inside&(off<70)&~up(L['live']),own,0)
    n,l,s,_=cv2.connectedComponentsWithStats(u8(((a>.4)&~sol)|(sol&(din<4)&inside))); a=np.where(sol|(s[l,4]>40),a,0); near_=cv2.dilate(u8((a>.3)&~sol),el(9))>0      # and a little way in over the wall itself, thinning out, so that no line opens between the two
    red=G((c[...,2]-c[...,0])/np.maximum(c[...,2],1),.5); lum=G(c@np.float32([.114,.587,.299]),.5); a=a*(1-ss(.30,.16,red)*ss(100,128,lum)*(np.arange(W)<2740))      # a crumb of sky in the notch between two tiles is sky (what is pale further in is the wall's own shade)
    a=np.where(sol,np.where(near_,own*(1-ss(3,12,din)),0),a); a[~inside]=0; return V,L,sol,a,spread(c,a)
def matte(v,box):
    V=View(v); L=V.layers(); p=cv2.imread(story_page() if v=='story' else R+f'out/{v}.png',-1).astype(np.float32); H,W=p.shape[:2]; up=lambda m:cv2.resize(u8(m),(W,H),interpolation=cv2.INTER_LINEAR)>.5
    sol=up(L['near']|L['ext']); live=up(L['live']); c=p[...,:3]; x0,y0,x1,y1=box; inside=np.zeros((H,W),bool); inside[y0:y1,x0:x1]=True
    if v=='sound':
        seed=(c[...,0]<158)&(c[...,0]<c[...,2]+14)&~sol&~live&inside
        seed=cv2.morphologyEx(u8(seed),cv2.MORPH_OPEN,np.ones((2,2),np.uint8))>0
    else: seed=(p[...,3]>120)&(((c[...,2]-c[...,0])>26)|(c.max(-1)<96))&~sol&~live&inside
    n,l,s,_=cv2.connectedComponentsWithStats(u8(seed|(cv2.dilate(u8(sol),el(4))>0)&inside)); hit=np.unique(l[(cv2.dilate(u8(sol),el(3))>0)&inside]); seed&=np.isin(l,hit[hit>0]); seed&=cv2.distanceTransform(u8(~sol),cv2.DIST_L2,5)<110
    n,l,s,_=cv2.connectedComponentsWithStats(u8(seed)); big=np.zeros(n,bool); big[1:]=s[1:,4]>30; seed=big[l]
    # what lies behind: the sky as it goes on round it; how far a point is from that says how solid it is
    sky=(cv2.dilate(u8(seed),el(6))==0)&~sol&~live; f=4; sw=cv2.resize(sky.astype(np.float32),(W//f,H//f),interpolation=cv2.INTER_AREA); sc=cv2.resize(c*sky[...,None],(W//f,H//f),interpolation=cv2.INTER_AREA)/np.maximum(sw,1e-3)[...,None]; S=cv2.resize(pushpull(sc,(sw>.6).astype(np.float32)),(W,H),interpolation=cv2.INTER_LINEAR)
    d=np.abs(c-S).max(-1); lum=G(c@np.float32([.114,.587,.299]),.7); a=ss(16,64,d) if v=='sound' else p[...,3]/255*np.maximum(ss(10,42,G(c[...,2]-c[...,0],.7)),ss(120,72,lum));      # (behind the Story's eaves stands the giant in his mist: grey and cool)
    a=np.where(cv2.dilate(u8(seed),el(3))>0,a,0); a[live]=0
    if v=='story': a=np.maximum(a,cv2.morphologyEx(np.where(cv2.dilate(u8(seed),el(3))>0,a,0).astype(np.float32),cv2.MORPH_CLOSE,el(4))); a[live]=0
    a=a*(1-ss(150,185,c[...,0])*(1-ss(6,26,c[...,2]-c[...,0])))                    # a crumb of sky caught between two leaves is sky
    o_=cv2.morphologyEx(u8(a>.35),cv2.MORPH_OPEN,np.ones((2,2),np.uint8)); n,l,s,_=cv2.connectedComponentsWithStats(u8((o_>0)|(cv2.dilate(u8(sol),el(2))>0))); a=np.where((cv2.dilate(o_,el(2))>0)&((cv2.dilate(u8(sol),el(2))>0)|(s[l,4]>24)),a,0)
    # and a little way in over the wall itself, thinning out, so that no line opens between the two
    near_=cv2.dilate(u8(a>.3),el(9))>0; din=cv2.distanceTransform(u8(sol),cv2.DIST_L2,5); edge=din; a=np.where(sol,np.where(near_,1-ss(3,12,edge),0),a); a[~inside]=0; a=a*(1-ss(140,178,G(c[...,0],.6))*(1-ss(4,24,G(c[...,2]-c[...,0],.6))))
    w=np.where(a>.9,1.,0.).astype(np.float32); col=c*w[...,None]; tot=w.copy()
    for k in range(6): s_=1.1*1.9**k; q=G(w,s_); fl=(1-tot)*(q>1e-4); col+=G(c*w[...,None],s_)/np.maximum(q,1e-6)[...,None]*fl[...,None]; tot+=fl
    return V,L,sol,a,col/np.maximum(tot,1e-6)[...,None]
def _aq():
    """the long aqueduct's pieces that have given way to relief"""
    sys.path.insert(0,R+'tools/relief'); import relief_pieces as RP; q=np.load(R+'grey/shell.npz'); T=q['v'][q['tri']]; isl=q['island'][q['tri'][:,0]]; g=RP.gone(); k=np.isin(isl,g)&(q['group']==0)&(T[:,:,2].min(1)>6.2)&(T[:,:,0].max(1)<-13.)&(q['spur']>0); return np.unique(isl[k])
AQ=_aq()
for v,box in(('sound',(700,0,3500,2160)),('story',(2540,0,2800,1060))):
    V,L,sol,a,col=(page_matte if v=='story' else matte)(v,box); H,W=a.shape; z=V.depth(); lifef=R+f'out/life_{v}.png'; stir=cv2.resize(cv2.imread(lifef,-1)[...,2].astype(np.float32)/255,(W,H)) if os.path.exists(lifef) else np.zeros((H,W),np.float32); stir=G(stir,20.)
    lay=np.where(L['near'],1,np.where(L['ext'],2,0)); D=np.where(L['near'],z['near'],np.where(L['ext'],z['ext'],1e4)); h,w=D.shape
    if v=='story': o_=DEEP['near']<1e8; q_=lay[DEEP['sl']]; q_[:]=np.where(o_,1,np.where(q_==1,0,q_)); D[DEEP['sl']]=np.where(o_,DEEP['near'],np.where(q_==2,D[DEEP['sl']],1e4))
    _,lab=cv2.distanceTransformWithLabels(u8(lay==0),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); ys,xs=np.nonzero(lay); lut=np.zeros(lab.max()+1,int); lut[lab[ys,xs]]=np.arange(len(ys)); near_i=lut[lab]; inv=(1/np.maximum(D[ys,xs],.05))[near_i]; which=lay[ys,xs][near_i]; lost=given(V,h,w)[ys,xs][near_i]; aq=given(V,h,w,AQ)[ys,xs][near_i]      # the wall nearest to each point, and its 1/depth; is it the long aqueduct's, now standing out
    k_=W//w; got=[]; have={}
    for cy in range(0,H//CELL):
        for cx in range(0,W//CELL):
            sl=(slice(cy*CELL,(cy+1)*CELL),slice(cx*CELL,(cx+1)*CELL)); al=a[sl]; out=al*(~sol[sl])
            if out.max()<.25 and not (al.max()>.5 and out.max()>.05): continue
            m=cv2.resize(out,(CELL//k_,CELL//k_),interpolation=cv2.INTER_AREA)>.05; s2=(slice(cy*CELL//k_,(cy+1)*CELL//k_),slice(cx*CELL//k_,(cx+1)*CELL//k_)); i_,w_=inv[s2],which[s2]
            if not m.any(): m[:]=True
            g=1 if (w_[m]==1).mean()>=.5 else 2; q=i_[m&(w_==g)]; have[(cx,cy)]=(g,float(np.median(q)),float(np.percentile(q,90)/max(np.percentile(q,10),1e-6)))
    # corners: each from the cells round it that hang on the same wall
    def corner(x,y,g,me):
        t=[(have[c][1]) for c in((x-1,y-1),(x,y-1),(x-1,y),(x,y)) if c in have and have[c][0]==g and abs(np.log(have[c][1]/me))<.14]; return np.mean(t) if t else me
    m4=np.zeros((H,W),np.uint8)
    for (cx,cy),(g,me,sp) in have.items():
        co=[]
        for X,Y in((cx,cy),(cx+1,cy),(cx+1,cy+1),(cx,cy+1)):
            i=corner(X,Y,g,me); r=np.array([(X*CELL/W*2-1)*V.t*V.ar,(1-Y*CELL/H*2)*V.t,1.])@V.B.T; co.append((V.e+r*(.996/i),(X*CELL/W,1-Y*CELL/H),float(stir[min(Y*CELL,H-1),min(X*CELL,W-1)])))
        if v=='story' and np.mean([c[0][0] for c in co])>77.5: continue        # the tower it grew from was only painted: the street has its own end
        y0,x0=cy*CELL-GUT,cx*CELL-GUT; yy=np.clip(np.arange(y0,y0+TILE),0,H-1); xx=np.clip(np.arange(x0,x0+TILE),0,W-1); t=np.dstack([col[np.ix_(yy,xx)],a[np.ix_(yy,xx)]*255])
        m4[cy*CELL:(cy+1)*CELL,cx*CELL:(cx+1)*CELL]=u8((a*(~sol))[cy*CELL:(cy+1)*CELL,cx*CELL:(cx+1)*CELL]>.04)*255
        if g==2 and lost[cy*CELL//k_:(cy+1)*CELL//k_,cx*CELL//k_:(cx+1)*CELL//k_].mean()>.5: given.n+=1; continue
        if aq[cy*CELL//k_:(cy+1)*CELL//k_,cx*CELL//k_:(cx+1)*CELL//k_].mean()>.5: given.n+=1; continue      # the ivy on the long aqueduct's parapet is leaves of its own by now (relief/loggia.py, aqueduct)      # this eave has tiles of its own by now, and its creeper leaves (relief/)
        cells.append((g,co,t))
    cv2.imwrite(R+f'cond/{v}_fringe.png',m4); sp=np.array([q[2] for q in have.values()]); print(v,'cells',len(have),'near',sum(q[0]==1 for q in have.values()),'two walls in one cell',int((sp>1.15).sum()),'of the picture %.2f%%'%(100*(m4>0).mean()))
    bg=np.full((H,W,3),(200,0,200),np.float32); cv2.imwrite(f'/tmp/fringe_{v}.png',(col*a[...,None]+bg*(1-a[...,None])).clip(0,255).astype(np.uint8))
n=len(cells); cols=16; rows=int(np.ceil(n/cols)); Wp=cols*TILE; Hp=rows*TILE; T=np.zeros((Hp,Wp,4),np.float32)
MESH={1:([],[],[],[]),2:([],[],[],[])}
for k,(g,co,t) in enumerate(cells):
    cx,cy=(k%cols)*TILE,(k//cols)*TILE; T[cy:cy+TILE,cx:cx+TILE]=t; P,Q,A,I=MESH[g]; o=len(P); a_=[(cx+GUT,cy+GUT),(cx+GUT+CELL,cy+GUT),(cx+GUT+CELL,cy+GUT+CELL),(cx+GUT,cy+GUT+CELL)]
    for (p,uv,st),(x,y) in zip(co,a_): P.append(p); Q.append((x/Wp,1-y/Hp,st)); A.append((uv[0],uv[1],0.))
    I+= [o,o+1,o+2,o,o+2,o+3]
cv2.imwrite('/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/MenuWorld/fringe.png',np.clip(T+.5,0,255).astype(np.uint8))
with open(R+'out/fringe.bin','wb') as f:
    for g in(1,2): P,Q,A,I=MESH[g]; f.write(struct.pack('<ii',len(P),len(I))); [f.write(np.array(x,'<f4').tobytes()) for x in(P,Q,A)]; f.write(np.array(I,'<i4').tobytes())
print('packed',n,'cells into',Wp,'x',Hp,'; left out, for their walls have tiles and leaves that stand out:',given.n)
