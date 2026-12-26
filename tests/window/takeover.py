# 로그인 화면부터 켜 두는 부분이 꺼지면 창이 같은 기기들로 이어받고, 다시 켜지면 넘겨주는지
from desk import *
g=G(port=48942)
CX=ssl._create_unverified_context()
def post(b): return json.load(urllib.request.urlopen(urllib.request.Request('https://127.0.0.1:48942/api/pair',data=json.dumps(b).encode()),context=CX))
def paired(t):   # an upload is only taken from a paired device
    try: return json.load(urllib.request.urlopen(urllib.request.Request('https://127.0.0.1:48942/api/upload?name=a.txt',data=b'x',headers={'Authorization':'Bearer '+t}),context=CX)).get('ok')
    except Exception as e: return str(e)
def new(p,w=60):
    e=time.time()+w
    while time.time()<e:
        m=[x for x in alltops() if pid(x)!=p and 'FarHand' in title(x)]
        if m: return m[0]
        time.sleep(.3)
    return None
try:
    h=g.win(); g.hello(8); p=pid(h); g.click('로그인 화면부터 켜기'); m=[x for x in alltops() if cls(x)=='#32770'][0]; u.PostMessageW([c for c in kids(m) if cls(c)=='Button'][0],0xF5,0,0)
    h=new(p); ok(h,'sign-in part on'); g.hello(12); t=post({'pin':'123456','name':'Demo phone'})['token']; t2=post({'pin':'123456','name':'Old phone'})['token']; time.sleep(2.5); ok(paired(t)==True,'phone paired with the sign-in part')
    g.click('기기',h,exact=True); time.sleep(.5); i=[title(c) for c in kids(h)].index('Old phone'); b=[c for c in kids(h) if title(c)=='지우기']; order=[title(c) for c in kids(h) if title(c) in('Old phone','Demo phone')]; u.PostMessageW(b[order.index('Old phone')],0xF5,0,0); time.sleep(3); ok('401' in str(paired(t2)),'removed there'); 
    a=g.fake()['Agent']; subprocess.run(['taskkill','/F','/PID',str(a)],capture_output=True); p=pid(h); t0=time.time(); h=new(p); ok(h,f'the window takes over after {time.time()-t0:.0f} s'); ok(g.hello(8) is not None and paired(t)==True and '401' in str(paired(t2)),'same devices: the phone gets in, the removed one does not')
    # comes back
    x=Proc(f'"{EXE}" --headless --pipe --loopback --root "{g.dir}" --cfgdir "{g.dir}\\svc" --dry-input --test-pin 123456 --test-screen "{SCR}"',env={'NAMULABS_CMD_TEST':'gui6'}); p=pid(h); h=new(p,40); ok(h,'handed over again'); time.sleep(4); ok(paired(t)==True and '서버 시작' in open(g.dir+'/svc/host.log',encoding='utf-8').read().split('다시 해 봄')[-1],'and the sign-in part listens')
finally: print('stopped',g.end())
print('all passed' if not BAD else BAD); sys.exit(len(BAD))
