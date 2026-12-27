# washing.py : the washing line under the street's arches was cut out of its painting with bits of the daylight behind it: white rims, a white
#   patch over the last cloth, a corner of the arch. Before the pale backdrop nobody sees them; before a dark vault they are torn paper. The same
#   line, cloth for cloth, cut cleanly and twice as fine, for the turned views; and, in the sheet's empty top left corner, the iron rod its near end hangs from,
#   once more for its other end (which hung from the picture's edge).
# in: Art/HeroFrame/S_laundry_a.png   out: Resources/Atmosphere/washing_line.png (776 x 356, the same frame); /tmp/w/wash.jpg
import cv2,numpy as np,subprocess,os,sys
P='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/'; R='/mnt/d/ochrebound-handoff/menu360/'
S=cv2.imread(P+'Art/HeroFrame/S_laundry_a.png',-1); h,w=S.shape[:2]; c=S[...,:3].astype(np.float32); a=S[...,3]>110; X0,Y0=1054,1796; yy,xx=np.mgrid[0:h,0:w]; X=xx+X0; Y=yy+Y0
lo=c.min(-1); hi=c.max(-1)
a&=~((X<1143)&(Y<1862)); a&=~((X>1392)|((X>1387)&(Y<1846)))                   # the corner of the pier's daylight; the arch's own arris
top=1842.4-(X-1343)*.318; a&=~((lo>165)&(Y<1858)&(X>1296)&(X<1343)); a&=~((X>=1343)&(Y<top-.5))        # the white patch over the last cloth
for _ in range(5):                                                           # white rims, peeled from outside in; the light folds inside a cloth stay
    edge=a&~(cv2.erode(np.pad(a,1).astype(np.uint8),np.ones((3,3),np.uint8))[1:-1,1:-1]>0); a&=~(edge&(lo>148))
n,lab,st,_=cv2.connectedComponentsWithStats(a.astype(np.uint8),connectivity=8); a=np.isin(lab,[i for i in range(1,n) if st[i,4]>60])
# paint runs on under the edge, so that nothing pale is drawn into it
core=cv2.erode(a.astype(np.uint8),np.ones((3,3),np.uint8))>0; f=c.copy(); k=core.astype(np.float32); q=f*k[...,None]
for s in(1.2,2.5,6,16): g=cv2.GaussianBlur(k,(0,0),s); m=cv2.GaussianBlur(f*k[...,None],(0,0),s)/np.maximum(g,1e-4)[...,None]; q=np.where((core)[...,None],f,q); z=(~core)&(g>.02)&(q.sum(-1)==0); q[z]=m[z]
q[q.sum(-1)==0]=q[core].mean(0)
T=R+'up/_wash.png'; cv2.imwrite(T,q.clip(0,255).astype(np.uint8)); U=2; W,H=w*U,h*U
subprocess.run([sys.executable,R+'tools/upscale.py',T,R+'up/_wash_x.png',str(W),str(H)],check=True); col=cv2.imread(R+'up/_wash_x.png').astype(np.float32); os.remove(T)
al=cv2.GaussianBlur(cv2.resize(a.astype(np.float32),(W*4,H*4),interpolation=cv2.INTER_CUBIC),(0,0),5.); al=cv2.resize(np.clip((al-.56)*5+.5,0,1),(W,H),interpolation=cv2.INTER_AREA)
# the rod with its ring, laid on its side in the corner
x0,x1,y0,y1=1147,1168,1819,1884; rx=slice((x0-X0)*U,(x1-X0)*U); ry=slice((y0-Y0)*U,(y1-Y0)*U); rod=np.dstack([col,al*255])[ry,rx].copy(); d=rod[...,:3].max(-1); keep=(d<86)|((np.hypot(np.arange(rod.shape[1])[None]-rod.shape[1]*.5,np.arange(rod.shape[0])[:,None]-(1871-y0)*U)<13)&(d<150)); keep=cv2.GaussianBlur(keep.astype(np.float32),(0,0),.8); rod[...,3]*=np.clip((keep-.35)*3,0,1); rod[:8,:,3]*=0
out=np.dstack([col,al*255]); lay=rod.transpose(1,0,2)[::-1]; out[:lay.shape[0]+4,:lay.shape[1]+8,3]=0; out[2:2+lay.shape[0],4:4+lay.shape[1]]=lay; print('rod in the sheet: x 4..%d y 2..%d'%(4+lay.shape[1],2+lay.shape[0]),'sheet',W,H)
out=cv2.copyMakeBorder(out,0,0,0,776-W,cv2.BORDER_REPLICATE) if W<776 else out; out[:,W:,3]=0; print(out.shape); lin=lambda v:np.where(v<=.04045,v/12.92,((v+.055)/1.055)**2.4); srgb=lambda v:np.where(v<=.0031308,v*12.92,1.055*np.maximum(v,1e-9)**(1/2.4)-.055); A_=out[...,3:].clip(0,255)/255; pm=np.dstack([srgb(lin(out[...,:3].clip(0,255)/255)*A_)*255,A_*255]); cv2.imwrite(P+'Resources/Atmosphere/washing_line.png',(pm+.5).clip(0,255).astype(np.uint8))         # premultiplied in linear light, like every cut-out that moves
v=out[...,:3]*(out[...,3:]/255)+np.array([48,58,78.])*(1-out[...,3:]/255); o=np.dstack([S[...,:3],S[...,3]]).astype(np.float32); o=o[...,:3]*(o[...,3:]/255)+np.array([48,58,78.])*(1-o[...,3:]/255); o=cv2.resize(o,(774,356),interpolation=cv2.INTER_CUBIC); cv2.imwrite('/tmp/w/wash.jpg',np.hstack([o,v]).clip(0,255).astype(np.uint8),[1,94])
