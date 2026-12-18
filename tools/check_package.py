"""Validate a development package while preserving the advertised source feed."""
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import sys
import zipfile

root = Path(__file__).resolve().parents[1]
feed = root / 'pluginmaster.json'
original = feed.read_bytes()
try:
    manifest = json.loads((root / 'HUDManager/bin/Release/HUDManagerFork.json').read_text(encoding='utf-8-sig'))
    subprocess.run([sys.executable, str(root / 'tools/package_release.py'), '--tag', 'v' + manifest['AssemblyVersion']], check=True)
    package = root / 'artifacts/HUDManagerFork.zip'
    assert hashlib.sha256(package.read_bytes()).hexdigest() == (root / 'artifacts/SHA256SUMS.txt').read_text().split()[0]
    with zipfile.ZipFile(package) as archive:
        assert archive.testzip() is None
        assert {'HUDManagerFork.dll', 'HUDManagerFork.json', 'HUDManagerFork.deps.json', 'YamlDotNet.dll', 'images/icon.png',
                'NOTICE.md', 'licenses/YamlDotNet.txt'} <= set(archive.namelist())
        actual = json.loads(archive.read('HUDManagerFork.json'))
        assert actual['Name'] == 'HUD Manager' and actual['InternalName'] == 'HUDManagerFork'
        assert actual['AssemblyVersion'] == manifest['AssemblyVersion']
        assert struct.unpack('>II', archive.read('images/icon.png')[16:24]) == (512, 512)
    print('Identity, package structure, runtime dependency, notices, icon and checksum passed.')
finally:
    feed.write_bytes(original)
