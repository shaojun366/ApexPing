using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ApexPing
{
    // The original mesh contains a neck chain and four flipper influences. Keep those
    // weights, and add a soft spatial tail influence instead of splitting the plush.
    internal sealed class NessieRig
    {
        readonly NessieMesh source;
        readonly double[] pose=new double[13], target=new double[13];
        readonly double[] tailWeights;
        readonly Point3D[] flipperRoots={
            new Point3D(.244,.219,-.351),new Point3D(.306,.171,-.035),
            new Point3D(-.227,.135,-.013),new Point3D(-.243,.177,-.319)
        };
        readonly Point3D neckRoot=new Point3D(.027,.343,.259),headRoot=new Point3D(.012,.735,.435);
        double lastTime=double.NaN;
        public readonly Point3D[] Positions;
        public readonly Vector3D[] Normals;
        public Point3D Mouth { get; private set; }
        public double HopHeight { get; private set; }
        public NessieRig(NessieMesh mesh) {
            source=mesh; Positions=(Point3D[])mesh.Points.Clone(); Normals=(Vector3D[])mesh.Normals.Clone();
            tailWeights=new double[mesh.Points.Length];
            for(int i=0;i<tailWeights.Length;i++) {
                var p=mesh.Points[i]; double occupied=0;
                foreach(float weight in mesh.Weights[i]) occupied+=weight;
                tailWeights[i]=Smooth(-p.Z,.30,.68)*(1-Smooth(Math.Abs(p.X),.12,.29))*Math.Max(0,1-occupied);
            }
        }
        static double Smooth(double value,double lo,double hi) {
            double t=WheelMath.Clamp((value-lo)/(hi-lo),0,1); return t*t*(3-2*t);
        }
        static Matrix3D Joint(Point3D pivot,double pitch,double yaw,double roll) {
            var matrix=Matrix3D.Identity;
            if(pitch!=0) matrix.RotateAt(new Quaternion(new Vector3D(1,0,0),pitch),pivot);
            if(yaw!=0) matrix.RotateAt(new Quaternion(new Vector3D(0,1,0),yaw),pivot);
            if(roll!=0) matrix.RotateAt(new Quaternion(new Vector3D(0,0,1),roll),pivot);
            return matrix;
        }
        public void Pose(double now,string state,double facing,double reactionAge) {
            if(double.IsNaN(now) || double.IsInfinity(now)) return;
            double dt=double.IsNaN(lastTime) ? 0 : WheelMath.Clamp(now-lastTime,0,.1);
            bool first=double.IsNaN(lastTime); lastTime=now;
            Array.Clear(target,0,target.Length);
            // neck pitch/yaw, head pitch/yaw, four flippers, tail, body roll/lift/stretch, facing.
            target[0]=1.5*Math.Sin(now*1.3); target[1]=5*Math.Sin(now*.42)+2*Math.Sin(now*.9);
            target[2]=1.2*Math.Sin(now*1.6); target[3]=2.2*Math.Sin(now*.7);
            target[8]=3*Math.Sin(now*1.5); target[11]=.007*Math.Sin(now*1.8);
            target[12]=double.IsNaN(facing) || double.IsInfinity(facing) ? 0 : WheelMath.Clamp(facing,-85,135);
            double phase=now*6.3, reaction=reactionAge>=0 ? reactionAge : now;
            switch(state) {
                case "walk":
                    target[0]=1.5+2*Math.Sin(phase); target[1]=2*Math.Sin(phase*.5);
                    target[4]=5+9*Math.Sin(phase); target[5]=5-11*Math.Sin(phase);
                    target[6]=-5-11*Math.Sin(phase); target[7]=-5+9*Math.Sin(phase);
                    target[8]=8*Math.Sin(phase*.65); target[9]=1.2*Math.Sin(phase);
                    target[10]=.006*(1+Math.Sin(phase*2)); break;
                case "happy":
                case "wave":
                    target[0]=-3+6*Math.Sin(reaction*7); target[1]=3*Math.Sin(now*2);
                    target[2]=4*Math.Sin(reaction*7+.5); target[5]=34+12*Math.Sin(now*7);
                    target[4]=4; target[6]=-4; target[7]=-3;
                    target[8]=11*Math.Sin(now*5); target[9]=-1.5;
                    target[10]=state=="happy" ? .009*(1+Math.Sin(reaction*6)) : 0; break;
                case "eat":
                    target[0]=7+5*Math.Sin(reaction*6); target[1]=0;
                    target[2]=5+(reaction>.45 ? 3*Math.Sin(reaction*19) : 0); target[3]=0;
                    target[5]=9; target[6]=-9; target[8]=2*Math.Sin(now*3); break;
                case "sleep":
                    target[0]=16; target[1]=-3; target[2]=8; target[3]=0;
                    target[8]=Math.Sin(now*.7); target[11]=.012*Math.Sin(now*1.15); break;
                case "drag":
                    target[0]=8+3*Math.Sin(now*9); target[1]=5*Math.Sin(now*7);
                    target[4]=16+14*Math.Sin(now*14); target[5]=22+18*Math.Sin(now*15);
                    target[6]=-22+18*Math.Sin(now*15); target[7]=-16+14*Math.Sin(now*14);
                    target[8]=12*Math.Sin(now*11); target[9]=3*Math.Sin(now*8); break;
                case "dance":
                    target[0]=3*Math.Sin(now*10); target[1]=7*Math.Sin(now*5);
                    target[4]=8+10*Math.Sin(now*5); target[5]=21+18*Math.Sin(now*5);
                    target[6]=-21+18*Math.Sin(now*5); target[7]=-8+10*Math.Sin(now*5);
                    target[8]=13*Math.Sin(now*5+1); target[9]=4*Math.Sin(now*5);
                    target[10]=.018*(1+Math.Sin(now*10)); break;
                case "pat":
                case "tickle":
                case "tailwag":
                    double envelope=Smooth(reaction,0,.2)*Smooth(2.5-reaction,0,.4);
                    if(state=="pat") {
                        target[0]+=(3+5*Math.Sin(reaction*4.5))*envelope;
                        target[1]+=3*Math.Sin(reaction*3)*envelope;
                        target[2]-=4*Math.Cos(reaction*4.5)*envelope;
                        target[8]+=6*Math.Sin(reaction*4)*envelope;
                    } else if(state=="tickle") {
                        target[0]+=4*Math.Sin(reaction*14)*envelope;
                        target[2]+=3*Math.Sin(reaction*14+.8)*envelope;
                        target[5]=15*Math.Sin(reaction*14)*envelope; target[6]=-target[5];
                        target[9]=3.8*Math.Sin(reaction*14)*envelope;
                        target[11]+=.018*Math.Sin(reaction*16)*envelope;
                    } else {
                        target[8]=22*Math.Sin(reaction*11)*envelope;
                        target[1]-=5*envelope; target[2]-=2*envelope;
                    }
                    break;
                case "jump":
                    double air=reaction>.18 && reaction<.95 ? Math.Sin((reaction-.18)/.77*Math.PI) : 0;
                    double squat=reaction>=0 && reaction<.18 ? Math.Sin(reaction/.18*Math.PI) : 0;
                    double landing=reaction>.95 && reaction<1.22 ? Math.Sin((reaction-.95)/.27*Math.PI) : 0;
                    target[10]=.22*air; target[11]=-.075*(squat+landing)+.035*air;
                    target[0]=-4*air; target[2]=3*air;
                    target[4]=12*air; target[5]=24*air; target[6]=-24*air; target[7]=-12*air;
                    target[8]=6*air; break;
            }
            // Filter joint targets instead of switching meshes or snapping poses between states.
            double blend=first ? 1 : 1-Math.Exp(-dt*10);
            for(int i=0;i<pose.Length;i++) pose[i]+=(target[i]-pose[i])*blend;
            pose[0]=WheelMath.Clamp(pose[0],-12,18); pose[1]=WheelMath.Clamp(pose[1],-9,9);
            pose[2]=WheelMath.Clamp(pose[2],-8,10); pose[3]=WheelMath.Clamp(pose[3],-6,6);
            for(int i=4;i<8;i++) pose[i]=WheelMath.Clamp(pose[i],-48,48);
            pose[8]=WheelMath.Clamp(pose[8],-22,22); pose[9]=WheelMath.Clamp(pose[9],-4,4);
            var neck=Joint(neckRoot,pose[0],pose[1],0);
            var head=Joint(headRoot,pose[2],pose[3],0); head.Append(neck);
            var flippers=new Matrix3D[4];
            for(int i=0;i<4;i++) flippers[i]=Joint(flipperRoots[i],0,pose[i+4]*.28,pose[i+4]);
            var tail=Joint(new Point3D(0,.26,-.30),0,pose[8],0);
            var body=Joint(new Point3D(0,.15,0),0,0,pose[9]);
            body.Rotate(new Quaternion(new Vector3D(0,1,0),pose[12]));
            double stretch=1+pose[11], minimumY=double.PositiveInfinity;
            for(int i=0;i<Positions.Length;i++) {
                Point3D original=source.Points[i],point=original;
                Vector3D normal=source.Normals[i],baseNormal=normal;
                var weights=source.Weights[i]; double total=0;
                foreach(float weight in weights) total+=weight;
                double denominator=Math.Max(1,total);
                if(weights[0]>0) {
                    double upper=Smooth(original.Y,.60,.87),weight=weights[0]/denominator;
                    Point3D lowerPoint=neck.Transform(original),upperPoint=head.Transform(original);
                    point+=((lowerPoint-original)+(upperPoint-lowerPoint)*upper)*weight;
                    Vector3D lowerNormal=neck.Transform(baseNormal),upperNormal=head.Transform(baseNormal);
                    normal+=((lowerNormal-baseNormal)+(upperNormal-lowerNormal)*upper)*weight;
                }
                for(int j=0;j<4;j++) if(weights[j+1]>0) {
                    double weight=weights[j+1]/denominator;
                    point+=(flippers[j].Transform(original)-original)*weight;
                    normal+=(flippers[j].Transform(baseNormal)-baseNormal)*weight;
                }
                if(tailWeights[i]>0) {
                    point+=(tail.Transform(original)-original)*tailWeights[i];
                    normal+=(tail.Transform(baseNormal)-baseNormal)*tailWeights[i];
                }
                point.Y*=stretch; point=body.Transform(point); point.Y+=pose[10];
                normal.Y/=stretch; normal=body.Transform(normal);
                if(normal.LengthSquared>.000001) normal.Normalize(); else normal=new Vector3D(0,1,0);
                Positions[i]=point; Normals[i]=normal; minimumY=Math.Min(minimumY,point.Y);
            }
            // Keep flippers above the ground without clamping individual vertices into a flat seam.
            double groundOffset=Math.Max(0,.002-minimumY);
            if(groundOffset>0) for(int i=0;i<Positions.Length;i++) Positions[i].Y+=groundOffset;
            var mouth=head.Transform(new Point3D(.012,.815,.704));
            mouth.Y*=stretch; mouth=body.Transform(mouth); mouth.Y+=pose[10]+groundOffset;
            Mouth=mouth;
            HopHeight=state=="jump" ? pose[10] : 0;
        }
    }

    internal sealed class NessieModelView : Grid
    {
        readonly Viewport3D viewport;
        readonly OrthographicCamera camera;
        readonly GeometryModel3D model;
        readonly MeshGeometry3D geometry;
        readonly NessieRig rig;
        readonly NessieMesh source;
        public bool HasModel { get { return rig!=null; } }
        public bool UsesModel { get { return HasModel; } }
        public Point Mouth { get; private set; }
        public bool FacesRight { get; private set; }
        public double HopPixels { get { return HasModel ? rig.HopHeight*viewport.Width/camera.Width : 0; } }
        public NessieModelView() : this(NessieMesh.Shared) { }
        internal NessieModelView(NessieMesh mesh) {
            Width=240; Height=250; ClipToBounds=false; Mouth=new Point(70,95);
            if(mesh==null) return;
            source=mesh;
            rig=new NessieRig(mesh);
            camera=new OrthographicCamera(new Point3D(2.3,1.65,3.8),new Vector3D(-2.3,-1.1,-3.8),new Vector3D(0,1,0),1.65);
            viewport=new Viewport3D { Width=230,Height=210,Margin=new Thickness(5,48,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Camera=camera,ClipToBounds=false };
            var texture=new ImageBrush(mesh.Texture) { ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),TileMode=TileMode.None,Stretch=Stretch.Fill };
            texture.Freeze();
            var material=new DiffuseMaterial(texture); material.Freeze();
            geometry=new MeshGeometry3D { Positions=new Point3DCollection(mesh.Points),Normals=new Vector3DCollection(mesh.Normals),TextureCoordinates=new PointCollection(mesh.UV),TriangleIndices=mesh.Indices };
            geometry.TextureCoordinates.Freeze();
            model=new GeometryModel3D(geometry,material) { BackMaterial=material };
            var scene=new Model3DGroup();
            scene.Children.Add(new AmbientLight(Color.FromRgb(151,151,151)));
            scene.Children.Add(new DirectionalLight(Color.FromRgb(255,248,232),new Vector3D(-.5,-1,-2)));
            scene.Children.Add(new DirectionalLight(Color.FromRgb(120,138,148),new Vector3D(1,-.25,.5)));
            scene.Children.Add(model); viewport.Children.Add(new ModelVisual3D { Content=scene });
            Children.Add(viewport); Pose(0,"idle",0,-1);
        }
        public void Pose(double now,string state,double facing,double reactionAge) {
            if(!HasModel) return;
            rig.Pose(now,state,facing,reactionAge);
            var positions=new Point3DCollection(rig.Positions); positions.Freeze();
            var normals=new Vector3DCollection(rig.Normals); normals.Freeze();
            geometry.Positions=positions; geometry.Normals=normals;
            Mouth=Project(rig.Mouth);
            FacesRight=Mouth.X>Project(new Point3D(0,.3,0)).X;
        }
        Point Project(Point3D point) {
            var forward=camera.LookDirection; forward.Normalize();
            var right=Vector3D.CrossProduct(forward,camera.UpDirection); right.Normalize();
            var up=Vector3D.CrossProduct(right,forward); up.Normalize();
            var relative=point-camera.Position;
            double pixels=viewport.Width/camera.Width;
            return new Point(viewport.Margin.Left+viewport.Width/2+Vector3D.DotProduct(relative,right)*pixels,
                viewport.Margin.Top+viewport.Height/2-Vector3D.DotProduct(relative,up)*pixels);
        }
        public bool HitCreature(Point point) {
            return InteractionRegion(point)!=null;
        }
        public string InteractionRegion(Point point) {
            if(!HasModel || !IsVisible || !IsArrangeValid || double.IsNaN(point.X) || double.IsNaN(point.Y)) return null;
            var local=new Point(point.X-viewport.Margin.Left,point.Y-viewport.Margin.Top);
            if(local.X<0 || local.Y<0 || local.X>viewport.Width || local.Y>viewport.Height) return null;
            string region=null;
            VisualTreeHelper.HitTest(viewport,null,delegate(HitTestResult result) {
                var meshHit=result as RayMeshGeometry3DHitTestResult;
                if(meshHit!=null && meshHit.ModelHit==model) {
                    // Reconstruct bind-pose anatomy from the actual visible triangle.
                    // Screen-space bands would select the wrong part after turning or bowing.
                    int a=meshHit.VertexIndex1,b=meshHit.VertexIndex2,c=meshHit.VertexIndex3;
                    double wa=meshHit.VertexWeight1,wb=meshHit.VertexWeight2,wc=meshHit.VertexWeight3;
                    Point3D pa=source.Points[a],pb=source.Points[b],pc=source.Points[c];
                    double x=pa.X*wa+pb.X*wb+pc.X*wc,y=pa.Y*wa+pb.Y*wb+pc.Y*wc,z=pa.Z*wa+pb.Z*wb+pc.Z*wc;
                    double neck=source.Weights[a][0]*wa+source.Weights[b][0]*wb+source.Weights[c][0]*wc;
                    region=y>.61 && neck>.35 ? "head" : z<-.39 && Math.Abs(x)<.24 ? "tail" : "body";
                    return HitTestResultBehavior.Stop;
                }
                return HitTestResultBehavior.Continue;
            },new PointHitTestParameters(local));
            return region;
        }
    }
}
