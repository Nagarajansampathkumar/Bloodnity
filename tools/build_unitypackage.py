"""Build the standalone custom package with Unity in a disposable project."""
from pathlib import Path
import hashlib,json,os,shutil,subprocess,sys,tarfile,tempfile

root=Path(__file__).resolve().parents[1]
source=root/'unity/com.bloodnity.live'
manifest=json.loads((source/'package.json').read_text())
version=manifest['version']
dest=root/'dist'/f'Bloodnity-{version}.unitypackage'
dest.parent.mkdir(exist_ok=True)
unity=Path(sys.argv[1] if len(sys.argv)>1 else os.environ['UNITY_EDITOR_PATH']).resolve(strict=True)
with tempfile.TemporaryDirectory(prefix='bloodnity-export-') as temp:
    staging=Path(temp)
    for folder in ('Assets','ProjectSettings','Packages'):
        (staging/folder).mkdir()
    shutil.copyfile(root/'sandbox/ProjectSettings/ProjectVersion.txt',staging/'ProjectSettings/ProjectVersion.txt')
    (staging/'Packages/manifest.json').write_text(json.dumps({'dependencies':manifest['dependencies']}))
    asset=staging/'Assets/BloodnityLive'
    shutil.copytree(source/'Editor',asset/'Editor')
    shutil.copyfile(source/'Editor.meta',asset/'Editor.meta')
    shutil.copyfile(source/'LICENSE.md',asset/'LICENSE.md')
    shutil.copyfile(source/'LICENSE.md.meta',asset/'LICENSE.md.meta')
    (asset/'Version.txt').write_text(version+'\n')
    asset.with_suffix('.meta').write_text('fileFormatVersion: 2\nguid: 428b60a8472e48d2a7dc93aa50388bde\nfolderAsset: yes\n')
    (asset/'Version.txt.meta').write_text('fileFormatVersion: 2\nguid: e26963357c3a4d7c89d3b39ef375492d\n')
    log=staging/'export.log'
    archive=staging/dest.name
    command=[unity,'-batchmode','-nographics','-projectPath',staging,'-logFile',log,'-exportPackage','Assets/BloodnityLive',archive,'-quit']
    if subprocess.run(command).returncode or not archive.is_file():
        if log.exists():print(log.read_text(errors='replace')[-4000:])
        raise SystemExit('Unity export failed')
    expected={str(p.relative_to(staging).as_posix()):p for p in [asset,*asset.rglob('*')] if p.suffix!='.meta'}
    with tarfile.open(archive,'r:gz') as tar:
        seen=set()
        for entry in tar:
            if not entry.name.endswith('/pathname'):continue
            path=tar.extractfile(entry).read().decode().rstrip('\0\n')
            if path not in expected or path in seen:raise ValueError(path)
            seen.add(path)
            prefix=entry.name.rsplit('/',1)[0]
            if expected[path].is_file() and tar.extractfile(prefix+'/asset').read()!=expected[path].read_bytes():
                raise ValueError('Content mismatch '+path)
            tar.getmember(prefix+'/asset.meta')
        if seen!=set(expected):raise ValueError('Missing assets '+str(set(expected)-seen))
    shutil.copyfile(archive,dest)
dest.with_suffix('.unitypackage.sha256').write_text(hashlib.sha256(dest.read_bytes()).hexdigest()+'  '+dest.name+'\n')
print('Validated',dest)
