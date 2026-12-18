import json,sys,re,numpy as np
from sklearn.linear_model import LogisticRegression
from sklearn.model_selection import GroupKFold
from konular import KONU,KURAL
K=list(KONU)
def oku(V):
    S=('egitim','test');R=[r for s in S for r in json.load(open(f'{V}/{s}.json',encoding='utf-8'))]
    Y=np.array([[k in l.split()[1] for k in K] for s in S for l in open(f'{V}/{s}-etiket.txt')])
    return [r['text'][:560] for r in R],Y,np.array([r['app'] for r in R])
def kurallar(T): return np.array([[bool(re.search(KURAL[k],t,re.I)) for k in K] for t in T]).astype(float)
def N(a): a=np.array(a,float);return a/np.linalg.norm(a,axis=1,keepdims=True)
def f1(y,p): return 2*(y&p).sum()/max(1,y.sum()+p.sum())
def makro(y,p): return float(np.mean([f1(y[:,j],p[:,j]) for j in range(y.shape[1])]))
def egit(X,Y,C): return [LogisticRegression(C=C,class_weight='balanced',max_iter=3000).fit(X,Y[:,j]) for j in range(Y.shape[1])]
def olas(M,X): return np.stack([m.predict_proba(X)[:,1] for m in M],1)
def esik(Y,o): return max(np.linspace(.2,.8,31),key=lambda t:f1(Y,o>t))
def cv(X,Y,app,C=1,k=5):
    o=np.zeros(Y.shape)
    for a,b in GroupKFold(k).split(Y,groups=app):
        Xa,Xb=X(a,b) if callable(X) else (X[a],X[b]); o[b]=olas(egit(Xa,Y[a],C),Xb)
    return o
