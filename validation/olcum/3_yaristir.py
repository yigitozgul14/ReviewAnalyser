# Her yontemin ayari SADECE egitimde (uygulamaya gore capraz dogrulama) secilir; test bir kez olculur.
import json,sys,re,numpy as np
from sklearn.linear_model import LogisticRegression
from sklearn.feature_extraction.text import TfidfVectorizer
from sklearn.model_selection import GroupKFold
sys.stdout.reconfigure(encoding='utf-8'); V=sys.argv[1]; sys.path.insert(0,sys.argv[2]); from konular import KONU,KURAL
K=list(KONU); E=json.load(open(V+'/vektorler.json')); N=lambda a:(a:=np.array(a,float))/np.linalg.norm(a,axis=1,keepdims=True)
D={s:json.load(open(f'{V}/{s}.json',encoding='utf-8')) for s in('egitim','test')}
T={s:[r['text'][:560] for r in D[s]] for s in D}
Y={s:np.array([[k in l.split()[1] for k in K] for l in open(f'{V}/{s}-etiket.txt')]) for s in D}
app=[r['app'] for r in D['egitim']]; folds=list(GroupKFold(5).split(app,groups=app))
kw={s:np.array([[bool(re.search(KURAL[k],t,re.I)) for k in K] for t in T[s]]) for s in T}
def f1(y,p): tp=(y&p).sum();return 2*tp/max(1,y.sum()+p.sum())
def best(y,S,lo,hi): g=np.linspace(lo,hi,41); return max(g,key=lambda t:f1(y,S>t))
def fit(X,y,C): return [LogisticRegression(C=C,class_weight='balanced',max_iter=3000).fit(X,y[:,j]) for j in range(len(K))]
def pr(m,X): return np.stack([c.predict_proba(X)[:,1] for c in m],1)
res={}
def lr(ad,mk):
    ytr=Y['egitim'];b=None
    for C in(.3,1,3,10,30):
        o=np.zeros(ytr.shape)
        for a,bb in folds:
            Xa,Xb=mk(a,bb); o[bb]=pr(fit(Xa,ytr[a],C),Xb)
        t=best(ytr,o,.1,.9); s=f1(ytr,o>t)
        if b is None or s>b[0]: b=(s,C,t)
    Xa,Xb=mk(None,None); m=fit(Xa,ytr,b[1]); P=pr(m,Xb); res[ad]=(b[0],P>b[2],f'C={b[1]} esik={b[2]:.2f}'); return m,b,P
def vec(suf,kwf=0):
    A,B=N(E['egitim'+suf]),N(E['test'+suf]); 
    if kwf: A=np.hstack([A,kwf*kw['egitim']]);B=np.hstack([B,kwf*kw['test']])
    return lambda a,b:(A,B) if a is None else (A[a],A[b])
def tf(a,b):
    tr=T['egitim']; x=tr if a is None else [tr[i] for i in a]; z=T['test'] if a is None else [tr[i] for i in b]
    v=TfidfVectorizer(ngram_range=(1,2),min_df=2,sublinear_tf=True).fit(x); return v.transform(x),v.transform(z)
res['kelime kurali']=(f1(Y['egitim'],kw['egitim']),kw['test'],'')
q=N(E['konu']); sa,sb=N(E['egitim'])@q.T,N(E['test'])@q.T; t=best(Y['egitim'],sa,.1,.8); res['embedding + konu tanimi (egitimsiz)']=(f1(Y['egitim'],sa>t),sb>t,f'esik={t:.2f}')
lr('kelime sayimi + siniflandirici',tf); lr('embedding + siniflandirici',vec('')); lr('embedding(talimatli) + sinif.',vec('_ins'))
m,b,P=lr('embedding + kural + sinif.',vec('',.3)); lr('embedding(tal.) + kural + sinif.',vec('_ins',.3))
try:
    ph=json.load(open(V+'/phi.json')); res['Phi-3.5 (tek soru, cok konu)']=(float('nan'),np.array([[k in ph[i] for k in K] for i in range(len(T['test']))]),'')
except FileNotFoundError: pass
rng=np.random.default_rng(0); yt=Y['test']; ix=[rng.integers(0,len(yt),len(yt)) for _ in range(1000)]
print(f"{'yontem':38} egitimCV  TEST F1 [%95 aralik]   kesinlik yakalama sayimHatasi")
for a,(c,p,n) in res.items():
    bs=np.percentile([f1(yt[i],p[i]) for i in ix],[2.5,97.5]); tp=(yt&p).sum()
    print(f"{a:38} {c:.2f}     {f1(yt,p):.2f} [{bs[0]:.2f}-{bs[1]:.2f}]        {tp/max(1,p.sum()):.2f}     {tp/yt.sum():.2f}     {np.abs(p.sum(0)-yt.sum(0)).sum()/yt.sum():.2f}  {n}")
print('\nkonu bazinda test: gercek sayi | yontem -> sayi(F1)')
for j,k in enumerate(K): print(f"{KONU[k][0]:26} {yt[:,j].sum():3} | "+' | '.join(f"{p[:,j].sum():3}({f1(yt[:,j],p[:,j]):.2f})" for _,p,_ in res.values()))
kz=res['embedding(tal.) + kural + sinif.'][1]
for a in('kelime kurali','embedding(talimatli) + sinif.'):
    d=[f1(yt[i],kz[i])-f1(yt[i],res[a][1][i]) for i in ix]; print(f"\nbirlesik - {a}: {np.mean(d):+.2f} [%95 {np.percentile(d,2.5):+.2f}..{np.percentile(d,97.5):+.2f}]",end='')
print('\netiket sayisi -> test F1 (5 tekrar ort.)'); A=np.hstack([N(E['egitim_ins']),.3*kw['egitim']]);B=np.hstack([N(E['test_ins']),.3*kw['test']])
ap=sorted(set(app))
for n in(10,20,30,40):
    r=[]
    for s in range(5):
        c=set(np.random.default_rng(s).permutation(ap)[:n]); i=[j for j,x in enumerate(app) if x in c]
        if all(Y['egitim'][i].any(0)): r.append(f1(yt,pr(fit(A[i],Y['egitim'][i],30),B)>.44))
    print(n*6,round(float(np.mean(r)),3),len(r))
# Kazanan modeli .NET'in okuyacagi tek JSON dosyasina yaz
m=fit(A,Y['egitim'],30); esik=json.loads(json.dumps(float(res['embedding(tal.) + kural + sinif.'][2].split('=')[-1])))
json.dump({'talimat':'Instruct: Classify the app review by the kinds of problems the user reports\nQuery: ','kuralAgirligi':.3,'esik':esik,
 'konular':[{'kod':k,'ad':KONU[k][0],'kural':KURAL[k],'agirliklar':c.coef_[0].tolist(),'sabit':float(c.intercept_[0])} for k,c in zip(K,m)]},open(V+'/model.json','w',encoding='utf-8'),ensure_ascii=False)
json.dump([[k for j,k in enumerate(K) if r[j]>esik] for r in pr(m,B)],open(V+'/python-kararlari.json','w'))
