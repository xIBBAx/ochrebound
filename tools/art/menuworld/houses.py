# houses.py : the row of houses behind the aqueduct, painted for the west view, put into the Sound painting too (same eye, so a pure turn of the picture)
# in: up/sound_first.png (as painted), up/west.png   out: up/sound.png
import sys, shutil; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
if not os.path.exists(R+'up/sound_first.png'): shutil.copy(R+'up/sound.png',R+'up/sound_first.png')
S=View('sound'); V=View('west'); s=cv2.imread(R+'up/sound_first.png').astype(np.float32); h,w=s.shape[:2]
u,v,z=V.project(S.e+S.rays(w,h)*100.); a=sample(cv2.imread(R+'up/west.png').astype(np.float32),u,v,cv2.INTER_CUBIC); inside=np.clip(np.minimum(np.minimum(u,1-u),np.minimum(v,1-v))/.03,0,1)*(z>0)
L=S.layers()['ext']; m=cv2.resize(L.astype(np.uint8),(w,h),interpolation=cv2.INTER_NEAREST); yy,xx=np.mgrid[0:h,0:w]; X=xx/w; Y=yy/h
def soft(k,grow,feather): return cv2.GaussianBlur(cv2.dilate(k.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*grow+1,2*grow+1))).astype(np.float32),(0,0),feather)
row=(m>0)&(X<.427)&(Y>.6); row=cv2.morphologyEx(row.astype(np.uint8),cv2.MORPH_CLOSE,np.ones((61,61),np.uint8))>0                  # the thin legs between the houses go with them
side=(m>0)&(X>.46)&(X<.565)&(Y>.60)                                                                                              # the house beside the near pier: its roof edge
k=np.maximum(soft(row,34,7)*(X<.421),soft(side,10,14))*inside; k=np.clip(k,0,1)
lo=lambda i:cv2.GaussianBlur(i,(0,0),60); b=lo((k>.5).astype(np.float32)); print('mask %.1f%% of the picture'%(100*k.mean()))
cv2.imwrite(R+'up/_houses.png',(k*255).astype(np.uint8)); o=s*(1-k[...,None])+a*k[...,None]; cv2.imwrite(R+'up/sound.png',np.clip(o+.5,0,255).astype(np.uint8)); y0=int(.58*h); cv2.imwrite('/tmp/h.jpg',cv2.resize(o[y0:,:int(.62*w)],(1900,int(1900*(h-y0)/(.62*w))),interpolation=cv2.INTER_AREA),[1,90])
