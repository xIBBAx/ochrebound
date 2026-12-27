# lantern.py (after.py) : table, magic lantern, stool and hanging lamp painted from the Films painting to the edges it gave them (blender/traced.json), and behind them the floor, the wall
#   and the beams as they are where nothing stands before them; the Films painting's own sharp paint on all of the room it drew fine enough. Along every outline the engine shows the page, and the page had floor and wall on the old boxes, wood and brass on the wall.
#   The solid's edge and the painter's line are up to half a finger apart: every thing is read so that his line, whole, lies on its edge (ink.py). What he saw along itself (the lid's top) or not at all is
#   painted new: walnut on the lid, the boards run on, the dark plate behind the lens runs on behind the box.
from paint import *
from sheet import Sheet
import ink,sys
BOX=(((3.6,2.14,-12.7),(5.7,4.2,-10.6)),((1.8,2.14,-11.6),(3.3,2.62,-10.4)),((2.1,4.9,-13.8),(3.0,6.45,-13.0)))
ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
class Flat:                                                               # one piece, or a sheet of them in one plane
    def __init__(s,pg,q,i=None,k=None):
        if k is None: T=Texels(pg,i); s.isles=[i]; s.T=T; s.X,s.n,s.dens,s.sl=T.X,T.n.astype(float),T.dens,T.sl; s.own=np.zeros(T.X.shape[:2],np.uint8); u=np.round((T.U-[T.sl[1].start,T.sl[0].start])*16).astype(np.int32); t=q['tri'][q['island'][q['tri'][:,0]]==i]; at={int(j):m for m,j in enumerate(pg.order[pg.st[i]:pg.st[i+1]])}; [cv2.fillConvexPoly(s.own,u[[at[int(j)] for j in a]],1,cv2.LINE_8,4) for a in t]; s.own=s.own>0 if s.own.any() else np.ones(s.own.shape,bool); s.mat=T.mat
        else: T=Sheet(pg,q,k); s.isles=list(T.isles); s.T=T; s.X,s.sl,s.own=T.X,T.sl,T.own; s.n=T.N[tuple(np.argwhere(T.own)[0])].astype(float); ys,xs=np.nonzero(T.own); a,b=(ys.min(),xs[ys.argmin()]),(ys.max(),xs[ys.argmax()]); s.dens=np.hypot(a[0]-b[0],a[1]-b[1])/np.linalg.norm(T.X[a]-T.X[b]); s.mat=pg.ms[pg.tm[s.isles[0]]]
        s.rim=cv2.distanceTransform(np.pad(s.own.astype(np.uint8),1),cv2.DIST_L2,5)[1:-1,1:-1]/s.dens
    def lay(s,A,new):
        lay(A,s,new)
        if hasattr(s.T,'margin'): s.T.margin(A)
def flats(pg,q,I):
    sh=q['sheet'].astype(int) if 'sheet' in q else np.full(len(q['v']),-1); at={i:int(sh[pg.order[pg.st[i]]]) for i in I}; o=[Flat(pg,q,k=k) for k in sorted({k for k in at.values() if k>=0})]; return o+[Flat(pg,q,i) for i in I if at[i]<0]
def axis(T):                                                             # the way the boards run
    P=T.X[T.own][::7]; a=np.linalg.svd(P-P.mean(0),full_matrices=False)[2][0]; a=np.eye(3)[np.abs(a).argmax()] if np.abs(a).max()>.9 else a; a=a-T.n*(a@T.n); a/=np.linalg.norm(a); b=np.cross(T.n,a); return a,b/np.linalg.norm(b)
def board(T,seed,wide=None,tone_=.8):
    a,b=axis(T); o=T.X[T.own]@b; return tone(sheets.wood(T.X@a,T.X@b-o.min(),max(wide or np.ptp(o),.05),T.dens,(0,2,4)[seed%3],(seed*.37)%2.),.05*T.dens)*tone_
def plain(f,k,r):                                                        # the tone of the wood without the lines drawn on it, and nothing from beyond its edge
    e=ink.el(max(2,int(r))); l=f@np.float32([.11,.59,.3])+1; a=cv2.dilate(np.where(k,l,0).astype(np.float32),e); m=cv2.dilate(k.astype(np.uint8),e)>0; c=cv2.erode(np.where(m,a,1e4).astype(np.float32),e); return np.where(k,np.maximum(c/l,1),1)[...,None]*f
def skin(f,k,s):                                                          # and over what he could not see it goes on as a skin stretched from edge to edge: no step where new wood meets his
    from bare import membrane
    k=k.astype(np.float32); a=cv2.GaussianBlur(k,(0,0),s); b=cv2.GaussianBlur(f*k[...,None],(0,0),s)/np.maximum(a,1e-4)[...,None]; return membrane(b.astype(np.float32),(k>0)&(a>.2),1)
def line(T,k=.62,w=.0045): return (1-k*np.exp(-(T.rim/w)**2))[...,None]
JOINTS=(-12.05,-11.813,-11.570,-11.351)                                   # between the boards of the table, as he drew them on either side of the lantern
def planks(T):
    """the table under and behind the lantern: his boards run on, each with a grain of its own, a joint of ink between them, dark round the lantern's foot"""
    x,z=T.X[...,0],T.X[...,2]; j=np.array(JOINTS); w_=z+.0022*np.sin(x*23)+.0012*np.sin(x*61+1); k=np.searchsorted(j,w_); lo=np.r_[j[0]-.24,j][k]; hi=np.r_[j,j[-1]+.24][k]; o=np.zeros(T.X.shape,np.float32)
    for n in np.unique(k): m=k==n; o[m]=tone(sheets.wood(x,w_-lo[m].min(),float((hi-lo)[m].max()),T.dens,(0,2,4,1,3)[n%5],(n*.53)%2.),.05*T.dens)[m]
    d=np.abs(w_[...,None]-j).min(-1); ink_=1-.72*np.exp(-(d/.0032)**2); dx_=np.maximum(np.maximum(4.77-x,x-5.236),0); dz_=np.maximum(np.maximum(-11.747-z,z+11.354),0); foot=1-.42*np.exp(-np.hypot(dx_,dz_)/.016)-.13*np.exp(-np.hypot(dx_,dz_)/.07); return o*.9,(ink_*foot)[...,None]
def ways(E,L,ids):                                                       # from where each pixel of a thing has to be read
    dx=np.zeros(L.shape,np.float32); dy=dx.copy()
    for k in range(len(ids)):
        m=L==k+1
        if m.sum()<50: continue
        a,b,S=ink.shift(m); dx+=a; dy+=b; r=m&(cv2.erode(m.astype(np.uint8),np.ones((3,3),np.uint8))==0); h=np.hypot(a,b)[r]; print('  line of thing %d off its edge: mean %.1f, most %.1f px'%(k,h.mean(),h.max()))
    return dx,dy
def beside(Z,r=5,jump=.03):
    n=np.zeros(Z.shape,bool); f=n.copy()
    for a in(-1,0,1):
        for b in(-1,0,1):
            if a or b: d=np.roll(Z,(a,b),(0,1))-Z; n|=d>jump; f|=d<-jump
    dn,df=[cv2.distanceTransform((~m).astype(np.uint8),cv2.DIST_L2,5) for m in(n,f)]; return (~((df<=r)&(df<dn))).astype(np.float32)
def things(A,pg,q,E,L,ids):
    dx,dy=ways(E,L,ids); V=E.V; body={}; clear=beside(E.Z)                                 # beside whatever stands before a face lies that thing's own line: the face is not to be read there
    for k,I in enumerate(ids):
        for m_ in KIND:
            J=[i for i in I if pg.ms[pg.tm[i]]==m_]; c=np.isin(E.I,J) if J else None
            if J and c.any(): body[(k,m_)]=np.median(E.im[c][::20],0)
        print('thing',k,len(I),'pieces')
    for k,I in enumerate(ids):
        for T in flats(pg,q,I):
            i=T.isles[0]; x,y,z,ok=E.at(T.X); f=E.read(x+look(dx,x,y,1),y+look(dy,x,y,1)); D=T.X-V.e; co=np.abs(D@T.n)/np.linalg.norm(D,axis=-1); wood=T.mat=='wood'; lid=i==int(q['lantern'][2])
            ok=ok&(look(clear,x,y,1)>.5); w=(ok&(co>.15)).astype(np.float32) if wood else ok.astype(np.float32); col=body.get((k,T.mat),np.float32([40,55,80])); seen=w[T.own].mean()
            if lid: top(A,T,E,q); continue
            if seen>.985: T.lay(A,f); continue
            if wood:
                new=board(T,i); edge_=line(T); desk=k==0 and T.n[1]>.9 and abs(T.X[...,1].mean()-3.1)<.003
                if desk: new,ink_=planks(T); edge_=edge_*ink_
                if seen>.02:
                    kn=cv2.erode(w*T.own,np.ones((3,3),np.uint8))>0; light=(skin(plain(f,kn,.022*T.dens),kn,.012*T.dens) if desk else spread(plain(f,kn,.010*T.dens),kn,max(.03*T.dens,1.5))) if seen>.1 else pushpull(f,w*T.own)
                    r=cv2.GaussianBlur(w,(0,0),2); r=np.where(w>0,np.clip(r*2-1,0,1),0)[...,None]; T.lay(A,f*r+(light+new)*edge_*(1-r))
                else: T.lay(A,(col*(.62 if abs(T.n[1])<.7 else .8)+new)*line(T))
            elif T.mat=='brass' and k==0 and np.ptp(T.X[T.own][:,0])>.25: T.lay(A,plate(T,f,w,E,dx))          # the lens on its plate, the focus on its stem
            elif seen>.02: T.lay(A,pushpull(f,w*T.own))
            else: T.lay(A,np.broadcast_to(col*(.62 if abs(T.n[1])<.7 else .8),T.X.shape).astype(np.float32))
def plate(T,f,w,E,dx):
    """what the box hides of it: at every height what shows beside the box goes on, a hand's breadth clear of the box's own line"""
    x,y,z,ok=E.at(T.X); a=np.cross([0,1.,0],T.n); a/=np.linalg.norm(a); s=T.X@a; across=np.ptp(T.X[...,0],axis=1).max()>np.ptp(T.X[...,0],axis=0).max(); g,s_,k=(f,s,w*T.own) if across else (f.transpose(1,0,2),s.T,(w*T.own).T); o=g.copy(); clear=.007*T.dens; sg=np.sign(s_[0,-1]-s_[0,0])
    xb=max(np.flatnonzero((k>0).any(0)),key=lambda c:s_[0,c]); near=int(round(xb-sg*clear)); cols=np.arange(s_.shape[1]); past=(cols-near)*sg>0; o[:,past]=cv2.GaussianBlur(g[:,near-1:near+2].mean(1)[:,None],(0,0),.6) if False else g[:,near-1:near+2].mean(1)[:,None]; h=1-.34*ss(0,.05*T.dens,(cols-near)*sg.astype(float))      # it goes into the box's own shade
    o=o*h[None,:,None]; return o if across else o.transpose(1,0,2)
def top(A,T,E,q):
    """the lid's top: walnut in the tone the painter gave it, the grain along it; dark round the foot of the chimney and the four knobs, his line round the edge"""
    V=E.V; u,v,z=V.project(T.X[T.own][::5]); px=np.unique(np.round(np.stack([v*E.h,u*E.w],-1)).astype(int),axis=0); px=px[(px[:,0]>2)&(px[:,0]<E.h-3)&(px[:,1]>2)&(px[:,1]<E.w-3)]; c=E.im[px[:,0],px[:,1]]; I=E.I[px[:,0],px[:,1]]; c=c[np.isin(I,T.isles)]; lum=c@[.11,.59,.3]; c=c[(lum>np.quantile(lum,.45))&(lum<np.quantile(lum,.95))&(c[:,2]>1.35*c[:,0])]; col=np.median(c,0); print('  the lid is',col.round(0),'(blue green red)')
    new=board(T,2,.30,1.); c_=q['chimney']; d=np.hypot(T.X[...,0]-c_[0],T.X[...,2]-c_[2])-c_[3]*.97; near=1-.55*np.exp(-np.maximum(d,0)/.018)
    for kx,_,kz in q['knobs']: near=near*(1-.40*np.exp(-np.maximum(np.hypot(T.X[...,0]-kx,T.X[...,2]-kz)-.008,0)/.009))
    s=T.X@np.array([.9,0,.43]); lit=1.06-.16*(s-s.min())/max(np.ptp(s),1e-6)                       # brighter where it lies nearest the light of the arches
    T.lay(A,(col*lit[...,None]+new*.85)*near[...,None]*line(T,.55,.0040))
def run(A,pg,q):
    ids=[sorted(inside(pg,a,b,KIND)) for a,b in BOX]; E,N,own,L,far=seen_by('films',pg,q,ids)
    things(A,pg,q,E,L,ids); behind(A,pg,E,N,own,far,ids[:2],(-.8,2.0,-16.5),(5.5,7.5,-7.8),True,[((-.7,6.44,-8.45),(5.9,6.71,-8.15))])
if __name__=='__main__':                                                 # by itself, on the finished page, for a look: out/_lan_try.png
    q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; pg=Page(); A=cv2.imread(R+(sys.argv[1] if len(sys.argv)>1 else 'out/_a_lit.png'))[...,:3].copy()
    import carry; run(A,pg,q); cv2.imwrite(R+'out/_lan_try.png',A,[cv2.IMWRITE_PNG_COMPRESSION,1])
