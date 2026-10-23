using System;

namespace ApexPing
{
    internal interface IAudioOutput
    {
        event Action Opened;
        event Action<Exception> Failed;
        double Volume { get; set; }
        bool IsMuted { get; set; }
        void Open(Uri source);
        void Play();
        void Stop();
        void Close();
    }

    // Keeps opening a file separate from starting playback. All calls run on the UI thread.
    internal sealed class AudioPlayback : IDisposable
    {
        readonly Settings settings;
        readonly Func<IAudioOutput> createOutput;
        IAudioOutput output;
        string sourcePath;
        bool ready, requested, disposed;
        public string LastError { get; private set; }
        internal IAudioOutput CurrentOutput { get { return output; } }

        public AudioPlayback(Settings settings,Func<IAudioOutput> createOutput) {
            this.settings=settings; this.createOutput=createOutput;
        }
        double Volume {
            get {
                double value=settings.Volume;
                return double.IsNaN(value) || double.IsInfinity(value) ? 0 : Math.Max(0,Math.Min(1,value));
            }
        }
        bool Silent { get { return settings.Muted || Volume<=0; } }
        public void Play(string path) {
            if(disposed) return;
            LastError=null;
            if(Silent) { ApplyVolume(); Stop(); return; }
            if(output!=null && string.Equals(sourcePath,path,StringComparison.OrdinalIgnoreCase)) {
                requested=true;
                if(ready) { output.Stop(); StartReady(); }
                else ApplyVolume();
                return;
            }
            Release();
            requested=true; sourcePath=path;
            var next=createOutput();
            output=next;
            next.Opened+=delegate {
                if(disposed || !object.ReferenceEquals(output,next)) return;
                ready=true;
                if(requested) StartReady(); else SetVolume(true);
            };
            next.Failed+=delegate(Exception error) {
                if(disposed || !object.ReferenceEquals(output,next)) return;
                LastError=error.Message; Release();
            };
            try {
                // Loading may replace the native media graph. No Play is issued until Opened.
                next.Volume=0; next.IsMuted=true;
                next.Open(new Uri(path));
                ApplyVolume();
            } catch(Exception ex) {
                LastError=ex.Message; Release();
            }
        }
        void StartReady() {
            if(output==null || !ready || !requested) return;
            requested=false;
            SetVolume(true);
            if(!Silent) output.Play();
        }
        void SetVolume(bool force) {
            if(output==null) return;
            // WPF skips unchanged cached volume values. Muting then unmuting after Opened
            // forces the chosen volume onto the new native graph before its first sample.
            if(!ready || force) output.IsMuted=true;
            output.Volume=Volume;
            if(ready) output.IsMuted=Silent;
        }
        public void ApplyVolume() {
            if(disposed) return;
            if(Silent) requested=false;
            SetVolume(false);
        }
        public void Stop() {
            requested=false;
            if(output==null) return;
            // A WPF graph can finish opening after an early Stop and briefly advance
            // its clock. Close a cancelled load so no late Opened callback can unmute it.
            if(!ready) Release();
            else output.Stop();
        }
        void Release() {
            var previous=output;
            output=null; ready=false; requested=false; sourcePath=null;
            if(previous!=null) previous.Close();
        }
        public void Dispose() {
            if(disposed) return;
            disposed=true; Release();
        }
    }
}
