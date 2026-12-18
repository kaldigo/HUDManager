"""Package the built HUDManager identity without changing upstream version fields."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import struct
import zipfile

parser = argparse.ArgumentParser()
parser.add_argument('--tag', required=True)
parser.add_argument('--changelog-file')
args = parser.parse_args()
if not re.fullmatch(r'v\d+\.\d+\.\d+\.\d+', args.tag):
    parser.error('A four-part immutable release tag is required')
root = Path(__file__).resolve().parents[1]
build = root / 'HUDManager/bin/Release'
output = root / 'artifacts'
output.mkdir(exist_ok=True)
manifest = json.loads((build / 'HUDManagerFork.json').read_text(encoding='utf-8-sig'))
assert manifest['InternalName'] == 'HUDManagerFork' and manifest['Name'] == 'HUD Manager'
assert manifest['AssemblyVersion'] == args.tag[1:] and manifest['DalamudApiLevel'] == 15
assert manifest['RepoUrl'] == 'https://github.com/kaldigo/HUDManager'
assert struct.unpack('>II', (build / 'images/icon.png').read_bytes()[16:24]) == (512, 512)
manifest['Changelog'] = (Path(args.changelog_file).read_text(encoding='utf-8').strip() if args.changelog_file else
    'Uses the installable HUDManagerFork identity and automatically copies existing HUD Manager settings on first load. Adds optional import conversion using sender resolution/UI scale, inherited full exports, optional Expanded Hotbars Plus sharing and a matching icon. In-game acceptance remains pending.')
package = output / 'HUDManagerFork.zip'
with zipfile.ZipFile(package, 'w', zipfile.ZIP_DEFLATED) as archive:
    for name in ['HUDManagerFork.dll', 'HUDManagerFork.deps.json', 'YamlDotNet.dll', 'images/icon.png']:
        archive.write(build / name, name)
    archive.writestr('HUDManagerFork.json', json.dumps(manifest, indent=2) + '\n')
    archive.write(root / 'NOTICE.md', 'NOTICE.md')
    archive.write(root / 'licenses/YamlDotNet.txt', 'licenses/YamlDotNet.txt')
url = f'https://github.com/kaldigo/HUDManager/releases/download/{args.tag}/HUDManagerFork.zip'
manifest.update(DownloadLinkInstall=url, DownloadLinkUpdate=url, DownloadLinkTesting=url)
feed = json.dumps([manifest], indent=2) + '\n'
(output / 'pluginmaster.json').write_text(feed, encoding='utf-8')
(root / 'pluginmaster.json').write_text(feed, encoding='utf-8')
(output / 'SHA256SUMS.txt').write_text(f'{hashlib.sha256(package.read_bytes()).hexdigest()}  {package.name}\n')
print(f'Packaged HUDManagerFork {manifest["AssemblyVersion"]}')
