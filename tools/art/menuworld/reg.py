# reg.py <view> <painting> : how well a painting sits on its blockout; writes paint/<view>.png registered (homography only) + numbers
import cv2, numpy as np, sys, os
R='/mnt/d/ochrebound-handoff/menu360/'; v,src=sys.argv[1],sys.argv[2]
c=cv2.imread(R+f'cond/{v}.png'); p=cv2.imread(src); H,W=c.shape[:2]; ph,pw=p.shape[:2]
q=cv2.resize(p,(W,H),interpolation=cv2.INTER_AREA); g=lambda i:cv2.createCLAHE(3,(8,8)).apply(cv2.cvtColor(i,cv2.COLOR_BGR2GRAY))
s=cv2.SIFT_create(12000,contrastThreshold=.01); ka,da=s.detectAndCompute(g(q),None); kb,db=s.detectAndCompute(g(c),None)
m=[a for a,b in cv2.BFMatcher().knnMatch(da,db,k=2) if a.distance<.8*b.distance]
A=np.float32([ka[i.queryIdx].pt for i in m]); B=np.float32([kb[i.trainIdx].pt for i in m])
near=np.linalg.norm(A-B,axis=1)<40; A,B=A[near],B[near]; M,inl=cv2.findHomography(A,B,cv2.USAC_MAGSAC,3.0); inl=inl.ravel()>0
raw=np.linalg.norm(A-B,axis=1)[inl]; aft=np.linalg.norm(cv2.perspectiveTransform(A[None],M)[0]-B,axis=1)[inl]
print(v,'matches',len(A),'inliers',inl.sum(),'raw px@1080 med %.2f p90 %.2f'%(np.median(raw),np.percentile(raw,90)),'after H med %.2f p90 %.2f'%(np.median(aft),np.percentile(aft,90)))
print(np.round(M,5).tolist())
# edges: distance from blockout silhouette edges to the nearest painted edge after H
Sp=np.diag([W/pw,H/ph,1.]); So=np.diag([pw/W,ph/H,1.]); out=cv2.warpPerspective(p,So@M@Sp,(pw,ph),flags=cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REPLICATE)
os.makedirs(R+'paint',exist_ok=True); cv2.imwrite(R+f'paint/{v}.png',out)
o=cv2.resize(out,(W,H),interpolation=cv2.INTER_AREA); e1=cv2.Canny(cv2.GaussianBlur(cv2.cvtColor(c,cv2.COLOR_BGR2GRAY),(0,0),1.2),50,130); e2=cv2.Canny(cv2.GaussianBlur(cv2.cvtColor(o,cv2.COLOR_BGR2GRAY),(0,0),1.2),40,110)
d=cv2.distanceTransform(255-e2,cv2.DIST_L2,5); print('edge gap px@1080: med %.2f p90 %.2f'%(np.median(d[e1>0]),np.percentile(d[e1>0],90)))
b=o.copy(); b[e1>0]=(255,0,255); cv2.imwrite(R+f'paint/{v}_edges.jpg',np.hstack([c,b]))
