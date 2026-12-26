# 다른 PC 조작: 닿지 않는 주소 · 처음 보는 인증서
from desk import *
g=G(port=48941); 
try:
    h=g.win(); g.hello(8); # viewer to a dead address, retry, cancel; then to itself with the certificate question
    g.click('다른 PC 조작',h,exact=True); ed=[c for c in kids(h) if 'EDIT' in cls(c).upper()][0]
    def go(a): u.SendMessageW(ed,12,0,C.cast(C.create_unicode_buffer(a),C.c_void_p)); g.click('연결',h,exact=True)
    def box(w=20):
        e=time.time()+w
        while time.time()<e:
            m=[x for x in alltops() if cls(x)=='#32770']
            if m: return m[0]
            time.sleep(.2)
    go('127.0.0.1:9'); m=box(); ok(m and any('연결하지 못했습니다' in title(c) for c in kids(m)),'dead address: says so'); snap(m,'viewer-dead.png'); b=[c for c in kids(m) if cls(c)=='Button']; u.PostMessageW(b[0],0xF5,0,0); time.sleep(1); m=box(); ok(m is not None,'retry tries again'); u.PostMessageW([c for c in kids(m) if cls(c)=='Button'][1],0xF5,0,0); time.sleep(1); ok(len(alltops())==1,'cancel closes the viewer')
    go('127.0.0.1:48941'); m=box(); ok(m and any('인증서 지문' in title(c) for c in kids(m)),'first time: fingerprint'); u.PostMessageW([c for c in kids(m) if cls(c)=='Button'][0],0xF5,0,0); time.sleep(5); v=g.win('127.0.0.1'); snap(v,'viewer.png'); ok(g.cfg()['knownHosts'].get('127.0.0.1:48941'),'kept'); print(g.log()[-300:])
finally: print('stopped',g.end())
print('all passed' if not BAD else BAD); sys.exit(len(BAD))
