import json
import os
from pathlib import Path
import secrets
import socket
import subprocess
import tempfile
import threading
import time
import unittest

ROOT = Path(__file__).resolve().parent
CLI = ROOT / 'bloodnity'


class Controller(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=ROOT)
        self.addCleanup(tmp.cleanup)
        self.home = Path(tmp.name)
        self.project = self.home / 'Demo Project'
        self.project.mkdir()
        self.server = socket.socket()
        self.addCleanup(self.server.close)
        self.server.bind(('127.0.0.1', 0))
        self.server.listen()
        self.done = threading.Event()
        self.server.settimeout(0.05)
        self.secret = secrets.token_hex(32)
        self.manifest = dict(version=1, project=str(self.project), pid=os.getpid(),
                             port=self.server.getsockname()[1], session='current', token=self.secret)
        self.path = self.home / '.bloodnity' / f'{os.getpid()}.json'
        self.path.parent.mkdir(mode=0o700)
        self.save()
        self.request = dict(op='ping', id='p1')
        self.response = dict(version=1, id='p1', session='current', status='pong')

    def save(self):
        self.path.write_text(json.dumps(self.manifest))
        self.path.chmod(0o600)

    def serve(self):
        while True:
            try:
                conn, _ = self.server.accept()
                break
            except socket.timeout:
                if self.done.is_set():
                    return
        with conn:
            conn.settimeout(3)
            with conn.makefile('rb') as stream:
                line = stream.readline(65538)
                if not line.endswith(b'\n'):
                    return
                self.received = json.loads(line)
                data = json.dumps(self.response).encode() + b'\n'
                if self.response is None:
                    stream.read(1)
                    return
                conn.sendall(data[:5])
                time.sleep(0.01)
                conn.sendall(data[5:])
                try:
                    stream.read(1)  # client must finish without waiting for EOF
                except ConnectionResetError:
                    if len(data) <= 65537:
                        raise

    def run_cli(self):
        self.received = None
        thread = threading.Thread(target=self.serve)
        thread.start()
        self.start = time.time_ns() // 1000000
        self.proc = subprocess.run([CLI, self.project, json.dumps(self.request)],
                                   env=dict(os.environ, HOME=str(self.home)),
                                   capture_output=True, timeout=4)
        self.done.set()
        thread.join(4)
        self.assertFalse(thread.is_alive())
        self.assertFalse(self.secret.encode() in self.proc.stdout + self.proc.stderr)

    def test_stale_override(self):
        self.request.update(session='previous', op='set', value=72, expected=60)
        self.response.update(status='stale_session')
        self.run_cli()
        self.assertEqual(self.received['session'], 'previous')
        self.assertEqual(self.received['value'], 72)
        self.assertEqual(json.loads(self.proc.stdout), self.response)

    def refused(self, status):
        self.run_cli()
        self.assertTrue(self.received is None, 'unexpected TCP request')
        self.assertNotEqual(self.proc.returncode, 0)
        self.assertTrue(bool(self.proc.stdout), 'missing JSON diagnostic')
        self.assertEqual(json.loads(self.proc.stdout)['status'], status)

    def test_wrong_project(self):
        self.manifest['project'] = str(self.home)
        self.save()
        self.refused('no_session')

    def test_invalid_manifest(self):
        for key, value in [('version', 2), ('pid', 0), ('port', 0), ('token', ''), ('session', '')]:
            with self.subTest(key=key):
                original = self.manifest[key]
                self.manifest[key] = value
                self.save()
                self.done.clear()
                self.refused('invalid_manifest')
                self.manifest[key] = original

    def test_insecure_manifest(self):
        self.path.chmod(0o644)
        self.refused('insecure_manifest')

    def test_ambiguous_project(self):
        self.manifest['pid'] = os.getppid()
        self.path = self.path.with_name(f'{os.getppid()}.json')
        self.save()
        self.refused('ambiguous_session')

    def test_select_editor(self):
        self.manifest['pid'] = os.getppid()
        self.path = self.path.with_name(f'{os.getppid()}.json')
        self.save()
        self.request.update(editorPid=os.getpid())
        self.run_cli()
        self.assertEqual(json.loads(self.proc.stdout), self.response)
        self.assertNotIn('editorPid', self.received)

    def test_wrong_editor(self):
        self.request.update(editorPid=os.getppid())
        self.refused('no_session')

    def test_dead_editor(self):
        self.path.unlink()
        self.manifest['pid'] = 2147483647
        self.path = self.path.with_name('2147483647.json')
        self.save()
        self.refused('no_session')

    def test_invalid_request(self):
        for body in [[], {}, dict(id='x'), dict(self.request, value=float('nan')),
                     dict(self.request, session=1), dict(self.request, token='forbidden'),
                     dict(self.request, version=2), dict(self.request, text='x'*65536)]:
            self.request = body
            self.done.clear()
            self.refused('invalid_request')

    def test_bad_reply(self):
        for field, value in [('id', 'other'), ('session', 'other'), ('version', 2),
                             ('status', None), ('debug', self.secret), ('data', 'x'*65536)]:
            with self.subTest(field=field):
                original = self.response.copy()
                self.response[field] = value
                self.done.clear()
                self.run_cli()
                self.response = original
                self.assertNotEqual(self.proc.returncode, 0)
                self.assertTrue(bool(self.proc.stdout), 'missing JSON diagnostic')
                self.assertEqual(json.loads(self.proc.stdout)['status'], 'invalid_response')

    def test_timeout(self):
        self.response = None
        self.run_cli()
        self.assertIsNotNone(self.received)
        self.assertTrue(bool(self.proc.stdout), 'missing timeout diagnostic')
        self.assertEqual(json.loads(self.proc.stdout)['status'], 'timeout')
        self.assertNotEqual(self.proc.returncode, 0)

    def test_malformed_manifest(self):
        self.path.write_bytes(b'{')
        self.refused('invalid_manifest')

    def test_connection_refused(self):
        with socket.socket() as offline:
            offline.bind(('127.0.0.1', 0))
            self.manifest['port'] = offline.getsockname()[1]
        self.save()
        self.refused('transport_error')

    def test_usage(self):
        result = subprocess.run([CLI], capture_output=True)
        self.assertEqual(result.returncode, 2)
        self.assertEqual(json.loads(result.stdout)['status'], 'usage')

    def test_authenticated_ping(self):
        self.run_cli()
        self.assertIsNotNone(self.received, 'no complete request at fixture')
        self.assertTrue(self.received.pop('token') == self.secret)
        deadline = self.received.pop('deadline')
        self.assertIs(type(deadline), int)
        self.assertTrue(self.start + 1900 <= deadline <= self.start + 3800)
        self.assertEqual(self.received, dict(self.request, version=1, session='current'))
        self.assertEqual(self.proc.returncode, 0)
        self.assertEqual(self.proc.stdout.count(b'\n'), 1)
        self.assertEqual(json.loads(self.proc.stdout), self.response)


if __name__ == '__main__':
    unittest.main()
