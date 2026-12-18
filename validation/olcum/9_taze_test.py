# Daha once HIC kullanilmamis uygulamalardan ikinci test seti.
import csv,json,random,sys,collections
V=sys.argv[1]; random.seed(7); sys.stdout.reconfigure(encoding='utf-8')
gor={r['app'] for s in('egitim','test') for r in json.load(open(f'{V}/{s}.json',encoding='utf-8'))}|{'Procreate Pocket'}
g=collections.defaultdict(list)
for r in csv.DictReader(open(V+'/yorumlar.csv',encoding='utf-8',newline='')):
    if int(r['rating'])<=3 and r['appName'] not in gor and len(r['content'])>=25: g[r['appName']].append(r)
ap=sorted(a for a in g if len(g[a])>=5); o=[r for a in ap for r in random.sample(g[a],4)]; random.shuffle(o); o=o[:140]
o=[dict(id=r['reviewId'],app=r['appName'],cat=r['category'],rating=r['rating'],text=' '.join((r['title']+'. '+r['content']).split())[:560]) for r in o]
json.dump(o,open(V+'/taze.json','w',encoding='utf-8'),ensure_ascii=False,indent=0); print(len(o),'yorum',len({r['app'] for r in o}),'uygulama')
for i,r in enumerate(o): print(i,'['+r['app'].split(':')[0][:14]+']',r['text'])
