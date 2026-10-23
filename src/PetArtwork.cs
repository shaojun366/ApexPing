using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace ApexPing
{
    internal sealed class NessieMesh
    {
        public Point3D[] Points;
        public Vector3D[] Normals;
        public Point[] UV;
        public float[][] Weights;
        public Int32Collection Indices;
        public BitmapSource Texture;
        public static readonly NessieMesh Shared=Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pets","nessie"));
        internal static NessieMesh Load(string folder) {
            try {
                string file=Path.Combine(folder,"nessie.mesh");
                if(!File.Exists(file)) return null;
                var result=new NessieMesh();
                using(var reader=new BinaryReader(File.OpenRead(file))) {
                    if(reader.ReadUInt32()!=0x5445504E || reader.ReadUInt32()!=1) return null;
                    int count=reader.ReadInt32(), indices=reader.ReadInt32();
                    if(count<3 || count>50000 || indices<3 || indices>300000 || indices%3!=0) return null;
                    if(reader.BaseStream.Length!=16L+count*52L+indices*4L) return null;
                    result.Points=new Point3D[count]; result.Normals=new Vector3D[count]; result.UV=new Point[count]; result.Weights=new float[count][];
                    for(int i=0;i<count;i++) {
                        var values=new float[13];
                        for(int j=0;j<values.Length;j++) {
                            float value=reader.ReadSingle();
                            if(float.IsNaN(value) || float.IsInfinity(value) || Math.Abs(value)>16) return null;
                            values[j]=value;
                        }
                        result.Points[i]=new Point3D(values[0],values[1],values[2]);
                        result.Normals[i]=new Vector3D(values[3],values[4],values[5]);
                        result.UV[i]=new Point(values[6],values[7]);
                        result.Weights[i]=new [] {values[8],values[9],values[10],values[11],values[12]};
                        foreach(float weight in result.Weights[i]) if(weight<0 || weight>1.001) return null;
                    }
                    result.Indices=new Int32Collection(indices);
                    for(int i=0;i<indices;i++) { int index=reader.ReadInt32(); if(index<0 || index>=count) return null; result.Indices.Add(index); }
                    result.Indices.Freeze();
                }
                string texture=Path.Combine(folder,"nessie.png");
                if(!File.Exists(texture)) return null;
                var bitmap=new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption=BitmapCacheOption.OnLoad;
                bitmap.UriSource=new Uri(texture,UriKind.Absolute); bitmap.EndInit(); bitmap.Freeze();
                result.Texture=bitmap; return result;
            } catch(Exception ex) {
                if(ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is System.IO.FileFormatException || ex is ArgumentException) return null;
                throw;
            }
        }
    }

    internal sealed class NessieView : Grid
    {
        readonly TranslateTransform lift=new TranslateTransform();
        readonly RotateTransform tilt=new RotateTransform(0,120,170);
        readonly ScaleTransform chew=new ScaleTransform(1,1,120,225);
        readonly PetDecoration decoration=new PetDecoration();
        readonly NessieFallback fallback=new NessieFallback { Width=240,Height=250 };
        readonly NessieSticker sticker=new NessieSticker();
        readonly NessieModelView model=new NessieModelView();
        readonly Grid creature=new Grid { Width=240,Height=250 };
        string appearance="model3d";
        double lastPoseTime=double.NaN;
        public bool UsesGameModel { get { return appearance=="model3d" && model.HasModel; } }
        public bool UsesStickerImage { get { return !UsesGameModel && sticker.HasImage; } }
        public NessieView() {
            Width=240; Height=250; ClipToBounds=false;
            Children.Add(decoration);
            // Original project drawing is only a recovery view when local sticker assets are unavailable.
            creature.Children.Add(fallback); creature.Children.Add(sticker);
            var motion=new TransformGroup(); motion.Children.Add(chew); motion.Children.Add(tilt); motion.Children.Add(lift); creature.RenderTransform=motion;
            Children.Add(creature);
            Children.Add(model);
            Children.Add(decoration.Foreground);
            SkinId="classic";
        }
        public void Pose(double now, string state, double facing, double reactionAge, string message) {
            if(UsesGameModel) {
                model.Pose(now,state,facing,reactionAge);
                decoration.Update(now,state,reactionAge,message,model.HopPixels,model.FacesRight,model.Mouth);
                return;
            }
            bool walking=state=="walk", dragging=state=="drag", sleeping=state=="sleep",eating=state=="eat";
            bool touch=state=="pat" || state=="tickle" || state=="tailwag";
            double hop=!eating && !touch && reactionAge>=0 && reactionAge<.75 ? Math.Sin(reactionAge/.75*Math.PI)*24 : 0;
            if(state=="jump") hop=reactionAge>.18 && reactionAge<.95 ? Math.Sin((reactionAge-.18)/.77*Math.PI)*34 : 0;
            double sway=Math.Sin(now*(walking ? 6.3 : 1.8));
            double liftTarget=-hop+(walking ? -(1+Math.Sin(now*12.6))*1.1 : Math.Sin(now*1.8)*.8);
            double tiltTarget=dragging ? Math.Sin(now*4)*5 : walking ? sway*1.3 : sleeping ? -5 : 0;
            double bite=eating && reactionAge>.55 && reactionAge<2.25 ? Math.Sin(reactionAge*19) : 0;
            double breathing=Math.Sin(now*(sleeping ? 1.2 : 2));
            double scaleY=1+bite*.035+breathing*.009,scaleX=1-bite*.02-breathing*.004;
            if(state=="tickle" && reactionAge>=0 && reactionAge<2.5) {
                double envelope=Math.Min(1,reactionAge/.2)*Math.Min(1,(2.5-reactionAge)/.4);
                tiltTarget=Math.Sin(reactionAge*14)*3.5*envelope;
            } else if(state=="jump") {
                double squat=reactionAge>=0 && reactionAge<.18 ? Math.Sin(reactionAge/.18*Math.PI) : 0;
                double landing=reactionAge>.95 && reactionAge<1.22 ? Math.Sin((reactionAge-.95)/.27*Math.PI) : 0;
                double squash=(squat+landing)*.08;
                scaleY-=squash; scaleX+=squash*.5;
            }
            double blend=double.IsNaN(lastPoseTime) ? 1 : 1-Math.Exp(-WheelMath.Clamp(now-lastPoseTime,0,.1)*12);
            lastPoseTime=now;
            lift.Y+=(liftTarget-lift.Y)*blend; tilt.Angle+=(tiltTarget-tilt.Angle)*blend;
            chew.ScaleY+=(scaleY-chew.ScaleY)*blend; chew.ScaleX+=(scaleX-chew.ScaleX)*blend;
            sticker.Face(facing);
            sticker.Pose(now,state,reactionAge);
            fallback.Sleeping=sleeping; fallback.Facing=facing; fallback.InvalidateVisual();
            bool facesRight=sticker.HasImage ? sticker.FacingRight : facing < -15;
            Point mouth=sticker.HasImage ? sticker.Mouth : new Point(facesRight ? 175 : 65,95);
            mouth=creature.RenderTransform.Transform(mouth);
            decoration.Update(now,state,reactionAge,message,hop,facesRight,mouth);
        }
        public string SkinId {
            get { return sticker.SkinId; }
            set {
                sticker.SkinId=value;
                sticker.Visibility=sticker.HasImage ? Visibility.Visible : Visibility.Collapsed;
                fallback.Visibility=sticker.HasImage ? Visibility.Collapsed : Visibility.Visible;
                UpdateAppearance();
                fallback.InvalidateVisual();
            }
        }
        public string Appearance {
            get { return appearance; }
            set {
                string next=PetAppearances.Ids[PetAppearances.IndexOf(value)];
                if(next!=appearance) lastPoseTime=double.NaN;
                appearance=next; UpdateAppearance();
            }
        }
        void UpdateAppearance() {
            model.Visibility=UsesGameModel ? Visibility.Visible : Visibility.Collapsed;
            creature.Visibility=UsesGameModel ? Visibility.Collapsed : Visibility.Visible;
        }
        public bool HitCreature(Point point) {
            return InteractionRegion(point)!=null;
        }
        public string InteractionRegion(Point point) {
            if(UsesGameModel) return model.InteractionRegion(point);
            var inverse=creature.RenderTransform.Inverse;
            if(inverse==null) return null;
            Point local=inverse.Transform(point);
            return sticker.HasImage ? sticker.InteractionRegion(local) : fallback.InteractionRegion(local);
        }
    }

    internal sealed class PetDecoration : FrameworkElement
    {
        public readonly PetForeground Foreground=new PetForeground();
        double hop;
        public void Update(double now,string state,double age,string message,double hop,bool facesRight,Point mouth) {
            this.hop=hop; Foreground.Now=now; Foreground.State=state; Foreground.Age=age; Foreground.Message=message; Foreground.FacesRight=facesRight; Foreground.Mouth=mouth;
            InvalidateVisual(); Foreground.InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc) {
            dc.DrawEllipse(Art.Brush("#23000000"),null,new Point(120,231),58-hop*.5,10-hop*.07);
        }
    }
    internal sealed class PetForeground : FrameworkElement
    {
        public double Now,Age=-1;
        public bool FacesRight;
        public Point Mouth=new Point(65,95);
        public string State="idle",Message="";
        protected override void OnRender(DrawingContext dc) {
            if(State=="eat" && Age>=0 && Age<2.5) {
                DrawEating(dc);
                return;
            }
            double end=State=="wave" ? 3 : State=="dance" ? 4.5 : State=="jump" ? 1.6 : 2.5;
            if(Age>=0 && Age<end) {
                dc.PushOpacity(Math.Min(1,Age/.12)*Math.Min(1,(end-Age)*2));
                double bubbleWidth=WheelMath.Clamp((Message ?? "").Length*12+28,58,160);
                dc.DrawRoundedRectangle(Art.Brush("#F01C2930"),new Pen(Art.Brush("#608CCAAC"),1),new Rect(120-bubbleWidth/2,2,bubbleWidth,30),12,12);
                Art.Text(dc,Message,new Point(120,17),12,Art.White,true);
                string symbol=State=="dance" || State=="tickle" ? "♪" : State=="wave" || State=="tailwag" || State=="jump" ? "✦" : "♥";
                Brush color=State=="pat" ? Art.Brush("#FFB5C5") : State=="tickle" || State=="tailwag" || State=="jump" ? Art.Brush("#FFE39A") : Art.Brush("#FFB5C5");
                for(int i=0;i<3;i++) Art.Text(dc,symbol,new Point(71+i*46,70-Math.Min(Age,2)*13+Math.Sin(Now*4+i)*3),13+i%2*4,color,true);
                dc.Pop();
                if(State=="jump" && Age>.95 && Age<1.35) {
                    double landing=(Age-.95)/.4;
                    dc.PushOpacity((1-landing)*.65);
                    dc.DrawEllipse(null,new Pen(Art.Brush("#FFE39A"),2),new Point(120,231),28+landing*38,4+landing*5);
                    dc.Pop();
                }
            } else if(State=="sleep") {
                Art.Text(dc,"z Z",new Point(170,61+Math.Sin(Now)*3),17,Art.Brush("#C3D8D1"),true);
            }
        }
        void DrawEating(DrawingContext dc) {
            if(Age<.45) {
                double progress=Age/.45;
                dc.PushOpacity(1-progress);
                dc.DrawEllipse(null,new Pen(Art.Brush("#99D8FF"),3),new Point(120,225),28+progress*65,5+progress*13);
                dc.Pop();
            }
            dc.PushOpacity(Math.Min(1,Age/.12)*Math.Min(1,(2.5-Age)*3));
            string sound=Age<1 ? "啊呜…" : Message;
            double bubbleWidth=WheelMath.Clamp((sound ?? "").Length*12+28,58,160);
            dc.DrawRoundedRectangle(Art.Brush("#F01C2930"),new Pen(Art.Brush("#608CCAAC"),1),new Rect(120-bubbleWidth/2,2,bubbleWidth,30),12,12);
            Art.Text(dc,sound,new Point(120,17),12,Art.White,true);
            dc.Pop();
            if(Age<1) {
                double progress=Math.Min(1,Age/.85),size=1-progress*.9;
                double startX=WheelMath.Clamp(Mouth.X+(FacesRight ? 65 : -65),18,222);
                double x=startX+(Mouth.X-startX)*progress,y=Mouth.Y+43*(1-progress);
                dc.PushOpacity(1-Math.Max(0,(progress-.65)/.35));
                dc.PushTransform(new RotateTransform(-18+progress*45,x,y));
                dc.PushTransform(new ScaleTransform(size,size,x,y));
                dc.DrawRoundedRectangle(Brushes.White,new Pen(Art.Brush("#6D9BAE"),1.5),new Rect(x-14,y-19,28,38),3,3);
                Art.Lines(dc,new Pen(Art.Brush("#91B3BF"),2),x-8,y-7,x+7,y-7);
                Art.Lines(dc,new Pen(Art.Brush("#91B3BF"),2),x-8,y,x+7,y);
                Art.Lines(dc,new Pen(Art.Brush("#91B3BF"),2),x-8,y+7,x+3,y+7);
                dc.Pop(); dc.Pop(); dc.Pop();
            }
            if(Age>.65 && Age<2.15) {
                for(int i=0;i<4;i++) {
                    double phase=(Age*1.6+i*.22)%1;
                    dc.PushOpacity(1-phase);
                    dc.DrawEllipse(Art.Brush("#FFF1BB"),null,new Point(Mouth.X+(FacesRight ? 1 : -1)*phase*(17+i*4),Mouth.Y+phase*35),2,2);
                    dc.Pop();
                }
            }
        }
    }
    internal sealed class NessieFallback : FrameworkElement
    {
        public bool Sleeping;
        public double Facing;
        public string SkinId="classic";
        static readonly Geometry Tail=Geometry.Parse("M 164,172 C 190,174 212,169 226,155 C 226,190 207,205 172,202 Z");
        static readonly Geometry Body=Geometry.Parse("M 57,82 C 57,65 69,56 84,58 C 102,60 109,76 101,93 C 94,108 92,122 97,137 C 112,136 129,137 144,142 C 171,147 185,164 184,183 C 182,205 158,214 119,211 C 84,209 64,199 60,183 C 55,167 61,152 78,145 C 72,126 73,109 68,98 C 60,95 57,90 57,82 Z");
        static readonly Geometry Belly=Geometry.Parse("M 75,100 C 86,103 93,101 96,97 C 88,121 91,135 104,145 C 118,151 139,154 150,167 C 166,187 151,203 121,204 C 95,203 79,194 72,180 C 87,190 98,188 100,177 C 83,159 77,130 75,100 Z");
        static readonly Geometry Fin=Geometry.Parse("M 91,180 C 77,182 61,193 53,207 C 50,213 66,219 84,213 C 99,207 109,195 111,186 Z");
        static readonly Geometry Crown=Geometry.Parse("M 68,59 L 64,43 L 72,48 L 79,38 L 85,48 L 95,43 L 91,61 Z");
        static readonly Brush[] Main={ Art.Brush("#84BD6F"),Art.Brush("#66B8CA"),Art.Brush("#E7A0B3"),Art.Brush("#E9C45B"),Art.Brush("#8267B1") };
        static readonly Brush[] Shade={ Art.Brush("#5E9658"),Art.Brush("#39879B"),Art.Brush("#BD718E"),Art.Brush("#B99034"),Art.Brush("#574681") };
        static readonly Brush[] Accent={ Art.Brush("#5D9C8F"),Art.Brush("#D5F4FF"),Art.Brush("#FFDAE5"),Art.Brush("#FFF2A8"),Art.Brush("#C7A9FF") };
        static readonly Pen WhiteEdge=new Pen(Brushes.White,8);
        static readonly Pen InkEdge=new Pen(Art.Brush("#31504C"),2.7);
        static NessieFallback() { WhiteEdge.Freeze(); InkEdge.Freeze(); }
        static void Sticker(DrawingContext dc,Brush fill,Geometry shape) {
            dc.DrawGeometry(fill,WhiteEdge,shape);
            dc.DrawGeometry(null,InkEdge,shape);
        }
        public bool HitCreature(Point point) {
            if(Facing < -15) point.X=240-point.X;
            return Body.FillContains(point) || Tail.FillContains(point) || Fin.FillContains(point);
        }
        public string InteractionRegion(Point point) {
            if(!HitCreature(point)) return null;
            if(Facing < -15) point.X=240-point.X;
            return point.Y<113 ? "head" : Tail.FillContains(point) && point.X>180 ? "tail" : "body";
        }
        protected override void OnRender(DrawingContext dc) {
            // Never substitute recolors for a missing costume asset.
            int skin=0;
            if(Facing < -15) dc.PushTransform(new ScaleTransform(-1,1,120,0));
            Sticker(dc,Shade[skin],Tail);
            dc.DrawEllipse(Shade[skin],InkEdge,new Point(151,199),24,13);
            Sticker(dc,Main[skin],Body);
            dc.DrawGeometry(Art.Brush("#F5E9C9"),null,Belly);
            Sticker(dc,Main[skin],Fin);
            dc.DrawEllipse(Main[skin],InkEdge,new Point(153,205),24,9);
            // The three sewn patches keep the silhouette recognisably Nessie-sized.
            foreach(var spot in new [] { new Point(112,151),new Point(138,151),new Point(162,162) })
                dc.DrawEllipse(Accent[skin],new Pen(Shade[skin],1.5),spot,7,6);
            if(skin==1) {
                Art.Lines(dc,new Pen(Shade[skin],2),112,183,124,179,136,183,148,179);
                dc.DrawEllipse(Brushes.White,null,new Point(174,113),4,4);
            } else if(skin==2) {
                for(int i=0;i<5;i++) {
                    double angle=i*Math.PI*2/5;
                    dc.DrawEllipse(Accent[skin],null,new Point(91+Math.Cos(angle)*8,58+Math.Sin(angle)*8),5,5);
                }
                dc.DrawEllipse(Art.Brush("#F7CA65"),null,new Point(91,58),5,5);
            } else if(skin==3) {
                Sticker(dc,Art.Brush("#F6D871"),Crown);
                dc.DrawEllipse(Art.Brush("#EF6C6C"),null,new Point(79,52),3,3);
            } else if(skin==4) {
                Art.Text(dc,"✦",new Point(137,174),17,Accent[skin],true);
                Art.Text(dc,"✦",new Point(161,180),10,Accent[skin],true);
            }
            if(Sleeping) Art.Lines(dc,new Pen(Art.Brush("#274743"),2.5),69,80,74,83,80,80);
            else { dc.DrawEllipse(Art.Brush("#203D3A"),null,new Point(75,79),4.5,5.5); dc.DrawEllipse(Brushes.White,null,new Point(76,77),1.5,1.5); }
            dc.DrawEllipse(Art.Brush("#D9858A"),null,new Point(87,88),5,2.5);
            dc.DrawEllipse(Art.Brush("#43615A"),null,new Point(61,88),2,1.4);
            Art.Lines(dc,new Pen(Art.Brush("#31524C"),1.5),62,94,68,97,74,95);
            if(Facing < -15) dc.Pop();
        }
    }
}
