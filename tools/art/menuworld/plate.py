# plate.py : behind the street's first plate the west house goes on with the same paint, so that the plate's end can melt into it. To the left
# of the plate the wall is as the Sound painting has it; from half a metre in, as the street has it. And the quay's top edge: a sunlit arris.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); K=cv2.imread(R+'out/_a_fine.png',0); q=np.load(R+'grey/shell.npz'); W=int(q['size']); H=int(q['height']); v,uv,n,t,g,isl=[q[k] for k in('v','uv','n','tri','group','island')]
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); tg=np.zeros(isl.max()+1,int); tg[isl[t[:,0]]]=g; S=View('sound'); I=cv2.imread(R+'up/sound.png').astype(np.float32); z=S.depth()['near']; za=S.depth()['near_a']
L=cv2.imread('/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/L4.png',cv2.IMREAD_UNCHANGED).astype(np.float32); al=cv2.erode(L[...,3],np.ones((5,5))); X0,Y1,PX=-.858,8.481,219.29; ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1)); hit=0; caps=0
def cell(i):
    idx=order[st[i]:st[i+1]]; P=v[idx].astype(np.float64); U=uv[idx]*[W,H]-.5; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+2,[W-1,H-1]); xx,yy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); return yy,xx,np.stack([np.clip(xx,U[:,0].min(),U[:,0].max()),np.clip(yy,U[:,1].min(),U[:,1].max()),np.ones(xx.shape)],-1)@M
for i in range(isl.max()+1):
    idx=order[st[i]:st[i+1]]
    if len(idx)<3: continue
    P=v[idx]; nn=n[idx[0]]
    if tg[i]==2 and abs(nn[2])>.99 and np.abs(P[:,2]-.06).max()<.01 and P[:,0].max()>.05 and P[:,0].min()<3.8 and P[:,1].max()<11.7:
        yy,xx,X=cell(i); px=(X[...,0]-X0)*PX; py=(Y1-X[...,1])*PX; uu,vv=px/L.shape[1],py/L.shape[0]; a=sample(al,uu,vv)/255*((X[...,0]>-.001)); c=sample(L[...,:3],uu,vv,cv2.INTER_CUBIC)
        u,w,zz=S.project(X); d=sample(z,u,w,cv2.INTER_NEAREST); ok=(zz>.02)&(u>.01)&(u<.99)&(w>.01)&(w<.99)&~((sample(za.astype(np.float32),u,w)>.05)&(d<zz-.1)); s=sample(I,u,w,cv2.INTER_CUBIC)
        k=np.where(ok,np.maximum(ss(.10,.55,X[...,0])*ss(7.55,7.0,X[...,1]),(~ok)),1.)*a; own=ok&(X[...,0]>-.06)&(X[...,0]<.6)|ok&(X[...,1]>6.9)&(X[...,1]<7.75)&(X[...,0]>-.06)
        old=A[yy,xx].astype(np.float32); base=np.where(own[...,None],s,old); o=base*(1-k[...,None])+c*k[...,None]; m=own|(k>.02); A[yy,xx]=np.where(m[...,None],np.clip(o+.5,0,255),old).astype(np.uint8); C[yy,xx]=np.where(m,255,C[yy,xx]); K[yy,xx]=np.where(m,255,K[yy,xx]); hit+=int(m.sum())
    elif abs(nn[1])>.9 and np.abs(P[:,1]+.01).max()<.004 and P[:,2].min()>-.09 and P[:,2].max()<.01:
        yy,xx,X=cell(i); rng=np.random.default_rng(i); f=cv2.GaussianBlur(rng.normal(0,1,xx.shape).astype(np.float32),(0,0),2.); f/=max(f.std(),1e-3); A[yy,xx]=np.clip(np.array([126,176,214.])+f[...,None]*7,0,255).astype(np.uint8); C[yy,xx]=255; K[yy,xx]=255; caps+=1
print('laid on the west house',hit,'texels; quay edges',caps)
cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C); cv2.imwrite(R+'out/_a_fine.png',K)
