# regface.py <face> <painting> : lay a finished face back over its half-painted start. Homography on features, then a smooth local pull
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
f,src=sys.argv[1],sys.argv[2]; a=cv2.imread(R+f'faces/{f}_part.png'); p=cv2.imread(src); H=W=a.shape[0]; q=cv2.resize(p,(W,H),interpolation=cv2.INTER_AREA)
g=lambda i:cv2.createCLAHE(3,(8,8)).apply(cv2.cvtColor(i,cv2.COLOR_BGR2GRAY)); s=cv2.SIFT_create(12000,contrastThreshold=.012); ka,da=s.detectAndCompute(g(q),None); kb,db=s.detectAndCompute(g(a),None)
m=[x for x,y in cv2.BFMatcher().knnMatch(da,db,k=2) if x.distance<.82*y.distance]; A=np.float32([ka[i.queryIdx].pt for i in m]); B=np.float32([kb[i.trainIdx].pt for i in m]); k=np.linalg.norm(A-B,axis=1)<45; A,B=A[k],B[k]
M,inl=cv2.findHomography(A,B,cv2.USAC_MAGSAC,6.0); inl=inl.ravel()>0; h=lambda X:cv2.perspectiveTransform(X[None],M)[0]; e=np.linalg.norm(h(A)-B,axis=1)
C=np.float32([[0,0],[W,0],[0,H],[W,H],[W/2,H/2]]); print(f,'matches',len(A),'inliers',inl.sum(),'raw med %.1f'%np.median(np.linalg.norm(A-B,axis=1)[inl]),'H med %.1f p90 %.1f'%(np.median(e[inl]),np.percentile(e[inl],90)),'corners',np.round(h(C)-C,1).tolist())
# local pull: gaussian-weighted mean of what is left, fading to zero where nothing was matched
good=e<14; X=h(A)[good]; D=(B-h(A))[good]; gy,gx=np.mgrid[0:H:20,0:W:20]; G=np.stack([gx,gy],-1).reshape(-1,2).astype(np.float32); d2=((G[:,None]-X[None])**2).sum(-1); w=np.exp(-d2/(2*45**2)); F=(w@D)/(w.sum(1)+1.5)[:,None]; F=cv2.resize(F.reshape(gx.shape+(2,)).astype(np.float32),(W,H),interpolation=cv2.INTER_CUBIC)
S=p.shape[0]; k=S/W; Mi=np.linalg.inv(M); yy,xx=np.mgrid[0:S,0:S].astype(np.float32); Fs=cv2.resize(F,(S,S)); ux,uy=(xx+.5)/k-.5-Fs[...,0],(yy+.5)/k-.5-Fs[...,1]; z=Mi[2,0]*ux+Mi[2,1]*uy+Mi[2,2]; mx=((Mi[0,0]*ux+Mi[0,1]*uy+Mi[0,2])/z+.5)*k-.5; my=((Mi[1,0]*ux+Mi[1,1]*uy+Mi[1,2])/z+.5)*k-.5
o=cv2.remap(p,mx.astype(np.float32),my.astype(np.float32),cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REPLICATE); ok=((mx>=0)&(my>=0)&(mx<=S-1)&(my<=S-1)).astype(np.uint8)*255
cv2.imwrite(R+f'paint/{f}.png',o); cv2.imwrite(R+f'paint/{f}_ok.png',ok)
r=cv2.resize(o,(W,H),interpolation=cv2.INTER_AREA); ks,d_=s.detectAndCompute(g(r),None); m=[x for x,y in cv2.BFMatcher().knnMatch(d_,db,k=2) if x.distance<.8*y.distance]; e=np.array([np.linalg.norm(np.subtract(ks[i.queryIdx].pt,kb[i.trainIdx].pt)) for i in m]); e=e[e<45]; print('  after pull: n %d med %.2f p75 %.2f p90 %.2f px@1080'%(len(e),np.median(e),np.percentile(e,75),np.percentile(e,90)))
mk=cv2.imread(R+f'faces/{f}_mask.png',0)[...,None]/255.; cv2.imwrite(R+f'paint/{f}_blend.jpg',np.hstack([r,(a*mk+r*(1-mk)).astype(np.uint8)]))
