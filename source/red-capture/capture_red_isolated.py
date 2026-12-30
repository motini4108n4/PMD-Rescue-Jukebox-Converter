"""Capture only the supplied B24J_00 ROM using the local mGBA libretro core.
The song-table alias exists in the emulated copy only. No ROM is written.
"""
import argparse
import collections
import ctypes as C
import hashlib
import json
import math
import pathlib
import struct
import wave

P=C.c_void_p
U=C.c_uint
Z=C.c_size_t
B=C.c_bool
ENV=C.CFUNCTYPE(B,U,P)
VIDEO=C.CFUNCTYPE(None,P,U,U,Z)
AUDIO=C.CFUNCTYPE(None,C.c_int16,C.c_int16)
BATCH=C.CFUNCTYPE(Z,P,Z)
POLL=C.CFUNCTYPE(None)
INPUT=C.CFUNCTYPE(C.c_int16,U,U,U,U)
class Variable(C.Structure):
    _fields_=[("key",C.c_char_p),("value",C.c_char_p)]
class Geometry(C.Structure):
    _fields_=[("width",U),("height",U),("max_width",U),("max_height",U),("aspect",C.c_float)]
class Timing(C.Structure):
    _fields_=[("fps",C.c_double),("rate",C.c_double)]
class AV(C.Structure):
    _fields_=[("geometry",Geometry),("timing",Timing)]
class Game(C.Structure):
    _fields_=[("path",C.c_char_p),("data",P),("size",Z),("meta",C.c_char_p)]
class Desc(C.Structure):
    _fields_=[("flags",C.c_uint64),("ptr",P),("offset",Z),("start",Z),("select",Z),
              ("disconnect",Z),("length",Z),("space",C.c_char_p)]
class Maps(C.Structure):
    _fields_=[("descs",C.POINTER(Desc)),("count",U)]

ROM_SHA="e2a2d8ada23839486f34c13e920b6886d45ba1319788aedf872cc714bb45f6e1"
TABLE=0x1dc66bc
EXCLUDED={"0026","0027","0028","0029","0030","0031","0034","0035","0037","0038","0117","0118","0119","0122","0127"}
def capture(rom_path, core_path, ident, out, lowpass=False, max_seconds=420, timing=None, trace_seconds=None,
            passes=2, tail=1.25, target=None):
    if f"{ident:04d}" in EXCLUDED: raise ValueError("Excluded red ID")
    out.mkdir(parents=True,exist_ok=False)
    rom=bytearray(rom_path.read_bytes())
    if hashlib.sha256(rom).hexdigest()!=ROM_SHA:
        raise ValueError("Unsupported ROM hash")
    if not 0<=ident<512: raise ValueError("Invalid song index")
    header=struct.unpack_from("<I",rom,TABLE+ident*8)[0]-0x08000000
    n=rom[header]
    if not 1<=n<=16: raise ValueError("Invalid track count")
    starts=[struct.unpack_from("<I",rom,header+8+4*i)[0] for i in range(n)]
    end=0x08000000+header
    if not all(0x08000000<=s<end for s in starts): raise ValueError("Invalid song pointers")
    duration=None
    if timing:
        duration=timing["end_seconds"]
        if timing["loop_seconds"]>=0:
            duration+=(timing["end_seconds"]-timing["loop_seconds"])*max(0,passes-1)+tail
            if target:duration=target
        else:duration+=tail
        if not 0<duration<=1800:raise ValueError("Invalid timed duration")
        max_seconds=max(max_seconds,duration+10)
    if trace_seconds:
        duration=trace_seconds;max_seconds=max(max_seconds,duration+10)
    if ident!=40:
        # Isolate the requested song in the in-memory ROM only.
        # The title slot has a game-controlled 193.24s timeout. The following
        # menu starts naturally after the unmodified title cue; its playback
        # avoids the title timeout for long timed captures. No game code,
        # player state, fade guard or audio samples are changed.
        alias_slot=8 if duration is not None and (duration>193.0 or (ident==32 and duration>190)) else 43
        rom[TABLE+alias_slot*8:TABLE+(alias_slot+1)*8]=rom[TABLE+ident*8:TABLE+ident*8+8]
    else:
        # 0040 plays naturally during boot. Do not alias it or redirect
        # subsequent game songs to the intro.
        duration=target
        max_seconds=60 if target is None else max(60,target+10)
    rombuf=(C.c_ubyte*len(rom)).from_buffer(rom)
    core=C.CDLL(str(core_path.resolve()))
    def bind(name,args,ret=None):
        f=getattr(core,name);f.argtypes=args;f.restype=ret;return f
    for name,typ in [("environment",ENV),("video_refresh",VIDEO),("audio_sample",AUDIO),
                     ("audio_sample_batch",BATCH),("input_poll",POLL),("input_state",INPUT)]:
        bind("retro_set_"+name,[typ])
    bind("retro_init",[]);bind("retro_deinit",[]);bind("retro_load_game",[C.POINTER(Game)],B)
    bind("retro_unload_game",[]);bind("retro_run",[])
    bind("retro_get_system_av_info",[C.POINTER(AV)])
    bind("retro_get_memory_data",[U],P);bind("retro_get_memory_size",[U],Z)
    opts={}; queries={}; maps=[]; state={"frame":0,"buffer":bytearray(),"error":None,"callback_frames":0}
    callback_stats={"batch_calls":0,"single_calls":0,"reported_frames":0,"video_frames":0,
                    "empty_video_frames":0,"min_frames_per_video":None,"max_frames_per_video":0}
    captured_audio_stats={"video_frames":0,"empty_video_frames":0,"min_frames_per_video":None,"max_frames_per_video":0}
    pcm_hash=hashlib.sha256()
    def fail_callback(e):
        if state["error"] is None:state["error"]=f"frame {state['frame']}: {e!r}"
    directory=str(out.resolve()).encode()
    def env(cmd,data):
        try:
            if cmd in (9,31): C.cast(data,C.POINTER(C.c_char_p))[0]=directory;return True
            if cmd==16:
                v=C.cast(data,C.POINTER(Variable));i=0
                while v[i].key:
                    opts[v[i].key]=(v[i].value or b"").split(b"; ",1)[-1].split(b"|",1)[0];i+=1
                opts.update({b"mgba_use_bios":b"OFF",b"mgba_audio_low_pass_filter":
                    b"enabled" if lowpass else b"disabled",b"mgba_audio_low_pass_range":b"5",
                    b"mgba_frameskip":b"disabled",b"mgba_idle_optimization":b"Remove Known"})
                return True
            if cmd==15:
                v=C.cast(data,C.POINTER(Variable));value=opts.get(v[0].key)
                queries[v[0].key.decode()]=value.decode() if value else None
                if value is not None:v[0].value=value;return True
                return False
            if cmd==17:C.cast(data,C.POINTER(B))[0]=False;return True
            if cmd==52:C.cast(data,C.POINTER(U))[0]=0;return True
            if cmd in (36,0x10024):
                m=C.cast(data,C.POINTER(Maps))[0];maps.clear()
                for i in range(m.count):
                    d=m.descs[i]
                    if d.ptr and d.start==0x02000000:maps.append(d.ptr+d.offset)
                return True
            if cmd==3:C.cast(data,C.POINTER(B))[0]=True;return True
            if cmd==39:C.cast(data,C.POINTER(U))[0]=0;return True
            return cmd in (10,11,18,35,36,37,42,0x10024)
        except Exception as e:fail_callback(e);return False
    def batch(ptr,n):
        try:
            callback_stats["batch_calls"]+=1
            if not n:return 0
            if not ptr or n>131072:raise ValueError(f"invalid batch pointer/count: {bool(ptr)}, {n}")
            payload=C.string_at(ptr,n*4)
            if len(payload)!=n*4:raise RuntimeError("short callback payload")
            state["buffer"].extend(payload)
            state["callback_frames"]+=n;callback_stats["reported_frames"]+=n
            return n
        except Exception as e:
            fail_callback(e);return 0
    def single(l,r):
        try:
            callback_stats["single_calls"]+=1
            state["buffer"].extend(struct.pack("<hh",l,r))
            state["callback_frames"]+=1;callback_stats["reported_frames"]+=1
        except Exception as e:fail_callback(e)
    def record_count(stats,n):
        stats["video_frames"]+=1
        if n==0:stats["empty_video_frames"]+=1
        stats["min_frames_per_video"]=n if stats["min_frames_per_video"] is None else min(n,stats["min_frames_per_video"])
        stats["max_frames_per_video"]=max(n,stats["max_frames_per_video"])
    def run_frame(frame):
        state["frame"]=frame;state["buffer"]=bytearray();state["callback_frames"]=0;core.retro_run()
        if state["error"]:raise RuntimeError(state["error"])
        n=state["callback_frames"]
        if len(state["buffer"])!=n*4:raise RuntimeError("callback/sample accounting mismatch")
        record_count(callback_stats,n)
        return bytes(state["buffer"])
    def write_pcm(w,data):
        n=len(data)//4
        if len(data)%4 or not n:raise RuntimeError("missing or unaligned PCM at captured video frame")
        record_count(captured_audio_stats,n)
        w.writeframesraw(data);pcm_hash.update(data)
        return n
    def inp(port,device,index,ident):
        return int(360<=state["frame"]<363 and port==0 and device==1 and ident==8)
    cb=(ENV(env),VIDEO(lambda *x:None),AUDIO(single),BATCH(batch),POLL(lambda:None),INPUT(inp))
    for name,c in zip(("environment","video_refresh","audio_sample","audio_sample_batch","input_poll","input_state"),cb):
        getattr(core,"retro_set_"+name)(c)
    core.retro_init();loaded=False
    try:
        game=Game(None,C.cast(rombuf,P),len(rom),None)
        if not core.retro_load_game(C.byref(game)):raise RuntimeError("mGBA load failed")
        loaded=True;av=AV();core.retro_get_system_av_info(C.byref(av))
        rate=round(av.timing.rate);fps=av.timing.fps
        if rate!=65536 or not math.isfinite(fps) or abs(fps-59.7275009155)>0.0001:
            raise RuntimeError(f"Unexpected core timing: rate={rate}, fps={fps}")
        required_samples=round(duration*rate) if duration else None
        require_timed_loop=bool(ident!=40 and timing and timing["loop_seconds"]>=0 and duration)
        mem=core.retro_get_memory_data(2);size=core.retro_get_memory_size(2)
        boot_frames=0
        while not maps and (not mem or size<0x40000) and boot_frames<600:
            run_frame(boot_frames)
            boot_frames+=1
            mem=core.retro_get_memory_data(2);size=core.retro_get_memory_size(2)
        if maps:mem=maps[0]
        if not mem or (not maps and size<0x40000):raise RuntimeError("EWRAM unavailable")
        slots=[mem+0x40+0x50*i for i in range(n)]
        migrated=False;stable=0;statuses=[];last_status=None;active_seen=False;stop_cursor=None;previous={};history=collections.deque(maxlen=15);recent=collections.deque()
        branches=collections.defaultdict(lambda:collections.deque(maxlen=8))
        periodic=[]
        events=[];trace=[];first_frame=None;quiet=0;heard=False;written=0;stop="timeout"
        last_change=0;last_audible=0
        stop_after=None;last_event=-100000
        with (out/"native.wav").open("xb") as raw, wave.open(raw,"wb") as w:
            w.setparams((2,2,rate,0,"NONE","not compressed"))
            for frame in range(boot_frames,round((max_seconds+100)*fps)):
                data=run_frame(frame)
                # Never resume a player after the game has stopped its voices.
                # Such a resume can contain missing audio. Fail before export.
                if ident!=40 and timing and timing["loop_seconds"]>=0 and first_frame is not None and C.c_uint32.from_address(mem+0x8f0).value==0x08000000+header:
                    status_word=C.c_uint32.from_address(mem+0x8f0+4)
                    if require_timed_loop and status_word.value & 0x80000000:
                        raise RuntimeError("Game paused the target player before the requested end; reduce repeats or target duration")
                    fade=C.c_uint32.from_address(mem+0x8f0+0x24)
                    if fade.value:
                        raise RuntimeError("Game faded the target player before the requested end; reduce repeats or target duration")
                history.append(data)
                player=mem+0x8f0
                active_header=C.c_uint32.from_address(player).value
                wanted=0x08000000+header
                status=C.c_uint32.from_address(player+4).value
                if active_header==wanted and status!=last_status:
                    statuses.append({'frame':frame,'seconds':written/rate,'status':hex(status)})
                    last_status=status
                if first_frame is not None and active_header==wanted:
                    if not (status&0x80000000) and (status&0xffff):active_seen=True
                    if active_seen and status&0x80000000 and stop_cursor is None:
                        stop_cursor=written+round(rate*(0.15 if ident==40 else 1.25))
                    if stop_cursor is not None and written>=stop_cursor:
                        stop='target_player_stopped';break
                stable=stable+1 if active_header==wanted and frame>=(100 if ident==40 else 1000) else 0
                if first_frame is not None and active_header!=wanted:
                    stop='target_player_stopped' if ident==40 and stop_cursor is not None else 'target_header_changed';break

                current={i:C.c_uint32.from_address(addr).value for i,addr in enumerate(slots)}
                # MP2K tracks may jump into shared phrases located before
                # their initial pointer or after the song header.
                valid={i:v for i,v in current.items() if 0x08000000<=v<0x08000000+len(rom)}
                # Do not record the game's preceding title music. Confirm
                # the requested song's own pointers before opening its PCM.
                initial={i:v for i,v in current.items() if starts[i]<=v<end}
                if first_frame is None and stable>=15:
                    first_frame=frame-len(history)+1
                    for h in history:written+=write_pcm(w,h)
                elif first_frame is not None:
                    written+=write_pcm(w,data)
                if first_frame is None:
                    if frame>6000:stop="target_not_started";break
                    previous=valid;continue
                # Sample energy is only a quiet-tail heuristic, not a music quality score.
                samples=memoryview(data).cast("h")
                peak=max((abs(samples[k]) for k in range(0,len(samples),128)),default=0)
                if peak>32:heard=True;quiet=0;last_audible=written
                else:quiet+=1
                if valid!=previous:last_change=frame
                for i,v in valid.items():
                    old=previous.get(i)
                    if old is not None and old-v>=16:
                        if trace_seconds:trace.append([frame,i,old,v,written])
                        recent.append((frame,i,v))
                        q=branches[(i,v)]
                        if not q or frame-q[-1]>fps*.5:q.append(frame)
                        if len(q)>=3:
                            a,b,c=list(q)[-3:]
                            period=c-b
                            if period>=fps*5 and abs((b-a)-period)<=2:
                                periodic.append((frame,i,v,period))
                # Tracks can branch on different frames. A common period in
                # independent tracks supplies a second loop-boundary candidate.
                while periodic and frame-periodic[0][0]>fps*2:periodic.pop(0)
                if stop_after is None:
                    for pf,pi,pv,period in reversed(periodic):
                        support={i for _,i,_,p in periodic if abs(p-period)<=3}
                        if len(support)>=min(2,n):
                            events.append({"frame":frame,"sample_cursor":written,
                                "tracks":{str(i):v for _,i,v,p in periodic if abs(p-period)<=3},
                                "period_frames":period,"evidence":"independent_track_branches"})
                            stop_after=frame+round(fps*1.25)
                            break
                while recent and recent[0][0]<frame-3:recent.popleft()
                threshold=max(1,math.ceil(n*.65))
                if len({i for _,i,_ in recent})>=threshold and frame-last_event>round(fps*.5):
                    signature={i:v for _,i,v in recent}
                    events.append({"frame":frame,"sample_cursor":written,"tracks":signature})
                    last_event=frame;recent.clear()
                    # Require three equally spaced occurrences. A single
                    # repeated branch may be an internal phrase.
                    def compatible(a,b):
                        shared=set(a["tracks"])&set(b["tracks"])
                        return sum(a["tracks"][i]==b["tracks"][i] for i in shared)>=threshold
                    for b in reversed(events[:-1]):
                        period=frame-b["frame"]
                        if period<fps*5 or not compatible(b,events[-1]):continue
                        for a in reversed(events[:-1]):
                            if abs((b["frame"]-a["frame"])-period)<=4 and compatible(a,b):
                                stop_after=frame+round(fps*1.25)
                                events[-1]["period_frames"]=period
                                break
                        if stop_after is not None:break
                previous=valid
                if required_samples is not None and written>=required_samples:
                    stop="timed_native_capture";break
                if ident!=40 and not duration and stop_after is not None and frame>=stop_after:stop="repeated_group_jump";break
                if ident!=40 and not duration and heard and quiet>fps*5 and frame-last_change>fps*3:
                    stop="quiet_tail";break
                if frame-first_frame>max_seconds*fps:break
        if require_timed_loop and (stop!="timed_native_capture" or written<required_samples):
            raise RuntimeError(f"Loop capture incomplete: stop={stop}, {written}/{required_samples} samples")
        with wave.open(str(out/"native.wav"),"rb") as check:
            if (check.getnframes(),check.getframerate(),check.getnchannels(),check.getsampwidth())!=(written,rate,2,2):
                raise RuntimeError("native WAV/header accounting mismatch")
        meta={"diagnostic_schema":1,"id":f"{ident:04d}","rate":rate,"fps":fps,"first_frame":first_frame,
              "requested_samples":required_samples,"require_timed_loop":require_timed_loop,
              "callback_stats":callback_stats,"captured_audio_stats":captured_audio_stats,
              "native_pcm_sha256":pcm_hash.hexdigest(),"core_sha256":hashlib.sha256(core_path.read_bytes()).hexdigest(),
              "core_option_queries":queries,
              "passes":passes,"tail":tail,"target":target,
              "frames":written,"seconds":written/rate,"stop":stop,"lowpass":lowpass,"player_statuses":statuses,
              "last_audible_cursor":last_audible,
              "timing":timing,
              "rom_sha256":ROM_SHA,"track_count":n,"events":events,"alias_slot":alias_slot if ident!=40 else None,
              "audio_options":{k:v for k,v in queries.items() if "audio" in k},
              "note":"RAM-only table alias; event cursors are frame-end bounds"}
        (out/"capture.json").write_text(json.dumps(meta,indent=2),encoding="utf-8")
        if trace_seconds:(out/"branches.json").write_text(json.dumps(trace),encoding="utf8")
        return meta
    finally:
        if loaded:core.retro_unload_game()
        core.retro_deinit()

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("rom",type=pathlib.Path);p.add_argument("core",type=pathlib.Path)
    p.add_argument("id",type=int);p.add_argument("out",type=pathlib.Path)
    p.add_argument("--lowpass",action="store_true");p.add_argument("--max-seconds",type=int,default=420)
    p.add_argument("--timing",type=pathlib.Path)
    p.add_argument("--trace-seconds",type=float)
    p.add_argument("--passes",type=int,default=2)
    p.add_argument("--tail",type=float,default=1.25)
    p.add_argument("--target",type=float)
    a=p.parse_args()
    timing=json.loads(a.timing.read_text(encoding="utf8"))[f"{a.id:04d}"] if a.timing else None
    print(json.dumps(capture(a.rom,a.core,a.id,a.out,a.lowpass,a.max_seconds,timing,a.trace_seconds,
                             a.passes,a.tail,a.target)))
