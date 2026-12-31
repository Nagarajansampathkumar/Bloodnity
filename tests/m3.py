"""Selective persistence through the real CLI using a disposable Unity project."""
import shutil, subprocess, uuid
import m2 as driver

source=driver.project
project=source.with_name('sandbox-m3-'+uuid.uuid4().hex[:8])
scene=project/'Assets/Sandbox.unity'

def call(op, status='ok', **args):
    return driver.call(op,status,**args)[0]

def action(name):
    tmp=driver.signal.with_suffix('.tmp')
    tmp.write_text(name)
    tmp.replace(driver.signal)
    return driver.wait_reply(50)

def launch(phase):
    driver.log=project/(phase+'.log')
    driver.proc=subprocess.Popen([driver.unity,'-projectPath',project,'-executeMethod','KeepTrial.Start','-bloodnityM3','-logFile',driver.log])
    return driver.wait_reply(100)

def close():
    action('quit')
    assert driver.proc.wait(timeout=30)==0

def values(camera,light):
    targets=call('targets')['targets']
    fields={x['type']:x for x in targets}
    assert fields['Camera']['observed']==camera and fields['Light']['observed']==light,fields
    return fields

def change(item,value):
    return call('set','applied',target=item['target'],property=item['property'],unit=item['unit'],expected=item['observed'],mode='live',value=value)

def run():
    original=scene.read_bytes()
    launch('live')
    action('play')
    fields=values(60,1)
    action('runtime')
    fields=values(63,1)
    cam=change(fields['Camera'],72)
    assert cam['before']==63
    lamp=change(fields['Light'],1.5)
    staged=call('stage','pending',undo=cam['undo'])
    patch=staged['patch']
    assert not staged['persisted'] and patch['baseline']==60 and patch['desired']==72
    assert patch['path']=='field of view' and patch['scene'] and patch['objectId']
    assert call('diff')['patches']==[patch]
    call('apply','edit_mode_required',patchId=patch['id'])
    action('keep')
    secondary=call('stage','pending',undo=lamp['undo'])['patch']
    assert len(call('diff')['patches'])==2
    call('discard','discarded',patchId=secondary['id'])
    assert call('diff')['patches']==[patch]
    assert scene.read_bytes()==original
    action('clone')
    clone,=[x for x in call('targets')['targets'] if 'Runtime clone' in x['path']]
    assert not clone['canKeep']
    temp=change(clone,79)
    call('stage','not_authorable',undo=temp['undo'])
    assert call('diff')['patches']==[patch]
    print('PASS panel Keep, diff, discard, runtime clone rejected, no save during Play',flush=True)
    action('stop')
    assert scene.read_bytes()==original
    close()
    launch('review')
    action('review')
    call('apply','review_required',patchId=patch['id'])
    diff=call('diff')
    assert diff['patches']==[patch]
    apply=dict(patchId=patch['id'],review=diff['review'])
    action('reload')
    call('apply','review_required',**apply)
    apply['review']=call('diff')['review']
    action('conflict')
    assert call('apply','conflict',**apply)['observed']==65
    call('apply','review_required',**apply)
    assert scene.read_bytes()==original and call('diff')['patches']==[patch]
    action('reload')
    action('dirty')
    apply['review']=call('diff')['review']
    call('apply','dirty_scene',**apply)
    assert scene.read_bytes()==original
    action('reload')
    apply['review']=call('diff')['review']
    action('external')
    call('apply','scene_changed',**apply)
    assert scene.read_bytes()==original+b'\n# external edit\n'
    action('restore')
    action('reload')
    apply['review']=call('diff')['review']
    result=call('apply','saved',**apply)
    assert result['persisted'] and result['observed']==72 and not call('diff')['patches']
    assert scene.read_bytes()==original.replace(b'field of view: 60',b'field of view: 72',1)
    print('PASS restart, review, source conflict, unrelated dirty scene, selective save',flush=True)
    assert action('undo')['camera']==60
    assert action('reload')['camera']==72
    close()
    fresh=launch('reopen')
    assert fresh['camera']==72 and fresh['light']==1
    action('play')
    values(72,1)
    assert not call('diff')['patches']
    print('PASS Unity Undo, scene reopen and fresh Play: camera=72 light=1',flush=True)
    # Stage both fields, but approve only one at a time. The prior ticket must expire.
    pair=values(72,1)
    first=call('stage','pending',undo=change(pair['Camera'],60)['undo'])['patch']
    second=call('stage','pending',undo=change(pair['Light'],2)['undo'])['patch']
    action('stop')
    action('review')
    ticket=call('diff')['review']
    call('apply','saved',patchId=first['id'],review=ticket)
    assert scene.read_bytes()==original
    call('apply','review_required',patchId=second['id'],review=ticket)
    pending=call('diff')
    assert [x['id'] for x in pending['patches']]==[second['id']]
    call('apply','saved',patchId=second['id'],review=pending['review'])
    assert scene.read_bytes()==original.replace(b'm_Intensity: 1\n',b'm_Intensity: 2\n',1)
    print('PASS two staged fields, one authorization per save, stale ticket rejected',flush=True)
    close()
    assert (source/'Assets/Sandbox.unity').read_bytes()==original

if __name__=='__main__':
    assert __debug__
    print(project,flush=True)
    for sub in ['Assets','Packages','ProjectSettings']:
        shutil.copytree(source/sub,project/sub)
    driver.project=project
    driver.signal=project/'Library/keep-in'
    driver.response=project/'Library/keep-out'
    try: run()
    finally:
        if hasattr(driver,'proc') and driver.proc.poll() is None: close()
    # Only the freshly created test copy is removed on success. Keep failures for diagnosis.
    shutil.rmtree(project)
