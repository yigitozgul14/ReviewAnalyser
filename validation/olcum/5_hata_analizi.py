# 380 yorumun tamaminda uygulamaya gore 10 parcali capraz dogrulama (C=1): kategori bazinda sonuc ve hatalar.
import json,sys,re,numpy as np
from sklearn.linear_model import LogisticRegression
from sklearn.model_selection import GroupKFold
sys.stdout.reconfigure(encoding='utf-8'); V=sys.argv[1]; sys.path.insert(0,sys.argv[2]); from konular import KONU,KURAL
K=list(KONU);E=json.load(open(V+'/vektorler.json'));S=('egitim','test');R=[r for s in S for r in json.load(open(f'{V}/{s}.json',encoding='utf-8'))]
N=lambda a:(a:=np.array(a,float))/np.linalg.norm(a,axis=1,keepdims=True)
kw=np.array([[bool(re.search(KURAL[k],r['text'][:560],re.I)) for k in K] for r in R]);X=np.hstack([N(E['egitim_ins']+E['test_ins']),.3*kw])
Y=np.array([[k in l.split()[1] for k in K] for s in S for l in open(f'{V}/{s}-etiket.txt')]);app=np.array([r['app'] for r in R])
f1=lambda y,p:2*(y&p).sum()/max(1,y.sum()+p.sum())
def cv(x,y,g,k=10):
    o=np.zeros(y.shape)
    for a,b in GroupKFold(k).split(x,groups=g):
        for j in range(len(K)): o[b,j]=LogisticRegression(C=1,class_weight='balanced',max_iter=3000).fit(x[a],y[a,j]).predict_proba(x[b])[:,1]
    return o
o=cv(X,Y,app); P=o>.58
print('genel F1',round(f1(Y,P),2),'| hep "hata" dese',round(f1(Y,np.array([[k=='H' for k in K]]*len(R))),2),'| tamamen dogru yorum %',round(100*(Y==P).all(1).mean()),'| en az bir dogru %',round(100*((Y&P).any(1)|(~Y.any(1)&~P.any(1))).mean()))
for j,k in enumerate(K): y,p=Y[:,j],P[:,j];tp=(y&p).sum();print(f"{KONU[k][0]:26} gercek={y.sum():3} model={p.sum():3} kesinlik={tp/max(1,p.sum()):.2f} yakalama={tp/y.sum():.2f} F1={f1(y,p):.2f}")
ap=sorted(set(app))
for n in(20,30,40,50,60):
    r=[]
    for s in range(4):
        i=np.isin(app,np.random.default_rng(s).permutation(ap)[:n]); 
        if Y[i].sum(0).min()>=4: r.append(f1(Y[i],cv(X[i],Y[i],app[i],5)>.58))
    print('uygulama',n,'yorum~',round(n*380/60),'F1',round(float(np.mean(r)),3) if r else '-')
c=lambda v:''.join(k for j,k in enumerate(K) if v[j]) or '-'
for i in range(240,380):
    if (Y[i]!=P[i]).any(): print(i-240,'G='+c(Y[i]),'M='+c(P[i]),R[i]['text'][:130])
