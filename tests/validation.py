"""Run after check_session against the armed, unmodified demo."""
from check_session import m, socket, json, time
import uuid

def request(op, status='ok', **args):
    body = dict(version=1, session=m['session'], token=m['token'], op=op,
                deadline=int(time.time()*1000)+1900, id=uuid.uuid4().hex)
    body.update(args)
    with socket.create_connection(('127.0.0.1',m['port']),2) as c:
        c.sendall(json.dumps(body).encode()+b'\n')
        reply=json.loads(c.makefile('rb').readline(65536))
    assert reply['status']==status, reply.get('status')
    return reply

targets=request('targets')['targets']
assert len(targets)==3 and len({x['target'] for x in targets})==3
assert {x['type'] for x in targets}=={'Camera','Light','Marker'}
cam,=[x for x in targets if x['type']=='Camera']
edit=dict(target=cam['target'], property=cam['property'], unit='degrees', expected=60, mode='live', value=72)
for status, delta in [('conflict',dict(expected=55)),('invalid_number',dict(value='72')),('invalid_number',dict(value=float('nan'))),('out_of_range',dict(value=19)),('invalid_property_unit_or_mode',dict(unit='meters')),('stale_target',dict(target='[Bloodnity] Fixture'))]:
    request('set',status,**dict(edit,**delta))
key=uuid.uuid4().hex
first=request('preview','preview',id=key,**edit)
assert request('preview','preview',id=key,**edit)==first
request('set','id_conflict',id=key,**edit)
assert request('result','preview',requestId=key)['frame']==first['frame']
assert request('inspect',target=cam['target'])['observed']==60
assert request('status')['rows']==0
print('PASS validation, duplicate names, replay, ID collision, result, preview unchanged')
