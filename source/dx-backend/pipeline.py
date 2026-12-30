from __future__ import annotations
import array
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
import wave
from pathlib import Path
import audio
import ffmpeg_tools as ff
import loop_expand
from tag_backend import write_tags

def exe_dir():
    return Path(sys.executable).resolve().parent if getattr(sys,'frozen',False) else Path(__file__).resolve().parent

def resource_dir():
    return Path(getattr(sys,'_MEIPASS',Path(__file__).resolve().parent))

def tool(name):
    for p in (exe_dir().parent/'tools'/name,resource_dir()/'tools'/name,exe_dir()/'tools'/name,Path(__file__).resolve().parents[2]/'tools'/name):
        if p.is_file():return str(p)
    return shutil.which(name)

def safe_name(s):
    s=re.sub(r'[<>:"/\\|?*\x00-\x1f]','_',s).strip(' .')
    if not s: s='track'
    if re.match(r'^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)',s,re.I): s='_'+s
    return s[:150].rstrip(' .')

def check_output(source,output):
    src=Path(source).resolve(); out=Path(output).resolve()
    if not str(output).strip(): raise ValueError('Output folder is empty')
    if out==src or src in out.parents: raise ValueError('Output must be outside the input folder')
    if any(p.name.lower()=='romfs' for p in (out,*out.parents)):
        raise ValueError('Output cannot be inside RomFS')
    return out

def check_stop(stop):
    if stop and stop.is_set(): raise InterruptedError('Cancelled')

def render_loop(src,dst,clip,mode='original',passes=2,fade=0,seam_ms=0,stop=None):
    """Stream PCM16, preserving the source rate and the region after the loop."""
    if mode not in ('original','expand','loop_only'):raise ValueError('Invalid loop mode')
    passes=int(passes);fade=float(fade);seam_ms=float(seam_ms)
    if not 1<=passes<=loop_expand.MAX_REPEATS or not 0<=fade<=loop_expand.MAX_FADE_SECONDS or not 0<=seam_ms<=loop_expand.MAX_SEAM_MS:
        raise ValueError('Invalid loop settings')
    with wave.open(str(src),'rb') as w:
        if w.getsampwidth()!=2: raise ValueError('Expected PCM16 WAV')
        rate=w.getframerate();ch=w.getnchannels();frames=w.getnframes()
        if mode!='original' and clip.loop_state=='unknown':
            raise ValueError('Loop points are unknown; select original audio')
        if mode=='original' or clip.loop_state=='once':
            start=0;end=frames;passes=1;seam=0;intro=tail=0
            do_loop=False
        else:
            start=clip.loop_start;end=clip.loop_end
            if start is None or end is None or not 0<=start<end<=frames:
                raise ValueError('Loop points do not fit decoded audio')
            seam=min(round(seam_ms*rate/1000), (end-start)//2) if passes>1 else 0
            intro=0 if mode=='loop_only' else start
            tail=0 if mode=='loop_only' else frames-end
            do_loop=True
        total=intro+(end-start)*passes-seam*(passes-1)+tail
        fade_frames=min(round(fade*rate),end-start,total) if do_loop else 0
        cursor=0
        with wave.open(str(dst),'wb') as out:
            out.setparams((ch,2,rate,0,'NONE','not compressed'))
            def write(b):
                nonlocal cursor
                check_stop(stop)
                n=len(b)//(ch*2)
                if fade_frames and cursor+n>total-fade_frames:
                    samples=array.array('h');samples.frombytes(b)
                    for f in range(max(0,total-fade_frames-cursor),n):
                        gain=0.5*(1+math.cos(math.pi*(cursor+f-(total-fade_frames))/fade_frames))
                        for k in range(ch):samples[f*ch+k]=round(samples[f*ch+k]*gain)
                    b=samples.tobytes()
                out.writeframesraw(b);cursor+=n
            def segment(a,b):
                w.setpos(a)
                while a<b:
                    n=min(16384,b-a);data=w.readframes(n)
                    if len(data)!=n*ch*2:raise ValueError('Truncated WAV')
                    write(data);a+=n
            if not do_loop:segment(0,frames)
            else:
                if intro:segment(0,start)
                for i in range(passes):
                    segment(start+(seam if i else 0),end-(seam if i<passes-1 else 0))
                    if seam and i<passes-1:
                        w.setpos(end-seam);a=array.array('h');a.frombytes(w.readframes(seam))
                        w.setpos(start);b=array.array('h');b.frombytes(w.readframes(seam))
                        for f in range(seam):
                            t=(f+1)/(seam+1)*math.pi/2
                            for k in range(ch):
                                j=f*ch+k
                                a[j]=max(-32768,min(32767,round(a[j]*math.cos(t)+b[j]*math.sin(t))))
                        write(a.tobytes())
                if tail:segment(end,frames)
        return total

def automatic_passes(clip,minutes,mode,seam_ms):
    if not minutes or clip.loop_state!='loop':return 1
    start,end=clip.loop_start,clip.loop_end
    loop=end-start;seam=min(round(seam_ms*clip.rate/1000),loop//2)
    fixed=0 if mode=='loop_only' else start+clip.frames-end
    return max(1,min(loop_expand.MAX_REPEATS,round((minutes*60*clip.rate-fixed-seam)/(loop-seam))))

def run_tool(args,stop=None):
    flags=subprocess.CREATE_NO_WINDOW if os.name=='nt' else 0
    p=subprocess.Popen([str(x) for x in args],stdout=subprocess.PIPE,stderr=subprocess.PIPE,
                       creationflags=flags)
    while True:
        try:
            stdout,stderr=p.communicate(timeout=.2);break
        except subprocess.TimeoutExpired:
            if stop and stop.is_set():
                p.kill();p.communicate();raise InterruptedError('Cancelled')
    if p.returncode:
        detail=(stderr or stdout).decode('utf8','replace').strip()
        raise RuntimeError(detail[-1500:] or 'Tool failed: '+str(p.returncode))
    return stdout.decode('utf8','replace')

def convert(clip,output,options,catalog,stop=None):
    output=check_output(options['input'],output)
    output.mkdir(parents=True,exist_ok=True)
    fmt=options.get('format','FLAC')
    if fmt not in ff.FORMATS:raise ValueError('Unsupported output format')
    name=catalog.get(clip.id,{})
    title=options.get('title') or name.get('names',{}).get(options.get('track_language','ja')) or clip.id
    ext=ff.FORMATS[fmt][0]
    # Include the internal ID even when titles coincide.
    base=safe_name(title)+' ['+safe_name(clip.id)+']'
    target=output/(base+ext)
    if target.exists() and not options.get('overwrite',False):
        raise FileExistsError(str(target))
    check_stop(stop)
    with tempfile.TemporaryDirectory(prefix='.rtdx-',dir=output) as tmp:
        t=Path(tmp);raw=t/'decoded.wav';rendered=t/'rendered.wav';final=t/('result'+ext)
        encoder=tool('ffmpeg.exe')
        if not encoder:raise RuntimeError('ffmpeg.exe not found')
        audio.decode(clip,raw,encoder,stop)
        passes=options.get('passes',2)
        if options.get('minutes',0)>0:
            passes=automatic_passes(clip,options['minutes'],options.get('mode','original'),options.get('seam',0))
        render_loop(raw,rendered,clip,options.get('mode','original'),passes,
                    options.get('fade',0),options.get('seam',0),stop)
        args=ff.build_encode_args(fmt,options.get('audio_settings'))
        if args is None:shutil.copyfile(rendered,final)
        else:ff.convert_wav(encoder,str(rendered),str(final),args,stop)
        check_stop(stop)
        tags={'title':title,'artist':options.get('artist','noisycroak'),
              'album':options.get('album','Pokémon Mystery Dungeon: Rescue Team DX'),
              'genre':options.get('genre','Soundtrack')}
        if options.get('composer'):tags['composer']=str(options['composer'])
        if options.get('track'):tags['track']=str(options['track'])
        cover=Path(options['cover']).read_bytes() if options.get('cover') else None
        mime='image/png'
        if cover:
            if cover.startswith(b'\x89PNG\r\n\x1a\n'):mime='image/png'
            elif cover.startswith(b'\xff\xd8\xff'):mime='image/jpeg'
            else:raise ValueError('Cover must be PNG or JPEG')
        if final.suffix.lower()==".flac" and "track" in tags:tags["tracknumber"]=tags["track"]
        write_tags(str(final),{k:str(v) for k,v in tags.items()},cover,mime,stop)
        check_stop(stop)
        # os.rename on Windows refuses existing files; replace only with explicit permission.
        if options.get('overwrite',False):os.replace(final,target)
        else:os.rename(final,target)
    return target
