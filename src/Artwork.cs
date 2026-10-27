using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ApexPing
{
    internal static class Art
    {
        public static SolidColorBrush Brush(string color) {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); b.Freeze(); return b;
        }
        public static readonly Brush White = Brush("#F3F1ED"), Muted = Brush("#89919D"), Panel = Brush("#171D26");
        public static void Text(DrawingContext dc, string text, Point center, double size, Brush brush, bool bold) {
            var ft = new FormattedText(text, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, brush, 1.0);
            dc.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
        }
        public static Point Polar(Point center, double radius, double degrees) {
            double a = degrees * Math.PI / 180; return new Point(center.X + Math.Cos(a) * radius, center.Y + Math.Sin(a) * radius);
        }
        public static Geometry Sector(Point center, double inner, double outer, double start, double end) {
            var g = new StreamGeometry();
            using (var c = g.Open()) {
                c.BeginFigure(Polar(center, inner, start), true, true);
                c.LineTo(Polar(center, outer, start), true, false);
                c.ArcTo(Polar(center, outer, end), new Size(outer, outer), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(Polar(center, inner, end), true, false);
                c.ArcTo(Polar(center, inner, start), new Size(inner, inner), 0, false, SweepDirection.Counterclockwise, true, false);
            }
            g.Freeze(); return g;
        }
        public static void Lines(DrawingContext dc, Pen pen, params double[] xy) {
            for (int i = 2; i < xy.Length; i += 2) dc.DrawLine(pen, new Point(xy[i - 2], xy[i - 1]), new Point(xy[i], xy[i + 1]));
        }
        static void Shape(DrawingContext dc, Brush brush, string path) { dc.DrawGeometry(brush,null,Geometry.Parse(path)); }
        public static void Icon(DrawingContext dc, int kind, Point center, double size, Brush brush) {
            dc.PushTransform(new TranslateTransform(center.X, center.Y));
            dc.PushTransform(new ScaleTransform(size / 32, size / 32));
            var p = new Pen(brush, 2.4) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Miter };
            switch (kind) {
                case 0: Shape(dc,brush,"M -13,-9 L -9,-13 0,-4 9,-13 13,-9 4,0 13,9 9,13 0,4 -9,13 -13,9 -4,0 Z"); break;
                case 1:
                    for(int i=-3;i<=3;i++) { double h=new double[]{5,10,6,15,9,11,5}[i+3]; dc.DrawRectangle(brush,null,new Rect(i*4.3-1.3,-h,2.6,h*2)); } break;
                case 2:
                    // A hand reaches down into the open box; these are fingers, not rising loot.
                    Shape(dc,brush,"M -11,3 L -1,7 -1,16 -11,12 Z M 1,7 L 11,3 11,12 1,16 Z");
                    Shape(dc,brush,"M 8,-17 L 12,-8 9,-7 8,0 Q 7,2 5,1 L 5,-6 3,-5 2,1 Q 1,3 -1,1 L 0,-5 -2,-4 -4,1 Q -5,2 -6,0 L -5,-6 -7,-4 -8,0 -10,-2 -9,-8 -12,-5 -14,-7 -9,-11 Z"); break;
                case 3:
                    Shape(dc,brush,"M 0,-16 L 7,-6 2,-8 2,-2 9,-11 4,-11 10,-15 16,-10 11,-11 6,2 2,-3 0,17 -2,-3 -6,2 -11,-11 -16,-10 -10,-15 -4,-11 -9,-11 -2,-2 -2,-8 -7,-6 Z"); break;
                case 4:
                    // The two curved approaches merge into one arrow over the ground ring.
                    dc.DrawEllipse(null,new Pen(brush,2),new Point(0,10),13,5);
                    Shape(dc,brush,"M -10,-15 C -5,-13 -2,-10 0,-7 C 2,-10 5,-13 10,-15 L 12,-11 C 7,-9 4,-6 3,-3 L 7,-3 0,9 -7,-3 -3,-3 C -4,-6 -7,-9 -12,-11 Z"); break;
                case 5:
                    dc.DrawEllipse(null,p,new Point(0,11),12,4);
                    Lines(dc,p,-8,-14,8,-14,8,-2,0,9,-8,-2,-8,-14);
                    Shape(dc,brush,"M -4,-10 L 4,-10 4,-2 0,3 -4,-2 Z"); break;
                case 6:
                    Shape(dc,brush,"M -6,-11 L 0,-17 6,-11 Z M -6,11 L 0,17 6,11 Z");
                    var eye=Geometry.Parse("M -15,0 Q 0,-15 15,0 Q 0,15 -15,0 Z");
                    dc.DrawGeometry(brush,null,new CombinedGeometry(GeometryCombineMode.Exclude,eye,new EllipseGeometry(new Point(0,0),5,5))); break;
                case 7:
                    var scanLines=new GeometryGroup();
                    for(int row=-17;row<17;row+=3) scanLines.Children.Add(new RectangleGeometry(new Rect(-18,row,36,2)));
                    dc.PushClip(scanLines);
                    dc.DrawEllipse(brush,null,new Point(3,-12),3,3);
                    Shape(dc,brush,"M 0,-8 L 6,-7 7,-1 13,0 12,3 4,2 2,-3 -2,3 4,6 2,13 -4,16 -6,13 -1,10 -1,7 -7,4 -6,-1 -10,-1 -12,-5 -9,-7 -8,-4 -4,-4 Z");
                    dc.Pop(); Lines(dc,p,-13,-10,-8,-10); Lines(dc,p,-15,-6,-13,-6); break;
                case 8:
                    dc.DrawGeometry(brush,null,new CombinedGeometry(GeometryCombineMode.Exclude,
                        Geometry.Parse("M 0,-13 L 9,0 0,13 -9,0 Z"),Geometry.Parse("M 0,-7 L 4,0 0,7 -4,0 Z"))); break;
                case 9: Lines(dc,p,0,-15,11,0,0,15,-11,0,0,-15); dc.DrawEllipse(brush,null,new Point(0,0),2.5,2.5); break;
            }
            dc.Pop(); dc.Pop();
        }
        public static BitmapSource LoadImage(string path) {
            if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path)) return null;
            try {
                var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = 256; bitmap.UriSource = new Uri(path, UriKind.Absolute); bitmap.EndInit(); bitmap.Freeze(); return bitmap;
            } catch (Exception ex) {
                if (ex is System.IO.IOException || ex is NotSupportedException || ex is System.IO.FileFormatException || ex is ArgumentException || ex is System.UnauthorizedAccessException) return null;
                throw;
            }
        }
        public static void Image(DrawingContext dc, BitmapSource image, Point center, double size) {
            double ratio = Math.Min(size / image.PixelWidth, size / image.PixelHeight);
            double w = image.PixelWidth * ratio, h = image.PixelHeight * ratio;
            dc.DrawImage(image, new Rect(center.X - w / 2, center.Y - h / 2, w, h));
        }
        public static void Wheel(DrawingContext dc, Point center, double scale, int selected, bool emote, BitmapSource[] images) {
            dc.PushTransform(new ScaleTransform(scale, scale, center.X, center.Y));
            // Broad transparent ring, fine radial dividers and a large open center.
            dc.DrawEllipse(Brush("#35101418"),null,center,174,174);
            for (int i = 0; i < 8; i++) {
                var color = Brush(Catalog.Pings[i].Color);
                var fill = i == selected ? Brush("#B0B77C22") : Brush("#63272A2C");
                dc.DrawGeometry(fill,null,Sector(center,83,174,-90+i*45-22.5,-90+i*45+22.5));
                dc.DrawLine(new Pen(Brush("#778D9298"),.8),Polar(center,83,-90+i*45-22.5),Polar(center,174,-90+i*45-22.5));
                Point location = Polar(center,130,-90+i*45);
                if (emote) {
                    if (images != null && images[i] != null) Image(dc, images[i], location, 44);
                    else Text(dc, Catalog.Emoji[i], location, 25, color, true);
                } else {
                    Icon(dc,i,location,32,color);
                }
                if (i == selected) dc.DrawGeometry(color,null,Sector(center,170,174,-90+i*45-22,-90+i*45+22));
            }
            dc.DrawEllipse(Brush("#30151A1D"),new Pen(Brush("#C0D6D9DA"),1.3),center,83,83);
            string label = selected < 0 ? "信号" : emote ? Catalog.EmoteNames[selected] : Catalog.Pings[selected].Name;
            Text(dc,label,new Point(center.X,center.Y-7),18,White,true);
            Text(dc,selected<0?"PING":emote?"EMOTE":Catalog.Pings[selected].English,new Point(center.X,center.Y+17),9,Muted,false);
            Text(dc,selected<0?"松开取消":"松开发送",new Point(center.X,center.Y+47),10,White,false);
            dc.Pop();
        }
    }

    internal sealed class IconView : FrameworkElement
    {
        readonly int kind; readonly Brush color;
        public IconView(int index, double size) { kind = index; color = Art.Brush(Catalog.Pings[index].Color); Width = Height = size; }
        protected override void OnRender(DrawingContext dc) { Art.Icon(dc, kind, new Point(Width/2,Height/2), Math.Min(Width,Height)*.78, color); }
    }
    internal sealed class WheelPreview : FrameworkElement
    {
        public int Selected = 2;
        public event Action<int> Pick;
        public WheelPreview() {
            Width = 380; Height = 380; Cursor = System.Windows.Input.Cursors.Hand;
            MouseMove += delegate(object sender, System.Windows.Input.MouseEventArgs e) {
                var pt = e.GetPosition(this); Selected = WheelMath.Select(pt.X-190,pt.Y-190,83); InvalidateVisual();
            };
            MouseLeave += delegate { Selected = -1; InvalidateVisual(); };
            MouseLeftButtonUp += delegate { if (Selected >= 0 && Pick != null) Pick(Selected); };
        }
        protected override void OnRender(DrawingContext dc) {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0,0,Width,Height));
            Art.Wheel(dc,new Point(190,190),1,Selected,false,null);
        }
    }
}
