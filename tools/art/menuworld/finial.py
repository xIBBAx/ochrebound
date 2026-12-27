# finial.py : the stone ball on the terrace's pedestal, cut out of the terrace's own painting, for the gate pier at its other end
#   out: Art/MenuWorld/finial.png (a round thing: one drawing turned to whoever looks)
import cv2, numpy as np
A='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/'; i=cv2.imread(A+'HeroFrame/vista/parapet.png',-1)[960:1300,260:680,:3]
c=(198.6,146.2); r=(134.2,115.0); s=8; m=np.zeros((340*s,420*s),np.uint8); cv2.ellipse(m,((c[0]*s,c[1]*s),(2*r[0]*s,2*r[1]*s),0),255,-1,cv2.LINE_AA); m=cv2.resize(m,(420,340),interpolation=cv2.INTER_AREA).astype(np.float32)/255
inn=cv2.erode((m>.98).astype(np.uint8),np.ones((3,3),np.uint8),iterations=2); f=i.copy(); k=inn.copy()                 # the wall behind the ball never tints its rim
for _ in range(14):
    b=cv2.boxFilter(k.astype(np.float32),-1,(3,3),normalize=False); g=cv2.boxFilter(f.astype(np.float32)*k[...,None],-1,(3,3),normalize=False); n=(b>0)&(k==0); f[n]=(g[n]/b[n][:,None]); k[n]=1
f[k==0]=f[k==1].mean(0)
x0,y0,x1,y1=[int(v) for v in(c[0]-r[0]-6,c[1]-r[1]-6,c[0]+r[0]+7,c[1]+r[1]+7)]; o=np.dstack([f,(m*255+.5).astype(np.uint8)])[y0:y1,x0:x1]; h,w=o.shape[:2]; o=cv2.copyMakeBorder(o,0,-h%4,0,-w%4,cv2.BORDER_REPLICATE); o[h:,:,3]=0; o[:,w:,3]=0
cv2.imwrite(A+'MenuWorld/finial.png',o); print('finial',o.shape,'middle at',c[0]-x0,c[1]-y0,'width',2*r[0])
