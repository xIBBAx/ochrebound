# storycrown.py (storyair.py) : the small arch at the Story painting's upper edge. The painter let it close just inside his frame; the solid arch, and the picture of the corner above it (upcorner.py),
#   close a hand's breadth further up. Where his frame ended in a turn, one arch stood in the other. The upper part of his is that picture now, laid into his frame from the solid, and lower down it is his again.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from upcorner import *
X0,X1,Y1=2900,3560,640                                                    # of the painting (px): the piece looked at
def crown(P):
    ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1)); q=np.load(R+'grey/shell.npz'); S,_=solid(q); V=View('story'); w,h=X1-X0,Y1; xs,ys=np.meshgrid(np.arange(X0,X1),np.arange(Y1)); xs,ys=xs.astype(np.float32),ys.astype(np.float32)
    # further down his joints and jambs stand a finger beside the picture's: it is drawn over to them where the two change places (LEFT: rows, the picture's jamb, his)
    pull=np.interp(ys,[0,240,330,420,Y1],[0,0,6,14,14]).astype(np.float32); sx=xs-pull
    d=np.stack([((sx+.5)/3840*2-1)*V.t*V.ar,(1-(ys+.5)/2160*2)*V.t,np.ones_like(sx)],-1).reshape(-1,3)@V.B.T; r=S.run(np.repeat(V.e[None].astype(np.float32),len(d),0),d.astype(np.float32),output=1); hit=r['primID'].astype(int)>=0; X=V.e+d*np.where(hit,r['tfar'],1)[:,None]
    N['upcorner']=EYE; E=View('upcorner'); u,v,z=E.project(X); D=X-E.e; L=np.linalg.norm(D,axis=1); o=S.run(np.repeat(E.e[None].astype(np.float32),len(D),0),(D/L[:,None]).astype(np.float32),dists=(L-.02).astype(np.float32),query='OCCLUDED')==-1; ok=(o&hit&(u>0)&(u<1)&(v>0)&(v<1)).reshape(h,w)
    im=cv2.imread(R+'gen/upcorner/laid.png'); a=cv2.remap(im,(u*W_-.5).astype(np.float32).reshape(h,w),(v*H_-.5).astype(np.float32).reshape(h,w),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); hole=cv2.dilate((~ok).astype(np.uint8),np.ones((3,3),np.uint8)); a=cv2.inpaint(a,hole,5,cv2.INPAINT_TELEA).astype(np.float32); s=P[:Y1,X0:X1,:3]
    ring=np.interp(ys,[0,30,155,245,300,Y1],[3216,3222,3266,3292,3300,3300]); m=(1-ss(-5,5,xs-ring))*(1-ss(250,350,ys))      # up to the ring's own outer line, where the two agree
    k=cv2.GaussianBlur(m.astype(np.float32),(0,0),1.); low=[cv2.GaussianBlur(z_,(0,0),40) for z_ in(s*1.,a)]; ab=a+(low[0]-low[1])*.6; return s,a,ab,k,ok
if __name__=='__main__':
    P=cv2.imread(R+'out/story.png',-1).astype(np.float32); s,a,ab,k,ok=crown(P); o=s*(1-k[...,None])+ab*k[...,None]; cv2.imwrite(R+'look/crown3.jpg',np.hstack([s,a,o]),[1,92])
GX,GY,GN=2700,-224,1024                                                   # the guide for the finishing hand: this square of the painting, with the crown of the arch above its edge
def guide():
    P=cv2.imread(R+'out/story.png',-1).astype(np.float32); s,a,ab,k,ok=crown(P); P[:Y1,X0:X1,:3]=s*(1-k[...,None])+ab*k[...,None]; o=np.zeros((GN,GN,3),np.float32); o[-GY:]=P[:GN+GY,GX:GX+GN,:3]
    q=np.load(R+'grey/shell.npz'); S,_=solid(q); V=View('story'); xs,ys=np.meshgrid(np.arange(GX,GX+GN),np.arange(GY,0)); d=np.stack([((xs+.5)/3840*2-1)*V.t*V.ar,(1-(ys+.5)/2160*2)*V.t,np.ones(xs.shape)],-1).reshape(-1,3)@V.B.T; r=S.run(np.repeat(V.e[None].astype(np.float32),len(d),0),d.astype(np.float32),output=1); hit=r['primID'].astype(int)>=0; X=V.e+d*np.where(hit,r['tfar'],1)[:,None]
    N['upcorner']=EYE; E=View('upcorner'); u,v,z=E.project(X); D=X-E.e; L=np.linalg.norm(D,axis=1); f=S.run(np.repeat(E.e[None].astype(np.float32),len(D),0),(D/L[:,None]).astype(np.float32),dists=(L-.02).astype(np.float32),query='OCCLUDED')==-1; ok=(f&hit&(u>0)&(u<1)&(v>0)&(v<1)).reshape(-GY,GN); im=cv2.imread(R+'gen/upcorner/laid.png'); a=cv2.remap(im,(u*W_-.5).astype(np.float32).reshape(-GY,GN),(v*H_-.5).astype(np.float32).reshape(-GY,GN),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
    o[:-GY]=a; w=np.ones((GN,GN),np.float32); w[:-GY]=cv2.erode(ok.astype(np.uint8),np.ones((3,3),np.uint8)); from eye import pushpull; o=pushpull(o,w); return np.clip(o+.5,0,255).astype(np.uint8)
if __name__=='__main__' and sys.argv[1:]==['guide']: cv2.imwrite(R+'gen/storycrown/in.png',guide())
ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
def picture():
    """the finished square, settled onto the guide. The slanting light band in its upper right is the finishing hand's own idea (in truth the next column's slab passes there, in front): filled with the shaded stones beside it"""
    o=cv2.imread(R+'gen/storycrown/laid.png').astype(np.float32); yy,xx=np.mgrid[0:GN,0:GN].astype(np.float32); x0=np.interp(yy,[0,130,250,275],[742,683,676,690]); x1=np.interp(yy,[0,130,250,275],[830,765,700,695]); m=((xx>x0)&(xx<x1)&(yy<262)).astype(np.float32); m=cv2.dilate(m,np.ones((9,9),np.uint8)); sh=np.interp(yy,[0,130,250,275],[108,92,40,40]).astype(np.float32); f=cv2.remap(o,xx-sh,yy+4,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT); k=cv2.GaussianBlur(m,(0,0),3)[...,None]; return o*(1-k)+f*k
def region():
    """where the finished picture counts (in the square's pixels): from the plaster left of the ring to the middle of the shaded stones right of it, down to the joint and the slab where the painter's own stones take over"""
    yy,xx=np.mgrid[0:GN,0:GN].astype(np.float32); a=np.interp(yy,[0,224,364,464,604,684,769],[262,262,264,272,295,305,312]); left=ss(-8,8,xx-a); b=np.interp(yy,[0,120,224,300,470],[724,694,694,742,790]); right=1-ss(-1,1,(xx-b)/np.interp(yy,[0,224,300,470],[8,8,42,46])); top=ss(6,60,yy)
    # its lower edge: the joint under the third stone (left), the boards' end (the opening), the upper edge of the slab over the capital (right)
    c=np.interp(xx,[290,545,560,620,642,1024],[766,766,745,735,522,440]); low=1-ss(-9,9,yy-c); return (left*right*top*low).astype(np.float32)
def compose(P):
    """(storyair.py, last) the finished arch into the Story painting, P in place"""
    o=picture()[-GY:]; k=region()[-GY:]; h=GN+GY; s=P[:h,GX:GX+GN,:3]; e=cv2.erode((region()[-GY:]>.02).astype(np.uint8),np.ones((3,3),np.uint8)).astype(np.float32); band=((k>.02)&(k<.98)).astype(np.float32); d=cv2.GaussianBlur((s-o)*band[...,None],(0,0),30)/np.maximum(cv2.GaussianBlur(band,(0,0),30),.02)[...,None]; d=np.clip(d,-14,14)*np.clip(cv2.GaussianBlur(band,(0,0),30)/.05,0,1)[...,None]
    P[:h,GX:GX+GN,:3]=s*(1-k[...,None])+(o+d)*k[...,None]; return P
def run(A,pg,q):
    """(after.py, last) the same picture onto the page, as the Story eye sees it: so the painting and what stands behind it are one, above its upper edge too"""
    from eye import Texels; N['upcorner']=EYE; E2=View('upcorner'); V=View('story'); S,_=solid(q); src=picture(); P_=compose(cv2.imread(R+'out/story.png',-1).astype(np.float32)); whole=src.copy(); whole[-GY:]=P_[:GN+GY,GX:GX+GN,:3]; M=region(); own=cv2.imread(R+'out/_up_own.png',0); xs,ys=np.meshgrid(np.arange(GX,GX+GN),np.arange(GY,GY+GN)); d=np.stack([((xs+.5)/3840*2-1)*V.t*V.ar,(1-(ys+.5)/2160*2)*V.t,np.ones(xs.shape)],-1).reshape(-1,3)@V.B.T; r=S.run(np.repeat(V.e[None].astype(np.float32),len(d),0),d.astype(np.float32),output=1); p=r['primID'].astype(int).reshape(GN,GN); z=np.where(p>=0,r['tfar'].reshape(GN,GN),1e3).astype(np.float32)
    # what lies further back beside a nearer edge takes no paint across that edge (from another eye it would stand on the wrong thing): there the picture is carried on from further in
    X0=(V.e+d*np.where(p.ravel()>=0,z.ravel(),0)[:,None]).reshape(GN,GN,3); room=(X0[...,0]>12.3)&(p>=0); big=np.ones((45,45),np.uint8); right_=np.arange(GN)[None]>430; put=lambda im,m,feed:(lambda a,k:im*(1-k)+a*k)(cv2.inpaint(np.clip(im+.5,0,255).astype(np.uint8),(m|~feed).astype(np.uint8),4,cv2.INPAINT_TELEA).astype(np.float32),cv2.GaussianBlur((m&right_).astype(np.float32),(0,0),.7)[...,None])
    edge=z>cv2.erode(z,big)*1.045; far=edge&~room; close=z*1.045<cv2.dilate(np.minimum(np.where(room,0,z),20),big); src=put(src,far,~close)      # the stones beside a nearer thing: from the stones
    inner=room&edge; keep=~(cv2.dilate(room.astype(np.uint8),np.ones((121,121),np.uint8))>0)|room; src=put(src,inner,keep)                                                  # what the opening shows: from what it shows
    deep=put(whole,inner,keep)                                             # (all the way down)
    yy,xx=np.mgrid[0:GN,0:GN].astype(np.float32); right=1-ss(-8,8,xx-np.interp(yy,[0,120,224,300,470],[760,760,760,760,790])); up=(yy<300).astype(np.float32); M=np.where(up>0,np.maximum(M,right*ss(6,60,yy)*(xx>600)),M).astype(np.float32); M[z<2.3]=0; tot=0      # (up to the next column's slab, which stands before it and keeps its own paint)
    for i in np.unique(pg.isl[q['tri'][np.unique(p[(p>=0)&(M>.05)]),0]]):
        T=Texels(pg,i); Xf=T.X.reshape(-1,3); u,v,zz=V.project(Xf); x,y=u*3840-GX,v*2160-GY; f=np.flatnonzero((zz>.05)&(x>1)&(x<GN-2)&(y>1)&(y<GN-2))
        if len(f)<8: continue
        D=Xf[f]-V.e; L=np.linalg.norm(D,axis=1); r=S.run(np.repeat(V.e[None].astype(np.float32),len(f),0),(D/L[:,None]).astype(np.float32),dists=(L-.02).astype(np.float32),query='OCCLUDED'); w=np.zeros(len(Xf),np.float32); g=f[r==-1]; w[g]=cv2.remap(M,x[g].astype(np.float32)[:,None]-.5,y[g].astype(np.float32)[:,None]-.5,cv2.INTER_LINEAR)[:,0]; sh=T.X.shape[:2]; w=cv2.GaussianBlur(w.reshape(sh),(0,0),.6)
        end=abs(float(Xf[:,0].mean())-12.37)<.004 and np.ptp(Xf[:,0])<.01; pic=deep if end else src           # the end wall of the room, seen through the opening: as the painter has it down there too
        if end: w=np.zeros(len(Xf),np.float32); w[g]=((x[g]>430)&(x[g]<800)&(z[np.clip(y[g].astype(int),0,GN-1),np.clip(x[g].astype(int),0,GN-1)]>3.5)).astype(np.float32)*ss(6,60,y[g])*(1-ss(900,1010,y[g])); w=cv2.GaussianBlur(w.reshape(sh),(0,0),.6)
        if (w>.5).sum()<8: continue
        x,y=(x-.5).reshape(sh),(y-.5).reshape(sh); gx=[np.gradient(z_,axis=1) if sh[1]>1 else z_*0 for z_ in(x,y)]; gy=[np.gradient(z_,axis=0) if sh[0]>1 else z_*0 for z_ in(x,y)]; new=np.zeros(sh+(3,),np.float32)
        for a_ in(-.375,-.125,.125,.375):
            for b_ in(-.375,-.125,.125,.375): new+=cv2.remap(pic,(x+a_*gx[0]+b_*gy[0]).astype(np.float32),(y+a_*gx[1]+b_*gy[1]).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)/16
        # what the jamb, the ring and the column hide from him goes on from what he shows: a forearm's length on the end wall, a hand's breadth elsewhere (unless the eye of upcorner.py sees it)
        far_=.30 if end else .10; hid=np.zeros(len(Xf),np.uint8); hid[f[r!=-1]]=1; D2=Xf-E2.e; L2=np.linalg.norm(D2,axis=1); r2=S.run(np.repeat(E2.e[None].astype(np.float32),len(Xf),0),(D2/L2[:,None]).astype(np.float32),dists=(L2-.02).astype(np.float32),query='OCCLUDED'); hid[(r2==-1)&(not end)]=0; hid=hid.reshape(sh)&(cv2.dilate((w>.5).astype(np.uint8),np.ones((int(far_*T.dens)|1,)*2,np.uint8))>0)&(w<=.5)
        if hid.any(): base=np.clip(A[T.sl]*(1-w[...,None])+new*w[...,None]+.5,0,255).astype(np.uint8); rim=cv2.dilate(hid,np.ones((3,3),np.uint8)); fil=cv2.inpaint(base,rim,5,cv2.INPAINT_TELEA).astype(np.float32); d_=cv2.distanceTransform((w<=.5).astype(np.uint8),cv2.DIST_L2,5)/T.dens; t_=(rim>0)*(1-ss(far_*.6,far_,d_)); A[T.sl]=np.clip(base*(1-t_[...,None])+fil*t_[...,None]+.5,0,255).astype(np.uint8); new=A[T.sl].astype(np.float32)
        A[T.sl]=np.clip(A[T.sl]*(1-w[...,None])+new*w[...,None]+.5,0,255).astype(np.uint8); tot+=int((w>.5).sum()); yy,xx=np.nonzero(w>.5); own[(yy+T.sl[0].start)//4,(xx+T.sl[1].start)//4]=255
    cv2.imwrite(R+'out/_up_own.png',own); print('storycrown: %d texels laid'%tot)
if __name__=='__main__' and sys.argv[1:]==['settle']:
    src=cv2.resize(cv2.imread(R+'gen/storycrown/out.png'),(GN,GN),interpolation=cv2.INTER_AREA); w=np.ones((GN,GN),np.float32); w[:236,640:]=0; w[330:600,450:640]=0; cv2.imwrite(R+'gen/storycrown/laid.png',settle(src,cv2.imread(R+'gen/storycrown/in.png'),w))
if __name__=='__main__' and sys.argv[1:]==['see']:
    P=cv2.imread(R+'out/_story_fresh_far.png' if os.path.exists(R+'out/_story_fresh_far.png') else R+'out/story.png',-1).astype(np.float32); a=P[:700,2850:3750,:3].copy(); compose(P); b=P[:700,2850:3750,:3]; k=region()[-GY:-GY+700,150:]; k=np.repeat(k[...,None],3,2)*255; cv2.imwrite(R+'look/crown8.jpg',np.hstack([a,b,k[:, :900]]),[1,94])
