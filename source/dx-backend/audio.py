"""Read-only Unity/FSB inspection and decoding. All frame positions are PCM frames."""
from __future__ import annotations
import io
import json
import struct
import wave
from pathlib import Path
from dataclasses import dataclass, asdict

FREQUENCIES = {1:8000,2:11000,3:11025,4:16000,5:22050,6:24000,7:32000,8:44100,9:48000}
AUDIO_EXT = {'.wav','.flac','.mp3','.m4a','.ogg','.opus','.aif','.aiff','.fsb','.fsb5'}

@dataclass
class Clip:
    path: str
    id: str
    object_id: int = 0
    rate: int = 0
    channels: int = 0
    frames: int = 0
    codec: str = ''
    resource: str = ''
    loop_state: str = 'unknown'
    loop_start: int | None = None
    loop_end: int | None = None  # exclusive
    error: str = ''

def fsb_header(data: bytes):
    if len(data)<60 or data[:4]!=b'FSB5':
        raise ValueError('Invalid FSB5 header')
    _, version, count, headers, names, size, mode = struct.unpack_from('<4s6I',data)
    if version not in (0,1) or count<1 or count>65536:
        raise ValueError('Unsupported FSB5 version or sample count')
    pos=64 if version==0 else 60
    limit=pos+headers
    if limit+names+size>len(data):
        raise ValueError('Truncated FSB5 resource')
    samples=[]
    for _ in range(count):
        if pos+8>limit: raise ValueError('Truncated FSB5 sample header')
        v=struct.unpack_from('<Q',data,pos)[0]; pos+=8
        more=v&1; rate=FREQUENCIES.get((v>>1)&15,0)
        channels=((v>>5)&1)+1; frames=v>>34; loop=None
        while more:
            if pos+4>limit: raise ValueError('Truncated FSB5 chunk')
            x=struct.unpack_from('<I',data,pos)[0];pos+=4
            more=x&1; length=(x>>1)&0xffffff; typ=x>>25
            if pos+length>limit: raise ValueError('Invalid FSB5 chunk size')
            chunk=data[pos:pos+length];pos+=length
            if typ==1 and length==1: channels=chunk[0]
            if typ==2 and length==4: rate=struct.unpack('<I',chunk)[0]
            if typ==3 and length==8:
                start,end=struct.unpack('<II',chunk)
                if 0<=start<=end<frames: loop=(start,end+1)
        samples.append(dict(rate=rate,channels=channels,frames=frames,loop=loop))
    return mode,samples

def bundle_objects(path):
    import UnityPy
    from UnityPy.helpers.ResourceReader import get_resource_data
    env=UnityPy.load(str(path))
    for obj in env.objects:
        if obj.type.name!='AudioClip': continue
        a=obj.read(); r=a.m_Resource
        raw=(get_resource_data(r.m_Source,obj.assets_file,r.m_Offset,r.m_Size)
             if r else bytes(a.m_AudioData or b''))
        yield obj,a,r,raw

def inspect_bundle(path: Path, script_states=None):
    rows=[]
    for obj,a,r,raw in bundle_objects(path):
        c=Clip(str(path),a.m_Name or path.stem,obj.path_id,
               a.m_Frequency or 0,a.m_Channels or 0,round((a.m_Length or 0)* (a.m_Frequency or 0)),
               'Unity '+str(a.m_CompressionFormat),r.m_Source if r else '')
        if raw[:4]==b'FSB5':
            mode,samples=fsb_header(raw)
            if (a.m_SubsoundIndex or 0)>=len(samples): raise ValueError('Invalid subsound index')
            s=samples[a.m_SubsoundIndex or 0]
            c.codec='FSB5 Vorbis' if mode==15 else 'FSB5 '+str(mode)
            c.rate=s['rate'] or c.rate; c.channels=s['channels']; c.frames=s['frames']
            if s['loop']:
                c.loop_state='loop'; c.loop_start,c.loop_end=s['loop']
        states=(script_states or {}).get(c.id,[])
        if c.loop_state=='unknown' and states and all(x is False for x in states):
            c.loop_state='once'
        rows.append(c)
    return rows

def wav_info(path):
    with wave.open(str(path),'rb') as w:
        c=Clip(str(path),path.stem,rate=w.getframerate(),channels=w.getnchannels(),
               frames=w.getnframes(),codec='PCM '+str(w.getsampwidth()*8))
    # RIFF smpl loop ends are inclusive.
    with open(path,'rb') as f:
        head=f.read(12)
        if head[:4]!=b'RIFF': return c
        while True:
            h=f.read(8)
            if len(h)<8: break
            name,n=struct.unpack('<4sI',h)
            if name==b'smpl' and n>=60:
                b=f.read(60)
                count=struct.unpack_from('<I',b,28)[0]
                if count:
                    start,end=struct.unpack_from('<II',b,44)
                    if 0<=start<=end<c.frames:
                        c.loop_state='loop'; c.loop_start=start;c.loop_end=end+1
                break
            f.seek(n+(n&1),1)
    return c

def inspect_file(path: Path):
    if path.suffix.lower()=='.wav':
        try: c=wav_info(path)
        except (wave.Error,EOFError): c=Clip(str(path),path.stem,codec='WAV')
    elif path.suffix.lower() in {'.fsb','.fsb5'}:
        mode,ss=fsb_header(path.read_bytes()); c=Clip(str(path),path.stem)
        if len(ss)!=1: raise ValueError('Only single-sample FSB files are supported')
        s=ss[0]; c.rate=s['rate'];c.channels=s['channels'];c.frames=s['frames'];c.codec='FSB5 '+str(mode)
        if s['loop']:c.loop_state='loop';c.loop_start,c.loop_end=s['loop']
    else:
        from mutagen import File
        m=File(str(path)); c=Clip(str(path),path.stem,codec=path.suffix[1:].upper())
        if m and m.info:
            c.rate=getattr(m.info,'sample_rate',0);c.channels=getattr(m.info,'channels',0)
            c.frames=round(getattr(m.info,'length',0)*c.rate)
            tags={str(k).lower():v for k,v in (m.tags or {}).items()}
            try:
                def val(k): return int(str(tags[k][0]).split()[0])
                start=val('loopstart')
                end=val('loopend') if 'loopend' in tags else start+val('looplength')
                if 0<=start<end<=c.frames: c.loop_state='loop';c.loop_start=start;c.loop_end=end
            except (KeyError,ValueError,TypeError,IndexError): pass
    side=path.with_suffix(path.suffix+'.loop.json')
    if side.is_file():
        d=json.loads(side.read_text(encoding='utf-8-sig'))
        state=d.get('state')
        if state=='once': c.loop_state='once';c.loop_start=c.loop_end=None
        elif state=='loop':
            start,end=int(d['start']),int(d['end'])
            if not 0<=start<end<=c.frames: raise ValueError('Invalid sidecar loop range')
            c.loop_state='loop';c.loop_start=start;c.loop_end=end
        else: raise ValueError('Invalid sidecar state')
    return c

def resolve_input(folder):
    p=Path(folder).expanduser().resolve()
    if not p.is_dir(): raise ValueError('Input folder does not exist')
    for rel in ('Data/StreamingAssets/ab','StreamingAssets/ab'):
        q=p/rel
        if q.is_dir(): return q
    return p

def scan(folder, stop=None, on_error=None, script_states=None):
    root=resolve_input(folder)
    bundles=sorted(root.rglob('*.ab'))
    if bundles:
        bgm=[p for p in bundles if 'bgm' in p.stem.lower()]
        bundles=bgm or bundles
    files=bundles+sorted(p for p in root.rglob('*') if p.is_file() and p.suffix.lower() in AUDIO_EXT)
    rows=[]
    for p in files:
        if stop and stop.is_set(): break
        try:
            rows.extend(inspect_bundle(p,script_states) if p.suffix.lower()=='.ab' else [inspect_file(p)])
        except Exception as e:
            if on_error: on_error(str(p),str(e))
    return rows

def decode(c:Clip, dest:Path, ffmpeg, stop=None):
    from ffmpeg_tools import run_ffmpeg
    from pipeline import tool, run_tool
    if stop and stop.is_set(): raise InterruptedError('Cancelled')
    path=Path(c.path)
    raw_path=dest.with_suffix('.fsb')
    def decode_fsb(source):
        vgm=tool('vgmstream/vgmstream-cli.exe')
        if not vgm: raise RuntimeError('vgmstream-cli.exe not found')
        run_tool([vgm,'-i','-W','1','-o',str(dest),str(source)],stop)
    if path.suffix.lower()=='.ab':
        for obj,a,r,raw in bundle_objects(path):
            if obj.path_id!=c.object_id: continue
            if raw[:4]==b'FSB5':
                _,samples=fsb_header(raw)
                if len(samples)!=1:raise ValueError('Multiple FSB subsounds')
                raw_path.write_bytes(raw)
                decode_fsb(raw_path)
                raw_path.unlink()
            else:
                suffix={b'RIFF':'.wav',b'OggS':'.ogg'}.get(raw[:4],'.m4a' if raw[4:8]==b'ftyp' else '')
                if not suffix:raise ValueError('Unsupported AudioClip resource')
                raw_path=dest.with_suffix(suffix);raw_path.write_bytes(raw)
                run_ffmpeg(ffmpeg,['-v','error','-y','-i',str(raw_path),'-c:a','pcm_s16le',str(dest)],stop)
                raw_path.unlink()
            break
        else: raise ValueError('AudioClip not found')
    elif path.suffix.lower() in {'.fsb','.fsb5'}:
        decode_fsb(path)
    else:
        run_ffmpeg(ffmpeg,['-v','error','-y','-i',str(path),'-map','0:a:0','-c:a','pcm_s16le',str(dest)],stop)
    with wave.open(str(dest),'rb') as w:
        if c.rate and w.getframerate()!=c.rate: raise ValueError('Decoded sample rate differs from source')
        if c.channels and w.getnchannels()!=c.channels: raise ValueError('Decoded channels differ from source')
        return w.getnframes(),w.getframerate(),w.getnchannels()
