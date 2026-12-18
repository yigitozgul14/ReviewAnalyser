# SON MODEL: 380 etiketli yorumun tamami, C=1, esik 0.58 (5_hata_analizi.py'de olculen ayar).
import json,sys,re,numpy as np
from sklearn.linear_model import LogisticRegression
from sklearn.model_selection import GroupKFold
sys.stdout.reconfigure(encoding='utf-8'); V=sys.argv[1]; sys.path.insert(0,sys.argv[2]); from konular import KONU,KURAL
K=list(KONU);E=json.load(open(V+'/vektorler.json'));S=('egitim','test');R=[r for s in S for r in json.load(open(f'{V}/{s}.json',encoding='utf-8'))]
N=lambda a:(a:=np.array(a,float))/np.linalg.norm(a,axis=1,keepdims=True)
kw=np.array([[bool(re.search(KURAL[k],r['text'][:560],re.I)) for k in K] for r in R]);X=np.hstack([N(E['egitim_ins']+E['test_ins']),.3*kw])
Y=np.array([[k in l.split()[1] for k in K] for s in S for l in open(f'{V}/{s}-etiket.txt')]);app=np.array([r['app'] for r in R])
M=[LogisticRegression(C=1,class_weight='balanced',max_iter=3000).fit(X,Y[:,j]) for j in range(len(K))]
json.dump({'talimat':'Instruct: Classify the app review by the kinds of problems the user reports\nQuery: ','kuralAgirligi':.3,'esik':.58,
 'konular':[{'kod':k,'ad':KONU[k][0],'kural':KURAL[k],'agirliklar':c.coef_[0].tolist(),'sabit':float(c.intercept_[0])} for k,c in zip(K,M)]},open(V+'/model.json','w',encoding='utf-8'),ensure_ascii=False)
P=np.stack([c.predict_proba(X[240:])[:,1] for c in M],1)>.58
json.dump([[k for j,k in enumerate(K) if r[j]] for r in P],open(V+'/python-kararlari.json','w')); print('model yazildi',X.shape)
