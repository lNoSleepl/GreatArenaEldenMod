// Counter producer and windowed fallback for Great Battle's offline profiles. Same read-only flag
// layout and ER version as src/CoopLog.c. Never opens a handle for writing.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class WaveHud : Form
{
    [DllImport("kernel32")] static extern IntPtr OpenProcess(int access,bool inherit,int id);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32")] static extern bool ReadProcessMemory(IntPtr h,IntPtr p,byte[] bytes,IntPtr size,out IntPtr got);
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport("user32")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32")] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dc,ref Point pos,ref Size size,
        IntPtr source,ref Point origin,int key,ref Blend blend,int mode);
    struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential,Pack=1)] struct Blend { public byte Op,Flags,Alpha,Format; }
    IntPtr handle;
    long address;
    Process game;
    readonly Timer clock=new Timer();
    readonly Stopwatch elapsed=Stopwatch.StartNew();
    readonly byte[] scene=new byte[125],persistent=new byte[125],buf=new byte[12];
    // One writer. The DX12 module acknowledges only submitted frames.
    MemoryMappedFile bus;
    MemoryMappedViewAccessor view;
    readonly byte[] pixels=new byte[330*110*4];
    int serial;
    // Keep a small set of recent labels, including the common 1/1 and 0/1 pair.
    readonly Dictionary<string,Bitmap> labels=new Dictionary<string,Bitmap>();
    int labelHeight;
    long firstSend;
    void ClearLabels(){
        foreach(var image in labels.Values)image.Dispose();
        labels.Clear();
    }
    Bitmap LabelImage(string text,int h){
        if(h!=labelHeight){ClearLabels();labelHeight=h;}
        Bitmap image;
        if(!labels.TryGetValue(text,out image)){
            if(labels.Count>=16)ClearLabels();
            image=Render(text,h);
            labels.Add(text,image);
        }
        return image;
    }
    static bool UseFallback(bool connected,int tick,int ack,long age){
        // DX12 cannot acknowledge hidden frames. Let it submit the first visible
        // frame before creating a separate topmost window at each wave.
        return !connected || (age>=350 && (ack==0 || unchecked((uint)(tick-ack))>=350));
    }
    void Connect(int pid){
        try{
            bus=MemoryMappedFile.CreateOrOpen(@"Local\GreatBattle.WaveDX."+pid,32+pixels.Length);
            view=bus.CreateViewAccessor();
            view.Write(16,0);
        }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
    }
    void Send(Bitmap bitmap,int opacity){
        if(view==null)return;
        int length=bitmap.Width*bitmap.Height*4;
        var data=bitmap.LockBits(new Rectangle(Point.Empty,bitmap.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{Marshal.Copy(data.Scan0,pixels,0,length);}finally{bitmap.UnlockBits(data);}
        view.Write(0,++serial);
        System.Threading.Thread.MemoryBarrier();
        view.Write(8,bitmap.Width);view.Write(12,bitmap.Height);
        view.WriteArray(32,pixels,0,length);
        view.Write(16,opacity);view.Write(4,Environment.TickCount);
        System.Threading.Thread.MemoryBarrier();
        view.Write(0,++serial);
    }
    void Blank(){
        if(view!=null)view.Write(16,0);
        if(Visible)Hide();
        alpha=0;
    }
    string shown="";
    int alpha;
    long zeroUntil;
    Point lastPos;
    int lastHeight;
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get {var p=base.CreateParams;p.ExStyle|=0x80000|0x20|0x80|0x08000000;return p;}
    }
    WaveHud(){
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        TopMost=true;
        clock.Interval=300;
        clock.Tick+=delegate {try{Poll();}catch(Exception){Application.ExitThread();}};
        clock.Start();
    }
    protected override void Dispose(bool disposing){
        if(disposing){clock.Dispose();ClearLabels();if(view!=null){view.Write(16,0);view.Dispose();}if(bus!=null)bus.Dispose();if(game!=null)game.Dispose();}
        if(handle!=IntPtr.Zero){CloseHandle(handle);handle=IntPtr.Zero;}
        base.Dispose(disposing);
    }
    bool Read(long p,byte[] dst,int n){
        IntPtr got;
        return p>=65536 && ReadProcessMemory(handle,new IntPtr(p),dst,new IntPtr(n),out got) && got.ToInt64()==n;
    }
    long Ptr(long p){return Read(p,buf,8)?BitConverter.ToInt64(buf,0):0;}
    int Num(long p){return Read(p,buf,4)?BitConverter.ToInt32(buf,0):-1;}
    bool Block(long m,int key,byte[] dst){
        if(!Read(m+28,buf,12)||BitConverter.ToInt32(buf,0)!=1000||BitConverter.ToInt32(buf,4)!=125)return false;
        int count=BitConverter.ToInt32(buf,8);
        long head=Ptr(m+56),node=Ptr(head+8);
        for(int depth=0;depth<48 && node!=0 && node!=head;depth++){
            int id=Num(node+32);
            if(id!=key){node=Ptr(node+(key<id?0:16));continue;}
            int mode=Num(node+40);
            if(mode==2)return Read(Ptr(node+48),dst,125);
            int index=Num(node+48);
            long start=Ptr(m+40);
            return mode==1 && start!=0 && index>=0 && index<count && Read(start+125L*index,dst,125);
        }
        return false;
    }
    static bool Bit(byte[] b,int i){return (b[i/8]&(128>>(i%8)))!=0;}
    static string Count(byte[] s){
        int alive=0,total=0;
        for(int i=0;i<13;i++)if(Bit(s,770+i)){
            total++;if(!Bit(s,783+i))alive++;
        }
        return total==0?"":alive+"/"+total;
    }
    void ClearHud(){Blank();shown="";zeroUntil=0;}
    void Poll(){
        if(game==null){
            if(elapsed.ElapsedMilliseconds>180000){Application.ExitThread();return;}
            var list=Process.GetProcessesByName("eldenring");
            if(list.Length==0)return;
            game=list[0];
            var v=game.MainModule.FileVersionInfo;
            if(v.FileMajorPart!=2||v.FileMinorPart!=7||v.FileBuildPart!=2||v.FilePrivatePart!=0){Application.ExitThread();return;}
            address=game.MainModule.BaseAddress.ToInt64()+0x3d6f4d8;
            handle=OpenProcess(0x10,false,game.Id);
            if(handle==IntPtr.Zero){Application.ExitThread();return;}
            Connect(game.Id);
            clock.Interval=50;
        }
        if(game.HasExited){Application.ExitThread();return;}
        IntPtr window=GetForegroundWindow();int pid;Rect rect;var pos=Point.Empty;
        GetWindowThreadProcessId(window,out pid);
        if(pid!=game.Id||!GetClientRect(window,out rect)||rect.Bottom<300||!ClientToScreen(window,ref pos)){ClearHud();return;}
        long m=Ptr(address);
        if(m==0||!Block(m,11100,persistent)||!Block(m,11102,scene)||Ptr(address)!=m||
            Bit(persistent,444)||Bit(persistent,455)||Bit(persistent,550)||Bit(persistent,552)){
            ClearHud();return;
        }
        bool battle=false;
        for(int i=410;i<418;i++)battle|=Bit(persistent,i);
        if(!battle){ClearHud();return;}
        string next=Count(scene);
        if(next.Length==0){ClearHud();return;}
        long now=elapsed.ElapsedMilliseconds;
        bool zero=next.StartsWith("0/");
        if(!zero)zeroUntil=0;
        else if(zeroUntil==0)zeroUntil=now+500;
        int opacity=zero && now>=zeroUntil?Math.Max(0,alpha-55):Math.Min(255,alpha+65);
        if(opacity==0){Blank();return;}
        int h=Math.Max(32,Math.Min(110,rect.Bottom/21));
        pos.X+=rect.Right/2-3*h/2;
        pos.Y+=rect.Bottom/10;
        if(alpha==0)firstSend=now;
        bool newPixels=shown!=next || lastHeight!=h;
        bool same=!newPixels && alpha==opacity && lastPos==pos;
        if(view!=null){
            if(newPixels)Send(LabelImage(next,h),opacity);
            else{
                if(alpha!=opacity)view.Write(16,opacity);
                view.Write(4,Environment.TickCount);
            }
        }
        shown=next;alpha=opacity;lastPos=pos;lastHeight=h;
        int ack=view==null?0:view.ReadInt32(20);
        if(!UseFallback(view!=null,Environment.TickCount,ack,now-firstSend)){
            if(Visible)Hide();
            return;
        }
        if(same && Visible)return;
        Present(LabelImage(next,h),pos,(byte)alpha);
        if(!Visible)Show();
    }
    static Bitmap Render(string text,int height){
        var image=new Bitmap(height*3,height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(image)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.ScaleTransform(height/60f,height/60f);
            var box=new RectangleF(0,0,180,60);
            using(var shade=new LinearGradientBrush(box,Color.Transparent,Color.Transparent,0f)){
                var blend=new ColorBlend(5);
                blend.Positions=new float[]{0,.18f,.5f,.82f,1};
                blend.Colors=new[]{Color.Transparent,Color.FromArgb(187,17,17,15),Color.FromArgb(218,12,12,10),
                    Color.FromArgb(187,17,17,15),Color.Transparent};
                shade.InterpolationColors=blend;
                g.FillRectangle(shade,0,6,180,48);
            }
            using(var gold=new LinearGradientBrush(box,Color.Transparent,Color.Transparent,0f)){
                var stops=new ColorBlend(5);
                stops.Positions=new float[]{0,.25f,.5f,.75f,1};
                stops.Colors=new[]{Color.Transparent,Color.FromArgb(168,172,141,85),Color.FromArgb(235,236,215,160),
                    Color.FromArgb(168,172,141,85),Color.Transparent};
                gold.InterpolationColors=stops;
                using(var pen=new Pen(gold,1.2f)){
                    foreach(int y in new[]{6,54}){
                        g.DrawLine(pen,0,y,180,y);
                        g.FillPolygon(gold,new[]{new Point(83,y),new Point(90,y-3),new Point(97,y),new Point(90,y+3)});
                    }
                    pen.Width=.65f;
                    g.DrawLines(pen,new[]{new Point(157,30),new Point(144,10),new Point(36,10),new Point(23,30),new Point(36,50),new Point(144,50),new Point(157,30)});
                    foreach(int x in new[]{23,157})
                        g.FillPolygon(gold,new[]{new Point(x-3,30),new Point(x,25),new Point(x+3,30),new Point(x,35)});
                }
            }
            using(var font=new Font("Georgia",29,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            using(var ivory=new SolidBrush(Color.FromArgb(255,248,240,211))){
                g.DrawString(text,font,Brushes.Black,91,31,format);
                g.DrawString(text,font,ivory,90,29,format);
            }
        }
        return image;
    }
    void Present(Bitmap image,Point pos,byte opacity){
        IntPtr dc=GetDC(IntPtr.Zero),mem=CreateCompatibleDC(dc);
        IntPtr bitmap=image.GetHbitmap(Color.FromArgb(0)),old=SelectObject(mem,bitmap);
        try{
            Size size=image.Size;Point origin=Point.Empty;
            var blend=new Blend{Alpha=opacity,Format=1};
            UpdateLayeredWindow(Handle,dc,ref pos,ref size,mem,ref origin,0,ref blend,2);
        }finally{
            SelectObject(mem,old);DeleteObject(bitmap);DeleteDC(mem);ReleaseDC(IntPtr.Zero,dc);
        }
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==2 && args[0]=="--test"){
            if(UseFallback(true,5000,1000,0)||UseFallback(true,5349,0,349)||
                UseFallback(true,5400,5390,400)||!UseFallback(true,5400,1000,400)||
                !UseFallback(true,5400,0,400)||!UseFallback(false,5000,0,0))return 2;
            using(var test=new WaveHud()){
                var firstImage=test.LabelImage("1/1",60);
                test.LabelImage("0/1",60);
                if(test.LabelImage("1/1",60)!=firstImage || test.LabelImage("1/1",75).Height!=75 ||
                    test.labels.Count!=1)return 3;
            }
            var s=new byte[125];
            for(int total=0;total<=13;total++)for(int dead=0;dead<=total;dead++){
                Array.Clear(s,0,s.Length);
                for(int i=0;i<total;i++)s[(770+i)/8]|=(byte)(128>>((770+i)%8));
                for(int i=0;i<dead;i++)s[(783+i)/8]|=(byte)(128>>((783+i)%8));
                if(Count(s)!=(total==0?"":(total-dead)+"/"+total))return 1;
            }
            using(var preview=Render("2/2",100))preview.Save(args[1],ImageFormat.Png);
            return 0;
        }
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\GreatBattle.WaveHud",out first)){
            if(!first)return 0;
            SetProcessDPIAware();
            using(var hud=new WaveHud())Application.Run();
        }
        return 0;
    }
}
