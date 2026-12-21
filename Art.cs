using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DeskPairs {
    internal static class Art {
        const string Pref=@"HKEY_CURRENT_USER\Control Panel\Desktop";
        static string Setting(string key) {return Convert.ToString(Registry.GetValue(Pref,key,""));}
        public static Bitmap Background(Screen screen) {
            var work=screen.WorkingArea; var bounds=screen.Bounds;
            var result=new Bitmap(work.Width,work.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(result)) {
                g.Clear(SystemColors.Desktop);
                string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper");
                string original=Setting("WallPaper");
                string style=Setting("WallpaperStyle");
                if(String.IsNullOrWhiteSpace(original)) return result;
                foreach(string path in new[]{cache,original}) {
                    try {
                        if(!File.Exists(path)) continue;
                        using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                        using(var img=Image.FromStream(file)) {
                            g.TranslateTransform(bounds.Left-work.Left,bounds.Top-work.Top);
                            if(Setting("TileWallpaper")=="1") {
                                using(var b=new TextureBrush(img)) g.FillRectangle(b,0,0,bounds.Width,bounds.Height);
                            } else {
                                int w=img.Width,h=img.Height;
                                if(style=="2"){ w=bounds.Width; h=bounds.Height; }
                                else if(style=="10" || style=="6" || style=="22") {
                                    double x=(double)bounds.Width/w,y=(double)bounds.Height/h;
                                    double ratio=style=="6"?Math.Min(x,y):Math.Max(x,y);
                                    w=(int)Math.Round(ratio*w); h=(int)Math.Round(ratio*h);
                                }
                                var rect=new Rectangle((bounds.Width-w)/2,(bounds.Height-h)/2,w,h);
                                // DrawImageUnscaled uses physical dimensions (image DPI vs. display DPI).
                                // Explicit pixel rectangles preserve the full-screen layout at any Windows scale.
                                if(img.Width==w && img.Height==h) {
                                    g.DrawImage(img,rect,0,0,img.Width,img.Height,GraphicsUnit.Pixel);
                                } else using(var attrs=new ImageAttributes()) {
                                    attrs.SetWrapMode(WrapMode.TileFlipXY);
                                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                                    g.DrawImage(img,rect,0,0,img.Width,img.Height,GraphicsUnit.Pixel,attrs);
                                }
                            }
                        }
                        break;
                    } catch(Exception) {g.ResetTransform();}
                }
            }
            return result;
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Stock {
            public int size;
            public IntPtr icon;
            public int index,iIcon;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
        }
        [DllImport("shell32.dll")] static extern int SHGetStockIconInfo(int id,uint flags,ref Stock info);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        public static Bitmap Badge(int id,int size) {
            var s=new Stock{size=Marshal.SizeOf(typeof(Stock))};
            if(SHGetStockIconInfo(id,0x100,ref s)!=0 || s.icon==IntPtr.Zero) return null;
            try {
                using(var icon=Icon.FromHandle(s.icon))
                using(var src=icon.ToBitmap()) {
                    Bitmap b=new Bitmap(size,size,PixelFormat.Format32bppPArgb);
                    using(var g=Graphics.FromImage(b)) {
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        int maxX=0,minY=src.Height-1;
                        if(id==29)for(int j=0;j<src.Height;j++)for(int i=0;i<src.Width;i++)
                            if(src.GetPixel(i,j).A>0){maxX=Math.Max(maxX,i);minY=Math.Min(minY,j);}
                        var part=id==29?new Rectangle(0,minY,maxX+1,src.Height-minY):new Rectangle(0,0,src.Width,src.Height);
                        g.DrawImage(src,new Rectangle(0,0,size,size),part,GraphicsUnit.Pixel);
                    }
                    return b;
                }
            } finally { DestroyIcon(s.icon); }
        }

        public static int IconTop(Desktop desk) {
            return Math.Max(1,Math.Min((desk.StepY-desk.Icon)/8,(int)(5*desk.Scale)));
        }
        static void Blit(Graphics g,Bitmap image,int x,int y) {
            var dest=new Rectangle(x,y,image.Width,image.Height);
            g.DrawImage(image,dest,0,0,image.Width,image.Height,GraphicsUnit.Pixel);
        }
        public static Bitmap Tile(Desktop desk,Entry item,Bitmap arrow,Bitmap shield) {
            desk.Load(item);
            int w=desk.StepX,h=desk.StepY,sz=desk.Icon;
            var tile=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(tile)) {
                int left=(w-sz)/2,top=IconTop(desk);
                var icon=item.Image;
                int x=(w-icon.Width)/2,y=top+(sz-icon.Height)/2;
                Blit(g,icon,x,y);
                if(item.Link && arrow!=null)Blit(g,arrow,left,top+sz-arrow.Height);
                if(item.Elevated && shield!=null)Blit(g,shield,left+sz-shield.Width,top+sz-shield.Height);
                int ty=top+sz+desk.Px(2);
                float lh=desk.Label.GetHeight(g);
                float room=Math.Min(h-ty,lh*2+2);
                if(room>0) {
                    using(var sf=new StringFormat(StringFormat.GenericTypographic))
                    using(var shadow=new SolidBrush(Color.FromArgb(96,0,0,0))) {
                        sf.Alignment=StringAlignment.Center;
                        sf.Trimming=StringTrimming.EllipsisCharacter;
                        sf.FormatFlags=StringFormatFlags.LineLimit;
                        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                        var rect=new RectangleF(1,ty,w-2,room);
                        for(int dx=-1;dx<=1;dx++)for(int dy=0;dy<=2;dy++) {
                            var r=rect; r.Offset(dx,dy);
                            g.DrawString(item.Name,desk.Label,shadow,r,sf);
                        }
                        g.DrawString(item.Name,desk.Label,Brushes.White,rect,sf);
                    }
                }
            }
            return tile;
        }
    }
}
