# filmsout.py : through the far bay of the Films painting one sees out. What stands out there is the foot of the bridge, with its creeper, as it is built
#   (relief/loggia.py, leg): laid in from the world itself, seen from the painter's own place, so that the picture and the thing are one. The pillars, the
#   sill and the leaves that hang before the opening stay as painted. (Before, that opening was filled from the west painting, whose own near pier
#   had come along with it, cut off square.)
# in: up/films_first.png (as painted), out/relief.npz + .png, grey/shell.npz, out/surfaces.png + street.png   out: up/films.png, out/films.png
import sys,shutil; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools','/mnt/d/ochrebound-handoff/menu360/tools/light','/mnt/d/ochrebound-handoff/menu360/tools/relief']
import preview as PV; from preview import *
a=cv2.imread(R+'up/films_first.png').astype(np.float32); H,W=a.shape[:2]; k_=3840//W; x0,x1,y0,y1=3400,3660,360,1520
S,T,U,pg,P,m,A=PV.scene('relief'); c=T.mean(1); out=(c[:,0]<-1.3)|(c[:,2]>-6.9); T,U,pg=T[out],U[out],pg[out]; S=rs.EmbreeScene(); TriangleMesh(S,T.astype(np.float32)); n={}
for k in m:                                                                  # only what lies outside: the loggia's own pillars and leaves are the painting's
    s,t2,u2=m[k]; c=t2.mean(1); o=(c[:,0]<-1.2)|(c[:,2]>-6.9); s=rs.EmbreeScene(); TriangleMesh(s,t2[o].astype(np.float32)); n[k]=(s,t2[o],u2[o])
PV._c['relief']=(S,T,U,pg,P,n,A); PV._p.update({nm:np.zeros((8,8,4),np.uint8) for nm,_ in PLATES})      # (and nothing of the street's plate)
f=PV.look('relief',Eye('films'),(x0,y0,x1,y1),1.,3).astype(np.float32); cv2.imwrite('/tmp/w/fo_out.png',f)
if k_>1: f=cv2.resize(f,None,fx=1/k_,fy=1/k_,interpolation=cv2.INTER_AREA)
x0,x1,y0,y1=[q//k_ for q in(x0,x1,y0,y1)]
# the opening, traced on the painting (picture points of 1920 x 1080), and what is a leaf inside it
s=W/1920; poly=np.array([(1769,208),(1757,236),(1746,272),(1741,300),(1738,330),(1737,440),(1738,716),(1762,724),(1794,738),(1793,640),(1790,424),(1761,418),(1761,366),(1782,350),(1781,300),(1777,262)],np.float64)*s
M=np.zeros((H,W),np.uint8); cv2.fillPoly(M,[np.round(poly).astype(np.int32)],255); c=a[y0:y1,x0:x1].copy(); B,G,R_=c[...,0],c[...,1],c[...,2]
leaf=((G-B>42)&(R_-G<48)&(G>70)&(B<150)).astype(np.uint8); leaf=cv2.morphologyEx(leaf,cv2.MORPH_OPEN,np.ones((3,3),np.uint8)); n_,l_,st_,_=cv2.connectedComponentsWithStats(leaf); leaf=(leaf>0)&(st_[l_,4]>260/k_**2); leaf=leaf.astype(np.uint8)      # (a crumb of the old wall between two leaves is no leaf)
sky=cv2.morphologyEx(((B-R_>4)&(B>135)).astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5),np.uint8))>0; M[y0:y1,x0:x1][sky&(cv2.dilate(M[y0:y1,x0:x1],np.ones((41//k_,41//k_),np.uint8))>0)]=255; M[y0:y1,x0:x1]=cv2.morphologyEx(M[y0:y1,x0:x1],cv2.MORPH_CLOSE,np.ones((7,7),np.uint8))      # and no line of the old sky along the arch
k=(M[y0:y1,x0:x1]>0).astype(np.float32); k=cv2.GaussianBlur(k,(0,0),1.6); l=cv2.GaussianBlur(leaf.astype(np.float32),(0,0),1.); k=np.clip(k*(1-np.clip(l*1.4,0,1)),0,1)[...,None]
g=c*(1-k)+f*k; a[y0:y1,x0:x1]=g; cv2.imwrite(R+'up/films.png',np.clip(a+.5,0,255).astype(np.uint8)); shutil.copy(R+'up/films.png',R+'out/films.png'); print('opening %d px laid in from the world'%((k>.5).sum()))
cv2.imwrite('/tmp/w/fo_new.png',np.hstack([c,g,f]))
