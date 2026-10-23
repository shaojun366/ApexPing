using System;
using System.IO;
using System.Windows.Media;

namespace ApexPing
{
    internal sealed class WpfAudioOutput : IAudioOutput
    {
        internal readonly MediaPlayer Player = new MediaPlayer();
        public event Action Opened;
        public event Action<Exception> Failed;
        public WpfAudioOutput() {
            Player.MediaOpened+=delegate { if(Opened!=null) Opened(); };
            Player.MediaFailed+=delegate(object sender,ExceptionEventArgs e) { if(Failed!=null) Failed(e.ErrorException); };
        }
        public double Volume { get { return Player.Volume; } set { Player.Volume=value; } }
        public bool IsMuted { get { return Player.IsMuted; } set { Player.IsMuted=value; } }
        public void Open(Uri source) { Player.Open(source); }
        public void Play() { Player.Play(); }
        public void Stop() { Player.Stop(); }
        public void Close() { Player.Close(); }
    }

    internal sealed class AudioService : IDisposable
    {
        readonly Settings settings;
        readonly VoicePackLibrary voicePacks;
        readonly AudioPlayback playback;
        readonly string[] defaults = new string[10];
        public string LastError { get { return playback.LastError; } }
        internal MediaPlayer CurrentPlayer {
            get { var active=playback.CurrentOutput as WpfAudioOutput; return active==null ? null : active.Player; }
        }
        public AudioService(Settings settings, string folder, VoicePackLibrary voicePacks) {
            this.settings = settings; this.voicePacks = voicePacks; Directory.CreateDirectory(folder);
            playback=new AudioPlayback(settings,delegate { return new WpfAudioOutput(); });
            for (int i=0;i<10;i++) { defaults[i] = Path.Combine(folder,"ping-"+i+".wav"); if(!File.Exists(defaults[i])) WriteTone(defaults[i],i); }
        }
        public void Play(int index) {
            string path = voicePacks.Resolve(settings,index) ?? defaults[index];
            playback.Play(path);
        }
        public void ApplyVolume() { playback.ApplyVolume(); }
        public static void ValidateWav(string path) {
            if (new FileInfo(path).Length > 10*1024*1024) throw new IOException("音效不能超过 10 MB。");
            using (var r = new BinaryReader(File.OpenRead(path))) {
                if (new string(r.ReadChars(4)) != "RIFF") throw new IOException("请选择有效的 WAV 音效。");
                r.ReadInt32(); if (new string(r.ReadChars(4)) != "WAVE") throw new IOException("请选择有效的 WAV 音效。");
            }
        }
        static void WriteTone(string path, int kind) {
            const int sampleRate = 22050; int samples = (int)(sampleRate * .28);
            using (var w = new BinaryWriter(File.Create(path))) {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36+samples*2);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(sampleRate); w.Write(sampleRate*2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(samples*2);
                double frequency = new double[] { 620,880,660,990,740,550,620,820,740,1040 }[kind];
                for(int i=0;i<samples;i++) {
                    double t = i/(double)sampleRate;
                    double envelope = Math.Min(1,t/.008)*Math.Pow(1-i/(double)samples,2.4);
                    double wave = Math.Sin(2*Math.PI*frequency*t) + .26*Math.Sin(2*Math.PI*frequency*1.5*t);
                    w.Write((short)(wave*envelope*15000));
                }
            }
        }
        public void Stop() { playback.Stop(); }
        public void Dispose() { playback.Dispose(); }
    }
}
