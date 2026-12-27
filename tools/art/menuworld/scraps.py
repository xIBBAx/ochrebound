# scraps.py (after vaults.py) : what the street's own plates still have painted in the openings of the arcade: daylight, and pieces of an older
#   backdrop, cut off square. The street camera has always shown them; from the side they would stand in the arch like chips of card. A mask of
#   them, on the band's own metres, tells the passages what to cover once the view turns. Taken from the plates themselves. Leaves are no scraps.
# in: Art/HeroFrame/**/L4.png, bridge_depth.json, bridge_vaults.json    out: Resources/Atmosphere/bridge_scraps_*.png
import json, numpy as np, cv2, sys
P='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/'; A=P+'Resources/Atmosphere/'; H=9.339056; Y0=-.8583691
PLATES=[('L4.png',Y0),('Panel2/L4.png',14.111588),('Panel3/L4.png',28.46352),('Panel4/L4.png',40.95279)]
J=json.load(open(A+'bridge_depth.json')); arches=json.load(open(A+'bridge_vaults.json'))['arches']; im=[(cv2.imread(P+'Art/HeroFrame/'+f,-1).astype(np.float32),x) for f,x in PLATES]
for k,c in enumerate(J['chunks']):
    old=cv2.imread(A+f'bridge_scraps_{k}.png',0); h,w=old.shape; t=c['tex']; sx=w/t[2]; sy=h/t[3]; UP=3; xx,yy=np.meshgrid(t[0]+(np.arange(w*UP)+.5)/sx/UP,t[1]+t[3]-(np.arange(h*UP)+.5)/sy/UP); col=np.zeros((h*UP,w*UP,3),np.float32); a=np.zeros((h*UP,w*UP),np.float32)
    for i,x in im:                                                       # each plate lies over the one before it, as in the street
        p=i.shape[0]/H; q=np.dstack([i[...,:3]*i[...,3:]/255,i[...,3]/255]); s=cv2.remap(q,((xx-x)*p-.5).astype(np.float32),((H-(yy-Y0))*p-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT); col=col*(1-s[...,3:])+s[...,:3]; a=a*(1-s[...,3])+s[...,3]
    m=np.zeros((h*UP,w*UP),np.uint8)
    for r in arches: p=np.array(r['p']).reshape(-1,2); cv2.fillPoly(m,[np.round(np.c_[(p[:,0]-t[0])*sx,(t[1]+t[3]-p[:,1])*sy]*UP*16).astype(np.int32)],255,cv2.LINE_AA,4)
    r_=int(round(.02*sx*UP)); m=cv2.dilate(m,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r_+1,2*r_+1)))           # two fingers into the stone: the plate's last pixels are mixed with daylight too
    b,g,rr=[col[...,j]/np.maximum(a,.02) for j in range(3)]; leaf=((g>=rr*.90)&(b<g*.80)&(rr<215)&(a>.02)).astype(np.uint8); leaf=cv2.dilate(cv2.morphologyEx(leaf,cv2.MORPH_OPEN,np.ones((5,5),np.uint8)),np.ones((7,7),np.uint8))
    s=((a>.02)&(leaf==0)).astype(np.uint8); s=cv2.GaussianBlur(cv2.dilate(s,np.ones((7,7),np.uint8)).astype(np.float32),(0,0),1.6)*(m/255.)*(1-cv2.GaussianBlur(leaf.astype(np.float32),(0,0),1.6)); s=cv2.resize(s,(w,h),interpolation=cv2.INTER_AREA)
    new=np.maximum(old,np.clip(s*255+.5,0,255).astype(np.uint8)); print('stretch',k,'covered before',int((old>100).sum()),'now',int((new>100).sum())); cv2.imwrite(A+f'bridge_scraps_{k}.png',new) if '--dry' not in sys.argv else None
