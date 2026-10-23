using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using ApexPing;
using Forms = System.Windows.Forms;

// Exercise the actual input thread and 250 ms timer. Feed callbacks directly so
// these checks do not inject keyboard/mouse input into the user's other apps.
class InputTests
{
    static InputService input;
    static Forms.Control dispatcher;
    static readonly List<string> events=new List<string>();
    static readonly BindingFlags privateInstance=BindingFlags.Instance|BindingFlags.NonPublic;
    static int checks;
    static GestureEvent lastGesture;
    static void Check(bool value,string name) { checks++; if(!value) throw new Exception("FAIL: "+name); }
    static object Call(string method,params object[] args) {
        return dispatcher.Invoke(new Func<object>(delegate { return typeof(InputService).GetMethod(method,privateInstance).Invoke(input,args); }));
    }
    static string Phases() { return (string)dispatcher.Invoke(new Func<string>(delegate { return string.Join(",",events); })); }
    static void Begin(int key) {
        dispatcher.Invoke((Action)delegate { events.Clear(); });
        Check((bool)Call("Begin",key==0x77,key,new Native.Point(300,300),key==0x71),"begin key "+key);
    }
    static void Hook(string method,int message,object data) {
        IntPtr memory=Marshal.AllocHGlobal(Marshal.SizeOf(data));
        try {
            Marshal.StructureToPtr(data,memory,false);
            Check((IntPtr)Call(method,0,new IntPtr(message),memory)==new IntPtr(1),"owned event swallowed: "+message);
        } finally { Marshal.FreeHGlobal(memory); }
    }
    static int Main() {
        try {
            using(input=new InputService(delegate(GestureEvent e) { events.Add(e.Phase); lastGesture=e; },false,delegate(int key) { return false; })) {
                dispatcher=(Forms.Control)typeof(InputService).GetField("dispatcher",privateInstance).GetValue(input);
                var settings=new Settings { SkipFullscreen=false };
                input.Configure(settings,true); Phases();
                // No physical key is down: this reproduces the state seen after
                // our hook consumes a trigger. The old watchdog cancels at 250 ms.
                Begin(4); Thread.Sleep(1100);
                Check(Phases()=="begin","middle hold survives four watchdog ticks without a release");
                settings.Volume=.2; input.Configure(settings,true); Thread.Sleep(300);
                Check(Phases()=="begin","unrelated settings do not cancel a held wheel");
                Hook("MouseHook",0x208,new Native.MouseData { Pt=new Native.Point(300,180) });
                Check(Phases()=="begin,end","middle release ends exactly once");
                Begin(0x77); Thread.Sleep(1100);
                Hook("KeyHook",0x100,new Native.KeyData { Key=0x77 });
                Check(Phases()=="begin","F8 hold and repeat do not cancel or reopen");
                Hook("KeyHook",0x101,new Native.KeyData { Key=0x77 });
                Check(Phases()=="begin,end","F8 release ends exactly once");
                Begin(4);
                Hook("MouseHook",0x204,new Native.MouseData());
                Hook("MouseHook",0x205,new Native.MouseData());
                Hook("MouseHook",0x208,new Native.MouseData());
                Check(Phases()=="begin,cancel","right-click cancellation never sends on trigger release");
                Begin(0x77);
                Hook("KeyHook",0x100,new Native.KeyData { Key=27 });
                Hook("KeyHook",0x101,new Native.KeyData { Key=27 });
                Hook("KeyHook",0x101,new Native.KeyData { Key=0x77 });
                Check(Phases()=="begin,cancel","Escape cancellation never sends on trigger release");
                Begin(4); input.Configure(settings,false); Phases();
                Hook("MouseHook",0x208,new Native.MouseData());
                Check(Phases()=="begin,cancel","pause cancels but still consumes release");
                input.Configure(settings,true); Phases(); Begin(4);
                settings.PingTrigger="F6"; input.Configure(settings,true); Phases();
                Hook("MouseHook",0x208,new Native.MouseData());
                Check(Phases()=="begin,cancel","trigger change cancels existing gesture");
                // Exercise the real F2 matching path, including auto-repeat.
                dispatcher.Invoke((Action)delegate { events.Clear(); });
                Hook("KeyHook",0x100,new Native.KeyData { Key=0x71 });
                Check(lastGesture.Badge && !lastGesture.Emote && lastGesture.Phase=="begin","F2 begins a badge gesture");
                Thread.Sleep(550);
                Hook("KeyHook",0x100,new Native.KeyData { Key=0x71 });
                Check(Phases()=="begin","F2 hold survives watchdog and repeat");
                Hook("KeyHook",0x101,new Native.KeyData { Key=0x71 });
                Check(Phases()=="begin,end" && lastGesture.Badge,"F2 release sends one badge end");
                Begin(0x71);
                Hook("KeyHook",0x100,new Native.KeyData { Key=27 });
                Hook("KeyHook",0x101,new Native.KeyData { Key=27 });
                Hook("KeyHook",0x101,new Native.KeyData { Key=0x71 });
                Check(Phases()=="begin,cancel","badge Escape cancels without throwing");
                Begin(0x71); settings.BadgeTrigger="F3"; input.Configure(settings,true); Phases();
                Hook("KeyHook",0x101,new Native.KeyData { Key=0x71 });
                Check(Phases()=="begin,cancel","rebinding F2 retains release ownership");
                dispatcher.Invoke((Action)delegate { events.Clear(); });
                Hook("KeyHook",0x100,new Native.KeyData { Key=0x72 });
                Check(lastGesture.Badge,"F3 alternative begins badge gesture");
                Hook("KeyHook",0x101,new Native.KeyData { Key=0x72 });
                settings.BadgeTrigger="Disabled"; input.Configure(settings,true); Phases();
                dispatcher.Invoke((Action)delegate { events.Clear(); });
                IntPtr keyMemory=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Native.KeyData)));
                try {
                    Marshal.StructureToPtr(new Native.KeyData { Key=0x71 },keyMemory,false);
                    Call("KeyHook",0,new IntPtr(0x100),keyMemory);
                    Call("KeyHook",0,new IntPtr(0x101),keyMemory);
                    Check(Phases()=="","disabled badges leave F2 unclaimed");
                } finally { Marshal.FreeHGlobal(keyMemory); }
                Begin(0x71); input.Configure(settings,false); Phases();
                Hook("KeyHook",0x101,new Native.KeyData { Key=0x71 });
                Check(Phases()=="begin,cancel","pause cancels badge and consumes release");
                input.Configure(settings,true); Phases();
                Begin(4); Thread.Sleep(15500);
                Check(Phases()=="begin,cancel","15 second safety timeout retained");
                Hook("MouseHook",0x208,new Native.MouseData());
                Check(Phases()=="begin,cancel","timeout never sends on release");
                Begin(4); Hook("MouseHook",0x208,new Native.MouseData());
                Check(Phases()=="begin,end","next gesture works after timeout release");
            }
            Console.WriteLine("PASS: "+checks+" input checks (real timer, holds, releases, cancellation, pause, timeout)"); return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
