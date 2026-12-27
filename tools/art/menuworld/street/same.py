# same.py OUT.jpg stretch,.. "EYE;x0,y0,x1,y1" ... : the stretches as built and as the engine takes them, from the same eye: how many pixels differ, and the worst places side by side
import sys,os; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
from pvw import *
from scipy import ndimage as nd
if __name__=='__main__':
    out,names=sys.argv[1:3]; row=cv2.imread(R+'street/bare.png',-1); S=[Set([pickle.load(open(R+f'street/{m}_{n}.pkl','rb'))['M'] for n in names.split(',')],row,float(os.environ.get('W','1'))) for m in('made','thin')]; L=[]
    for a in sys.argv[3:]:
        q=a.split(';'); E_,al=eye(q[0].strip()); box=[float(v) for v in q[1].split(',')]; P=[look(s,E_,box,1.,ssaa=2,along=al).astype(np.int16) for s in S]; d=np.abs(P[0]-P[1]).max(-1); print(a,'over 20: %.2f %%, over 50: %.3f %%, over 90: %.4f %%'%tuple(100*(d>v).mean() for v in(20,50,90))); g=cv2.blur((d>45).astype(np.float32),(25,25))
        for _ in range(int(os.environ.get('N','3'))):
            y,x=np.unravel_index(np.argmax(g),g.shape); 
            if g[y,x]<=0: break
            x0,y0=int(np.clip(x-60,0,d.shape[1]-120)),int(np.clip(y-45,0,d.shape[0]-90)); L.append(np.hstack([cv2.resize(p[y0:y0+90,x0:x0+120].astype(np.uint8),None,fx=3.3,fy=3.3,interpolation=cv2.INTER_NEAREST) for p in P])); cv2.putText(L[-1],'%d,%d'%(box[0]+x0,box[1]+y0),(4,16),0,.5,(255,255,255),2); g[max(y-60,0):y+60,max(x-80,0):x+80]=0
    if L: L+=[np.zeros_like(L[0])]*((-len(L))%2); cv2.imwrite(out,np.vstack([np.hstack(L[i:i+2]) for i in range(0,len(L),2)]),[1,92])
