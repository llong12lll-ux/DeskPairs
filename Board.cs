using System;
using System.Drawing;
using System.Collections.Generic;

namespace DeskPairs {
    enum Phase { Playing, Stuck, Cleared }
    enum Level { Easy, Normal, Hard, Extreme }
    static class Difficulty {
        public static readonly string[] Names={"简单","普通","困难","难难难"};
        public static int Pairs(Level level,int available) {
            if(available<=0)return 0;
            switch(level) {
                case Level.Easy: return Math.Min(10,(available+3)/4);
                case Level.Normal: return Math.Min(20,(available+1)/2);
                case Level.Hard: return Math.Min(35,(available*3+3)/4);
                default: return available;
            }
        }
        public static int Opening(Level level,int n) {
            switch(level) {
                case Level.Easy: return (n*6+9)/10;
                case Level.Normal: return (n*3+9)/10;
                case Level.Hard: return (n*15+99)/100;
                default: return Math.Min(3,n);
            }
        }
    }

    // Grid coordinates include one free lane on each side, (1,1) is the first tile.
    sealed class Board {
        readonly int[,] grid;
        readonly Random random;
        public readonly int Width,Height;
        public Level DifficultyLevel=Level.Extreme;
        public int Left { get; private set; }
        public Phase State { get; private set; }
        public int this[Point p] {
            get { return Inside(p)?grid[p.X,p.Y]:0; }
        }
        public bool Inside(Point p) { return p.X>=1 && p.Y>=1 && p.X<=Width && p.Y<=Height; }
        public Board(int columns,int rows,Random rng) {
            Width=columns; Height=rows; random=rng;
            grid=new int[columns+2,rows+2];
        }
        public static void Shuffle<T>(List<T> list,Random random) {
            for(int i=list.Count-1;i>0;--i) {
                int j=random.Next(i+1);
                T tmp=list[i]; list[i]=list[j]; list[j]=tmp;
            }
        }
        public void Deal(int types) {
            Array.Clear(grid,0,grid.Length);
            int pairs=Math.Min(Width*Height/2,types);
            var ids=new List<int>();
            for(int i=0;i<pairs;i++) ids.Add(i+1);
            var cells=new List<Point>();
            for(int k=0;k<pairs*2;k++) cells.Add(new Point(1+k/Height,1+k%Height));
            if(DifficultyLevel!=Level.Extreme) {
                Fill(ids,cells,Difficulty.Opening(DifficultyLevel,pairs));
                return;
            }
            // Shuffle freely for a new round. Avoid opening with a single forced
            // move on large boards, but allow a real stalemate later in the game.
            for(int attempt=0;attempt<16 && pairs>0;attempt++) {
                Shuffle(cells,random);
                for(int k=0;k<cells.Count;k++) grid[cells[k].X,cells[k].Y]=1+k/2;
                int playable=0;
                for(int k=0;k<cells.Count;k+=2) {
                    if(Route(cells[k],cells[k+1])!=null) playable++;
                    if(playable>=Math.Min(3,pairs)) {
                        Left=cells.Count; State=Phase.Playing; return;
                    }
                }
            }
            Fill(ids,cells);
        }
        public void Reshuffle() {
            if(State!=Phase.Stuck) return;
            var cells=new List<Point>();
            var ids=new List<int>();
            var seen=new HashSet<int>();
            for(int x=1;x<=Width;x++) for(int y=1;y<=Height;y++) {
                int id=grid[x,y]; if(id==0)continue;
                cells.Add(new Point(x,y));
                if(seen.Add(id)) ids.Add(id);
            }
            Fill(ids,cells);
        }
        void Fill(List<int> ids,List<Point> cells,int opening=0) {
            Shuffle(ids,random);
            Left=cells.Count;
            // Remove a random reachable pair from a temporary filled board per step.
            // Replaying these removals is a solution. Holes remain holes on reshuffle.
            foreach(var p in cells) grid[p.X,p.Y]=-1;
            var moves=new List<Point>();
            var candidates=new List<Point>();
            // Reserve disjoint moves on the still-full board. Prefer short
            // matches to help players recognise a clear starting point.
            if(opening>0) {
                var edges=new List<Point[]>();
                foreach(var a in cells) foreach(var b in cells) {
                    if(a.X>b.X || (a.X==b.X && a.Y>=b.Y))continue;
                    if(Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y)>4)continue;
                    if(Route(a,b)!=null)edges.Add(new[]{a,b});
                }
                Shuffle(edges,random);
                foreach(var edge in edges) {
                    if(!cells.Contains(edge[0]) || !cells.Contains(edge[1]))continue;
                    cells.Remove(edge[0]);cells.Remove(edge[1]);moves.AddRange(edge);
                    if(moves.Count==opening*2)break;
                }
                if(moves.Count<opening*2) {
                    // Snake down the first full column next to the partial
                    // column, starting at the partial column's bottom cell.
                    cells.AddRange(moves);moves.Clear();
                    int last=(cells.Count+Height-1)/Height;
                    cells.Sort((a,b)=>a.X!=b.X?b.X-a.X:((last-a.X)%2==0?b.Y-a.Y:a.Y-b.Y));
                    moves.AddRange(cells.GetRange(0,opening*2));cells.RemoveRange(0,opening*2);
                }
                foreach(var p in moves)grid[p.X,p.Y]=0;
            }
            while(cells.Count>0) {
                int i=random.Next(cells.Count);
                Point a=cells[i];
                candidates.Clear();
                foreach(var b in cells) if(b!=a && Route(a,b)!=null) candidates.Add(b);
                // With at least two occupied cells, a nearest neighbour in a shared
                // row or column is reachable; an isolated cell can use a free lane.
                if(candidates.Count==0) throw new InvalidOperationException("无法生成可解布局。");
                Point c=candidates[random.Next(candidates.Count)];
                if(DifficultyLevel==Level.Hard && opening>0) {
                    // Spread the remaining matching tiles out on harder boards.
                    for(int trial=0;trial<3;trial++) {
                        Point other=candidates[random.Next(candidates.Count)];
                        if(Math.Abs(other.X-a.X)+Math.Abs(other.Y-a.Y)>Math.Abs(c.X-a.X)+Math.Abs(c.Y-a.Y))c=other;
                    }
                }
                moves.Add(a); moves.Add(c);
                grid[a.X,a.Y]=grid[c.X,c.Y]=0;
                cells.Remove(a); cells.Remove(c);
            }
            for(int i=0;i<moves.Count;i++) grid[moves[i].X,moves[i].Y]=ids[i/2];
            State=Left==0?Phase.Cleared:Phase.Playing;
        }

        // Segment endpoints may be occupied, intermediate cells never may.
        bool Clear(Point a,Point b) {
            if(a.X==b.X) {
                for(int y=Math.Min(a.Y,b.Y)+1;y<Math.Max(a.Y,b.Y);++y)
                    if(grid[a.X,y]!=0) return false;
            } else if(a.Y==b.Y) {
                for(int x=Math.Min(a.X,b.X)+1;x<Math.Max(a.X,b.X);++x)
                    if(grid[x,a.Y]!=0) return false;
            } else return false;
            return true;
        }
        bool Corner(Point a,Point b,Point c) {
            return grid[c.X,c.Y]==0 && Clear(a,c) && Clear(c,b);
        }
        public Point[] Route(Point a,Point b) {
            if(a==b || this[a]==0 || this[b]==0) return null;
            if(Clear(a,b)) return new[]{a,b};
            if(a.X!=b.X && a.Y!=b.Y) {
                Point c=new Point(a.X,b.Y);
                if(Corner(a,b,c)) return new[]{a,c,b};
                c=new Point(b.X,a.Y);
                if(Corner(a,b,c)) return new[]{a,c,b};
            }
            int best=int.MaxValue;
            Point first=Point.Empty,second=Point.Empty;
            // Enumerate the middle segment of all H-V-H and V-H-V paths.
            for(int axis=0;axis<2;axis++) {
                bool horizontal=axis==0;
                int p=horizontal?a.X:a.Y, q=horizontal?b.X:b.Y;
                int span=Math.Abs(horizontal?a.Y-b.Y:a.X-b.X);
                if(span==0) continue;
                for(int sign=-1;sign<=1;sign+=2) {
                    for(int t=p+sign;t>=0 && t<=(horizontal?Width:Height)+1;t+=sign) {
                        Point u=horizontal?new Point(t,a.Y):new Point(a.X,t);
                        if(grid[u.X,u.Y]!=0) break;
                        Point v=horizontal?new Point(t,b.Y):new Point(b.X,t);
                        int length=Math.Abs(t-p)+span+Math.Abs(q-t);
                        if(length>=best || grid[v.X,v.Y]!=0 || !Clear(u,v) || !Clear(v,b)) continue;
                        first=u; second=v; best=length;
                        break;
                    }
                }
            }
            return best==int.MaxValue?null:new[]{a,first,second,b};
        }
        public Point[] Match(Point a,Point b) {
            return this[a]!=0 && this[a]==this[b]?Route(a,b):null;
        }
        public bool Remove(Point a,Point b) {
            if(Match(a,b)==null) return false;
            grid[a.X,a.Y]=grid[b.X,b.Y]=0; Left-=2;
            State=Left==0?Phase.Cleared:HasMove()?Phase.Playing:Phase.Stuck;
            return true;
        }
        bool HasMove() {
            var found=new Dictionary<int,Point>();
            for(int x=1;x<=Width;x++) for(int y=1;y<=Height;y++) {
                int id=grid[x,y]; if(id==0) continue;
                Point a,b=new Point(x,y);
                if(found.TryGetValue(id,out a) && Route(a,b)!=null) return true;
                found[id]=b;
            }
            return false;
        }
        internal void Restore(int[,] data) {
            Array.Clear(grid,0,grid.Length); Left=0;
            for(int x=1;x<=Width;x++)for(int y=1;y<=Height;y++) {
                grid[x,y]=data[x-1,y-1]; if(grid[x,y]!=0) Left++;
            }
            State=Left==0?Phase.Cleared:HasMove()?Phase.Playing:Phase.Stuck;
        }
    }
}
