# Ezberleme kontrolu: egitim puani, capraz dogrulama puani ve test puani yan yana. Model dosyasini degistirmez.
import json,sys,re,numpy as np
from sklearn.linear_model import LogisticRegression
from sklearn.model_selection import GroupKFold
sys.stdout.reconfigure(encoding='utf-8'); V=sys.argv[1]; sys.path.insert(0,sys.argv[2]); from konular import KONU,KURAL
K=list(KONU);E=json.load(open(V+'/vektorler.json'));D={s:json.load(open(f'{V}/{s}.json',encoding='utf-8')) for s in('egitim','test')}
N=lambda a:(a:=np.array(a,float))/np.linalg.norm(a,axis=1,keepdims=True)
kw={s:np.array([[bool(re.search(KURAL[k],r['text'][:560],re.I)) for k in K] for r in D[s]]) for s in D}
X={s:np.hstack([N(E[s+'_ins']),.3*kw[s]]) for s in D}
Y={s:np.array([[k in l.split()[1] for k in K] for l in open(f'{V}/{s}-etiket.txt')]) for s in D}
app=[r['app'] for r in D['egitim']];F=list(GroupKFold(5).split(app,groups=app))
f1=lambda y,p:2*(y&p).sum()/max(1,y.sum()+p.sum())
fit=lambda x,y,C:[LogisticRegression(C=C,class_weight='balanced',max_iter=3000).fit(x,y[:,j]) for j in range(len(K))]
pr=lambda m,x:np.stack([c.predict_proba(x)[:,1] for c in m],1)
print('ortak uygulama:',len(set(app)&{r['app'] for r in D['test']}),'| ortak yorum:',len({r['id'] for r in D['egitim']}&{r['id'] for r in D['test']}))
print('C     esik  egitim  capraz  test')
for C in(.1,.3,1,3,10,30,100):
    o=np.zeros(Y['egitim'].shape)
    for a,b in F:o[b]=pr(fit(X['egitim'][a],Y['egitim'][a],C),X['egitim'][b])
    t=max(np.linspace(.1,.9,41),key=lambda t:f1(Y['egitim'],o>t)); m=fit(X['egitim'],Y['egitim'],C)
    print(f"{C:<5} {t:.2f}  {f1(Y['egitim'],pr(m,X['egitim'])>t):.2f}    {f1(Y['egitim'],o>t):.2f}    {f1(Y['test'],pr(m,X['test'])>t):.2f}")
    if C==30:M=m
P=pr(M,X['test'])
for i in(78,29,132):
    print('\n',i,D['test'][i]['text'][:330],'\n gercek',[KONU[k][0] for j,k in enumerate(K) if Y['test'][i,j]],'\n kural',[KONU[k][0] for j,k in enumerate(K) if kw['test'][i,j]],'\n olasilik',{KONU[k][0]:round(float(P[i,j]),2) for j,k in enumerate(K)})
