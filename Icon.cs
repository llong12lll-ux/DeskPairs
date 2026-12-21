using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;

class MakeIcon {
 static GraphicsPath Round(float x,float y,float w,float h,float r){
   float d=2*r;var path=new GraphicsPath();
   path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();return path;
 }
 static byte[] Draw(int size){
  using(var img=new Bitmap(size,size))using(var g=Graphics.FromImage(img)){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.ScaleTransform(size/256f,size/256f);
   using(var plate=Round(9,9,238,238,53))
   using(var gradient=new LinearGradientBrush(new Point(15,9),new Point(205,254),Color.FromArgb(40,146,235),Color.FromArgb(38,59,171)))
    g.FillPath(gradient,plate);
   using(var line=new Pen(Color.FromArgb(128,240,242),16)){
     line.LineJoin=LineJoin.Round;
     g.DrawLines(line,new[]{new Point(83,79),new Point(177,79),new Point(177,177)});
   }
   using(var a=Round(44,44,72,72,16))
   using(var b=Round(141,141,72,72,16))
   using(var c=Round(45,142,68,68,16))
   using(var yellow=new SolidBrush(Color.FromArgb(255,197,78))) {
    g.FillPath(Brushes.White,a);g.FillPath(Brushes.White,b);g.FillPath(yellow,c);
   }
   using(var s=new MemoryStream()){img.Save(s,ImageFormat.Png);return s.ToArray();}
  }
 }
 static void Main(){
  int[] sizes={16,20,24,32,40,48,64,96,128,256};
  using(var writer=new BinaryWriter(File.Create("desk.ico"))){
   writer.Write((short)0);writer.Write((short)1);writer.Write((short)sizes.Length);
   int offset=6+16*sizes.Length;
   var blocks=new List<byte[]>();
   foreach(int n in sizes){
    byte[] bytes=Draw(n);blocks.Add(bytes);
    writer.Write((byte)n);writer.Write((byte)n);writer.Write((short)0);
    writer.Write((short)1);writer.Write((short)32);writer.Write(bytes.Length);writer.Write(offset);
    offset+=bytes.Length;
   }
   foreach(var block in blocks)writer.Write(block);
  }
 }
}
