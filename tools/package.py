#!/usr/bin/env python3
"""Packs a mod folder into dist/<name>.zip, ready to unpack into RimWorld/Mods."""
import pathlib
import sys
import xml.etree.ElementTree as ET
import zipfile

folder, name = pathlib.Path(sys.argv[1]), sys.argv[2]
dist = pathlib.Path('dist')
dist.mkdir(exist_ok=True)
files = [p for p in sorted(folder.rglob('*')) if p.is_file() and not {'obj', 'bin', 'Stubs'} & set(p.parts) and p.suffix != '.pdb']
with zipfile.ZipFile(dist / f'{name}.zip', 'w', zipfile.ZIP_DEFLATED) as z:
    for p in files:
        if p.suffix == '.xml':
            ET.parse(p)
        z.write(p, pathlib.Path(name) / p.relative_to(folder))
    z.write('LICENSE', f'{name}/LICENSE')
    print('\n'.join(z.namelist()))
