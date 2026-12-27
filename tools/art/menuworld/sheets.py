# sheets.py : our own painted sheets laid on in metres, never stretched; every call gives the sheet's colour for texels at world places X (..., 3), softened to the page's density
from plane import *
_M={}
def _pic(n,crop=None):
    if (n,crop) not in _M:
        i=cv2.imread(R+f'up/sheet_{n}.png').astype(np.float32); i=i if crop is None else i[crop[0]:crop[1]]; _M[(n,crop)]=[i]
        while min(_M[(n,crop)][-1].shape[:2])>16: a=_M[(n,crop)][-1]; _M[(n,crop)].append(cv2.resize(a,(a.shape[1]//2,a.shape[0]//2),interpolation=cv2.INTER_AREA))
    return _M[(n,crop)]
def lay_on(n,a,b,mp,dens,crop=None,wrap=(True,True)):                    # a, b: metres across and down; mp: metres a pixel of the sheet; past its end it starts again (or, not wrap, runs back)
    P=_pic(n,crop); l=int(np.clip(np.round(np.log2(max(1/mp/dens,1))),0,len(P)-1)); i=P[l]; h,w=i.shape[:2]; k=mp*P[0].shape[1]/w; m=mp*P[0].shape[0]/h; f=lambda t,s,r:(t%s) if r else s-1-np.abs((t%(2*(s-1)))-(s-1)); x,y=f(a/k,w,wrap[0]),f(b/m,h,wrap[1]); p=np.pad(i,((2,2),(2,2),(0,0)),'wrap'); sh=x.shape; x,y=np.atleast_2d(x+1.5).astype(np.float32),np.atleast_2d(y+1.5).astype(np.float32); return cv2.remap(p,x,y,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).reshape(sh+(3,))
# the terracotta floor: its joints as the Films painting draws them (59 crossings measured, off by 1.4 cm at the median)
_U=(4.00493,1.94529,.05562,.00286,.00836,.01914); _V=(3.85787,.00612,-2.12562,.00973,-.0475,-.00804)
XE=3.3                                                                   # so far the painting's own measure goes; past it the last tile runs on and the rows lie straight
def cells(x,z):                                                          # tiles counted from the west and from the wall: a whole number is a joint
    f=lambda x,z:np.stack([np.ones_like(x),x,z,x*z,z*z,x*x],-1); a,b=np.minimum(x,XE)-2,z+11; F=f(a,b); d=np.maximum(x-XE,0); U=F@np.array(_U)+d*(_U[1]+_U[3]*b+2*_U[5]*(XE-2)); V=F@np.array(_V)+(_V[1]+_V[3]*b+2*_V[5]*(XE-2))*.8*(1-np.exp(-d/.8)); return U,V
def _which(i,j):                                                         # which tile of the sheet lies there: no row and no run of them ever comes back
    i,j=i.astype(np.int64),j.astype(np.int64); h=lambda a,b,c:((a*73856093)^(b*19349663)^(c*83492791))&0xffffffff
    k=(h(i,j,7)*2654435761>>13)&0xffff; c=(i*3+(k&1)+2*((k>>1)&1)*4)%8; r=(j*5+i*2+((k>>4)&3)*2)%8; return c,r
def floor(X,dens):
    U,V=cells(X[...,0],X[...,2]); c,r=_which(np.floor(U),np.floor(V)); t=5016/8.; return lay_on('floor2',(c+U%1)*t,(r+V%1)*t,1.,dens*.5/t)
_K={}
def painted(X,name='films',edge=.012):                                   # tiles the painting shows whole, frame and all: those stay as painted
    if name not in _K:
        x,z=np.meshgrid(np.arange(-1.5,13,.01),np.arange(-14.2,-8.3,.01)); u,v,d=View(name).project(np.stack([x,np.full_like(x,2.15),z],-1)); ok=(d>.03)&(u>edge)&(u<1-edge)&(v>edge)&(v<1-edge); U,V=cells(x,z); i,j=np.floor(U).astype(int)+8,np.floor(V).astype(int)+8; n=np.zeros((64,32)); m=n.copy(); np.add.at(n,(i.clip(0,63),j.clip(0,31)),1); np.add.at(m,(i.clip(0,63),j.clip(0,31)),ok); _K[name]=(m>=n-1)&(n>0)
    U,V=cells(X[...,0],X[...,2]); return _K[name][(np.floor(U).astype(int)+8).clip(0,63),(np.floor(V).astype(int)+8).clip(0,31)]
def plaster(X,n,dens,at=(0.,0.)): u=X[...,2] if abs(n[0])>.7 else X[...,0]; v=-X[...,1] if abs(n[1])<.7 else X[...,2]; return lay_on('plaster',u+at[0],v+at[1],2.4/2048,dens,wrap=(False,False))
def wood(along,across,wide,dens,plank=0,at=0.):                          # one plank of the sheet for a piece no wider than a plank
    h=2048/6; c=(int(h*plank+h*.05),int(h*(plank+1)-h*.05)); mp=max(wide/(c[1]-c[0]),.00088); return lay_on('wood',along+at,across,mp,dens,c,(False,False))
