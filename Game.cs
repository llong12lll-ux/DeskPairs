using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DeskPairs {
    internal sealed class Game : Form {
        readonly Desktop desktop;
        readonly string saveFile;
        readonly Random rng=new Random();
        readonly Bitmap backdrop,arrow,shield;
        readonly List<Entry> picked=new List<Entry>();
        readonly Dictionary<Entry,Bitmap> tiles=new Dictionary<Entry,Bitmap>();
        readonly Timer timer=new Timer{Interval=150};
        readonly Rectangle exitRect,exitZone,hintRect;
        readonly Font hintFont,exitFont;
        Board board;
        Point selection,hover,lastRight,rightPos;
        Point[] path;
        long spaceAt=-10000,rightAt=-10000;
        readonly Stopwatch clock=Stopwatch.StartNew();
        bool showExit,overExit;
        bool keepLayer;

        const int WM_WINDOWPOSCHANGING=0x0046;
        const uint SWP_NOSIZE=1, SWP_NOMOVE=2, SWP_NOZORDER=4, SWP_SHOWWINDOW=0x40, SWP_HIDEWINDOW=0x80;
        [StructLayout(LayoutKind.Sequential)]
        struct WindowPos {
            public IntPtr hwnd,insertAfter;
            public int x,y,cx,cy;
            public uint flags;
        }

        internal static Board CreateBoard(Desktop d,Random random) {
            var size=Screen.PrimaryScreen.WorkingArea.Size;
            int rows=size.Height/d.StepY-2,cols=size.Width/d.StepX-2;
            if(rows<1 || cols<1 || rows*cols<2) throw new InvalidOperationException("桌面可用区域太小，请先调小桌面图标。");
            return new Board(cols,rows,random);
        }
        public Game(Desktop d,string file=null,Level? start=null) {
            desktop=d;
            saveFile=file;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false; ShowIcon=false;
            MinimizeBox=false; MaximizeBox=false;
            Text="桌面整理大师";
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
            var scr=Screen.PrimaryScreen;
            Bounds=scr.WorkingArea;
            var size=ClientSize;
            board=CreateBoard(d,rng);
            backdrop=Art.Background(scr);
            arrow=Art.Badge(29,Math.Max(12,d.Icon/4));
            shield=Art.Badge(77,Math.Max(16,d.Icon/3));
            exitRect=new Rectangle(d.Px(5),size.Height-d.Px(34),d.Px(30),d.Px(30));
            exitZone=new Rectangle(0,size.Height-d.Px(60),d.Px(64),d.Px(60));
            int hw=d.Px(180),hh=d.Px(32);
            hintRect=new Rectangle(size.Width-hw-d.Px(40),size.Height-hh-d.Px(9),hw,hh);
            hintFont=new Font(d.Label.FontFamily,d.Px(12),GraphicsUnit.Pixel);
            exitFont=new Font("Segoe UI",d.Px(20),GraphicsUnit.Pixel);
            timer.Tick+=delegate{Finish();};
            if(start.HasValue) {
                board.DifficultyLevel=start.Value;
                StartRound();
            } else if(ProgressStore.Load(saveFile,board,desktop.Items,picked,out selection)) {
                foreach(var item in picked) tiles[item]=Art.Tile(desktop,item,arrow,shield);
            } else StartRound();
        }
        void SaveProgress() {
            ProgressStore.Save(saveFile,board,picked,selection);
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            base.OnFormClosing(e);
            if(e.Cancel)return;
            Hide();
            if(path!=null) Finish();
            else SaveProgress();
        }
        protected override CreateParams CreateParams {
            get {var p=base.CreateParams; p.ExStyle|=0x80; return p;}
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            keepLayer=true;
        }
        protected override void WndProc(ref Message m) {
            // Keep normal mouse activation and keyboard focus, but don't raise
            // the desktop-sized board over apps opened above it after launch.
            if(keepLayer && m.Msg==WM_WINDOWPOSCHANGING && m.LParam!=IntPtr.Zero) {
                var pos=(WindowPos)Marshal.PtrToStructure(m.LParam,typeof(WindowPos));
                const uint stationary=SWP_NOSIZE|SWP_NOMOVE;
                const uint mask=stationary|SWP_NOZORDER|SWP_SHOWWINDOW|SWP_HIDEWINDOW;
                if((pos.flags&mask)==stationary) {
                    pos.flags|=SWP_NOZORDER;
                    Marshal.StructureToPtr(pos,m.LParam,false);
                }
            }
            base.WndProc(ref m);
        }
        void StartRound() {
            var all=new List<Entry>(desktop.Items);
            Board.Shuffle(all,rng);
            picked.Clear();
            int count=Difficulty.Pairs(board.DifficultyLevel,Math.Min(all.Count,board.Width*board.Height/2));
            for(int i=0;i<count;i++) {
                var item=all[i];
                if(!tiles.ContainsKey(item)) tiles.Add(item,Art.Tile(desktop,item,arrow,shield));
                picked.Add(item);
            }
            board.Deal(count);
            ResetInput();
            SaveProgress();
            Invalidate();
        }
        void ResetInput() {
            timer.Stop(); path=null;
            selection=hover=lastRight=Point.Empty;
            spaceAt=rightAt=-10000;
        }
        Point Hit(Point mouse) {
            if(mouse.X<0 || mouse.Y<0) return Point.Empty;
            var p=new Point(mouse.X/desktop.StepX,mouse.Y/desktop.StepY);
            return board[p]>0?p:Point.Empty;
        }
        Rectangle Cell(Point p) {
            return new Rectangle(p.X*desktop.StepX,p.Y*desktop.StepY,desktop.StepX,desktop.StepY);
        }
        Point Center(Point p) {
            var r=Cell(p);
            return new Point(r.X+r.Width/2,r.Y+Art.IconTop(desktop)+desktop.Icon/2);
        }
        void RefreshCell(Point p) {if(p!=Point.Empty) Invalidate(Cell(p));}
        void SelectCell(Point p) {
            var was=selection; selection=p;
            RefreshCell(was); RefreshCell(p);
        }
        void LeftClick(Point mouse) {
            if(exitRect.Contains(mouse)) {Close();return;}
            if(path!=null) Finish();
            var p=Hit(mouse);
            if(p==Point.Empty || p==selection){SelectCell(Point.Empty);return;}
            var line=board.Match(selection,p);
            if(line==null){SelectCell(p);return;}
            path=line; timer.Start(); Invalidate(LineArea());
        }
        Rectangle LineArea() {
            Rectangle rect=Cell(path[0]);
            foreach(var p in path) rect=Rectangle.Union(rect,Cell(p));
            return rect;
        }
        void Finish() {
            timer.Stop();
            if(path==null)return;
            Invalidate(LineArea());
            board.Remove(path[0],path[path.Length-1]);
            selection=Point.Empty; path=null;
            if(board[hover]==0)hover=Point.Empty;
            SaveProgress();
            if(board.State!=Phase.Playing) Invalidate(hintRect);
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            bool near=exitZone.Contains(e.Location),over=exitRect.Contains(e.Location);
            if(near!=showExit || over!=overExit) {
                showExit=near; overExit=over; Invalidate(exitRect);
            }
            var p=Hit(e.Location);
            if(p!=hover) {RefreshCell(hover);hover=p;RefreshCell(p);}
        }
        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);
            RefreshCell(hover); hover=Point.Empty;
            if(showExit) {showExit=overExit=false;Invalidate(exitRect);}
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            spaceAt=-10000;
            if(e.Button==MouseButtons.Left) {
                rightAt=-10000; LeftClick(e.Location);
            }
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);
            if(e.Button!=MouseButtons.Right)return;
            var p=Hit(e.Location);
            long now=clock.ElapsedMilliseconds;
            var size=SystemInformation.DoubleClickSize;
            if(p!=Point.Empty && p==lastRight && now-rightAt<=SystemInformation.DoubleClickTime &&
                Math.Abs(e.X-rightPos.X)<=size.Width/2 && Math.Abs(e.Y-rightPos.Y)<=size.Height/2) {
                rightAt=-10000; lastRight=Point.Empty;
                var item=picked[board[p]-1];
                try { Launch(item); } catch(Exception) {}
            } else {
                lastRight=p; rightAt=now; rightPos=e.Location;
            }
        }
        void Launch(Entry item) {
#if TEST
            if(TestLaunch!=null){TestLaunch(item);return;}
#endif
            item.Open(Handle);
        }
        protected override void OnDeactivate(EventArgs e) {
            spaceAt=rightAt=-10000;
            base.OnDeactivate(e);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Space || key==Keys.Enter) {
                if((msg.LParam.ToInt64() & (1L<<30))==0) HandleKey(key);
                return true;
            }
            spaceAt=-10000;
            return base.ProcessCmdKey(ref msg,key);
        }
        void HandleKey(Keys key) {
            if(key==Keys.Space) {
                long now=clock.ElapsedMilliseconds;
                if(now-spaceAt<=400) {Close();return;}
                spaceAt=now;
            } else if(key==Keys.Enter) {
                spaceAt=-10000;
                if(path!=null)return;
                if(board.State==Phase.Cleared) StartRound();
                else if(board.State==Phase.Stuck) {board.Reshuffle(); ResetInput(); SaveProgress(); Invalidate();}
            }
        }

        protected override void OnPaint(PaintEventArgs ev) {
            var g=ev.Graphics;
            var clip=Rectangle.Intersect(ev.ClipRectangle,ClientRectangle);
            if(clip.IsEmpty)return;
            g.DrawImage(backdrop,clip,clip,GraphicsUnit.Pixel);
            for(int x=Math.Max(1,clip.Left/desktop.StepX);x<=Math.Min(board.Width,clip.Right/desktop.StepX);x++)
            for(int y=Math.Max(1,clip.Top/desktop.StepY);y<=Math.Min(board.Height,clip.Bottom/desktop.StepY);y++) {
                var p=new Point(x,y); int id=board[p];
                if(id==0)continue;
                var r=Cell(p);
                bool selected=selection==p || (path!=null && path[path.Length-1]==p);
                if(p==hover || selected) {
                    var box=Rectangle.Inflate(r,-1,-1);
                    box.Height-=desktop.Px(4);
                    using(var fill=new SolidBrush(selected?Color.FromArgb(74,171,213,255):Color.FromArgb(38,225,240,255)))
                    using(var edge=new Pen(Color.FromArgb(selected?115:68,226,241,255))) {
                        g.FillRectangle(fill,box); g.DrawRectangle(edge,box);
                    }
                }
                g.DrawImage(tiles[picked[id-1]],r,0,0,r.Width,r.Height,GraphicsUnit.Pixel);
            }
            if(path!=null) {
                Point[] line=Array.ConvertAll(path,Center);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var pen=new Pen(Color.FromArgb(172,190,229,255),Math.Max(1.5f,desktop.Scale*1.5f))) {
                    pen.LineJoin=LineJoin.Round; pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawLines(pen,line);
                }
            }
            if(board.State!=Phase.Playing && clip.IntersectsWith(hintRect))
                Caption(g,board.State==Phase.Stuck?"↵  重新排列":"↵  下一局",hintFont,hintRect,158);
            if(showExit && clip.IntersectsWith(exitRect)) Caption(g,"×",exitFont,exitRect,overExit?240:145);
        }
        static void Caption(Graphics g,string text,Font font,Rectangle rect,int alpha) {
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            using(var b=new SolidBrush(Color.FromArgb(alpha,Color.White)))
            using(var shade=new SolidBrush(Color.FromArgb(110,Color.Black))) {
                var shadow=rect; shadow.Offset(1,1);
                g.DrawString(text,font,shade,shadow,sf); g.DrawString(text,font,b,rect,sf);
            }
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {
                timer.Dispose(); foreach(var tile in tiles.Values) tile.Dispose();
                if(arrow!=null)arrow.Dispose(); if(shield!=null)shield.Dispose();
                if(backdrop!=null)backdrop.Dispose();
                if(exitFont!=null)exitFont.Dispose(); if(hintFont!=null)hintFont.Dispose();
            }
            base.Dispose(disposing);
        }
#if TEST
        public Action<Entry> TestLaunch { get; set; }
        public Board Grid {get{return board;}}
        public Entry At(Point cell){return board[cell]==0?null:picked[board[cell]-1];}
        public Point Pos(Point p){return Center(p);}
        public Point Selected {get{return selection;}}
        public void ClickAt(Point p,MouseButtons btn) {
            var e=new MouseEventArgs(btn,1,p.X,p.Y,0); OnMouseDown(e); OnMouseUp(e);
        }
        public void Key(Keys key,bool repeat) {
            var m=Message.Create(Handle,256,(IntPtr)key,(IntPtr)(repeat?1<<30:0));
            ProcessCmdKey(ref m,key);
        }
        public void SimulateLeave(){OnDeactivate(EventArgs.Empty);}
        public void Preview(string file,Rectangle rect,double scale) {
            using(var image=new Bitmap(ClientSize.Width,ClientSize.Height))
            using(var g=Graphics.FromImage(image)) {
                OnPaint(new PaintEventArgs(g,ClientRectangle));
                using(var res=new Bitmap((int)(rect.Width*scale),(int)(rect.Height*scale)))using(var dst=Graphics.FromImage(res)){
                    dst.InterpolationMode=InterpolationMode.HighQualityBicubic; dst.DrawImage(image,new Rectangle(Point.Empty,res.Size),rect,GraphicsUnit.Pixel);
                    res.Save(file+".png",System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }
#endif
    }
}
