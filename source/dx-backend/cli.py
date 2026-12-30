import argparse
import json
import sys
from pathlib import Path
import audio
import pipeline

def main(argv=None):
    p=argparse.ArgumentParser(description='Rescue Team DX OST Tool')
    sub=p.add_subparsers(dest='command',required=True)
    scan=sub.add_parser('scan');scan.add_argument('--input',required=True)
    conv=sub.add_parser('convert');conv.add_argument('--input',required=True)
    conv.add_argument('--output',required=True)
    sel=conv.add_mutually_exclusive_group(required=True)
    sel.add_argument('--id',action='append',dest='ids');sel.add_argument('--all',action='store_true')
    conv.add_argument('--format',choices=list(pipeline.ff.FORMATS),default='FLAC')
    conv.add_argument('--language',choices=['ja','en','ko','zh-CN','zh-TW','fr','de','it','es'],default='ja')
    conv.add_argument('--mode',choices=['original','expand','loop_only'],default='original')
    conv.add_argument('--passes',type=int,default=2)
    conv.add_argument('--fade',type=float,default=0)
    conv.add_argument('--seam',type=float,default=0)
    conv.add_argument('--minutes',type=float,default=0)
    conv.add_argument('--overrides',help='JSON file mapping internal IDs to loop passes')
    conv.add_argument('--artist',default='noisycroak')
    conv.add_argument('--album',default='Pokémon Mystery Dungeon: Rescue Team DX')
    conv.add_argument('--composer',default='')
    conv.add_argument('--genre',default='Soundtrack')
    conv.add_argument('--title');conv.add_argument('--track',type=int);conv.add_argument('--cover');conv.add_argument('--overwrite',action='store_true')
    a=p.parse_args(argv)
    try:
        states=json.loads((pipeline.resource_dir()/'script_states.json').read_text(encoding='utf8'))
        catalog=json.loads((pipeline.resource_dir()/'catalog.json').read_text(encoding='utf8'))
        errors=[]
        rows=audio.scan(a.input,on_error=lambda path,e:errors.append({'path':path,'error':e}),script_states=states)
        if a.command=='scan':
            from dataclasses import asdict
            print(json.dumps({'clips':[asdict(c) for c in rows],'errors':errors},ensure_ascii=False,indent=2))
            return int(bool(errors))
        if not 1<=a.passes<=32 or not 0<=a.fade<=60 or not 0<=a.seam<=2000 or not 0<=a.minutes<=1440:
            raise ValueError('Invalid loop settings')
        pipeline.check_output(a.input,a.output)
        overrides=json.loads(Path(a.overrides).read_text(encoding='utf8')) if a.overrides else {}
        if not isinstance(overrides,dict):raise ValueError('Invalid overrides')
        if a.ids:
            missing=set(a.ids)-{c.id for c in rows}
            errors.extend({'id':i,'error':'Unknown ID'} for i in sorted(missing))
            rows=[c for c in rows if c.id in a.ids]
        if not rows:raise ValueError('No matching audio clips')
        failed=len(errors)
        for error in errors:print(json.dumps(error,ensure_ascii=False),file=sys.stderr)
        for c in rows:
            opts={'input':a.input,'format':a.format,'track_language':a.language,
                  'mode':a.mode,'passes':overrides.get(c.id,a.passes),'fade':a.fade,
                  'seam':a.seam,'minutes':0 if c.id in overrides else a.minutes,
                  'artist':a.artist,'album':a.album,'composer':a.composer,'genre':a.genre,
                  'cover':a.cover,'overwrite':a.overwrite,'title':a.title,'track':a.track}
            try:print('OK',pipeline.convert(c,a.output,opts,catalog))
            except Exception as e:
                failed+=1;print('ERROR',c.id,str(e),file=sys.stderr)
        return int(bool(failed))
    except KeyboardInterrupt:
        print('Cancelled',file=sys.stderr);return 130
    except (ValueError,OSError) as e:
        print('ERROR',str(e),file=sys.stderr);return 2

if __name__=='__main__':sys.exit(main())
