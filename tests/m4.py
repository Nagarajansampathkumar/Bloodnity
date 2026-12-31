"""Exercise a registered game-owned field in a real sandbox Editor."""
import json, time
from m2 import action, call, sandbox_trial


def request(*args, **kwargs):
    return call(*args, **kwargs)[0]


def spin_target():
    items=request('targets')['targets']
    owners=[x for x in items if x['property']=='marker.spinSpeed']
    assert len(owners)==1, ('expected one registered marker.spinSpeed', [x['property'] for x in items])
    owner=owners[0]
    assert owner['type']=='Marker' and owner['unit']=='degrees/second'
    assert (owner['min'],owner['max'],owner['canKeep'])==(0,360,False)
    return owner['target']


def measure(start, expected, writes, out):
    first=action('spin-begin')
    limit=time.monotonic()+8
    while action('snapshot')['ticks']-first['ticks']<121:
        assert time.monotonic()<limit, 'Marker stopped advancing'
        time.sleep(.1)
    last=action('end')
    measured,worst=verify_window(start,first,last,expected,writes)
    sample=dict(start=first,finish=last,measured=measured,maxStepError=worst)
    (out/f'spin-{writes}.json').write_text(json.dumps(sample))


def verify_window(start,first,last,expected,writes,setting=None):
    for key in ('session','scene','marker','play','pid'):
        assert start[key]==first[key]==last[key],key
    assert last['ticks']-first['ticks']==len(last['yaw'])==len(last['frames'])>=121
    assert first['spinSpeed']==last['spinSpeed']==(expected if setting is None else setting)
    assert first['spinWrites']==last['spinWrites']==writes
    angles=last['yaw']
    # Shortest signed arc across the 360/0 wrap. No angle is read from the adapter.
    steps=[(b-a+180)%360-180 for a,b in zip(angles,angles[1:])]
    dt=[ms/1000 for ms in last['frames'][:-1]]
    measured=sum(steps)/sum(dt)
    worst=max(abs(angle-expected*seconds) for angle,seconds in zip(steps,dt))
    print(f"{len(steps)} steps, frames {first['frame']}–{last['frame']}: expected {expected}, measured {measured:.5f} deg/s, max step error {worst:.6f}°, writes {writes}",flush=True)
    assert abs(measured-expected)<.01 and worst<.002, 'actual rotation diverged from the setting'
    return measured,worst


def run(out):
    start=action('connect')
    target=spin_target()
    edit=dict(target=target,property='marker.spinSpeed',unit='degrees/second',expected=60,value=180,mode='live')
    request('set','disarmed',**edit)
    action('arm')
    for delta,status in [({'value':361},'out_of_range'),({'value':-1},'out_of_range'),
                         ({'expected':59},'conflict'),({'property':'transform.rotation'},'invalid_property_unit_or_mode'),
                         ({'unit':'radians/second'},'invalid_property_unit_or_mode')]:
        request('set',status,**dict(edit,**delta))
    preview=request('preview','preview',**edit)
    assert preview['before']==60 and preview['value']==180
    assert request('inspect',target=target)['observed']==60
    print('PASS discovery, read-only preview, permission, range, unit, ownership and conflict checks',flush=True)
    measure(start,60,0,out)
    applied=request('set','applied',id='speed-up',**edit)
    assert applied['observed']==applied['immediate']==180 and applied['frame']>applied['writeFrame']
    assert request('set','applied',id='speed-up',**edit)==applied
    request('stage','not_authorable',undo=applied['undo'])
    measure(start,180,1,out)
    restored=request('undo','undone',undo=applied['undo'])
    assert restored['observed']==60 and restored['frame']>restored['writeFrame']
    measure(start,60,2,out)
    assert request('status')['rows']==1
    second=request('set','applied',**edit)
    action('spin-external')
    request('undo','conflict',undo=second['undo'])
    measure(start,90,3,out)
    # Emulate another game rule taking ownership before next-frame verification.
    action('spin-override')
    replaced=request('set','overridden',**dict(edit,expected=90,value=120))
    assert replaced['immediate']==120 and replaced['observed']==90
    assert request('inspect',target=target)['observed']==90
    action('spin-disable')
    request('set','stale_target',**dict(edit,expected=90))
    action('spin-enable')
    action('disconnect')
    assert action('connect')['session']!=start['session']
    request('inspect','stale_target',target=target)
    assert request('inspect',target=spin_target())['observed']==90
    action('reenter')
    action('connect')
    assert request('inspect',target=spin_target())['observed']==60
    print('PASS one-shot write, no drift, undo, owner override, stale handle, live-only reset')


if __name__=='__main__':
    with sandbox_trial('m4') as folder:
        run(folder)
