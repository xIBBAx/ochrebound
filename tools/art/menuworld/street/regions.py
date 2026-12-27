# regions.py [level] : from the depth picture to rigid pieces, as an animator would cut his cels: cut where the depth jumps, whole where it does not.
#   d -> metres behind the quay's front (by the floor before the houses, whose height is known); superpixels; joined in the order of the mean jump along their common edge -> street/reg.npz (half size: lab, delta)
import sys,heapq,time; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
import cv2,numpy as np
from scipy import ndimage as nd
from skimage.segmentation import slic
from strow import R,PPU,TOP,X0,W,H,px,m
EYE,FLOOR=3.807,1.753; h_=EYE-FLOOR
def metres(D):
    """the network's number -> metres behind z 0. On the floor before the houses both are known; between the places the scale goes over softly"""
    y=np.array([1.875,1.90,1.925,1.95,1.975,2.0,2.025]); iv=1/(9*h_/(EYE-y)); X=[]; A=[]
    for x0 in np.arange(15.5,61,1.5):
        a,b=int(px(x0,0)[0]),int(px(x0+1.5,0)[0]); g=np.array([np.nanpercentile(D[int(px(0,k)[1])-2:int(px(0,k)[1])+3,a:b],40) for k in y]); q=np.polyfit(g,iv,1); X.append(x0+.75); A.append(q)
    A=np.array(A); b=nd.median_filter(A[:,0],5,mode='nearest'); b=nd.gaussian_filter1d(b,1.5,mode='nearest'); c=[]                          # (the slope is the network's own scale: it changes from sheet to sheet, not from step to step)
    for i,x in enumerate(X): a_,b_=int(px(x-.75,0)[0]),int(px(x+.75,0)[0]); g=np.array([np.nanpercentile(D[int(px(0,k)[1])-2:int(px(0,k)[1])+3,a_:b_],40) for k in y]); c.append(np.median(iv-b[i]*g))
    c=nd.gaussian_filter1d(nd.median_filter(np.array(c),3,mode='nearest'),1.,mode='nearest'); print('scale',np.round(b,4),'\nshift',np.round(c,4)); xs=m(np.arange(W)+.5,0)[0]; s,t=np.interp(xs,X,b),np.interp(xs,X,c); return 1/np.maximum(t+s*D,1/16.)-9
def boundary(L,J):
    """for every pair of neighbours: how long their common edge is and how much it jumps in all"""
    n=int(L.max())+1; o=[]
    for ax in(0,1):
        a,b=(L[:-1],L[1:]) if ax==0 else (L[:,:-1],L[:,1:]); j=J[ax]; k=(a!=b)&(a>0)&(b>0); a_,b_=a[k].astype(np.int64),b[k].astype(np.int64); o.append((np.minimum(a_,b_)*n+np.maximum(a_,b_),j[k]))
    key=np.concatenate([q[0] for q in o]); v=np.concatenate([q[1] for q in o]); u,i=np.unique(key,return_inverse=True); return u//n,u%n,np.bincount(i),np.bincount(i,v)
def join(L,J,T,small=40):
    a,b,c,s=boundary(L,J); n=int(L.max())+1; N=[{} for _ in range(n)]; area=np.bincount(L.ravel(),minlength=n).astype(float)
    for i,j,k,v in zip(a.tolist(),b.tolist(),c.tolist(),s.tolist()): N[i][j]=(k,v); N[j][i]=(k,v)
    up=np.arange(n); w=lambda i,j,k,v:(v/k)*(1. if min(area[i],area[j])>small else .5); H_=[(w(i,j,*N[i][j]),i,j) for i in range(n) for j in N[i] if i<j]; heapq.heapify(H_)
    while H_:
        t,i,j=heapq.heappop(H_)
        if t>T: break
        if up[i]!=i or up[j]!=j or j not in N[i]: continue
        if abs(w(i,j,*N[i][j])-t)>1e-9: continue
        if len(N[i])<len(N[j]): i,j=j,i
        up[j]=i; area[i]+=area[j]; del N[i][j]
        for k,(c_,v_) in N[j].items():
            if k==i: continue
            q=N[i].get(k,(0,0.)); q=(q[0]+c_,q[1]+v_); N[i][k]=q; N[k][i]=q; N[k].pop(j,None); heapq.heappush(H_,(w(i,k,*q),min(i,k),max(i,k)))
        N[j]={}
    def root(i):
        while up[i]!=i: i=up[i]
        return i
    r=np.array([root(i) for i in range(n)]); u,k=np.unique(r,return_inverse=True); return k[L].astype(np.int32)      # (0 stays 0)
if __name__=='__main__':
    T=float(sys.argv[1]) if len(sys.argv)>1 else .10; t0=time.time(); D=np.load(R+'street/d.npy'); im=cv2.imread(R+'street/plain.png',-1); de=metres(np.nan_to_num(D,nan=1.)); ok=np.isfinite(D)&(im[...,3]>100); de[~ok]=np.nan
    h=lambda a,i=cv2.INTER_AREA:cv2.resize(a,(W//2,H//2),interpolation=i); k=h(ok.astype(np.float32)); q=h(np.where(ok,de,0).astype(np.float32))/np.maximum(k,1e-3); mask=k>.5; lab=cv2.cvtColor(h(im[...,:3]).astype(np.float32)/255,cv2.COLOR_BGR2LAB); np.save(R+'street/delta.npy',np.where(mask,q,np.nan).astype(np.float32)); print('metres %.0f s'%(time.time()-t0))
    f=np.dstack([lab*.25,np.clip(q,-1,6)[...,None]*40.]).astype(np.float32); L=np.zeros(mask.shape,np.int32); n=0                             # depth leads, colour helps
    for a in range(0,W//2,1448):
        b=min(a+1448,W//2); mk=mask[:,a:b]
        if mk.sum()<500: continue
        s=slic(f[:,a:b],n_segments=int(mk.sum()/70),compactness=6.,max_num_iter=6,mask=mk,channel_axis=-1,convert2lab=False,start_label=1,enforce_connectivity=True); L[:,a:b]=np.where(mk,s+n,0); n+=s.max()
    print('superpixels',n,'%.0f s'%(time.time()-t0)); r=5; pad=np.pad(q,r,mode='edge'); c=lambda dy,dx:pad[r+dy:r+dy+q.shape[0],r+dx:r+dx+q.shape[1]]
    J=[np.abs(c(r-1,0)-c(-r+2,0))[:-1],np.abs(c(0,r-1)-c(0,-r+2))[:,:-1]]                                                                 # how much it jumps from one side of a pixel's edge to the other
    F=join(L,J,T); print('pieces',F.max(),'%.0f s'%(time.time()-t0)); np.savez_compressed(R+'street/reg.npz',lab=F,sp=L)
