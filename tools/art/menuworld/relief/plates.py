# plates.py : the street's four own sheets (L4) and what is known of them. plate(k) -> bgra; to street metres and back
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/relief')
import cv2,numpy as np
ART='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/'; PPU=219.2941; TOP=8.4807
FILES=[('L4.png',-.86),('Panel2/L4.png',14.11),('Panel3/L4.png',28.46),('Panel4/L4.png',40.95)]
_p={}
def plate(k):
    if k not in _p: _p[k]=cv2.imread(ART+FILES[k][0],-1)
    return _p[k]
def px(k,x,y): return (np.asarray(x)-FILES[k][1])*PPU,(TOP-np.asarray(y))*PPU
def m(k,u,v): return FILES[k][1]+np.asarray(u)/PPU,TOP-np.asarray(v)/PPU
def look(k,x0,x1,y0,y1,out,width=1900,grid=1.,polys=()):
    """a part of a sheet on grey, with metres written on it"""
    p=plate(k); a,b=px(k,x0,y1); c,d=px(k,x1,y0); a,b,c,d=[int(round(float(t))) for t in(a,b,c,d)]; a0,b0=max(a,0),max(b,0); q=p[b0:min(d,p.shape[0]),a0:min(c,p.shape[1])].astype(np.float32); al=q[...,3:]/255 if q.shape[2]==4 else 1.; q=q[...,:3]*al+np.float32([150,110,150])*(1-al); f=width/q.shape[1]; o=cv2.resize(q.clip(0,255).astype(np.uint8),None,fx=f,fy=f,interpolation=cv2.INTER_AREA if f<1 else cv2.INTER_CUBIC); X0,Y0=m(k,a0,b0)
    P=lambda x,y:(int((x-X0)*PPU*f),int((Y0-y)*PPU*f))
    x=np.ceil(X0/grid)*grid
    while x<X0+q.shape[1]/PPU: cv2.line(o,P(x,Y0),(P(x,Y0)[0],o.shape[0]),(255,255,255),1); cv2.putText(o,'%g'%x,(P(x,Y0)[0]+2,11),0,.42,(0,0,255),1); x+=grid
    y=np.ceil((Y0-q.shape[0]/PPU)/grid)*grid
    while y<Y0: cv2.line(o,(0,P(X0,y)[1]),(o.shape[1],P(X0,y)[1]),(255,255,255),1); cv2.putText(o,'%g'%y,(2,P(X0,y)[1]-2),0,.42,(0,0,255),1); y+=grid
    for n,g in polys: cv2.polylines(o,[np.int32([P(*t) for t in g])],True,(255,0,255),1); cv2.putText(o,n,P(*g[0]),0,.4,(255,0,255),1)
    cv2.imwrite(out,o,[1,90]); return o.shape
if __name__=='__main__': k,x0,x1,y0,y1=sys.argv[1:6]; print(look(int(k),float(x0),float(x1),float(y0),float(y1),sys.argv[6],int(sys.argv[7]) if len(sys.argv)>7 else 1900))
