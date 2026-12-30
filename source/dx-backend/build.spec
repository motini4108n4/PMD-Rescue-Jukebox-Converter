# Build from this directory with: python -m PyInstaller --clean build.spec
from pathlib import Path
from PyInstaller.utils.hooks import collect_all

root=Path(SPECPATH)
datas=[(str(root/'locales'),'locales'),(str(root/'catalog.json'),'.'),
       (str(root/'script_states.json'),'.')]
binaries=[]
hidden=[]
for package in ('UnityPy','tpk_ar'):
    d,b,h=collect_all(package)
    datas+=d;binaries+=b;hidden+=h
a=Analysis([str(root/'launcher.py')],pathex=[str(root)],binaries=binaries,
           datas=datas,hiddenimports=hidden,excludes=['numpy','matplotlib','pytest',
               'fmod_toolkit','pyfmodex','archspec'])
pyz=PYZ(a.pure)
gui=EXE(pyz,a.scripts,[],exclude_binaries=True,name='RescueTeamDX_OST_Tool',
        console=False,debug=False)
cli=EXE(pyz,a.scripts,[],exclude_binaries=True,name='RescueTeamDX_OST_CLI',
        console=True,debug=False)
coll=COLLECT(gui,cli,a.binaries,a.datas,strip=False,upx=False,name='RescueTeamDX_OST_Tool')
