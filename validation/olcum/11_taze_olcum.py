# Son model (model.json) taze testte: 47 yeni uygulama, 140 yorum. Model bu yorumlari hic gormedi.
import sys; V=sys.argv[1]; sys.path.insert(0,sys.argv[2]); sys.stdout.reconfigure(encoding='utf-8'); from ortak import *
M=json.load(open(V+'/model.json',encoding='utf-8')); z=np.load(V+'/taze.npz'); R=json.load(open(V+'/taze.json',encoding='utf-8'))
Y=np.array([[k in l.split()[1] for k in K] for l in open(V+'/taze-etiket.txt')])
X=np.hstack([z['q'],M['kuralAgirligi']*z['kw']]); W=np.array([k['agirliklar'] for k in M['konular']]); b=np.array([k['sabit'] for k in M['konular']])
P=1/(1+np.exp(-(X@W.T+b)))>M['esik']; KW=z['kw']>0
rng=np.random.default_rng(0); ix=[rng.integers(0,len(Y),len(Y)) for _ in range(2000)]
for n,p in(('son model',P),('yalniz kelime kurali',KW)):
    print(f"{n:22} F1={f1(Y,p):.2f} [%95 {np.percentile([f1(Y[i],p[i]) for i in ix],2.5):.2f}-{np.percentile([f1(Y[i],p[i]) for i in ix],97.5):.2f}] tamamen dogru %{100*(Y==p).all(1).mean():.0f}")
ing=np.ones(len(R),bool); ing[[0,12,16,26,30,86,107,134]]=False  # elle bakildi: Rusca, Portekizce, Ispanyolca, Cince
print('Ingilizce olmayan yorum',(~ing).sum(),'| yalniz Ingilizce F1',round(f1(Y[ing],P[ing]),2),'| digerleri F1',round(f1(Y[~ing],P[~ing]),2))
for j,k in enumerate(K): print(f"{KONU[k][0]:26} gercek={Y[:,j].sum():3} model={P[:,j].sum():3} F1={f1(Y[:,j],P[:,j]):.2f}")
