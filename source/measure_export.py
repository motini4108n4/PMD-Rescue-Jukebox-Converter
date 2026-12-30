"""Measure an existing local export without writing decoded audio.

Usage: python measure_export.py RELEASE_DIRECTORY AUDIO_FILE
"""
from pathlib import Path
import array, json, math, subprocess, sys, struct

root=Path(sys.argv[1]).resolve()
file=Path(sys.argv[2]).resolve()
flags=subprocess.CREATE_NO_WINDOW if sys.platform=='win32' else 0
probe=subprocess.run([str(root/'tools/ffprobe.exe'),'-v','error','-show_streams','-of','json',str(file)],
                     capture_output=True,check=True,creationflags=flags)
stream=json.loads(probe.stdout)['streams'][0]
rate,channels=int(stream['sample_rate']),int(stream['channels'])
block=(rate//10)*channels*4
process=subprocess.Popen([str(root/'tools/ffmpeg.exe'),'-nostdin','-v','error','-xerror','-i',str(file),
                          '-map','0:a:0','-map_metadata','-1','-f','wav','-c:a','pcm_s32le','-'],
                         stdout=subprocess.PIPE,stderr=subprocess.PIPE,creationflags=flags)
if process.stdout.read(12)[:4]!=b'RIFF':raise RuntimeError('Invalid WAV stream')
while True:
    tag,size=struct.unpack('<4sI',process.stdout.read(8))
    if tag==b'data':break
    process.stdout.read(size+(size&1))
samples=peak=energy=clipped=quiet=longest=0
while chunk:=process.stdout.read(block):
    values=array.array('i');values.frombytes(chunk)
    if sys.byteorder!='little':values.byteswap()
    n=len(values);samples+=n
    peak=max(peak,max(abs(v) for v in values))
    square=sum(v*v for v in values);energy+=square
    clipped+=sum(abs(v)>=2147483647 for v in values)
    if square/max(1,n)<(2147483648*0.001)**2:
        quiet+=n;longest=max(longest,quiet)
    else:quiet=0
error=process.stderr.read();code=process.wait()
if code:raise RuntimeError(error.decode('utf8','replace'))
print(json.dumps(dict(seconds=samples/(rate*channels),rate=rate,channels=channels,
    peak_dbfs=20*math.log10(max(peak/2147483648,1e-12)),
    rms_dbfs=10*math.log10(max(energy/max(1,samples)/2147483648**2,1e-24)),
    clipped_samples=clipped,longest_below_minus60_dbfs_seconds=longest/(rate*channels),decode_ok=True),indent=2))
