using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Pointerly;

sealed class CursorArt : IDisposable
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern nint LoadImageW(nint instance,string file,int type,int cx,int cy,int flags);
    [DllImport("user32.dll")] static extern bool DestroyCursor(nint h);
    [DllImport("user32.dll")] static extern bool DrawIconEx(nint dc,int x,int y,nint h,int w,int ht,int step,nint brush,int flags);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint h);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint h);
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc,int[] info,int usage,out nint data,nint section,int offset);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();

    public static int[] Timing(Stream stream, bool animated)
    {
        using var br = new BinaryReader(stream,System.Text.Encoding.UTF8,true);
        if(stream.Length<22 || stream.Length>33554432) throw new InvalidDataException();
        if(!animated)
        {
            if(br.ReadUInt32()!=0x00020000 || br.ReadUInt16()==0) throw new InvalidDataException();
            return [0];
        }
        if(br.ReadUInt32()!=0x46464952 || br.ReadUInt32()+8L>stream.Length || br.ReadUInt32()!=0x4e4f4341)
            throw new InvalidDataException();
        int count=0, delay=0;
        int[]? rates=null;
        while(stream.Position+8<=stream.Length)
        {
            uint tag=br.ReadUInt32(), size=br.ReadUInt32();
            long end=stream.Position+size;
            if(end>stream.Length) throw new InvalidDataException();
            if(tag==0x68696e61 && size>=36)
            {
                stream.Position+=8;
                count=br.ReadInt32();
                stream.Position+=16;
                delay=br.ReadInt32();
            }
            if(tag==0x65746172 && size<=4096)
                rates=Enumerable.Range(0,(int)size/4).Select(_=>br.ReadInt32()).ToArray();
            stream.Position=end+(size&1);
        }
        if(count is <1 or >1024) throw new InvalidDataException();
        return Enumerable.Range(0,count).Select(i=>(int)Math.Clamp(Math.Round((rates!=null && i<rates.Length?rates[i]:delay)*1000d/60),16,60000)).ToArray();
    }

    readonly nint handle;
    readonly int size;
    public readonly int[] Delays;
    public CursorArt(string path, int size)
    {
        this.size=size;
        using var stream=File.OpenRead(path);
        Delays=Timing(stream,path.EndsWith(".ani",StringComparison.OrdinalIgnoreCase));
        handle=LoadImageW(0,path,2,size,size,0x10);
        if(handle==0) throw new InvalidDataException("Windows 无法加载 "+Path.GetFileName(path));
    }

    // Two matte colors recover transparency for both alpha and legacy AND/XOR masks.
    public unsafe WriteableBitmap Frame(int step)
    {
        nint dc=CreateCompatibleDC(0);
        nint dib=CreateDIBSection(dc,[40,size,-size,0x200001,0,0,0,0,0,0,0,0],0,out var ptr,0,0);
        nint old=SelectObject(dc,dib);
        try
        {
            if(dc==0 || dib==0 || ptr==0) throw new InvalidOperationException();
            var pixels=new Span<uint>((void*)ptr,size*size);
            pixels.Clear();
            if(!DrawIconEx(dc,0,0,handle,size,size,step,0,3)) throw new InvalidDataException("无法绘制指针帧");
            GdiFlush();
            var black=pixels.ToArray();
            pixels.Fill(0x00ffffff);
            DrawIconEx(dc,0,0,handle,size,size,step,0,3);
            GdiFlush();
            for(int i=0;i<black.Length;i++)
            {
                int alpha=255-Math.Clamp((int)(pixels[i]&255)-(int)(black[i]&255),0,255);
                black[i]=(black[i]&0xffffff)|((uint)alpha<<24);
            }
            var bitmap=new WriteableBitmap(new PixelSize(size,size),new Vector(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);
            using var buffer=bitmap.Lock();
            for(int y=0;y<size;y++)
                black.AsSpan(y*size,size).CopyTo(new Span<uint>((byte*)buffer.Address+y*buffer.RowBytes,size));
            return bitmap;
        }
        finally { SelectObject(dc,old); DeleteObject(dib); DeleteDC(dc); }
    }
    public void Dispose() => DestroyCursor(handle);
}
