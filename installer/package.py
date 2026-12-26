"""Package only player-facing files, then verify every entry against the staging tree."""
from pathlib import Path
import sys,zipfile,hashlib
build,archive=map(Path,sys.argv[1:])
files=['LICENSE','NOTICE.md','ASSET_RIGHTS.md','安装与卸载.txt','游玩说明.txt','K9-Setup.exe','Godot_v4.7.2-stable_win64.exe','Godot-LICENSE.txt']
with zipfile.ZipFile(archive,'x',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    for name in files:
        src=build/'K9-RC1'/name
        z.write(src,'K9-RC1/'+name)
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
    assert z.namelist()==['K9-RC1/'+n for n in files]
    for n in z.namelist():
        assert z.read(n)==(build/n).read_bytes()
print(archive,archive.stat().st_size,hashlib.sha256(archive.read_bytes()).hexdigest())
