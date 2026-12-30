using System.Buffers.Binary;
using System.Text;

namespace RedBlue;

public static class Inspect
{
    static ushort U16(byte[] b,int p) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p,2));
    static uint U32(byte[] b,int p) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p,4));
    static string Magic(byte[] b,int p=0) => Encoding.ASCII.GetString(b,p,4);
    static byte[] Read(Stream s,long p,int n)
    {
        if(p<0 || n<0 || p>s.Length-n) throw new InvalidDataException("範囲外のデータ");
        var b=new byte[n]; s.Position=p; s.ReadExactly(b); return b;
    }
    public static List<Track> Scan(string path)
    {
        if(Directory.Exists(path)) return ScanFolder(path);
        using var s=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        var h=Read(s,0,(int)Math.Min(512,s.Length));
        if(h.Length>=0xC0 && Encoding.ASCII.GetString(h,0xAC,3)=="B24") return ScanGba(s).Select(t=>t with {ContainerPath=path}).ToList();
        if(h.Length>=0x160 && Encoding.ASCII.GetString(h,0x0C,3)=="APH") return ScanNds(s).Select(t=>t with {ContainerPath=path}).ToList();
        if(h.Length>=4 && Magic(h)=="SDAT") return ScanSdat(s,0,s.Length,Path.GetFileName(path)).Select(t=>t with {ContainerPath=path}).ToList();
        if(h.Length>=16 && Magic(h)=="smdl")
            return [new("Blue",Path.GetFileNameWithoutExtension(path),path,"DSE/SMDL","SMDL header; game identity unverified",Size:s.Length)];
        throw new InvalidDataException("対応する B24 GBA / APH NDS / SMDL / SDAT を確認できません。");
    }
    static List<Track> ScanFolder(string path)
    {
        var result=new List<Track>();
        foreach(var f in Directory.EnumerateFiles(path,"*",SearchOption.AllDirectories))
        {
            var ext=Path.GetExtension(f).ToLowerInvariant();
            if(ext is not (".smd" or ".smdlo" or ".sdat")) continue;
            try { result.AddRange(Scan(f)); } catch(InvalidDataException) { }
        }
        return result.OrderBy(t=>t.Id,StringComparer.OrdinalIgnoreCase).ToList();
    }
    static List<Track> ScanGba(Stream s)
    {
        if(s.Length>64*1024*1024) throw new InvalidDataException("GBA ROM が大きすぎます。");
        var b=Read(s,0,(int)s.Length);
        bool Ptr(uint p) => p>=0x08000000 && (long)(p-0x08000000)<b.Length-12;
        string code=Encoding.ASCII.GetString(b,0xAC,4); int version=b[0xBC];
        // VG Music Studio v0.2.2 MP2K.yaml documents these tables for revision 00.
        int known=version==0 ? code switch {"B24J"=>0x1DC66BC,"B24E" or "B24P"=>0x1E866BC,_=>-1} : -1;
        if(known>=0 && known+940*8<=b.Length)
        {
            var result=new List<Track>();
            for(int i=0;i<940;i++)
            {
                int p=known+i*8; uint hp=U32(b,p); int player=U16(b,p+4);
                if(!Ptr(hp) || (hp&3)!=0 || player!=U16(b,p+6)) continue;
                int h=(int)(hp-0x08000000), count=b[h];
                if(count==0 || count>16 || h+8+4*count>b.Length || !Ptr(U32(b,h+4))) continue;
                if(Enumerable.Range(0,count).Any(k=>!Ptr(U32(b,h+8+4*k)))) continue;
                result.Add(new("Red",i.ToString("D4"),"ROM","MP2K",
                    $"VG Music Studio v0.2.2 MP2K.yaml {code}_{version:X2}; table 0x{known:X}, entry {i}, player {player}, header 0x{h:X}",
                    Offset:h,Player:player));
            }
            if(result.Count>0) return result;
        }
        bool Entry(int p)
        {
            if(p<0 || p+8>b.Length) return false;
            uint hp=U32(b,p);
            if(!Ptr(hp) || (hp&3)!=0) return false;
            uint player=U32(b,p+4);
            if((player&65535)>15 || (player>>16)>15 || (player&65535)!=(player>>16)) return false;
            int h=(int)(hp-0x08000000);
            int count=b[h];
            if(count==0) return true;
            if(count>16 || b[h+1]>16 || h+8+4*count>b.Length || !Ptr(U32(b,h+4))) return false;
            for(int k=0;k<count;k++) if(!Ptr(U32(b,h+8+4*k))) return false;
            return true;
        }
        int best=0, start=0, run=0, rs=0;
        for(int p=0;p+8<=b.Length;p+=4)
        {
            if(Entry(p))
            {
                if(run==0) rs=p;
                run++;
                if(run>best) {best=run;start=rs;}
                p+=4;
            }
            else run=0;
        }
        if(best<8) throw new InvalidDataException("MP2K 曲テーブル候補を特定できません。");
        var tracks=new List<Track>();
        for(int i=0;i<best;i++)
        {
            int h=(int)(U32(b,start+i*8)-0x08000000);
            if(b[h]==0) continue; // empty entries still occupy a song ID
            tracks.Add(new("Red",i.ToString("D4"),"ROM","MP2K",
                $"候補 table 0x{start:X}; entry {i}; player {U32(b,start+i*8+4)&65535}; header 0x{h:X}。ID は未確定",
                Offset:h,Player:(int)(U32(b,start+i*8+4)&65535)));
        }
        return tracks;
    }
    static List<Track> ScanNds(Stream s)
    {
        var h=Read(s,0,0x160);
        long fnt=U32(h,0x40), fs=U32(h,0x44), fat=U32(h,0x48), fats=U32(h,0x4c);
        if(fs<8 || fs>32*1024*1024 || fats>32*1024*1024 || fats%8!=0)
            throw new InvalidDataException("NDS FNT/FAT が不正です。");
        var names=Read(s,fnt,(int)fs); var alloc=Read(s,fat,(int)fats);
        int dirs=U16(names,6);
        if(dirs<1 || dirs>4096 || dirs*8>names.Length) throw new InvalidDataException("NDS directory table");
        var seen=new HashSet<int>(); var files=new List<(string name,long off,long size)>();
        void Walk(int d,string prefix)
        {
            if(d<0 || d>=dirs || !seen.Add(d)) return;
            int pos=checked((int)U32(names,d*8)), id=U16(names,d*8+4);
            while(pos>=0 && pos<names.Length)
            {
                int tag=names[pos++]; if(tag==0) break;
                int len=tag&127;
                if(len==0 || pos+len>names.Length) throw new InvalidDataException("NDS filename");
                string name=Encoding.ASCII.GetString(names,pos,len); pos+=len;
                if((tag&128)!=0)
                {
                    if(pos+2>names.Length) throw new InvalidDataException("NDS subdirectory");
                    int child=U16(names,pos)-0xF000; pos+=2; Walk(child,prefix+name+"/");
                }
                else
                {
                    if(id<0 || id*8+8>alloc.Length) throw new InvalidDataException("NDS file ID");
                    long a=U32(alloc,id*8), z=U32(alloc,id*8+4); id++;
                    if(z<a || z>s.Length) throw new InvalidDataException("NDS file bounds");
                    files.Add((prefix+name,a,z-a));
                }
            }
        }
        Walk(0,"");
        var tracks=new List<Track>();
        foreach(var f in files)
        {
            if(f.size<16) continue;
            var head=Read(s,f.off,16); string m=Magic(head);
            if(m=="smdl")
                tracks.Add(new("Blue",Path.GetFileNameWithoutExtension(f.name),f.name,"DSE/SMDL",
                    $"NDS FNT/FAT; offset 0x{f.off:X}; SWDL pairing requires verification",Offset:f.off,Size:f.size));
            else if(m=="SDAT") tracks.AddRange(ScanSdat(s,f.off,f.size,f.name));
        }
        return tracks.OrderBy(t=>t.Id,StringComparer.OrdinalIgnoreCase).ToList();
    }
    static List<Track> ScanSdat(Stream s,long off,long size,string name)
    {
        var h=Read(s,off,0x30);
        if(Magic(h)!="SDAT") throw new InvalidDataException("SDAT header");
        uint info=U32(h,0x18), fat=U32(h,0x20);
        if(info>size-16 || fat>size-12) throw new InvalidDataException("SDAT blocks");
        var ih=Read(s,off+info,16); var fh=Read(s,off+fat,12);
        if(Magic(ih)!="INFO" || Magic(fh)!="FAT ") throw new InvalidDataException("SDAT INFO/FAT");
        uint seq=U32(ih,8), nf=U32(fh,8);
        if(seq==0) return [];
        if(seq>size-info-4 || nf>65535 || fat+12L+16L*nf>size) throw new InvalidDataException("SDAT table bounds");
        long tp=off+info+seq; var count=Read(s,tp,4); uint n=U32(count,0);
        if(n>65535 || seq+4L+4L*n>size-info) throw new InvalidDataException("SDAT sequence bounds");
        var rows=Read(s,tp+4,checked((int)n*4)); var result=new List<Track>();
        for(int i=0;i<n;i++)
        {
            uint rel=U32(rows,i*4); if(rel==0 || rel>size-info-4) continue;
            var r=Read(s,off+info+rel,4); int fileId=U16(r,0); if(fileId>=nf) continue;
            var fr=Read(s,off+fat+12+fileId*16,8); uint data=U32(fr,0), len=U32(fr,4);
            if(data>size-4 || len>size-data || Magic(Read(s,off+data,4))!="SSEQ") continue;
            result.Add(new("Blue",$"{Path.GetFileNameWithoutExtension(name)}:{i:D4}",name,"SDAT/SSEQ",
                $"INFO sequence {i}; FAT file {fileId}",Offset:off+data,Size:len,
                ContainerOffset:off,ContainerSize:size,SequenceIndex:i));
        }
        return result;
    }
}
