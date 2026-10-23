using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Threading;

namespace ApexPing
{
    // Read-only observation: no file operation, shell command or recycle-bin mutation is performed.
    // React only when a desktop disappearance is corroborated by a new current-user recycle record.
    internal sealed class DesktopFileEvents : IDisposable
    {
        readonly Dispatcher dispatcher;
        readonly DispatcherTimer timer;
        readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
        readonly HashSet<string> desktopFolders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> recycleFolders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,DateTime> pending=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly string[] desktops;
        readonly string userSid;
        readonly DesktopRecycleMatch matcher;
        readonly Action<double,double> reaction;
        DateTime lastRefresh=DateTime.MinValue;
        Native.Point deletionCursor;
        volatile bool disposed;
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
        public DesktopFileEvents(Dispatcher dispatcher,Action<double,double> reaction) {
            this.dispatcher=dispatcher; this.reaction=reaction;
            desktops=new [] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) }
                .Where(p=>!string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            matcher=new DesktopRecycleMatch(desktops);
            using(var identity=WindowsIdentity.GetCurrent()) userSid=identity.User==null ? null : identity.User.Value;
            RefreshRecycleWatchers();
            timer=new DispatcherTimer(DispatcherPriority.Background,dispatcher) { Interval=TimeSpan.FromMilliseconds(220) };
            timer.Tick+=ProcessPending; timer.Start();
        }
        void Post(Action action) {
            if(disposed || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) return;
            try { dispatcher.BeginInvoke(new Action(delegate { if(!disposed) action(); }),DispatcherPriority.Background); }
            catch(InvalidOperationException) { }
        }
        static bool ExplorerActive() {
            IntPtr foreground=Native.GetForegroundWindow();
            var name=new StringBuilder(128); Native.GetClassName(foreground,name,name.Capacity);
            string value=name.ToString();
            if(value=="Progman" || value=="WorkerW") return true;
            if(value!="CabinetWClass" && value!="#32770") return false;
            try {
                uint processId; GetWindowThreadProcessId(foreground,out processId);
                using(var process=Process.GetProcessById((int)processId)) return string.Equals(process.ProcessName,"explorer",StringComparison.OrdinalIgnoreCase);
            } catch(ArgumentException) { return false; }
            catch(InvalidOperationException) { return false; }
            catch(System.ComponentModel.Win32Exception) { return false; }
        }
        void DesktopDeleted(object sender,FileSystemEventArgs e) {
            // Background sync/cleanup is deliberately excluded. Explorer deletion/confirmation must be active.
            if(!ExplorerActive()) return;
            var observed=DateTime.UtcNow; Native.Point cursor; Native.GetCursorPos(out cursor);
            Post(delegate {
                if(!watchers.Contains(sender as FileSystemWatcher)) return;
                deletionCursor=cursor; matcher.RecordDesktopDeletion(e.FullPath,observed);
            });
        }
        void RecycleChanged(object sender,FileSystemEventArgs e) {
            var observed=DateTime.UtcNow;
            Post(delegate {
                if(!watchers.Contains(sender as FileSystemWatcher)) return;
                if(!pending.ContainsKey(e.FullPath) && pending.Count<512) pending[e.FullPath]=observed;
            });
        }
        void WatchError(object sender,ErrorEventArgs e) {
            var watcher=sender as FileSystemWatcher;
            bool overflow=e.GetException() is InternalBufferOverflowException;
            Post(delegate {
                if(watcher==null || !watchers.Contains(watcher)) return;
                // Missing proof must not fabricate a reaction. Overflow keeps a valid watcher;
                // other errors release its registration so a later refresh can recover it.
                pending.Clear(); matcher.Clear();
                if(overflow) return;
                watchers.Remove(watcher); desktopFolders.Remove(watcher.Path); recycleFolders.Remove(watcher.Path);
                watcher.Dispose(); lastRefresh=DateTime.UtcNow;
            });
        }
        void TryWatch(string folder,bool recycle) {
            var registered=recycle ? recycleFolders : desktopFolders;
            if(registered.Contains(folder) || !Directory.Exists(folder)) return;
            FileSystemWatcher watcher=null;
            try {
                watcher=new FileSystemWatcher(folder,recycle ? "$I*" : "*") { IncludeSubdirectories=false };
                if(recycle) {
                    watcher.NotifyFilter=NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size;
                    watcher.Created+=RecycleChanged; watcher.Changed+=RecycleChanged;
                } else {
                    watcher.NotifyFilter=NotifyFilters.FileName | NotifyFilters.DirectoryName;
                    watcher.Deleted+=DesktopDeleted;
                }
                watcher.Error+=WatchError; watcher.EnableRaisingEvents=true;
                // Register only after the OS watch succeeds. Failed starts are disposed below.
                watchers.Add(watcher); registered.Add(folder); watcher=null;
            } catch(IOException) { }
            catch(UnauthorizedAccessException) { }
            catch(ArgumentException) { }
            finally { if(watcher!=null) watcher.Dispose(); }
        }
        void RefreshRecycleWatchers() {
            lastRefresh=DateTime.UtcNow;
            foreach(string desktop in desktops) TryWatch(desktop,false);
            if(string.IsNullOrEmpty(userSid)) return;
            foreach(string desktop in desktops) {
                string root=Path.GetPathRoot(desktop);
                if(string.IsNullOrEmpty(root) || root.StartsWith(@"\\",StringComparison.Ordinal)) continue;
                string folder=Path.Combine(root,"$Recycle.Bin",userSid);
                TryWatch(folder,true);
            }
        }
        void ProcessPending(object sender,EventArgs e) {
            if(disposed) return;
            DateTime now=DateTime.UtcNow;
            if((now-lastRefresh).TotalSeconds>=5) RefreshRecycleWatchers();
            // The shell may still be writing a new $I file. Retry only that new record for three seconds.
            foreach(var item in pending.Take(32).ToArray()) {
                bool done=false;
                try {
                    using(var input=new FileStream(item.Key,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete)) {
                        if(input.Length<28 || input.Length>131100) { done=input.Length>131100; }
                        else {
                            var bytes=new byte[(int)input.Length]; int offset=0,read;
                            while(offset<bytes.Length && (read=input.Read(bytes,offset,bytes.Length-offset))>0) offset+=read;
                            string original; DateTime deleted;
                            if(offset==bytes.Length && RecycledDesktopItem.TryParse(bytes,out original,out deleted)) {
                                matcher.RecordRecycle(original,deleted,now); done=true;
                            }
                        }
                    }
                } catch(IOException) { }
                catch(UnauthorizedAccessException) { done=true; }
                if(done || (now-item.Value).TotalSeconds>3) pending.Remove(item.Key);
            }
            if(matcher.Consume(now)) reaction(deletionCursor.X,deletionCursor.Y);
        }
        public void Dispose() {
            if(disposed) return;
            disposed=true; timer.Stop(); timer.Tick-=ProcessPending;
            foreach(var watcher in watchers) watcher.Dispose();
            watchers.Clear(); desktopFolders.Clear(); recycleFolders.Clear(); pending.Clear();
        }
    }
}
