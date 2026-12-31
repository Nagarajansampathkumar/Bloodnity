"""Package the Editor sources with stable paths and timestamps."""
from pathlib import Path
import gzip
import hashlib
import json
import tarfile

root = Path(__file__).resolve().parents[1]
source = root / "unity/com.bloodnity.live"
manifest = json.loads((source / "package.json").read_text())
out = root / "dist" / f"{manifest['name']}-{manifest['version']}.tgz"
out.parent.mkdir(exist_ok=True)
with out.open("wb") as raw, gzip.GzipFile(filename="", fileobj=raw, mode="wb", mtime=0) as gz:
    with tarfile.open(fileobj=gz, mode="w", format=tarfile.USTAR_FORMAT) as tar:
        for path in sorted(source.rglob("*")):
            if path.is_symlink():
                raise ValueError(path)
            if not path.is_file() or path.name.startswith("."):
                continue
            info = tarfile.TarInfo("package/" + path.relative_to(source).as_posix())
            info.size = path.stat().st_size
            with path.open("rb") as data:
                tar.addfile(info, data)
digest = hashlib.sha256(out.read_bytes()).hexdigest()
out.with_suffix(".tgz.sha256").write_text(f"{digest}  {out.name}\n")
print(out)
