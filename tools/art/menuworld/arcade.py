# arcade.py : the street's own bridge, carried on past the last house (x 61.93), and the valley through the gate
#   the front   : the last 11.338 m of the real plate (Panel4/L4.png), which join their own beginning best; openings from the game's own bridge band
#   the openings: 1 m of stone inside each (BridgeDepth.cs gives the real ones the same), its own patch of the same quoins, darker the deeper
#   the valley  : one painting, far behind the gate
from lib import *
A='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/'; K=8192/37.36; END=61.9285; S=11.338; TOP=1.90; W=2176; PPM=W/S; LAST=97.4; DEEP=1.0
lin=lambda c:np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4); srgb=lambda c:np.where(c<=.0031308,c*12.92,1.055*np.maximum(c,0)**(1/2.4)-.055)
def plate(x0,x1,y0,y1,w,h,im,ox,oy,kx,ky):                                  # a piece of an image in metres, resampled to w x h
    xs=((np.arange(w)+.5)/w*(x1-x0)+x0-ox)*kx-.5; ys=(oy-(y1-(np.arange(h)+.5)/h*(y1-y0)))*ky-.5; mx,my=np.meshgrid(xs.astype(np.float32),ys.astype(np.float32)); return cv2.remap(im,mx,my,cv2.INTER_CUBIC if kx/(w/(x1-x0))<1.3 else cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
def bleed(rgb,ok):
    out=rgb.astype(np.float32)*ok[...,None]; w=ok.astype(np.float32); cur=out.copy(); s=w>.5
    for r in(2,4,8,16,32,64):
        b=cv2.GaussianBlur(w,(0,0),r); q=cv2.GaussianBlur(out,(0,0),r)/np.maximum(b,1e-5)[...,None]; k=(~s)&(b>.02); cur[k]=q[k]; s|=k
    return cur
def daylight():                                                             # what the street's lights make of the plate, by day: measured on a capture of the street itself
    c=cv2.imread(R+'shots/Pe_street.jpg').astype(np.float32); L=cv2.imread(A+'Art/HeroFrame/Panel4/L4.png',-1); m=1280/13.5355; cx=55.16
    a=lambda x:int((x-cx)*m+640); b=lambda y:int(720-y*m); g=[]
    for x in np.arange(49.6,61.2,.4):
        for y in(1.15,1.3,1.62): p=c[b(y+.09):b(y-.09),a(x):a(x+.36)]; q=L[int((8.48-y-.09)*K):int((8.48-y+.09)*K),int((x-40.95)*K):int((x+.36-40.95)*K)]; g.append(((q[...,3]>250).mean(),lin(p.reshape(-1,3)/255).mean(0),lin(q[...,:3].reshape(-1,3)/255).mean(0)))
    P=np.array([q[1] for q in g if q[0]>.99]); Q=np.array([q[2] for q in g if q[0]>.99]); gain=(P*Q).sum(0)/(Q*Q).sum(0); print('the street lights its bridge by (b g r)',gain.round(3),'left over %.4f'%np.abs(P-Q*gain).mean()); return gain
def make(C=None,Z=None,V=None):
    L=cv2.imread(A+'Art/HeroFrame/Panel4/L4.png',-1); h=int(round(TOP*PPM)); x0=END-S; gain=daylight()
    p=plate(x0,END,0.0,TOP,W,h,L,40.95,8.48,K,K).astype(np.float32); back=plate(x0-.3,x0,0.0,TOP,int(round(.3*PPM)),h,L,40.95,8.48,K,K).astype(np.float32)
    band=cv2.imread(A+'Resources/Atmosphere/bridge_depth_2.png',-1)[...,3]; pb=22.8116; al=lambda a,b,w:plate(a,b,0.0,TOP,w,h,band,40.3721,1.35,band.shape[1]/pb,band.shape[0]/1.5).astype(np.float32)
    o=al(x0,END,W); ob=al(x0-.3,x0,back.shape[1]); ys=TOP-(np.arange(h)+.5)/PPM; hi=ys>1.2; o[hi]=255; ob[hi]=255
    lay=lambda q,a:np.where((q[...,3]>245)&(a>235),1,0).astype(np.uint8)
    p3=bleed(p[...,:3],cv2.erode(lay(p,o),np.ones((3,3)))); b3=bleed(back[...,:3],cv2.erode(lay(back,ob),np.ones((3,3))))
    w=back.shape[1]; t=np.clip((np.arange(w)+.5)/w*1.6-.3,0,1)[None,:,None]; t=t*t*(3-2*t); p3[:,-w:]=p3[:,-w:]*(1-t)+b3*t; o[:,-w:]=o[:,-w:]*(1-t[...,0])+ob*t[...,0]      # its end grows into its own beginning
    p3=srgb(lin(np.clip(p3,0,255)/255)*gain)*255; o=np.where(cv2.GaussianBlur(np.pad(np.where(o>127,255,0).astype(np.float32),((0,40),(0,0)),mode='edge'),(0,0),9)[:h]>127,255,0).astype(np.float32); a=np.clip((cv2.GaussianBlur(o,(0,0),1.3)-90)/75,0,1)      # no steps in the curve of an arch
    strip=np.dstack([p3,a*255])
    # stone for the inside of the openings: the quoins beside the bricked gate, laid along the arch in two rows
    q=plate(58.20,58.74,2.02,4.18,int(2.16*PPM),int(.5*PPM),cv2.rotate(L[int((8.48-4.18)*K):int((8.48-2.02)*K),int((58.20-40.95)*K):int((58.74-40.95)*K)],cv2.ROTATE_90_CLOCKWISE),0,0,1,1) if 0 else None
    c=L[int((8.48-4.17)*K):int((8.48-2.03)*K),int((58.21-40.95)*K):int((58.73-40.95)*K),:3]; c=cv2.rotate(c,cv2.ROTATE_90_CLOCKWISE); c=cv2.resize(c,(int(c.shape[1]*PPM/K),int(c.shape[0]*PPM/K)),interpolation=cv2.INTER_AREA).astype(np.float32); ph=int(DEEP*PPM); pw=int(5.2*PPM)
    row=np.concatenate([c,c[:,::-1],c,c[:,::-1]],1); r2=np.roll(row,int(.21*PPM),1)[::-1]; two=np.concatenate([row[:,:pw],r2[:,:pw]],0); two=cv2.resize(two,(pw,max(ph,two.shape[0])))[:ph]
    d=np.linspace(0,1,ph)[:,None,None]; shade=np.array([.50,.40,.42])*(1-d)+np.array([.27,.19,.20])*d; inner=srgb(lin(two/255)*gain*shade)*255                          # shadow, a little sky in it, darker the deeper
    val=cv2.imread(R+'concepts/out/valley.png'); val=val[int(.089*val.shape[0]):]; val=cv2.resize(val,(1024,int(round(1024*66.5/110))),interpolation=cv2.INTER_AREA).astype(np.float32); val=val*.9+np.array([236,214,196.])*.1      # some more air: it is far
    # where they stand
    first=[];last=[]; vh=val.shape[0]; zl,zr,yb,yt,xf=54.,-56.,-41.,25.5,420.; first.append(([np.array(q) for q in((xf,yb,zl),(xf,yt,zl),(xf,yt,zr),(xf,yb,zr))],[('valley',2,vh-2),('valley',2,2),('valley',1022,2),('valley',1022,vh-2)],np.array([-1.,0,0])))
    m=(a[:,:]<.5).astype(np.uint8); m[ys>1.25]=0; m=np.concatenate([m,m],1); n,lab,st,_=cv2.connectedComponentsWithStats(m,connectivity=4); ops=[]
    for i in range(1,n):
        X,Y,w_,h_,ar=st[i]
        if w_<.6*PPM or X==0 or X+w_>=2*W or X>=W: continue
        cs,_=cv2.findContours((lab==i).astype(np.uint8),cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE); k=max(cs,key=len)[:,0,:].astype(float); foot=Y+h_-1; k=k[k[:,1]<foot-1]; j=np.argmin(k[:,0]+(foot-k[:,1])*.0+np.where(k[:,1]>foot-4,0,1e6)); k=np.roll(k,-j,0)
        if k[len(k)//4,1]>k[0,1]-3 and k[len(k)//4,0]>k[0,0]+5: k=k[::-1]
        g=cv2.GaussianBlur(np.pad(k,((9,9),(0,0)),mode='edge').astype(np.float32),(1,0),0,sigmaY=3)[9:-9]; ap=cv2.approxPolyDP(g[:,None].astype(np.float32),1.2,False)[:,0]; ops.append(ap)
    reps=int(np.ceil((LAST-END)/S)); cnt=0
    for r in range(reps):
        for ap in ops:
            xs=END+r*S+ap[:,0]/PPM; yv=TOP-ap[:,1]/PPM
            if xs.max()>LAST: continue
            cnt+=1; ln=np.r_[0,np.cumsum(np.hypot(np.diff(xs),np.diff(yv)))]
            for i in range(len(xs)-1):
                P=[np.array(q) for q in((xs[i],yv[i],0.),(xs[i+1],yv[i+1],0.),(xs[i+1],yv[i+1],DEEP),(xs[i],yv[i],DEEP))]; first.append((P,[('inner',ln[i]*PPM+2,1),('inner',ln[i+1]*PPM+2,1),('inner',ln[i+1]*PPM+2,ph-1),('inner',ln[i]*PPM+2,ph-1)],np.array([0,-1.,0])))
        a0=END+r*S; a1=min(a0+S,LAST); e=(a1-a0)*PPM; g0=.35
        while a0<a1-1e-6:                                                    # in pieces no wider than 3 m, so the light on it is even
            b1=min(a0+3,a1); u0=(a0-END-r*S)*PPM; u1=(b1-END-r*S)*PPM; last.append(([np.array(q) for q in((a0,0,0.),(a0,TOP,0.),(b1,TOP,0.),(b1,0,0.))],[('strip',u0,h),('strip',u0,0),('strip',u1,0),('strip',u1,h)],np.array([0,0,-1.]))); a0=b1
    print('the bridge goes on: %d openings, longest arch %.2f m of 5.2'%(cnt,max(np.hypot(*np.diff(ap,axis=0).T).sum() for ap in ops)/PPM),strip.shape,inner.shape)
    return dict(first=first,last=last,strip=strip,inner=inner,valley=val,tuples=[('own',*x) for _,q,_ in first+last for x in q])
def sheet(top,X):                                                            # everything on one sheet, each piece with a rim of its own colour round it
    G=8; h=X['strip'].shape[0]; H0=top.shape[0]; y1=H0+G; y2=y1+h+2*G; need=y2+max(X['valley'].shape[0],X['inner'].shape[0]+(X['tile'].shape[0]+3*G if 'tile' in X else 0))+G; H=int(np.ceil(need/64)*64); o=np.zeros((H,top.shape[1],4),np.float32); o[...,3]=255; o[:H0,:,:3]=top; at={}
    def put(n,im,x,y):
        im=im if im.shape[2]==4 else np.dstack([im,np.full(im.shape[:2],255.)]); g=cv2.copyMakeBorder(im.astype(np.float32),G,G,G,G,cv2.BORDER_REPLICATE); x0,y0=x-G,y-G; sx=max(0,-x0); w=min(g.shape[1],o.shape[1]-x0); hh=min(g.shape[0],H-y0); o[y0:y0+hh,x0+sx:x0+w]=g[:hh,sx:w]; at[n]=(x,y)
    put('strip',X['strip'],0,y1); put('valley',X['valley'],0+G,y2); ix=G+X['valley'].shape[1]+3*G; put('inner',X['inner'],ix,y2); iy=y2+X['inner'].shape[0]+2*G; assert 'tile' not in X or iy+X['tile'].shape[0]+G<=H,(iy,X['tile'].shape,H)
    if 'tile' in X: put('tile',X['tile'],ix,iy)
    print('sheet',o.shape,at); return np.clip(o+.5,0,255).astype(np.uint8),at
