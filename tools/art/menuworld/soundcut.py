# soundcut.py : what stands before the sky in the Sound Folio painting. in: out/sound_flat.png (the painting, opaque), up/sound_sky.png (the same sky with nothing before it)
#   out: out/sound.png, rgba. Its alpha is 0 only in the open sky and in the scraps of it that show between leaves, tiles and beams, so that by night they are night like the rest of it,
#   and a leaf that hangs out past its wall is a leaf there too. A pixel that is half ink keeps the ink's own colour. Everything the sky does not reach is whole.
import sys,os,shutil; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools'); from lib import *
st=lambda a,b,v:np.clip((v-a)/(b-a),0,1); ss=lambda t:t*t*(3-2*t); W4,H4=3840,2160; flat=R+'out/sound_flat.png'
if not os.path.exists(flat): shutil.copy(R+'out/sound.png',flat)
P=cv2.imread(flat)[...,:3].astype(np.float32); S=cv2.imread(R+'up/sound_sky.png')[...,:3].astype(np.float32); far=cv2.resize(View('sound').layers()['far'].astype(np.uint8),(W4,H4),interpolation=cv2.INTER_NEAREST)>0
d=cv2.GaussianBlur(np.abs(P-S).max(-1),(0,0),.6); like=(d<14)
# open: like the bare sky, and joined to it; or a scrap of it between two leaves, close by
n,l,s,_=cv2.connectedComponentsWithStats((like|(far&(d<24))).astype(np.uint8),connectivity=4); reach=cv2.distanceTransform((~far).astype(np.uint8),cv2.DIST_L2,5); mean=np.bincount(l.ravel(),d.ravel(),n)/np.maximum(s[:,4],1); infar=np.bincount(l.ravel(),far.ravel(),n)
near=np.full(n,1e9); np.minimum.at(near,l.ravel(),reach.ravel()); keep=((infar>400)|((s[:,4]>=14)&(mean<8)&(near<46)&(np.maximum(s[:,2],s[:,3])<120))); keep[0]=False
open_=keep[l]&(reach<150); print('open sky %.2f%%, of it not in the far layer %.3f%%, scraps %d'%(100*open_.mean(),100*(open_&~far).mean(),int(keep.sum())))
band=cv2.dilate(open_.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(7,7)))>0
a=np.where(band,ss(st(10,64,d)),1.); a=np.where(open_&(d<14),np.minimum(a,ss(st(10,64,d))),a).astype(np.float32)
# behind the belfry the bare sky was given a cloud the painter has not: there clear light blue that joins the open sky belongs to it as well
q=cv2.GaussianBlur(P,(0,0),.8); more=((q[...,0]>190)&(q[...,0]-q[...,2]>14)&(q.min(-1)>140)&~(a<.5)&far).astype(np.uint8); n,l,s,_=cv2.connectedComponentsWithStats(more,connectivity=4); join=np.zeros(n,bool); join[np.unique(l[(cv2.dilate((a<.5).astype(np.uint8),np.ones((5,5),np.uint8))>0)&(more>0)])]=True; join&=s[:,4]>=14; join[0]=False
# the join itself is closed: what lies between the two and is sky-coloured as well must not stay behind as a thin line
both=((a<.5)|join[l]).astype(np.uint8); seam=(cv2.morphologyEx(both,cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9)))>0)&(cv2.dilate(join[l].astype(np.uint8),np.ones((9,9),np.uint8))>0)&(q[...,0]>176)&(q[...,0]-q[...,2]>4)&(q.min(-1)>132)
a=np.minimum(a,1-np.clip(1.3*cv2.GaussianBlur((join[l]|seam).astype(np.float32),(0,0),.7),0,1)); print('joined to it %d px in %d places'%(join[l].sum(),join.sum()))
# the open sky goes on a hand's breadth past the far layer's lower edge, as far as it is bright; and what still stands alone in it and is as bright as a cloud is a cloud
wide=np.where(np.arange(W4)[None,:]>3200,250,130)      # at the right the sheet itself goes on further than elsewhere
edge=((reach>0)&(reach<wide)&(q.min(-1)>150)&(a>=.5)).astype(np.uint8); n,l,s,_=cv2.connectedComponentsWithStats(edge,connectivity=4); go=np.zeros(n,bool); go[np.unique(l[(cv2.dilate((a<.5).astype(np.uint8),np.ones((5,5),np.uint8))>0)&(edge>0)])]=True; go[0]=False; go&=s[:,4]>=60; past=go[l]
a=np.minimum(a,1-np.clip(1.3*cv2.GaussianBlur(past.astype(np.float32),(0,0),.7),0,1)); print('past the edge %d px in %d places'%(past.sum(),go.sum()))
n,l,s,_=cv2.connectedComponentsWithStats((a>=.5).astype(np.uint8),connectivity=8); light=np.bincount(l.ravel(),q.min(-1).ravel(),n)/np.maximum(s[:,4],1); real=(s[:,4]>=3000)|(light<=150); real[0]=False; off=cv2.distanceTransform((~real[l]).astype(np.uint8),cv2.DIST_L2,5)
bits=(off>5)&(a>0); print('clouds that stood as things: %d px in %d pieces'%(bits.sum(),int((~real[1:]).sum()))); a=np.where(bits,0,a).astype(np.float32)
c=P      # the colours stay the painter's, all of them: only the fourth channel is new
out=np.clip(np.dstack([c,a*255])+.5,0,255).astype(np.uint8); cv2.imwrite(sys.argv[1] if len(sys.argv)>1 else R+'out/sound.png',out)
night=c*np.array([.62,.42,.36])*a[...,None]+(S*np.array([.30,.17,.10]))*(1-a[...,None])
v=[(200,1780,840,2160),(2600,340,3240,720),(2020,1380,2660,1760),(3200,1230,3840,1610),(760,440,1400,820),(1960,560,2600,940),(1600,700,2240,1080),(1900,1060,2540,1440),(3080,900,3720,1280),(640,1180,1280,1560)]; r=[np.hstack([P[y0:y1,x0:x1],np.dstack([a[y0:y1,x0:x1]*255]*3),night[y0:y1,x0:x1]]) for x0,y0,x1,y1 in v]; cv2.imwrite(R+'shots/_soundcut.jpg',np.vstack(r).astype(np.uint8),[1,92])
