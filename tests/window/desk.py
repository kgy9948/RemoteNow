# 창 시험 도구: 보이지 않는 데스크톱에서 켜고, 글자로 컨트롤을 찾아 신호를 보낸다 (커서 · 포커스를 빼앗지 않음).
# 서비스 · 작업 스케줄러 · 관리자 확인은 가짜 (host/src/FakeWindows.cs). 환경 변수는 host.test.js 와 같음 + SHOTS (그림 폴더, 없어도 됨)
import json,shutil,tempfile,subprocess,urllib.request,ssl
import ctypes as C,time,sys,os
from ctypes import wintypes as W
from PIL import Image
u=C.windll.user32; g=C.windll.gdi32; k=C.windll.kernel32; u.SetProcessDpiAwarenessContext(C.c_void_p(-4))
u.CreateDesktopW.restype=C.c_void_p; u.SetThreadDesktop.argtypes=[C.c_void_p]; u.CreateDesktopW.argtypes=[W.LPCWSTR,C.c_void_p,C.c_void_p,W.DWORD,W.DWORD,C.c_void_p]
NAME='farhandtest%d'%os.getpid()
D=u.CreateDesktopW(NAME,None,None,0,0x10000000,None); assert D and u.SetThreadDesktop(D)
class SI(C.Structure): _fields_=[('cb',W.DWORD),('a',W.LPWSTR),('desk',W.LPWSTR),('t',W.LPWSTR),('n',W.DWORD*7),('fl',W.DWORD),('sw',W.WORD),('c2',W.WORD),('r2',C.c_void_p),('hi',W.HANDLE),('ho',W.HANDLE),('he',W.HANDLE)]
class PI(C.Structure): _fields_=[('hp',W.HANDLE),('ht',W.HANDLE),('pid',W.DWORD),('tid',W.DWORD)]
class SA(C.Structure): _fields_=[('n',W.DWORD),('d',C.c_void_p),('i',W.BOOL)]
k.CreateFileW.restype=W.HANDLE; k.CreateFileW.argtypes=[W.LPCWSTR,W.DWORD,W.DWORD,C.c_void_p,W.DWORD,W.DWORD,W.HANDLE]
class Proc:
    def __init__(s,cmd,cwd=None,out=None,env=None):
        si=SI(); si.cb=C.sizeof(SI); si.desk=NAME; pi=PI(); inh=False
        if out:
            sa=SA(C.sizeof(SA),None,True); h=k.CreateFileW(out,0x40000000,3,C.byref(sa),2,0x80,None); si.fl=0x100; si.ho=h; si.he=h; inh=True
        old={}
        for a,b in (env or {}).items(): old[a]=os.environ.get(a); os.environ[a]=b
        assert k.CreateProcessW(None,C.create_unicode_buffer(cmd),None,None,inh,0,None,cwd,C.byref(si),C.byref(pi)),k.GetLastError()
        s.h=pi.hp; s.pid=pi.pid
    def code(s): c=W.DWORD(); k.GetExitCodeProcess(W.HANDLE(s.h),C.byref(c)); return None if c.value==259 else c.value
    def kill(s): k.TerminateProcess(W.HANDLE(s.h),1)
    def tops(s,minw=150):
        r=[]
        def f(h,_):
            d=W.DWORD(); u.GetWindowThreadProcessId(h,C.byref(d))
            if d.value==s.pid and u.IsWindowVisible(h) and rect(h)[2]>minw: r.append(h)
            return True
        u.EnumWindows(P(f),0); return r
P=C.WINFUNCTYPE(W.BOOL,W.HWND,W.LPARAM)
def rect(h): r=W.RECT(); u.GetWindowRect(h,C.byref(r)); return r.left,r.top,r.right-r.left,r.bottom-r.top
def title(h): b=C.create_unicode_buffer(300); u.SendMessageW(h,13,300,C.cast(b,C.c_void_p)); return b.value
def shot(h,path):
    _,_,w,hh=rect(h); dc=u.GetDC(0); m=g.CreateCompatibleDC(dc); b=g.CreateCompatibleBitmap(dc,w,hh); g.SelectObject(m,b); u.PrintWindow(h,m,2)
    class BI(C.Structure): _fields_=[('s',W.DWORD),('w',W.LONG),('h',W.LONG),('p',W.WORD),('b',W.WORD),('c',W.DWORD),('z',W.DWORD*5)]
    bi=BI(40,w,-hh,1,32); buf=C.create_string_buffer(w*hh*4); g.GetDIBits(m,b,0,hh,buf,C.byref(bi),0)
    Image.frombuffer('RGB',(w,hh),buf,'raw','BGRX',0,1).save(path); g.DeleteObject(b); g.DeleteDC(m); u.ReleaseDC(0,dc)
u.SendMessageW.argtypes=[W.HWND,W.UINT,W.WPARAM,C.c_void_p]; u.PostMessageW.argtypes=[W.HWND,W.UINT,W.WPARAM,W.LPARAM]
EXE=os.environ['FARHAND_EXE'].replace('/','\\'); SCR=os.environ['FARHAND_SCREEN']
def cls(h): b=C.create_unicode_buffer(200); u.GetClassNameW(h,b,200); return b.value
def pid(h): d=W.DWORD(); u.GetWindowThreadProcessId(h,C.byref(d)); return d.value
def alltops():
    r=[]
    def f(h,_):
        if u.IsWindowVisible(h) and rect(h)[2]>150 and not cls(h).startswith(('IME','MSCTF')) and title(h)!='': r.append(h)
        return True
    u.EnumDesktopWindows.argtypes=[C.c_void_p,P,W.LPARAM]; u.EnumDesktopWindows(D,P(f),0); return r
def kids(h):
    r=[]
    def f(c,_):
        if u.IsWindowVisible(c): r.append(c)
        return True
    u.EnumChildWindows(h,P(f),0); return r
class G:
    def __init__(s,cfg=None,extra='',port=48940):
        s.dir=tempfile.mkdtemp(prefix='farhand-gui-'); s.port=port; json.dump(dict({'port':port,'hostName':'DEMO-PC','setupVersion':99,'bootAnim':False,'language':'ko','downloadDir':s.dir+'\\in'},**(cfg or {})),open(s.dir+'/config.json','w'))
        s.cmd=f'"{EXE}" --loopback --cfgdir "{s.dir}" --dry-input --test-pin 123456 --test-screen "{SCR}" --no-elevate {extra}'; s.pids=[]; s.run()
    def run(s,extra=''): p=Proc(s.cmd+' '+extra,env={'NAMULABS_CMD_TEST':'gui%d'%s.port}); s.pids.append(p.pid); return p
    def win(s,t='FarHand',wait=20):
        e=time.time()+wait
        while time.time()<e:
            for h in alltops():
                if t in title(h): return h
            time.sleep(.1)
        raise SystemExit(f'no window {t!r}; have {[title(h) for h in alltops()]}')
    def find(s,t,h=None,wait=10,exact=False):
        e=time.time()+wait
        while time.time()<e:
            for w in ([h] if h else alltops()):
                for c in kids(w):
                    x=title(c)
                    if (x.strip()==t if exact else t in x): return c
            time.sleep(.1)
        raise SystemExit(f'not found {t!r}; have {[title(c)[:30] for w in alltops() for c in kids(w)][:60]}')
    def has(s,t,h=None):
        return any(t in title(c) for w in ([h] if h else alltops()) for c in kids(w))
    def click(s,t,h=None,**k): c=s.find(t,h,**k); u.PostMessageW(c,0xF5,0,0); time.sleep(.5); return c
    def cfg(s): return json.load(open(s.dir+'/config.json',encoding='utf-8-sig'))
    def fake(s):
        try: return json.load(open(s.dir+'/fake-windows.json'))
        except Exception: return {}
    def log(s): return open(s.dir+'/host.log',encoding='utf-8').read()
    def hello(s,wait=0):
        e=time.time()+wait; cx=ssl._create_unverified_context()
        while True:
            try: return json.load(urllib.request.urlopen(f'https://127.0.0.1:{s.port}/api/hello',context=cx,timeout=2))
            except Exception:
                if time.time()>=e: return None
                time.sleep(.2)
    def end(s):
        # own processes only: those whose command line has this test folder
        o=subprocess.run(['powershell','-NoProfile','-Command',"Get-CimInstance Win32_Process -Filter \"Name='FarHand.exe'\" | Where-Object { $_.CommandLine -like '*"+os.path.basename(s.dir)+"*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force; $_.ProcessId }"],capture_output=True,text=True).stdout.split()
        time.sleep(.5); shutil.rmtree(s.dir,ignore_errors=True); return o
def snap(h,name):
    if os.environ.get('SHOTS'): shot(h,os.environ['SHOTS']+'/'+name)
BAD=[]
def ok(c,what):
    print(('ok   ' if c else 'FAIL ')+what,flush=True); (None if c else BAD.append(what))
