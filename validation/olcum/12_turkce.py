# Turkce olcumu. asama=cevir: Phi ile TR->EN. asama=olc: Qwen embedding + model.json ile uc yolu karsilastir.
import sys,time,urllib.request; V,URL,AS=sys.argv[1:4]; sys.path.insert(0,sys.argv[4]); sys.stdout.reconfigure(encoding='utf-8'); from ortak import *
TR=[l.rstrip('\n').split('|',1)[1] for l in open(V+'/taze-tr.txt',encoding='utf-8')]; assert len(TR)==140
def post(y,b): return json.load(urllib.request.urlopen(urllib.request.Request(URL+y,json.dumps(b).encode(),{'Content-Type':'application/json'}),timeout=180))
if AS=='cevir':
    o=[];t=time.time()
    for s in TR:
        o.append(post('/v1/chat/completions',{'model':'phi-3.5-mini-instruct-trtrtx-gpu','temperature':0,'max_tokens':400,'messages':[
            {'role':'system','content':'Translate the user\'s app store review from Turkish to English. Output only the English translation, nothing else.'},{'role':'user','content':s}]})['choices'][0]['message']['content'].strip())
    json.dump(o,open(V+'/taze-tr-en.json','w',encoding='utf-8'),ensure_ascii=False,indent=0); print(round(time.time()-t),'sn, yorum basina',round((time.time()-t)/140,1),'sn')
else:
    M=json.load(open(V+'/model.json',encoding='utf-8')); W=np.array([k['agirliklar'] for k in M['konular']]); b=np.array([k['sabit'] for k in M['konular']])
    Y=np.array([[k in l.split()[1] for k in K] for l in open(V+'/taze-etiket.txt')]); EN=json.load(open(V+'/taze-tr-en.json',encoding='utf-8'))
    def emb(t):
        o=[]
        for i in range(0,len(t),16): o+=[x['embedding'] for x in sorted(post('/v1/embeddings',{'model':'qwen3-embedding-0.6b-cuda-gpu','input':[M['talimat']+s for s in t[i:i+16]]})['data'],key=lambda x:x['index'])]
        return N(o)
    def tahmin(T,q): return 1/(1+np.exp(-(np.hstack([q,M['kuralAgirligi']*kurallar(T)])@W.T+b)))>M['esik']
    z=np.load(V+'/taze.npz'); orj=1/(1+np.exp(-(np.hstack([z['q'],M['kuralAgirligi']*z['kw']])@W.T+b)))>M['esik']
    qt=emb(TR); qe=emb(EN); P={'Ingilizce orijinal (referans)':orj,'Turkce, dogrudan':tahmin(TR,qt),'Turkce, kurallar kapali':1/(1+np.exp(-(np.hstack([qt,0*kurallar(TR)])@W.T+b)))>M['esik'],'Turkce -> Phi ceviri -> model':tahmin(EN,qe)}
    rng=np.random.default_rng(0); ix=[rng.integers(0,140,140) for _ in range(2000)]
    for n,p in P.items(): print(f"{n:32} F1={f1(Y,p):.2f} [%95 {np.percentile([f1(Y[i],p[i]) for i in ix],2.5):.2f}-{np.percentile([f1(Y[i],p[i]) for i in ix],97.5):.2f}]  kural eslesen yorum={int((kurallar(TR if 'dogrudan' in n else EN).any(1)).sum()) if 'Turkce' in n else '-'}")
    print('\nkategori:',' | '.join(n.split(',')[0][:14] for n in P))
    for j,k in enumerate(K): print(f"{KONU[k][0]:26} gercek={Y[:,j].sum():3} "+' '.join(f"{f1(Y[:,j],p[:,j]):.2f}" for p in P.values()))
    for i in(16,26,63,93): print('\nTR:',TR[i][:150],'\nEN:',EN[i][:150])
