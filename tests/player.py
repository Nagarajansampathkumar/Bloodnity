"""Check the local macOS sandbox build, never a game project."""
import subprocess, time
from pathlib import Path
from demo import root

contents=root/'build/Sandbox.app/Contents'
assert contents.is_dir(), 'Build sandbox player first'
assert not list(contents.rglob('Bloodnity.Editor*'))
assert not list(contents.rglob('*.blood'))
assert not list(contents.rglob('.bloodnity'))
exe,=[p for p in (contents/'MacOS').iterdir() if p.is_file()]
log=root/'build/player.log'
with subprocess.Popen([exe,'-batchmode','-nographics','-logFile',log]) as proc:
    try:
        time.sleep(3)
        assert 'Initialize engine version' in log.read_text()
        for _ in range(3):
            result=subprocess.run(['lsof','-nP','-a','-p',str(proc.pid),'-iTCP','-sTCP:LISTEN'],capture_output=True)
            assert result.returncode==1 and not result.stdout and not result.stderr,result
            assert not (Path.home()/'.bloodnity'/f'{proc.pid}.json').exists()
            assert proc.poll() is None
            time.sleep(.5)
    finally:
        if proc.poll() is None: proc.terminate()
        proc.wait(timeout=10)
print('PASS standalone: Editor assembly absent; no manifest or TCP listener sampled')
