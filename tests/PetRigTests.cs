using System;
using ApexPing;

class PetRigTests
{
    static int checks;
    static void Check(bool condition,string message) { checks++; if(!condition) throw new Exception(message); }
    static double Distance(PetRigPoint a,PetRigPoint b) { return Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y)); }
    static double Area(PetRigPoint a,PetRigPoint b,PetRigPoint c) { return (b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X); }
    static int Main() {
        try {
            string[] skins={"classic","starcape","jester","samurai"};
            string[] states={"idle","walk","happy","eat","sleep","drag","wave","dance","pat","tickle","tailwag","jump"};
            double[] widths={137,149,117,173};
            // Independently chosen anatomical landmarks on each cropped costume.
            var heads=new [] {new PetRigPoint(.24,.20),new PetRigPoint(.24,.20),new PetRigPoint(.37,.24),new PetRigPoint(.27,.25)};
            var tails=new [] {new PetRigPoint(.95,.89),new PetRigPoint(.94,.85),new PetRigPoint(.73,.95),new PetRigPoint(.90,.80)};
            for(int skin=0;skin<skins.Length;skin++) {
                var rig=new PetRig2D(skins[skin],skin==1 || skin==3,widths[skin],184);
                Check(rig.Vertices.Length==525,"shared vertex count: "+skins[skin]);
                var rest=rig.MapTexture(.37,.21);
                Check(Math.Abs(rest.X-widths[skin]*.37)<.00001 && Math.Abs(rest.Y-184*.21)<.00001,"rest mapping preserves UV: "+skins[skin]);
                foreach(string state in states) {
                    double minimumRatio=double.PositiveInfinity,maximumDisplacement=0;
                    for(int frame=0;frame<48;frame++) {
                        double now=frame*.13; rig.Update(now,state,now);
                        for(int row=0;row<PetRig2D.Rows;row++) for(int col=0;col<PetRig2D.Columns;col++) {
                            int i=row*(PetRig2D.Columns+1)+col;
                            double restArea=widths[skin]/PetRig2D.Columns*184/PetRig2D.Rows;
                            minimumRatio=Math.Min(minimumRatio,Area(rig.Vertices[i],rig.Vertices[i+1],rig.Vertices[i+PetRig2D.Columns+1])/restArea);
                            minimumRatio=Math.Min(minimumRatio,Area(rig.Vertices[i+PetRig2D.Columns+2],rig.Vertices[i+PetRig2D.Columns+1],rig.Vertices[i+1])/restArea);
                        }
                        for(int row=0;row<=PetRig2D.Rows;row++) for(int col=0;col<=PetRig2D.Columns;col++) {
                            PetRigPoint p=rig.Vertices[row*(PetRig2D.Columns+1)+col];
                            Check(!double.IsNaN(p.X) && !double.IsInfinity(p.X) && !double.IsNaN(p.Y) && !double.IsInfinity(p.Y),"finite mesh: "+skins[skin]+" "+state);
                            maximumDisplacement=Math.Max(maximumDisplacement,Distance(p,new PetRigPoint(widths[skin]*col/PetRig2D.Columns,184.0*row/PetRig2D.Rows)));
                        }
                    }
                    Check(minimumRatio>.12,"no triangle fold or near collapse: "+skins[skin]+" "+state+" ratio="+minimumRatio);
                    Check(maximumDisplacement<40,"movement stays within gentle bounds: "+skins[skin]+" "+state+" displacement="+maximumDisplacement);
                    rig.Update(.93,state,.93);
                    for(int row=1;row<10;row++) for(int col=1;col<10;col++) {
                        double sourceU=col/10.0,sourceV=row/10.0,u,v;
                        PetRigPoint moved=rig.MapTexture(sourceU,sourceV);
                        Check(rig.TryMapPoint(moved.X,moved.Y,out u,out v) && Math.Abs(u-sourceU)<.00001 && Math.Abs(v-sourceV)<.00001,"deformed click maps to original texture: "+skins[skin]+" "+state);
                    }
                    double outsideU,outsideV;
                    Check(!rig.TryMapPoint(-100,-100,out outsideU,out outsideV),"outside mesh misses: "+skins[skin]+" "+state);
                    var anchors=new [] { heads[skin],new PetRigPoint(.50,.71),tails[skin] };
                    string[] regions={"head","body","tail"};
                    for(int part=0;part<anchors.Length;part++) {
                        double sourceU=(skin==1 || skin==3) ? 1-anchors[part].X : anchors[part].X;
                        double sourceV=anchors[part].Y,u,v;
                        var moved=rig.MapTexture(sourceU,sourceV);
                        Check(rig.TryMapPoint(moved.X,moved.Y,out u,out v) && rig.InteractionRegion(u,v)==regions[part],"moving anatomy remains clickable: "+skins[skin]+" "+state+" "+regions[part]);
                    }
                }
                rig.Update(.63,"wave",.63); var head=rig.MapTexture(.28,.16); var body=rig.MapTexture(.52,.72);
                rig.Update(.63,"rest",-1); var restHead=rig.MapTexture(.28,.16); var restBody=rig.MapTexture(.52,.72);
                Check(Math.Abs((head.X-restHead.X)-(body.X-restBody.X))+Math.Abs((head.Y-restHead.Y)-(body.Y-restBody.Y))>.3,"head and body move locally, not one rigid transform: "+skins[skin]);
                rig.Update(double.NaN,"idle",double.PositiveInfinity);
                Check(!double.IsNaN(rig.Vertices[0].X),"invalid clock input remains finite: "+skins[skin]);
                Check(rig.InteractionRegion(double.NaN,.2)==null && rig.InteractionRegion(-.01,.2)==null && rig.InteractionRegion(.2,1.01)==null,"invalid source coordinates are not a body hit: "+skins[skin]);
                rig.Update(10,"walk",-1); var before=(PetRigPoint[])rig.Vertices.Clone();
                rig.Update(10,"sleep",-1);
                double sameTimeMovement=0;
                for(int i=0;i<before.Length;i++) sameTimeMovement=Math.Max(sameTimeMovement,Distance(before[i],rig.Vertices[i]));
                Check(sameTimeMovement<.000001,"switching state without advancing time does not snap the sticker: "+skins[skin]);
                rig.Update(10+1.0/60,"sleep",-1);
                double transitionMovement=0;
                for(int i=0;i<before.Length;i++) transitionMovement=Math.Max(transitionMovement,Distance(before[i],rig.Vertices[i]));
                Check(transitionMovement>0 && transitionMovement<4,"first animation transition frame is gradual: "+skins[skin]);
            }
            Console.WriteLine("PASS: "+checks+" mesh rig checks (all skins and poses, no folds, bounded motion, UV hit inversion)"); return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
