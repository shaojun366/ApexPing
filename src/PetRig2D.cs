using System;

namespace ApexPing
{
    internal struct PetRigPoint
    {
        public double X,Y;
        public PetRigPoint(double x,double y) { X=x; Y=y; }
    }

    // A continuous textured mesh with soft anatomical weights, independent of any animation SDK.
    // Canonical coordinates face left. A right-facing source is reflected only while calculating weights.
    internal sealed class PetRig2D
    {
        public const int Columns=20,Rows=24;
        public readonly PetRigPoint[] Vertices=new PetRigPoint[(Columns+1)*(Rows+1)];
        public readonly double Width,Height;
        readonly bool sourceFacesRight;
        readonly RigProfile profile;
        double minX,minY,maxX,maxY;
        double lastTime=double.NaN;
        RigPose currentPose;
        struct RigProfile
        {
            public PetRigPoint Neck,Head,Body,FinRoot,FinTip,RearRoot,RearTip,TailRoot,TailTip;
            public double HeadBottom;
        }
        struct RigPose
        {
            public double Neck,Head,Fin,Rear,Tail,Breath,Chew;
        }
        public PetRig2D(string skinId,bool sourceFacesRight,double width,double height) {
            if(width<=0 || height<=0 || double.IsNaN(width) || double.IsNaN(height) || double.IsInfinity(width) || double.IsInfinity(height)) throw new ArgumentOutOfRangeException("width");
            Width=width; Height=height; this.sourceFacesRight=sourceFacesRight;
            profile=Profile(skinId); Update(0,"rest",-1);
        }
        static RigProfile Profile(string skinId) {
            if(skinId=="starcape") return new RigProfile {
                Neck=new PetRigPoint(.29,.48),Head=new PetRigPoint(.24,.23),Body=new PetRigPoint(.50,.75),HeadBottom=.32,
                FinRoot=new PetRigPoint(.32,.55),FinTip=new PetRigPoint(.11,.67),RearRoot=new PetRigPoint(.63,.76),RearTip=new PetRigPoint(.84,.88),
                TailRoot=new PetRigPoint(.72,.82),TailTip=new PetRigPoint(.96,.85) };
            if(skinId=="jester") return new RigProfile {
                Neck=new PetRigPoint(.38,.51),Head=new PetRigPoint(.37,.29),Body=new PetRigPoint(.48,.75),HeadBottom=.35,
                FinRoot=new PetRigPoint(.29,.70),FinTip=new PetRigPoint(.12,.91),RearRoot=new PetRigPoint(.63,.61),RearTip=new PetRigPoint(.93,.64),
                TailRoot=new PetRigPoint(.65,.83),TailTip=new PetRigPoint(.74,.97) };
            if(skinId=="samurai") return new RigProfile {
                Neck=new PetRigPoint(.30,.61),Head=new PetRigPoint(.27,.30),Body=new PetRigPoint(.54,.75),HeadBottom=.39,
                FinRoot=new PetRigPoint(.49,.76),FinTip=new PetRigPoint(.47,.97),RearRoot=new PetRigPoint(.29,.59),RearTip=new PetRigPoint(.09,.64),
                TailRoot=new PetRigPoint(.68,.73),TailTip=new PetRigPoint(.93,.81) };
            return new RigProfile {
                Neck=new PetRigPoint(.30,.54),Head=new PetRigPoint(.24,.24),Body=new PetRigPoint(.53,.73),HeadBottom=.31,
                FinRoot=new PetRigPoint(.40,.71),FinTip=new PetRigPoint(.37,.94),RearRoot=new PetRigPoint(.74,.79),RearTip=new PetRigPoint(.88,.91),
                TailRoot=new PetRigPoint(.80,.79),TailTip=new PetRigPoint(.98,.91) };
        }
        static double Smooth(double value) { value=Math.Max(0,Math.Min(1,value)); return value*value*(3-2*value); }
        static double Region(double x,double y,double radiusX,double radiusY) {
            double weight=Math.Max(0,1-x*x/(radiusX*radiusX)-y*y/(radiusY*radiusY)); return weight*weight;
        }
        static double LimbWeight(PetRigPoint point,PetRigPoint root,PetRigPoint tip) {
            double ax=tip.X-root.X,ay=tip.Y-root.Y,length=Math.Sqrt(ax*ax+ay*ay);
            double dx=point.X-root.X,dy=point.Y-root.Y;
            double along=(dx*ax+dy*ay)/(length*length),side=(dx*ay-dy*ax)/length;
            double across=Math.Max(0,1-side*side/(.24*.24));
            return Smooth(along)*across*across;
        }
        static RigPose Pose(double now,string state,double age) {
            if(state=="rest") return new RigPose();
            double time=Math.Max(0,age>=0 ? age : now);
            var p=new RigPose { Neck=.025*Math.Sin(now*1.5),Head=.014*Math.Sin(now*1.9+.5),
                Fin=.025*Math.Sin(now*1.6),Rear=-.018*Math.Sin(now*1.6),Tail=.023*Math.Sin(now*1.4+.8),Breath=.009*Math.Sin(now*1.8) };
            if(state=="walk") {
                p.Neck=.045*Math.Sin(now*6.3+.5); p.Head=.024*Math.Sin(now*6.3+1.6);
                p.Fin=.17*Math.Sin(now*6.3); p.Rear=-.13*Math.Sin(now*6.3); p.Tail=.065*Math.Sin(now*6.3+.7); p.Breath=.008*Math.Sin(now*12.6);
            } else if(state=="happy") {
                p.Neck=.095*Math.Sin(time*7); p.Head=.065*Math.Sin(time*10);
                p.Fin=.23*Math.Sin(time*9); p.Rear=-.15*Math.Sin(time*9); p.Tail=.10*Math.Sin(time*7); p.Breath=.018*Math.Sin(time*10);
            } else if(state=="eat") {
                p.Neck=-.045+.025*Math.Sin(time*7); p.Head=.055*Math.Sin(time*18);
                p.Chew=(time>.5 && time<2.3) ? .035*Math.Sin(time*19) : 0;
                p.Fin=.035*Math.Sin(time*9); p.Rear=-.025*Math.Sin(time*9);
            } else if(state=="sleep") {
                p.Neck=.13+.012*Math.Sin(now*.9); p.Head=-.065; p.Fin=.018*Math.Sin(now*.9); p.Rear=.012*Math.Sin(now*.9); p.Breath=.018*Math.Sin(now*1.2);
            } else if(state=="drag") {
                p.Neck=.08*Math.Sin(now*5); p.Head=-.045*Math.Sin(now*6);
                p.Fin=.22*Math.Sin(now*7); p.Rear=-.18*Math.Sin(now*7+.5); p.Tail=.10*Math.Sin(now*6);
            } else if(state=="wave") {
                p.Neck=-.05+.025*Math.Sin(time*3); p.Head=.025*Math.Sin(time*4);
                p.Fin=-.10+.23*Math.Sin(time*8); p.Rear=.04*Math.Sin(time*4); p.Tail=.06*Math.Sin(time*3);
            } else if(state=="dance") {
                p.Neck=.10*Math.Sin(time*5); p.Head=.055*Math.Sin(time*10);
                p.Fin=.23*Math.Sin(time*7); p.Rear=-.20*Math.Sin(time*7); p.Tail=.11*Math.Sin(time*5+.7); p.Breath=.02*Math.Sin(time*10);
            } else if(state=="pat" || state=="tickle" || state=="tailwag") {
                double envelope=Smooth(time/.2)*Smooth((2.5-time)/.4);
                if(state=="pat") {
                    p.Neck+=(.035+.075*Math.Sin(time*4.5))*envelope;
                    p.Head-=.055*Math.Cos(time*4.5)*envelope; p.Tail+=.055*Math.Sin(time*4)*envelope;
                } else if(state=="tickle") {
                    p.Neck+=.055*Math.Sin(time*14)*envelope; p.Head+=.04*Math.Sin(time*14+.8)*envelope;
                    p.Fin+=.18*Math.Sin(time*14)*envelope; p.Rear-=.13*Math.Sin(time*14)*envelope;
                    p.Breath+=.025*Math.Sin(time*16)*envelope;
                } else {
                    p.Tail+=.20*Math.Sin(time*11)*envelope; p.Head-=.035*envelope;
                }
            } else if(state=="jump") {
                double air=time>.18 && time<.95 ? Math.Sin((time-.18)/.77*Math.PI) : 0;
                p.Neck-=.06*air; p.Head+=.04*air; p.Fin-=.17*air; p.Rear+=.15*air; p.Tail+=.08*air;
            }
            return p;
        }
        void RotateWeighted(ref PetRigPoint result,PetRigPoint original,PetRigPoint pivot,double radians,double weight) {
            if(weight<=0 || radians==0) return;
            double x=original.X-pivot.X*Width,y=original.Y-pivot.Y*Height,sin=Math.Sin(radians),cos=Math.Cos(radians);
            result.X+=(x*cos-y*sin-x)*weight; result.Y+=(x*sin+y*cos-y)*weight;
        }
        PetRigPoint Deform(double u,double v,RigPose pose) {
            double canonical=sourceFacesRight ? 1-u : u;
            var normal=new PetRigPoint(canonical,v);
            var original=new PetRigPoint(canonical*Width,v*Height); var result=original;
            double body=Region(canonical-profile.Body.X,v-profile.Body.Y,.49,.35);
            result.X+=(canonical-profile.Body.X)*Width*pose.Breath*.55*body;
            result.Y-=(v-profile.Body.Y)*Height*pose.Breath*body;
            double neck=Smooth((profile.Neck.Y-v)/(profile.Neck.Y-.08));
            double head=Smooth((profile.HeadBottom-v)/.22);
            RotateWeighted(ref result,original,profile.Neck,pose.Neck,neck);
            RotateWeighted(ref result,original,profile.Head,pose.Head,head);
            RotateWeighted(ref result,original,profile.FinRoot,pose.Fin,LimbWeight(normal,profile.FinRoot,profile.FinTip));
            RotateWeighted(ref result,original,profile.RearRoot,pose.Rear,LimbWeight(normal,profile.RearRoot,profile.RearTip));
            RotateWeighted(ref result,original,profile.TailRoot,pose.Tail,LimbWeight(normal,profile.TailRoot,profile.TailTip)*.65);
            result.X+=(canonical-profile.Head.X)*Width*pose.Chew*head;
            result.Y-=(v-profile.Head.Y)*Height*pose.Chew*.65*head;
            if(sourceFacesRight) result.X=Width-result.X;
            return result;
        }
        public void Update(double now,string state,double age) {
            if(double.IsNaN(now) || double.IsInfinity(now)) now=0;
            if(double.IsNaN(age) || double.IsInfinity(age)) age=-1;
            RigPose target=Pose(now,state,age);
            if(state=="rest" || double.IsNaN(lastTime)) currentPose=target;
            else {
                double blend=1-Math.Exp(-Math.Max(0,Math.Min(.1,now-lastTime))*12);
                currentPose.Neck+=(target.Neck-currentPose.Neck)*blend; currentPose.Head+=(target.Head-currentPose.Head)*blend;
                currentPose.Fin+=(target.Fin-currentPose.Fin)*blend; currentPose.Rear+=(target.Rear-currentPose.Rear)*blend;
                currentPose.Tail+=(target.Tail-currentPose.Tail)*blend; currentPose.Breath+=(target.Breath-currentPose.Breath)*blend;
                currentPose.Chew+=(target.Chew-currentPose.Chew)*blend;
            }
            lastTime=state=="rest" ? double.NaN : now;
            RigPose pose=currentPose; minX=minY=double.PositiveInfinity; maxX=maxY=double.NegativeInfinity;
            for(int row=0;row<=Rows;row++) for(int col=0;col<=Columns;col++) {
                PetRigPoint point=Deform((double)col/Columns,(double)row/Rows,pose); Vertices[row*(Columns+1)+col]=point;
                minX=Math.Min(minX,point.X); minY=Math.Min(minY,point.Y); maxX=Math.Max(maxX,point.X); maxY=Math.Max(maxY,point.Y);
            }
        }
        static PetRigPoint Blend(PetRigPoint a,PetRigPoint b,PetRigPoint c,double wa,double wb,double wc) {
            return new PetRigPoint(a.X*wa+b.X*wb+c.X*wc,a.Y*wa+b.Y*wb+c.Y*wc);
        }
        // Follow exactly the same triangle split as the rendered mesh, including mouth/effect anchors.
        public PetRigPoint MapTexture(double u,double v) {
            double gx=Math.Max(0,Math.Min(1,u))*Columns,gy=Math.Max(0,Math.Min(1,v))*Rows;
            int col=Math.Min(Columns-1,(int)gx),row=Math.Min(Rows-1,(int)gy),index=row*(Columns+1)+col;
            double fx=gx-col,fy=gy-row;
            return fx+fy<=1 ? Blend(Vertices[index],Vertices[index+1],Vertices[index+Columns+1],1-fx-fy,fx,fy)
                : Blend(Vertices[index+Columns+2],Vertices[index+Columns+1],Vertices[index+1],fx+fy-1,1-fx,1-fy);
        }
        static bool Triangle(PetRigPoint point,PetRigPoint a,PetRigPoint b,PetRigPoint c,out double wa,out double wb,out double wc) {
            double determinant=(b.Y-c.Y)*(a.X-c.X)+(c.X-b.X)*(a.Y-c.Y);
            wa=wb=wc=0; if(Math.Abs(determinant)<.000001) return false;
            wa=((b.Y-c.Y)*(point.X-c.X)+(c.X-b.X)*(point.Y-c.Y))/determinant;
            wb=((c.Y-a.Y)*(point.X-c.X)+(a.X-c.X)*(point.Y-c.Y))/determinant; wc=1-wa-wb;
            return wa>=-.000001 && wb>=-.000001 && wc>=-.000001;
        }
        public bool TryMapPoint(double x,double y,out double u,out double v) {
            u=v=0;
            if(x<minX-.001 || y<minY-.001 || x>maxX+.001 || y>maxY+.001) return false;
            var point=new PetRigPoint(x,y);
            for(int row=0;row<Rows;row++) for(int col=0;col<Columns;col++) {
                int index=row*(Columns+1)+col; double a,b,c;
                if(Triangle(point,Vertices[index],Vertices[index+1],Vertices[index+Columns+1],out a,out b,out c)) {
                    u=(col+b)/Columns; v=(row+c)/Rows; return true;
                }
                if(Triangle(point,Vertices[index+Columns+2],Vertices[index+Columns+1],Vertices[index+1],out a,out b,out c)) {
                    u=(col+a+c)/Columns; v=(row+a+b)/Rows; return true;
                }
            }
            return false;
        }
        // Classify source UVs after the displayed triangle has been inverted. Costumes
        // have separate profiles, so a hat remains part of the head when it moves.
        public string InteractionRegion(double u,double v) {
            if(double.IsNaN(u) || double.IsNaN(v) || u<0 || u>1 || v<0 || v>1) return null;
            double x=sourceFacesRight ? 1-u : u;
            if(v<profile.HeadBottom+.12) return "head";
            double ax=profile.TailTip.X-profile.TailRoot.X,ay=profile.TailTip.Y-profile.TailRoot.Y;
            double length=Math.Sqrt(ax*ax+ay*ay),dx=x-profile.TailRoot.X,dy=v-profile.TailRoot.Y;
            double along=(dx*ax+dy*ay)/(length*length),side=Math.Abs(dx*ay-dy*ax)/length;
            return along>.22 && side<.13 ? "tail" : "body";
        }
    }
}
