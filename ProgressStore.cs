using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace DeskPairs {
    // Save only positions and opaque IDs. A loaded game can only open entries
    // found by the current desktop enumeration, never a path from the save.
    internal static class ProgressStore {
        const int Legacy=0x31535044, Format=0x32535044;
        public static string DefaultPath {
            get {
                string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return String.IsNullOrEmpty(local)?null:Path.Combine(local,"DeskPairs","game.dat");
            }
        }
        static byte[] Key(Entry e) {
            string name=e.Path==null?"shell:"+e.Name:"file:"+e.Path.ToUpperInvariant();
            using(var hash=SHA256.Create()) return hash.ComputeHash(Encoding.UTF8.GetBytes(name));
        }
        static void PointTo(BinaryWriter w,Point p) {w.Write(p.X);w.Write(p.Y);}
        static Point ReadPoint(BinaryReader r) {return new Point(r.ReadInt32(),r.ReadInt32());}

        public static bool Save(string file,Board board,List<Entry> picked,Point selected) {
            if(String.IsNullOrEmpty(file))return false;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string temp=file+".tmp";
                using(var writer=new BinaryWriter(new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))) {
                    writer.Write(Format);
                    writer.Write(board.Left/2);
                    writer.Write((int)board.DifficultyLevel);
                    PointTo(writer,selected);
                    var first=new Dictionary<int,Point>();
                    for(int x=1;x<=board.Width;x++)for(int y=1;y<=board.Height;y++) {
                        var p=new Point(x,y);
                        int id=board[p];
                        if(id==0)continue;
                        Point a;
                        if(!first.TryGetValue(id,out a)){first[id]=p;continue;}
                        writer.Write(Key(picked[id-1]));
                        PointTo(writer,a);PointTo(writer,p);
                        first.Remove(id);
                    }
                    if(first.Count!=0)throw new InvalidDataException();
                }
                if(File.Exists(file))File.Replace(temp,file,null);
                else File.Move(temp,file);
                return true;
            } catch(Exception) {return false;}
        }

        public static bool Load(string file,Board board,List<Entry> available,List<Entry> picked,out Point selected) {
            selected=Point.Empty;
            if(String.IsNullOrEmpty(file) || !File.Exists(file))return false;
            try {
                using(var r=new BinaryReader(File.OpenRead(file))) {
                    int version=r.ReadInt32();
                    if(version!=Legacy && version!=Format)return false;
                    int count=r.ReadInt32();
                    int level=version==Legacy?(int)Level.Extreme:r.ReadInt32();
                    if(level<0 || level>(int)Level.Extreme)return false;
                    if(count<=0 || count>100000 || r.BaseStream.Length!=(version==Legacy?16L:20L)+48L*count)return false;
                    Point focus=ReadPoint(r);
                    var lookup=new Dictionary<string,Entry>();
                    foreach(var item in available)lookup[Convert.ToBase64String(Key(item))]=item;
                    var used=new HashSet<Point>();
                    var known=new HashSet<string>();
                    var saved=new List<Entry>();
                    var positions=new List<Point>();
                    for(int i=0;i<count;i++) {
                        string id=Convert.ToBase64String(r.ReadBytes(32));
                        Point a=ReadPoint(r),b=ReadPoint(r);
                        if(a.X<1||a.Y<1||b.X<1||b.Y<1||!used.Add(a)||!used.Add(b)||!known.Add(id))return false;
                        Entry current;
                        if(!lookup.TryGetValue(id,out current))continue;
                        saved.Add(current);positions.Add(a);positions.Add(b);
                    }
                    if(saved.Count==0 || positions.Count>board.Width*board.Height)return false;
                    int[,] data=new int[board.Width,board.Height];
                    var spill=new List<int>();
                    for(int i=0;i<positions.Count;i++) {
                        Point p=positions[i];
                        if(board.Inside(p)) data[p.X-1,p.Y-1]=1+i/2;
                        else spill.Add(i);
                    }
                    // Only move tiles that no longer fit after a display change.
                    int next=0;
                    foreach(int i in spill) {
                        while(data[next/board.Height,next%board.Height]!=0)next++;
                        int x=next/board.Height,y=next%board.Height;
                        data[x,y]=1+i/2;
                        if(positions[i]==focus)focus=new Point(x+1,y+1);
                    }
                    board.Restore(data);
                    board.DifficultyLevel=(Level)level;
                    picked.Clear(); picked.AddRange(saved);
                    selected=board[focus]>0?focus:Point.Empty;
                    return true;
                }
            } catch(Exception) {return false;}
        }
    }
}
