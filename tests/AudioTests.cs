using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Threading;
using ApexPing;

class AudioTests
{
    [DllImport("winmm.dll")]
    static extern uint waveOutGetNumDevs();
    // Simulates a graph that resets its native volume on Open while managed setters
    // still cache the previous value. This reproduces the first-play failure mode.
    sealed class Output : IAudioOutput
    {
        public event Action Opened;
        public event Action<Exception> Failed;
        double volume=.5;
        bool muted;
        public double NativeVolume=.5;
        public bool Ready, Closed;
        public int Opens, Stops;
        public readonly List<double> PlaybackVolumes=new List<double>();
        public double Volume {
            get { return volume; }
            set { if(volume!=value) { volume=value; if(!muted) NativeVolume=value; } }
        }
        public bool IsMuted {
            get { return muted; }
            set {
                if(value && !muted) { NativeVolume=0; muted=true; }
                else if(!value && muted) { muted=false; NativeVolume=volume; }
            }
        }
        public void Open(Uri path) { Opens++; Ready=false; NativeVolume=1; }
        public void Complete() { Ready=true; if(Opened!=null) Opened(); }
        public void Fail() { if(Failed!=null) Failed(new IOException("test failure")); }
        public void Play() {
            if(!Ready) throw new Exception("Playback started before file was ready.");
            PlaybackVolumes.Add(NativeVolume);
        }
        public void Stop() { Stops++; }
        public void Close() { Closed=true; }
    }
    static int checks;
    static void Check(bool value,string message) { checks++; if(!value) throw new Exception("FAIL: "+message); }
    static bool Near(double a,double b) { return Math.Abs(a-b)<.000001; }
    static void Lifecycle(string folder) {
        var settings=new Settings { Volume=.08 };
        var outputs=new List<Output>();
        Func<IAudioOutput> factory=delegate { var p=new Output(); outputs.Add(p); return p; };
        string a=Path.Combine(folder,"first.wav"), b=Path.Combine(folder,"second.wav");
        using(var audio=new AudioPlayback(settings,factory)) {
            audio.Play(a); var first=outputs[0];
            Check(first.PlaybackVolumes.Count==0 && first.IsMuted,"first file cannot play during loading");
            first.Complete();
            Check(first.PlaybackVolumes.Count==1 && Near(first.PlaybackVolumes[0],.08),"first play uses chosen native volume");
            audio.Play(a);
            Check(outputs.Count==1 && first.Opens==1 && first.PlaybackVolumes.Count==2,"same file replay reuses ready media");
            Check(Near(first.PlaybackVolumes[0],first.PlaybackVolumes[1]),"first and repeated play have identical gain");
            audio.Play(b); var second=outputs[1];
            Check(first.Closed && second.PlaybackVolumes.Count==0,"switching closes old file and waits for new one");
            second.Complete(); audio.Play(b);
            Check(second.PlaybackVolumes.Count==2 && Near(second.PlaybackVolumes[0],.08) && Near(second.PlaybackVolumes[1],.08),"second file first/repeat volume remains correct");
            settings.Volume=.03; audio.ApplyVolume();
            Check(Near(second.NativeVolume,.03),"slider changes current playback immediately");
            settings.Volume=0; audio.ApplyVolume();
            Check(second.IsMuted && second.NativeVolume==0,"zero slider immediately silences current playback");
            settings.Volume=.17; audio.ApplyVolume();
            Check(!second.IsMuted && Near(second.NativeVolume,.17),"raising volume updates current playback");
            settings.Muted=true; audio.ApplyVolume();
            Check(second.IsMuted && second.NativeVolume==0,"mute immediately silences current playback");
            settings.Muted=false; audio.ApplyVolume();
            audio.Play(a); var pending=outputs[2];
            settings.Volume=.04; audio.ApplyVolume();
            Check(pending.PlaybackVolumes.Count==0 && pending.IsMuted,"changing volume while loading cannot start playback");
            pending.Complete();
            Check(Near(pending.PlaybackVolumes[0],.04),"loaded file uses latest slider value");
            audio.Play(b); var cancelled=outputs[3];
            audio.Stop(); cancelled.Complete();
            Check(cancelled.Closed && cancelled.IsMuted && audio.CurrentOutput==null && cancelled.PlaybackVolumes.Count==0,"stop closes pending playback and ignores its late open");
            audio.Play(a); var stale=outputs[4];
            audio.Play(b); var newest=outputs[5];
            stale.Complete(); stale.Fail();
            Check(stale.PlaybackVolumes.Count==0 && audio.LastError==null,"late events from old file are ignored");
            newest.Complete();
            Check(newest.PlaybackVolumes.Count==1 && Near(newest.PlaybackVolumes[0],.04),"only latest rapid selection plays");
            audio.Play(a); var mutedPending=outputs[6];
            settings.Muted=true; audio.ApplyVolume(); mutedPending.Complete();
            settings.Muted=false; audio.ApplyVolume();
            Check(mutedPending.PlaybackVolumes.Count==0,"unmuting cannot resurrect a cancelled load");
            audio.Play(b); var zeroPending=outputs[7];
            settings.Volume=0; audio.ApplyVolume(); zeroPending.Complete();
            settings.Volume=.08; audio.ApplyVolume();
            Check(zeroPending.PlaybackVolumes.Count==0,"raising volume cannot resurrect a cancelled load");
            audio.Play(a); var failed=outputs[8]; failed.Fail();
            Check(audio.LastError=="test failure" && failed.Closed,"load failure releases output and reports error");
            audio.Play(a); var retry=outputs[9]; retry.Complete();
            Check(audio.LastError==null && retry.PlaybackVolumes.Count==1,"failed file can be retried");
            settings.Volume=double.NaN; audio.ApplyVolume();
            Check(retry.NativeVolume==0 && retry.IsMuted,"invalid gain cannot produce a loud sample");
            settings.Volume=.08; audio.Play(b); var disposing=outputs[10];
            audio.Dispose(); disposing.Complete();
            Check(disposing.Closed && disposing.PlaybackVolumes.Count==0,"dispose cancels pending callbacks");
        }
    }
    static void Silence(string path) {
        using(var w=new BinaryWriter(File.Create(path))) {
            const int samples=48000;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36+samples*2);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(48000); w.Write(96000); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(samples*2); w.Write(new byte[samples*2]);
        }
    }
    static void PumpUntil(Func<bool> condition,string label) {
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer(DispatcherPriority.Background) { Interval=TimeSpan.FromMilliseconds(10) };
        DateTime deadline=DateTime.UtcNow.AddSeconds(8);
        timer.Tick+=delegate { if(condition() || DateTime.UtcNow>=deadline) frame.Continue=false; };
        timer.Start(); Dispatcher.PushFrame(frame); timer.Stop();
        Check(condition(),label);
    }
    static bool RealWpf(string folder) {
        // WPF needs an audio renderer even for a silent WAV. Hosted Windows
        // machines can have no output devices; all simulated tests still run.
        if(waveOutGetNumDevs()==0) {
            Console.WriteLine("SKIP: real WPF playback (Windows reports no audio output devices)");
            return false;
        }
        string a=Path.Combine(folder,"silent-a.wav"), b=Path.Combine(folder,"silent-b.wav");
        Silence(a); Silence(b);
        var settings=new Settings { Volume=.08 };
        settings.Sounds[0]=a; settings.Sounds[1]=b;
        using(var audio=new AudioService(settings,Path.Combine(folder,"tones"),new VoicePackLibrary(Path.Combine(folder,"no-packs")))) {
            audio.Play(0); var first=audio.CurrentPlayer;
            Check(first!=null && first.IsMuted,"real WPF file starts muted");
            bool opened=false; first.MediaOpened+=delegate { opened=true; };
            settings.Volume=.04; audio.ApplyVolume();
            PumpUntil(()=>opened || audio.LastError!=null,"real WPF opened first WAV");
            Check(audio.LastError==null && !first.IsMuted && Near(first.Volume,.04),"real WPF open applies latest volume before playback; LastError="+(audio.LastError ?? "<none>"));
            audio.Play(0);
            Check(object.ReferenceEquals(first,audio.CurrentPlayer) && Near(first.Volume,.04),"real WPF repeat retains gain and player");
            audio.Play(1); var second=audio.CurrentPlayer;
            Check(!object.ReferenceEquals(first,second) && second.IsMuted,"real WPF new file gets separate muted output");
            opened=false; second.MediaOpened+=delegate { opened=true; };
            PumpUntil(()=>opened || audio.LastError!=null,"real WPF opened second WAV");
            Check(audio.LastError==null && !second.IsMuted && Near(second.Volume,.04),"real WPF new file starts at chosen gain; LastError="+(audio.LastError ?? "<none>"));
            audio.Play(1);
            Check(Near(second.Volume,.04),"real WPF repeat second file retains gain");
            settings.Volume=.01; audio.ApplyVolume();
            Check(Near(second.Volume,.01),"real WPF live slider changes gain");
            settings.Volume=0; audio.ApplyVolume();
            Check(second.Volume==0 && second.IsMuted,"real WPF zero volume is silent");
            settings.Volume=.08;
            audio.Play(0); var pending=audio.CurrentPlayer;
            audio.Stop();
            Check(audio.CurrentPlayer==null && pending.Source==null,"real WPF stop closes and releases pending output");
            // Drain native callbacks, including a possible late MediaOpened. A stopped
            // graph may expose a small decoder timestamp, so test the cancellation
            // contract directly: it stays closed and cannot be reattached. WPF Close
            // resets IsMuted to its default, so Source is the resource-lifetime check.
            DateTime observeUntil=DateTime.UtcNow.AddMilliseconds(400);
            PumpUntil(()=>DateTime.UtcNow>=observeUntil,"real WPF cancelled load callback observation completes");
            Check(audio.LastError==null && audio.CurrentPlayer==null && pending.Source==null,"real WPF late callbacks cannot revive a cancelled load");
            audio.Play(0); var retry=audio.CurrentPlayer;
            Check(retry!=null && !object.ReferenceEquals(pending,retry) && retry.IsMuted,"real WPF replay after cancelled load creates a fresh muted output");
            opened=false; retry.MediaOpened+=delegate { opened=true; };
            PumpUntil(()=>opened || audio.LastError!=null,"real WPF cancelled file can reopen");
            Check(audio.LastError==null && !retry.IsMuted && Near(retry.Volume,.08),"real WPF replay after cancellation uses chosen gain; LastError="+(audio.LastError ?? "<none>"));
        }
        return true;
    }
    [STAThread]
    static int Main(string[] args) {
        try {
            string folder=Path.Combine(Path.GetFullPath(args[0]),Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Lifecycle(folder);
            bool realWpf=RealWpf(folder);
            Console.WriteLine("PASS: "+checks+" audio checks (first/repeat gain, rapid switching, cancellation, live volume; real WPF "+(realWpf ? "passed" : "skipped: no output device")+")");
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
