# regview.py <view> <new painting> <reference painting, already registered> : homography on features + smooth local pull (16:9)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
v,src,ref=sys.argv[1:4]; W,H=1920,1080; p=cv2.imread(src); a=cv2.resize(cv2.imread(ref),(W,H),interpolation=cv2.INTER_AREA); q=cv2.resize(p,(W,H),interpolation=cv2.INTER_AREA)
g=lambda i:cv2.createCLAHE(3,(8,8)).apply(cv2.cvtColor(i,cv2.COLOR_BGR2GRAY)); s=cv2.SIFT_create(20000,contrastThreshold=.012); kb,db=s.detectAndCompute(g(a),None)
def match(i):
    ka,da=s.detectAndCompute(g(i),None); m=[x for x,y in cv2.BFMatcher().knnMatch(da,db,k=2) if x.distance<.8*y.distance]; A=np.float32([ka[i.queryIdx].pt for i in m]); B=np.float32([kb[i.trainIdx].pt for i in m]); k=np.linalg.norm(A-B,axis=1)<60; return A[k],B[k]
A,B=match(q); M,inl=cv2.findHomography(A,B,cv2.USAC_MAGSAC,5.0); h=lambda X:cv2.perspectiveTransform(X[None],M)[0]; e=np.linalg.norm(h(A)-B,axis=1)
print(v,'matches',len(A),'raw med %.1f'%np.median(np.linalg.norm(A-B,axis=1)),'H med %.2f'%np.median(e[e<12]))
good=e<12; X=h(A)[good]; D=(B-h(A))[good]; gy,gx=np.mgrid[0:H+1:20,0:W+1:20]; G=np.stack([gx,gy],-1).reshape(-1,2).astype(np.float32); F=np.zeros_like(G)
for i in range(0,len(G),400): d2=((G[i:i+400,None]-X[None])**2).sum(-1); w=np.exp(-d2/(2*40**2)); F[i:i+400]=(w@D)/(w.sum(1)+1.5)[:,None]
F=F.reshape(gx.shape+(2,)); SH,SW=p.shape[:2]; yy,xx=np.mgrid[0:SH,0:SW].astype(np.float32); ux,uy=(xx+.5)*W/SW-.5,(yy+.5)*H/SH-.5; fx,fy=[cv2.remap(F[...,k].astype(np.float32),ux/20,uy/20,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE) for k in(0,1)]; ux-=fx; uy-=fy
Mi=np.linalg.inv(M); z=Mi[2,0]*ux+Mi[2,1]*uy+Mi[2,2]; mx=(((Mi[0,0]*ux+Mi[0,1]*uy+Mi[0,2])/z+.5)*SW/W-.5).astype(np.float32); my=(((Mi[1,0]*ux+Mi[1,1]*uy+Mi[1,2])/z+.5)*SH/H-.5).astype(np.float32)
o=cv2.remap(p,mx,my,cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REFLECT); ok=((mx>=0)&(my>=0)&(mx<=SW-1)&(my<=SH-1)); cv2.imwrite(R+f'paint/{v}.png',o); cv2.imwrite(R+f'paint/{v}_ok.png',ok.astype(np.uint8)*255)
A,B=match(cv2.resize(o,(W,H),interpolation=cv2.INTER_AREA)); e=np.linalg.norm(A-B,axis=1); e=e[e<12]; print('  after: n %d med %.2f p75 %.2f p90 %.2f px@1080, outside the frame %.2f%%'%(len(e),np.median(e),np.percentile(e,75),np.percentile(e,90),100*(1-ok.mean())))
