# 모든 설정을 하나씩 · 빠르게 잇달아 바꾸고, 실행 방식을 돌아가며 바꿈: 창이 남아 있고 값이 그대로이고 다시 연결을 받는지
from desk import *
g=G({'maxWidth':1920})
BTN=lambda m:[c for c in kids(m) if cls(c)=='Button']
def answer(n=0,wait=5):   # message boxes
    e=time.time()+wait
    while time.time()<e:
        m=[x for x in alltops() if cls(x)=='#32770']
        if m: u.PostMessageW(BTN(m[0])[n],0xF5,0,0); time.sleep(.6); return title(m[0])
        time.sleep(.1)
def own(t,wait=5): c=g.find(t,None,wait=wait); u.PostMessageW(c,0xF5,0,0); time.sleep(.6)
try:
    h=g.win(); p=pid(h); g.hello(8); g.click('설정',h,exact=True); time.sleep(.6)
    t=time.time(); g.click('공유기에 포트 자동',h); own('이해했고 켭니다'); 
    ok(g.cfg()['upnp'],'UPnP on'); time.sleep(5); txt=[title(c) for c in kids(h)]; ok(not any('여는 중' in x for x in txt),'the state line moves on: '+str([x for x in txt if '열' in x or '찾지' in x][:2]))
    t=time.time(); g.click('공유기에 포트 자동',h); ok(not g.cfg()['upnp'] and time.time()-t<3,'UPnP off without freezing')
    g.click('포트포워딩 · 서버 없이',h); own('이해했고 켭니다'); time.sleep(2.5); c1=g.cfg()['p2pCode']; txt=[title(c) for c in kids(h)]; ok(g.cfg()['p2p'] and len(c1)>60 and not any('연결하는 중' in x for x in txt),'P2P on, state line moves on')
    g.click('새 코드',h); answer(0); ok(g.cfg()['p2pCode']!=c1,'new code'); g.click('포트포워딩 · 서버 없이',h); ok(not g.cfg()['p2p'],'P2P off')
    g.click('PIN 없이 바로 연결',h); own('위험을 알고 계속'); answer(0); ok(g.cfg()['noPin'] and g.hello()['nopin'],'no PIN on'); g.click('PIN 없이 바로 연결',h); ok(not g.cfg()['noPin'],'and off')
    for k in ('화면이 그대로면','원격 연결 중 PC 절전'): g.click(k,h)
    ok(g.cfg()['labs'].get('lab.idleFrames') and g.cfg()['labs'].get('lab.keepAwake'),'labs on')
    for i in range(12): u.PostMessageW(g.find('화면이 그대로면',h),0xF5,0,0)
    time.sleep(1.5); ok(g.cfg()['labs']['lab.idleFrames']==True,'twelve quick clicks end where they started')
    cb=[c for c in kids(h) if 'COMBOBOX' in cls(c).upper()]; ok(len(cb)==2,'two drop-downs')
    def pick(c,i): u.SendMessageW(c,0x14E,i,None); u.SendMessageW(u.GetParent(c),0x111,(1<<16)|(u.GetDlgCtrlID(c)&0xffff),C.c_void_p(c)); time.sleep(.6)
    pick(cb[0],0); ok(g.cfg()['maxWidth']==1280,'quality'); u.SendMessageW(cb[0],0x20A,(-120&0xffff)<<16,None); time.sleep(.3); ok(g.cfg()['maxWidth']==1280,'the wheel does not change it')
    u.PostMessageW(cb[1],0x14E,2,0); time.sleep(.2); u.PostMessageW(u.GetParent(cb[1]),0x111,(1<<16)|(u.GetDlgCtrlID(cb[1])&0xffff),cb[1]); time.sleep(.6); print('box:',answer(0)); ok(g.cfg()['language']=='en','language')
    g.click('앱을 켤 때 부팅',h); g.click('로그온하면 트레이',h); ed=[c for c in kids(h) if 'EDIT' in cls(c).upper() and title(c)=='DEMO-PC'][0]; u.SendMessageW(ed,12,0,C.cast(C.create_unicode_buffer('DEMO-PC-2'),C.c_void_p)); g.click('저장',h,exact=True); time.sleep(.3); snap(h,'pc-set-all.png')
    c=g.cfg(); print({k:c[k] for k in ('language','maxWidth','hostName','noPin','upnp','labs','setupVersion','bootAnim','runMode')}); ok(c['language']=='en' and c['maxWidth']==1280 and c['hostName']=='DEMO-PC-2' and c['setupVersion']==99 and c['bootAnim'] and g.fake()['Run'],'everything is kept after all of them'); ok(pid(g.win())==p and g.hello()['name']=='DEMO-PC-2','same window, still listening')
    # administrator mode, then a second start, then service, boot task, normal
    def wait_new(p):
        e=time.time()+40
        while time.time()<e:
            w=[x for x in alltops() if cls(x)!='#32770' and 'FarHand' in title(x) and pid(x)!=p]
            if w: return w[0]
            time.sleep(.2)
        raise SystemExit('window gone')
    for name,mode in (('관리자','admin'),('관리자 + 서비스','service'),('관리자 + 작업 스케줄러','boottask'),('일반','normal')):
        en={'관리자':'Administrator','관리자 + 서비스':'Administrator + service','관리자 + 작업 스케줄러':'Administrator + Task Scheduler','일반':'Normal'}[name]
        cur=g.win(); q=pid(cur); L=[c for c in kids(cur) if title(c).strip() in ('설정','Settings')]; u.PostMessageW(L[0],0xF5,0,0); time.sleep(.8)
        rb=[c for c in kids(cur) if title(c) in (name,en) or (mode=='boottask' and ('작업 스케줄러 (부팅' in title(c) or 'Task Scheduler (at boot' in title(c)))]; u.PostMessageW(rb[0],0xF5,0,0); time.sleep(.6)
        if mode in('service','boottask'): answer(0)
        n=wait_new(q); time.sleep(1); hi=g.hello(12); f=g.fake(); ok(hi and hi['name']=='DEMO-PC-2' and hi['nopin']==False and g.cfg()['runMode']==mode,f'{mode}: window back, listening, name kept, {f["Did"][-1:]} service={f["Service"]} task={f["Task"]} logon={f["Logon"]}')
        # second start: nothing new, window stays
        x=g.run(); time.sleep(2.5); ok(x.code()==0 and len([w for w in alltops() if 'FarHand' in title(w)])==1,'second start only shows the first')
        # closed to the tray, second start brings it back
        u.PostMessageW(g.win(),0x112,0xF060,0); time.sleep(.8); gone=not alltops(); g.run(); time.sleep(2); ok(gone and len(alltops())==1,'closed to the tray and back')
    print(g.log()[-700:]); ok('창 오류' not in g.log(),'no window errors')
finally: print('stopped',g.end())
print('all passed' if not BAD else BAD); sys.exit(len(BAD))
