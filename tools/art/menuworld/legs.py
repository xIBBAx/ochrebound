# legs.py (after walls.py) : the feet of the aqueduct's far legs, which the row of houses hides from every painting but the Sound one as it
# was before the houses. What that one shows goes on them; the rest is left open for fill.py (true ashlar, in metres).
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); q=np.load(R+'grey/shell.npz'); W=int(q['size']); H=int(q['height']); v,uv,t,isl=[q[k] for k in('v','uv','tri','island')]
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); low=np.unique(isl[t[q['low']][:,0]]); S=View('sound'); im=cv2.imread(R+'up/sound_first.png').astype(np.float32); D=S.depth(); near=D['near_a']>.5; z=np.where(near,np.minimum(D['near'],1e4),1e4).astype(np.float32); h,w=z.shape
# clear of whatever stands before them, and of their own edges: seen as one picture of the legs alone
P=v[order[np.isin(isl[order],low)]]; own=np.zeros((h,w),np.float32); dep=np.full((h,w),1e4,np.float32)
for i in low:
    Q=v[order[st[i]:st[i+1]]].astype(np.float64); u,vv,zz=S.project(Q)
    if (zz<.05).any(): continue
    m=np.zeros((h,w),np.uint8); cv2.fillConvexPoly(m,cv2.convexHull(np.float32(np.c_[u*w,vv*h]).reshape(-1,1,2)).astype(np.int32),1); n_=np.cross(Q[1]-Q[0],Q[2]-Q[0]); r=S.rays(w,h); d=((Q[0]-S.e)@n_)/np.where(np.abs(r@n_)<1e-9,1e-9,r@n_); k=(m>0)&(d>0)&(d<dep); dep[k]=d[k]
clear=(dep<9e3)&(dep<z+.05); s=(1/np.maximum(dep,1e-3)).astype(np.float32); l=np.zeros_like(s); l[:,1:-1]=np.abs(s[:,2:]+s[:,:-2]-2*s[:,1:-1]); l[1:-1]=np.maximum(l[1:-1],np.abs(s[2:]+s[:-2]-2*s[1:-1])); bad=(~clear)|(l>.012*np.maximum(s,.02))
e=cv2.distanceTransform((~bad).astype(np.uint8),cv2.DIST_L2,5); yy=np.minimum(np.arange(h),np.arange(h)[::-1])[:,None]; w_=(np.clip((e-3)/5,0,1)*np.clip(yy/25.,0,1)).astype(np.float32); got=tot=0
for i in low:
    idx=order[st[i]:st[i+1]]; P=v[idx].astype(np.float64); U=uv[idx]*[W,H]-.5; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+2,[W-1,H-1]); xx,yy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); X=np.stack([np.clip(xx,U[:,0].min(),U[:,0].max()),np.clip(yy,U[:,1].min(),U[:,1].max()),np.ones_like(xx)],-1)@M
    u,vv,zz=S.project(X); ok=(zz>.02)&(u>0)&(u<1)&(vv>0)&(vv<1)&(np.abs(sample(dep,u,vv,cv2.INTER_NEAREST)-zz)<.012*zz+.012); a=np.where(ok,sample(w_,u,vv),0); k=a>.05; sl=(slice(y0,y1+1),slice(x0,x1+1)); r=A[sl]; r[k]=np.clip(sample(im,u,vv)+.5,0,255).astype(np.uint8)[k]; A[sl]=r; C[sl]=np.where(k,255,0); got+=k.sum(); tot+=k.size
cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C); print('leg faces',len(low),'own paint %.0f%%'%(100*got/max(tot,1)))
