using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Threading;
using ApexPing;

class AudioTests
{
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
    sealed class Device : IPcmDevice
    {
        readonly object gate=new object();
        readonly List<byte[]> writes=new List<byte[]>();
        int queued;
        public bool Closed;
        public int QueuedBuffers { get { lock(gate) return queued; } }
        public int Count { get { lock(gate) return writes.Count; } }
        public byte[] At(int index) { lock(gate) return writes[index]; }
        public void Write(byte[] samples) { lock(gate) { if(Closed) throw new Exception("write after close"); writes.Add(samples); queued++; } }
        public void Complete() { lock(gate) queued=0; }
        public void Dispose() { lock(gate) { Closed=true; queued=0; } }
    }
    static string Wave(string folder,string name,int encoding,int bits,int channels,byte[] data,bool extensible=false) {
        string path=Path.Combine(folder,name+".wav");
        using(var writer=new BinaryWriter(File.Create(path))) {
            int fmtLength=extensible ? 40 : 16,padding=data.Length&1;
            writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(20+fmtLength+data.Length+padding);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(fmtLength); writer.Write((ushort)(extensible ? 65534 : encoding));
            writer.Write((ushort)channels); writer.Write(48000); writer.Write(48000*channels*bits/8); writer.Write((ushort)(channels*bits/8)); writer.Write((ushort)bits);
            if(extensible) { writer.Write((ushort)22); writer.Write((ushort)bits); writer.Write(channels==1 ? 4 : 3); writer.Write(new Guid(encoding==1 ? "00000001-0000-0010-8000-00aa00389b71" : "00000003-0000-0010-8000-00aa00389b71").ToByteArray()); }
            writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(data.Length); writer.Write(data); if(padding!=0) writer.Write((byte)0);
        }
        return path;
    }
    static byte[] Int16(params short[] values) {
        var bytes=new byte[values.Length*2]; for(int i=0;i<values.Length;i++) { bytes[i*2]=(byte)values[i]; bytes[i*2+1]=(byte)(values[i]>>8); } return bytes;
    }
    static void AllSamples(byte[] data,short expected,string label) {
        bool valid=data.Length>0;
        for(int i=0;i<data.Length;i+=2) if(BitConverter.ToInt16(data,i)!=expected) { valid=false; break; }
        Check(valid,label);
    }
    static void WaitFor(Func<bool> condition,string label) {
        DateTime limit=DateTime.UtcNow.AddSeconds(5);
        while(!condition() && DateTime.UtcNow<limit) Thread.Sleep(5);
        Check(condition(),label);
    }
    static void Formats(string folder) {
        var pcm=PcmWaveData.Load(Wave(folder,"pcm16",1,16,1,Int16(20000,-20000,32767,-32768)));
        Check(pcm.Channels==1 && pcm.SampleRate==48000 && pcm.Frames==4,"PCM format and frame count");
        Check(BitConverter.ToInt16(pcm.Render(0,4,.08),0)==1600 && BitConverter.ToInt16(pcm.Render(0,4,.08),2)==-1600,"non-silent samples carry selected gain before output");
        Check(BitConverter.ToInt16(pcm.Render(0,4,1),6)==-32768,"full gain preserves negative limit");
        AllSamples(pcm.Render(0,4,0),0,"zero gain creates actual zero samples");
        AllSamples(pcm.Render(0,4,double.NaN),0,"NaN gain creates silence");
        AllSamples(pcm.Render(0,4,double.PositiveInfinity),0,"infinite gain creates silence");
        AllSamples(pcm.Render(0,4,-1),0,"negative gain creates silence");
        Check(BitConverter.ToInt16(pcm.Render(0,4,2),0)==20000,"gain cannot exceed unity");
        var eight=PcmWaveData.Load(Wave(folder,"pcm8",1,8,1,new byte[]{0,128,255}));
        Check(eight.Samples[0]==-32768 && eight.Samples[1]==0 && eight.Samples[2]==32512,"unsigned PCM8 and odd chunk padding");
        var twentyFour=PcmWaveData.Load(Wave(folder,"pcm24",1,24,1,new byte[]{0,0,128,0,0,0,255,255,127}));
        Check(twentyFour.Samples[0]==-32768 && twentyFour.Samples[1]==0 && twentyFour.Samples[2]==32767,"PCM24 sign and range");
        byte[] wide=new byte[12]; Array.Copy(BitConverter.GetBytes(int.MinValue),0,wide,0,4); Array.Copy(BitConverter.GetBytes(int.MaxValue),0,wide,8,4);
        var thirtyTwo=PcmWaveData.Load(Wave(folder,"pcm32",1,32,1,wide));
        Check(thirtyTwo.Samples[0]==-32768 && thirtyTwo.Samples[2]==32767,"PCM32 sign and range");
        float[] floating={-.5f,.5f,float.NaN,float.PositiveInfinity,2f}; byte[] floats=new byte[floating.Length*4];
        for(int i=0;i<floating.Length;i++) Array.Copy(BitConverter.GetBytes(floating[i]),0,floats,i*4,4);
        var ieee=PcmWaveData.Load(Wave(folder,"float",3,32,1,floats));
        Check(ieee.Samples[0]==-16384 && ieee.Samples[1]==16384 && ieee.Samples[2]==0 && ieee.Samples[3]==0 && ieee.Samples[4]==32767,"float WAV clips safely and silences invalid samples");
        var stereo=PcmWaveData.Load(Wave(folder,"stereo",1,16,2,Int16(20000,-12000,4000,-4000),true));
        Check(stereo.Frames==2 && stereo.Channels==2,"extensible PCM stereo format");
        Check(BitConverter.ToInt16(stereo.Render(0,1,.1),0)==2000 && BitConverter.ToInt16(stereo.Render(0,1,.1),2)==-1200,"same gain applies independently to both channels");
        bool rejected=false;
        try { PcmWaveData.Load(Wave(folder,"compressed",6,8,1,new byte[]{1,2})); } catch(IOException) { rejected=true; }
        Check(rejected,"unsupported compression is rejected before playback");
        string truncated=Wave(folder,"truncated",1,16,1,Int16(1234));
        using(var stream=File.OpenWrite(truncated)) stream.SetLength(43);
        rejected=false; try { PcmWaveData.Load(truncated); } catch(IOException) { rejected=true; }
        Check(rejected,"truncated RIFF is rejected before playback");
    }
    static void BufferedGain(string folder) {
        var samples=new short[48000]; for(int i=0;i<samples.Length;i++) samples[i]=20000;
        string a=Wave(folder,"non-silent-a",1,16,1,Int16(samples));
        for(int i=0;i<samples.Length;i++) samples[i]=-16000;
        string b=Wave(folder,"non-silent-b",1,16,1,Int16(samples));
        var devices=new List<Device>();
        Func<IAudioOutput> factory=delegate { return new PcmAudioOutput(delegate(PcmWaveData data) { var d=new Device(); devices.Add(d); return d; }); };
        var settings=new Settings { Volume=.08 };
        using(var audio=new AudioPlayback(settings,factory)) {
            audio.Play(a); var first=devices[0]; WaitFor(()=>first.Count==3,"first PCM buffers queued");
            for(int i=0;i<3;i++) AllSamples(first.At(i),1600,"first-play output bytes have 8 percent gain / "+i);
            audio.Play(a); var repeat=devices[1]; WaitFor(()=>repeat.Count==3,"repeat PCM buffers queued");
            Check(first.Closed,"replay resets and closes prior native queue");
            for(int i=0;i<3;i++) AllSamples(repeat.At(i),1600,"repeat output bytes match first-play gain / "+i);
            audio.Play(b); var second=devices[2]; WaitFor(()=>second.Count==3,"different voice buffers queued");
            Check(repeat.Closed,"switch closes previous queue before new voice");
            for(int i=0;i<3;i++) AllSamples(second.At(i),-1280,"different voice starts at 8 percent gain / "+i);
            settings.Volume=.03; audio.ApplyVolume(); second.Complete(); WaitFor(()=>second.Count==6,"live volume refills next bounded queue");
            for(int i=3;i<6;i++) AllSamples(second.At(i),-480,"live slider scales submitted audio bytes / "+i);
            settings.Muted=true; audio.ApplyVolume(); second.Complete(); WaitFor(()=>second.Count==9,"mute refills next queue");
            for(int i=6;i<9;i++) AllSamples(second.At(i),0,"mute submits actual silence / "+i);
            settings.Muted=false; settings.Volume=.13; audio.ApplyVolume(); second.Complete(); WaitFor(()=>second.Count==12,"unmute refills next queue");
            for(int i=9;i<12;i++) AllSamples(second.At(i),-2080,"unmute uses latest volume / "+i);
            settings.Volume=0; audio.ApplyVolume(); second.Complete(); WaitFor(()=>second.Count==15,"zero volume refills next queue");
            for(int i=12;i<15;i++) AllSamples(second.At(i),0,"zero slider submits actual silence / "+i);
            audio.Stop(); int stopped=second.Count; Thread.Sleep(80);
            Check(second.Closed && second.Count==stopped,"stop drains/resets device and no later bytes are submitted");
            settings.Volume=.08;
            for(int i=0;i<12;i++) audio.Play(i%2==0 ? a : b);
            var last=devices[devices.Count-1]; WaitFor(()=>last.Count==3,"rapid switch final voice queued");
            for(int i=0;i<devices.Count-1;i++) Check(devices[i].Closed,"rapid switching closes earlier native output / "+i);
            audio.Dispose(); Check(last.Closed,"dispose closes current native output");
        }
        using(var failing=new AudioPlayback(settings,delegate { return new PcmAudioOutput(delegate(PcmWaveData data) { throw new IOException("no audio device"); }); })) {
            failing.Play(a); Check(failing.LastError=="no audio device" && failing.CurrentOutput==null,"device-open failure is reported and releases output");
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
    static bool RealDevice(string folder) {
        if(WaveOutDevice.waveOutGetNumDevs()==0) { Console.WriteLine("SKIP: native PCM device check (Windows reports no audio output devices)"); return false; }
        string a=Wave(folder,"silent-device-a",1,16,1,new byte[48000]),b=Wave(folder,"silent-device-b",3,32,2,new byte[48000*4]);
        var settings=new Settings { Volume=.08 }; settings.Sounds[0]=a; settings.Sounds[1]=b;
        using(var audio=new AudioService(settings,Path.Combine(folder,"tones"),new VoicePackLibrary(Path.Combine(folder,"no-packs")))) {
            for(int i=0;i<8;i++) {
                audio.Play(i%2); Check(audio.LastError==null && audio.CurrentOutput!=null,"native PCM start / "+i);
                DateTime until=DateTime.UtcNow.AddMilliseconds(45);
                PumpUntil(()=>DateTime.UtcNow>=until,"native PCM buffers processed / "+i);
                settings.Volume=.04; audio.ApplyVolume(); Check(Near(audio.CurrentOutput.Volume,.04),"native PCM live gain / "+i);
                settings.Volume=0; audio.ApplyVolume(); Check(audio.CurrentOutput.IsMuted,"native PCM zero / "+i);
                settings.Volume=.08; audio.ApplyVolume();
                audio.Stop(); Check(audio.LastError==null,"native PCM stop releases buffers without driver errors / "+i);
            }
            audio.Play(0);
            DateTime completed=DateTime.UtcNow.AddMilliseconds(650);
            PumpUntil(()=>DateTime.UtcNow>=completed,"native PCM reaches end of WAV");
            Check(audio.LastError==null,"native PCM natural completion releases queued buffers");
        }
        return true;
    }
    [STAThread]
    static int Main(string[] args) {
        try {
            string folder=Path.Combine(Path.GetFullPath(args[0]),Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Lifecycle(folder); Formats(folder); BufferedGain(folder);
            bool real=RealDevice(folder);
            Console.WriteLine("PASS: "+checks+" audio checks (PCM output bytes, first/repeat/switch gain, formats, live volume, mute, cancellation; native device "+(real ? "passed" : "skipped: no output device")+")");
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
