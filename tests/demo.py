"""Run with the isolated sandbox launched with -executeMethod Demo.Start -bloodnityTest."""
import json, subprocess, time, uuid
from pathlib import Path
root = Path(__file__).resolve().parents[1]
project = root / 'sandbox'
control = project / 'Library' / 'demo-action'

def action(name):
    control.write_text(name)
    for _ in range(100):
        if not control.exists(): return
        time.sleep(.05)
    raise AssertionError('Sandbox did not acknowledge ' + name)

def call(op, status='ok', **args):
    body = dict(op=op, id=uuid.uuid4().hex, **args)
    result = subprocess.run([root/'controller/bloodnity', project, json.dumps(body)], capture_output=True,text=True,timeout=4)
    reply = json.loads(result.stdout)
    print(op, reply, flush=True)
    if reply['status'] in ('timeout','timeout_check_result') and op in ('set','undo'):
        return call('result',status,requestId=body['id'])
    assert reply['status']==status, reply
    return reply

if __name__=='__main__':
    assert any(json.loads(f.read_text())['project']==str(project) for f in (Path.home()/'.bloodnity').glob('*.json')), 'No connected sandbox'
    call('ping','pong')
    call('ping','stale_session',session='wrong')
    start = call('status')
    time.sleep(.35)
    assert call('status')['frame'] > start['frame'], 'Game stalled: enable Run In Background'
    targets = call('targets')['targets']
    def edit(prop,unit,old,new):
        target, = [x['target'] for x in targets if x['property']==prop]
        return dict(target=target,property=prop,unit=unit,expected=old,value=new,mode='live')
    camera=edit('camera.fieldOfView','degrees',60,72)
    light=edit('light.intensity','intensity',1,1.5)
    assert call('inspect',target=camera['target'])['observed']==60
    call('preview','preview',**camera)
    assert call('inspect',target=camera['target'])['observed']==60
    call('set','out_of_range',**dict(camera,value=111))
    cam=call('set','applied',**camera)
    assert cam['observed']==72 and cam['frame']>cam['writeFrame']
    action('hide')
    lamp=call('set','applied',**light)
    assert lamp['observed']==1.5 and lamp['frame']>lamp['writeFrame']
    action('reopen')
    action('undo-light')
    assert call('inspect',target=light['target'])['observed']==1
    assert call('undo','undone',undo=cam['undo'])['observed']==60
    action('disarm')
    call('set','disarmed',**camera)
    end=call('status')
    assert start['session']==end['session'] and end['frame']>start['frame'] and not end['armed']
    action('finish')
