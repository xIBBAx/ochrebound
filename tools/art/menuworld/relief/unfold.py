# unfold.py OUT.jpg px/m "ids O U V N x0 x1 y0 y1" ... : faces of the solid laid out flat, side by side, as the page has them. For my own eyes.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/relief')
from kit import *; import pagewall as PW
def wall_at(ids,d,name='w',group='loggia',pad=0.):
    """a wall over these pieces, square to the way they face (axis-parallel ones only)"""
    P=np.concatenate([np.array(PW.fit(i)[2:]) for i in ids]); lo,hi=P.min(0),P.max(0); ax=int(np.argmin(hi-lo)); q=np.load(R+'grey/shell.npz'); isl=q['island'][q['tri'][:,0]]; n=q['n'][q['tri'][isl==ids[0]][0,0]].astype(float); n=np.round(n); O=np.zeros(3); O[ax]=lo[ax]
    if ax==2: U=np.array([-np.sign(n[2]),0,0.])
    elif ax==0: U=np.array([0,0,np.sign(n[0])*1.])
    else: U=np.array([1.,0,0])
    V=np.array([0,1.,0]) if ax!=1 else np.array([0,0,1.]); a=P@U; b=P@V; x0,x1,y0,y1=a.min()-pad,a.max()+pad,b.min()-pad,b.max()+pad; W=Wall(name,np.zeros((int(round((y1-y0)*d)),int(round((x1-x0)*d)),3),np.float32),d,x0,y1,O,U=U,V=V,N=n,group=group); W.img,W.has=PW.onto(W,ids); W.clean=W.img.copy(); return W
if __name__=='__main__':
    out,d=sys.argv[1],float(sys.argv[2]); L=[]
    for a in sys.argv[3:]: W=wall_at([int(k) for k in a.split(',')],d); L.append(cv2.copyMakeBorder(W.img,0,0,0,24,cv2.BORDER_CONSTANT,value=(200,0,200))); print(a,'U',W.U,'V',W.V,'N',W.N,'x0 %.2f y1 %.2f'%(W.x0,W.y1),W.w,W.h)
    h=max(k.shape[0] for k in L); cv2.imwrite(out,np.hstack([cv2.copyMakeBorder(k,0,h-k.shape[0],0,0,cv2.BORDER_CONSTANT,value=(200,0,200)) for k in L]),[1,92])
