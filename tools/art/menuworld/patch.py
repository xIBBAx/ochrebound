# patch.py : more paintings (sill: the parapet from inside the room, up: straight up beside the Story view) laid on the atlas after the
# bake, only where the views before them saw a surface badly or not at all. Nothing the others show well is touched.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
import os
OLD=NODES+[b for b in('west','east','down')]; NEW=['sill','up','m_fs','m_so','m_uf','m_uh','m_of','m_ow']; ROOM=('m_fs','m_so','m_uf','m_uh','m_of','m_ow')      # m_*: painted over stills of the game itself, mid-turn, so they carry its own grade: their tone is brought back to the atlas first; the room only
VW={v:View(v) for v in OLD+NEW}
IM={v:cv2.resize(cv2.imread(R+f'up/{v}.png'),(3072,2048),interpolation=cv2.INTER_AREA).astype(np.float32) for v in NEW}
def trust(v):                                                            # away from silhouettes, from the frame, from every fold (as in bake.py)
    V=VW[v]; L=V.layers(); o={}
    for k in('near','ext'):
        H_,W_=L[k].shape; m=np.zeros((H_+2,W_+2),np.uint8); m[1:-1,1:-1]=L[k]; w=np.clip((cv2.distanceTransform(m,cv2.DIST_L2,5)[1:-1,1:-1]-4)/6,0,1); z=np.minimum(V.depth()[k],1e4); s=(1/np.maximum(z,1e-3)).astype(np.float32); l=np.zeros_like(s); l[:,1:-1]=np.abs(s[:,2:]+s[:,:-2]-2*s[:,1:-1]); l[1:-1]=np.maximum(l[1:-1],np.abs(s[2:]+s[:-2]-2*s[1:-1]))
        w*=np.clip((cv2.distanceTransform(1-((l>.012*np.maximum(s,.02))&L[k]).astype(np.uint8),cv2.DIST_L2,5)-4)/6,0,1); yy=np.minimum(np.arange(H_),np.arange(H_)[::-1])[:,None]; xx=np.minimum(np.arange(W_),np.arange(W_)[::-1])[None]; o[k]=(w*np.clip(np.minimum(yy,xx)/(200. if v in ROOM else 40.),0,1)*same(v,w.shape)).astype(np.float32)
        if v in ROOM and os.path.exists(R+f'up/{v}_trust.png'): o[k]*=cv2.resize(cv2.imread(R+f'up/{v}_trust.png',0),(W_,H_),interpolation=cv2.INTER_AREA).astype(np.float32)/255      # where its lines could be laid on the edges (snap.py)
    return o
MS={v:trust(v) for v in VW}; q=np.load(R+'grey/shell.npz'); W=int(q['size']); H=int(q['height']); v3,uv,nr,tri,grp,isl=q['v'],q['uv'],q['n'],q['tri'],q['group'],q['island']; tisl=isl[tri[:,0]]; tg=np.zeros(isl.max()+1,int); tg[tisl]=grp
A=cv2.imread(R+'out/_s_col.png').astype(np.float32); C=cv2.imread(R+'out/_s_ok.png',0); K=cv2.imread(R+'out/_s_fine.png',0); order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); n=0; area=0; keep=np.zeros((H,W),np.float32)
def face(i):
    idx=order[st[i]:st[i+1]]
    if len(idx)<3: return None
    lay='ext' if tg[i]==2 else 'near'; Pc=v3[idx].astype(np.float64); G=np.concatenate([Pc,Pc.mean(0)[None],(Pc+Pc.mean(0))/2])
    if not any(((lambda u,v,z:(z>.02)&(u>-.1)&(u<1.1)&(v>-.1)&(v<1.1))(*VW[b].project(G))).any() for b in NEW): return None
    U=uv[idx]*[W,H]-.5; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],Pc,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+2,[W-1,H-1]); xx,yy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); X=np.stack([np.clip(xx,U[:,0].min(),U[:,0].max()),np.clip(yy,U[:,1].min(),U[:,1].max()),np.ones(xx.shape)],-1)@M
    return lay,X,nr[idx[0]],(slice(y0,y1+1),slice(x0,x1+1)),M,xx.shape
# places where what the older paintings say is known to be wrong when the eye comes close: there the picture made for that place has the word.
#   the second pier's head and the wall over it, the crown of the second arch: m_uf (from the left of it), m_uh (from the street side)
#   the end of the first sill, the front lip of the second and the wall under them: m_of, m_ow
FORCE=[(('m_uf','m_uh'),(5.46,4.22,-8.50),(6.22,7.45,-7.72)),(('m_uf','m_uh'),(4.80,4.85,-8.50),(5.62,6.2,-7.80)),(('m_of','m_ow'),(5.40,2.85,-8.70),(5.70,3.07,-7.75)),(('m_of','m_ow'),(5.9,2.82,-8.76),(9.1,3.2,-8.48)),(('m_of',),(2.85,2.82,-8.76),(5.75,3.2,-8.48)),(('m_of','m_ow'),(3.0,2.05,-8.64),(9.3,2.98,-8.18))]
def forced(v,X):
    o=np.zeros(X.shape[:-1],np.float32)
    for vs,a,b in FORCE:
        if v in vs: d=np.minimum(X-np.array(a),np.array(b)-X).min(-1); o=np.maximum(o,np.clip(d/.07,0,1))
    return o.astype(np.float32)
def seen_by(v,lay,X,nn):
    w=VW[v]; u,vv,z,ok=visible(w,lay,X); m_=X.reshape(-1,3).mean(0); off=v in ROOM and (lay!='near' or not(-.75<m_[0]<12.45 and m_[2]<-7.4 and m_[1]>2.1)) and not(v in('m_uf','m_uh') and m_[0]<.6 and m_[1]>4.4 and m_[2]>-7.4 and m_[2]<9);      # (these two also saw the belfry and the bridge's end better than anyone)
    return (np.zeros(u.shape,np.float32) if off else np.where(ok,sample(MS[v][lay],u,vv),0).astype(np.float32)*(rebuilt(X) if lay=='near' and v not in('west','sound') else 1)),np.maximum(quality(w,X,nn),1e-3)*(1 if v in OLD else .8),u,vv
# how to bring a room picture's colours back to the atlas: two steps, both measured. painter -> the still he painted over (he was asked to keep its
# colours and nearly did); then the game's own light and print -> the atlas under it, from a still of the game (shots/now_*.png) and the
# bake, wherever a painting reached it: that pair is the same paint.
def feat(q): q=q.reshape(-1,3)/255.; r,g,b=q.T; return np.c_[np.ones(len(q)),r,g,b,r*r,g*g,b*b,r*g,g*b,r*b]
def fit(a,b,cut):
    k=np.ones(len(a),bool)
    for _ in range(6): m,*_=np.linalg.lstsq(np.r_[feat(a[k]),np.eye(10)*np.sqrt(k.sum())*.004],np.r_[b[k]/255.,np.eye(10,3,-1)*np.sqrt(k.sum())*.004],rcond=None); e=np.abs(feat(a)@m*255-b).mean(1); k=e<np.percentile(e,cut)
    return m,e[k].mean(),np.abs(a[k]-b[k]).mean()
def turn(img,m): return np.clip((feat(img)@m*255).reshape(img.shape),0,255).astype(np.float32)
S_=cv2.imread(R+'out/_s_col.png'); SK=cv2.imread(R+'out/_s_ok.png',0)>0; NOW={v:cv2.imread(R+f'shots/now_{v[2:]}.png').astype(np.float32) for v in ROOM}; PAIR={v:[] for v in ROOM}; blur=lambda q,s:cv2.GaussianBlur(q,(0,0),s)
for i in range(isl.max()+1):
    f=face(i)
    if f is None or f[0]!='near': continue
    lay,X,nn,sl,M,sh=f
    for v in ROOM:
        a,_,u,vv=seen_by(v,lay,X,nn); g=(a>.9)&(cv2.erode(((a>.5)&SK[sl]).astype(np.uint8),np.ones((11,11)))>0)
        if g.sum()>300: j=np.flatnonzero(g.ravel()); j=j[::max(1,len(j)//1200)]; PAIR[v].append((sample(blur(NOW[v],3),u,vv).reshape(-1,3)[j],blur(S_[sl].astype(np.float32),5).reshape(-1,3)[j]))
for v in ROOM:
    was=cv2.resize(cv2.imread(R+f'shots/{v}.png'),(600,400),interpolation=cv2.INTER_AREA).astype(np.float32); did=cv2.resize(IM[v],(600,400),interpolation=cv2.INTER_AREA); m1,e1,o1=fit(blur(did,3).reshape(-1,3),blur(was,3).reshape(-1,3),70)
    a,b=[np.concatenate([t[j] for t in PAIR[v]]) for j in(0,1)]; m2,e2,o2=fit(a,b,75); IM[v]=turn(turn(IM[v],m1),m2); print(v,'painter to still: %.1f -> %.1f;  print to atlas: %.1f -> %.1f from %d points'%(o1,e1,o2,e2,len(a)))
    cv2.imwrite(R+f'out/_tone_{v}.jpg',np.concatenate([cv2.resize(x,(1200,800),interpolation=cv2.INTER_AREA) for x in(cv2.imread(R+f'up/{v}.png').astype(np.float32),IM[v],turn(NOW[v],m2))],1))
mats=[str(x) for x in q['mats']]; tm=np.zeros(isl.max()+1,int); tm[tisl]=q['mat']
for i in range(isl.max()+1):
    f=face(i)
    if f is None: continue
    lay,X,nn,sl,M,shp=f; wood=mats[tm[i]]=='wood'
    see=lambda v:seen_by(v,lay,X,nn)
    old=[see(v)[:2] for v in OLD]; best=np.max([np.where(a>.02,np.minimum(a*2,1)*k,0) for a,k in old],0)
    num=np.zeros(shp+(3,),np.float32); den=np.zeros(shp,np.float32); tr=np.zeros_like(den); qn=np.zeros_like(den)
    fo=np.zeros(shp,np.float32); hold=np.max([forced(v,X) for v in ROOM],0) if lay=='near' else fo
    for v in NEW:
        a,k,u,vv=see(v)
        if v in('m_fs','m_so') and wood: a=a*0                             # its beams step sideways
        if v in('m_of','m_ow') and nn[1]<-.7 and abs(X[...,1].mean()-2.15)<.05: a=a*0      # the floor has its own tiles
        if v in('m_so','m_fs') and abs(nn[0])>.95 and abs(X[...,0].mean()-8.77)<.03: a=a*0      # that side of the third pier is one painter's work: half a new one beside it shows
        if v in ROOM and not wood: c_=cv2.GaussianBlur(sample(IM[v],u,vv).astype(np.float32),(0,0),1.5); a=a*(cv2.erode((c_[...,2]>c_[...,0]+14).astype(np.uint8),np.ones((9,9)))>0)      # a sliver of sky is not the wall
        if hold.any(): g=forced(v,X); fo=np.maximum(fo,g*a*np.clip(k/.1,0,1)); a=a*(1-hold*(g<=0))
        w=a*k**4; num+=w[...,None]*sample(IM[v],u,vv); den+=w; tr=np.maximum(tr,a); qn=np.maximum(qn,np.where(a>.02,k,0))
    if tr.max()<.05: continue
    t=np.clip((best/np.maximum(qn,1e-3)-.22)/.25,0,1); t=t*t*(3-2*t); k=np.maximum(tr*(1-t),fo); have=(C[sl]>0); k=np.where(have,k,(k>.02).astype(np.float32)); col=num/np.maximum(den,1e-30)[...,None]
    A[sl]=A[sl]*(1-k[...,None])+col*k[...,None]; C[sl]=np.where(k>.02,255,C[sl]); keep[sl]=np.maximum(keep[sl],k); K[sl]=np.where(k>.5,np.maximum(K[sl],np.clip(qn*1024*np.linalg.norm(M[0])*128,0,255)),K[sl]).astype(np.uint8); n+=1; area+=(k>.5).sum()
cv2.imwrite(R+'out/_a_col.png',np.clip(A+.5,0,255).astype(np.uint8)); cv2.imwrite(R+'out/_a_ok.png',C); cv2.imwrite(R+'out/_a_fine.png',K); print('patched',n,'surfaces,',int(area),'texels')
