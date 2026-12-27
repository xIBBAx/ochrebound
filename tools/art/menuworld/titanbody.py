# titanbody.py : the rest of the Titan. The Story painting shows his head and chest and lets the mist take him; that holds from its own spot
# only. Seen from the turn he would hang in the air, so his body has been painted on down to the horizon (concepts/out/titanbody.png): he
# stands behind the town like a mountain, and the air before him thickens towards his foot.
#   out/titan_full.png   2504 x 1668 rgba, the Story painting's own frame from (800, 40) of 3840 x 2160 (its horizon is row 1648 of that)
import sys; sys.argv=['x']; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from key import *; from lib import *; from dome import pushpull
X0,Y0,W,H=800,40,2504,1668; OX,OW,OH=570,1888,1260; st=lambda a,b,v:np.clip((v-a)/(b-a),0,1); ss=lambda t:t*t*(3-2*t); G=lambda a,s:cv2.GaussianBlur(a,(0,0),s); D=lambda m:cv2.distanceTransform(m.astype(np.uint8),cv2.DIST_L2,5)
old=cv2.imread(R+'out/titan.png',-1).astype(np.float32); base=np.zeros((H,W,4),np.float32); base[:OH,OX:OX+OW]=old; oa=base[...,3]/255
n=cv2.imread(R+'up/titanbody_x.png')
# lay the new picture on the old one, by the drawing itself
s=cv2.SIFT_create(12000); m0=((oa>.6)*255).astype(np.uint8); ka,da=s.detectAndCompute(cv2.cvtColor(np.clip(base[...,:3],0,255).astype(np.uint8),6),m0); kb,db=s.detectAndCompute(cv2.cvtColor(n,6),None)
g=[x for x,y in cv2.BFMatcher().knnMatch(da,db,k=2) if x.distance<.75*y.distance]; A,i=cv2.estimateAffinePartial2D(np.float32([kb[x.trainIdx].pt for x in g]),np.float32([ka[x.queryIdx].pt for x in g]),ransacReprojThreshold=4)
pa=np.float32([ka[x.queryIdx].pt for x in g])[i[:,0]>0]; pb=np.float32([kb[x.trainIdx].pt for x in g])[i[:,0]>0]; r=pa-(pb@A[:,:2].T+A[:,2]); print('registered',A.round(4).tolist(),int(i.sum()),len(g),'px off: median %.2f, 95th %.2f'%(np.median(np.hypot(*r.T)),np.percentile(np.hypot(*r.T),95)))
MAG=(253,2,250); new=cv2.warpAffine(n,A,(W,H),flags=cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
# where the redrawn lines still lie a little beside the old ones: a soft field of small shifts takes them there
gr=np.mgrid[0:H,0:W].astype(np.float32); w8=np.zeros((H//8+1,W//8+1),np.float32); f8=np.zeros((H//8+1,W//8+1,2),np.float32); ix=(pa/8).astype(int); np.add.at(w8,(ix[:,1],ix[:,0]),1); np.add.at(f8,(ix[:,1],ix[:,0]),r)
b=cv2.GaussianBlur(w8,(0,0),7); F=cv2.GaussianBlur(f8,(0,0),7)/np.maximum(b,1e-3)[...,None]; F*=np.clip(b/.02,0,1)[...,None]; F=cv2.resize(F,(W,H),interpolation=cv2.INTER_CUBIC); print('bent by up to %.1f px'%np.abs(F).max())
new=cv2.remap(new,gr[1]-F[...,0],gr[0]-F[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
a,c=key(new,.06,.55); cc=cv2.connectedComponentsWithStats((a>.5).astype(np.uint8)); k=1+int(np.argmax(cc[2][1:,4])); a=a*(G((cc[1]==k).astype(np.float32),1.2)>.2); c=bleed(c,a)
# its colours to the old ones', broadly
both=((oa>.85)&(a>.98)).astype(np.float32); lo=lambda q,m,s:G(q*m[...,None],s)/np.maximum(G(m,s),1e-3)[...,None]; d=lo(base[...,:3]-c,both,60); b=G(both,60); d=pushpull(np.where(b[...,None]>.03,d,0).astype(np.float32),(b>.03).astype(np.float32)); print('colour off by',(base[...,:3]-c)[both>0].mean(0).round(1)); c=np.clip(c+G(d,40),0,255)
# the old paint as far as it is plainly there, the new from there on; the outline of the head and the shoulders stays the painting's own
yy,xx=np.mgrid[0:H,0:W].astype(np.float32); plain=((oa>.80)|((yy<760)&(xx>OX+210)&(xx<OX+OW-170))).astype(np.uint8); plain[:, :OX+200]=0; plain[:,OX+OW-160:]=0; plain[930:]=0; V=View('story'); far=cv2.resize(V.layers()['far'].astype(np.uint8),(3840,2160),interpolation=cv2.INTER_NEAREST)[Y0:Y0+H,X0:X0+W]>0; plain&=(D(far)>70); keep=ss(st(4,64,D(plain)+(yy<4)*0)); 
col=base[...,:3]*keep[...,None]+c*(1-keep[...,None]); al=a.copy(); up=ss(st(860,760,yy))*ss(st(OX+210,OX+290,xx))*ss(st(OX+OW-170,OX+OW-250,xx)); al=oa*up+a*(1-up)
# the air: what stands behind him, drawn broad, comes before him the lower he goes
S=cv2.imread(R+'up/story_sky.png').astype(np.float32); V=View('story'); far=cv2.resize(V.layers()['far'].astype(np.uint8),(3840,2160),interpolation=cv2.INTER_NEAREST)[Y0:Y0+H,X0:X0+W]>0; sk=S[Y0:Y0+H,X0:X0+W]; ok=((D(far)>24)&(yy<1330)).astype(np.float32)
air=pushpull(cv2.resize(sk*ok[...,None],(W//4,H//4),interpolation=cv2.INTER_AREA)/np.maximum(cv2.resize(ok,(W//4,H//4),interpolation=cv2.INTER_AREA),1e-3)[...,None],(cv2.resize(ok,(W//4,H//4),interpolation=cv2.INTER_AREA)>.5).astype(np.float32)); air=cv2.resize(cv2.GaussianBlur(air,(0,0),40),(W,H),interpolation=cv2.INTER_CUBIC); print('the air at rows 900 1200 1500',air[[900,1200,1500],1250].round(0).tolist())
haze=np.interp(yy[:,0],[640,860,1060,1260,1460,1668],[0,.05,.17,.33,.48,.60]).astype(np.float32); haze=cv2.GaussianBlur(haze[:,None],(1,0) if 0 else (1,151),40); col=col*(1-haze[...,None])+air*haze[...,None]
al=al*ss(st(H-6,H-70,yy)); out=np.dstack([col,al*255]); cv2.imwrite(R+'out/titan_full.png',np.clip(out+.5,0,255).astype(np.uint8)); np.save(R+'out/_titan_air.npy',air[::8,::8])
# as the Story view shows him at rest
P=cv2.imread(R+'out/story.png',-1).astype(np.float32); Q=S.copy(); q=Q[Y0:Y0+H,X0:X0+W]; q[:]=q*(1-al[...,None])+col*al[...,None]; be=P[...,3:]/255; Q=P[...,:3]*be+Q*(1-be); O=cv2.imread(R+'up/story.png')
cv2.imwrite(R+'shots/_titanbody.jpg',np.vstack([O,np.clip(Q,0,255).astype(np.uint8)])[::2,::2],[1,90]); sh=np.zeros((H,W,3),np.float32); sh[:]=(214,170,150); sh=sh*(1-al[...,None])+col*al[...,None]; cv2.imwrite(R+'shots/_titanbody_a.jpg',sh.astype(np.uint8)[::2,::2],[1,90])
