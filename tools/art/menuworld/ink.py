# ink.py : where the painter's own outline of the lantern, its table, the stool and the hanging lamp really runs in the Films painting: everything the wall and the floor can be followed to without crossing a dark line is
#   not the thing. painted(m): the thing as drawn, line and all, from the thing as built (m); shift(m): how far each pixel of the thing has to look inwards (or outwards) so that the painted line lies on the solid's own edge
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
T=92; el=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)); _im=[None]
def lum():
    if _im[0] is None: _im[0]=cv2.cvtColor(cv2.imread(R+'up/films.png'),cv2.COLOR_BGR2GRAY).astype(np.float32)
    return _im[0]
def painted(m,r=14,grow=8,t=T):
    ys,xs=np.nonzero(m); y0,y1,x0,x1=max(ys.min()-40,0),min(ys.max()+41,m.shape[0]),max(xs.min()-40,0),min(xs.max()+41,m.shape[1]); a=m[y0:y1,x0:x1]; l=lum()[y0:y1,x0:x1]; band=cv2.dilate((~a).astype(np.uint8),el(r))>0; free=band&(l>t); _,lb=cv2.connectedComponents(free.astype(np.uint8),connectivity=4)
    seed=np.unique(lb[(cv2.distanceTransform((~a).astype(np.uint8),cv2.DIST_L2,5)>9)&free]); S=~np.isin(lb,seed[seed>0])&(cv2.dilate(a.astype(np.uint8),el(grow))>0); S=cv2.morphologyEx(S.astype(np.uint8),cv2.MORPH_OPEN,np.ones((3,3),np.uint8))>0; o=np.zeros(m.shape,bool); o[y0:y1,x0:x1]=S; return o
def shift(m,far=7.,reach=18.):
    """dx, dy: from where a pixel of the thing lies to where its paint is to be read"""
    S=painted(m); sd=cv2.distanceTransform(S.astype(np.uint8),cv2.DIST_L2,5)-cv2.distanceTransform((~S).astype(np.uint8),cv2.DIST_L2,5); sd=np.where(sd>0,sd-.5,sd+.5); d,lb=cv2.distanceTransformWithLabels(m.astype(np.uint8),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); rim=m&(cv2.erode(m.astype(np.uint8),np.ones((3,3),np.uint8))==0)
    t=np.clip(-sd,-far,far); k=(rim&(np.abs(sd)<=far)).astype(np.float32); s=2.5; a,b=cv2.GaussianBlur(k,(0,0),s),cv2.GaussianBlur(k*t,(0,0),s); t=np.where(a>1e-3,b/np.maximum(a,1e-3),0)                   # softly along the edge
    out=np.flatnonzero(~m.ravel()); at=np.zeros(lb.max()+1,np.int64); at[lb.ravel()[out]]=out; q=at[lb]; t_=cv2.dilate(np.where(rim,t+100,0).astype(np.float32),np.ones((3,3),np.uint8))-100; near=np.where(t_>-99,t_,0).ravel()[q]        # each pixel's nearest way out, and how far the line was off there
    e=cv2.GaussianBlur(d,(0,0),1.2); gx,gy=cv2.Sobel(e,cv2.CV_32F,1,0,ksize=3),cv2.Sobel(e,cv2.CV_32F,0,1,ksize=3); g=np.maximum(np.hypot(gx,gy),1e-3); s=near*np.clip(1-(d-.5)/reach,0,1)*(d<reach)*m; s=cv2.GaussianBlur(s.astype(np.float32),(0,0),1.2)*m; return gx/g*s,gy/g*s,S
def outline(name):
    """the painted outline of a card of brass, its corners in the painting's pixels, from where it comes out from behind the box to where it goes back"""
    from eye import Eye,Page
    f=R+'cond/films_brass.npz'
    if not os.path.exists(f):                                             # which pixels were the lens's and the knob's before they were cut anew
        q=np.load(R+'grey/shell_before_lantern.npz'); pg=Page(); E=Eye('films',pg,{k:q[k] for k in('tri','v','group')},picture=False); v=q['v']; isl=q['island']; o={}
        for nm,lo,hi in(('lens',(4.33,3.22,-11.56),(4.73,3.46,-11.53)),('knob',(4.53,3.15,-11.531),(4.711,3.236,-11.52))): I=[i for i in np.unique(isl[q['tri']]) if (v[isl==i]>=np.array(lo)-1e-3).all() and (v[isl==i]<=np.array(hi)+1e-3).all()]; o[nm]=np.isin(E.I,I)
        np.savez_compressed(f,**o)
    m=np.load(f)[name]; m=cv2.morphologyEx(m.astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5),np.uint8))>0; ys,xs=np.nonzero(m); y0,y1,x0,x1=ys.min()-30,ys.max()+31,xs.min()-30,xs.max()+31; k=4
    big=cv2.resize(cv2.imread(R+'up/films.png')[y0:y1,x0:x1],None,fx=k,fy=k,interpolation=cv2.INTER_CUBIC); l=cv2.GaussianBlur(cv2.cvtColor(big,cv2.COLOR_BGR2GRAY).astype(np.float32),(0,0),1.5); a=cv2.resize(m[y0:y1,x0:x1].astype(np.uint8),None,fx=k,fy=k,interpolation=cv2.INTER_NEAREST)>0
    box_=np.zeros(a.shape,bool); xr=int((xs.max()-x0)*k) if name=='lens' else int((xs.max()-x0)*k); right=np.zeros(a.shape,bool); right[:,xr:]=True                    # past the box's edge nothing is asked
    band=(cv2.dilate((~a).astype(np.uint8),el(14*k//1))>0)&~right; free=band&(l>T); _,lb=cv2.connectedComponents(free.astype(np.uint8),connectivity=4); seed=np.unique(lb[(cv2.distanceTransform((~a).astype(np.uint8),cv2.DIST_L2,5)>7*k)&free]); S=~np.isin(lb,seed[seed>0])&(cv2.dilate(a.astype(np.uint8),el(5*k))>0)&~right
    S=cv2.morphologyEx(S.astype(np.uint8),cv2.MORPH_OPEN,el(5)); _,lb,st,_=cv2.connectedComponentsWithStats(S); S=(lb==1+st[1:,4].argmax()).astype(np.uint8); S=(cv2.GaussianBlur(S.astype(np.float32),(0,0),3.)>.5).astype(np.uint8); c=max(cv2.findContours(S,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)[0],key=cv2.contourArea); c=cv2.approxPolyDP(c,1.1,True)[:,0].astype(np.float64); c=(c+.5)/k-.5+[x0,y0]
    e=c[:,0]<c[:,0].min()+5.6; j=int(np.flatnonzero(e&~np.roll(e,-1))[-1])+1; c=np.roll(c,-j,0); return c[~np.roll(e,-j)]                                       # the box's own line is not the brass's: the outline begins and ends beside it
