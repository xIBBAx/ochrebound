# titan.py : the Titan as a thing of his own. He is the painting's own giant wherever the painting shows him; the shoulders the tree and
# the eaves hide, and the sky he stands before, are painted for it (concepts/out/titan.png, sky_t.png).
#   out/titan.png   1888 x 1260 rgba, the Story painting's own frame from (1370, 40) of 3840 x 2160
#   up/story_sky.png the Story painting without him (and without leaves and birds before the sky), up/story_sky_ok.png where that holds
import sys; sys.argv=['x']; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from key import *; from lib import *; import subprocess
X0,Y0,CW,CH=1370,40,1888,1260; st=lambda a,b,v:np.clip((v-a)/(b-a),0,1); ss=lambda t:t*t*(3-2*t)
def up(n,w,h):
    d=R+f'up/{n}_x.png'
    if not os.path.exists(d) or os.path.getmtime(d)<os.path.getmtime(R+f'concepts/out/{n}.png'): subprocess.run([sys.executable,R+'tools/upscale.py',R+f'concepts/out/{n}.png',d,str(w),str(h)],check=True)
    return cv2.imread(d)
S=cv2.imread(R+'up/story.png'); p=S[Y0:Y0+CH,X0:X0+CW].astype(np.float32); W2,H2=1890,1260
def reg(a,b,ma=None):                                                      # b onto a
    s=cv2.SIFT_create(9000); ka,da=s.detectAndCompute(cv2.cvtColor(a.astype(np.uint8),6),ma); kb,db=s.detectAndCompute(cv2.cvtColor(b,6),None); g=[x for x,y in cv2.BFMatcher().knnMatch(da,db,k=2) if x.distance<.75*y.distance]
    A,i=cv2.estimateAffinePartial2D(np.float32([kb[x.trainIdx].pt for x in g]),np.float32([ka[x.queryIdx].pt for x in g]),ransacReprojThreshold=4); print('registered',A.round(4).tolist(),int(i.sum()),len(g)); return cv2.warpAffine(b,A,(a.shape[1],a.shape[0]),flags=cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
gen=reg(p,up('titan',W2,H2)); sky=reg(p,up('sky_t',W2,H2)).astype(np.float32)
a,g=key(gen,.06,.55); big=cv2.connectedComponentsWithStats((a>.5).astype(np.uint8)); k=1+int(np.argmax(big[2][1:,4])); a*=cv2.GaussianBlur((big[1]==k).astype(np.float32),(0,0),1.2)>.2; g=bleed(g,a)
V=View('story'); L=V.layers(); far=cv2.resize(L['far'].astype(np.uint8),(3840,2160),interpolation=cv2.INTER_NEAREST)[Y0:Y0+CH,X0:X0+CW]; d=cv2.distanceTransform(far,cv2.DIST_L2,5)
leaf=cv2.imread(R+'cond/story_leaf.png',0)[Y0:Y0+CH,X0:X0+CW]; d2=cv2.distanceTransform((leaf<8).astype(np.uint8),cv2.DIST_L2,5); see=ss(st(14,60,d))*ss(st(10,40,d2))      # where the painting itself shows him
# colour of the new paint to the old one's, where both show him
yy,xx=np.mgrid[0:CH,0:CW]; w=(see>.9)&(a>.98)&(yy<820); D=np.zeros_like(g); lo=lambda q,m,s:cv2.GaussianBlur(q*m[...,None],(0,0),s)/np.maximum(cv2.GaussianBlur(m,(0,0),s),1e-3)[...,None]
w=w.astype(np.float32); D=lo(p-g,w,60); b=cv2.GaussianBlur(w,(0,0),60); D=np.where(b[...,None]>.02,D,(p-g)[w>0].mean(0)); print('colour off by',(p-g)[w>0].mean(0).round(1)); g=np.clip(g+cv2.GaussianBlur(D,(0,0),30),0,255)
# the mist he stands in: how much of him each row of the painting still shows over the clean sky
row=[]
for y in range(CH):
    m=(see[y]>.9)&(a[y]>.98)
    if m.sum()<60: row.append(np.nan); continue
    u=(g-sky)[y][m]; t=(p-sky)[y][m]; row.append((u*t).sum()/max((u*u).sum(),1))
row=np.array(row); ok=~np.isnan(row); f=np.interp(np.arange(CH),np.flatnonzero(ok),row[ok]); f=cv2.GaussianBlur(f.astype(np.float32)[:,None],(1,0) if 0 else (1,61),14)[:,0]; print('he shows, by row',[(y,round(float(f[y]),2)) for y in range(500,CH,70)])
from scipy.optimize import curve_fit                                       # one smooth fall, not the rows' own noise: a step across his chest would show
yo=np.flatnonzero(ok); (y0,s0),_=curve_fit(lambda y,y0,s:1/(1+np.exp((y-y0)/s)),yo[yo>500],np.clip(row[yo[yo>500]],0,1),p0=(1080,60)); f=1/(1+np.exp((np.arange(CH)-y0)/s0)); f=np.minimum(1,f/f[600]); print('the mist: half at row %.0f, over %.0f rows; worst row off by %.3f'%(y0,s0,np.abs(f[yo[yo>500]]-row[yo[yo>500]]).max())); f*=ss(st(CH-10,CH-190,np.arange(CH))); al=a*f[:,None]*ss(st(0,190,xx))*ss(st(0,150,CW-1-xx))
c=(p-(1-f[:,None,None])*sky)/np.maximum(f,.25)[:,None,None]; mix=(see*(a>.9)*(f[:,None]>.55))[...,None]; mix=cv2.GaussianBlur(mix,(0,0),6)[...,None]*(a>.9)[...,None]; col=np.clip(c,0,255)*mix+g*(1-mix)
# his outline as the painting has it: right on the edge the painting's own pixels, sky and all, would be a halo against another cloud
cv2.imwrite(R+'out/titan_raw.png',np.dstack([np.clip(col+.5,0,255),al*255+.5]).astype(np.uint8))
full=S.astype(np.float32); arch=1-ss(st(-2,14,cv2.distanceTransform((cv2.dilate(L['near'].astype(np.uint8)|L['ext'].astype(np.uint8)*0,np.ones((3,3))) if 0 else 1-cv2.resize((L['near']|(L['ext']&(V.depth()['ext']>20))|L['live']).astype(np.uint8),(3840,2160),interpolation=cv2.INTER_NEAREST)[Y0:Y0+CH,X0:X0+CW]),cv2.DIST_L2,5)-14))
fr=ss(st(0,60,np.minimum(np.minimum(xx,CW-1-xx),np.minimum(yy,CH-1-yy)+ (yy<60)*60))); okk=(1-arch)*fr; q=full[Y0:Y0+CH,X0:X0+CW]; near_him=ss(st(0,1,cv2.GaussianBlur(cv2.dilate((a>.02).astype(np.float32),np.ones((41,41))),(0,0),16)*1.4)); bird=cv2.GaussianBlur(cv2.dilate(((np.abs(p-sky).mean(-1)>26)&(see>.5)&(a<.02)).astype(np.float32),np.ones((9,9))),(0,0),3); use=np.maximum(near_him,np.clip(bird*1.5,0,1)); use=np.maximum(use,ss(st(40,12,d2)))
q[:]=q*(1-(use*okk)[...,None])+sky*(use*okk)[...,None]; cv2.imwrite(R+'up/story_sky.png',np.clip(full+.5,0,255).astype(np.uint8)); z=np.zeros((2160,3840),np.uint8); z[Y0:Y0+CH,X0:X0+CW]=(okk*np.maximum(use,0)*255).astype(np.uint8); cv2.imwrite(R+'up/story_sky_ok.png',z)
o=lambda bgc:col*al[...,None]+bgc*(1-al[...,None]); e=np.abs(o(sky)-p).mean(-1)*see; print('he and the sky against the painting: mean difference %.2f levels'%(e[see>.5].mean()))
sh=np.roll(sky,120,1); cv2.imwrite(R+'shots/_ti.jpg',np.vstack([np.hstack([p,o(sky)]),np.hstack([o(sh),np.dstack([al*255]*3)])])[::2,::2],[1,88])
