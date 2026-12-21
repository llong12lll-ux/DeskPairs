using System;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using DeskPairs;
class Verify {
 static int passed=0;
 static void Check(bool ok,string name) { if(!ok)throw new Exception(name); ++passed; }
 static readonly Random rng=new Random(47);
 static readonly int[] dx={1,0,-1,0},dy={0,1,0,-1};
 // Independent breadth-first ray search with at most three segments.
 static int Steps(Board b,Point a,Point z) {
   var seen=new HashSet<Point>(); var q=new Queue<Point>();q.Enqueue(a);seen.Add(a);
   for(int segments=1;segments<=3;segments++) {
    int count=q.Count;
    while(count-->0){
      var v=q.Dequeue();
      for(int d=0;d<4;d++){
       int x=v.X,y=v.Y;
       while(true){
        x+=dx[d]; y+=dy[d];
        if(x<0||y<0||x>b.Width+1||y>b.Height+1)break;
        var p=new Point(x,y);
        if(p==z)return segments;
        if(b[p]!=0)break;
        if(seen.Add(p))q.Enqueue(p);
       }
      }
    }
   }
   return -1;
 }
 static void Paths() {
   var b=new Board(5,5,rng);int[] stats=new int[5];
   for(int round=0;round<1000;round++){
    var data=new int[5,5];var pos=new List<Point>();
    for(int x=0;x<5;x++)for(int y=0;y<5;y++)if(rng.Next(100)<55){data[x,y]=1;pos.Add(new Point(x+1,y+1));}
    b.Restore(data);
    for(int i=0;i<pos.Count;i++)for(int j=i+1;j<pos.Count;j++){
     var line=b.Match(pos[i],pos[j]);int steps=Steps(b,pos[i],pos[j]);stats[steps+1]++;
     Check(line==null?steps<0:line.Length-1==steps,"route vs BFS");
     if(line==null)continue;
     for(int k=1;k<line.Length;k++){
        int x=line[k-1].X,y=line[k-1].Y,vx=Math.Sign(line[k].X-x),vy=Math.Sign(line[k].Y-y);
        Check(vx*vy==0 && vx+vy!=0,"axis");
        do{x+=vx;y+=vy;Check(new Point(x,y)==pos[j]||b[new Point(x,y)]==0,"no obstacles");}while(x!=line[k].X||y!=line[k].Y);
     }
    }
   }
   Console.WriteLine("BFS blocked={0}, direct={1}, one bend={2}, two bends={3}",stats[0],stats[2],stats[3],stats[4]);
 }
 static List<Point> Move(Board b){
  var pairs=new Dictionary<int,Point>();
  for(int x=1;x<=b.Width;x++)for(int y=1;y<=b.Height;y++){
   Point p=new Point(x,y); int id=b[p];if(id==0)continue;
   Point q;
   if(pairs.TryGetValue(id,out q)&&b.Match(q,p)!=null)return new List<Point>{q,p};
   pairs[id]=p;
  }
  return null;
 }
 static string Code(Board b,bool occupancy) {
    string s="";
    for(int x=1;x<=b.Width;x++)for(int y=1;y<=b.Height;y++) {
      int id=b[new Point(x,y)]; s+=(occupancy?Math.Sign(id):id).ToString()+",";
    }
    return s;
 }
 static void Games() {
   int shuffled=0;
   for(int t=0;t<300;t++){
     int w=t%3==0?32:rng.Next(1,14),h=t%3==0?12:rng.Next(1,12);
     if(w*h<2)w=2;
     var b=new Board(w,h,rng);
     int n=t%3==0?51:rng.Next(1,150);
     b.Deal(n);
     Check(b.Left==2*Math.Min(n,w*h/2),"capacity");Check(Move(b)!=null,"open");
     int[] counts=new int[n+1];
     for(int x=1;x<=w;x++)for(int y=1;y<=h;y++){
       int id=b[new Point(x,y)];counts[id]++;
       Check((id!=0)==((x-1)*h+y<=b.Left),"order");
     }
     for(int i=1;i<=b.Left/2;i++)Check(counts[i]==2,"pair count");
     int sh=0;
     while(b.Left>0){
      if(b.State==Phase.Stuck){
       string before=Code(b,true);
       b.Reshuffle();Check(Code(b,true)==before,"preserved gaps");sh++;shuffled++;
       Check(sh<=1,"solvable shuffle");
      }
      var m=Move(b);Check(m!=null,"valid move");Check(b.Remove(m[0],m[1]),"remove");
     }
     Check(b.State==Phase.Cleared,"win");
   }
   Console.WriteLine("300 full games, manual reshuffles="+shuffled);
 }
 static void Pump(int ms){
   var clock=Stopwatch.StartNew();
   while(clock.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(5);}
 }
 static void IconEdges(Desktop desk) {
  int tested=0;
  foreach(var entry in desk.Items) {
   using(var tile=Art.Tile(desk,entry,null,null)) {
    var src=entry.Image;
    Check(src.PixelFormat!=System.Drawing.Imaging.PixelFormat.Format32bppPArgb,"shell bitmap alpha mode");
    if(src.PixelFormat!=System.Drawing.Imaging.PixelFormat.Format32bppArgb)continue;
    int ox=(desk.StepX-src.Width)/2,oy=Art.IconTop(desk)+(desk.Icon-src.Height)/2;
    for(int y=0;y<src.Height;y++)for(int x=0;x<src.Width;x++){
     Color a=src.GetPixel(x,y);
     if(a.A<64 || a.A>224)continue;
     Color b=tile.GetPixel(ox+x,oy+y);
     Check(a.A==b.A && Math.Abs(a.R-b.R)<=4 && Math.Abs(a.G-b.G)<=4 &&
           Math.Abs(a.B-b.B)<=4,"translucent edge color");
     tested++;
    }
   }
  }
  Console.WriteLine("Translucent icon pixels checked: "+tested);
 }
 static void UI() {
  var screen=Screen.PrimaryScreen;
  var wall=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper");
  if(File.Exists(wall)) {
    using(var original=new Bitmap(wall))using(var game=Art.Background(screen)){
     if(original.Size==screen.Bounds.Size){
      int x0=screen.WorkingArea.Left-screen.Bounds.Left,y0=screen.WorkingArea.Top-screen.Bounds.Top;
      for(int x=10;x<game.Width;x+=41)for(int y=10;y<game.Height;y+=31)
        Check(original.GetPixel(x+x0,y+y0).ToArgb()==game.GetPixel(x,y).ToArgb(),"native wallpaper pixels");
      Console.WriteLine("Wallpaper pixel alignment passed");
     }
    }
  }
  using(var desk=new Desktop()){
   Check(desk.Items.Count>0,"items");
   IconEdges(desk);
   using(var f=new Game(desk)){
    var handle=f.Handle;
    Check(!f.ShowInTaskbar&&!f.TopMost&&f.Bounds==Screen.PrimaryScreen.WorkingArea,"frame");
    var b=f.Grid;
    var m=Move(b);int initially=b.Left;
    Point a=f.Pos(m[0]),c=f.Pos(m[1]);
    f.ClickAt(a,MouseButtons.Left); Check(f.Selected==m[0],"select");
    f.ClickAt(a,MouseButtons.Left); Check(f.Selected==Point.Empty,"deselect");
    f.ClickAt(c,MouseButtons.Left); f.ClickAt(new Point(10,10),MouseButtons.Left);
    Check(f.Selected==Point.Empty,"blank");
    string snapshot=Code(b,false);
    f.Key(Keys.Enter,false);Check(snapshot==Code(b,false),"no enter midgame");
    int launches=0;
    f.TestLaunch=delegate(Entry item){launches++;Check(item.Image!=null,"open mapped item");};
    f.ClickAt(a,MouseButtons.Left);
    f.ClickAt(c,MouseButtons.Right);Check(launches==0,"single right");
    f.ClickAt(c,MouseButtons.Right);Check(launches==1,"double right");
    f.SimulateLeave();Check(snapshot==Code(b,false)&&f.Selected==m[0],"focus");
    f.ClickAt(c,MouseButtons.Left);Check(b.Left==initially,"animation");
    Pump(225);Check(b.Left==initially-2 && b[m[0]]==0 && b[m[1]]==0,"pair gone");
    int[,] data=new int[b.Width,b.Height];
    data[0,0]=1;data[1,1]=1;data[1,0]=2;data[0,1]=2;
    b.Restore(data);Check(b.State==Phase.Stuck,"forced deadlock");
    Pump(230);Check(b.State==Phase.Stuck,"manual only");f.Key(Keys.Enter,false);Check(b.State==Phase.Playing && b.Left==4,"manual reset");
    data[1,0]=data[0,1]=0;b.Restore(data);
    f.ClickAt(f.Pos(new Point(1,1)),MouseButtons.Left);f.ClickAt(f.Pos(new Point(2,2)),MouseButtons.Left);
    Pump(230);Check(b.State==Phase.Cleared,"clear");
    f.Key(Keys.Enter,false);Check(b.State==Phase.Playing&&b.Left==initially,"another round");
    f.Key(Keys.Space,false);f.Key(Keys.Space,true); Check(!f.IsDisposed,"no repeat");
    f.SimulateLeave();f.Key(Keys.Space,false);Check(!f.IsDisposed,"focus reset");
    Pump(450);f.Key(Keys.Space,false);Check(!f.IsDisposed,"timeout");f.Key(Keys.Space,false);
    Check(f.IsDisposed,"double space");
   }
   using(var f=new Game(desk)){
     var handle=f.Handle;
     f.ClickAt(new Point(desk.Px(12),f.Height-desk.Px(16)),MouseButtons.Left);Check(f.IsDisposed,"x");
   }
   Console.WriteLine("UI interactions passed; desktop items="+desk.Items.Count);
  }
 }
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint command);
 [DllImport("user32.dll")] static extern IntPtr SetActiveWindow(IntPtr window);
 static bool StaysAbove(Form cover, Game game, Rectangle original) {
  if(!cover.Visible || cover.WindowState!=FormWindowState.Normal || cover.Bounds!=original) return false;
  const uint GW_HWNDPREV=3;
  IntPtr h=game.Handle;
  for(int i=0;i<2048 && h!=IntPtr.Zero;i++){
   h=GetWindow(h,GW_HWNDPREV);
   if(h==cover.Handle)return true;
  }
  return false;
 }
 static void Layering(){
  // Two real top-level windows off screen. No desktop clicks or global key events.
  using(var desktop=new Desktop())
  using(var f=new Game(desktop))
  using(var cover=new Form()){
   f.Location=new Point(-16000,-16000);
   f.Show();Pump(40);
   cover.ShowInTaskbar=false;
   cover.StartPosition=FormStartPosition.Manual;
   cover.Bounds=new Rectangle(f.Left+f.Width/2,f.Top+40,f.Width/2-20,f.Height-80);
   var input=new TextBox();cover.Controls.Add(input);
   cover.Show();Pump(35);
   var original=cover.Bounds;
   var grid=f.Grid;
   var data=new int[grid.Width,grid.Height];
   data[0,0]=data[0,1]=1;grid.Restore(data);
   Check(StaysAbove(cover,f,original),"window over board");
   for(int i=0;i<2;i++){
    SetActiveWindow(cover.Handle);input.Focus();Pump(15);
    Check(input.Focused,"other window receives keys");
    SetActiveWindow(f.Handle);Pump(15);
    f.ClickAt(f.Pos(new Point(1,i+1)),MouseButtons.Left);
    Check(f.Focused && StaysAbove(cover,f,original),"game has focus without covering other window");
   }
   Pump(220);
   Check(grid.State==Phase.Cleared && StaysAbove(cover,f,original),"match below other window");
   f.Key(Keys.Enter,false);
   Check(grid.Left>0 && StaysAbove(cover,f,original),"next round below other window");
   f.Key(Keys.Space,false);f.Key(Keys.Space,false);Pump(20);
   Check(f.IsDisposed && cover.Visible && cover.Bounds==original,"close without disturbing other window");
  }
  Console.WriteLine("Window stacking, keyboard focus, match, next round and exit passed");
 }
 static string Layout(Game f) {
  var text=new System.Text.StringBuilder();
  for(int x=1;x<=f.Grid.Width;x++)for(int y=1;y<=f.Grid.Height;y++){
   var e=f.At(new Point(x,y));text.Append(e==null?"":(e.Path??e.Name));text.Append('|');
  }
  return text.ToString();
 }
 static void Resume() {
  string file=Path.Combine(Path.GetTempPath(),"DeskPairs-check-"+Guid.NewGuid().ToString("N")+".dat");
  try {
   string before,stuck,shuffled;
   Point selected=Point.Empty;
   using(var d=new Desktop()){
    if(d.Items.Count<3)return;
    using(var f=new Game(d,file)){
     var hwnd=f.Handle;
     var m=Move(f.Grid);
     f.ClickAt(f.Pos(m[0]),MouseButtons.Left);f.ClickAt(f.Pos(m[1]),MouseButtons.Left);
     Pump(220);
     for(int i=1;i<=f.Grid.Width && selected.IsEmpty;i++)for(int j=1;j<=f.Grid.Height;j++){
      var p=new Point(i,j);if(f.At(p)!=null){selected=p;break;}
     }
     f.ClickAt(f.Pos(selected),MouseButtons.Left);
     before=Layout(f);
     f.Key(Keys.Space,false);f.Key(Keys.Space,false);Check(f.IsDisposed,"save via space");
    }
   }
   using(var d=new Desktop()){
    d.Items.Reverse();
    using(var f=new Game(d,file)){
     var hwnd=f.Handle;
     Check(Layout(f)==before && selected==f.Selected,"resume exact layout, gaps and selection");
     Entry target=null;
     f.TestLaunch=(item)=>target=item;
     f.ClickAt(f.Pos(selected),MouseButtons.Right);f.ClickAt(f.Pos(selected),MouseButtons.Right);
     Check(target==f.At(selected),"restored launch mapping");
     var data=new int[f.Grid.Width,f.Grid.Height];
     data[0,0]=data[1,1]=1;data[1,0]=data[0,1]=2;
     f.Grid.Restore(data);stuck=Layout(f);
     f.ClickAt(new Point(d.Px(12),f.Height-d.Px(16)),MouseButtons.Left);
     Check(f.IsDisposed,"save via X");
    }
    using(var f=new Game(d,file)){
     var hwnd=f.Handle;
     Check(Layout(f)==stuck && f.Grid.State==Phase.Stuck,"stuck restored");
     f.Key(Keys.Enter,false);shuffled=Layout(f);
     Check(f.Grid.State==Phase.Playing,"manual reshuffle after resume");
    }
    using(var f=new Game(d,file)){
     var hwnd=f.Handle;
     Check(Layout(f)==shuffled,"reshuffle checkpoint");
     var m=Move(f.Grid);
     f.ClickAt(f.Pos(m[0]),MouseButtons.Left);f.ClickAt(f.Pos(m[1]),MouseButtons.Left);
     f.Key(Keys.Space,false);f.Key(Keys.Space,false);
    }
    using(var f=new Game(d,file)){
     var hwnd=f.Handle;
     Check(f.Grid.Left==2,"save during animation");
     var m=Move(f.Grid);
     f.ClickAt(f.Pos(m[0]),MouseButtons.Left);f.ClickAt(f.Pos(m[1]),MouseButtons.Left);
     Pump(230);Check(f.Grid.State==Phase.Cleared,"won");
     f.Close();
    }
    Entry missing;
    using(var f=new Game(d,file)){
     Check(f.Grid.State==Phase.Playing && f.Grid.Left>2,"new round after completed game");
     missing=f.At(new Point(1,1));
    }
    d.Items.Remove(missing);
    try {
     using(var f=new Game(d,file)){
      Check(f.At(new Point(1,1))==null && f.Grid.Left>0,"only missing pair dropped");
     }
    }finally{d.Items.Add(missing);}
    File.WriteAllBytes(file,new byte[]{1,2});
    using(var f=new Game(d,file)){Check(f.Grid.State==Phase.Playing,"damaged file fallback");}
   }
   Console.WriteLine("Resume passed: both exits, focus, desktop order, missing items, launch, animation, stuck, shuffle, win, corrupt file");
  } finally {File.Delete(file);File.Delete(file+".tmp");}
 }
 static void Levels(){
  foreach(Level level in Enum.GetValues(typeof(Level))){
   int openings=0;
   for(int i=0;i<500;i++){
    var b=new Board(32,12,rng){DifficultyLevel=level};
    int n=Difficulty.Pairs(level,51);b.Deal(n);
    var found=new Point[n+1];int moves=0;
    for(int x=1;x<=b.Width;x++)for(int y=1;y<=b.Height;y++){
     Point p=new Point(x,y);int id=b[p];if(id==0)continue;
     if(found[id].IsEmpty)found[id]=p;
     else if(b.Match(found[id],p)!=null)moves++;
    }
    Check(moves>=Difficulty.Opening(level,n),"opening matches");
    openings+=moves;
    if(level!=Level.Extreme)while(b.Left>0){
     var pair=Move(b);Check(pair!=null&&b.Remove(pair[0],pair[1]),"solvable difficulty");
    }
   }
   Console.WriteLine(level+" average opening pairs "+openings/500.0);
  }
 }
 static Level? Choose(Desktop desk,string file,int option,bool resume){
  using(var menu=new Launcher(desk,file)){
   menu.StartPosition=FormStartPosition.Manual;menu.Location=new Point(-10000,-10000);
   Check(menu.Option(0).Enabled==resume,"resume status");
   menu.Shown+=delegate{
    if(option<0)menu.Close();else menu.Option(option).PerformClick();
   };
   Check(menu.ShowDialog()==(option<0?DialogResult.Cancel:DialogResult.OK),"dialog result");
   return menu.Choice;
  }
 }
 static void Menu(){
  string file=Path.Combine(Path.GetTempPath(),"DeskPairs-menu-"+Guid.NewGuid().ToString("N")+".dat");
  try {
   using(var desk=new Desktop()){
    int capacity=Math.Min(desk.Items.Count,Game.CreateBoard(desk,rng).Width*Game.CreateBoard(desk,rng).Height/2);
    if(capacity<2)return;
    Choose(desk,file,-1,false);Check(!File.Exists(file),"cancel first launch");
    for(int i=0;i<4;i++){
     Level? choice=Choose(desk,file,i+1,i!=0);
     Check(choice==(Level)i,"difficulty chosen");
     int count=Difficulty.Pairs(choice.Value,capacity);
     string layout;
     using(var f=new Game(desk,file,choice)){
      Check(f.Grid.Left==count*2,"chosen count");
      var data=new int[f.Grid.Width,f.Grid.Height];
      if(f.Grid.Height>1){
       data[0,0]=data[0,1]=1;
       f.Grid.Restore(data);
       var hwnd=f.Handle;
       f.ClickAt(f.Pos(new Point(1,1)),MouseButtons.Left);f.ClickAt(f.Pos(new Point(1,2)),MouseButtons.Left);Pump(195);
       f.Key(Keys.Enter,false);
       Check(f.Grid.Left==count*2&&f.Grid.DifficultyLevel==choice.Value,"next round retains difficulty");
      }
      layout=Layout(f);
     }
     var bytes=File.ReadAllBytes(file);
     Choose(desk,file,-1,true);
     Check(Convert.ToBase64String(bytes)==Convert.ToBase64String(File.ReadAllBytes(file)),"cancel preserves save");
     Level? resume=Choose(desk,file,0,true);Check(!resume.HasValue,"continue choice");
     using(var f=new Game(desk,file,resume)){
      Check(layout==Layout(f)&&f.Grid.DifficultyLevel==choice.Value,"menu resume");
     }
     if(i==3){
      var legacy=new byte[bytes.Length-4];Array.Copy(bytes,legacy,8);legacy[3]=0x31;
      Array.Copy(bytes,12,legacy,8,legacy.Length-8);File.WriteAllBytes(file,legacy);
      using(var f=new Game(desk,file,Choose(desk,file,0,true))){
       Check(layout==Layout(f)&&f.Grid.DifficultyLevel==Level.Extreme,"1.1 save");
      }
     }
    }
    Console.WriteLine("Launcher passed: 4 levels, continue, cancel, next round, 1.1 migration");
   }
  }finally{File.Delete(file);File.Delete(file+".tmp");}
 }
 [STAThread] static int Main() {
  try {
   Application.EnableVisualStyles(); Paths();Games();UI();Layering();Resume();Levels();Menu();
   Console.WriteLine("PASS "+passed);return 0;
  }catch(Exception ex){Console.WriteLine(ex.ToString());return 1;}
 }
}
