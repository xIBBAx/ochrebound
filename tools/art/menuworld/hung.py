# hung.py : what hangs on the houses next door, cut out of the Story painting: the lantern, its iron bracket, the awning on its struts, the two
#   balconies with their railings, brackets and open shutters. All of them were painted from the side, and from everywhere the menu goes they are seen from the side. So they are pictures, on the
#   planes they were painted in; the lantern, round, turns to whoever looks. No boards, no blocks.
# out: Art/MenuWorld/hung.png (rgba, a piece of the painting), out/hung_mask.png, out/hung_mask2.png (the balconies'), the painting's own size, out/hung.txt (where)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
X0,Y0,WW,HH=2650,320,392,1612; UP=2; DY=(1220-Y0)*UP; im=cv2.imread(R+'up/story_hung.png' if os.path.exists(R+'up/story_hung.png') else R+'up/story.png'); c=im[Y0:Y0+HH,X0:X0+WW]; b=cv2.resize(c,None,fx=UP,fy=UP,interpolation=cv2.INTER_CUBIC)
def poly(*ps):
    m=np.zeros(b.shape[:2],np.uint8)
    for p in ps: cv2.fillPoly(m,[np.round((np.array(p)+[0,DY])*8).astype(np.int32)],255,cv2.LINE_AA,3)
    return m
def cut(m,r_in,r_out,dark=None):                                          # the outline, drawn by hand to a few points, taken to the ink's own edge
    e=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)); sure=cv2.erode(m,e(r_in)); may=cv2.dilate(m,e(r_out)); g=np.full(m.shape,cv2.GC_BGD,np.uint8); g[may>127]=cv2.GC_PR_BGD; g[m>127]=cv2.GC_PR_FGD; g[sure>127]=cv2.GC_FGD
    cv2.grabCut(b,g,None,np.zeros((1,65)),np.zeros((1,65)),6,cv2.GC_INIT_WITH_MASK); a=((g==1)|(g==3)).astype(np.uint8)*255; n,l,s,_=cv2.connectedComponentsWithStats(a); a[(l>0)&(s[l,4]<200)]=0; return cv2.GaussianBlur(cv2.medianBlur(a,5),(0,0),.9)
lum=cv2.cvtColor(b,cv2.COLOR_BGR2GRAY).astype(np.float32); sat=b.max(2).astype(np.float32)-b.min(2)
lantern=cut(poly([(318,184),(338,186),(346,204),(341,222),(362,235),(358,250),(370,270),(396,290),(432,311),(429,325),(414,332),(411,468),(417,478),(408,492),(373,512),(362,541),(350,522),(341,508),(296,494),(292,481),(298,471),(276,344),(246,333),(248,318),(272,292),(290,270),(299,252),(298,236),(314,222),(306,204)]),5,4)
iron=poly([(278,92),(570,78),(570,30),(645,26),(648,312),(598,312),(588,222),(478,222),(395,178),(355,172),(330,190),(292,170)]); iron=np.where(iron>127,np.clip((132-lum)/44,0,1)*np.clip((70-(sat-0))/25+.6,0,1),0); iron=cv2.GaussianBlur((iron*255).astype(np.uint8),(0,0),.6)
hook=cut(poly([(280,130),(290,108),(380,98),(590,82),(590,108),(330,122),(306,128),(304,142),(318,146),(334,140),(338,156),(328,170),(326,188),(318,186),(316,170),(300,166),(284,150)]),4,3); iron=np.maximum(iron,np.where(lum<150,hook,0))
awning=cut(poly([(616,538),(660,534),(668,592),(650,604),(628,602),(560,692),(500,766),(420,850),(330,902),(292,912),(585,1102),(588,1122),(692,1192),(632,742),(660,734),(752,1386),(745,1400),(704,1374),(696,1278),(540,1192),(340,1062),(176,962),(175,1004),(150,1010),(142,1034),(126,1040),(122,1056),(100,1062),(80,1046),(84,895),(105,872),(200,835),(330,748),(510,640),(560,598)],[(575,1180),(600,1195),(602,1266),(580,1262)]),6,5)
def chips(a):                                                             # plaster and daylight left along an outline
    d=cv2.distanceTransform((a>127).astype(np.uint8),cv2.DIST_L2,5); k=((d<9)&(b.min(2)>112)).astype(np.uint8); k=cv2.dilate(k,np.ones((3,3),np.uint8)); n,l,st_,_=cv2.connectedComponentsWithStats(((a<=127)|(k>0)).astype(np.uint8)); k[(l>0)&(st_[l,4]<220)]=0; return cv2.GaussianBlur(np.where(k>0,0,a).astype(np.uint8),(0,0),.7)
lantern=chips(lantern); awning=chips(awning)
# the balconies: drawn round at 2.2 times the painting's size from (2700, 320)
at=lambda p:[((2700+x/2.2-X0)*UP,(320+y/2.2-Y0)*UP-DY) for x,y in p]
upper=[(226,50),(240,38),(268,44),(275,60),(300,240),(330,480),(352,700),(360,735),(378,733),(380,765),(375,800),(392,960),(402,1092),(428,1093),(434,1120),(436,1215),(420,1255),(430,1330),(432,1405),(395,1410),(396,1436),(400,1480),(408,1562),(338,1564),(300,1522),(262,1514),(215,1508),(205,1500),(112,1504),(90,1465),(78,1300),(66,1150),(90,1140),(70,1000),(58,860),(52,785),(62,776),(118,768),(180,765),(215,755),(212,600),(216,480),(226,468),(240,470),(230,400),(218,245),(222,120)]
lower=[(124,1500),(330,1500),(336,1564),(368,1572),(376,1590),(376,1680),(366,1688),(380,1782),(338,1782),(362,1800),(364,1872),(320,1872),(270,1838),(222,1818),(216,1812),(150,1818),(128,1788),(122,1700),(112,1594),(124,1588)]
gap=[(66,800),(140,792),(156,1138),(92,1142)]; gap2=[(118,1502),(168,1504),(168,1586),(122,1590)]      # between the bars, this side of the wall's edge, one sees the giant and the sky
both=cut(poly(at(upper),at(lower)),4,3); see=poly(at(gap),at(gap2)); bars=np.clip((138-cv2.GaussianBlur(lum,(0,0),.7))/34,0,1); both=np.where(see>127,np.minimum(np.maximum(both,poly(at(upper),at(lower))),(bars*255)),both).astype(np.uint8); both=cv2.GaussianBlur(both,(0,0),.6)
al=np.maximum(np.maximum(np.maximum(lantern,iron),awning),both).astype(np.float32)/255
# the edge takes its colour from inside the outline, never from the wall behind it
w=np.clip((al-.85)/.15,0,1); col=b.astype(np.float32)*w[...,None]; tot=w.copy()
for k in range(7): s_=1.2*1.8**k; q_=cv2.GaussianBlur(w,(0,0),s_); f_=(1-tot)*(q_>1e-4); col+=cv2.GaussianBlur(b.astype(np.float32)*w[...,None],(0,0),s_)/np.maximum(q_,1e-6)[...,None]*f_[...,None]; tot+=f_
col=col/np.maximum(tot,1e-6)[...,None]; out=np.dstack([np.clip(col+.5,0,255),al*255]).astype(np.uint8); W2,H2=WW*UP,HH*UP
A='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/MenuWorld/'; pad=np.zeros((3224,784,4),np.uint8); pad[:H2,:W2]=out; cv2.imwrite(A+'hung.png',pad)

for k_,a_ in(('',np.maximum(np.maximum(lantern,iron),awning)),('2',both)): m=np.zeros(im.shape[:2],np.uint8); m[Y0:Y0+HH,X0:X0+WW]=cv2.resize(a_.astype(np.uint8),(WW,HH),interpolation=cv2.INTER_AREA); cv2.imwrite(R+f'out/hung_mask{k_}.png',m)
# where the pictures hang: planes x = const for the bracket and the awning, an upright one through its own middle for the lantern; corners by casting the painted box onto them
V=View('story'); H_,W_=im.shape[:2]
def on(x_,px,py): d=np.array([[(px/W_*2-1)*V.t*V.ar,(1-py/H_*2)*V.t,1.]])@V.B.T; k=(x_-V.e[0])/d[0,0]; return V.e+d[0]*k
def box(a): ys,xs=np.nonzero(a>8); return X0+xs.min()/UP-2,Y0+ys.min()/UP-2,X0+xs.max()/UP+2,Y0+ys.max()/UP+2
ZW=-7.6775                                                            # what was painted against the wall lies on its face, a finger off it: carried there along the painter's own rays
VT=[];PT=[];TR=[];OW=[]                                              # OW: where in the painting a corner is (0..1, up) and how loose the cloth is there
def cloth(px,py):                                                     # the awning's cloth, in this picture's own points: it hangs from a knob on the wall over a bar, and beyond the bar a hand's breadth hangs free
    q=np.array([(px-X0)*UP,(py-Y0)*UP]); knob,bar=np.array([630.,2362.]),np.array([150.,2716.]); d=bar-knob; s=np.clip((q-knob)@d/(d@d),0,1); off=abs((q-knob)@np.array([d[1],-d[0]]))/np.linalg.norm(d)
    belly=np.sin(np.pi*s)*np.clip((170-off)/60,0,1)*np.clip((2742+.18*(q[0]-150)-q[1])/40,0,1); end=np.clip((q[1]-2722)/130,0,1)*np.clip((215-q[0])/30,0,1); return max(belly,1.15*end)
def sheet(a,x_,nx=12,ny=8,back=0.,loose=None,grow=0):                 # back: so far nearer the wall (m): its battens lie on the plaster; loose: how much of it is cloth in the wind; grow: room for that to its left
    u0,v0,u1,v1=box(a); u0-=grow; o=len(VT)
    for j in range(ny+1):
        for i in range(nx+1):
            p=on(x_,u0+(u1-u0)*i/nx,v0+(v1-v0)*j/ny)
            if p[2]<ZW: d_=p-V.e; p=V.e+d_*((ZW-V.e[2])/d_[2])
            PT.append(p); VT.append(np.array([p[0],p[1],max(p[2]-back,ZW)])); u_,v_=u0+(u1-u0)*i/nx,v0+(v1-v0)*j/ny; OW.append((u_/W_,1-v_/H_,loose(u_,v_) if loose else 0.))
    for j in range(ny):
        for i in range(nx): k=o+j*(nx+1)+i; TR.extend([(k,k+1,k+nx+1),(k+1,k+nx+2,k+nx+1)])
sheet(iron,13.435); sheet(awning,13.43,nx=28,ny=36,back=.014,loose=cloth,grow=20); L=[]
def lift(x_,u0,u1,top,bot,nx=16,ny=48,out_=0.):                       # the same, between two lines drawn across the painting: the two balconies overlap in it, and each stands in its own place
    o=len(VT)
    for j in range(ny+1):
        for i in range(nx+1):
            u=u0+(u1-u0)*i/nx; a_,b_=np.interp(u,*zip(*top)),np.interp(u,*zip(*bot)); p=on(x_,u,a_+(b_-a_)*j/ny)
            if p[2]<ZW: d_=p-V.e; p=V.e+d_*((ZW-V.e[2])/d_[2])
            PT.append(p); VT.append(p.copy()); OW.append((0.,0.,0.))
    for j in range(ny):
        for i in range(nx): k=o+j*(nx+1)+i; TR.extend([(k,k+1,k+nx+1),(k+1,k+nx+2,k+nx+1)])
P_=lambda q:[(2700+x/2.2,320+y/2.2) for x,y in q]; part=P_([(40,1503),(205,1503),(215,1511),(262,1518),(300,1526),(338,1568),(450,1568)])
XB=13.40; e_=on(XB,*P_([(68,1150)])[0]); ys_=np.linspace(13.6,24,400); XL=float(ys_[np.argmin([abs(on(x,*P_([(113,1600)])[0])[2]-e_[2]) for x in ys_])]); print('the upper balcony stands out to z %.3f; the lower one as far, at x %.2f, its slab %.2f m up (the upper %.2f)'%(e_[2],XL,on(XL,*P_([(113,1600)])[0])[1],e_[1]))
lift(XB,2700+40/2.2,2700+446/2.2,P_([(40,28),(446,28)]),part); LED=[(2740,1043.),(2751,1042.2),(2760,1040.6),(2790,1037.6),(2820,1034.),(2850,1030.6),(2880,1030.6),(2892,1031.)]      # of the lower one the painting shows two hands of railing, cut off by the upper one's bracket: seen from anywhere else that was half a thing. It is a stone ledge on two brackets, whole
lift(XL,2700+100/2.2,2700+392/2.2,LED,P_([(40,1884),(446,1884)]),ny=24)
u0,v0,u1,v1=box(lantern); c_=((u0+u1)/2,(v0+v1)/2); q=on(13.435,*c_); d=(q-V.e)[[0,2]]; d/=np.linalg.norm(d); r=np.array([d[1],-d[0]])      # square to the line of sight, on the level
def onv(px,py): e=np.array([[(px/W_*2-1)*V.t*V.ar,(1-py/H_*2)*V.t,1.]])@V.B.T; k=((q[0]-V.e[0])*d[0]+(q[2]-V.e[2])*d[1])/(e[0,0]*d[0]+e[0,2]*d[1]); return V.e+e[0]*k
P=[onv(u,v) for u,v in((u0,v0),(u1,v0),(u1,v1),(u0,v1))]; s=[(p[0]-q[0])*r[0]+(p[2]-q[2])*r[1] for p in P]; ys=[p[1] for p in P]; L.append(f'lantern {q[0]:.4f} {q[2]:.4f} {np.degrees(np.arctan2(d[0],d[1])):.4f}')
import struct
with open(R+'out/hung.bin','wb') as f:                                # places, the places in the painting they show, how they stir, triangles: the hanging things, then the lantern about its own middle
    for vt,pt,ow,tr in((np.array(VT),np.array(PT),np.array(OW),np.array(TR)),(np.array([(s[i],ys[i],0.) for i in range(4)]),np.array(P),np.zeros((4,3)),np.array([(0,1,2),(0,2,3)]))):
        assert len(vt)==len(pt)==len(ow); f.write(struct.pack('<ii',len(vt),tr.size)); f.write(vt.astype('<f4').tobytes()); f.write(pt.astype('<f4').tobytes()); f.write(ow.astype('<f4').tobytes()); f.write(tr.astype('<i4').tobytes())
L.append(f'crop {X0} {Y0} {784/UP:.0f} {3224/UP:.0f}'); open(R+'out/hung.txt','w').write('\n'.join(L)+'\n'); print('\n'.join(L))
v_=lambda bg:(out[...,:3]*(al[...,None])+np.array(bg)*(1-al[...,None])).astype(np.uint8); o_=np.hstack([v_((200,0,200)),v_((60,150,60)),b]); cv2.imwrite('/tmp/hung.png',o_); cv2.imwrite('/tmp/hung2.png',o_[:1750])
