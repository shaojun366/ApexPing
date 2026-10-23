using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using ApexPing;

internal static class PetModelTests
{
    static int checks;
    static void Check(bool condition,string message) { checks++; if(!condition) throw new Exception(message); }
    static void Pump() {
        var frame=new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate { frame.Continue=false; }));
        Dispatcher.PushFrame(frame);
    }
    static void CheckRegions(NessieModelView view,bool facesRight,bool requireTail=true) {
        int head=0,body=0,tail=0; double headY=0,bodyY=0,headX=0,tailX=0;
        for(int x=10;x<235;x+=5) for(int y=35;y<245;y+=5) {
            var point=new Point(x,y); string region=view.InteractionRegion(point);
            Check((region!=null)==view.HitCreature(point),"anatomical hit agrees with silhouette");
            if(region=="head") { head++; headX+=x; headY+=y; }
            else if(region=="body") { body++; bodyY+=y; }
            else if(region=="tail") { tail++; tailX+=x; }
            else Check(region==null,"only documented regions are returned");
        }
        Check(head>5 && body>20 && (!requireTail || tail>0),"visible head, body and exposed tail each have clickable surface: "+head+" / "+body+" / "+tail);
        Check(headY/head<bodyY/body,"head classification follows anatomy above the torso");
        if(tail>0) Check(facesRight ? headX/head>tailX/tail : headX/head<tailX/tail,"head and tail selection turn with the model");
        Check(view.InteractionRegion(new Point(0,0))==null && view.InteractionRegion(new Point(double.NaN,100))==null,"transparent and invalid coordinates do not interact");
    }
    static void CheckStickerDisplay(string output) {
        if(PetSprites.Get("classic")==null || NessieMesh.Shared==null) {
            Console.WriteLine("SKIP: transparent sticker window regression (optional assets are absent beside the test executable)"); return;
        }
        var pet=new NessieView();
        var holder=new Viewbox { Child=pet,Stretch=Stretch.Uniform };
        var window=new Window { Width=144,Height=150,Left=40,Top=40,Content=holder,WindowStyle=WindowStyle.None,
            AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,ShowInTaskbar=false,Topmost=true };
        window.Show(); window.UpdateLayout(); Pump();
        double time=10;
        foreach(string skin in PetSkins.Ids) foreach(double facing in new [] { -70.0,70.0 }) {
            pet.Appearance="model3d"; pet.Pose(time,"idle",facing,-1,""); window.UpdateLayout(); Pump();
            Check(pet.UsesGameModel,"switch starts from the actual 3D model");
            pet.SkinId=skin; pet.Appearance="sticker";
            for(int frame=0;frame<10;frame++) { time+=.04; pet.Pose(time,"walk",facing,-1,""); }
            window.UpdateLayout(); Pump();
            Check(pet.UsesStickerImage,"switch selects real sticker: "+skin);
            var bitmap=new RenderTargetBitmap(144,150,96,96,PixelFormats.Pbgra32); bitmap.Render(holder);
            var pixels=new byte[144*150*4]; bitmap.CopyPixels(pixels,144*4,0);
            int opaque=0;
            for(int y=15;y<135;y++) for(int x=5;x<139;x++) if(pixels[(y*144+x)*4+3]>160) opaque++;
            if(opaque<=1500) {
                Console.WriteLine("Holder "+holder.ActualWidth+" x "+holder.ActualHeight+" visible="+holder.IsVisible+" bounds="+VisualTreeHelper.GetDescendantBounds(holder));
                Console.WriteLine("Pet "+pet.ActualWidth+" x "+pet.ActualHeight+" visible="+pet.IsVisible+" bounds="+VisualTreeHelper.GetDescendantBounds(pet));
                var raw=new RenderTargetBitmap(240,250,96,96,PixelFormats.Pbgra32); raw.Render(pet);
                var rawBytes=new byte[240*250*4]; raw.CopyPixels(rawBytes,240*4,0); int rawCount=0;
                for(int pixel=3;pixel<rawBytes.Length;pixel+=4) if(rawBytes[pixel]>160) rawCount++;
                Console.WriteLine("Direct pet opaque="+rawCount);
            }
            Check(opaque>1500,"sticker pixels are visible after 3D switch at 60 percent scale: "+skin+" "+facing+" pixels="+opaque);
            Console.WriteLine("PASS: transparent sticker "+skin+" facing="+facing+" visible pixels="+opaque);
            int head=0,body=0,tail=0;
            for(int y=35;y<230;y+=3) for(int x=15;x<230;x+=3) {
                string region=pet.InteractionRegion(new Point(x,y));
                if(region=="head") head++; else if(region=="body") body++; else if(region=="tail") tail++;
            }
            Check(head>5 && body>50 && tail>0,"all sticker regions remain usable after a turn: "+skin+" "+facing);
            Check(pet.InteractionRegion(new Point(0,0))==null,"transparent sticker corner passes through");
            if(!string.IsNullOrEmpty(output)) {
                Directory.CreateDirectory(output); var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using(var stream=File.Create(Path.Combine(output,"sticker-switch-"+skin+(facing>0 ? "-right" : "-left")+".png"))) encoder.Save(stream);
            }
        }
        window.Close();
    }
    [STAThread]
    static int Main(string[] args) {
        try {
            var mesh=NessieMesh.Load(Path.GetFullPath(args[0]));
            Check(mesh!=null && mesh.Points.Length>1000 && mesh.Indices.Count>5000,"real game mesh loads");
            var original=(Point3D[])mesh.Points.Clone();
            var rig=new NessieRig(mesh);
            var states=new [] { "idle","walk","happy","eat","sleep","drag","wave","dance","pat","tickle","tailwag","jump" };
            double time=0;
            foreach(string state in states) {
                for(int frame=0;frame<90;frame++) {
                    time+=1.0/30; rig.Pose(time,state,0,frame/30.0);
                    for(int i=0;i<rig.Positions.Length;i++) {
                        var p=rig.Positions[i]; var n=rig.Normals[i];
                        Check(!double.IsNaN(p.X+p.Y+p.Z+n.X+n.Y+n.Z) && !double.IsInfinity(p.X+p.Y+p.Z+n.X+n.Y+n.Z),state+" remains finite");
                        Check(p.Y>=-.000001 && p.Y<1.35 && Math.Abs(p.X)<.8 && Math.Abs(p.Z)<1.05,state+" stays above ground and inside safe pose bounds");
                        Check(Math.Abs(n.Length-1)<.0001,state+" normals remain normalized");
                    }
                }
            }
            Check(mesh.Points.SequenceEqual(original),"posing never changes shared bind-pose asset");
            var before=(Point3D[])rig.Positions.Clone(); rig.Pose(time,"sleep",0,0);
            Check(before.SequenceEqual(rig.Positions),"state change at the same time does not snap geometry");
            rig.Pose(time+1.0/60,"sleep",0,0);
            Check(before.Zip(rig.Positions,(a,b)=>(a-b).Length).Max()<.08,"first transition frame moves smoothly");
            var jumping=new NessieRig(mesh); double highest=0;
            for(int frame=0;frame<=96;frame++) {
                jumping.Pose(frame/60.0,"jump",0,frame/60.0); highest=Math.Max(highest,jumping.HopHeight);
            }
            Check(highest>.16 && jumping.HopHeight<.002,"jump has a clear lift and lands once before its reaction ends");
            new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            var sheet=new Canvas { Width=960,Height=840,Background=new SolidColorBrush(Color.FromRgb(27,37,42)) };
            var views=new NessieModelView[states.Length];
            for(int index=0;index<states.Length;index++) {
                var view=new NessieModelView(mesh); views[index]=view;
                for(int frame=1;frame<=90;frame++) view.Pose(frame/30.0,states[index],0,states[index]=="jump" ? .55 : 1.2);
                Canvas.SetLeft(view,(index%4)*240); Canvas.SetTop(view,(index/4)*280+20); sheet.Children.Add(view);
                var label=new TextBlock { Text=states[index],Foreground=Brushes.White,FontSize=15 };
                Canvas.SetLeft(label,(index%4)*240+15); Canvas.SetTop(label,(index/4)*280+4); sheet.Children.Add(label);
            }
            var window=new Window { Width=960,Height=840,Content=sheet,WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,Left=40,Top=40 };
            window.Show(); window.UpdateLayout(); Pump();
            var idle=views[0];
            Check(idle.HasModel && idle.UsesModel,"model view reports actual model availability");
            Check(!idle.HitCreature(new Point(5,5)) && !idle.HitCreature(new Point(230,245)),"transparent area does not capture clicks");
            int hitCount=0;
            for(int x=20;x<=220;x+=10) for(int y=60;y<=230;y+=10) if(idle.HitCreature(new Point(x,y))) hitCount++;
            Check(hitCount>20 && hitCount<220,"ray hit test follows the rendered mesh silhouette");
            Check(idle.Mouth.X>20 && idle.Mouth.X<220 && idle.Mouth.Y>45 && idle.Mouth.Y<200 && !idle.FacesRight,"mouth projection follows forward-facing mesh");
            CheckRegions(idle,false);
            // The wag can put the small tail behind the body; only its visible surface is interactive.
            foreach(int index in new [] { 8,9,10,11 }) CheckRegions(views[index],false,index!=10);
            if(args.Length>1) {
                string output=Path.GetFullPath(args[1]); Directory.CreateDirectory(output);
                var bitmap=new RenderTargetBitmap(960,840,96,96,PixelFormats.Pbgra32); bitmap.Render(sheet);
                var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using(var stream=File.Create(Path.Combine(output,"nessie-model-poses.png"))) encoder.Save(stream);
            }
            for(int frame=1;frame<=90;frame++) idle.Pose(3+frame/30.0,"walk",75,-1);
            Check(idle.FacesRight,"turning to the right also turns the eating target");
            CheckRegions(idle,true);
            window.Close();
            CheckStickerDisplay(args.Length>1 ? Path.GetFullPath(args[1]) : null);
            Check(!new NessieModelView(null).HasModel,"missing optional assets produce a clean unavailable view");
            Console.WriteLine("PASS: "+checks+" 3D pet checks (real mesh, deformation bounds, smooth transitions, normals, mouth, silhouette)"); return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
