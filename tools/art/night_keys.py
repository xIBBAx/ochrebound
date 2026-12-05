"""Night of the Basin (5 Dec 2026): the night room paintings for HomeFilm come from Flow image edits of the day keys, and every
Flow image carries a visible mark (a sparkle, sometimes an "AI" badge) near its lower right. The night painting keeps the
day key's composition, so the marked spot is filled from the SAME spot of the day key: registered (SIFT, similarity),
colour-fitted per channel on a ring around the mark, feathered in. Real paint texture, no blur, no seam.

    ~/.venvs/ochrebound/bin/python -I tools/art/night_keys.py NIGHT.png DAY.png OUT.png CX CY R
      (CX, CY, R in the 1920x1080 frame; OUT is 1920x1080, plus OUT_ab.png before/after)

Used: home_night_key.png <- cinematic/home/rest_a_key.png at (1741, 890) r 44; home_night_leave_end_key.png <-
cinematic/home/leave_end_key.png at (1842, 1002) r 40 (D:/ochrebound-handoff/night_mode/flow, LEDGER.md).
"""
import sys, numpy as np, cv2
from PIL import Image
n=np.asarray(Image.open(sys.argv[1]).convert('RGB').resize((1920,1080),Image.LANCZOS)).astype(np.float32)
d=np.asarray(Image.open(sys.argv[2]).convert('RGB').resize((1920,1080),Image.LANCZOS)).astype(np.float32)
cx,cy,r=map(int,sys.argv[4:7])
s=cv2.SIFT_create(8000)
g=lambda a: cv2.cvtColor(np.clip(a,0,255).astype(np.uint8),cv2.COLOR_RGB2GRAY)
cl=cv2.createCLAHE(3.0,(8,8))
k1,d1=s.detectAndCompute(cl.apply(g(d)),None); k0,d0=s.detectAndCompute(cl.apply(g(n)),None)
mt=cv2.BFMatcher().knnMatch(d1,d0,k=2); good=[m for m,o in mt if m.distance<0.75*o.distance]
src=np.float32([k1[m.queryIdx].pt for m in good]); dst=np.float32([k0[m.trainIdx].pt for m in good])
M,inl=cv2.estimateAffinePartial2D(src,dst,ransacReprojThreshold=3.0)
print('matches',len(good),'inliers',int(inl.sum()),'M',np.round(M,4).tolist())
dw=cv2.warpAffine(d,M,(1920,1080),flags=cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
yy,xx=np.mgrid[0:1080,0:1920]; rr=np.hypot(xx-cx,yy-cy)
ring=(rr>r+4)&(rr<r+28)
out=n.copy()
for c in range(3):
    A=np.vstack([dw[...,c][ring],np.ones(ring.sum())]).T
    gain,off=np.linalg.lstsq(A,n[...,c][ring],rcond=None)[0]
    fitted=dw[...,c]*gain+off
    w=np.clip((r+6-rr)/8.0,0,1); w=w*w*(3-2*w)
    out[...,c]=fitted*w+n[...,c]*(1-w)
    print('ch',c,'gain %.3f off %.1f'%(gain,off),'ring rmse %.2f'%np.sqrt(np.mean((fitted[ring]-n[...,c][ring])**2)))
o=np.clip(out+0.5,0,255).astype(np.uint8)
Image.fromarray(o).save(sys.argv[3])
y0,y1,x0,x1=max(0,cy-2*r),cy+2*r,max(0,cx-2*r),cx+2*r
ab=np.concatenate([n[y0:y1,x0:x1],o[y0:y1,x0:x1].astype(np.float32)],1).astype(np.uint8)
Image.fromarray(ab).resize((ab.shape[1]*2,ab.shape[0]*2)).save(sys.argv[3].replace('.png','_ab.png'))
