# roof.py : an eave of rolled tiles as it is painted square on: the wave of its front edge is read off the picture, the tiles run back up the slope behind it, and below it
#   there is what one sees from the street: the tiles' dark undersides, the board, the boarding behind it and the rafters' ends.
from kit import *
def wave(img,y0,y1,step=3,w=9.):
    """the bright rolled lip of the tiles, column by column: the brightest unbroken line between two rows"""
    L=cv2.cvtColor(np.clip(img,0,255).astype(np.uint8),cv2.COLOR_BGR2LAB)[...,0].astype(np.float32); L=G(L,1.); s=L-G(L,6.); s=s[y0:y1]; H,W_=s.shape; c=np.full((W_,H),-1e9,np.float32); b=np.zeros((W_,H),int); c[0]=s[:,0]
    for x in range(1,W_):
        best=np.full(H,-1e9,np.float32); arg=np.zeros(H,int)
        for d in range(-step,step+1):
            q=np.full(H,-1e9,np.float32); q[max(0,d):H+min(0,d)]=c[x-1][max(0,-d):H-max(0,d)]-(.35*abs(d))*w*.1; k=q>best; best[k]=q[k]; arg[k]=d
        c[x]=best+s[:,x]; b[x]=arg
    y=np.zeros(W_,int); y[-1]=int(c[-1].argmax())
    for x in range(W_-1,0,-1): y[x-1]=y[x]-b[x][y[x]]
    return nd.gaussian_filter1d(y.astype(float),1.2)+y0
def eave(M,W,src,line,top,board,rafters,x0,x1,over=.34,inset=.09,slope=.42,lip=(2.5,6),z_ref=None,eye=None,lift=0.,shift=None,ends=(True,True),step=5,res=1.,raft=(.15,.11),dark=.40,back=.0,below=True,tone=1.,courses=1,trim=(0.,0.)):
    """src: the picture the eave is painted in (its px are the wall's px), line: wave(); top: the row its tiles end at; board: the rows of the board below; rafters: their left and right ends (px).
    x0, x1: from where to where it runs (m). eye: the painter's; the eave keeps its place against the sky for him though it now stands out."""
    d=W.d; k=1.; ex,ey=0.,0.; src=src*np.asarray(tone,np.float32)
    if eye is not None: ez=(W.O[2]-eye[2]); k=(ez-over)/ez; ex,ey=eye[0],eye[1]
    X=np.unique(np.r_[np.arange(x0,x1,step/d),x1]); xs=(ex+(X-ex)/k if eye is not None else X); u=(xs-W.x0)*d; u=u if shift is None else u+shift; w_=src.shape[1]; q=np.abs(((u+w_) % (2*w_))-w_); u=np.clip(q,2,w_-3)      # past its ends the picture is turned over
    ly=np.interp(u,np.arange(len(line)),line); Y=lambda py:(lambda y:(ey+(y-ey)*k if eye is not None else y)+lift)(W.y1-py/d); n=len(X)
    P=lambda x,y,off:W.O+np.asarray(x,float).reshape(-1,1)*W.U+np.asarray(y,float).reshape(-1,1)*W.V+np.asarray(off,float).reshape(-1,1)*W.N
    a,b=int(max(u.min()-4,0)),int(min(u.max()+5,w_)); t0=max(int(top)-3,0); it=M.item(src[t0:int(board[1])+3,a:b],res=res); E,Up=Y(ly+lip[1]),Y(ly-lip[0]); strip=lambda i,j:np.r_[np.c_[i[:-1],i[1:],j[1:]],np.c_[i[:-1],j[1:],j[:-1]]]
    r0,r1=np.arange(n),np.arange(n,2*n); M.add(W,0,np.r_[P(X,Up,np.full(n,over)),P(X,E,np.full(n,over))],it,np.r_[np.c_[u-a,ly-lip[0]-t0],np.c_[u-a,ly+lip[1]-t0]],strip(r0,r1))      # the lip
    yt=Y(np.full(n,float(top))); run=np.maximum((yt-Up)/slope,.02); m=4; V,Q=[],[]                                                                                                           # the tiles, back up the slope
    cl=lambda x,q:np.clip(x,x0+trim[0]*np.asarray(q),x1-trim[1]*np.asarray(q))      # at a hip the slope ends on the line where it meets the other one
    for i in range(m+1): f=i/m; V.append(P(cl(X,run*f),Up+(yt-Up)*f,over-run*f)); Q.append(np.c_[u-a,(ly-lip[0])*(1-f)+top*f-t0])
    M.add(W,0,np.concatenate(V),it,np.concatenate(Q),np.concatenate([strip(r0+i*n,r1+i*n) for i in range(m)]))
    dx=float(np.mean(run))*.93                                                                                                                                                              # the courses above it, up the slope; at a hip each is so much shorter (trim)
    for j in range(1,courses):
        k_=(X>=x0+trim[0]*j*dx-1e-6)&(X<=x1-trim[1]*j*dx+1e-6)&(((np.arange(n)+j)%2==0)|(np.arange(n)==0)|(np.arange(n)==n-1)); i_=np.flatnonzero(k_); n_=len(i_)
        if n_<3: break
        wob=.006*np.sin(np.arange(n_)*.19+j*2.1); tn=[1.,.93,1.03,.96,1.01,.94][j%6]; itc=M.item(src[t0:int(ly.max()+lip[1])+3,a:b]*tn,res=res*(1. if j<2 else .7)); U_,Yt=Up[i_],yt[i_]; O_=over-j*dx; H_=j*dx*slope+.012*min(j,2)+wob; uu=u[i_]-a; q0=np.arange(n_)
        M.add(W,0,np.r_[P(X[i_],U_+H_,np.full(n_,O_)),P(X[i_],E[i_]+H_,np.full(n_,O_))],itc,np.r_[np.c_[uu,ly[i_]-lip[0]-t0],np.c_[uu,ly[i_]+lip[1]-t0]],strip(q0,q0+n_)); V,Q=[],[]
        for g_ in(0.,.5,1.): V.append(P(cl(X[i_],j*dx+run[i_]*g_),U_+(Yt-U_)*g_+H_,O_-run[i_]*g_)); Q.append(np.c_[uu,(ly[i_]-lip[0])*(1-g_)+top*g_-t0])
        M.add(W,0,np.concatenate(V),itc,np.concatenate(Q),np.concatenate([strip(q0+g_*n_,q0+(g_+1)*n_) for g_ in(0,1)])); M.add(W,0,np.r_[P(X[i_],E[i_]+H_,np.full(n_,O_)),P(cl(X[i_],j*dx+.12),E[i_]+H_+slope*.12-.01,np.full(n_,O_-.12))],M.item(src[int(np.median(ly)):int(np.median(ly))+6,a:b]*[.30,.20,.27],res=.5),np.r_[np.c_[uu,np.full(n_,1.)],np.c_[uu,np.full(n_,5.)]],strip(q0,q0+n_))
        lo_=np.minimum(Yt+(j-1)*dx*slope-.03,E[i_]+H_-.004); hol=np.stack([src[np.clip((ly+lip[1]+2+g_*(np.maximum(board[0]-ly-lip[1]-2,2)/6)).astype(int),0,src.shape[0]-1),u.astype(int)] for g_ in range(6)]); M.add(W,0,np.r_[P(X[i_],E[i_]+H_+.004,np.full(n_,O_-.03)),P(X[i_],lo_,np.full(n_,O_-.03))],M.item(hol*np.linspace(.42,.60,6)[:,None,None]),np.r_[np.c_[i_+.5,np.full(n_,.5)],np.c_[i_+.5,np.full(n_,5.5)]],strip(q0,q0+n_))      # what is dark under the crest of each course
    bd=over-inset; yb0,yb1=Y(board[0]),Y(board[1]); un=min(bd+.02,over)                                                                                                                    # under the lip, back to the board: the tiles' own hollow undersides, dark
    c=src[t0:int(board[1])+3,a:b]*np.linspace(.62,.62,1); lipimg=np.stack([cv2.remap(src,(u).astype(np.float32)[None],(ly+lip[1]-1.5-j*.8).astype(np.float32)[None],cv2.INTER_LINEAR)[0] for j in range(8)]); g=np.linspace(.62,.16,8)[:,None,None]; it2=M.item(lipimg*g*[1.10,.84,1.],res=1.); W2=len(u); back_=np.full(n,over-inset-.30)
    M.add(W,0,np.r_[P(X,E,np.full(n,over)),P(cl(X,inset+.30),E+slope*(inset+.30),back_)],it2,np.r_[np.c_[np.arange(n)+.5,np.full(n,.5)],np.c_[np.arange(n)+.5,np.full(n,7.5)]],strip(r0,r1))
    hollow=np.stack([src[np.clip((ly+lip[1]+2+j*(np.maximum(board[0]-ly-lip[1]-2,2)/8)).astype(int),0,src.shape[0]-1),u.astype(int)] for j in range(8)]); it3=M.item(hollow*np.linspace(.50,.62,8)[:,None,None]); M.add(W,0,np.r_[P(X,E+slope*(inset+.012),np.full(n,bd-.012)),P(X,np.full(n,yb0-.02),np.full(n,bd-.012))],it3,np.r_[np.c_[np.arange(n)+.5,np.full(n,.5)],np.c_[np.arange(n)+.5,np.full(n,7.5)]],strip(r0,r1))      # what closes the hollows, just behind the board
    # the board: front, underside; the boarding from it to the wall; the rafters below
    def plate(A,pic,tone=1.): h,w=pic.shape[:2]; M.add(W,0,np.array([W.O+p[0]*W.U+p[1]*W.V+p[2]*W.N for p in A]),M.item(pic*np.asarray(tone,np.float32),res=res),quad((0,0),(w,0),(w,h),(0,h)),[[0,1,2],[0,2,3]])
    bw=src[int(board[0]):int(board[1])+1]; ua,ub=(x0-W.x0)*d,(x1-W.x0)*d; ix=np.abs(((np.arange(int(ub-ua))+int(ua)+w_)%(2*w_))-w_).clip(0,w_-1); bw=bw[:,ix]; plate([(x0,yb0+.03,bd),(x1,yb0+.03,bd),(x1,yb1,bd),(x0,yb1,bd)],bw); plate([(x0,yb1,bd),(x1,yb1,bd),(x1,yb1,bd-.035),(x0,yb1,bd-.035)],bw[::-1][:max(4,int(.035*d))],shade([0,-1]))
    dp=int(max(bd*d,8)); ys=yb1+.012; wood=np.concatenate([np.concatenate([bw[2:-2],bw[2:-2][::-1]],0)]*(dp//max(2*(len(bw)-4),1)+1),0)[:dp].copy(); pl=max(int(.14*d),6)
    for j in range(0,dp,pl): wood[j:j+2]*=.45; wood[j:j+pl]*=.88+.18*((j//pl)%2)
    ao=np.linspace(1.,.55,dp)[:,None,None]
    if below: plate([(x0,ys,bd-.02),(x1,ys,bd-.02),(x1,ys+.03,-back),(x0,ys+.03,-back)],wood*dark*ao)
    for ra,rb,ry0,ry1 in rafters:
        cx=W.x0+(ra+rb)/2/d; cx=(ex+(cx-ex)*k) if eye is not None else cx; hw=raft[0]/2; 
        if cx-hw<x0 or cx+hw>x1: continue
        h=raft[1]; e=src[int(ry0):int(ry1),int(ra):int(rb)]; gr=wood[:max(8,int(raft[1]*d))]; y1_=ys+.004; y0_=y1_-h; f=bd-.05
        plate([(cx-hw,y1_,f),(cx+hw,y1_,f),(cx+hw,y0_,f),(cx-hw,y0_,f)],e); s=np.tile(e[:,-max(4,(rb-ra)//3):][:,::-1],(1,max(1,dp//max(4,(rb-ra)//3)),1))[:,:dp]
        plate([(cx+hw,y1_,f),(cx+hw,y1_+.02,0),(cx+hw,y0_+.02,0),(cx+hw,y0_,f)],s,np.array([.62,.60,.62])*1.05); plate([(cx-hw,y1_+.02,0),(cx-hw,y1_,f),(cx-hw,y0_,f),(cx-hw,y0_+.02,0)],s[:,::-1],np.array([.80,.80,.80])); un_=np.tile(e[-max(4,(ry1-ry0)//3):][::-1],(max(1,dp//max(4,(ry1-ry0)//3)),1,1))[:dp]; plate([(cx-hw,y0_,f),(cx+hw,y0_,f),(cx+hw,y0_+.02,0),(cx-hw,y0_+.02,0)],un_,np.array([.50,.47,.48]))
    for on,x,i,sd in((ends[0],x0,0,-1),(ends[1],x1,-1,1)):                                                                                                                                       # its ends: the cut edge of the tiles all the way up the slope in the lip's own paint, and below it the timber it lies on
        if not on: continue
        r_=float(run[i]); L_=int(max(r_*d,8)); th=.055; hb=int(max(th*d,6)); xs_=np.arange(4,len(line)-4); jj=np.linspace(-lip[0],lip[1]+1.5,hb); pr=np.stack([src[np.clip((line[xs_]+k).astype(int),0,src.shape[0]-1),xs_] for k in jj]); mid=np.median(pr,1,keepdims=True); st=np.arange(L_)+int(xs_[len(xs_)//3]); gr=pr[:,(st-xs_[0])%len(xs_)]; tb=(mid*.72+G(gr,1.)*.28)*shade([sd,.35])*np.linspace(1.02,.82,hb)[:,None,None]; tb[-2:]*=.5      # (the edge as it is painted on the whole eave, with a little of its own grain)
        def end(pts,pic,q): pts=np.array(pts,float); T=np.asarray(ec.triangulate_float64(pts,np.array([len(pts)],np.uint32))).reshape(-1,3); M.add(W,0,np.array([W.O+x*W.U+p[1]*W.V+p[0]*W.N for p in pts]),M.item(pic,res=res),q,T)
        a_,b_=(over,Up[i]),(over-r_,yt[i]); end([a_,b_,(b_[0],b_[1]-th),(a_[0],min(a_[1]-th,E[i]))],tb,quad((0,0),(L_,0),(L_,hb),(0,hb)))
        foot=[(bd,yb1),(0,ys+.03),(0,yt[i]-th) if b_[0]>=0 else (0,Up[i]+slope*over-th),(over-.012,min(a_[1]-th,E[i])),(bd,yb0)]; fp=np.array(foot); wd,hg=max(int(np.ptp(fp[:,0])*d),8)+2,max(int(np.ptp(fp[:,1])*d),8)+2; bk=np.concatenate([bw[2:-2],bw[2:-2][::-1]],0); tm=np.tile(bk,(hg//len(bk)+1,1,1))[:hg]; tm=tm[:,np.arange(wd)%tm.shape[1]]*shade([sd,-.1],.52,.5)*np.linspace(.55,1.,hg)[:,None,None]
        end(foot,tm,np.c_[(fp[:,0].max()-fp[:,0])*d+1,(fp[:,1].max()-fp[:,1])*d+1])
    return X,E,Up
