using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;

class ShiftTile : ApplicationContext {
    [StructLayout(LayoutKind.Sequential)] struct Rect {
        public int l,t,r,b;
        public Rectangle Box {get {return Rectangle.FromLTRB(l,t,r,b);}}
    }
    delegate void WinEvent(IntPtr hook,uint ev,IntPtr hwnd,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a,uint b,IntPtr dll,WinEvent cb,uint pid,uint tid,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Style(IntPtr h,int n);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [StructLayout(LayoutKind.Sequential)] struct CursorInfo {public int size,flags;public IntPtr cursor;public Point point;}
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr h,int id);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out Rect r,int len);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m,int type,out uint x,out uint y);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p,uint flags);
    static readonly IntPtr None=IntPtr.Zero;
    static string[] names={"Halves","Wide left","Wide right","Thirds","Wide center","Stack right","Stack left","Quarters","Rows","Full area"};
    // Coordinates in twelfths of the usable display.
    static int[][] layouts={
        new[]{0,0,6,12,6,0,12,12},new[]{0,0,8,12,8,0,12,12},new[]{0,0,4,12,4,0,12,12},
        new[]{0,0,4,12,4,0,8,12,8,0,12,12},new[]{0,0,3,12,3,0,9,12,9,0,12,12},
        new[]{0,0,6,12,6,0,12,6,6,6,12,12},new[]{0,0,6,6,0,6,6,12,6,0,12,12},
        new[]{0,0,6,6,6,0,12,6,0,6,6,12,6,6,12,12},new[]{0,0,12,6,0,6,12,12},new[]{0,0,12,12}};
    static Rectangle Zone(Rectangle a,int i,int j){
        int[] z=layouts[i]; int k=j*4;
        return Rectangle.FromLTRB(a.X+a.Width*z[k]/12,a.Y+a.Height*z[k+1]/12,
          a.X+a.Width*z[k+2]/12,a.Y+a.Height*z[k+3]/12);
    }
    static int Hit(Rectangle a,int i,Point p){
        for(int j=0;j<layouts[i].Length/4;j++) if(Zone(a,i,j).Contains(p)) return j;
        return -1;
    }
    class Layer:Form {
        public Layer(){
            FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false; TopMost=true; AutoScaleMode=AutoScaleMode.None; DoubleBuffered=true;
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{
            CreateParams p=base.CreateParams; p.ExStyle|=0x080800a0;return p;
        }}
        public void Place(Rectangle box){
            if(!Visible){Bounds=box;Show();}
            if(Bounds!=box)Bounds=box;
        }
    }
    class Picker:Layer {
        public int active,selected;
        public Picker(){Opacity=.97; BackColor=Color.FromArgb(21,28,45);}
        public Rectangle Tile(int i){
            int w=Width/(names.Length+1);
            return new Rectangle(w/2+i*w,Height/5,w*87/100,Height*3/5);
        }
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;
            using(Brush dim=new SolidBrush(Color.FromArgb(94,113,143)))
            using(Brush light=new SolidBrush(Color.FromArgb(176,212,249)))
            using(Brush hot=new SolidBrush(Color.FromArgb(54,226,192))){
                for(int i=0;i<names.Length;i++){
                    Rectangle tile=Tile(i);
                    for(int j=0;j<layouts[i].Length/4;j++){
                        Rectangle r=Zone(tile,i,j); r.Inflate(-1,-1);
                        g.FillRectangle(i!=active?dim:j==selected?hot:light,r);
                    }
                    if(i==active)g.FillRectangle(hot,tile.X,tile.Bottom+4,tile.Width,3);
                }
            }
        }
    }
    Picker bar=new Picker();
    Layer[] panes={new Layer(),new Layer(),new Layer(),new Layer()};
    Timer poll=new Timer{Interval=15};
    NotifyIcon tray=new NotifyIcon();
    ContextMenuStrip menu=new ContextMenuStrip();
    WinEvent callback;
    IntPtr hook,window;
    int layout,chosen=-1;
    bool paused,dragging,visible,resizing;
    Rectangle area,initial,target;
    Point start;
    string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShiftTile","layout.txt");
    static bool Down(int k){return GetAsyncKeyState(k)<0;}
    static bool Mouse(){return Down(SystemInformation.MouseButtonsSwapped?2:1);}
    static bool ResizeCursor(){
        CursorInfo info=new CursorInfo();info.size=Marshal.SizeOf(info);
        if(!GetCursorInfo(ref info))return false;
        IntPtr c=info.cursor;
        for(int id=32642;id<=32645;id++)if(c==LoadCursor(None,id))return true;
        return false;
    }
    void Save(){
        try{Directory.CreateDirectory(Path.GetDirectoryName(settings));File.WriteAllText(settings,layout.ToString());}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void Preview(Point p){
        Rectangle a=Screen.FromPoint(p).WorkingArea;
        if(!visible || area!=a){
            area=a; uint x,y;
            if(GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y)!=0)x=96;
            int w=Math.Min(a.Width-16,880*(int)x/96);
            bar.Bounds=new Rectangle(a.X+(a.Width-w)/2,a.Y+Math.Min(100,a.Height/9),w,w/10);
            chosen=-1;
        }
        int old=layout, j=-1;
        Point local=new Point(p.X-bar.Left,p.Y-bar.Top);
        for(int i=0;i<names.Length;i++){
            j=Hit(bar.Tile(i),i,local);
            if(j>=0){layout=i;break;}
        }
        if(j<0)j=Hit(a,layout,p);
        if(j<0){Hide();return;}
        if(visible && chosen==j && old==layout)return;
        chosen=j;target=Zone(a,layout,j);
        for(int k=0;k<4;k++){
            Layer pane=panes[k];
            if(k>=layouts[layout].Length/4){pane.Hide();continue;}
            Rectangle r=Zone(a,layout,k);r.Inflate(-3,-3);
            pane.BackColor=k==j?Color.FromArgb(0,204,176):Color.FromArgb(31,56,96);
            pane.Opacity=k==j?.36:.18;pane.Place(r);
        }
        bar.active=layout;bar.selected=j;bar.Place(bar.Bounds);bar.Invalidate();
        SetWindowPos(bar.Handle,new IntPtr(-1),0,0,0,0,19);
        visible=true;
    }
    void Hide(){
        visible=false;chosen=-1;bar.Hide();foreach(Layer l in panes)l.Hide();
    }
    static bool Snap(IntPtr h,Rectangle box,bool async){
        Rect r,f;
        if(!GetWindowRect(h,out r))return false;
        if(DwmGetWindowAttribute(h,9,out f,16)!=0 || f.r<=f.l)f=r;
        return SetWindowPos(h,None,box.Left+r.l-f.l,box.Top+r.t-f.t,
          box.Width+r.Box.Width-f.Box.Width,box.Height+r.Box.Height-f.Box.Height,0x14u|(async?0x4000u:0u));
    }
    delegate bool Visitor(IntPtr h,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visitor visit,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder title,int length);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Cloak(IntPtr h,int attr,out int value,int size);
    class Choice {
        public IntPtr handle;
        public uint pid;
        public string title,app;
        public override string ToString(){return title;}
    }
    static bool Eligible(IntPtr h){
        int ex=Style(h,-20),hidden;
        return IsWindowVisible(h)&&(Style(h,-16)&0x40000)!=0&&(ex&0x8000080)==0
            &&(GetWindow(h,4)==None||(ex&0x40000)!=0)
            &&(Cloak(h,14,out hidden,4)!=0||hidden==0);
    }
    static List<Choice> Candidates(IntPtr first){
        List<Choice> items=new List<Choice>();
        EnumWindows(delegate(IntPtr h,IntPtr data){
            if(h==first||!Eligible(h))return true;
            var title=new System.Text.StringBuilder(1024);
            if(GetWindowText(h,title,title.Capacity)==0)return true;
            uint pid;GetWindowThreadProcessId(h,out pid);
            string app="Window";
            try{using(Process proc=Process.GetProcessById((int)pid))app=proc.ProcessName;}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            items.Add(new Choice{handle=h,pid=pid,app=app,title=title.ToString()});
            return true;
        },None);
        return items;
    }
    static List<Rectangle> Neighbors(Rectangle a,int i,Rectangle first){
        List<Rectangle> result=new List<Rectangle>();
        for(int j=0;j<layouts[i].Length/4;j++){
            Rectangle z=Zone(a,i,j);
            if((z.Left==first.Right||z.Right==first.Left)&&z.Top<first.Bottom&&z.Bottom>first.Top)result.Add(z);
        }
        for(int j=0;j<layouts[i].Length/4;j++){
            Rectangle z=Zone(a,i,j);
            if((z.Top==first.Bottom||z.Bottom==first.Top)&&z.Left<first.Right&&z.Right>first.Left)result.Add(z);
        }
        return result;
    }
    string OffPath {get{return Path.ChangeExtension(settings,"no-pair");}}
    bool pairing=true;
    Form panel;
    void Dismiss(){if(panel!=null)panel.Close();}
    void PlaceSecond(Choice c,Rectangle dest,int attempt){
        uint pid;GetWindowThreadProcessId(c.handle,out pid);
        if(pid!=c.pid||!Eligible(c.handle)||window!=None||paused)return;
        if(IsIconic(c.handle)||IsZoomed(c.handle)){
            if(attempt>=12)return;
            if(attempt%4==0)ShowWindowAsync(c.handle,9);
            Later(60,delegate{PlaceSecond(c,dest,attempt+1);});return;
        }
        SetWindowPos(c.handle,None,0,0,0,0,0x4043);
        SetForegroundWindow(c.handle);
        Snap(c.handle,dest,true);
        Later(170,delegate{
            uint id;GetWindowThreadProcessId(c.handle,out id);
            if(id==pid&&window==None&&!Mouse()&&Eligible(c.handle)&&!IsIconic(c.handle)&&!IsZoomed(c.handle))Snap(c.handle,dest,true);
        });
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ThumbProps {public uint flags;public Rect dest,src;public byte opacity;public int visible,client;}
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dst,IntPtr src,out IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out Size size);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref ThumbProps p);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int val,int len);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr res);
    [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")] static extern IntPtr ClassIcon(IntPtr h,int index);
    static Icon AppIcon(IntPtr h,int dpi){
        try{
            IntPtr icon;
            SendMessageTimeout(h,127,new IntPtr(1),new IntPtr(dpi),2,30,out icon);
            if(icon==None)icon=ClassIcon(h,-14);
            if(icon==None)icon=ClassIcon(h,-34);
            if(icon!=None)return (Icon)Icon.FromHandle(icon).Clone();
        }catch(Exception){}
        return (Icon)SystemIcons.Application.Clone();
    }
    class Gallery:Form{
        public class Card{
            public Choice item;public Icon icon;public IntPtr thumb;
            public Size size;public Rectangle bounds,preview;public bool live;
        }
        public List<Card> cards=new List<Card>();
        List<Rectangle> zones;List<string> labels=new List<string>();
        Action<Choice,Rectangle> choose;
        int dpi,gap,head,top,scroll,limit,hot=-1,zone;
        int P(int n){return Math.Max(1,(n*dpi+48)/96);}
        static System.Drawing.Drawing2D.GraphicsPath Round(Rectangle r,int d){
            var path=new System.Drawing.Drawing2D.GraphicsPath();
            path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
        }
        Rectangle Tab(int n){
            int w=Math.Min(P(126),(Width-P(20))/zones.Count);
            return new Rectangle((Width-zones.Count*w)/2+n*w,P(8),w-P(4),P(30));
        }
        public Gallery(List<Choice> items,List<Rectangle> options,Rectangle first,Action<Choice,Rectangle> accept){
            zones=options;choose=accept;
            Text="ShiftTile";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;
            BackColor=Color.FromArgb(56,56,56);ForeColor=Color.White;
            uint x,y;
            if(GetDpiForMonitor(MonitorFromPoint(zones[0].Location,2),0,out x,out y)!=0)x=96;
            dpi=(int)x;gap=P(22);head=P(33);top=zones.Count>1?P(46):0;
            Font=new Font("Segoe UI",P(11),GraphicsUnit.Pixel);
            foreach(var z in zones){
                string name=z.Left>=first.Right?"Right":z.Right<=first.Left?"Left":z.Top>=first.Bottom?"Below":"Above";
                if(z.Height<first.Height)name=(z.Top==first.Top?"Top ":"Bottom ")+name.ToLowerInvariant();
                labels.Add(name);
            }
            Bounds=Rectangle.Inflate(zones[0],-P(7),-P(7));
            int corner=2;DwmSetWindowAttribute(Handle,33,ref corner,4);
            foreach(var item in items){
                Card c=new Card{item=item,icon=AppIcon(item.handle,dpi)};
                c.live=DwmRegisterThumbnail(Handle,item.handle,out c.thumb)==0&&DwmQueryThumbnailSourceSize(c.thumb,out c.size)==0&&c.size.Width>0&&c.size.Height>0;
                if(!c.live)c.size=new Size(480,320);
                cards.Add(c);
            }
            Arrange();
        }
        void Arrange(){
            int available=Width-2*gap;
            int h=Math.Max(40,Math.Min(P(388),Height-top-head-2*gap));
            int y=top+gap*2;
            for(int n=0;n<cards.Count;){
                int start=n,total=0;
                while(n<cards.Count){
                    var c=cards[n];
                    int pw=Math.Min(available,Math.Max(1,(int)((double)h*c.size.Width/c.size.Height)));
                    int ph=Math.Min(h,Math.Max(1,(int)((double)pw*c.size.Height/c.size.Width)));
                    int w=Math.Min(available,Math.Max(P(145),pw));
                    if(n>start&&total+gap+w>available)break;
                    c.bounds=new Rectangle(0,y,w,h+head);
                    c.preview=new Rectangle((w-pw)/2,y+head+(h-ph)/2,pw,ph);
                    total+=w+(n==start?0:gap);n++;
                }
                int left=(Width-total)/2;
                for(int j=start;j<n;j++){
                    var c=cards[j];c.bounds.Offset(left,0);c.preview.Offset(left,0);left+=c.bounds.Width+gap;
                }
                y+=h+head+gap;
            }
            limit=Math.Max(0,y-Height);
            if(y<Height)foreach(var c in cards){int shift=(Height-y-gap)/2;c.bounds.Offset(0,shift);c.preview.Offset(0,shift);}
            UpdateThumbs();
        }
        Rectangle View(Rectangle r){r.Offset(0,-scroll);return r;}
        void UpdateThumbs(){
            foreach(var c in cards){
                if(!c.live)continue;
                Rectangle r=View(c.preview);
                int t=Math.Max(top,r.Top),b=Math.Min(Height,r.Bottom);
                var p=new ThumbProps{flags=8};
                if(b>t){
                    p.flags=15;p.visible=1;p.opacity=255;
                    p.dest=new Rect{l=r.Left,t=t,r=r.Right,b=b};
                    p.src=new Rect{l=0,r=c.size.Width,t=(t-r.Top)*c.size.Height/r.Height,b=(b-r.Top)*c.size.Height/r.Height};
                    if(p.src.b<=p.src.t)p.visible=0;
                }
                if(DwmUpdateThumbnailProperties(c.thumb,ref p)!=0)c.live=false;
            }
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
            if(zones.Count>1)for(int i=0;i<zones.Count;i++){
                var tab=Tab(i);
                using(var path=Round(tab,P(10)))g.FillPath(i==zone?Brushes.LightSkyBlue:Brushes.DimGray,path);
                TextRenderer.DrawText(g,labels[i],Font,tab,i==zone?Color.Black:Color.White,flags|TextFormatFlags.HorizontalCenter);
            }
            g.SetClip(new Rectangle(0,top,Width,Height-top));
            for(int i=0;i<cards.Count;i++){
                var c=cards[i];Rectangle r=View(c.bounds);
                if(r.Bottom<=top||r.Top>=Height)continue;
                using(var shape=Round(r,P(18)))
                using(var fill=new SolidBrush(Color.FromArgb(20,20,20))){
                    g.FillPath(fill,shape);
                    if(hot==i)using(var pen=new Pen(Color.LightSkyBlue,P(2)))using(var rim=Round(Rectangle.Inflate(r,P(2),P(2)),P(21)))g.DrawPath(pen,rim);
                }
                g.DrawIcon(c.icon,new Rectangle(r.X+P(9),r.Y+P(9),P(14),P(14)));
                TextRenderer.DrawText(g,c.item.title,Font,new Rectangle(r.X+P(30),r.Y,r.Width-P(37),head),Color.White,flags);
                if(!c.live)g.DrawIcon(c.icon,new Rectangle(r.X+r.Width/2-P(24),r.Y+r.Height/2-P(24),P(48),P(48)));
            }
            if(limit>0){
                int len=Math.Max(P(22),(Height-top)*(Height-top)/(Height-top+limit));
                g.FillRectangle(Brushes.Gray,Width-P(6),top+(Height-top-len)*scroll/limit,P(3),len);
            }
        }
        int At(Point p){return p.Y<top?-1:cards.FindIndex(c=>View(c.bounds).Contains(p));}
        protected override void OnMouseMove(MouseEventArgs e){
            int n=At(e.Location);if(n!=hot){hot=n;Invalidate();}
            Cursor=n>=0?Cursors.Hand:Cursors.Default;
        }
        protected override void OnMouseWheel(MouseEventArgs e){
            scroll=Math.Max(0,Math.Min(limit,scroll-e.Delta*P(100)/120));hot=At(e.Location);UpdateThumbs();
        }
        void SelectZone(int n){
            zone=n;scroll=0;hot=-1;Bounds=Rectangle.Inflate(zones[n],-P(7),-P(7));Arrange();
        }
        void Pick(int n){
            Close();if(n>=0)choose(cards[n].item,zones[zone]);
        }
        protected override void OnMouseClick(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            if(e.Y<top)for(int j=0;j<zones.Count;j++)if(Tab(j).Contains(e.Location)){SelectZone(j);return;}
            Pick(At(e.Location));
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==Keys.Escape){Close();return true;}
            if(key==Keys.Enter){Pick(Math.Max(0,hot));return true;}
            if(key==Keys.Tab&&zones.Count>1){SelectZone((zone+1)%zones.Count);return true;}
            if(key==Keys.Left||key==Keys.Right||key==Keys.Down||key==Keys.Up||key==Keys.Tab){
                int step=(key==Keys.Left||key==Keys.Up)?-1:1;
                hot=hot<0?0:(hot+step+cards.Count)%cards.Count;
                Rectangle r=View(cards[hot].bounds);
                scroll=Math.Max(0,Math.Min(limit,scroll+(r.Top<top? r.Top-top-gap:Math.Max(0,r.Bottom+gap-Height))));
                UpdateThumbs();return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void OnFormClosed(FormClosedEventArgs e){
            foreach(var c in cards){if(c.thumb!=None)DwmUnregisterThumbnail(c.thumb);c.icon.Dispose();}
            base.OnFormClosed(e);
        }
    }
    void Offer(IntPtr first,Rectangle a,int i,Rectangle placed){
        if(!pairing||paused||Down(27))return;
        var zones=Neighbors(a,i,placed);
        if(zones.Count==0)return;
        Dismiss();
        var items=Candidates(first);
        if(items.Count==0)return;
        var f=new Gallery(items,zones,placed,delegate(Choice c,Rectangle dest){PlaceSecond(c,dest,0);});
        panel=f;
        var watch=new Timer{Interval=40};
        watch.Tick+=delegate{if(Down(27)||(Mouse()&&!f.Bounds.Contains(Cursor.Position))||!IsWindowVisible(first)||IsIconic(first))f.Close();};
        f.FormClosed+=delegate{watch.Dispose();panel=null;};
        f.Deactivate+=delegate{if(f.Visible)f.Close();};
        f.Show();if(!f.IsDisposed)watch.Start();
    }
    void Cancel(){poll.Stop();Hide();window=None;}
    void Event(IntPtr unused,uint ev,IntPtr h,int obj,int child,uint thread,uint time){
        if(paused||h==None)return;
        if(ev==10){ Dismiss();
            Cancel();
            Rect r;
            if(!Mouse()||!IsWindowVisible(h)||(Style(h,-16)&0x40000)==0||!GetWindowRect(h,out r))return;
            window=h;initial=r.Box;start=Cursor.Position;dragging=false;resizing=ResizeCursor();
            poll.Start();
        }else if(h==window){
            bool apply=visible && Down(16) && !Down(27) && !Mouse() && !IsIconic(h);
            if(apply)Preview(Cursor.Position);
            apply &= visible;
            Cancel();
            if(apply){
                Save();
                Rectangle dest=target,screenArea=area;int selectedLayout=layout;
                if(IsZoomed(h))ShowWindowAsync(h,9);
                Later(65,delegate{
                    if(window==None && !Mouse() && IsWindowVisible(h)&&!IsIconic(h)&&!IsZoomed(h)){

                        Snap(h,dest,true);
                        Later(130,delegate{if(window==None&&!Mouse()&&IsWindowVisible(h)&&!IsIconic(h)&&!IsZoomed(h)&&Snap(h,dest,true)&&GetForegroundWindow()==h)Offer(h,screenArea,selectedLayout,dest);});
                    }
                });
            }
        }
    }
    static void Later(int ms,Action action){
        Timer timer=new Timer{Interval=ms};timer.Tick+=delegate{timer.Dispose();action();};timer.Start();
    }
    void Tick(object s,EventArgs e){
        Rect r;
        if(Down(27)||!GetWindowRect(window,out r)||resizing){Cancel();return;}
        if(!Mouse()){
            IntPtr old=window;poll.Stop();
            Later(350,delegate{if(window==old&&!Mouse())Cancel();});return;
        }
        Point p=Cursor.Position;
        if(!dragging){
            if(ResizeCursor()){Cancel();return;}
            if(r.Box.Size==initial.Size && r.Box.Location!=initial.Location)dragging=true;
            else if(r.Box.Size!=initial.Size){
                if(r.l==initial.Left||r.r==initial.Right||r.t==initial.Top||r.b==initial.Bottom){Cancel();return;}
                initial=r.Box;
            }
            else if(Math.Abs(start.X-p.X)+Math.Abs(start.Y-p.Y)>5 && r.Box==initial)dragging=true;
        }
        if(dragging && Down(16))Preview(p);else if(visible)Hide();
    }
    static Icon Logo(){
        using(Bitmap b=new Bitmap(32,32)){
            using(Graphics g=Graphics.FromImage(b)){
                g.Clear(Color.FromArgb(21,28,45));g.FillRectangle(Brushes.Turquoise,3,4,15,24);
                g.FillRectangle(Brushes.White,20,4,9,11);g.FillRectangle(Brushes.White,20,17,9,11);
            }
            IntPtr ptr=b.GetHicon();Icon icon=(Icon)Icon.FromHandle(ptr).Clone();DestroyIcon(ptr);return icon;
        }
    }
    void Run(){
        try{int i=int.Parse(File.ReadAllText(settings));if(i>=0&&i<names.Length)layout=i;}catch(Exception){}
        callback=Event;hook=SetWinEventHook(10,11,None,callback,0,0,2);
        if(hook==None){MessageBox.Show("Windows could not start the window move listener.","ShiftTile");return;}
        poll.Tick+=Tick;
        for(int i=0;i<names.Length;i++){
            int index=i;menu.Items.Add(names[i],null,delegate{layout=index;Save();});
        }
        menu.Opening+=delegate{for(int i=0;i<names.Length;i++)((ToolStripMenuItem)menu.Items[i]).Checked=i==layout;};
        menu.Items.Add(new ToolStripSeparator());
        ToolStripMenuItem pause=new ToolStripMenuItem("Pause snapping"){CheckOnClick=true};
        pause.CheckedChanged+=delegate{paused=pause.Checked;Cancel();tray.Text=paused?"ShiftTile (paused)":"ShiftTile";};
        pairing=!File.Exists(OffPath);
        var toggle=new ToolStripMenuItem("Choose a second window"){CheckOnClick=true,Checked=pairing};
        toggle.CheckedChanged+=delegate{
            pairing=toggle.Checked;
            if(!pairing)Dismiss();
            try{
                if(pairing)File.Delete(OffPath);
                else{Directory.CreateDirectory(Path.GetDirectoryName(settings));File.WriteAllText(OffPath,"off");}
            }catch(IOException){}catch(UnauthorizedAccessException){}
        };
        menu.Items.Add(toggle);
        menu.Items.Add(pause);
        menu.Items.Add("How to use",null,delegate{Help();});
        menu.Items.Add("Exit",null,delegate{ExitThread();});
        tray.Icon=Logo();tray.Text="ShiftTile";tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{Help();};tray.Visible=true;
        tray.ShowBalloonTip(4500,"ShiftTile is running","Hold Shift while moving a window. Drop in a highlighted zone or directly on a layout thumbnail.",ToolTipIcon.Info);
        Application.Run(this);
        UnhookWinEvent(hook);Cancel();tray.Visible=false;tray.Icon.Dispose();tray.Dispose();menu.Dispose();
    }
    static void Help(){
        MessageBox.Show("Drag a window by its title bar and hold Shift.\n\nMove over a layout thumbnail to change the grid. Release the mouse over a thumbnail section or anywhere in the highlighted zone. Keep Shift held until you drop.\n\nAfter snapping, select another open window for the adjacent zone. Click the background or press Esc to leave it alone.\n\nRelease Shift first to move normally. Press Esc to cancel the drag. Right-click the tray icon to pause or exit.","ShiftTile");
    }
    void Test(){
        int count=0;
        callback=Event;hook=SetWinEventHook(10,11,None,callback,0,0,2);
        if(hook==None)throw new Exception("Hook failed");
        using(Form f=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Opacity=.01}){
            f.Show();
            foreach(Screen screen in Screen.AllScreens){
                Rectangle a=screen.WorkingArea;
                Console.WriteLine(a);
                Preview(new Point(a.Left+10,a.Top+10));
                for(int i=0;i<layouts.Length;i++){
                    long sum=0;
                    for(int j=0;j<layouts[i].Length/4;j++){
                        Rectangle t=Zone(bar.Tile(i),i,j);
                        Preview(new Point(bar.Left+t.Left+t.Width/2,bar.Top+t.Top+t.Height/2));
                        Rectangle dest=Zone(a,i,j);
                        if(layout!=i||chosen!=j||target!=dest)throw new Exception("Picker failed");
                        sum+=dest.Width*dest.Height;
                        Snap(f.Handle,dest,false);Application.DoEvents();Snap(f.Handle,dest,false);
                        Rect frame;DwmGetWindowAttribute(f.Handle,9,out frame,16);
                        if(frame.Box!=dest)Console.WriteLine("Mismatch "+dest+" "+frame.Box);
                        count++;
                    }
                    if(sum!=a.Width*a.Height)throw new Exception("Area");
                }
                Hide();
            }
        }
        UnhookWinEvent(hook);Console.WriteLine(count+" placements");
    }
    [STAThread] static void Main(string[] args){
        SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();
        if(args.Length>0&&args[0]=="test"){new ShiftTile().Test();return;}
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\ShiftTile_EC181",out first)){
            if(first)new ShiftTile().Run();else MessageBox.Show("ShiftTile is already running. Right-click its icon in the system tray for options.","ShiftTile");
        }
    }
}



