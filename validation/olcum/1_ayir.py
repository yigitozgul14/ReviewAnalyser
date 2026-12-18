# 1-3 yildizli yorumlardan egitim (40 uygulama) ve test (20 BASKA uygulama) orneklemi cikarir.
import csv,json,random,sys,collections
V=sys.argv[1]; random.seed(42)
rows=[r for r in csv.DictReader(open(V+'/yorumlar.csv',encoding='utf-8',newline='')) if int(r['rating'])<=3 and r['appName']!='Procreate Pocket' and len(r['content'])>=25]
g=collections.defaultdict(list)
for r in rows:g[r['appName']].append(r)
apps=sorted(a for a in g if len(g[a])>=10); random.shuffle(apps)
def al(ap,n):
    o=[]
    for a in ap: o+= random.sample(g[a],n)
    random.shuffle(o); return [dict(id=r['reviewId'],app=r['appName'],cat=r['category'],rating=r['rating'],text=' '.join((r['title']+'. '+r['content']).split())[:900]) for r in o]
for ad,ap,n in (('egitim',apps[:40],6),('test',apps[40:60],7)):
    o=al(ap,n); json.dump(o,open(f'{V}/{ad}.json','w',encoding='utf-8'),ensure_ascii=False,indent=0); print(ad,len(o),'yorum',len(ap),'uygulama')
