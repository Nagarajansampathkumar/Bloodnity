"""Independent M0 wire checks. Never print the manifest or any secret."""
import json, socket, time
from pathlib import Path
project = Path(__file__).resolve().parents[1] / 'sandbox'
folder = Path.home()/'.bloodnity'
assert folder.stat().st_mode & 0o077 == 0
files = [p for p in folder.glob('*.json') if json.loads(p.read_text())['project']==str(project)]
file, = files
assert file.stat().st_mode & 0o077 == 0
m = json.loads(file.read_text())
def check(status, **override):
    q = dict(id='wire-test',version=1,op='ping',session=m['session'],token=m['token'],deadline=int(time.time()*1000)+1900)
    q.update(override)
    with socket.create_connection(('127.0.0.1',m['port']),2) as c:
        c.sendall(json.dumps(q).encode()+b'\n')
        line=c.makefile('rb').readline(65536)
        assert m['token'].encode() not in line
        reply=json.loads(line)
        assert reply['version']==1 and reply['status']==status, reply.get('status')
        print(status)
check('pong')
check('stale_session',session='wrong')
check('unauthorized',token='wrong',op='targets')
check('unsupported_version',version=2)
check('expired',deadline=1)
