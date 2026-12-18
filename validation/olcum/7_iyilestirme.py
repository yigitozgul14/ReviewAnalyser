# Indirme gerektirmeyen iyilestirmeler; hepsi uygulamaya gore 5 parcali capraz dogrulama ile.
import sys; V,URL=sys.argv[1:3]; sys.path.insert(0,sys.argv[3]); sys.stdout.reconfigure(encoding='utf-8')
from ortak import *; import urllib.request
T,Y,app=oku(V);E=json.load(open(V+'/vektorler.json'));q=N(E['egitim_ins']+E['test_ins']);d=N(E['egitim']+E['test']);kw=kurallar(T);kon=N(E['konu'])
INS='Instruct: Classify the app review by the kinds of problems the user reports\nQuery: '
def emb(t):
    o=[]
    for i in range(0,len(t),16):
        r=urllib.request.Request(URL+'/v1/embeddings',json.dumps({'model':'qwen3-embedding-0.6b-cuda-gpu','input':t[i:i+16]}).encode(),{'Content-Type':'application/json'})
        o+=[x['embedding'] for x in sorted(json.load(urllib.request.urlopen(r,timeout=120))['data'],key=lambda x:x['index'])]
    return N(o)
par=[(i,s) for i,t in enumerate(T) for s in (re.split(r'(?<=[.!?])\s+',t)) if len(s)>=12 or s==t]; pe=emb([INS+s for _,s in par]); pi=np.array([i for i,_ in par])
def cumle(a,b): # tum yorumla egit; tahminde yorum ile en guclu cumlenin ortalamasi
    raise NotImplementedError
mx=np.array([pe[pi==i].max(0) if (pi==i).any() else q[i] for i in range(len(T))]); mx=N(mx); ks=np.array([(pe[pi==i]@kon.T).max(0) if (pi==i).any() else d[i]@kon.T for i in range(len(T))])
np.savez(V+'/ozellik.npz',q=q,d=d,kw=kw,mx=mx,ks=ks)
A={'simdiki':[q,.3*kw],'kural agirligi 0.5':[q,.5*kw],'kural agirligi 1':[q,kw],'+ talimatsiz embedding':[q,d,.3*kw],'+ cumle embeddingleri':[q,mx,.3*kw],'+ konu benzerligi':[q,.3*kw,ks],'+ hepsi':[q,d,mx,.5*kw,ks]}
for n,x in A.items():
    X=np.hstack(x); print(f'{n:26}',' '.join(f"C={C}: {f1(Y,o>esik(Y,o)):.3f}/{makro(Y,o>esik(Y,o)):.3f}" for C in(.3,1,3) for o in [cv(X,Y,app,C)]))
