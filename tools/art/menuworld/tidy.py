# tidy.py (after weak.py, before quay.py) : four things the pictures got wrong for whoever stands close.
#   sky on wood      a sliver of evening cloud caught on a beam's end is not the beam
#   the floor        along the foot of the wall had a hand's breadth of that wall painted down onto it: tiles instead (the sills themselves: sills.py)
#   green plaster    the leaves' own reflection, burnt into the piers' heads, brought back to the colour of the wall round it
#   ivy that stops   the vine on the corner of the house next door was painted down to the picture's edge: it grows on, out of its own leaves, to the lane
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
q=np.load(R+'grey/shell.npz'); W=int(q['size']); H=int(q['height']); v,uv,n,t,isl,mt,g=[q[k] for k in('v','uv','n','tri','island','mat','group')]; ms=[str(x) for x in q['mats']]
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); tm=np.zeros(isl.max()+1,int); tm[isl[t[:,0]]]=mt; tg=tm.copy(); tg[isl[t[:,0]]]=g
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); K=cv2.imread(R+'out/_a_fine.png',0); told=[]
def leafy(p): p=p.astype(np.float32); return (p[...,1]>p[...,2]*.93)|(p[...,0]<p[...,1]*.45)
def box(i):
    idx=order[st[i]:st[i+1]]; U=uv[idx]*[W,H]-.5; V=v[idx].astype(np.float64); M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],V,rcond=None)
    x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+3,[W,H]); return idx,M,(slice(y0,y1),slice(x0,x1)),x0,y0,1/max(np.sqrt(np.linalg.norm(M[0])*np.linalg.norm(M[1])),1e-9)
def world_at(M,x0,y0,sh): yy,xx=np.mgrid[y0:y0+sh[0],x0:x0+sh[1]]; return xx[...,None]*M[0]+yy[...,None]*M[1]+M[2]
corner=[]
for i in range(isl.max()+1):
    idx=order[st[i]:st[i+1]]
    if len(idx)<3: continue
    m=ms[tm[i]]; nr=n[idx[0]]; P=v[idx]
    if abs(nr[0])>.95 and np.ptp(P[:,0])<.02 and abs(P[:,0].mean()-12.77)<.02 and P[:,2].max()>-7.75 and P[:,2].min()<-7.7: corner.append(i)
    if tg[i]==0 and m in('plaster','stone') and P[:,0].min()>-.6:
        _,M,sl,x0,y0,dens=box(i); c=C[sl]>0
        if c.sum()<30: continue
        if nr[1]<-.7 and 2.9<P[:,1].mean()<3.2: continue                      # the sills: sills.py
        if nr[1]<-.7 and abs(P[:,1].mean()-2.15)<.03 and np.ptp(P[:,1])<.02:  # the floor, along the foot of the wall: a hand's breadth of the wall itself was painted down onto it
            X=world_at(M,x0,y0,c.shape); f=cv2.GaussianBlur(A[sl].astype(np.float32),(0,0),2.); s=c&(((X[...,2]>-8.80)&((f[...,2]-f[...,0])<.50*f[...,2]))|((X[...,2]>-9.6)&((f[...,2]-f[...,0])<.36*f[...,2])))      # and the strap of the ledger, thrown on the tiles
            if s.sum()>20: s=(cv2.dilate(s.astype(np.uint8),np.ones((13,13),np.uint8))>0)&c; b=C[sl].copy(); b[s]=0; C[sl]=b; told.append(('floor',i,int(s.sum())))
            continue
        if abs(nr[2])>.95 and abs(P[:,2].mean()+7.85)<.02 and P[:,1].max()<4.7:      # the piers' faces to the lane: the eye goes out past them at arm's length, no place for paint seen aslant from across
            if P[:,0].min()>8.5: C[sl]=0; told.append(('pier face, as it is seen',i)); continue      # the far two are never seen but along the wall: fill.py paints them for that
            s=(cv2.GaussianBlur((K[sl]/128.*dens<240).astype(np.float32),(0,0),3)>.5)&c
            if s.any(): b=C[sl].copy(); b[s]=0; C[sl]=b; c=c&~s; told.append(('pier face',i,round(float(s.mean()),2)))
        ok=c&~leafy(A[sl]); 
        if ok.sum()<30: continue
        f=A[sl].astype(np.float32); w=cv2.GaussianBlur(ok.astype(np.float32),(0,0),14); L=cv2.GaussianBlur(f*ok[...,None],(0,0),14)/np.maximum(w,1e-3)[...,None]; r=L[...,1]/L[...,2].clip(1); to=np.where(r>.84,.84+.2*(r-.84),r); s=np.where(ok,to/np.maximum(r,.1),1)
        if (r[ok]>.86).sum()>60: s=cv2.GaussianBlur(s.astype(np.float32),(0,0),3); f[...,1]*=s; A[sl]=np.where(ok[...,None],np.clip(f,0,255),A[sl]).astype(np.uint8); told.append(('green',i,int((r[ok]>.86).sum())))
        if dens>600:                                                          # a hair of the next surface, blown up along the outline
            o=cv2.erode((c).astype(np.uint8),np.ones((3,3),np.uint8),iterations=13,borderType=cv2.BORDER_CONSTANT,borderValue=1)==0; b=C[sl].copy(); b[o]=0; C[sl]=b
    if m=='wood':
        _,M,sl,x0,y0,dens=box(i); c=C[sl]>0
        if c.sum()<8: continue
        if tg[i]==0:                                               # a ceiling beam's side is in the shade: a scrap of its sunlit underside, laid across it, is not its own
            nn=n[order[st[i]]]; V_=v[order[st[i]:st[i+1]]]
            if abs(nn[2])>.9 and V_[:,1].min()>6.4 and V_[:,1].max()<6.75:
                g_=cv2.GaussianBlur(A[sl].astype(np.float32),(0,0),1.5)@np.float32([.114,.587,.299]); md=np.median(g_[c]) if c.any() else 0; bad=(g_>md*1.45)&c; bad=cv2.dilate(cv2.morphologyEx(bad.astype(np.uint8),cv2.MORPH_OPEN,np.ones((3,3),np.uint8)),np.ones((25,25),np.uint8))>0
                if bad.any(): b=C[sl].copy(); b[bad]=0; C[sl]=b; c=c&~bad; told.append(('beam side',i,int(bad.sum())))
        p=A[sl].astype(np.float32); lum=p@np.float32([.114,.587,.299]); s=c&(lum>185)
        if tg[i]!=0 and s.sum()>.3*c.sum(): b=C[sl].copy(); b[c]=0; C[sl]=b; told.append(('wood',i,int(c.sum())))
# --- the vine: rectified along the corner (rows down, 300 a metre), then grown downwards by pieces of itself, each laid where it differs least
D=300.; Z0,Z1=-7.862,-7.668; YT,YB=3.60,2.52; ww=int(round((Z1-Z0)*D)); rng=np.random.default_rng(3)
def cut(e):                                                                  # cheapest seam across a strip of squared differences: 1 below it
    c=e.copy()
    for j in range(1,c.shape[1]): u=np.r_[1e18,c[:-1,j-1]]; d=np.r_[c[1:,j-1],1e18]; c[:,j]+=np.minimum(np.minimum(u,c[:,j-1]),d)
    m=np.zeros(e.shape,np.float32); i=int(c[:,-1].argmin())
    for j in range(c.shape[1]-1,-1,-1):
        m[i:,j]=1
        if j: lo=max(i-1,0); i=lo+int(c[lo:i+2,j-1].argmin())
    return cv2.GaussianBlur(m,(3,3),0)
src=None
for i in corner:                                                              # where it is painted
    _,M,sl,x0,y0,dens=box(i); ys,zs=np.mgrid[0:int((YT-YB)*D),0:ww]; y=YT-(ys+.5)/D; z=Z0+(zs+.5)/D; Q=np.stack([M[0][1:],M[1][1:]],1); px=np.linalg.solve(Q,np.stack([y.ravel(),z.ravel()])-M[2][1:][:,None]).reshape(2,*y.shape).astype(np.float32); ins=(px[0]>=x0)&(px[0]<x0+C[sl].shape[1]-1)&(px[1]>=y0)&(px[1]<y0+C[sl].shape[0]-1)
    if ins.mean()<.95: continue
    c=cv2.remap(C[sl],np.float32(px[0]-x0),np.float32(px[1]-y0),cv2.INTER_NEAREST); print('vine from island',i,'painted %.2f'%(c>0).mean(),'dens %.0f'%dens)
    if (c>0).mean()>.9: src=cv2.remap(A[sl],np.float32(px[0]-x0),np.float32(px[1]-y0),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).astype(np.float32); seen=c>0
assert src is not None
bad=(~seen).astype(np.uint8); src=cv2.inpaint(np.clip(src,0,255).astype(np.uint8),cv2.dilate(bad,np.ones((3,3))),4,cv2.INPAINT_TELEA).astype(np.float32) if bad.any() else src
total=int((YB+.95)*D); O=36; grown=np.zeros((total+400,ww,3),np.float32); tail=src[-O:].copy(); grown[:O]=tail; at=O; last=[len(src)-O]
while at<total:
    h=int(rng.integers(80,125)); best=None
    for k in range(0,len(src)-h-O,2):
        if abs(k-last[-1])<55 or (len(last)>1 and abs(k-last[-2])<22): continue
        e=((src[k:k+O]-grown[at-O:at])**2).sum()
        if best is None or e<best[0]: best=(e,k)
    k=best[1]; pc=src[k:k+O+h]; m=cut(((pc[:O]-grown[at-O:at])**2).sum(-1))[...,None]; grown[at-O:at]=grown[at-O:at]*(1-m)+pc[:O]*m; grown[at:at+h]=pc[O:]; at+=h; last.append(k)
grown=grown[O:]; ys=np.arange(len(grown))/D; grown*=(1-.16*np.clip((ys-.3)/2.6,0,1))[:,None,None]                # lower down, less sky
cv2.imwrite('/tmp/vine.png',np.clip(np.vstack([src,grown[:total-O]]),0,255).astype(np.uint8))
for i in corner:
    _,M,sl,x0,y0,dens=box(i); c=C[sl]; X=world_at(M,x0,y0,c.shape); f=((YB-X[...,1])*D-.5).astype(np.float32); k=((X[...,2]-Z0)*D-.5).astype(np.float32); a=(X[...,2]>Z0+.004)&(f>-1)
    if not a.any(): continue
    new=cv2.remap(grown,k,f,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); b=A[sl].copy(); b[a]=np.clip(new[a],0,255).astype(np.uint8); A[sl]=b; d=c.copy(); d[a]=255; C[sl]=d; told.append(('vine',i,int(a.sum())))
print(told)
if '--dry' not in sys.argv: cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C)
