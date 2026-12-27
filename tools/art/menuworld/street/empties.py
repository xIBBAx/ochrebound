# empties.py : the street front with nobody in it: the four sheets, and on them the clean paintings of the empty stalls (the game shows them at night, when the people have gone home) for each stall, so that by night the standing street is the street one knows
#   -> street/bare.png (bgra, as street/plain.png), street/empty.npy (where that paint lies: 0 the sheets, 1.. the stalls of FROM), street/day.png (the same without the few things that lie there by night only: tongs, hammer, book, cloth, sack)
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
from strow import *
FROM=('smith','carpenter','baker','scribe','potter','binder','reader','press')   # as the game lays them one over the other
def empty(n):
    """the stall without its people. Close to its cut edge the night's painting has a dark rim: there, where nobody stands, the day's own still is the same place without that rim"""
    p=cv2.imread(A+f'../Night/stalls/{n}.png',-1).astype(np.float32); b=cv2.imread(A+f'flipbooks/{n}/base.png',-1).astype(np.float32); d=cv2.distanceTransform((np.pad(p[...,3],1)>128).astype(np.uint8),cv2.DIST_L2,5)[1:-1,1:-1]; f=np.abs(p[...,:3]-b[...,:3]).max(2)*(d>5); who=cv2.GaussianBlur(f,(0,0),2.)>14; who=cv2.dilate(who.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(17,17))); w=np.clip((9-d)/4,0,1)*(1-cv2.GaussianBlur(who.astype(np.float32),(0,0),1.5)); return np.dstack([p[...,:3]*(1-w[...,None])+b[...,:3]*w[...,None],p[...,3]]).round().clip(0,255).astype(np.uint8)
GHOST=[[(31.585,3.27),(31.60,3.47),(31.80,3.47),(31.83,3.2),(31.81,3.04),(31.71,3.04),(31.63,3.18)]]                          # what was left of the scribe's head on the wall behind him
NIGHT=[[(19.33,2.683),(19.33,2.79),(19.42,2.79),(19.66,2.75),(19.76,2.765),(19.92,2.735),(19.92,2.675),(19.77,2.665),(19.6,2.683)],[(19.33,2.345),(19.33,2.42),(19.74,2.435),(19.78,2.475),(19.86,2.475),(19.885,2.40),(19.86,2.355),(19.5,2.36)],[(54.14,2.44),(54.145,2.50),(54.36,2.54),(54.61,2.51),(54.66,2.50),(54.68,2.57),(54.72,2.595),(54.83,2.59),(54.90,2.53),(54.945,2.46),(54.90,2.40),(54.70,2.385),(54.64,2.37),(54.545,2.19),(54.48,2.19),(54.39,2.265),(54.23,2.365)]]
def rid(S,L):
    """the street without what lies inside these lines (metres)"""
    from lama import fill
    o=S.copy()
    for q in L:
        p=np.stack(px(*np.array(q,float).T),-1); a,b=np.floor(p.min(0)).astype(int)-260,np.ceil(p.max(0)).astype(int)+260; a=np.maximum(a,0); b=np.minimum(b,[S.shape[1],S.shape[0]]); w=o[a[1]:b[1],a[0]:b[0],:3].copy(); m=np.zeros(w.shape[:2],np.uint8); cv2.fillPoly(m,[np.round((p-a)*16).astype(np.int32)],1,cv2.LINE_8,4); o[a[1]:b[1],a[0]:b[0],:3]=fill(w,m>0,pad=1.,grow=2)
    return o
if __name__=='__main__':
    sys.path.append('/mnt/d/ochrebound-handoff/menu360/tools')
    S,who=sheets(); E=np.zeros((H,W),np.uint8)
    for i,n in enumerate(FROM):
        p=empty(n); l,t,w,h=STALLS[n]; b=cv2.imread(A+f'flipbooks/{n}/base.png',-1); print(n,p.shape,b.shape,'alpha the same as the still:',float(np.abs(cv2.resize(p[...,3],(b.shape[1],b.shape[0]),interpolation=cv2.INTER_AREA).astype(float)-b[...,3]).mean()))
        a0,b0,a1,b1,k=over(S,p,l,t,PPU/FP*b.shape[1]/p.shape[1]); z=E[b0:b1,a0:a1]; z[k>.5]=i+1
    B=rid(flat(S),GHOST); cv2.imwrite(R+'street/bare.png',B); np.save(R+'street/empty.npy',E); cv2.imwrite(R+'street/day.png',rid(B,NIGHT))
