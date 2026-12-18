# Konu tanimlari ve kelime kurallari. YALNIZCA egitim yorumlarina bakilarak yazildi, test okunmadan once sabitlendi.
KONU = {
 'H':('Hata / cokme','the app crashes, freezes, will not load, or a feature is broken and does not work'),
 'Y':('Yavaslik','the app is slow, laggy or takes forever to load'),
 'G':('Giris / hesap','cannot sign in, log in, sign up or access the account; password or verification problems'),
 'U':('Ucret / abonelik','price, subscription, paywall, usage limits, unwanted charges, cancellation or refund'),
 'A':('Arayuz / kullanim','the interface, layout or design is confusing, ugly or hard to use'),
 'D':('Destek','customer support is unhelpful, unreachable or does not reply'),
 'V':('Veri / senkron','data, files or notes are lost, or do not sync between devices'),
 'I':('Yapay zeka kalitesi','the AI gives wrong, useless or refused answers'),
 'O':('Eksik ozellik','a feature is missing, was removed, or the user asks for a new feature'),
 'R':('Reklam / acilir pencere','too many ads, promotions or pop-up prompts'),
}
KURAL = {
 'H':r"crash|freez|froze|glitch|\bbugs?\b|buggy|broken|\bbroke\b|not work|n[o']?t work|stopped working|stop(s|ped)? working|error|won.?t (load|open|let)|(will|does) ?n.t (load|open|connect)|not load|black screen|doesn.t (load|open|connect)|fails?\b|unable to|not functional",
 'Y':r"\bslow|\blag|takes? (forever|ages|so long|too long)|taking forever|sluggish|forever to",
 'G':r"log ?in|logg(ed|ing) (in|out)|log ?out|sign(ed|ing)? ?(in|up|out)|password|passcode|verification|two factor|2fa|authenticat|my account|locked out|locking me",
 'U':r"\bpay|\bpaid|subscri|premium|price|pricing|expensive|overpriced|charg|refund|cancel|\bfees?\b|free (trial|version)|money|paywall|\$|\bpoints\b|limit(ed)? (me|to)|my limit|greedy|\bplan\b",
 'A':r"\bui\b|\bux\b|interface|layout|intuitive|navigat|confus|user.friendly|design|hard to (use|find)|difficult to (use|navigate|find)|clunky|cluttered|screen reader|accessib",
 'D':r"support (team|is|was|who|has|and|never|agent)|customer (service|support)|contact(ed|ing)? |help desk|no (help|reply|response)|reach (customer|support)|agents?\b|emailed",
 'V':r"sync|sinking|disappear|lost (all|every|my|the)|files? lost|all .{0,20}(gone|lost)|\bgone\b|back ?up|data loss|deleted (all|my)",
 'I':r"\bai\b.{0,40}(bad|worst|wrong|useless|dumb|can.?t|can no longer|basura)|worst ai|wrong (answer|info)|hallucinat|safety settings|responses?\b|inaccurate",
 'O':r"please (add|bring|enable)|would be (nice|great|a game)|wish|missing|no (way|option) to|lacks?\b|add (a|the|an|more)|bring back|removed|there is no|offline|functionality|bare.?bone|desktop version",
 'R':r"\bads?\b|advertis|pop.?ups?|upsell|prompts? to|promot|reminder",
}
