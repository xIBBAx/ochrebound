# masks.py : rough outlines of named things in a picture by SAM 2.1 (boxes and points in the picture's own pixels), each asked on a window of its own so that it is seen large
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools','/mnt/d/ochrebound/tools/art']
import numpy as np, cv2
from plate_layers import Sam
def ask(img,things,pad=.35,least=512):
    """things: {name: (x0,y0,x1,y1,[(px,py) in],[(px,py) out])} -> {name: bool mask of the whole picture}"""
    H,W=img.shape[:2]; o={}; cache={}
    for n,t in things.items():
        x0,y0,x1,y1=t[:4]; inn=t[4] if len(t)>4 else []; out=t[5] if len(t)>5 else []; s=max(x1-x0,y1-y0)*(1+2*pad); s=int(min(max(s,least),H,W)); cx,cy=(x0+x1)/2,(y0+y1)/2; a=int(np.clip(cx-s/2,0,W-s)); b=int(np.clip(cy-s/2,0,H-s)); a-=a%64; b-=b%64; key=(a,b,s)
        if key not in cache: cache.clear(); cache[key]=Sam(cv2.cvtColor(img[b:b+s,a:a+s],cv2.COLOR_BGR2RGB))
        m=cache[key].mask([x0-a,y0-b,x1-a,y1-b],[(p[0]-a,p[1]-b) for p in inn+out] or None,[1]*len(inn)+[0]*len(out) or None); f=np.zeros((H,W),bool); f[b:b+s,a:a+s]=m[:f[b:b+s,a:a+s].shape[0],:f[b:b+s,a:a+s].shape[1]]>0; o[n]=f; print('%-14s %7d px, box %d %d %d %d'%(n,f.sum(),*[int(v) for v in(np.nonzero(f)[1].min(),np.nonzero(f)[0].min(),np.nonzero(f)[1].max(),np.nonzero(f)[0].max())]) if f.any() else n+' nothing',flush=True)
    return o
if __name__=='__main__':
    R='/mnt/d/ochrebound-handoff/menu360/'; im=cv2.imread(R+'up/row.png')
    T={'c1':(47,792,150,938,[(75,880)],[(190,860)]),'c2':(122,795,265,916),'c3':(266,815,405,941),'c4':(413,826,590,1028),'c5':(602,810,792,982),'c6':(797,768,921,898),'bowl':(58,1322,405,1462),'bush':(0,1055,520,1340),'tree':(825,570,1295,1450),'bench':(1158,1298,1558,1448),'pot':(1793,538,1891,572),'flowers':(1768,458,1928,552),'shl':(1678,312,1757,572),'shr':(1927,312,2005,570)}
    m=ask(im,T); v=im.copy().astype(np.float32); g=np.random.default_rng(3)
    for n,k in m.items(): v[k]=v[k]*.45+g.uniform(0,255,3)*.55
    cv2.imwrite('/tmp/w/sam1.jpg',np.clip(v[500:1500,0:2060],0,255).astype(np.uint8),[1,88])
