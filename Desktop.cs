using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace DeskPairs {
    // Only read Explorer's view. None of the desktop items or settings are changed.
    internal sealed class Entry : IDisposable {
        public string Name;
        public string Path;
        public IntPtr Id;
        public Bitmap Image;
        public bool Link,Elevated;
        public void Dispose() {
            if(Image != null) { Image.Dispose(); Image=null; }
            if(Id != IntPtr.Zero) { Marshal.FreeCoTaskMem(Id); Id=IntPtr.Zero; }
        }
        public bool Open(IntPtr owner) {
            if(Id==IntPtr.Zero || (Path!=null && !File.Exists(Path) && !Directory.Exists(Path))) return false;
            var info=new Shell.ExecInfo();
            info.cbSize=Marshal.SizeOf(info);
            info.mask=0x400 | (Path==null?0xC:0); // FLAG_NO_UI and INVOKEIDLIST for virtual items
            info.owner=owner; info.id=Path==null?Id:IntPtr.Zero; info.file=Path; info.show=1;
            return Shell.ShellExecuteEx(ref info);
        }
    }

    internal sealed class Desktop : IDisposable {
        public List<Entry> Items=new List<Entry>();
        public int StepX,StepY,Icon;
        public float Scale;
        public Font Label;
        public int Px(int i){ return (int)Math.Round(i*Scale,MidpointRounding.AwayFromZero); }
        public Desktop() {
            using(var g=Graphics.FromHwnd(IntPtr.Zero)) Scale=g.DpiX/96f;
            StepX=Shell.GetSystemMetrics(38);
            StepY=Shell.GetSystemMetrics(39);
            Icon=Px(Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Bags\1\Desktop","IconSize",48) ?? 48));
            using(var f=SystemFonts.IconTitleFont) Label=new Font(f.Name, f.SizeInPoints*Scale*96/72, f.Style, GraphicsUnit.Pixel);
            try { ReadView(); } catch(Exception) { }
            if(Items.Count==0) ReadFolders();
            if(StepX<40) StepX=Px(75);
            if(StepY<40) StepY=Px(98);
            Icon=Math.Max(16,Math.Min(Icon, Math.Min(StepX-Px(4), StepY-Label.Height-Px(5))));
        }
        void ReadView() {
            object loc=0,root=null,dispatch=null;
            int hwnd;
            var sw=(Shell.IWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
            sw.FindWindowSW(ref loc,ref root,8,out hwnd,1,out dispatch);
            var provider=(Shell.IProvider)dispatch;
            Guid service=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"),iid=typeof(Shell.IBrowser).GUID;
            Shell.IBrowser browser;
            provider.QueryService(ref service,ref iid,out browser);
            object view;
            browser.QueryActiveShellView(out view);
            var folder=(Shell.IView)view;
            Point spacing;
            if(folder.GetSpacing(out spacing)>=0 && spacing.X>0 && spacing.Y>0) {
                StepX=spacing.X; StepY=spacing.Y;
            }
            int count;
            folder.ItemCount(2,out count);
            for(int i=0;i<count;i++) {
                IntPtr pidl;
                if(folder.Item(i,out pidl)==0 && pidl!=IntPtr.Zero) Add(pidl);
            }
        }
        void ReadFolders() {
            foreach(var key in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}) {
                try {
                    foreach(string file in Directory.GetFileSystemEntries(Environment.GetFolderPath(key))) {
                        try {
                            if((File.GetAttributes(file)&(FileAttributes.Hidden|FileAttributes.System))!=0) continue;
                            IntPtr pidl=Shell.ILCreateFromPath(file);
                            if(pidl!=IntPtr.Zero) Add(pidl);
                        } catch(Exception) {}
                    }
                } catch(Exception) {}
            }
        }
        void Add(IntPtr pidl) {
            var e=new Entry{Id=pidl};
            try {
                e.Path=Shell.Name(pidl,0x80058000);
                e.Name=Shell.Name(pidl,0);
                if(String.IsNullOrWhiteSpace(e.Name) || String.Equals(e.Path,System.Windows.Forms.Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)
                    || String.Equals(e.Name,"desktop.ini",StringComparison.OrdinalIgnoreCase)) {e.Dispose();return;}
                var ext=System.IO.Path.GetExtension(e.Path??"").ToLowerInvariant();
                e.Link=ext==".lnk" || ext==".url" || ext==".appref-ms";
                Items.Add(e);
            } catch(Exception) {e.Dispose();}
        }
        public void Load(Entry e) {
            if(e.Image!=null) return;
            try { e.Elevated=Shell.NeedsShield(e.Id); } catch(Exception) {}
            try { e.Image=Shell.GetIcon(e,Icon); } catch(Exception) {}
            if(e.Image==null) e.Image=SystemIcons.Application.ToBitmap();
        }
        public void Dispose() {foreach(var e in Items) e.Dispose(); Label.Dispose();}
    }

    internal static class Shell {
        [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        internal interface IShellItem {
            [PreserveSig] int BindToHandler(IntPtr context,ref Guid bhid,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IExtract extractor);
        }
        [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("000214FA-0000-0000-C000-000000000046")]
        internal interface IExtract {
            [PreserveSig] int GetIconLocation(uint flags,[Out,MarshalAs(UnmanagedType.LPWStr)]System.Text.StringBuilder location,int capacity,out int index,out uint result);
        }
        [DllImport("shell32.dll",EntryPoint="SHCreateItemFromIDList")] static extern int CreateItem(IntPtr pidl,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IShellItem item);
        internal static bool NeedsShield(IntPtr pidl) {
            Guid iid=typeof(IShellItem).GUID,ext=typeof(IExtract).GUID,bhid=new Guid("3981E225-F559-11D3-8E3A-00C04F6837D5");
            IShellItem item; IExtract extractor=null;
            if(CreateItem(pidl,ref iid,out item)!=0) return false;
            try {
                if(item.BindToHandler(IntPtr.Zero,ref bhid,ref ext,out extractor)!=0) return false;
                int index;uint result;
                return extractor.GetIconLocation(0x200,new System.Text.StringBuilder(512),512,out index,out result)>=0 && (result&0x200)!=0;
            } finally {
                if(extractor!=null) Marshal.ReleaseComObject(extractor);
                Marshal.ReleaseComObject(item);
            }
        }
        [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85")]
        internal interface IWindows {
            void D1(); void D2(); void D3(); void D4();
            void Count(); void Item(); void NewEnum(); void Register(); void RegisterPending(); void Revoke(); void OnNavigate(); void OnActivated();
            [PreserveSig] int FindWindowSW([In]ref object loc,[In]ref object root,int type,out int hwnd,int options,[MarshalAs(UnmanagedType.IDispatch)]out object disp);
        }
        [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
        internal interface IProvider {
            void QueryService(ref Guid service,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IBrowser result);
        }
        [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("000214E2-0000-0000-C000-000000000046")]
        internal interface IBrowser {
            void GetWindow(); void ContextSensitiveHelp(); void InsertMenusSB(); void SetMenuSB(); void RemoveMenusSB();
            void SetStatusTextSB(); void EnableModelessSB(); void TranslateAcceleratorSB(); void BrowseObject(); void GetViewStateStream();
            void GetControlWindow(); void SendControlMsg();
            void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)]out object view);
        }
        [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE")]
        internal interface IView {
            void GetCurrentViewMode(); void SetCurrentViewMode(); void GetFolder();
            [PreserveSig] int Item(int index,out IntPtr pidl);
            void ItemCount(int flags,out int count);
            void Items(); void GetSelectionMarkedItem(); void GetFocusedItem(); void GetItemPosition();
            [PreserveSig] int GetSpacing(out Point size);
        }
        [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B")]
        internal interface IFactory {
            [PreserveSig] int GetImage(Size size,uint flags,out IntPtr bmp);
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        internal struct ExecInfo {
            public int cbSize,mask;
            public IntPtr owner,verb;
            [MarshalAs(UnmanagedType.LPWStr)] public string file;
            public IntPtr args,dir;
            public int show;
            public IntPtr instance,id,cls,key;
            public int hotkey;
            public IntPtr icon,process;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] internal static extern bool ShellExecuteEx(ref ExecInfo info);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr ILCreateFromPath(string path);
        [DllImport("user32.dll")] internal static extern int GetSystemMetrics(int n);
        [DllImport("shell32.dll")] static extern int SHGetNameFromIDList(IntPtr pidl,uint sigdn,out IntPtr name);
        [DllImport("shell32.dll")] static extern int SHCreateItemFromIDList(IntPtr pidl,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IFactory factory);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr h,int size,out BmpInfo bmp);
        [StructLayout(LayoutKind.Sequential)] struct BmpInfo {
            public int type,w,h,stride;
            public short planes,bpp;
            public IntPtr bits;
        }
        internal static string Name(IntPtr pidl,uint format) {
            IntPtr s;
            if(SHGetNameFromIDList(pidl,format,out s)!=0 || s==IntPtr.Zero) return null;
            try{return Marshal.PtrToStringUni(s);} finally {Marshal.FreeCoTaskMem(s);}
        }
        internal static Bitmap GetIcon(Entry e,int px) {
            var iid=typeof(IFactory).GUID;
            IFactory f;
            if(SHCreateItemFromIDList(e.Id,ref iid,out f)!=0) return null;
            IntPtr h=IntPtr.Zero;
            try {
                // Prefer Explorer's cached thumbnails. Only request icons on cache miss.
                var dims=new Size(px,px);
                if(e.Link || f.GetImage(dims,0x10,out h)!=0 || h==IntPtr.Zero) {
                    if(f.GetImage(dims,4,out h)!=0 || h==IntPtr.Zero) return null;
                }
                BmpInfo b;
                if(GetObjectW(h,Marshal.SizeOf(typeof(BmpInfo)),out b)!=0 && b.bits!=IntPtr.Zero && b.bpp==32) {
                    // Shell icon DIBs have straight alpha. Converting them to premultiplied
                    // pixels before compositing is GDI+'s job, not a change of format tag.
                    using(var src=new Bitmap(b.w,b.h,b.stride,PixelFormat.Format32bppArgb,b.bits)) {
                        var result=src.Clone(new Rectangle(0,0,b.w,b.h),PixelFormat.Format32bppArgb);
                        result.RotateFlip(RotateFlipType.RotateNoneFlipY);
                        return result;
                    }
                }
                return System.Drawing.Image.FromHbitmap(h);
            } finally {if(h!=IntPtr.Zero) DeleteObject(h); Marshal.ReleaseComObject(f);}
        }
    }
}
