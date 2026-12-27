# leaf.py : the oak as it is painted in the Story view -> cond/story_leaf.png (3840 x 2160, how much of each pixel is tree)
# The blockout only knew a round blob. The painted crown's own outline says what is tree and what is the sky behind it.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
import numpy as np, cv2
R='/mnt/d/ochrebound-handoff/menu360/'
i=cv2.imread(R+'up/story.png').astype(np.float32); H,W=i.shape[:2]; k=W/1600
poly=np.array([(150,10),(480,10),(600,80),(700,240),(712,400),(700,452),(560,475),(470,480),(300,470),(215,330),(150,210)],np.float32)*k        # the crown and nothing else that is green or gold
R0=np.zeros((H,W),np.uint8); cv2.fillPoly(R0,[poly.astype(np.int32)],255)
m=i.max(-1); y=((i[...,2]+i[...,1])/2-i[...,0])/np.maximum(m,1); dark=np.clip((150-m)/40,0,1)                       # leaf: little blue; the ink round it: dark
a=np.clip((y-.24)/.16,0,1); a=np.maximum(a,dark*np.clip((y+.02)/.12,0,1))
a*=R0/255.
# only what hangs together with the tree: a warm cloud is not a leaf
b=(a>.5).astype(np.uint8); n,l,s,_=cv2.connectedComponentsWithStats(cv2.dilate(b,np.ones((7,7),np.uint8))); big=1+int(np.argmax(s[1:,4])); keep=(l==big); a*=cv2.GaussianBlur(keep.astype(np.float32),(0,0),1)
print('tree %.1f%% of the picture, parts dropped %d'%(100*(a>.5).mean(),n-2))
cv2.imwrite(R+'cond/story_leaf.png',(np.clip(a,0,1)*255+.5).astype(np.uint8))
v=(i*a[...,None]+np.array([255,0,255.])*(1-a[...,None]))[:int(520*k),int(100*k):int(760*k)]; cv2.imwrite(R+'shots/_leaf.jpg',cv2.resize(v,None,fx=.8,fy=.8,interpolation=cv2.INTER_AREA))
