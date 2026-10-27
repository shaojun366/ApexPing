using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("ApexPing")]
[assembly: AssemblyDescription("Apex-inspired desktop ping wheel for Windows")]
[assembly: AssemblyVersion("0.9.0.0")]
[assembly: AssemblyFileVersion("0.9.0.0")]

namespace ApexPing
{
    internal sealed class AppHost : IDisposable
    {
        public Settings Settings;
        public SettingsStore Store;
        public OverlayManager Overlays;
        public DesktopPet Pet;
        public AudioService Audio;
        public VoicePackLibrary VoicePacks;
        public bool Paused;
        public string PauseShortcutLabel { get; private set; }
        internal string HotkeyDiagnostic = "";
        SettingsWindow window;
        InputService input;
        Forms.NotifyIcon tray;
        System.Drawing.Icon trayIcon;
        HwndSource messageWindow;
        readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(350) };
        bool disposed, pendingSave;
        public AppHost(string directory, bool hidden) {
            Store=new SettingsStore(directory); Settings=Store.Load();
            VoicePacks=new VoicePackLibrary(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-packs"));
            Audio=new AudioService(Settings,Path.Combine(directory,"generated-audio"),VoicePacks);
            Overlays=new OverlayManager(Settings,Audio.Play);
            var parameters=new HwndSourceParameters("ApexPing messages") { Width=0,Height=0,WindowStyle=0 };
            messageWindow=new HwndSource(parameters); messageWindow.AddHook(Message);
            if(RegisterPause(0x4003,0x50)) PauseShortcutLabel="Ctrl + Alt + P";
            else if(RegisterPause(0x4007,0x50)) PauseShortcutLabel="Ctrl + Alt + Shift + P";
            else if(RegisterPause(0x4006,0x79)) PauseShortcutLabel="Ctrl + Shift + F10";
            else PauseShortcutLabel="托盘菜单";
            Pet=new DesktopPet(Settings,delegate { if(!disposed) { Save(); window.RefreshPet(); } });
            window=new SettingsWindow(this); Application.Current.MainWindow=window;
            input=new InputService(delegate(GestureEvent e) { Application.Current.Dispatcher.BeginInvoke((Action)delegate { if(!disposed && (!Paused || e.Phase=="cancel")) Overlays.Gesture(e); }); });
            input.Configure(Settings,true);
            Overlays.BadgeSelected+=delegate(int index) { Save(); window.RefreshBadges(); };
            CreateTray();
            saveTimer.Tick+=delegate { saveTimer.Stop(); Persist(); };
            SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
            SystemEvents.SessionSwitch+=SessionChanged;
            if(!hidden) window.Show();
            Pet.Configure(Paused);
            if(PauseShortcutLabel!="Ctrl + Alt + P") window.Status("默认暂停快捷键不可用，当前使用："+PauseShortcutLabel);
        }
        bool RegisterPause(uint modifiers,uint key) {
            bool ok=Native.RegisterHotKey(messageWindow.Handle,1,modifiers,key);
            int error=ok?0:System.Runtime.InteropServices.Marshal.GetLastWin32Error();
            HotkeyDiagnostic+="mods="+modifiers+", hwnd="+messageWindow.Handle+", ok="+ok+", error="+error+"; ";
            return ok;
        }
        IntPtr Message(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled) {
            if(msg==0x312 && w.ToInt32()==1) { TogglePause(); handled=true; }
            return IntPtr.Zero;
        }
        void CreateTray() {
            using(var bitmap=new System.Drawing.Bitmap(32,32)) {
                using(var g=System.Drawing.Graphics.FromImage(bitmap)) {
                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.Clear(System.Drawing.Color.Transparent);
                    using(var pen=new System.Drawing.Pen(System.Drawing.Color.FromArgb(255,89,94),3)) {
                        g.DrawPolygon(pen,new [] { new System.Drawing.Point(16,2),new System.Drawing.Point(29,16),new System.Drawing.Point(16,30),new System.Drawing.Point(3,16) });
                        g.DrawLine(pen,16,9,16,18); g.DrawEllipse(pen,15,23,2,2);
                    }
                }
                IntPtr handle=bitmap.GetHicon(); using(var borrowed=System.Drawing.Icon.FromHandle(handle)) trayIcon=(System.Drawing.Icon)borrowed.Clone(); Native.DestroyIcon(handle);
            }
            tray=new Forms.NotifyIcon { Icon=trayIcon,Text="ApexPing · 桌面信号",Visible=true };
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("打开 ApexPing",null,delegate { Show(); });
            menu.Items.Add("暂停 / 恢复  ("+PauseShortcutLabel+")",null,delegate { TogglePause(); });
            var petItem=new Forms.ToolStripMenuItem("显示小水怪") { Checked=Settings.PetEnabled };
            petItem.Click+=delegate { Settings.PetEnabled=!Settings.PetEnabled; Save(); window.RefreshPet(); };
            menu.Opening+=delegate { petItem.Checked=Settings.PetEnabled; };
            menu.Items.Add(petItem);
            menu.Items.Add("清除屏幕信号",null,delegate { Overlays.Clear(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出",null,delegate { Exit(); }); tray.ContextMenuStrip=menu;
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e) { if(e.Button==Forms.MouseButtons.Left) Show(); };
        }
        public void Show() { window.Show(); if(window.WindowState==WindowState.Minimized) window.WindowState=WindowState.Normal; window.Activate(); }
        public void TogglePause() {
            Paused=!Paused; input.Configure(Settings,!Paused); Overlays.Clear(); Pet.Configure(Paused); window.RefreshState();
            tray.Text=Paused?"ApexPing · 已暂停":"ApexPing · 桌面信号";
        }
        public void Save() {
            Audio.ApplyVolume();
            Overlays.RefreshSettings();
            if(Pet!=null) Pet.Configure(Paused);
            input.Configure(Settings,!Paused); pendingSave=true; saveTimer.Stop(); saveTimer.Start(); window.Status("正在保存设置…");
        }
        void Persist() {
            if(!pendingSave) return;
            try { Store.Save(Settings); pendingSave=false; window.Status("设置已保存 · "+DateTime.Now.ToString("HH:mm")); }
            catch(Exception ex) { window.Status("设置保存失败 · "+ex.Message); }
        }
        public bool AutostartEnabled {
            get { using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) return key!=null && (key.GetValue(Program.ProductName)!=null || key.GetValue(Program.LegacyProductName)!=null); }
        }
        public void SetAutostart(bool enabled) {
            using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) {
                if(enabled) key.SetValue(Program.ProductName,"\""+Assembly.GetExecutingAssembly().Location+"\" --tray");
                else key.DeleteValue(Program.ProductName,false);
                key.DeleteValue(Program.LegacyProductName,false);
            }
        }
        void DisplaysChanged(object sender,EventArgs e) {
            Application.Current.Dispatcher.BeginInvoke((Action)delegate { if(!disposed) { input.Configure(Settings,!Paused,true); Overlays.Rebuild(); Pet.Reposition(); } });
        }
        void SessionChanged(object sender,SessionSwitchEventArgs e) {
            if(e.Reason==SessionSwitchReason.SessionLock) Application.Current.Dispatcher.BeginInvoke((Action)delegate { if(!disposed && !Paused) TogglePause(); });
        }
        public void Exit() { Dispose(); Application.Current.Shutdown(); }
        public void Dispose() {
            if(disposed) return; disposed=true;
            if(Pet!=null) { Pet.RememberPosition(); Pet.Dispose(); pendingSave=true; }
            saveTimer.Stop(); Persist();
            SystemEvents.DisplaySettingsChanged-=DisplaysChanged; SystemEvents.SessionSwitch-=SessionChanged;
            if(input!=null) input.Dispose();
            if(messageWindow!=null) { Native.UnregisterHotKey(messageWindow.Handle,1); messageWindow.Dispose(); }
            if(tray!=null) { tray.Visible=false; tray.ContextMenuStrip.Dispose(); tray.Dispose(); }
            if(trayIcon!=null) trayIcon.Dispose();
            if(Overlays!=null) Overlays.Dispose(); if(Audio!=null) Audio.Dispose();
            if(window!=null) { window.Exiting=true; window.Close(); }
        }
    }

    internal static class Program
    {
        internal const string ProductName="ApexPing";
        // Keep this exact historical name for settings and startup-entry compatibility.
        internal const string LegacyProductName="ApexPin";
        [STAThread]
        static int Main(string[] args) {
            string directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),ProductName);
            bool defaultDirectory=Array.IndexOf(args,"--data-dir")<0;
            for(int i=0;i<args.Length-1;i++) if(args[i]=="--data-dir") directory=Path.GetFullPath(args[++i]);
            string suffix;
            using(var hash=SHA256.Create()) suffix=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(directory.ToLowerInvariant()))).Replace("-","").Substring(0,24);
            bool first;
            using(var mutex=new Mutex(true,"Local\\ApexPing-"+suffix,out first))
            using(var activate=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\ApexPing-activate-"+suffix)) {
                if(!first) { activate.Set(); return 0; }
                AppHost host=null; RegisteredWaitHandle wake=null;
                try {
                    if(defaultDirectory) {
                        SettingsStore.RestoreProductName(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),LegacyProductName),directory);
                        using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)) {
                            if(key!=null && (key.GetValue(ProductName)!=null || key.GetValue(LegacyProductName)!=null)) {
                                key.SetValue(ProductName,"\""+Assembly.GetExecutingAssembly().Location+"\" --tray");
                                key.DeleteValue(LegacyProductName,false);
                            }
                        }
                    }
                    var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                    using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")) app.Resources=(ResourceDictionary)XamlReader.Load(stream);
                    host=new AppHost(directory,Array.IndexOf(args,"--tray")>=0);
                    wake=ThreadPool.RegisterWaitForSingleObject(activate,delegate { app.Dispatcher.BeginInvoke((Action)delegate { if(host!=null) host.Show(); }); },null,-1,false);
                    app.SessionEnding+=delegate { if(host!=null) host.Dispose(); };
                    if(Array.IndexOf(args,"--smoke-test")>=0) {
                        var testTimer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(2) };
                        testTimer.Tick+=delegate {
                            testTimer.Stop(); SmokeTest.Run(host,directory); host.Exit();
                        }; testTimer.Start();
                    }
                    int exit=app.Run(); return Environment.ExitCode!=0?Environment.ExitCode:exit;
                } catch(Exception ex) {
                    try { Directory.CreateDirectory(directory); File.WriteAllText(Path.Combine(directory,"last-error.log"),ex.ToString()); } catch { }
                    MessageBox.Show("ApexPing 无法启动：\n"+ex.Message+"\n\n详细信息见数据目录中的 last-error.log。","ApexPing",MessageBoxButton.OK,MessageBoxImage.Error); return 1;
                } finally { if(wake!=null) wake.Unregister(null); if(host!=null) host.Dispose(); mutex.ReleaseMutex(); }
            }
        }
    }
}
