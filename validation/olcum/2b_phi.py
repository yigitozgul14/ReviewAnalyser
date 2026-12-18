import json,sys,time,urllib.request
V,URL=sys.argv[1:3]; sys.path.insert(0,sys.argv[3]); from konular import KONU
S='Classify one app review. Topics:\n'+'\n'.join(f'{k} = {d}' for k,(_,d) in KONU.items())+'\nMost reviews have one or two topics. Pick only topics the review clearly states. Reply only with the letters separated by commas, or NONE.\n\nExample: "App crashes and support never answers." -> H,D\nExample: "Too expensive for what it does." -> U\nExample: "Great app." -> NONE'
o=[];t=time.time()
for r in json.load(open(V+'/test.json',encoding='utf-8')):
    b=json.dumps({'model':'phi-3.5-mini-instruct-trtrtx-gpu','temperature':0,'max_tokens':12,'messages':[{'role':'system','content':S},{'role':'user','content':'"'+r['text'][:560]+'" ->'}]}).encode()
    a=json.load(urllib.request.urlopen(urllib.request.Request(URL+'/v1/chat/completions',b,{'Content-Type':'application/json'}),timeout=120))['choices'][0]['message']['content'].split('\n')[0].upper()
    o.append([x.strip() for x in a.replace('.','').split(',') if x.strip() in KONU])
json.dump(o,open(V+'/phi.json','w')); print(round(time.time()-t),'sn', o[:12])
