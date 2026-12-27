# terracetown.py : the town below the High Parapet is painted on one plate, and where the great bridge's piers stood in the picture the plate has
# straight-sided holes the width of a pier. From the street camera a pier fills each. Turned, the pier has moved on and the holes stand open.
# This paints what goes on across them (LaMa, on the plate over the haze behind it) and writes only that, for one small sprite before the plate.
import cv2, numpy as np, sys, json
sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools'); import lama
R='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/vista/'; O='/mnt/d/ochrebound-handoff/menu360/agents/_mine/terrace/'
X0,Y0,X1,Y1=2950,380,4650,980
a=cv2.imread(R+'parapet.png',-1)[Y0:Y1,X0:X1]; al=a[...,3:4]/255.
haze=np.array((214,196,176.)); H,W=al.shape[:2]
img=(a[...,:3]*al+haze*(1-al)+.5).astype(np.uint8)
yy,xx=np.mgrid[0:H,0:W].astype(np.float32)
def bump(x,seed,big):   # a tree line: round crowns of three sizes, never a wave
    r=np.random.default_rng(seed); y=np.zeros_like(x)-99.
    for w,h,n in ((46,22,9),(28,14,14),(16,8,20)):
        for c in r.uniform(x.min()-20,x.max()+20,n):
            k=np.clip(1-((x-c)/(w*.5*r.uniform(.8,1.25)))**2,0,1); y=np.maximum(y,np.sqrt(k)*h*r.uniform(.6,1)*big-h*.35)
    return y
# each hole: its left and right side in the picture's own columns, the tree line across it (left height, right height), how far down it reaches
holes=[dict(x=(628,796),top=(104,96),foot=425,seed=3),dict(x=(1158,1340),top=(128,112),foot=345,seed=8)]
fillm=np.zeros((H,W),bool); shape=np.zeros((H,W),np.float32)
for h in holes:
    x0,x1=h['x']; xs=np.arange(x0,x1).astype(np.float32); t=(xs-x0)/(x1-x0); line=h['top'][0]*(1-t)+h['top'][1]*t+10*np.sin(t*np.pi)-bump(xs,h['seed'],1.)
    for x,y in zip(range(x0,x1),line):
        shape[:,x]=np.clip(np.arange(H)-y+.5,0,1)*(np.arange(H)<h['foot'])
    m=(xx>=x0)&(xx<x1)&(yy>min(h['top'])-34)&(yy<h['foot']); solid=al[...,0]>.5
    # keep what is good paint: only the open hole and a hand's breadth of the pier's own shade along its sides is painted anew
    open_=cv2.dilate((m&~solid).astype(np.uint8),np.ones((3,33),np.uint8))>0
    fillm|=m&(open_|((xx<x0+34)&(yy<h['foot']-10)&m&(x0<700)))
# and the block of trees that ends straight up beside the dovecote: its hill comes down behind that roof
R1=(196,326); xs=np.arange(*R1).astype(np.float32); t=(xs-R1[0])/(R1[1]-R1[0]); line=np.maximum(232-142*np.power(t,.8)-bump(xs,11,1.7)+6,np.where(xs>300,94,0))
roof=al[...,0]>.5
for x,y in zip(range(*R1),line):
    col=np.where(roof[:,x]&(np.arange(H)>150))[0]; foot=(col[0] if len(col) else 330)+3
    if x>=316: foot=330
    shape[:,x]=np.maximum(shape[:,x],np.clip(np.arange(H)-y+.5,0,1)*(np.arange(H)<foot)); fillm[max(int(y)-22,0):foot,x]|=~roof[max(int(y)-22,0):foot,x]|(x>=316)
cv2.imwrite(O+'mask.png',fillm.astype(np.uint8)*255)
out=img.copy()
n,lab=cv2.connectedComponents(fillm.astype(np.uint8))
for i in range(1,n):
    if (lab==i).sum()<200: continue
    out=lama.fill(out,lab==i,pad=.9,grow=2)
# the filled places are a little soft: they take the brush of the town beside them (its fine detail only, seen in a mirror and faint)
f=out.astype(np.float32); hp=img.astype(np.float32)-cv2.GaussianBlur(img.astype(np.float32),(0,0),7)
good=cv2.erode((al[...,0]>.99).astype(np.uint8),np.ones((15,15),np.uint8)).astype(np.float32); hp*=cv2.GaussianBlur(good,(0,0),3)[...,None]
for (x0,x1),src in (((628,796),(1000,1168)),((1158,1340),(960,1142)),((196,330),(500,634))):
    g=np.zeros_like(f); g[:,x0:x1]=hp[:,src[0]:src[1]][:,::-1]; w=cv2.GaussianBlur(fillm.astype(np.float32),(0,0),5)[...,None]*fillm[...,None]*np.clip((300-yy)/40,0,1)[...,None]; f+=g*w*.75      # (below that the oak stands in the source)
f=np.clip(f,0,255)
# what is written: the new paint, and a hand's breadth over the good paint at its sides, soft
near=cv2.GaussianBlur(cv2.dilate(fillm.astype(np.uint8),np.ones((9,9),np.uint8)).astype(np.float32),(0,0),3.0); core=fillm.astype(np.float32)
top_=np.maximum(shape,0); inside=np.where(fillm,1.,np.clip(near*1.2-.1,0,1)*(al[...,0]))
alpha=np.where(fillm,top_,inside*((shape>0)|(al[...,0]>.5)))
cypress=np.zeros((H,W),bool)       # the two cypresses and the oak stand before all of it: their paint stays
hsv=cv2.cvtColor(img,cv2.COLOR_BGR2HSV); 
alpha=np.clip(alpha,0,1); ys,xs_=np.nonzero(alpha>.004); y0,y1,x0,x1=ys.min(),ys.max()+1,xs_.min(),xs_.max()+1; x0-=x0%4; y0-=y0%4; x1+=-(x1-x0)%4; y1+=-(y1-y0)%4
rgb=f.copy(); bad=(alpha<.004).astype(np.uint8); rgb=cv2.inpaint(rgb.astype(np.uint8),(bad&cv2.dilate(1-bad,np.ones((9,9),np.uint8))),3,cv2.INPAINT_TELEA)
piece=np.dstack([rgb,np.clip(alpha*255+.5,0,255).astype(np.uint8)])[y0:y1,x0:x1]
cv2.imwrite(O+'terrace_town.png',piece); json.dump(dict(left=int(X0+x0),top=int(Y0+y0),width=int(x1-x0),height=int(y1-y0),plate=[8192,2048],ppu=330.087),open(O+'terrace_town.json','w')); print(open(O+'terrace_town.json').read())
def lay(bg):
    v=bg.astype(float).copy(); v=a[...,:3]*al+v*(1-al); A=alpha[...,None]; return (rgb*A+v*(1-A)).astype(np.uint8)
sky=np.zeros((H,W,3))+np.array((214,196,176.)); w1=lay(sky); w2=lay(np.zeros((H,W,3))+np.array((60,60,200.)))
cv2.imwrite(O+'see.png',np.vstack([img[40:480,160:1460],w1[40:480,160:1460],w2[40:480,160:1460]]))

if len(sys.argv)>1 and sys.argv[1]=='ship':
    import re,hashlib
    D='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Resources/Atmosphere/terrace_town.png'; h,w=piece.shape[:2]; cv2.imwrite(D,piece,[cv2.IMWRITE_PNG_COMPRESSION,9]); left,low=X0+x0,2048-(Y0+y0)-h
    m=open(R+'parapet.png.meta').read(); m=re.sub(r'guid: \w+','guid: '+hashlib.md5(b'ochrebound terrace_town').hexdigest(),m)
    m=re.sub(r'  internalIDToNameTable:.*?  externalObjects',"  internalIDToNameTable: []\n  externalObjects",m,flags=re.S).replace('spriteMode: 2','spriteMode: 1').replace('spritePivot: {x: 0, y: 0}','spritePivot: {x: %.8f, y: %.8f}'%(-left/w,-low/h)).replace('maxTextureSize: 8192','maxTextureSize: 2048')
    m=re.sub(r'    sprites:\n.*?    outline: \[\]\n    customData',"    sprites: []\n    outline: []\n    customData",m,flags=re.S); m=re.sub(r'    nameFileIdTable:\n      parapet: 21300000',"    nameFileIdTable: {}",m); m=m.replace('spriteID: 5e97eb03825dee720800000000000000','spriteID: '+hashlib.md5(b'ochrebound terrace_town sprite').hexdigest())
    open(D+'.meta','w',newline='\n').write(m); print('shipped',w,h)
