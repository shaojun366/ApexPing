using System;
using System.Collections.Generic;
using ApexPing;

class PetPointerTests
{
    static int checks;
    static void Check(bool condition,string message) { checks++; if(!condition) throw new Exception(message); }
    static PetPointerGesture Create(List<string> events) { return new PetPointerGesture(.5,8,10,4,5,events.Add); }
    static void Click(PetPointerGesture gesture,double now,double x,double y,string region) {
        gesture.Down(now,x,y,region); gesture.Up(now+.05,x,y);
    }
    static void Empty(PetPointerGesture gesture,string message) {
        Check(!gesture.IsDown && !gesture.IsDragging && !gesture.HasPending,message);
    }
    static void DelayedSingles() {
        foreach(string region in new [] { "head","body","tail" }) {
            var events=new List<string>(); var gesture=Create(events);
            Click(gesture,0,100,100,region);
            Check(events.Count==0 && gesture.HasPending && !gesture.IsDown,region+" waits for double click");
            gesture.Advance(.499);
            Check(events.Count==0,region+" does not fire before deadline");
            gesture.Advance(.5);
            Check(events.Count==1 && events[0]==region,region+" fires at deadline");
            Empty(gesture,region+" clears completed click");
            gesture.Advance(100); gesture.Up(101,100,100);
            Check(events.Count==1,region+" cannot repeat after completion or stray release");
        }
        var fallbackEvents=new List<string>(); var fallback=Create(fallbackEvents);
        Click(fallback,0,0,0,null); fallback.Advance(1);
        Check(fallbackEvents.Count==1 && fallbackEvents[0]=="body","unknown region uses body");
    }
    static void DoubleClicks() {
        var events=new List<string>(); var gesture=Create(events);
        Click(gesture,0,100,100,"head"); gesture.Down(.2,103,104,"tail");
        Check(gesture.IsDown && gesture.HasPending,"second press reserves delayed single");
        gesture.Advance(2);
        Check(events.Count==0,"reserved second press does not fire expired first single");
        gesture.Up(2.1,103,104);
        Check(events.Count==1 && events[0]=="jump","slow stationary second press remains a double click");
        Empty(gesture,"double release clears all state"); gesture.Advance(3);
        Check(events.Count==1,"double does not emit a later single");
        Click(gesture,3,100,100,"tail"); gesture.Advance(3.6);
        Check(events.Count==2 && events[1]=="tail","third click begins a new gesture");

        events.Clear(); gesture=Create(events);
        Click(gesture,0,0,0,"head"); gesture.Down(.5,4,5,"body"); gesture.Up(.55,4,5);
        Check(events.Count==1 && events[0]=="jump","time and double rectangle boundaries are inclusive");
        Empty(gesture,"boundary double has no residual click");

        events.Clear(); gesture=Create(events);
        Click(gesture,0,0,0,"head"); gesture.Down(.5001,0,0,"tail"); gesture.Up(.55,0,0);
        Check(events.Count==1 && events[0]=="head" && gesture.HasPending,"late second press is separate");
        gesture.Advance(1.01);
        Check(events.Count==2 && events[1]=="tail","late second single fires once");
    }
    static void SeparateClicks() {
        foreach(var offset in new [] { new [] { 4.001,0.0 },new [] { 0.0,5.001 },new [] { -4.001,0.0 },new [] { 0.0,-5.001 } }) {
            var events=new List<string>(); var gesture=Create(events);
            Click(gesture,0,100,100,"head"); gesture.Down(.2,100+offset[0],100+offset[1],"tail");
            gesture.Advance(1);
            Check(events.Count==0,"distant pressed click waits until it is known not to be a drag");
            gesture.Up(1.1,100+offset[0],100+offset[1]);
            Check(events.Count==1 && events[0]=="head" && gesture.HasPending,"distant release resolves first single");
            gesture.Advance(1.1);
            Check(events.Count==2 && events[1]=="tail","distant click resolves second separately");
            Empty(gesture,"separate clicks finish cleanly");
        }
    }
    static void Dragging() {
        foreach(var offset in new [] { new [] { 4.001,0.0 },new [] { 0.0,5.001 },new [] { -4.001,0.0 },new [] { 0.0,-5.001 } }) {
            var events=new List<string>(); var gesture=Create(events);
            gesture.Down(0,100,100,"head"); gesture.Move(.1,100+offset[0],100+offset[1]);
            Check(gesture.IsDown && gesture.IsDragging && !gesture.HasPending,"crossing drag threshold starts drag");
            gesture.Move(.2,100,100); gesture.Up(.3,100,100); gesture.Advance(1);
            Check(events.Count==0,"moving back after drag cannot click");
            Empty(gesture,"drag release clears state");
        }
        var exactEvents=new List<string>(); var exact=Create(exactEvents);
        exact.Down(0,100,100,"body"); exact.Move(.1,104,105);
        Check(!exact.IsDragging,"exact drag threshold remains a click");
        exact.Up(.2,104,105); exact.Advance(.5);
        Check(exactEvents.Count==1 && exactEvents[0]=="body","boundary movement emits valid single");

        foreach(double secondX in new [] { 102.0,150.0 }) {
            var events=new List<string>(); var gesture=Create(events);
            Click(gesture,0,100,100,"head"); gesture.Down(.2,secondX,100,"tail");
            gesture.Move(.3,secondX+4.01,100); gesture.Advance(1); gesture.Up(1.1,secondX+4.01,100);
            gesture.Advance(2);
            Check(events.Count==0,"second drag cancels pending first for both near and distant presses");
            Empty(gesture,"second drag clears both clicks");
        }
        var originEvents=new List<string>(); var origin=Create(originEvents);
        Click(origin,0,100,100,"head"); origin.Down(.2,104,100,"body"); origin.Move(.3,108,100);
        Check(!origin.IsDragging,"second drag uses its own origin, not first click origin");
        origin.Up(.4,108,100);
        Check(originEvents.Count==1 && originEvents[0]=="jump","second press at rectangle edge allows its own non-drag movement");

        var releaseEvents=new List<string>(); var release=Create(releaseEvents);
        release.Down(0,100,100,"head"); release.Up(.1,110,100); release.Advance(1);
        Check(releaseEvents.Count==0,"release detects drag even without an intermediate move event");
        Empty(release,"release-only drag clears state");
    }
    static void Cancellation() {
        foreach(string reason in new [] { "lost capture","context menu","hidden pet","mode change","dispose" }) {
            var events=new List<string>(); var gesture=Create(events);
            Click(gesture,0,100,100,"head"); gesture.Cancel(); gesture.Advance(1);
            Check(events.Count==0,reason+" cancels delayed single");
            Empty(gesture,reason+" clears pending state");
            Click(gesture,2,100,100,"head"); gesture.Down(2.2,100,100,"body"); gesture.Cancel();
            gesture.Up(2.3,100,100); gesture.Advance(3);
            Check(events.Count==0,reason+" cancels reserved double and ignores its stray release");
            Empty(gesture,reason+" clears reserved double");
            gesture.Down(4,100,100,"tail"); gesture.Move(4.1,150,100); gesture.Cancel();
            Empty(gesture,reason+" clears drag immediately");
            Click(gesture,5,100,100,"tail"); gesture.Advance(6);
            Check(events.Count==1 && events[0]=="tail",reason+" allows a fresh future click");
        }
    }
    static void SlowAndIrregularInput() {
        var events=new List<string>(); var gesture=Create(events);
        gesture.Down(0,100,100,"head"); gesture.Advance(5);
        Check(events.Count==0 && gesture.IsDown,"holding first click cannot trigger interaction");
        gesture.Up(5,100,100);
        Check(events.Count==1 && events[0]=="head","slow stationary first click is accepted at release");
        Empty(gesture,"slow click has no further deadline");
        gesture.Move(6,100,100); gesture.Up(6,100,100); gesture.Advance(7);
        Check(events.Count==1,"orphaned movement/release cannot trigger interaction");

        events.Clear(); gesture=Create(events);
        gesture.Down(0,100,100,"head"); gesture.Down(.1,150,150,"tail"); gesture.Up(.2,100,100); gesture.Advance(.5);
        Check(events.Count==1 && events[0]=="head","duplicate press cannot replace original hit or drag origin");

        foreach(double invalid in new [] { double.NaN,double.PositiveInfinity,double.NegativeInfinity }) {
            events.Clear(); gesture=Create(events);
            Click(gesture,0,100,100,"head"); gesture.Advance(invalid);
            Empty(gesture,"invalid clock cancels pending input");
            gesture.Down(1,100,100,"head"); gesture.Move(1.1,invalid,100); gesture.Up(1.2,100,100); gesture.Advance(2);
            Check(events.Count==0,"invalid pointer sample cannot create an interaction");
            Empty(gesture,"invalid pointer cancels press");
        }
        var callbackEvents=new List<string>(); PetPointerGesture callbackGesture=null;
        callbackGesture=new PetPointerGesture(.5,8,10,4,5,action=> { callbackEvents.Add(action); callbackGesture.Cancel(); });
        Click(callbackGesture,0,0,0,"head"); Click(callbackGesture,.2,20,0,"tail"); callbackGesture.Advance(2);
        Check(callbackEvents.Count==1 && callbackEvents[0]=="head","callback cancellation does not resurrect queued second click");
        Empty(callbackGesture,"callback cancellation is final");
    }
    static int Main() {
        try {
            DelayedSingles(); DoubleClicks(); SeparateClicks(); Dragging(); Cancellation(); SlowAndIrregularInput();
            Console.WriteLine("PASS: "+checks+" pet pointer gesture checks"); return 0;
        } catch(Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
