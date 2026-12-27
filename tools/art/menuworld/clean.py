# clean.py : the Story painting without what hangs on the house next door (hung.py cuts those from the painting as it was, up/story_hung.png).
#   concepts/out/story_clean.png is the same piece painted once more without them: laid onto the painting it came from, and let in only where
#   the hung things and their shadows' edges were. The street behind them is then real paint, at rest and in every turn.
# in/out: up/story.png, out/story.png, up/story_sky.png; cond/story.npz (what stands there without them)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
import shutil
X0,Y0,S=2250,906,1254; keep=R+'up/story_hung.png'
for a in('up/story','out/story','up/story_sky','cond/story'):
    e='.npz' if a[:4]=='cond' else '.png'
    if not os.path.exists(R+a+'_hung'+e): shutil.copy(R+a+e,R+a+'_hung'+e)
hm=cv2.imread(R+'out/hung_mask.png',0)[Y0:Y0+S,X0:X0+S]; new=cv2.imread(R+'concepts/out/story_clean.png'); old=cv2.imread(R+'out/story_hung.png')[Y0:Y0+S,X0:X0+S]; g=lambda i:cv2.cvtColor(i,cv2.COLOR_BGR2GRAY)
sf=cv2.SIFT_create(6000); k1,d1=sf.detectAndCompute(g(new),None); k2,d2=sf.detectAndCompute(g(old),(cv2.dilate(hm,np.ones((31,31)))<8).astype(np.uint8)*255)
m=[p for p,q in cv2.BFMatcher().knnMatch(d1,d2,k=2) if p.distance<.75*q.distance]; P=np.float32([k1[x.queryIdx].pt for x in m]); Q=np.float32([k2[x.trainIdx].pt for x in m]); H,ok=cv2.findHomography(P,Q,cv2.RANSAC,2.5); ok=ok.ravel()>0; print('matches',len(m),'on',ok.sum())
# what the plain fit leaves over, smooth: the matches say how far the paint sits off, near each place
r=Q[ok]-cv2.perspectiveTransform(P[ok][None],H)[0]; num=np.zeros((S,S,3),np.float32); x_=np.clip(Q[ok].astype(int),0,S-1); np.add.at(num,(x_[:,1],x_[:,0]),np.c_[r,np.ones(len(r))]); f=cv2.GaussianBlur(num,(0,0),38.); f=f[...,:2]/np.maximum(f[...,2:],1e-9)*np.clip(f[...,2:]/3e-5,0,1); print('left over px',np.round(np.percentile(np.hypot(*r.T),[50,95]),2),'field',np.round(np.abs(f).max(),2))
yy,xx=np.mgrid[0:S,0:S].astype(np.float32); at=np.stack([xx,yy],-1)-f; Hi=np.linalg.inv(H); w=at@Hi[:,:2].T+Hi[:,2]; new=cv2.remap(new,(w[...,0]/w[...,2]).astype(np.float32),(w[...,1]/w[...,2]).astype(np.float32),cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
# where to let it in: the hung things and a little round them; from there on along whatever the two do not agree about (a door frame half behind the awning), never into the ivy or beyond the wall
e=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)); core=cv2.dilate((hm>2).astype(np.uint8),e(5)); o=old.astype(np.float32); away=(cv2.dilate((hm>2).astype(np.uint8),e(25))==0)
tone=lambda i:cv2.GaussianBlur(i*away[...,None],(0,0),30)/np.maximum(cv2.GaussianBlur(away.astype(np.float32),(0,0),30),1e-3)[...,None]; new=np.clip(new+np.clip(tone(o)-tone(new),-14,14),0,255)      # the same light over it
df=cv2.GaussianBlur(np.abs(new-o).mean(-1),(0,0),2.); hsv=cv2.cvtColor(old,cv2.COLOR_BGR2HSV); leaf=cv2.morphologyEx(((hsv[...,0]>22)&(hsv[...,0]<45)&(hsv[...,1]>120)).astype(np.uint8),cv2.MORPH_OPEN,e(3)); leaf=cv2.dilate(leaf,e(7))
box=np.zeros((S,S),np.uint8); box[250:S,395:800]=1; grow=((df>9)&(box>0)&(leaf==0)).astype(np.uint8); n,l=cv2.connectedComponents(((grow>0)|(core>0)).astype(np.uint8)); hit=np.unique(l[core>0]); use=(np.isin(l,hit)&(l>0)).astype(np.uint8); use=cv2.morphologyEx(use,cv2.MORPH_CLOSE,e(9)); use=cv2.dilate(use,e(4)); use[(leaf>0)&(core==0)]=0
al=cv2.GaussianBlur(cv2.dilate(use,e(2)).astype(np.float32),(0,0),2.2)[...,None]; al=np.maximum(al,cv2.GaussianBlur(cv2.dilate(core,e(1)).astype(np.float32),(0,0),1.)[...,None]*(core[...,None]>0)); print('let in %.1f%% of the piece'%(100*al.mean()))
for a in('up/story','out/story','up/story_sky'):
    i=cv2.imread(R+a+'_hung.png',-1); p=i[Y0:Y0+S,X0:X0+S,:3].astype(np.float32); i[Y0:Y0+S,X0:X0+S,:3]=np.clip(p*(1-al)+new*al+.5,0,255)      # (its alpha says what stands before the sky: the lantern and the awning hung before the wall and the street, never before the open sky)
    cv2.imwrite(R+a+'.png',i)
    if a=='out/story': cv2.imwrite('/tmp/clean.png',np.hstack([old[...,:3],i[Y0:Y0+S,X0:X0+S,:3],np.clip(np.dstack([al*255]*3) if al.ndim==2 else np.repeat(al*255,3,2),0,255).astype(np.uint8)]))
# the same for the two balconies further up (hung_mask2.png): concepts/out/m_bal.png is that piece painted once more without them
Y2=120; hm2=cv2.imread(R+'out/hung_mask2.png',0)[Y2:Y2+S,X0:X0+S]; new=cv2.imread(R+'concepts/out/m_bal.png'); old=cv2.imread(R+'out/story.png')[Y2:Y2+S,X0:X0+S]
k1,d1=sf.detectAndCompute(g(new),None); k2,d2=sf.detectAndCompute(g(old),(cv2.dilate(hm2,np.ones((31,31)))<8).astype(np.uint8)*255)
m=[p for p,q in cv2.BFMatcher().knnMatch(d1,d2,k=2) if p.distance<.75*q.distance]; P=np.float32([k1[x.queryIdx].pt for x in m]); Q=np.float32([k2[x.trainIdx].pt for x in m]); H,ok=cv2.findHomography(P,Q,cv2.RANSAC,2.5); ok=ok.ravel()>0; print('balconies: matches',len(m),'on',ok.sum())
r=Q[ok]-cv2.perspectiveTransform(P[ok][None],H)[0]; num=np.zeros((S,S,3),np.float32); x_=np.clip(Q[ok].astype(int),0,S-1); np.add.at(num,(x_[:,1],x_[:,0]),np.c_[r,np.ones(len(r))]); f=cv2.GaussianBlur(num,(0,0),38.); f=f[...,:2]/np.maximum(f[...,2:],1e-9)*np.clip(f[...,2:]/3e-5,0,1); print('left over px',np.round(np.percentile(np.hypot(*r.T),[50,95]),2),'field',np.round(np.abs(f).max(),2))
at=np.stack([xx,yy],-1)-f; Hi=np.linalg.inv(H); w=at@Hi[:,:2].T+Hi[:,2]; new=cv2.remap(new,(w[...,0]/w[...,2]).astype(np.float32),(w[...,1]/w[...,2]).astype(np.float32),cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REPLICATE).astype(np.float32); o=old.astype(np.float32); whole=cv2.morphologyEx((hm2>2).astype(np.uint8),cv2.MORPH_CLOSE,e(16)); away=cv2.dilate(whole,e(14))==0
new=np.clip(new+np.clip(tone(o)-tone(new),-14,14),0,255); al2=cv2.GaussianBlur(cv2.dilate(whole,e(5)).astype(np.float32),(0,0),1.6)[...,None]; print('let in %.1f%% of the piece'%(100*al2.mean()))
edge=np.interp(np.arange(S),[517,700,900,1000,1080],[503,509,514,517,519]); lim=np.interp(np.arange(S),[540,560,640,760,830,900,1010,1030],[438,440,452,462,466,474,486,500])      # the wall's own edge; as far left as the balconies reached
for a in('up/story','out/story','up/story_sky'):
    i=cv2.imread(R+a+'.png',-1); p=i[Y2:Y2+S,X0:X0+S,:3].astype(np.float32); q_=p*(1-al2)+new*al2
    if a!='up/story':                                                     # the giant is not in these two: beside the wall there is only sky, carried on from next to it
        lm=np.where((yy<558)&(xx<475),449.,lim[:,None]); gx=np.where(xx<lm,xx,2*lm-xx).astype(np.float32); sky=cv2.remap(p,gx,yy,cv2.INTER_LINEAR); r=((yy>549)&(yy<962)&(xx>lim[:,None])&(xx<edge[:,None]-1)|(yy>542)&(yy<558)&(xx>450)&(xx<475)).astype(np.float32); r=cv2.GaussianBlur(r,(0,0),1.)[...,None]; q_=q_*(1-r)+sky*r
    i[Y2:Y2+S,X0:X0+S,:3]=np.clip(q_+.5,0,255); cv2.imwrite(R+a+'.png',i)
    if a=='out/story': cv2.imwrite('/tmp/clean2.png',np.hstack([old[400:1200,350:900,:3],i[Y2+400:Y2+1200,X0+350:X0+900,:3]]))
# what stands there: the painter's rays once more against the world without the block-out's lantern and awning
z=dict(np.load(R+'cond/story_hung.npz')); q=np.load(R+'grey/shell_cut.npz'); ms=[str(x) for x in q['mats']]; ctr=q['v'][q['tri']].mean(1); tm=np.array(ms)[q['mat']]; lo=lambda a,b_:((ctr>np.array(a))&(ctr<np.array(b_))).all(1)
hang=(q['group']==0)&(lo((13.35,2.70,-7.72),(15.26,3.70,-7.0))&np.isin(tm,('cloth','wood'))|lo((13.28,3.58,-7.72),(13.60,4.22,-7.26))&np.isin(tm,('dark','brass'))|lo((13.28,4.60,-7.72),(15.30,6.70,-7.20))&np.isin(tm,('stone','dark','wood'))|lo((28.9,4.65,-8.2),(34.1,4.90,-7.7))&(tm=='stone')); print('stand-ins',hang.sum())
V=View('story'); h,w=z['near'].shape; k=w/3840; x0,x1,y0,y1=int(2600*k),int(3080*k),int(300*k),int(1980*k); D=V.rays(w,h)[y0:y1,x0:x1].reshape(-1,3); T=q['v'][q['tri']].astype(np.float64)
def cast(tri):
    best=np.full(len(D),1e4); a=tri[:,0]; e1=tri[:,1]-a; e2=tri[:,2]-a; s=V.e-a; qv=np.cross(s,e1); t0=(e2*qv).sum(1)
    for i in range(0,len(D),1500):
        d=D[i:i+1500]; p=np.cross(d[:,None],e2[None]); det=(p*e1).sum(-1); f=1/np.where(np.abs(det)<1e-12,1e30,det); u=(p*s).sum(-1)*f; v=(d@qv.T)*f; t=t0*f; t=np.where((u>=-1e-6)&(v>=-1e-6)&(u+v<=1+1e-6)&(t>.02),t,1e4); best[i:i+1500]=t.min(1)
    return best.reshape(y1-y0,x1-x0).astype(np.float32)
near=(q['group']<2)&~hang; n=cast(T[near]); was=z['near'][y0:y1,x0:x1].astype(np.float32); wa=z['near_a'][y0:y1,x0:x1]>.5; m=cv2.dilate((cv2.resize(cv2.max(cv2.imread(R+'out/hung_mask.png',0),cv2.imread(R+'out/hung_mask2.png',0)),(w,h),interpolation=cv2.INTER_AREA)[y0:y1,x0:x1]>2).astype(np.uint8),e(3))>0
hb=cast(T[hang]); m|=cv2.dilate((hb<1e3).astype(np.uint8),e(2))>0; same=(~m)&wa&(n<1e3); print('elsewhere the two agree: median %.4f, p99 %.4f, seen by one only %.4f'%(*np.percentile(np.abs(n-was)[same]/was[same],[50,99]),((n<1e3)!=wa)[~m].mean()))
nn=z['near'].copy(); na=z['near_a'].copy(); nn[y0:y1,x0:x1][m]=np.where(n<1e3,n,z['near'].max())[m]; na[y0:y1,x0:x1][m]=(n<1e3)[m]; z['near'],z['near_a']=nn,na; np.savez_compressed(R+'cond/story.npz',**z); print('depth put right at',m.sum(),'points; open behind',((n>1e3)&m).sum())
v=np.clip((np.where(nn>1e3,60,nn)[y0:y1,x0:x1]-4)/40*255,0,255).astype(np.uint8); cv2.imwrite('/tmp/cleanz.png',cv2.applyColorMap(v,cv2.COLORMAP_TURBO))
