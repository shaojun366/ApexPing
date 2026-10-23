using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace ApexPing
{
    internal sealed class PetWindow : Window
    {
        public readonly NessieView PetView=new NessieView();
        public readonly IntPtr Handle;
        public event Action<double,double> Dragged;
        public event Action<bool> Released;
        public event Action Pressed;
        public event Action<string> Interacted;
        readonly Stopwatch pointerClock=Stopwatch.StartNew();
        readonly DispatcherTimer clickTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(16) };
        readonly PetPointerGesture pointer;
        public bool Dragging { get { return held && pointer.IsDragging; } }
        public bool IsPressed { get { return held; } }
        public bool HasPendingInteraction { get { return pointer.HasPending; } }
        bool held;
        Point start;
        public PetWindow() {
            var doubleSize=Forms.SystemInformation.DoubleClickSize;
            var dragSize=Forms.SystemInformation.DragSize;
            pointer=new PetPointerGesture(Forms.SystemInformation.DoubleClickTime/1000.0,doubleSize.Width,doubleSize.Height,
                dragSize.Width/2.0,dragSize.Height/2.0,delegate(string interaction) { if(Interacted!=null) Interacted(interaction); });
            clickTimer.Tick+=delegate { AdvancePointer(pointerClock.Elapsed.TotalSeconds); };
            Title="ApexPing · Nessie"; WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true; Background=Brushes.Transparent; ShowInTaskbar=false;
            ShowActivated=false; Topmost=true; Focusable=false;
            Width=240; Height=250; Content=new Viewbox { Child=PetView,Stretch=Stretch.Uniform };
            Handle=new WindowInteropHelper(this).EnsureHandle();
            long style=Native.GetWindowLongPtr(Handle,-20).ToInt64();
            Native.SetWindowLongPtr(Handle,-20,new IntPtr(style|0x80|0x08000000));
            HwndSource.FromHwnd(Handle).AddHook(Message);
            MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                Native.Point pt; Native.GetCursorPos(out pt);
                if(!BeginPointer(pointerClock.Elapsed.TotalSeconds,new Point(pt.X,pt.Y),e.GetPosition(PetView))) return;
                if(!CaptureMouse()) CancelDrag();
                e.Handled=true;
            };
            MouseMove+=delegate {
                if(!held) return;
                Native.Point pt; Native.GetCursorPos(out pt);
                MovePointer(pointerClock.Elapsed.TotalSeconds,new Point(pt.X,pt.Y));
            };
            MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
                if(!held) return;
                Native.Point pt; Native.GetCursorPos(out pt);
                EndPointer(pointerClock.Elapsed.TotalSeconds,new Point(pt.X,pt.Y)); e.Handled=true;
            };
            // Normal release keeps the delayed single click. Only unexpected capture loss cancels it.
            LostMouseCapture+=delegate { if(held) CancelDrag(); };
            PreviewMouseRightButtonDown+=delegate { CancelDrag(); };
            IsVisibleChanged+=delegate { if(!IsVisible) CancelDrag(); };
            Closed+=delegate { CancelDrag(); clickTimer.Stop(); };
        }
        IntPtr Message(IntPtr h,int message,IntPtr w,IntPtr l,ref bool handled) {
            if(message==0x21) { handled=true; return new IntPtr(3); }
            if(message==0x84 && !held) {
                long packed=l.ToInt64();
                var screen=new Point((short)(packed&0xFFFF),(short)((packed>>16)&0xFFFF));
                if(!PetView.HitCreature(PetView.PointFromScreen(screen))) { handled=true; return new IntPtr(-1); }
            }
            return IntPtr.Zero;
        }
        internal bool BeginPointer(double now,Point screenPoint,Point viewPoint) {
            if(held || !IsVisible || (ContextMenu!=null && ContextMenu.IsOpen)) return false;
            string region=PetView.InteractionRegion(viewPoint);
            if(region==null) return false;
            start=screenPoint; held=true;
            pointer.Down(now,screenPoint.X,screenPoint.Y,region); UpdateClickTimer();
            if(Pressed!=null) Pressed();
            return true;
        }
        internal void MovePointer(double now,Point screenPoint) {
            if(!held) return;
            pointer.Move(now,screenPoint.X,screenPoint.Y);
            if(Dragging && Dragged!=null) Dragged(screenPoint.X-start.X,screenPoint.Y-start.Y);
            UpdateClickTimer();
        }
        internal void EndPointer(double now,Point screenPoint) {
            if(!held) return;
            MovePointer(now,screenPoint);
            bool wasDragging=Dragging; held=false;
            pointer.Up(now,screenPoint.X,screenPoint.Y);
            if(IsMouseCaptured) ReleaseMouseCapture();
            if(Released!=null) Released(wasDragging);
            UpdateClickTimer();
        }
        internal void AdvancePointer(double now) { pointer.Advance(now); UpdateClickTimer(); }
        void UpdateClickTimer() {
            if(pointer.HasPending && !held && IsVisible) clickTimer.Start(); else clickTimer.Stop();
        }
        public void CancelDrag() {
            bool wasHeld=held,wasDragging=Dragging;
            held=false; pointer.Cancel(); clickTimer.Stop();
            if(IsMouseCaptured) ReleaseMouseCapture();
            if(wasHeld && Released!=null) Released(wasDragging);
        }
        public void Reveal(PetPlacement placement) {
            if(!IsVisible) Show();
            Move(placement);
        }
        public void Move(PetPlacement placement) {
            Native.SetWindowPos(Handle,new IntPtr(-1),(int)Math.Round(placement.Left),(int)Math.Round(placement.Top),
                (int)Math.Round(placement.Width),(int)Math.Round(placement.Height),0x0010);
        }
    }

    internal sealed class DesktopPet : IDisposable
    {
        readonly Settings settings;
        readonly Action save;
        readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly PetBehavior behavior=new PetBehavior(Environment.TickCount);
        DesktopFileEvents fileEvents;
        public readonly PetWindow Window=new PetWindow();
        PetPlacement placement;
        Forms.Screen screen;
        double dpi=1,lastTick,lastVisibilityCheck=double.NegativeInfinity,dragX,dragY,returnX,returnY;
        bool paused,disposed,wasWalking,suppressSave,returnAfterFileReaction;
        public bool IsVisible { get { return Window.IsVisible; } }
        public string State { get { return behavior.State; } }
        internal double ReactionAge { get { return behavior.ReactionAge; } }
        public PetPlacement Placement { get { return placement; } }
        public DesktopPet(Settings settings,Action save) {
            this.settings=settings; this.save=save;
            Window.Pressed+=delegate { dragX=placement.X; dragY=placement.Y; behavior.Wake(clock.Elapsed.TotalSeconds); };
            Window.Dragged+=delegate(double dx,double dy) { returnAfterFileReaction=false; MoveTo(dragX+dx,dragY+dy); };
            Window.Released+=delegate(bool moved) { if(moved) PersistPosition(); };
            Window.Interacted+=Interact;
            var menu=new ContextMenu();
            AddMenu(menu,"摸摸头",Pat);
            AddMenu(menu,"挠挠肚子",delegate { Interact("body"); });
            AddMenu(menu,"跳一下",Jump);
            AddMenu(menu,"喂一条小鱼",Feed);
            AddMenu(menu,"招招手",Wave);
            AddMenu(menu,"跳个舞",Dance);
            menu.Items.Add(new Separator());
            var roam=new MenuItem { Header="在附近走走",IsCheckable=true };
            roam.Click+=delegate { settings.PetRoam=roam.IsChecked; behavior.Wake(clock.Elapsed.TotalSeconds); save(); };
            menu.Items.Add(roam);
            var follow=new MenuItem { Header="慢慢跟随鼠标",IsCheckable=true };
            follow.Click+=delegate { settings.PetFollowCursor=follow.IsChecked; behavior.Wake(clock.Elapsed.TotalSeconds); save(); };
            menu.Items.Add(follow);
            var files=new MenuItem { Header="回收桌面文件时吃东西",IsCheckable=true };
            files.Click+=delegate { settings.PetFileReactions=files.IsChecked; save(); };
            menu.Items.Add(files);
            var appearances=new MenuItem { Header="显示模式" };
            for(int i=0;i<PetAppearances.Ids.Length;i++) {
                int index=i;
                var item=new MenuItem { Header=PetAppearances.Names[i],IsCheckable=true };
                item.Click+=delegate { settings.PetAppearance=PetAppearances.Ids[index]; Configure(paused); save(); };
                appearances.Items.Add(item);
            }
            menu.Items.Add(appearances);
            var skins=new MenuItem { Header="切换皮肤" };
            for(int i=0;i<PetSkins.Ids.Length;i++) {
                int index=i;
                var item=new MenuItem { Header=PetSkins.Names[i],IsCheckable=true };
                item.Click+=delegate { settings.PetSkinId=PetSkins.Ids[index]; Configure(paused); save(); };
                skins.Items.Add(item);
            }
            menu.Items.Add(skins);
            AddMenu(menu,"回到屏幕右下角",ResetPosition);
            AddMenu(menu,"隐藏小水怪",delegate { settings.PetEnabled=false; save(); });
            menu.Opened+=delegate {
                Window.CancelDrag();
                roam.IsChecked=settings.PetRoam;
                follow.IsChecked=settings.PetFollowCursor; files.IsChecked=settings.PetFileReactions;
                skins.IsEnabled=settings.PetAppearance=="sticker";
                foreach(MenuItem item in appearances.Items) item.IsChecked=(string)item.Header==PetAppearances.Names[PetAppearances.IndexOf(settings.PetAppearance)];
                foreach(MenuItem item in skins.Items) item.IsChecked=(string)item.Header==PetSkins.Names[PetSkins.IndexOf(settings.PetSkinId)];
                behavior.Wake(clock.Elapsed.TotalSeconds);
            };
            Window.ContextMenu=menu;
            timer.Tick+=delegate { Tick(); }; timer.Interval=TimeSpan.FromMilliseconds(33);
            Reposition();
        }
        static void AddMenu(ContextMenu menu,string name,Action action) {
            var item=new MenuItem { Header=name }; item.Click+=delegate { action(); }; menu.Items.Add(item);
        }
        Forms.Screen SelectScreen(double x,double y,bool positioned) {
            if(positioned && Forms.Screen.AllScreens.Any(s=>s.Bounds.Contains((int)x,(int)y)))
                return Forms.Screen.FromPoint(new System.Drawing.Point((int)x,(int)y));
            Native.Point cursor; Native.GetCursorPos(out cursor);
            return Forms.Screen.FromPoint(new System.Drawing.Point(cursor.X,cursor.Y));
        }
        PetPlacement Calculate(double x,double y,bool positioned,Forms.Screen target) {
            uint dx,dy;
            dpi=Native.GetDpiForMonitor(Native.MonitorFromPoint(new Native.Point(target.Bounds.Left+1,target.Bounds.Top+1),2),0,out dx,out dy)==0 ? dx/96.0 : 1;
            var work=target.WorkingArea;
            return PetLayout.Place(x,y,positioned,work.Left,work.Top,work.Width,work.Height,settings.PetScale,dpi);
        }
        public void Reposition() {
            screen=SelectScreen(settings.PetX,settings.PetY,settings.PetHasPosition);
            bool valid=settings.PetHasPosition && screen.Bounds.Contains((int)settings.PetX,(int)settings.PetY);
            placement=Calculate(settings.PetX,settings.PetY,valid,screen);
            Window.Move(placement);
        }
        public void MoveTo(double x,double y,bool persist=false) {
            screen=SelectScreen(x,y,true);
            placement=Calculate(x,y,true,screen); Window.Move(placement);
            if(persist) PersistPosition();
        }
        void PersistPosition() {
            RememberPosition();
            if(!disposed && !suppressSave) save();
        }
        public void RememberPosition() {
            settings.PetX=returnAfterFileReaction ? returnX : placement.X;
            settings.PetY=returnAfterFileReaction ? returnY : placement.Y; settings.PetHasPosition=true;
        }
        public void ResetPosition() {
            returnAfterFileReaction=false;
            settings.PetHasPosition=false; Reposition(); PersistPosition(); React("啾～");
        }
        public void React(string message,string state="happy") {
            RestoreAfterFileReaction();
            behavior.React(clock.Elapsed.TotalSeconds,message,state);
            if(IsVisible) { timer.Interval=TimeSpan.FromMilliseconds(33); Tick(); }
        }
        public void Feed() { React("啊呜…咕噜～"); }
        public void Pat() { React("咕噜～","pat"); }
        public void Jump() { React("啾！","jump"); }
        void Interact(string interaction) {
            switch(interaction) {
                case "head": Pat(); break;
                case "body": React("咿呀～","tickle"); break;
                case "tail": React("呼噜？","tailwag"); break;
                case "jump": Jump(); break;
            }
        }
        public void Wave() { React("啾啾～","wave"); }
        public void Dance() { React("啾～♪","dance"); }
        public bool PreviewFileReaction() {
            Native.Point cursor; Native.GetCursorPos(out cursor);
            return ReactToFileAt(cursor.X,cursor.Y,true);
        }
        internal bool ReactToFileAt(double x,double y,bool preview) {
            if(disposed || paused || !settings.PetEnabled || (!preview && !settings.PetFileReactions) || Window.IsPressed || Window.HasPendingInteraction || Window.ContextMenu.IsOpen) return false;
            UpdateVisibility(Native.ForegroundIsFullscreen());
            if(!IsVisible) return false;
            if(!returnAfterFileReaction) { returnX=placement.X; returnY=placement.Y; returnAfterFileReaction=true; }
            // The cursor is an honest approximation; the shell does not provide the removed icon's bounds.
            MoveTo(x+placement.Width*.58,y+placement.Height*.50);
            behavior.React(clock.Elapsed.TotalSeconds,"啊呜…嗝～","eat");
            timer.Interval=TimeSpan.FromMilliseconds(33); Tick(); return true;
        }
        void RestoreAfterFileReaction() {
            if(!returnAfterFileReaction) return;
            returnAfterFileReaction=false; MoveTo(returnX,returnY);
        }
        public void Configure(bool paused) {
            if(disposed) return;
            this.paused=paused;
            bool watch=settings.PetEnabled && settings.PetFileReactions && !paused;
            if(watch && fileEvents==null) fileEvents=new DesktopFileEvents(Window.Dispatcher,delegate(double x,double y) { ReactToFileAt(x,y,false); });
            else if(!watch && fileEvents!=null) { fileEvents.Dispose(); fileEvents=null; }
            if(Window.PetView.SkinId!=settings.PetSkinId || Window.PetView.Appearance!=settings.PetAppearance) Window.CancelDrag();
            Window.PetView.SkinId=settings.PetSkinId;
            Window.PetView.Appearance=settings.PetAppearance;
            if(!Window.Dragging && !returnAfterFileReaction) Reposition();
            if(paused || !settings.PetEnabled) {
                RestoreAfterFileReaction();
                suppressSave=true; Window.CancelDrag(); suppressSave=false;
                Window.ContextMenu.IsOpen=false; Window.Hide(); timer.Stop(); return;
            }
            lastTick=clock.Elapsed.TotalSeconds;
            lastVisibilityCheck=double.NegativeInfinity; timer.Start(); Tick();
        }
        internal void UpdateVisibility(bool fullscreen) {
            bool visible=settings.PetEnabled && !paused && !(settings.SkipFullscreen && fullscreen);
            if(visible) Window.Reveal(placement);
            else {
                RestoreAfterFileReaction();
                suppressSave=true; Window.CancelDrag(); suppressSave=false;
                Window.ContextMenu.IsOpen=false; Window.Hide();
            }
        }
        void Tick() {
            if(disposed) return;
            double now=clock.Elapsed.TotalSeconds,dt=WheelMath.Clamp(now-lastTick,0,.1); lastTick=now;
            if(now-lastVisibilityCheck>=.5) { UpdateVisibility(Native.ForegroundIsFullscreen()); lastVisibilityCheck=now; }
            if(!IsVisible) { timer.Interval=TimeSpan.FromMilliseconds(500); behavior.Wake(now); return; }
            Native.Point cursor; Native.GetCursorPos(out cursor);
            var area=screen.WorkingArea;
            // Keep following on the current display; only an intentional drag changes displays.
            double cursorX=WheelMath.Clamp(cursor.X,area.Left,area.Right),cursorY=WheelMath.Clamp(cursor.Y,area.Top,area.Bottom);
            behavior.Step(now,dt,settings.PetRoam,Window.Dragging,Window.IsPressed || Window.IsMouseOver || Window.ContextMenu.IsOpen,
                settings.PetFollowCursor,(cursorX-placement.X)/dpi,(cursorY-(placement.Y-placement.Height*.4))/dpi,Math.Max(65,placement.Width*.5/dpi));
            if(returnAfterFileReaction && behavior.State!="eat" && !Window.IsPressed) {
                RestoreAfterFileReaction(); behavior.Wake(now);
                behavior.Step(now,0,false,Window.Dragging,Window.IsPressed || Window.IsMouseOver || Window.ContextMenu.IsOpen);
            }
            if(behavior.State=="walk") {
                var work=screen.WorkingArea;
                double previousX=placement.X,previousY=placement.Y;
                double desired=placement.X+behavior.Velocity*dt*dpi,desiredY=placement.Y+behavior.VerticalVelocity*dt*dpi;
                placement=PetLayout.Place(desired,desiredY,true,work.Left,work.Top,work.Width,work.Height,settings.PetScale,dpi);
                if(!settings.PetFollowCursor && Math.Abs(placement.X-desired)>.01) behavior.Turn();
                if(settings.PetFollowCursor && Math.Abs(placement.X-previousX)+Math.Abs(placement.Y-previousY)<.01) behavior.StopMotion();
                Window.Move(placement);
                RememberPosition();
            }
            bool walking=behavior.State=="walk";
            bool finishedWalk=wasWalking && !walking && !Window.Dragging;
            wasWalking=walking;
            if(finishedWalk) PersistPosition();
            Window.PetView.Pose(now,behavior.State,behavior.Facing,behavior.ReactionAge,behavior.Message);
            timer.Interval=TimeSpan.FromMilliseconds(behavior.State=="sleep" ? 200 : behavior.State=="idle" ? 50 : 33);
        }
        public void Dispose() {
            if(disposed) return;
            disposed=true; timer.Stop(); if(fileEvents!=null) { fileEvents.Dispose(); fileEvents=null; }
            Window.CancelDrag(); Window.ContextMenu.IsOpen=false; Window.Close();
        }
    }

    internal sealed class NessiePreview : Viewbox
    {
        readonly NessieView pet=new NessieView();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(60) };
        public NessiePreview(string skinId="classic",string appearance="model3d") {
            pet.SkinId=skinId; pet.Appearance=appearance; Child=pet; Height=250; Stretch=Stretch.Uniform;
            timer.Tick+=delegate { pet.Pose(clock.Elapsed.TotalSeconds,"idle",-5,-1,""); };
            Loaded+=delegate { if(IsVisible) timer.Start(); }; Unloaded+=delegate { timer.Stop(); };
            IsVisibleChanged+=delegate { if(IsVisible) timer.Start(); else timer.Stop(); };
        }
    }
}
