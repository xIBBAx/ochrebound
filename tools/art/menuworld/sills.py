# sills.py (after tidy.py) : the three sills of the loggia from one sheet painted straight from above (concepts/out/sills.png over
#   concepts/sills_guide.png; the top strip carries the Options painting on, the two below it are the bays beside it). On the middle sill the
#   Options painting stays wherever it reaches; past its frame, and on the other two, the sheet: one stone, one evening light, every pier's shadow.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
import subprocess
if not os.path.exists(R+'up/sills.png'): subprocess.run([sys.executable,R+'tools/upscale.py',R+'concepts/out/sills.png',R+'up/sills.png','3009','3009'],check=True)
B=cv2.imread(R+'up/sills.png').astype(np.float32); k=B.shape[0]/1254; PM=1254/2.8; T0=(3,418,833); V=View('options'); im=cv2.imread(R+'up/options.png').astype(np.float32)
Hg=np.array([[1.0007,.0005,-.0336],[.0004,1.0007,-.1162],[0,0,1]]); Hi=np.linalg.inv(Hg)                                     # sheet to guide (SIFT, 236 of 292, .65 px left over)
def sheet(X,Z,s,dens):
    px,py=(X-6.02)*PM-.5,(-7.74-Z)*PM-.5+T0[s]; q=np.stack([px,py,np.ones_like(px)],-1)@Hi.T; u,v=(q[...,0]+.5)/1254,(q[...,1]+.5)/1254; b=B
    if dens<.7*PM*k: f=dens/(PM*k); b=cv2.resize(B,None,fx=f,fy=f,interpolation=cv2.INTER_AREA)
    return sample(b,u,v,cv2.INTER_CUBIC)
# its light against the Options painting's own, broad: one number a channel is enough (the painter kept his colours)
X,Z=np.meshgrid(np.arange(6.3,8.5,.01),np.arange(-8.55,-7.85,.01)); u,v,z=V.project(np.stack([X,np.full_like(X,3.05),Z],-1)); ok=(u>.03)&(u<.97)&(v>.03)&(v<.97); a,b=sample(im,u,v)[ok],sheet(X,Z,0,300.)[ok]; tone=np.median(a,0)-np.median(b,0); print('sheet to painting',tone.round(1),'spread',np.abs(a-b-tone).mean().round(1))
q=np.load(R+'grey/shell.npz'); W=int(q['size']); H=int(q['height']); v3,uv,n,t,isl,mt,g=[q[k_] for k_ in('v','uv','n','tri','island','mat','group')]; ms=[str(x) for x in q['mats']]; order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); tm=np.zeros(isl.max()+1,int); tm[isl[t[:,0]]]=mt; tg=tm.copy(); tg[isl[t[:,0]]]=g
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); K=cv2.imread(R+'out/_a_fine.png',0); done=[]
for i in range(isl.max()+1):
    idx=order[st[i]:st[i+1]]
    if len(idx)<3 or tg[i]!=0 or ms[tm[i]]!='plaster' or abs(n[idx[0]][1])<.9: continue
    P=v3[idx].astype(np.float64)
    if np.abs(P[:,1]-3.05).max()>.004 or P[:,2].max()>-7.7: continue
    s=3 if P[:,0].max()<2.6 else 1 if P[:,0].max()<5.7 else 0 if P[:,0].max()<8.85 else 2
    U=uv[idx]*[W,H]-.5; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+3,[W,H]); sl=(slice(y0,y1),slice(x0,x1)); yy,xx=np.mgrid[y0:y1,x0:x1]; X=np.stack([xx,yy,np.ones_like(xx)],-1)@M; dens=1/np.linalg.norm(M[0])
    new=sheet(np.clip(X[...,0],P[:,0].min(),P[:,0].max())+{0:0.,1:3.15,2:-3.15,3:6.30}[s],np.clip(X[...,2],P[:,2].min(),P[:,2].max()),min(s,2),dens)+tone
    if s==2: lo_=cv2.GaussianBlur(new.astype(np.float32),(0,0),max(.10*dens,2)); new=lo_+(new-lo_)*.6      # only ever seen along its length, from the Story's side
    if s==0: u,v,z=V.project(X); e=np.minimum(np.minimum(u,1-u)*V.ar,np.minimum(v,1-v)); w=1-np.clip((e-.006)/.03,0,1); w=np.where(e<=0,1.,w); w=w*w*(3-2*w)     # the painting itself, up to its frame
    else: w=np.ones(X.shape[:2])
    have=C[sl]>0; w=np.where(have|(w<=0),w,1.) if s else np.where(have,w,(w>.02).astype(float)); w=w[...,None]; A[sl]=np.clip(A[sl]*(1-w)+new*w+.5,0,255).astype(np.uint8); m=w[...,0]>.02; C[sl]=np.where(m,255,C[sl]); K[sl]=np.where(m,np.maximum(K[sl],int(min(255,PM/dens*128))),K[sl]).astype(np.uint8); done.append((i,s,round(float(m.mean()),2)))
print('sills',done); cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C); cv2.imwrite(R+'out/_a_fine.png',K)
