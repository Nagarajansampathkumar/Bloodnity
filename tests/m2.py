"""Launch only the disposable sandbox. Run from the workspace root."""
import hashlib, json, os, subprocess, time, uuid, sys
from pathlib import Path
from contextlib import contextmanager
from demo import project, root

unity = Path(os.environ.get('UNITY_EDITOR_PATH', '/Applications/Unity/Hub/Editor/6000.6.8f1/Unity.app/Contents/MacOS/Unity'))
cli = root/'controller/bloodnity'
folder = project/'Library'
signal = folder/'m2-in'
response = folder/'m2-out'

def wait_reply(timeout):
    end = time.monotonic()+timeout
    while time.monotonic()<end:
        if response.exists():
            data = json.loads(response.read_text())
            response.unlink()
            assert data['pid']==proc.pid and not data.get('error'),data.get('error')
            return data
        if proc.poll() is not None: raise RuntimeError('Editor exited; see '+str(log))
        time.sleep(.01)
    raise TimeoutError('No sandbox response; see '+str(log))

def action(name):
    temp=signal.with_suffix('.tmp')
    temp.write_text(name)
    temp.replace(signal)
    return wait_reply(40 if name=='reenter' else 6)

def call(op, status='ok', **args):
    body=dict(op=op,editorPid=proc.pid,**args)
    body.setdefault('id',uuid.uuid4().hex)
    line=json.dumps(body)
    start=time.perf_counter_ns()
    result=subprocess.run([cli,project,line],capture_output=True,timeout=4)
    elapsed=(time.perf_counter_ns()-start)/1e6
    reply=json.loads(result.stdout)
    assert reply['status'] in status.split(),(op,status,reply)
    return reply,elapsed

def camera():
    target, = [x for x in call('targets')[0]['targets'] if x['type']=='Camera']
    assert target['observed']==60
    return dict(target=target['target'],property=target['property'],unit='degrees',expected=60,value=72,mode='live')

def guards():
    old=action('connect')
    edit=camera()
    call('set','disarmed',**edit)
    action('arm')
    action('stall')
    key=uuid.uuid4().hex
    call('set','timeout timeout_check_result',id=key,**edit)
    for _ in range(10):
        saved=call('result','applied pending',session=old['session'],requestId=key)[0]
        if saved['status']!='pending': break
        time.sleep(.05)
    assert saved['status']=='applied'
    assert saved['observed']==72 and saved['frame']>saved['writeFrame']
    replay=call('set','applied',id=key,**edit)[0]
    assert replay['undo']==saved['undo'] and replay['frame']==saved['frame']
    assert call('status')[0]['rows']==1
    call('set','id_conflict',id=key,**dict(edit,value=73))
    action('external')
    call('undo','conflict',undo=saved['undo'])
    assert call('inspect',target=edit['target'])[0]['observed']==66
    action('reset')
    action('override')
    assert call('set','overridden',**edit)[0]['observed']==66
    action('reset')
    action('pause')
    call('set','not_ready',**edit)
    action('resume')
    call('set','disarmed',**edit)
    action('arm')
    action('delete')
    call('set','stale_target',**edit)
    after=action('reenter')
    call('ping','no_session')
    assert after['play']!=old['play'] and not after['connected']
    state=action('connect')
    call('ping','stale_session',session=old['session'])
    call('inspect','stale_target',target=edit['target'])
    call('result','unknown',requestId=key)
    for _ in range(3):
        edit=camera()
        action('disconnect')
        call('ping','no_session')
        new=action('connect')
        assert state['session']!=new['session'] and not new['armed'] and new['rows']==0
        call('ping','stale_session',session=state['session'])
        call('inspect','stale_target',target=edit['target'])
        state=new
    action('disconnect')
    print('PASS timeout recovery, replay, conflict, override, pause, deletion, play re-entry, reconnect x3',flush=True)

def measure(phase, count):
    if phase!='disabled':
        action('connect'); action('arm')
        edit=camera()
    def change(i):
        values = edit if i%2==0 else dict(edit,expected=72,value=60)
        reply,ms=call('set','applied',session=state['session'],**values)
        assert reply['session']==state['session'] and reply['frame']>reply['writeFrame']
        assert reply['before']==values['expected'] and reply['immediate']==reply['observed']==values['value']
        return [reply['writeFrame'],reply['frame'],reply['observed'],ms]
    state=action('snapshot')
    if phase=='active':
        for i in range(6): change(i)
    time.sleep(.5)
    start=action('begin')
    changes=[]
    if phase=='active':
        for i in range(count): changes.append(change(i))
    else:
        time.sleep(max(1,count*.060))
    finish=action('end')
    for k in ('scene','marker','session','play','pid'):
        assert start[k]==finish[k],k
    assert finish['ticks']>start['ticks'] and finish['seconds']>start['seconds']
    assert finish['rows']-start['rows']==len(changes)
    assert len(finish['frames'])==finish['ticks']-start['ticks']
    if changes: assert finish['work'] and changes[-1][2]==60
    if phase!='disabled': action('disconnect')
    return dict(phase=phase,start=start,finish=finish,edits=changes)

def benchmark(count):
    for round_no, phases in enumerate([['disabled','idle','active'],['active','idle','disabled']],1):
        for phase in phases:
            data=measure(phase,count)
            data.update(round=round_no, binary=hashlib.sha256((cli.parent/'.bloodnity-tcp').read_bytes()).hexdigest())
            (out/f'{round_no}-{phase}.json').write_text(json.dumps(data,separators=(',',':')))
            print('PASS',round_no,phase,len(data['finish']['frames']),'frames',len(data['edits']),'edits',flush=True)

@contextmanager
def sandbox_trial(label):
    global proc, log, out
    assert __debug__
    assert not (project/'Temp/UnityLockfile').exists(), 'Close the sandbox before running a trial'
    folder.mkdir(exist_ok=True)
    signal.unlink(missing_ok=True); response.unlink(missing_ok=True)
    out=root/'results'/(label+'-'+uuid.uuid4().hex[:10])
    out.mkdir(parents=True)
    log=out/'editor.log'
    print(out,flush=True)
    proc=subprocess.Popen([unity,'-projectPath',project,'-executeMethod','Trials.Start','-bloodnityM2','-logFile',log])
    try:
        initial=wait_reply(90)
        assert not initial['connected'] and initial['ticks']>0
        yield out
    finally:
        if proc.poll() is None:
            action('quit')
            assert proc.wait(timeout=30)==0
    (out/'complete.txt').write_text('ok\n')

if __name__=='__main__':
    with sandbox_trial('m2'):
        guards()
        (out/'guards.txt').write_text('PASS: stall/recovery, replay, ID collision, conflict, override, pause, deletion, play re-entry, three reconnects\n')
        benchmark(4 if '--smoke' in sys.argv else 100)
