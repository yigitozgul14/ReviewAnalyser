import json,sys,urllib.request
V,URL=sys.argv[1:3]
INS='Instruct: Classify the app review by the kinds of problems the user reports\nQuery: '
sys.path.insert(0,sys.argv[3]); from konular import KONU
def emb(t):
    o=[]
    for i in range(0,len(t),16):
        q=urllib.request.Request(URL+'/v1/embeddings',json.dumps({'model':'qwen3-embedding-0.6b-cuda-gpu','input':t[i:i+16]}).encode(),{'Content-Type':'application/json'})
        o+=[d['embedding'] for d in sorted(json.load(urllib.request.urlopen(q,timeout=120))['data'],key=lambda d:d['index'])]
    return o
out={}
for s in ('egitim','test'):
    T=[r['text'][:560] for r in json.load(open(f'{V}/{s}.json',encoding='utf-8'))]
    out[s]=emb(T); out[s+'_ins']=emb([INS+t for t in T])
out['konu']=emb(['Instruct: Given a complaint topic, retrieve app reviews that report it\nQuery: '+d for _,d in KONU.values()])
json.dump(out,open(f'{V}/vektorler.json','w')); print({k:len(v) for k,v in out.items()})
