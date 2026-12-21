using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
[assembly: AssemblyTitle("桌面整理大师")]
[assembly: AssemblyDescription("桌面图标连连看")]
[assembly: AssemblyProduct("桌面整理大师")]
[assembly: AssemblyVersion("1.2.1.0")]

namespace DeskPairs {
    static class Program {
        [STAThread] static void Main() {
            bool first;
            using(var mutex=new Mutex(true,@"Local\DeskPairs_3F061AAD_01",out first)) {
                if(!first)return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                try {
                    using(var desktop=new Desktop()) {
                        if(desktop.Items.Count==0) throw new InvalidOperationException("没有找到可以使用的桌面图标。");
                        Level? choice;
                        using(var menu=new Launcher(desktop,ProgressStore.DefaultPath)) {
                            if(menu.ShowDialog()!=DialogResult.OK)return;
                            choice=menu.Choice;
                        }
                        using(var game=new Game(desktop,ProgressStore.DefaultPath,choice)) Application.Run(game);
                    }
                } catch(InvalidOperationException ex) {
                    MessageBox.Show(ex.Message,"桌面整理大师",MessageBoxButtons.OK,MessageBoxIcon.Information);
                } catch(Exception) {
                    MessageBox.Show("暂时无法显示游戏，请关闭后重新启动。","桌面整理大师",MessageBoxButtons.OK,MessageBoxIcon.Information);
                }
                GC.KeepAlive(mutex);
            }
        }
    }
}
