using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Forms = System.Windows.Forms;

namespace ApexPing
{
    internal sealed class GestureEvent
    {
        public string Phase;
        public bool Emote, Badge, Moved;
        public Native.Point Origin, Position;
        public double Elapsed;
    }

    // Hooks run on their own message loop. Never render, load assets or save files here.
    internal sealed class InputService : IDisposable
    {
        readonly Action<GestureEvent> notify;
        readonly bool installHooks;
        readonly Func<int,bool> keyDown;
        readonly Thread thread;
        readonly ManualResetEvent ready = new ManualResetEvent(false);
        Forms.Control dispatcher;
        Forms.Timer watchdog;
        Native.HookProc mouseProc, keyProc;
        IntPtr mouseHook, keyHook;
        Exception startupError;
        volatile string pingTrigger = "Middle", emoteTrigger = "F8", badgeTrigger = "F2";
        volatile bool enabled = true, skipFullscreen = true;
        bool active, emote, badge, moved, cancelled, swallowRightUp, swallowEscapeUp;
        int heldKey;
        Native.Point origin, position;
        readonly Stopwatch elapsed = new Stopwatch();
        long lastMove;

        public InputService(Action<GestureEvent> handler, bool installHooks = true, Func<int,bool> keyState = null) {
            this.installHooks=installHooks; keyDown=keyState ?? Native.Down;
            notify = handler; thread = new Thread(Run) { IsBackground = true, Name = "ApexPing input" };
            thread.SetApartmentState(ApartmentState.STA); thread.Start();
            if (!ready.WaitOne(5000)) throw new TimeoutException("输入监听启动超时。");
            if (startupError != null) throw startupError;
        }
        void Run() {
            try {
                dispatcher = new Forms.Control(); var handle = dispatcher.Handle;
                mouseProc = MouseHook; keyProc = KeyHook;
                if(installHooks) {
                    mouseHook = Native.SetWindowsHookEx(14, mouseProc, Native.GetModuleHandle(null), 0);
                    keyHook = Native.SetWindowsHookEx(13, keyProc, Native.GetModuleHandle(null), 0);
                    if (mouseHook == IntPtr.Zero || keyHook == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "无法启动全局输入监听。");
                }
                watchdog=new Forms.Timer { Interval=250 };
                watchdog.Tick+=delegate {
                    // Our hooks suppress the trigger, so Windows' asynchronous key
                    // state is not a reliable release signal. Only the matching up
                    // event ends ownership; the watchdog only limits gesture time.
                    if(active && elapsed.Elapsed.TotalSeconds>15) Cancel();
                }; watchdog.Start();
                ready.Set(); Forms.Application.Run();
            } catch (Exception ex) { startupError = ex; ready.Set(); }
            finally {
                if (mouseHook != IntPtr.Zero) Native.UnhookWindowsHookEx(mouseHook);
                if (keyHook != IntPtr.Zero) Native.UnhookWindowsHookEx(keyHook);
                if(watchdog!=null) watchdog.Dispose();
                if (dispatcher != null) dispatcher.Dispose();
            }
        }
        public void Configure(Settings s, bool running, bool forceCancel = false) {
            string nextPing=s.PingTrigger, nextEmote=s.EmoteTrigger, nextBadge=s.BadgeTrigger;
            bool nextFullscreen=s.SkipFullscreen;
            if (dispatcher != null && dispatcher.IsHandleCreated) dispatcher.BeginInvoke((Action)delegate {
                bool changed=pingTrigger!=nextPing || emoteTrigger!=nextEmote || badgeTrigger!=nextBadge || skipFullscreen!=nextFullscreen || enabled!=running;
                pingTrigger=nextPing; emoteTrigger=nextEmote; badgeTrigger=nextBadge; skipFullscreen=nextFullscreen; enabled=running;
                if(changed || forceCancel) Cancel();
            });
        }
        bool HasModifiers() { return keyDown(0x11) || keyDown(0x12) || keyDown(0x10) || keyDown(0x5B) || keyDown(0x5C); }
        void Send(string phase) {
            notify(new GestureEvent { Phase = phase, Emote = emote, Badge = badge, Moved = moved, Origin = origin, Position = position, Elapsed = elapsed.Elapsed.TotalMilliseconds });
        }
        bool Begin(bool isEmote, int key, Native.Point pt, bool isBadge = false) {
            if (active || !enabled || (skipFullscreen && Native.ForegroundIsFullscreen())) return false;
            active = true; cancelled = false; emote = isEmote; badge = isBadge; moved = false; heldKey = key;
            origin = position = pt; elapsed.Restart(); lastMove = 0; Send("begin"); return true;
        }
        void Cancel() {
            if (!active || cancelled) return;
            cancelled = true; Send("cancel");
            // Keep ownership of the matching release, even after pause or cancellation.
        }
        void End(Native.Point pt) {
            position = pt;
            if (!cancelled) Send("end");
            active = false; heldKey = 0; elapsed.Stop();
        }
        IntPtr MouseHook(int code, IntPtr w, IntPtr l) {
            if (code < 0) return Native.CallNextHookEx(mouseHook, code, w, l);
            var data = (Native.MouseData)Marshal.PtrToStructure(l, typeof(Native.MouseData));
            int msg = w.ToInt32(), key = 0; bool down = false, up = false;
            if (msg == 0x207 || msg == 0x208) { key = 4; down = msg == 0x207; up = !down; }
            if (msg == 0x20B || msg == 0x20C) { key = (data.Mouse >> 16) == 1 ? 5 : 6; down = msg == 0x20B; up = !down; }
            if (msg == 0x205 && swallowRightUp) { swallowRightUp = false; return new IntPtr(1); }
            if (active) {
                if (up && key == heldKey) { End(data.Pt); return new IntPtr(1); }
                if (down && key == heldKey) return new IntPtr(1);
                if (msg == 0x204 && !cancelled) { Cancel(); swallowRightUp = true; return new IntPtr(1); }
                if (msg == 0x200 && !cancelled) {
                    position = data.Pt;
                    if (Math.Abs(position.X - origin.X) + Math.Abs(position.Y - origin.Y) > 12) moved = true;
                    if (elapsed.ElapsedMilliseconds - lastMove >= 15) { lastMove = elapsed.ElapsedMilliseconds; Send("move"); }
                }
                if (msg == 0x201 && !cancelled) Cancel();
            }
            if (down && !active) {
                bool match = (key == 4 && (pingTrigger == "Middle" || (pingTrigger == "AltMiddle" && keyDown(0x12)))) || (key == 5 && pingTrigger == "X1") || (key == 6 && pingTrigger == "X2");
                bool modifiersOk = pingTrigger == "AltMiddle" ? !keyDown(0x11) && !keyDown(0x10) && !keyDown(0x5B) && !keyDown(0x5C) : !HasModifiers();
                if (match && modifiersOk && Begin(false, key, data.Pt)) return new IntPtr(1);
            }
            return Native.CallNextHookEx(mouseHook, code, w, l);
        }
        IntPtr KeyHook(int code, IntPtr w, IntPtr l) {
            if (code < 0) return Native.CallNextHookEx(keyHook, code, w, l);
            var data = (Native.KeyData)Marshal.PtrToStructure(l, typeof(Native.KeyData));
            int msg = w.ToInt32(), key = (int)data.Key;
            bool down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;
            if(up && key==27 && swallowEscapeUp) { swallowEscapeUp=false; return new IntPtr(1); }
            if (active && heldKey == key) {
                if (up) { Native.Point pt; Native.GetCursorPos(out pt); End(pt); }
                return new IntPtr(1);
            }
            if (active && down && key == 27 && !cancelled) { Cancel(); swallowEscapeUp=true; return new IntPtr(1); }
            if (active && down && key != 27) Cancel();
            if (down && !active && !HasModifiers()) {
                string name = key >= 0x70 && key <= 0x7B ? "F" + (key - 0x6F) : "";
                if (name == pingTrigger || name == emoteTrigger || name == badgeTrigger) {
                    Native.Point pt; Native.GetCursorPos(out pt);
                    if (Begin(name == emoteTrigger, key, pt, name == badgeTrigger)) return new IntPtr(1);
                }
            }
            return Native.CallNextHookEx(keyHook, code, w, l);
        }
        public void Dispose() {
            enabled = false;
            if (dispatcher != null && dispatcher.IsHandleCreated) {
                try { dispatcher.BeginInvoke((Action)delegate { Cancel(); Forms.Application.ExitThread(); }); }
                catch (InvalidOperationException) { }
            }
            thread.Join(2000); ready.Dispose();
        }
    }
}
