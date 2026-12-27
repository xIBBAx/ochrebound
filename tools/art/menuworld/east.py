# east.py : the street past its painted end, as cells that know which piece of the painting is theirs
#   in : grey/eastend_polys.pkl grey/eastend.exr cond/eastend.npz concepts/out/eastend.png   out: out/east.png (2304 x 1408 crop of the painting), out/east.bin
# The painting is laid on from the very point it was painted from. What that point cannot see (a wall behind a wall, what lies left of
# its frame) takes the paint of the same kind of wall at the same height, moved along the wall, never stretched.
import sys; sys.argv=['x']; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *; import pickle, struct, OpenEXR, subprocess
from scipy.spatial import cKDTree
N['eastend']=dict(eye=[56.04,3.3,-7.3],yaw=64,pitch=-16,fov=54,ar=1.7778); V=View('eastend'); polys=pickle.load(open(R+'grey/eastend_polys.pkl','rb'))
def fit(i,P):                                                               # two blocks were a little larger than what was painted on them
    P=P.astype(float).copy()
    if 118<=i<=123: P[P[:,1]>9.05,1]=9.0
    if i==0 or 7<=i<=12: P[P[:,0]<61.93,0]=61.93                              # behind the street's own wall there is nothing: it would lie in the same plane and flicker through it
    if 13<=i<=18:                                                             # the low wall: its top as it was painted
        q=[]
        for j in range(len(P)):
            a,b=P[j],P[(j+1)%len(P)]; q.append(a)
            if i in(17,18) and min(a[1],b[1])>4.2: q.append(np.array([64.3,4.3,a[2]]))
        P=np.array(q); k=(P[:,1]>4.2)&(P[:,0]>67); P[k,1]=4.165
    if 19<=i<=24: P[:,1]-=60                                                  # the low wall's tiles are painted on the wall: no second row of them above it
    if 25<=i<=30: P[:,1]-=60                                                  # a step of two centimetres nobody painted: the walk is one floor
    if 158<=i<=162: P=np.array([99,14.72,3.])+(P-np.array([99,14.8,3.]))*np.array([.98,.972,.975])
    return P
TILES=[(P.astype(float),n) for P,n,_ in polys[13:25]]; polys=[(fit(i,P),n,mt) for i,(P,n,mt) in enumerate(polys)]
def box(x0,x1,y0,y1,z0,z1,mt):
    q=lambda *c:np.array([[x0 if a==0 else x1,y0 if b==0 else y1,z0 if d==0 else z1] for a,b,d in c],float)
    return [(q((0,0,0),(0,1,0),(0,1,1),(0,0,1)),np.array([-1.,0,0]),mt),(q((1,0,0),(1,0,1),(1,1,1),(1,1,0)),np.array([1.,0,0]),mt),(q((0,0,0),(0,0,1),(1,0,1),(1,0,0)),np.array([0,-1.,0]),mt),(q((0,1,0),(1,1,0),(1,1,1),(0,1,1)),np.array([0,1.,0]),mt),(q((0,0,0),(1,0,0),(1,1,0),(0,1,0)),np.array([0,0,-1.]),mt)]
# the pier the bricked gate's wall ends at rises past the wall's coping and carries the bridge's own three courses: the wall's ivy ends against it
CROWN=len(polys); polys+=box(61.93,62.70,7.0,7.33,.04,1.2,'stone')+box(61.875,62.755,7.33,7.52,-.015,1.255,'stone')
import gateext; EXT=len(polys); polys+=gateext.polys()                            # the gate's wall goes on behind the houses on the right
for q in OpenEXR.File(R+'grey/eastend.exr').parts:
    for n,ch in q.channels.items():
        if 'Combined' in n: C=ch.pixels.astype(np.float32)
        if 'Depth' in n: Z=ch.pixels.astype(np.float32)
m=np.load(R+'cond/eastend.npz')['m'].astype(np.float32); a=C[...,3]; H_,W_=Z.shape
import eastsee; Zb,Kb=eastsee.raster(TILES,V,W_,H_); Zn,Kn=eastsee.raster([(p[0].astype(float),p[1]) for p in polys],V,W_,H_); g_=cv2.dilate(((Kb>=0)&(np.abs(Z-Zb)<.02*Zb+.03)).astype(np.uint8),np.ones((5,5),np.uint8))>0; g_&=(Kn>=0)&((Kn<13)|(Kn>18)); Z[g_]=Zn[g_]; print('behind the row of tiles that is not there: %d px'%g_.sum())
hid=cv2.dilate((m>.25).astype(np.uint8),np.ones((9,9)))>0                                       # the street's own things stand before it there
# where each poly is cut
def clip(P,ax,k,s):
    o=[]
    for i in range(len(P)):
        p,q=P[i],P[(i+1)%len(P)]; dp,dq=s*(p[ax]-k),s*(q[ax]-k)
        if dp>=0: o.append(p)
        if (dp>=0)!=(dq>=0): o.append(p+(q-p)*(dp/(dp-dq)))
    return np.array(o)
cells=[]
def cut(P,n,mt,u,v,d=0):
    q=np.c_[P@u,P@v]; e=np.ptp(q,0); lim=.5 if P[:,0].min()<80 else .8; ax=int(np.argmax(e))
    if e.min()<1e-4: return
    if e[ax]>lim*1.3 and d<16:
        w=np.c_[q,P]; k=np.round(((q[:,ax].min()+q[:,ax].max())/2)/lim*2)*lim/2; k=k if q[:,ax].min()+.05<k<q[:,ax].max()-.05 else (q[:,ax].min()+q[:,ax].max())/2
        for s in(1,-1):
            r=clip(w,ax,k,s)
            if len(r)>2: cut(r[:,2:],n,mt,u,v,d+1)
        return
    cells.append((P,n,mt,u,v)); wall.append(now)
wall=[]
for now,(P,n,mt) in enumerate(polys):
    n=n/np.linalg.norm(n); u=np.array([1.,0,0]) if abs(n[0])<.7 else np.array([0,0,1.]); u=u-n*(u@n); u/=np.linalg.norm(u); v=np.cross(n,u); v=v if v[1]>=0 else -v; cut(P.astype(float),n,mt,u,v)
# who can see them at all, from anywhere the menu's eye may be along the street
from itertools import product
import bisect
def pts(P): c=P.mean(0); return np.concatenate([c[None],c+(P-c)*.9,c+(P-c)*.45])
def sees(P):                                                             # the share of a cell the painting shows
    p=pts(P); u,v,z=V.project(p); ok=(z>.1)&(u>.004)&(u<.996)&(v>.004)&(v<.996); x=np.clip((u*W_).astype(int),0,W_-1); y=np.clip((v*H_).astype(int),0,H_-1)
    return (ok&(a[y,x]>.9)&(np.abs(Z[y,x]-z)<.012*z+.03)&~hid[y,x]).mean()
face=lambda P,n:((V.e-P.mean(0))@n)>.02*np.linalg.norm(V.e-P.mean(0))
own=np.array([sees(P) if face(P,n) else 0 for P,n,*_ in cells]); area=np.array([.5*np.linalg.norm(sum(np.cross(P[i]-P[0],P[i+1]-P[0]) for i in range(1,len(P)-1))) for P,*_ in cells]); ctr=np.array([P.mean(0) for P,*_ in cells])
good=own>.99; print('cells',len(cells),'shown by the painting %.0f%% of the area'%(100*area[good].sum()/area.sum()))
kind=[(mt,tuple(np.round(n,1))) for _,n,mt,*_ in cells]; G={}
for i in np.flatnonzero(good): G.setdefault(kind[i],[]).append(i)
near=lambda n0:sorted((k for k in G if k[1]==n0),key=lambda k:-len(G[k]))
# the painting, on the blockout's frame, sharp
raw=R+'concepts/out/eastend.png'; big=R+'up/eastend_x.png'
if not os.path.exists(big) or os.path.getmtime(big)<os.path.getmtime(raw): subprocess.run([sys.executable,R+'tools/upscale.py',raw,big,'3840','2160'],check=True)
I=cv2.imread(big); Hm=np.load(R+'grey/eastend_H.npy'); S2=np.diag([2.,2,1]); T=np.array([[1,0,.5],[0,1,.5],[0,0,1]]); I=cv2.warpPerspective(I,np.linalg.inv(T)@S2@T@Hm@np.linalg.inv(T)@np.linalg.inv(S2)@T,(3840,2160),flags=cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
sky=cv2.resize(((a<.5)|0).astype(np.uint8),(3840,2160),interpolation=cv2.INTER_NEAREST); w=(cv2.distanceTransform(1-sky,cv2.DIST_L2,5)>5).astype(np.float32); o=I*w[...,None]; s=w.copy(); cur=I.copy()     # no sky inside the outline of a roof
for r in(2,4,8,16): b=cv2.GaussianBlur(w,(0,0),r); q=cv2.GaussianBlur(o,(0,0),r)/np.maximum(b,1e-4)[...,None]; k=(s<.5)&(b>.05); cur[k]=q[k]; s[k]=1
band=cv2.GaussianBlur((cv2.dilate(sky,np.ones((7,7)))>0).astype(np.float32),(0,0),1.2)[...,None]; I=I*(1-band)+cur*band
# what stands out from these houses (awnings, boxes of flowers, the balcony, climbing plants, the washing, pots, the bench, the fig) has a shape of its own (eastsolid.py): the walls
# are laid with the painting as it is without them, the things with their own paint, from the same eye
import eastsolid; FIRST=I.copy(); I,SOL=eastsolid.peel(I)
# A face takes what it lacks from one place on itself, all of it moved along by the same step: the step at which the two fit best where they
# meet, so that windows stay whole and one pitch apart. Only what no such step can give is looked for cell by cell.
planes={}
for i,(P,n,mt,u,v) in enumerate(cells):
    if abs(n[1])<.3: planes.setdefault((tuple(float(k) for k in np.round(n,1)),wall[i],mt),[]).append(i)
common={}; TX=.05; soft=cv2.GaussianBlur(I,(0,0),1.5)
def look(X):
    a_,b_,z_=V.project(X); ok=(z_>.1)&(a_>.004)&(a_<.996)&(b_>.004)&(b_<.996); x=np.clip((a_*W_).astype(int),0,W_-1); y=np.clip((b_*H_).astype(int),0,H_-1); ok&=(a[y,x]>.9)&(np.abs(Z[y,x]-z_)<.012*z_+.03)&~hid[y,x]; return ok,a_,b_
for key,ids in planes.items():
    bad=[i for i in ids if not good[i]]
    if not bad or len(bad)==len(ids): continue
    n=cells[ids[0]][1]; u,v=cells[ids[0]][3:]; A_=np.concatenate([cells[i][0] for i in ids]); o0=A_[0]-n*((A_[0]-A_.mean(0))@n); lo=np.array([((A_-o0)@u).min(),((A_-o0)@v).min()]); hi=np.array([((A_-o0)@u).max(),((A_-o0)@v).max()]); nx,ny=np.maximum(np.ceil((hi-lo)/TX).astype(int),1)
    if nx<12 or nx*ny>4e6: continue
    uu,vv=np.meshgrid(lo[0]+(np.arange(nx)+.5)*TX,lo[1]+(np.arange(ny)+.5)*TX); X=o0+uu[...,None]*u+vv[...,None]*v; ok,a_,b_=look(X); ok&=((X-V.e)@n<0); col=cv2.remap(soft,(a_*3840-.5).astype(np.float32),(b_*2160-.5).astype(np.float32),cv2.INTER_LINEAR)
    mine=np.zeros((ny,nx),bool); lack=np.zeros((ny,nx),bool)
    for i in ids:
        q=np.c_[(cells[i][0]-o0)@u,(cells[i][0]-o0)@v]; x0_,y0_=np.floor((q.min(0)-lo)/TX).astype(int); x1_,y1_=np.ceil((q.max(0)-lo)/TX).astype(int); mine[max(y0_,0):y1_,max(x0_,0):x1_]=True
        if not good[i]: lack[max(y0_,0):y1_,max(x0_,0):x1_]=True
    have=ok&~lack
    if have.sum()<200: continue
    rim=(cv2.dilate(lack.astype(np.uint8),np.ones((1,41)))>0)&have; left=lack.copy(); steps=[]
    for turn in range(3):
        best=None
        for k in range(-nx+4,nx-4):
            if abs(k)<6: continue
            sh=lambda m:np.roll(m,-k,1) if False else (np.pad(m,((0,0),(0,k)))[:,k:] if k>0 else np.pad(m,((0,0),(-k,0)))[:,:k])
            hv=sh(have); gives=(left&hv).sum()/max(left.sum(),1)
            if gives<.08: continue
            both=rim&hv; m_=both.sum()
            if m_>60: c2=np.pad(col,((0,0),(0,k),(0,0)))[:,k:] if k>0 else np.pad(col,((0,0),(-k,0),(0,0)))[:,:k]; miss=np.abs(col-c2)[both].mean()
            else: miss=26.
            cost=miss/30.-1.6*gives+abs(k)*TX*.004
            if best is None or cost<best[0]: best=(cost,k,gives,miss)
        if best is None: break
        steps.append(best[1]*TX); k=best[1]; hv=(np.pad(have,((0,0),(0,k)))[:,k:] if k>0 else np.pad(have,((0,0),(-k,0)))[:,:k]); left&=~hv
        if turn==0 and lack.sum()*TX*TX>4: print('  face',key[0],key[1],key[2],'lacks %.0f m2, step %.2f m gives %.0f%%, misfit %.0f'%(lack.sum()*TX*TX,k*TX,100*best[2],best[3]))
        if left.sum()<20: break
    for i in bad: common[i]=[u*t for t in steps]
# the faces the painting saw only in part, whole (eastface.py): what stands close before a wall in the painting keeps its own outline off that wall
import eastface; eastface.CROWN=CROWN; nearer=cv2.erode(np.where(a>.5,Z,1e6).astype(np.float32),np.ones((7,7),np.uint8))<np.where(a>.5,Z,1e6)*.97-.05
def look1(X): ok,a_,b_=look(X); x=np.clip((a_*W_).astype(int),0,W_-1); y=np.clip((b_*H_).astype(int),0,H_-1); return ok&~nearer[y,x],a_,b_
sure=np.array([bool(g) and w_ not in(239,) and look1(pts(c[0]))[0].all() for g,c,w_ in zip(good,cells,wall)])      # 239: before the gate's near leg the first painting has the loggia's awning
m_=cv2.dilate(((lambda K:(K>=7)&(K<=12))(eastface.raster([(p_[0].astype(float),p_[1]) for p_ in polys],V,1920,1080)[1])).astype(np.uint8),np.ones((31,31),np.uint8))>0
def close_(P): a_,b_,z_=V.project(P.astype(float)); return bool(m_[np.clip((b_*1080).astype(int),0,1079),np.clip((a_*1920).astype(int),0,1919)].any())
for i,w_ in enumerate(wall):
    if w_ in(17,19,23,31,37) and sure[i] and close_(pts(cells[i][0])): sure[i]=False                 # a cell whose own piece of the painting has the pier's edge in it
for i,w_ in enumerate(wall):
    if w_>=EXT: sure[i]=True                                                 # painted by gateext.py
print('cells the painting shows clear of anything before them: %d of %d'%(sure.sum(),good.sum())); PT={}; IM={}
for f in eastface.whole(cells,wall,sure,polys,look1,I,V,FIRST,SOL):
    nm='f%d'%len(IM); IM[nm]=eastface.finish(f)
    for i in f['take']: PT[i]=[('own',nm,f['pad']+x*f['r'],f['pad']+y*f['r']) for x,y in (f['q'](cells[i][0])-[f['lo'][0],f['hi'][1]])*[1,-1]]
IM.update(gateext.pictures()); STANDS=eastsolid.placed(SOL); IM.update({'s_'+q[0]:q[3] for q in STANDS})
for i,w_ in enumerate(wall):
    if w_>=EXT: PT[i]=gateext.place(cells[i][0],cells[i][1],w_-EXT)
print('faces',len(IM),'cells',len(PT))
shift=np.zeros((len(cells),3)); don=np.zeros(len(cells),int); lost=[]
for i,(P,n,mt,u,v) in enumerate(cells):
    if good[i] or i in PT: continue
    one=next((t for t in common.get(i,()) if sees(P+t)>.99),None)
    if one is not None: shift[i]=one; don[i]=1; continue
    k=kind[i]; opts=[k] if k in G else []
    alt={'plaster':['rose','stone'],'rose':['plaster','stone'],'stone':['plaster'],'cob':['stone'],'tile':['tile'],'hill':['hill']}[mt]
    opts+=[(q,k[1]) for q in alt if (q,k[1]) in G]
    q=(mt,(k[1][0],k[1][1],-k[1][2])); opts+=[q] if q in G else []
    best=None
    for r,o in enumerate(opts):                                            # the nearest shown place of the same wall kind, at the same height if it can be
        c=np.array(G[o]); d=ctr[c]-ctr[i]; cost=np.abs(d@v)*6+np.abs(d@u)*.5+np.abs(d@n)*.15+r*3; 
        for j in c[np.argsort(cost)[:40]]:
            s=ctr[j]-ctr[i]
            if abs(s@v)<.6: s=s-v*(s@v)                                     # keep the courses level
            if sees(P+s)>.99: best=(s,1); break
            s=ctr[j]-ctr[i]
            if sees(P+s)>.99: best=(s,1); break
        if best: break
    if best is None:                                                       # nothing its size: the middle of the nearest one, all of the cell in one tone of real paint
        if own[i]>.5: best=(np.zeros(3),1)
        else: best=(None,2); lost.append(i)
    if best[0] is not None: shift[i]=best[0]
    don[i]=best[1]
print('moved along the wall %.0f%%, without any donor %.1f%%'%(100*area[don==1].sum()/area.sum(),100*area[don==2].sum()/area.sum()),{k:round(float(sum(area[i] for i in lost if kind[i]==k)),1) for k in set(kind[i] for i in lost)})
drop=set(i for i in lost if (kind[i][1][0]>.6 or kind[i][1][2]>.6 or kind[i][1][1]<-.6))                                                   # faces that look away from every place the eye can be (+x, +z, down)
print('of these, seen from nowhere: %.1f%%'%(100*sum(area[i] for i in drop)/area.sum()))
keep=[i for i in range(len(cells)) if i not in drop]; vs=[];nr=[];pp=[];tr=[]
# roofs no eye of the painting saw: the painted tile sheet, laid in metres, eave down the slope, so that courses run on from cell to cell
TPX=128; TU,TV=14*.23,5*.4; roof=[i for i in range(len(cells)) if don[i]==2 and i not in drop and i not in PT and cells[i][2]=='tile' and cells[i][1][1]>.3]
st_=cv2.imread(R+'concepts/out/sheet_tile.png').astype(np.float32); st_=cv2.resize(st_,(int(round(TU*TPX)),int(round(3.2*TPX))),interpolation=cv2.INTER_AREA); st_=np.concatenate([st_,st_],1)[:int(3.1*TPX),:int((TU+1.1)*TPX)]
seen_=[i for i in range(len(cells)) if good[i] and cells[i][2]=='tile' and cells[i][1][1]>.3]
if seen_: a_,b_,_=V.project(np.concatenate([pts(cells[i][0]) for i in seen_])); c_=sample(cv2.GaussianBlur(I,(0,0),6),a_,b_); g_=np.median(c_,0)/st_.reshape(-1,3).mean(0); st_=np.clip(st_*np.clip(g_,.55,1.4),0,255); print('unseen roofs: %d cells, %.0f m2, tone'%(len(roof),area[roof].sum()),g_.round(2))
def rooftile(P,u,v): a,b=P@u,-(P@v); a=a-np.floor(a.min()/TU+1e-6)*TU; b=b-np.floor(b.min()/TV+1e-6)*TV; assert a.max()<TU+1.1 and b.max()<3.1,(a.max(),b.max()); return [('own','tile',x*TPX,y*TPX) for x,y in zip(a,b)]
import arcade; X=arcade.make(C,Z,V); X['tile']=st_; roof=set(roof)                                          # what is not taken from the painting: the bridge, its openings, the valley
for i,(P,q,n) in enumerate(X['first']): b=len(vs); vs+=list(P); nr+=[n]*len(P); pp+=[('own',*x) for x in q]; tr+=[(b,b+k,b+k+1) for k in range(1,len(P)-1)]
for i in keep:
    P,n,*_=cells[i]; b=len(vs)
    if i in PT: vs+=list(P); nr+=[n]*len(P); pp+=PT[i]; tr+=[(b,b+k,b+k+1) for k in range(1,len(P)-1)]; continue
    if i in roof: vs+=list(P); nr+=[n]*len(P); pp+=rooftile(P,*cells[i][3:]); tr+=[(b,b+k,b+k+1) for k in range(1,len(P)-1)]; continue
    Q=P+shift[i] if don[i]<2 else np.repeat((ctr[G[near(kind[i][1])[0]][0]] if near(kind[i][1]) else ctr[np.flatnonzero(good)[0]])[None],len(P),0)
    vs+=list(P); nr+=[n]*len(P); pp+=list(Q); tr+=[(b,b+k,b+k+1) for k in range(1,len(P)-1)]
for i,(P,q,n) in enumerate(X['last']): b=len(vs); vs+=list(P); nr+=[n]*len(P); pp+=[('own',*x) for x in q]; tr+=[(b,b+k,b+k+1) for k in range(1,len(P)-1)]
WALLS=len(tr)
for n_,v_,i_,_,x0_,y0_ in STANDS: b=len(vs); vs+=list(v_); nr+=[np.array([0,0,-1.])]*len(v_); pp+=[('via','s_'+n_,P,x0_,y0_) for P in v_]; tr+=[(b+i,b+j,b+k) for i,j,k in i_]      # after the walls, from the back to the front
print('things that stand out:',len(STANDS),'corners',len(vs)-0,'triangles',len(tr)-WALLS)
own_=np.array([isinstance(x,tuple) for x in pp]); vs,nr,tr=[np.array(x) for x in(vs,nr,tr)]; laid=np.array([x for x in pp if not isinstance(x,tuple)]); u,v,z=V.project(laid); X0,Y0,X1,Y1=[int(q) for q in(u.min()*3840-8,v.min()*2160-8,u.max()*3840+8,v.max()*2160+8)]; X0=max(X0,0);Y0=max(Y0,0); W4=max(int(np.ceil((min(X1,3840)-X0)/64)*64),2176); H4=int(np.ceil((min(Y1,2160)-Y0)/64)*64); X0=min(X0,3840-W4); Y0=min(Y0,2160-H4)
full,at0=arcade.sheet(np.clip(I[Y0:Y0+H4,X0:X0+W4]+.5,0,255).astype(np.uint8),X); full,at1=eastface.pack(full,IM); at0.update(at1); H4=full.shape[0]; assert full.shape[1]==W4
# a corner's place on the sheet, as a point one step before the painter's eye: the same projector reads it, and with one depth for all it reads it flat
def flat(x,y):
    U_=(X0+x)/3840; V_=(Y0+y)/2160; c0=V.e; probe=np.array([[0,0,1.],[1,0,1],[0,1,1]]); return U_,V_
yw,pt,fv=[np.radians(q) for q in(N['eastend']['yaw'],N['eastend']['pitch'],N['eastend']['fov'])]; fw=np.array([np.sin(yw)*np.cos(pt),-np.sin(pt),np.cos(yw)*np.cos(pt)]); rt=np.array([np.cos(yw),0,-np.sin(yw)]); up=np.cross(fw,rt); th=np.tan(fv/2)
pt3=[]
for x in pp:
    if isinstance(x,tuple) and x[0]=='via':                                  # laid from the painter's eye like the walls, only read at the thing's own place on the sheet: still flat over every triangle, however the eye moves
        ax,ay=at0[x[1]]; u,v,z=V.project(x[2][None]); U_=(X0+ax+u[0]*3840-x[3])/3840; V_=(Y0+ay+v[0]*2160-x[4])/2160; pt3.append(V.e+z[0]*(fw+rt*((2*U_-1)*th*16/9)+up*((1-2*V_)*th)))
    elif isinstance(x,tuple):
        ax,ay=at0[x[1]]; U_,V_=flat(ax+x[2],ay+x[3]); pt3.append(V.e+fw+rt*((2*U_-1)*th*16/9)+up*((1-2*V_)*th))
    else: pt3.append(x)
def spot(x):
    if x[0]!='via': return X0+at0[x[1]][0]+x[2],Y0+at0[x[1]][1]+x[3]
    u,v,_=V.project(x[2][None]); return X0+at0[x[1]][0]+u[0]*3840-x[3],Y0+at0[x[1]][1]+v[0]*2160-x[4]
tup=[x for x in pp if isinstance(x,tuple)]; pp=np.array(pt3); u,v,z=V.project(pp[own_]); chk=np.array([spot(x) for x in tup]); print('flat corners read back within %.3f px'%np.abs(np.c_[u*3840,v*2160]-chk).max())
cv2.imwrite(R+'out/east.png',full); json.dump(dict(eye=N['eastend'],crop=[X0,Y0,W4,H4]),open(R+'out/east.json','w')); print('crop',X0,Y0,W4,H4,'verts',len(vs),'tris',len(tr))
with open(R+'out/east.bin','wb') as f: f.write(struct.pack('<ii',len(vs),tr.size)); [f.write(x.astype(t).tobytes()) for x,t in((vs,'<f4'),(nr,'<f4'),(pp,'<f4'),(tr,'<i4'))]
np.savez(R+'out/_east.npz',v=vs,p=pp,t=tr,n=nr,walls=WALLS,cells=np.array(wall)); pickle.dump(dict(at=at0,size={k:q.shape for k,q in list(IM.items())+list(X.items()) if hasattr(q,'shape')},wall={q[1]:wall[i] for i,p in PT.items() for q in p if len(q)==4}),open(R+'out/_east_at.pkl','wb'))
f=R+'out/extras.txt'; L=[l for l in (open(f).read().splitlines() if os.path.exists(f) else []) if l and l.split()[0]!='east']; e=N['eastend']; open(f,'w').write('\n'.join(L+['east '+' '.join(str(x) for x in e['eye']+[e['yaw'],e['pitch'],e['fov'],X0,Y0,W4,H4])])+'\n')
