using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ApexPing
{
    public struct PetPlacement
    {
        public double Left, Top, Width, Height, X, Y;
    }
    public static class PetLayout
    {
        // The saved anchor is the horizontal center and bottom in physical pixels.
        public static PetPlacement Place(double x,double y,bool positioned,double left,double top,double width,double height,double scale,double dpi) {
            double w=Math.Min(width,240*scale*dpi),h=Math.Min(height,250*scale*dpi);
            if(!positioned) { x=left+width-w/2-24*dpi; y=top+height-6*dpi; }
            x=WheelMath.Clamp(x,left+w/2,left+width-w/2);
            y=WheelMath.Clamp(y,top+h,top+height);
            return new PetPlacement { Left=x-w/2,Top=y-h,Width=w,Height=h,X=x,Y=y };
        }
    }
    internal sealed class PetBehavior
    {
        readonly Random random;
        double nextWalk,walkUntil,lastTouch,reactionAt=double.NegativeInfinity,reactionDuration=2.5;
        string reactionState="happy";
        int direction=1;
        bool following;
        public string State="idle",Message="";
        public double Velocity,VerticalVelocity,Facing,ReactionAge=-1;
        public PetBehavior(int seed) { random=new Random(seed); nextWalk=10; }
        public void React(double now,string message,string state="happy") {
            lastTouch=now; reactionAt=now;
            reactionState=state=="eat" || state=="wave" || state=="dance" || state=="pat" || state=="tickle" || state=="tailwag" || state=="jump" ? state : "happy";
            reactionDuration=reactionState=="wave" ? 3 : reactionState=="dance" ? 4.5 : reactionState=="jump" ? 1.6 : 2.5;
            Message=message; walkUntil=now; nextWalk=now+10;
            StopMotion();
        }
        public void Wake(double now) { lastTouch=now; walkUntil=now; nextWalk=now+10; }
        public void Turn() {
            // At an edge several frames may still have outward momentum. Keep steering
            // inward until it settles instead of reversing the target on every frame.
            direction=Math.Abs(Velocity)>.01 ? (Velocity>0 ? -1 : 1) : -direction;
        }
        public void StopMotion() { Velocity=0; VerticalVelocity=0; if(State=="walk") State="idle"; }
        void ApproachMotion(double targetX,double targetY,double dt,double acceleration) {
            double dx=targetX-Velocity,dy=targetY-VerticalVelocity;
            double change=Math.Sqrt(dx*dx+dy*dy),limit=acceleration*dt;
            if(change<=limit) { Velocity=targetX; VerticalVelocity=targetY; }
            else if(change>0) { Velocity+=dx/change*limit; VerticalVelocity+=dy/change*limit; }
        }
        public void Step(double now,double dt,bool roam,bool dragging,bool hovered,bool follow=false,double followX=0,double followY=0,double stopDistance=90) {
            dt=WheelMath.Clamp(dt,0,.1);
            ReactionAge=now-reactionAt; if(double.IsInfinity(ReactionAge)) ReactionAge=-1;
            if(follow!=following) { StopMotion(); following=follow; }
            if(dragging) { StopMotion(); State="drag"; Wake(now); }
            else if(now>=reactionAt && now<reactionAt+reactionDuration) { StopMotion(); State=reactionState; }
            else if(hovered) { StopMotion(); State="idle"; Wake(now); }
            else if(follow) {
                // Cursor distances are DIPs. Stop outside the cursor so the pet cannot chase clicks.
                Wake(now);
                double distance=Math.Sqrt(followX*followX+followY*followY);
                if(distance>stopDistance+1 && dt>0) {
                    double remaining=distance-stopDistance;
                    // Slow down before reaching the personal-space boundary. A vector
                    // acceleration limit also makes diagonal starts and reversals soft.
                    double speed=Math.Min(64,remaining*4);
                    ApproachMotion(followX/distance*speed,followY/distance*speed,dt,180);
                    double actual=Math.Sqrt(Velocity*Velocity+VerticalVelocity*VerticalVelocity);
                    // If the cursor suddenly jumps close, never coast through it.
                    if(actual*dt>remaining) { Velocity*=remaining/(actual*dt); VerticalVelocity*=remaining/(actual*dt); }
                    if(Math.Abs(Velocity)>1) direction=Velocity<0 ? -1 : 1;
                    State="walk";
                } else { StopMotion(); State="idle"; }
            }
            else {
                if(roam && now>=nextWalk) {
                    direction=random.Next(2)==0 ? -1 : 1; walkUntil=now+2+random.NextDouble()*2;
                    nextWalk=walkUntil+10+random.NextDouble()*12;
                }
                if(roam) {
                    // Plan the stop before the stroll ends, then finish any small amount
                    // of momentum before switching to the stationary pose.
                    double speed=now<walkUntil ? Math.Min(24,(walkUntil-now)*100) : 0;
                    ApproachMotion(direction*speed,0,dt,100);
                    if(Math.Abs(Velocity)>.01 || Math.Abs(VerticalVelocity)>.01) State="walk";
                    else { StopMotion(); State="idle"; }
                } else { StopMotion(); State=now-lastTouch>30 ? "sleep" : "idle"; }
            }
            int facingDirection=Math.Abs(Velocity)>1 ? (Velocity<0 ? -1 : 1) : direction;
            double target=State=="walk" ? (facingDirection<0 ? -55 : 75) : State=="sleep" ? -15 : 0;
            Facing+=(target-Facing)*(1-Math.Exp(-dt*6));
        }
    }

    internal static class RecycledDesktopItem
    {
        // Windows $I metadata stores the original path, never the contents of the deleted item.
        // Format reference: https://github.com/libyal/dtformats/blob/main/documentation/Windows%20Recycle.Bin%20file%20formats.asciidoc
        public static bool TryParse(byte[] bytes,out string originalPath,out DateTime deletedUtc) {
            originalPath=null; deletedUtc=DateTime.MinValue;
            if(bytes==null || bytes.Length<28 || bytes.Length>131100) return false;
            long version=BitConverter.ToInt64(bytes,0);
            int offset,count;
            if(version==1) { offset=24; count=520; if(bytes.Length<offset+count) return false; }
            else if(version==2) {
                offset=28; int characters=BitConverter.ToInt32(bytes,24);
                if(characters<2 || characters>32768 || characters>(bytes.Length-offset)/2) return false;
                count=characters*2;
            } else return false;
            try {
                deletedUtc=DateTime.FromFileTimeUtc(BitConverter.ToInt64(bytes,16));
                string value=Encoding.Unicode.GetString(bytes,offset,count);
                int zero=value.IndexOf('\0');
                if(zero<1) return false;
                value=value.Substring(0,zero);
                if(value.Length<4 || value[1]!=':' || value[2]!='\\' || value.IndexOfAny(Path.GetInvalidPathChars())>=0) return false;
                originalPath=Path.GetFullPath(value); return true;
            } catch(ArgumentException) { return false; }
            catch(NotSupportedException) { return false; }
            catch(PathTooLongException) { return false; }
        }
        public static bool IsDirectDesktopItem(string originalPath,string[] desktops) {
            try {
                string parent=Path.GetDirectoryName(Path.GetFullPath(originalPath));
                if(string.IsNullOrEmpty(parent)) return false;
                parent=parent.TrimEnd('\\');
                return desktops.Any(p=>string.Equals(parent,p.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase));
            } catch(ArgumentException) { return false; }
            catch(NotSupportedException) { return false; }
            catch(PathTooLongException) { return false; }
        }
    }

    // Both events can arrive in either order. A deletion without a fresh recycle record is ignored,
    // so moving/renaming desktop files and permanent deletion never produce a fake "eating" event.
    internal sealed class DesktopRecycleMatch
    {
        readonly Dictionary<string,DateTime> desktopDeletes=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,DateTime> recycled=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly string[] desktops;
        DateTime lastReaction=DateTime.MinValue;
        public DesktopRecycleMatch(string[] desktops) { this.desktops=desktops; }
        public void Clear() { desktopDeletes.Clear(); recycled.Clear(); }
        public void RecordDesktopDeletion(string path,DateTime observedUtc) {
            if(RecycledDesktopItem.IsDirectDesktopItem(path,desktops)) desktopDeletes[path]=observedUtc;
        }
        public void RecordRecycle(string path,DateTime deletedUtc,DateTime observedUtc) {
            if(Math.Abs((observedUtc-deletedUtc).TotalSeconds)<=5 && RecycledDesktopItem.IsDirectDesktopItem(path,desktops))
                recycled[path]=deletedUtc;
        }
        public bool Consume(DateTime now) {
            foreach(var path in desktopDeletes.Where(p=>(now-p.Value).TotalSeconds>6).Select(p=>p.Key).ToArray()) desktopDeletes.Remove(path);
            foreach(var path in recycled.Where(p=>(now-p.Value).TotalSeconds>6).Select(p=>p.Key).ToArray()) recycled.Remove(path);
            bool found=false;
            foreach(var item in recycled.ToArray()) {
                DateTime observed;
                if(!desktopDeletes.TryGetValue(item.Key,out observed) || Math.Abs((observed-item.Value).TotalSeconds)>5) continue;
                found=true; desktopDeletes.Remove(item.Key); recycled.Remove(item.Key);
            }
            if(!found || (now-lastReaction).TotalSeconds<3) return false;
            lastReaction=now; return true;
        }
    }
}
