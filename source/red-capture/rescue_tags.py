"""Private Rescue wrapper of the reviewed GTI Mutagen tag writer."""
from pathlib import Path
import sys, json
from tag_backend import write_tags
from mutagen import File
from mutagen.flac import FLAC
from mutagen.mp4 import MP4
from mutagen.id3 import ID3FileType
from mutagen.mp3 import MP3
from mutagen.wave import WAVE
def cover_bytes(path):
    if not path: return None,"image/png"
    b=Path(path).read_bytes()
    if b.startswith(b"\x89PNG\r\n\x1a\n"):return b,"image/png"
    if b.startswith(b"\xff\xd8\xff"):return b,"image/jpeg"
    raise ValueError("Cover must be PNG or JPEG")
def main(a):
    cmd,path,title,album,artist,genre,track,cover,*optional=a
    composer=optional[0] if optional else None
    year=optional[1] if len(optional)>1 and optional[1] else None
    data,mime=cover_bytes(cover)
    tags=dict(title=title,album=album,artist=artist,genre=genre,track=track)
    if composer is not None: tags["composer"]=composer
    if year is not None: tags["year"]=year
    if cmd=="write":
        output_tags=dict(tags,tracknumber=track) if Path(path).suffix.lower()=='.flac' else tags
        if Path(path).suffix.lower()=='.flac' and year is not None:
            # Vorbis comment DATE is the standard release-year field.
            output_tags["date"]=output_tags.pop("year")
        write_tags(path,output_tags,data,mime)
    elif cmd=="verify":
        f=File(path)
        if isinstance(f,MP4):
            d={k:f[v][0] for k,v in {"title":"\xa9nam","album":"\xa9alb","artist":"\xa9ART","genre":"\xa9gen"}.items()}
            d["track"]=str(f["trkn"][0][0]); image=bytes(f["covr"][0]) if f.get("covr") else None
        elif isinstance(f,FLAC):
            d={k:f["tracknumber" if k=="track" else k][0] for k in tags if k not in ("composer","year")}; image=f.pictures[0].data if f.pictures else None
        elif isinstance(f,(ID3FileType,MP3,WAVE)):
            d={k:str(f.tags[v]) for k,v in {"title":"TIT2","album":"TALB","artist":"TPE1","genre":"TCON","track":"TRCK"}.items()}
            pics=f.tags.getall("APIC");image=pics[0].data if pics else None
        else:raise ValueError("Unknown format")
        if composer is not None:
            if isinstance(f,MP4): d["composer"]=f.get("\xa9wrt",[""])[0]
            elif isinstance(f,FLAC): d["composer"]=f.get("composer",[""])[0]
            else: d["composer"]=str(f.tags.get("TCOM",""))
        if year is not None:
            if isinstance(f,MP4): d["year"]=f.get("©day",[""])[0]
            elif isinstance(f,FLAC): d["year"]=f.get("date",[""])[0]
            else: d["year"]=str(f.tags.get("TDRC",""))
        assert d==tags,(d,tags)
        assert image==data,"Cover bytes differ"
        print(json.dumps({"verified":True,"format":type(f).__name__},ensure_ascii=True))
    else:raise ValueError("unknown action")
if __name__=="__main__":main(sys.argv[1:])
