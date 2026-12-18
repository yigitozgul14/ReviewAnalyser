# SetFit fikri: benzer etiketli yorumlarin vektorleri yakinlasacak sekilde kucuk bir kodlayiciyi egit, sonra siniflandirici.
import sys,time; V=sys.argv[1]; sys.path.insert(0,sys.argv[2]); sys.stdout.reconfigure(encoding='utf-8')
from ortak import *; import torch; from transformers import AutoTokenizer,AutoModel
torch.set_num_threads(10); T,Y,app=oku(V); z=np.load(V+'/ozellik.npz'); q,kw=z['q'],z['kw']; AD='BAAI/bge-base-en-v1.5'
tok=AutoTokenizer.from_pretrained(AD); L=torch.tensor(Y.astype(float),dtype=torch.float32)
def vek(m,t,g=False):
    x=tok(t,padding=True,truncation=True,max_length=160,return_tensors='pt')
    return torch.nn.functional.normalize(m(**x).last_hidden_state[:,0],dim=1)
def hepsi(m,t):
    m.eval()
    with torch.no_grad(): return torch.cat([vek(m,t[i:i+32]) for i in range(0,len(t),32)]).numpy()
m0=AutoModel.from_pretrained(AD,use_safetensors=True); b0=hepsi(m0,T)
def yaz(n,o): print(f"{n:34} F1={f1(Y,o>esik(Y,o)):.3f} makro={makro(Y,o>esik(Y,o)):.3f}",flush=True)
yaz('bge donuk + kural',cv(np.hstack([b0,.3*kw]),Y,app,3)); yaz('qwen + bge donuk + kural',cv(np.hstack([q,b0,.3*kw]),Y,app,3))
def jac(y): k=y@y.T; u=y.sum(1)[:,None]+y.sum(1)[None]-k; return torch.where(u>0,k/u.clamp(min=1),torch.ones_like(k))
O={n:np.zeros(Y.shape) for n in('ince ayarli bge + kural','qwen + ince ayarli bge + kural','ince ayar: dogrudan cikti')}; t0=time.time()
for f,(a,b) in enumerate(GroupKFold(5).split(Y,groups=app)):
    torch.manual_seed(0); m=AutoModel.from_pretrained(AD,use_safetensors=True).train(); h=torch.nn.Linear(768,len(K)); w=((1-L[a]).sum(0)/L[a].sum(0)).clamp(max=8)
    opt=torch.optim.AdamW([{'params':m.parameters(),'lr':2e-5},{'params':h.parameters(),'lr':5e-3}],weight_decay=.01)
    for ep in range(4):
        p=torch.randperm(len(a))
        for i in range(0,len(a)-7,16):
            j=a[p[i:i+16].numpy()]; e=vek(m,[T[x] for x in j]); S=e@e.T; g=~torch.eye(len(j),dtype=bool)
            k=((S-jac(L[j]))[g]**2).mean()+torch.nn.functional.binary_cross_entropy_with_logits(h(e*10),L[j],pos_weight=w); opt.zero_grad();k.backward();opt.step()
    e=hepsi(m,T)
    for n,X in(('ince ayarli bge + kural',np.hstack([e,.3*kw])),('qwen + ince ayarli bge + kural',np.hstack([q,e,.3*kw]))): O[n][b]=olas(egit(X[a],Y[a],1),X[b])
    with torch.no_grad(): O['ince ayar: dogrudan cikti'][b]=torch.sigmoid(h(torch.tensor(e[b])*10)).numpy()
    print('parca',f+1,round(time.time()-t0),'sn',flush=True)
for n,o in O.items(): yaz(n,o)
qo=cv(np.hstack([q,.3*kw]),Y,app,3); yaz('topluluk: qwen ort. ince ayar',(qo+O['ince ayar: dogrudan cikti'])/2)
