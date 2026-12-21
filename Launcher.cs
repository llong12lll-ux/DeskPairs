using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;

namespace DeskPairs {
    sealed class Launcher : Form {
        internal Level? Choice {get;private set;}
        readonly Desktop desk;
        readonly bool resume;
        readonly Font heading,body,small,strong;
        readonly Bitmap logo;
        readonly Button[] options=new Button[5];
        readonly Color ink=Color.FromArgb(28,39,59);
        readonly Color muted=Color.FromArgb(100,113,137);
        readonly Color blue=Color.FromArgb(39,91,205);
        readonly Color[] bars={Color.FromArgb(14,151,113),Color.FromArgb(48,111,213),Color.FromArgb(211,131,18),Color.FromArgb(208,69,79)};
        int P(int n){return desk.Px(n);}
        Rectangle Box(int x,int y,int w,int h){return new Rectangle(P(x),P(y),P(w),P(h));}
        public Launcher(Desktop d,string file) {
            desk=d;
            var b=Game.CreateBoard(d,new Random());
            Point focus;
            resume=ProgressStore.Load(file,b,d.Items,new List<Entry>(),out focus);
            int available=Math.Min(d.Items.Count,b.Width*b.Height/2);
            Text="桌面整理大师";
            FormBorderStyle=FormBorderStyle.None;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;
            ClientSize=new Size(P(338),P(374));
            ShowInTaskbar=false;
            BackColor=Color.White;
            DoubleBuffered=true;
            heading=new Font(d.Label.FontFamily,P(16),FontStyle.Bold,GraphicsUnit.Pixel);
            body=new Font(d.Label.FontFamily,P(14),FontStyle.Regular,GraphicsUnit.Pixel);
            strong=new Font(d.Label.FontFamily,P(14),FontStyle.Bold,GraphicsUnit.Pixel);
            small=new Font(d.Label.FontFamily,P(12),FontStyle.Regular,GraphicsUnit.Pixel);
            using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)) if(icon!=null)logo=icon.ToBitmap();
            string status=resume?Difficulty.Names[(int)b.DifficultyLevel]+"   ·   剩余 "+b.Left/2+" 对":"暂无未完成的对局";
            options[0]=MakeButton(-1,"继续工作",status,Box(18,58,302,60));
            options[0].Enabled=resume;
            for(int i=0;i<4;i++){
                options[i+1]=MakeButton(i,Difficulty.Names[i],Difficulty.Pairs((Level)i,available)+" 对",Box(18,160+i*50,302,44));
            }
            var close=MakeButton(4,"关闭","",Box(292,10,34,34));
            CancelButton=close;
            ActiveControl=options[resume?0:1];
        }
        protected override CreateParams CreateParams {
            get {var p=base.CreateParams;p.ClassStyle|=0x20000;p.ExStyle|=0x80;return p;}
        }
        protected override void WndProc(ref Message msg) {
            base.WndProc(ref msg);
            if(msg.Msg==0x84 && msg.Result==(IntPtr)1) {
                Point m=PointToClient(Cursor.Position);
                if(m.Y<P(52) && m.X<P(288))msg.Result=(IntPtr)2;
            }
        }
        static GraphicsPath Curve(Rectangle rect,int radius) {
            int r=radius*2;
            var path=new GraphicsPath();
            path.AddArc(rect.Left,rect.Top,r,r,180,90);
            path.AddArc(rect.Right-r,rect.Top,r,r,270,90);
            path.AddArc(rect.Right-r,rect.Bottom-r,r,r,0,90);
            path.AddArc(rect.Left,rect.Bottom-r,r,r,90,90);
            path.CloseFigure();return path;
        }
        void Write(Graphics g,string text,Font f,Color color,Rectangle r,bool right=false) {
            TextRenderer.DrawText(g,text,f,r,color,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|(right?TextFormatFlags.Right:TextFormatFlags.Left));
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);var g=e.Graphics;
            using(var p=new Pen(Color.FromArgb(202,210,222)))g.DrawRectangle(p,0,0,Width-1,Height-1);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            if(logo!=null)g.DrawImage(logo,Box(17,14,27,27));
            Write(g,Text,heading,ink,Box(52,8,230,38));
            Write(g,"新对局",small,muted,Box(20,124,74,32));
            Write(g,resume?"选择难度将替换当前进度":"选择难度开始",small,muted,Box(90,124,228,32),true);
        }
        Button MakeButton(int index,string label,string detail,Rectangle bounds) {
            var button=new ChoiceButton();
            button.Bounds=bounds;button.TabIndex=index+1;
            button.Cursor=Cursors.Hand;button.AccessibleName=label+" "+detail;
            button.Draw=delegate(Graphics g,bool hover,bool down,bool focus) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if(index==4) {
                    if(hover)using(var brush=new SolidBrush(Color.FromArgb(240,243,248)))g.FillEllipse(brush,Box(2,2,30,30));
                    using(var pen=new Pen(focus?blue:muted,1.4f*desk.Scale)){
                        g.DrawLine(pen,P(12),P(12),P(22),P(22));
                        g.DrawLine(pen,P(12),P(22),P(22),P(12));
                    }
                    return;
                }
                bool primary=index<0;
                var r=new Rectangle(1,1,button.Width-3,button.Height-3);
                Color bg=primary?(resume?(down?Color.FromArgb(27,62,157):hover?Color.FromArgb(30,77,182):blue):Color.FromArgb(241,244,248))
                    :down?Color.FromArgb(222,234,255):hover?Color.FromArgb(242,247,255):Color.White;
                using(var curve=Curve(r,P(8)))
                using(var fill=new SolidBrush(bg))
                using(var edge=new Pen(focus||hover?blue:Color.FromArgb(221,227,236),desk.Scale)){
                    g.FillPath(fill,curve);if(!primary)g.DrawPath(edge,curve);
                }
                int cy=button.Height/2;
                Color arrow=primary&&resume?Color.White:muted;
                if(primary){
                    using(var fill=new SolidBrush(arrow))g.FillPolygon(fill,new[]{new Point(P(17),cy-P(7)),new Point(P(17),cy+P(7)),new Point(P(28),cy)});
                    Write(g,label,strong,arrow,Box(40,0,78,60));
                    Write(g,detail,small,resume?Color.FromArgb(221,235,255):muted,Box(116,0,146,60),true);
                } else {
                    for(int j=0;j<4;j++) {
                        int height=5+j*4;
                        using(var brush=new SolidBrush(j<=index?bars[index]:Color.FromArgb(222,228,236)))
                            g.FillRectangle(brush,P(16+j*5),cy+P(8)-P(height),P(3),P(height));
                    }
                    Write(g,label,body,ink,Box(48,0,132,44));
                    Write(g,detail,small,muted,Box(166,0,96,44),true);
                }
                using(var pen=new Pen(arrow,1.5f*desk.Scale)){
                    pen.LineJoin=LineJoin.Round;
                    g.DrawLines(pen,new[]{new Point(P(279),cy-P(4)),new Point(P(283),cy),new Point(P(279),cy+P(4))});
                }
            };
            button.Click+=delegate{
                if(index==4){DialogResult=DialogResult.Cancel;return;}
                Choice=index<0?(Level?)null:(Level)index;
                DialogResult=DialogResult.OK;
            };
            Controls.Add(button);
            return button;
        }
        sealed class ChoiceButton : Button {
            public Action<Graphics,bool,bool,bool> Draw;
            bool inside,pressed;
            public ChoiceButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Color.White;DoubleBuffered=true;}
            protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);inside=true;Invalidate();}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);inside=false;Invalidate();}
            protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=e.Button==MouseButtons.Left;Invalidate();}
            protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
            protected override void OnPaint(PaintEventArgs e){
                e.Graphics.Clear(Color.White);
                if(Draw!=null)Draw(e.Graphics,inside&&Enabled,pressed&&Enabled,Focused&&ShowFocusCues);
            }
        }
        protected override void Dispose(bool disposing) {
            if(disposing){heading.Dispose();strong.Dispose();body.Dispose();small.Dispose();if(logo!=null)logo.Dispose();}
            base.Dispose(disposing);
        }
#if TEST
        internal Button Option(int i){return options[i];}
#endif
    }
}
