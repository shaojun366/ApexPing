using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace ApexPing
{
    internal sealed class Marker
    {
        public int Kind;
        public bool Emote, Badge;
        public Point Point;
        public double Born;
    }
    internal sealed class OverlaySurface : FrameworkElement
    {
        public readonly List<Marker> Markers = new List<Marker>();
        public Settings Settings;
        public BitmapSource[] Images;
        public bool WheelVisible, Emote, Badge;
        public int Selected = -1;
        public Point Center;
        public double Now;
        protected override void OnRender(DrawingContext dc) {
            foreach (var marker in Markers) {
                double age = Now - marker.Born;
                double duration = Settings.GetMarkerDuration(marker.Badge);
                double opacity = duration == 0 ? 1 : WheelMath.Clamp((duration - age) / .4, 0, 1);
                double enter = WheelMath.Clamp(age / .22, 0, 1);
                double scale = Settings.Scale * (.72 + .28 * (1 - Math.Pow(1-enter, 3)));
                dc.PushOpacity(opacity);
                dc.PushTransform(new ScaleTransform(scale, scale, marker.Point.X, marker.Point.Y));
                if (marker.Badge) {
                    BadgeArt.Marker(dc, marker.Kind, marker.Point, age);
                    dc.Pop(); dc.Pop(); continue;
                }
                var color = Art.Brush(Catalog.Pings[marker.Kind].Color);
                double ripple = 14 + Math.Min(age / .65, 1) * 35;
                dc.PushOpacity(Math.Max(0, 1 - age / .65) * .8);
                dc.DrawEllipse(null, new Pen(color, 2), marker.Point, ripple, ripple * .35); dc.Pop();
                dc.DrawEllipse(null,new Pen(color,1.5),marker.Point,8,3);
                var head = new Point(WheelMath.Clamp(marker.Point.X,49,Math.Max(49,ActualWidth-49)),WheelMath.Clamp(marker.Point.Y-64-6*Math.Sin(Math.Min(age,1)*Math.PI),38,Math.Max(38,ActualHeight-49)));
                dc.DrawLine(new Pen(Art.Brush("#80080B10"),3),marker.Point,new Point(head.X,head.Y+18));
                dc.DrawLine(new Pen(color,1),marker.Point,new Point(head.X,head.Y+18));
                if (marker.Emote) {
                    dc.DrawEllipse(Art.Brush("#D0141B25"),new Pen(color,1),head,30,30);
                    if (Images != null && Images[marker.Kind] != null) Art.Image(dc,Images[marker.Kind],head,48);
                    else Art.Text(dc,Catalog.Emoji[marker.Kind],head,28,color,true);
                } else {
                    Art.Icon(dc,marker.Kind,new Point(head.X+1,head.Y+2),34,Art.Brush("#BF080B10"));
                    Art.Icon(dc,marker.Kind,head,32,color);
                }
                string label = marker.Emote ? Catalog.EmoteNames[marker.Kind] : Catalog.Pings[marker.Kind].Name;
                Point labelCenter = new Point(head.X, head.Y-27);
                dc.DrawRectangle(Art.Brush("#9A13191D"),null,new Rect(labelCenter.X-43,labelCenter.Y-10,86,20));
                Art.Text(dc,label,labelCenter,10,Art.White,true);
                dc.Pop(); dc.Pop();
            }
            if (WheelVisible) {
                if (Badge) BadgeArt.Wheel(dc, Center, Settings.WheelScale, Selected);
                else Art.Wheel(dc, Center, Settings.WheelScale, Selected, Emote, Images);
            }
        }
    }

    internal sealed class OverlayWindow : Window
    {
        public readonly OverlaySurface Surface;
        public readonly Forms.Screen Screen;
        public double DpiScale = 1;
        public IntPtr Handle;
        public OverlayWindow(Forms.Screen screen, Settings settings, BitmapSource[] images) {
            Screen = screen; Surface = new OverlaySurface { Settings = settings, Images = images };
            Title = "ApexPing Overlay"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false;
            Topmost = true; Focusable = false; IsHitTestVisible = false; Content = Surface;
            uint dx, dy;
            if (Native.GetDpiForMonitor(Native.MonitorFromPoint(new Native.Point(screen.Bounds.Left+1, screen.Bounds.Top+1),2),0,out dx,out dy) == 0) DpiScale = dx / 96.0;
            Width = screen.Bounds.Width / DpiScale; Height = screen.Bounds.Height / DpiScale;
            Left = screen.Bounds.Left / DpiScale; Top = screen.Bounds.Top / DpiScale;
            Handle = new WindowInteropHelper(this).EnsureHandle();
            long styles = Native.GetWindowLongPtr(Handle,-20).ToInt64();
            Native.SetWindowLongPtr(Handle,-20,new IntPtr(styles | 0x20 | 0x80 | 0x08000000));
            HwndSource.FromHwnd(Handle).AddHook(WndProc);
        }
        IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) {
            if (msg == 0x84) { handled = true; return new IntPtr(-1); }
            if (msg == 0x21) { handled = true; return new IntPtr(3); }
            return IntPtr.Zero;
        }
        public void Reveal() {
            if (!IsVisible) Show();
            var b = Screen.Bounds;
            Native.SetWindowPos(Handle,new IntPtr(-1),b.Left,b.Top,b.Width,b.Height,0x0010 | 0x0040);
        }
        public Point Local(Native.Point pt) { return PointFromScreen(new Point(pt.X,pt.Y)); }
    }

    internal sealed class OverlayManager : IDisposable
    {
        readonly List<OverlayWindow> windows = new List<OverlayWindow>();
        readonly DispatcherTimer timer;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Settings settings;
        readonly Action<int> play;
        BitmapSource[] images;
        OverlayWindow wheel;
        Native.Point origin;
        bool activeEmote, activeBadge;
        public event Action<int> BadgeSelected;
        double wheelStarted, lastTapAt = double.NegativeInfinity;
        Native.Point lastTapPoint;
        Marker lastTapMarker;
        OverlayWindow lastTapWindow;
        public OverlayManager(Settings settings, Action<int> play) {
            this.settings = settings; this.play = play;
            ReloadImages();
            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            timer.Tick += delegate { Tick(); };
            Rebuild();
        }
        public void Rebuild() {
            Clear();
            foreach (var window in windows) window.Close();
            windows.Clear();
            foreach (var screen in Forms.Screen.AllScreens) windows.Add(new OverlayWindow(screen,settings,images));
        }
        public BitmapSource[] Images { get { return images; } }
        internal IEnumerable<OverlayWindow> Windows { get { return windows; } }
        public void ReloadImages() {
            images = settings.EmoteImages.Select(Art.LoadImage).ToArray();
            foreach (var w in windows) w.Surface.Images = images;
        }
        OverlayWindow At(Native.Point pt) {
            var screen = Forms.Screen.FromPoint(new System.Drawing.Point(pt.X,pt.Y));
            return windows.FirstOrDefault(w => w.Screen.DeviceName == screen.DeviceName) ?? windows[0];
        }
        public void Gesture(GestureEvent e) {
            if (e.Phase == "begin") {
                CancelWheel(); wheel = At(e.Origin); origin = e.Origin; activeEmote = e.Emote; activeBadge = e.Badge;
                wheel.Reveal(); var local = wheel.Local(origin); double radius = 178*settings.WheelScale;
                wheel.Surface.Center = new Point(WheelMath.Clamp(local.X,radius,Math.Max(radius,wheel.ActualWidth-radius)), WheelMath.Clamp(local.Y,radius,Math.Max(radius,wheel.ActualHeight-radius)));
                wheelStarted=clock.Elapsed.TotalSeconds;
                wheel.Surface.WheelVisible = false; wheel.Surface.Emote = e.Emote; wheel.Surface.Badge = e.Badge; wheel.Surface.Selected = -1;
                StartRendering(); wheel.Surface.InvalidateVisual();
            } else if (e.Phase == "cancel") { CancelWheel(); lastTapAt=double.NegativeInfinity; }
            else if (wheel != null) {
                int selection = WheelMath.Select((e.Position.X-origin.X)/wheel.DpiScale,(e.Position.Y-origin.Y)/wheel.DpiScale,83*settings.WheelScale,activeBadge ? 3 : 8);
                wheel.Surface.Selected = selection;
                if(e.Moved) wheel.Surface.WheelVisible=true;
                wheel.Surface.InvalidateVisual();
                if (e.Phase == "end") {
                    int result = activeBadge
                        ? WheelMath.ReleaseBadgeSelection(selection,e.Moved,e.Elapsed,settings.BadgeIndex)
                        : WheelMath.ReleaseSelection(selection,e.Moved,activeEmote,e.Elapsed);
                    bool quick=result==Catalog.Go && !e.Moved && !activeEmote && !activeBadge;
                    double scale=wheel.DpiScale;
                    CancelWheel();
                    if(quick) {
                        double dx=origin.X-lastTapPoint.X,dy=origin.Y-lastTapPoint.Y;
                        bool twice=WheelMath.IsDoubleTap((clock.Elapsed.TotalSeconds-lastTapAt)*1000,Math.Sqrt(dx*dx+dy*dy)/scale);
                        if(twice) {
                            if(lastTapWindow!=null) lastTapWindow.Surface.Markers.Remove(lastTapMarker);
                            Ping(Catalog.Enemy,false,origin); lastTapAt=double.NegativeInfinity;
                        } else {
                            lastTapMarker=Ping(Catalog.Go,false,origin); lastTapWindow=At(origin);
                            lastTapAt=clock.Elapsed.TotalSeconds; lastTapPoint=origin;
                        }
                    } else {
                        lastTapAt=double.NegativeInfinity;
                        if(result>=0) {
                            if(activeBadge) {
                                ThrowBadge(result,origin);
                                settings.BadgeIndex=result;
                                if(BadgeSelected!=null) BadgeSelected(result);
                            } else Ping(result,activeEmote,origin);
                        }
                    }
                }
            }
        }
        public Marker Ping(int index, bool emote, Native.Point pt) {
            if (settings.KeepLast) foreach(var w in windows) w.Surface.Markers.RemoveAll(m => !m.Badge);
            var window = At(pt); window.Reveal();
            MakeMarkerRoom(false);
            var marker=new Marker { Kind=index,Emote=emote,Point=window.Local(pt),Born=clock.Elapsed.TotalSeconds };
            window.Surface.Markers.Add(marker);
            play(index); StartRendering(); Tick(); return marker;
        }
        public Marker ThrowBadge(int index, Native.Point pt) {
            if(index<0 || index>=Catalog.BadgeIds.Length) throw new ArgumentOutOfRangeException("index");
            var window=At(pt); window.Reveal();
            MakeMarkerRoom(true);
            var local=window.Local(pt);
            // Reserve the full landing and throw arc, including at screen corners.
            double marginX=110*settings.Scale, marginTop=230*settings.Scale, marginBottom=42*settings.Scale;
            local=new Point(WheelMath.Clamp(local.X,marginX,Math.Max(marginX,window.ActualWidth-marginX)),
                WheelMath.Clamp(local.Y,marginTop,Math.Max(marginTop,window.ActualHeight-marginBottom)));
            var marker=new Marker { Kind=index,Badge=true,Point=local,Born=clock.Elapsed.TotalSeconds };
            window.Surface.Markers.Add(marker); StartRendering(); Tick(); return marker;
        }
        public void PreviewBadge(int index) { Native.Point pt; Native.GetCursorPos(out pt); ThrowBadge(index,pt); }
        public void Preview(int index, bool emote) { Native.Point pt; Native.GetCursorPos(out pt); Ping(index,emote,pt); }
        void MakeMarkerRoom(bool badge) {
            // Bound each category across every monitor. New signals cannot evict a permanent badge.
            var markers=windows.SelectMany(w=>w.Surface.Markers).Where(m=>m.Badge==badge).OrderBy(m=>m.Born).ToArray();
            foreach(var marker in markers.Take(Math.Max(0,markers.Length-15)))
                foreach(var window in windows) window.Surface.Markers.Remove(marker);
        }
        public void RefreshSettings() { timer.Start(); Tick(); }
        void StartRendering() {
            // A new gesture must not inherit the slower stationary-marker cadence.
            timer.Stop(); timer.Interval=TimeSpan.FromMilliseconds(16); timer.Start();
        }
        void CancelWheel() { if (wheel != null) { wheel.Surface.WheelVisible = false; wheel.Surface.InvalidateVisual(); wheel = null; } }
        void Tick() {
            double now = clock.Elapsed.TotalSeconds; bool any = wheel!=null;
            double nextTickMilliseconds = wheel!=null ? 16 : 250;
            if(wheel!=null && now-wheelStarted>=.14) wheel.Surface.WheelVisible=true;
            foreach (var window in windows) {
                var surface = window.Surface; surface.Now = now;
                surface.Markers.RemoveAll(m => settings.GetMarkerDuration(m.Badge)>0 && now-m.Born>=settings.GetMarkerDuration(m.Badge));
                bool content = surface.WheelVisible || surface.Markers.Count > 0;
                if (content) {
                    foreach(var marker in surface.Markers) {
                        double age=now-marker.Born, duration=settings.GetMarkerDuration(marker.Badge);
                        // Throw, bounce, and scanning animations are all complete by 1.2 seconds.
                        if(age<1.2) { any=true; nextTickMilliseconds=16; }
                        if(duration>0) {
                            any=true;
                            // Wake at the start of the fade, even if it falls between slow ticks.
                            double untilFade=(duration-age-.4)*1000;
                            nextTickMilliseconds=Math.Min(nextTickMilliseconds,Math.Max(16,untilFade));
                        }
                    }
                    surface.InvalidateVisual();
                }
                else if (window.IsVisible && window!=wheel) window.Hide();
            }
            if (!any) timer.Stop();
            else timer.Interval=TimeSpan.FromMilliseconds(nextTickMilliseconds);
        }
        public void Clear() {
            CancelWheel(); lastTapAt=double.NegativeInfinity; if (timer != null) timer.Stop();
            foreach (var w in windows) { w.Surface.Markers.Clear(); w.Hide(); }
        }
        public void ClearBadges() {
            foreach(var window in windows) window.Surface.Markers.RemoveAll(m=>m.Badge);
            RefreshSettings();
        }
        public void Dispose() { Clear(); foreach (var w in windows) w.Close(); windows.Clear(); }
    }
}
