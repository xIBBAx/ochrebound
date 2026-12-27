# arris.py (after.py) : the outer hand's breadth of two piers, where the picture of one wall had ended before the wall did and another one's paint stood: the pier's own plaster and stone go on to the edge
from masonry import *
ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1))
def mirror(P,e,X,Y): return look(e,((X-P.a0)*P.PM-.5).astype(np.float32),((P.b1-Y)*P.PM-.5).astype(np.float32))
def rim(d,X,k=.42,s=.0032): d=np.maximum(d+(noise(X,24,1)-.5)*.006,0); return (1+.05*np.exp(-((d-.011)/.007)**2)-k*(.55+.45*noise(X,13,6))*np.exp(-(d/s)**2))[...,None]
def run(A,pg,q):
    # the third pier's face to the room (z -8.35)
    P=Plane(pg,2,-8.35,5.62,6.07,3.04,4.37,1000,tol=.004); e=P.read(A); x,y=P.A,P.B; X=np.stack([x,y,np.full_like(x,-8.35)],-1)
    w=ss(5.775,5.735,x)*ss(4.215,4.240,y); c=e*(1-w[...,None])+mirror(P,e,x,2*4.228-y)*(1-.50*np.exp(-np.maximum(4.37-y,0)/.030))[...,None]*w[...,None]                                         # a dark square with a violet smudge under the capital
    l=ss(5.670,5.660,x)*ss(3.90,3.84,y); r=ss(6.008,6.020,x)*ss(3.32,3.24,y); d=mirror(P,c,np.where(x<5.8,5.668+(5.668-x)*1.9,2*6.010-x),y); w=np.maximum(l,r)[...,None]; c=c*(1-w)+d*w       # four centimetres on the left, five on the right
    c=c*rim(np.minimum(x-5.62,6.07-x),X); P.write(A,c.astype(np.float32),np.ones_like(x))
    # the last pier, seen from the Story: its capital's side to the street, and the stone that stands on it
    P=Plane(pg,2,-7.79,11.86,12.37,4.23,4.55,700,tol=.004); e=P.read(A); x,y=P.A,P.B; w=ss(12.145,12.165,x)[...,None]; c=e*(1-w)+mirror(P,e,2*12.155-x,y)*w; w=(ss(11.955,11.985,x)*ss(12.36,12.33,x)*ss(4.312,4.300,y))[...,None]; P.write(A,(c*(1-w)+mirror(P,c,x,4.306+(4.306-y)*.7)*w).astype(np.float32),np.ones_like(x))
    P=Plane(pg,2,-7.85,11.92,12.37,4.55,5.05,700,tol=.004); e=P.read(A); x,y=P.A,P.B; at=4.575+(x-11.92)*.305+.036; w=ss(.012,-.004,y-at); c=e*(1-w[...,None])+mirror(P,e,x,np.minimum(2*at-y,5.03))*w[...,None]; c=c*(1-.45*np.exp(-np.maximum(y-4.55,0)/.014))[...,None]; P.write(A,c.astype(np.float32),ss(4.86,4.80,y).astype(np.float32))
    print('arris: the third and the last pier go on to their edges')
