# search.py : many bends for one way at a time -> json files that near.py reads
import sys,json; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/way'); import poses as Q
N=Q.N; C={('Story','Options'):[(-.7,0,.6),(-.7,0,1.0),(-.7,0,1.2),(-.4,0,1.2),(-.7,0,1.5)],('Wander','Story'):[(-.5,0,.7),(-.5,0,1.0),(-.3,0,1.2)],
 ('Sound','Films'):[(1.5,0,0),(2.,.3,1.2),(2.,0,0),(2.4,0,0),(2.,0,-.4),(1.5,0,-.5),(2.4,.2,.4)],('Story','Films'):[(-.9,0,.5),(-.9,0,.8),(-.5,0,.8)],('Wander','Sound'):[(.5,0,.6),(.5,0,.3)],('Options','Sound'):[(.8,0,.4),(.8,0,.7)]}
for (a,b),L in C.items():
    i,j=N.index(a),N.index(b)
    for c in L:
        out=[]
        for p,q in((i,j),(j,i)):
            last=-1
            for t,e,l in Q.weights(p,q):
                if t<last+.05: continue
                last=t; x,an=Q.at(e,l,{(i,j):c+(0,0)}); import numpy as np; f=np.degrees(2*np.arctan(np.exp(l@np.log(np.tan(np.radians(Q.P[:,5]/2)))))); out.append((N[p],N[q],round(t,3),*map(float,x),*map(float,an),float(f)))
                if l[q]>.97: break
        json.dump(out,open('/tmp/w/s_%s%s_%s.json'%(a,b,'_'.join(str(v) for v in c)),'w'))
