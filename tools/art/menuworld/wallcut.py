# wallcut.py : the two west walls finished by hand -> out/_wall_e.png, out/_wall_n.png, laid on the parts already painted
import sys; sys.argv=['x']; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
import os
for name,x0,w,src in(('wall_e',140,744,('wall_e4',)),('wall_n',172,680,('wall_n2',))):
    s=next((k for k in src if os.path.exists(R+f'concepts/out/{k}.png')),None); new=cv2.imread(R+f'concepts/out/{s}.png'); ref=cv2.imread(R+f'concepts/refs/part_{s if s=="wall_e4" else name}.png'); big_=cv2.imread(R+f'up/{s}.png') if os.path.exists(R+f'up/{s}.png') else new
    new=cv2.resize(new,(ref.shape[1],ref.shape[0]),interpolation=cv2.INTER_LANCZOS4)
    has=(np.abs(ref.astype(int)-ref.astype(int).mean(2,keepdims=True)).max(2)>6); has[:,:x0]=0; has[:,x0+w:]=0
    has=cv2.erode(cv2.morphologyEx(has.astype(np.uint8),cv2.MORPH_CLOSE,np.ones((15,15))),np.ones((9,9)))
    f=lambda i:cv2.GaussianBlur(cv2.cvtColor(i,cv2.COLOR_BGR2GRAY).astype(np.float32),(0,0),1.5)
    M=np.eye(2,3,dtype=np.float32); cc,M=cv2.findTransformECC(f(ref),f(new),M,cv2.MOTION_AFFINE,(3,300,1e-7),has*255,5)
    c=np.array([[x0+w/2,768,1.]]).T; print(name,s,'correlation %.4f'%cc,'moves the middle by',np.round((M@c-c[:2]).ravel(),2),'scale',np.round([np.hypot(*M[:,0]),np.hypot(*M[:,1])],4))
    out=cv2.warpAffine(new,M,(ref.shape[1],ref.shape[0]),flags=cv2.INTER_LANCZOS4|cv2.WARP_INVERSE_MAP,borderMode=cv2.BORDER_REPLICATE)
    d=np.abs(ref.astype(float)-out)[has>0].mean(); print('  difference on the painted part %.2f of 255'%d,'covers %.0f%%'%(100*has[:,x0:x0+w].mean()))
    k_=2; T_=np.diag([1./k_,1./k_,1.]); T_[:2,2]=.5/k_-.5; big_=cv2.resize(big_,(ref.shape[1]*k_,ref.shape[0]*k_),interpolation=cv2.INTER_AREA if big_.shape[1]>ref.shape[1]*k_ else cv2.INTER_CUBIC); M2=(np.linalg.inv(T_)@np.vstack([M,[0,0,1]])@T_)[:2]      # laid on at twice the size it was matched at
    out=cv2.warpAffine(big_,M2.astype(np.float32),(ref.shape[1]*k_,ref.shape[0]*k_),flags=cv2.INTER_CUBIC|cv2.WARP_INVERSE_MAP,borderMode=cv2.BORDER_REPLICATE); p=out[:,x0*k_:(x0+w)*k_]; white=(p.min(2)>246).mean(0); print('  margin columns inside',int((white>.5).sum()))
    cv2.imwrite(R+f'out/_{name}.png',p)
