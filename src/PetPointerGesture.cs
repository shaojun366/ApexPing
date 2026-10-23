using System;

namespace ApexPing
{
    // The caller supplies one monotonic clock and physical screen coordinates. No global
    // input is observed: only presses that actually hit the pet belong to this gesture.
    internal sealed class PetPointerGesture
    {
        readonly double doubleClickSeconds,doubleClickHalfWidth,doubleClickHalfHeight,dragWidth,dragHeight;
        readonly Action<string> interaction;
        double downAt,downX,downY,pendingDownAt,pendingX,pendingY;
        string region,pendingRegion;
        bool doublePress;

        public bool IsDown { get; private set; }
        public bool IsDragging { get; private set; }
        public bool HasPending { get { return pendingRegion!=null; } }

        public PetPointerGesture(double doubleClickSeconds,double doubleClickWidth,double doubleClickHeight,
            double dragWidth,double dragHeight,Action<string> interaction) {
            if(!Finite(doubleClickSeconds) || doubleClickSeconds<=0) throw new ArgumentOutOfRangeException("doubleClickSeconds");
            if(!Finite(doubleClickWidth) || doubleClickWidth<0) throw new ArgumentOutOfRangeException("doubleClickWidth");
            if(!Finite(doubleClickHeight) || doubleClickHeight<0) throw new ArgumentOutOfRangeException("doubleClickHeight");
            if(!Finite(dragWidth) || dragWidth<0) throw new ArgumentOutOfRangeException("dragWidth");
            if(!Finite(dragHeight) || dragHeight<0) throw new ArgumentOutOfRangeException("dragHeight");
            if(interaction==null) throw new ArgumentNullException("interaction");
            this.doubleClickSeconds=doubleClickSeconds;
            doubleClickHalfWidth=doubleClickWidth/2; doubleClickHalfHeight=doubleClickHeight/2;
            this.dragWidth=dragWidth; this.dragHeight=dragHeight; this.interaction=interaction;
        }

        static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
        bool ValidPoint(double now,double x,double y) {
            if(Finite(now) && Finite(x) && Finite(y)) return true;
            Cancel(); return false;
        }
        void ClearPending() { pendingRegion=null; }

        public void Down(double now,double x,double y,string hitRegion) {
            if(!ValidPoint(now,x,y) || IsDown) return;
            // Windows double-click timing is measured between presses, not releases.
            // Once the second press qualifies, holding it past the deadline is fine.
            doublePress=HasPending && now>=pendingDownAt && now-pendingDownAt<=doubleClickSeconds
                && Math.Abs(x-pendingX)<=doubleClickHalfWidth && Math.Abs(y-pendingY)<=doubleClickHalfHeight;
            downAt=now; downX=x; downY=y;
            region=hitRegion=="head" || hitRegion=="tail" ? hitRegion : "body";
            IsDown=true; IsDragging=false;
        }

        public void Move(double now,double x,double y) {
            if(!ValidPoint(now,x,y) || !IsDown || IsDragging) return;
            // Each press has its own drag origin, including the second of a double click.
            if(Math.Abs(x-downX)>dragWidth || Math.Abs(y-downY)>dragHeight) {
                IsDragging=true; doublePress=false; ClearPending();
            }
        }

        public void Up(double now,double x,double y) {
            if(!ValidPoint(now,x,y) || !IsDown) return;
            Move(now,x,y); // Release can be the first event outside the drag threshold.
            IsDown=false;
            if(IsDragging) { IsDragging=false; doublePress=false; ClearPending(); return; }
            if(doublePress) {
                doublePress=false; ClearPending(); interaction("jump"); return;
            }
            string previous=pendingRegion;
            pendingRegion=region; pendingDownAt=downAt; pendingX=downX; pendingY=downY;
            // A second press outside the double-click rectangle is a separate click.
            // Wait until its release so dragging/capture loss can still cancel the pair.
            if(previous!=null) interaction(previous);
            else Advance(now);
        }

        public void Advance(double now) {
            if(!Finite(now)) { Cancel(); return; }
            if(IsDown || !HasPending || now-pendingDownAt<doubleClickSeconds) return;
            string action=pendingRegion;
            ClearPending(); interaction(action);
        }

        // Use for true capture loss, context menus, hide, mode changes and disposal.
        // Do not call for the normal ReleaseMouseCapture following a successful Up.
        public void Cancel() {
            IsDown=false; IsDragging=false; doublePress=false; region=null; ClearPending();
        }
    }
}
