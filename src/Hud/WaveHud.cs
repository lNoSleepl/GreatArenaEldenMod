// The launcher owns the counter window. The game publishes a single read-only
// sample through CoopLog. No game process handles or DXGI callbacks are needed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class WaveHud : Form
{
    [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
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
    [DllImport("user32",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dc,ref Point pos,ref Size size,
        IntPtr source,ref Point origin,int key,ref Blend blend,int mode);
    struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential,Pack=1)] struct Blend { public byte Op,Flags,Alpha,Format; }
    readonly int pid;
    readonly Timer clock=new Timer();
    readonly Stopwatch elapsed=Stopwatch.StartNew();
    MemoryMappedFile bus;
    MemoryMappedViewAccessor view;
    bool warned,painted;
    long reconnect;
    internal static void Start(int gameId){
        try{
            var thread=new System.Threading.Thread(delegate(){
                try{
                    try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                    using(var hud=new WaveHud(gameId)){
                        BattleGuard.Log("counter-start");
                        Application.Run();
                    }
                }catch(Exception e){BattleGuard.Log("counter-stop "+e.GetType().Name);}
            });
            thread.IsBackground=true;
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
        }catch(Exception e){BattleGuard.Log("counter-thread "+e.GetType().Name);}
    }
    static string Decode(long packet,int tick){
        uint data=unchecked((uint)packet);
        if((data>>16)!=0x4742 || unchecked((uint)(tick-(int)(packet>>32)))>1500)return "";
        int total=(int)(data>>8)&255,alive=(int)data&255;
        return total<1||total>13||alive>total?"":alive+"/"+total;
    }
    void Disconnect(){
        if(view!=null){view.Dispose();view=null;}
        if(bus!=null){bus.Dispose();bus=null;}
    }
    string Sample(){
        if(view==null){
            if(elapsed.ElapsedMilliseconds<reconnect)return "";
            reconnect=elapsed.ElapsedMilliseconds+1000;
            try{
                bus=MemoryMappedFile.OpenExisting(@"Local\GreatBattle.Counter.1."+pid,MemoryMappedFileRights.Read);
                view=bus.CreateViewAccessor(0,8,MemoryMappedFileAccess.Read);
                BattleGuard.Log("counter-connected");
            }catch(FileNotFoundException){
                if(!warned && elapsed.ElapsedMilliseconds>=30000){
                    warned=true;BattleGuard.Log("counter-no-signal");
                }
                return "";
            }catch{Disconnect();throw;}
        }
        return Decode(view.ReadInt64(0),Environment.TickCount);
    }
    // Keep a small set of recent labels, including the common 1/1 and 0/1 pair.
    readonly Dictionary<string,Bitmap> labels=new Dictionary<string,Bitmap>();
    int labelHeight;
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
    void Blank(){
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
    WaveHud(int gameId){
        pid=gameId;
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;
        ShowInTaskbar=false;
        TopMost=true;
        clock.Interval=50;
        clock.Tick+=delegate {
            try{Poll();clock.Interval=50;}
            catch(Exception e){
                clock.Interval=1000;
                if(!warned){warned=true;BattleGuard.Log("counter-retry "+e.GetType().Name);}
                Disconnect();ClearHud();
            }
        };
        clock.Start();
    }
    protected override void Dispose(bool disposing){
        if(disposing){clock.Dispose();ClearLabels();Disconnect();}
        base.Dispose(disposing);
    }
    void ClearHud(){Blank();shown="";zeroUntil=0;}
    void Poll(){
        string next=Sample();
        if(next.Length==0){ClearHud();return;}
        IntPtr window=GetForegroundWindow();int owner;Rect rect;var pos=Point.Empty;
        GetWindowThreadProcessId(window,out owner);
        if(owner!=pid||!GetClientRect(window,out rect)||rect.Bottom<300||rect.Right<150||
           !ClientToScreen(window,ref pos)){ClearHud();return;}
        long now=elapsed.ElapsedMilliseconds;
        bool zero=next.StartsWith("0/");
        if(!zero)zeroUntil=0;
        else if(zeroUntil==0)zeroUntil=now+500;
        int opacity=zero && now>=zeroUntil?Math.Max(0,alpha-55):Math.Min(255,alpha+65);
        if(opacity==0){Blank();return;}
        int h=Math.Max(32,Math.Min(110,rect.Bottom/21));
        pos.X+=rect.Right/2-3*h/2;
        pos.Y+=rect.Bottom/10;
        bool same=shown==next && lastHeight==h && alpha==opacity && lastPos==pos;
        if(same && Visible)return;
        Present(LabelImage(next,h),pos,(byte)opacity);
        if(!Visible){
            Show();
            SetWindowPos(Handle,new IntPtr(-1),pos.X,pos.Y,3*h,h,0x0010);
            if(!painted){BattleGuard.Log("counter-visible");painted=true;}
        }
        shown=next;alpha=opacity;lastPos=pos;lastHeight=h;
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
        IntPtr dc=GetDC(IntPtr.Zero),mem=IntPtr.Zero,bitmap=IntPtr.Zero,old=IntPtr.Zero;
        try{
            mem=CreateCompatibleDC(dc);
            bitmap=image.GetHbitmap(Color.FromArgb(0));
            old=SelectObject(mem,bitmap);
            Size size=image.Size;Point origin=Point.Empty;
            var blend=new Blend{Alpha=opacity,Format=1};
            if(!UpdateLayeredWindow(Handle,dc,ref pos,ref size,mem,ref origin,0,ref blend,2))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }finally{
            if(old!=IntPtr.Zero)SelectObject(mem,old);
            if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
            if(mem!=IntPtr.Zero)DeleteDC(mem);
            if(dc!=IntPtr.Zero)ReleaseDC(IntPtr.Zero,dc);
        }
    }
#if HUD_TEST
    [STAThread] static int Main(string[] args){
        const long tag=0x47420000;
        for(int n=0;n<=13;n++)for(int a=0;a<=n;a++){
            if(Decode(tag|(long)(n<<8|a),0)!=(n==0?"":a+"/"+n))return 1;
        }
        if(Decode(tag|0x0304,0)!="" || Decode(tag|0x0201,1501)!="" ||
           Decode(unchecked((long)0xffffffff47420201UL),2)!="1/2" || Decode(0,0)!="")return 2;
        int id=Process.GetCurrentProcess().Id;
        using(var map=MemoryMappedFile.CreateNew(@"Local\GreatBattle.Counter.1."+id,8))
        using(var writer=map.CreateViewAccessor())
        using(var hud=new WaveHud(id)){
            writer.Write(0,((long)Environment.TickCount<<32)|tag|0x0503);
            if(hud.Sample()!="3/5")return 3;
            foreach(int h in new[]{32,51,68,102,110}){
                var picture=hud.LabelImage("3/5",h);
                if(hud.LabelImage("3/5",h)!=picture||picture.Height!=h)return 4;
                hud.Present(picture,new Point(-500,-500),255);
            }
            hud.LabelImage("3/5",102).Save(args[0],ImageFormat.Png);
        }
        string path=args[0]+".xml";
        const string full="<ScreenMode>FULLSCREEN</ScreenMode>",window="<ScreenMode>WINDOWED</ScreenMode>";
        foreach(var enc in new System.Text.Encoding[]{System.Text.Encoding.Unicode,new System.Text.UTF8Encoding(false)}){
            string initial="<config>"+full+"<Other>1</Other></config>";
            File.WriteAllText(path,initial,enc);
            var original=File.ReadAllBytes(path);
            using(var screen=new HudScreen()){
                screen.Enable(path);
                if(!File.ReadAllText(path).Contains(">BORDERLESS<") ||
                    !System.Linq.Enumerable.SequenceEqual(original,File.ReadAllBytes(path+".GreatBattle.bak")))return 5;
            }
            if(!System.Linq.Enumerable.SequenceEqual(original,File.ReadAllBytes(path)))return 6;
            using(var screen=new HudScreen()){
                screen.Enable(path);
                File.WriteAllText(path,File.ReadAllText(path).Replace(">1<",">2<"),enc);
            }
            if(File.ReadAllText(path)!=initial.Replace(">1<",">2<"))return 7;
            File.WriteAllText(path,window,enc);
            using(var screen=new HudScreen()){screen.Enable(path);}
            if(File.ReadAllText(path)!=window)return 8;
        }
        Console.WriteLine("PASS counter IPC, counts, wrap, stale data, DPI, layered window");
        return 0;
    }
#endif
}

// Only change ScreenMode with the player's agreement, and only for this session.
// Reread the file on exit so adjustments made in the game are preserved.
internal sealed class HudScreen : IDisposable
{
    const string Full="<ScreenMode>FULLSCREEN</ScreenMode>";
    const string Borderless="<ScreenMode>BORDERLESS</ScreenMode>";
    string path;
    static bool Switch(string file,string from,string to,string backup){
        if(!File.Exists(file) || new FileInfo(file).Length>1048576 ||
            (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
        byte[] bytes=File.ReadAllBytes(file);
        System.Text.Encoding enc;
        if(bytes.Length>=2 && bytes[0]==255 && bytes[1]==254)enc=new System.Text.UnicodeEncoding(false,false,true);
        else enc=new System.Text.UTF8Encoding(false,true);
        string text=enc.GetString(bytes);
        if(!text.Contains(from))return false;
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(tmp,enc.GetBytes(text.Replace(from,to)));
            if(!System.Linq.Enumerable.SequenceEqual(bytes,File.ReadAllBytes(file)))return false;
            File.Replace(tmp,file,backup);
            return true;
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static HudScreen Begin(){
        var session=new HudScreen();
        try{
            string cfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                    "EldenRing","GraphicsConfig.xml");
            if(File.Exists(cfg) && new FileInfo(cfg).Length<=1048576 && File.ReadAllText(cfg).Contains(Full)){
                if(MessageBox.Show("В полноэкранном режиме счётчик может быть скрыт. Перейти на время игры в режим без рамки?\n\nПосле выхода лаунчер вернёт полноэкранный режим.",
                    "Great Battle  |  Счётчик врагов",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){
                    session.Enable(cfg);
                }
            }
        }catch(Exception e){BattleGuard.Log("counter-mode-unavailable "+e.GetType().Name);}
        return session;
    }
    internal void Enable(string cfg){
        string backup=cfg+".GreatBattle.bak";
        if(Switch(cfg,Full,Borderless,backup)){
            path=cfg;
            BattleGuard.Log("counter-borderless");
        }else BattleGuard.Log("counter-mode-unchanged");
    }
    public void Dispose(){
        if(path==null)return;
        try{
            if(Switch(path,Borderless,Full,null))BattleGuard.Log("counter-fullscreen-restored");
        }catch(Exception e){BattleGuard.Log("counter-restore-error "+e.GetType().Name);}
        path=null;
    }
}
