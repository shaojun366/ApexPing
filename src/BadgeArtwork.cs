using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ApexPing
{
    internal static class BadgeArt
    {
        static readonly BitmapSource[] images = Catalog.BadgeIds.Select(id =>
            Art.LoadImage(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"badges",id+".png"))).ToArray();
        public static bool HasGameImages { get { return images.All(i=>i!=null); } }

        public static void Icon(DrawingContext dc, int index, Point center, double size) {
            if(images[index]!=null) { Art.Image(dc,images[index],center,size); return; }
            // Source-only builds remain usable without local game assets.
            var color=Art.Brush(Catalog.BadgeColors[index]);
            dc.PushTransform(new TranslateTransform(center.X,center.Y));
            dc.PushTransform(new ScaleTransform(size/100,size/100));
            dc.DrawGeometry(Art.Brush("#E2171D26"),new Pen(color,2),Geometry.Parse("M 0,-42 L 34,-22 30,18 0,44 -30,18 -34,-22 Z"));
            Art.Lines(dc,new Pen(color,4),-18,16,0,-24,18,16,9,13,0,-6,-9,13,-18,16);
            if(index>0) {
                Art.Lines(dc,new Pen(color,3),-31,-7,-44,-22,-42,7,-29,22);
                Art.Lines(dc,new Pen(color,3),31,-7,44,-22,42,7,29,22);
            }
            if(index==2) Art.Lines(dc,new Pen(color,3),-24,-27,-30,-47,0,-35,30,-47,24,-27);
            dc.Pop(); dc.Pop();
        }

        public static void Wheel(DrawingContext dc, Point center, double scale, int selected) {
            dc.PushTransform(new ScaleTransform(scale,scale,center.X,center.Y));
            dc.DrawEllipse(Art.Brush("#35101418"),null,center,174,174);
            for(int i=0;i<3;i++) {
                double start=-150+i*120, end=start+120;
                var color=Art.Brush(Catalog.BadgeColors[i]);
                dc.PushOpacity(i==selected ? .36 : .13);
                dc.DrawGeometry(color,null,Art.Sector(center,83,174,start,end)); dc.Pop();
                dc.DrawLine(new Pen(Art.Brush("#778D9298"),.8),Art.Polar(center,83,start),Art.Polar(center,174,start));
                Point at=Art.Polar(center,128,-90+i*120);
                Icon(dc,i,new Point(at.X,at.Y-7),61);
                Art.Text(dc,Catalog.BadgeNames[i],new Point(at.X,at.Y+32),11,Art.White,true);
                if(i==selected) dc.DrawGeometry(color,null,Art.Sector(center,170,174,start+1,end-1));
            }
            dc.DrawEllipse(Art.Brush("#C0151A1D"),new Pen(Art.Brush("#C0D6D9DA"),1.3),center,83,83);
            Art.Text(dc,selected<0 ? "徽章投掷" : Catalog.BadgeNames[selected]+"徽章",new Point(center.X,center.Y-12),17,Art.White,true);
            Art.Text(dc,selected<0 ? "HOLOSPRAY" : Catalog.BadgeEnglish[selected],new Point(center.X,center.Y+14),9,Art.Muted,false);
            Art.Text(dc,selected<0 ? "松开取消" : "松开投掷",new Point(center.X,center.Y+44),10,Art.White,false);
            dc.Pop();
        }

        public static void Marker(DrawingContext dc, int index, Point ground, double age) {
            var color=Art.Brush(Catalog.BadgeColors[index]);
            double t=WheelMath.Clamp(age/.45,0,1), arc=Math.Sin(t*Math.PI)*48;
            double bounce=age>.45 && age<.8 ? Math.Sin((age-.45)/.35*Math.PI)*6 : 0;
            var head=new Point(ground.X-25*(1-t),ground.Y-102-arc-bounce);
            dc.PushOpacity(.18);
            var beam=new StreamGeometry();
            using(var g=beam.Open()) {
                g.BeginFigure(new Point(ground.X-10,ground.Y-2),true,true);
                g.LineTo(new Point(head.X-54,head.Y-42),true,false);
                g.LineTo(new Point(head.X+54,head.Y-42),true,false);
                g.LineTo(new Point(ground.X+10,ground.Y-2),true,false);
            }
            dc.DrawGeometry(new LinearGradientBrush(((SolidColorBrush)color).Color,Colors.Transparent,90),null,beam);
            dc.Pop();
            dc.DrawEllipse(Art.Brush("#C00C1118"),new Pen(color,1.5),ground,36,9);
            dc.DrawEllipse(null,new Pen(color,.8),ground,27,5);
            dc.PushOpacity(Math.Max(0,1-age/.7)*.7);
            dc.DrawEllipse(null,new Pen(color,1.4),ground,36+age*60,9+age*15); dc.Pop();
            dc.PushTransform(new RotateTransform(-16*(1-t),head.X,head.Y));
            Icon(dc,index,head,146);
            // Very subtle scanning highlight, confined to the emblem.
            dc.PushOpacity(.12*Math.Max(0,1-age/1.2));
            dc.DrawLine(new Pen(Art.White,1),new Point(head.X-43,head.Y-35+t*65),new Point(head.X+43,head.Y-35+t*65)); dc.Pop();
            dc.Pop();
            var label=new Point(ground.X,ground.Y+23);
            dc.DrawRoundedRectangle(Art.Brush("#D0131922"),null,new Rect(label.X-46,label.Y-10,92,20),3,3);
            Art.Text(dc,Catalog.BadgeNames[index]+"徽章",label,11,color,true);
        }
    }

    internal sealed class BadgeView : FrameworkElement
    {
        readonly int index;
        public BadgeView(int index, double size) { this.index=index; Width=Height=size; }
        protected override void OnRender(DrawingContext dc) { BadgeArt.Icon(dc,index,new Point(Width/2,Height/2),Math.Min(Width,Height)); }
    }
}
