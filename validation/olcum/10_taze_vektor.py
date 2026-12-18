import sys; V,URL=sys.argv[1:3]; sys.path.insert(0,sys.argv[3]); from ortak import *; import urllib.request
T=[r['text'] for r in json.load(open(V+'/taze.json',encoding='utf-8'))]; INS='Instruct: Classify the app review by the kinds of problems the user reports\nQuery: '
def emb(t):
    o=[]
    for i in range(0,len(t),16):
        r=urllib.request.Request(URL+'/v1/embeddings',json.dumps({'model':'qwen3-embedding-0.6b-cuda-gpu','input':t[i:i+16]}).encode(),{'Content-Type':'application/json'})
        o+=[x['embedding'] for x in sorted(json.load(urllib.request.urlopen(r,timeout=120))['data'],key=lambda x:x['index'])]
    return N(o)
q,d=emb([INS+t for t in T]),emb(T);kon=N(json.load(open(V+'/vektorler.json'))['konu'])
par=[(i,s) for i,t in enumerate(T) for s in re.split(r'(?<=[.!?])\s+',t) if len(s)>=12 or s==t]; pe=emb([INS+s for _,s in par]); pi=np.array([i for i,_ in par])
mx=N([pe[pi==i].max(0) if (pi==i).any() else q[i] for i in range(len(T))]); ks=np.array([(pe[pi==i]@kon.T).max(0) if (pi==i).any() else d[i]@kon.T for i in range(len(T))])
np.savez(V+'/taze.npz',q=q,d=d,kw=kurallar(T),mx=mx,ks=ks); print(q.shape)
