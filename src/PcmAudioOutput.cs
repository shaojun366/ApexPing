using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Threading;

namespace ApexPing
{
    // Decode once, then apply gain to the samples before any bytes reach Windows.
    // Native mixer volume is deliberately never changed.
    internal sealed class PcmWaveData
    {
        internal readonly int SampleRate, Channels;
        internal readonly short[] Samples;
        internal int Frames { get { return Samples.Length/Channels; } }
        PcmWaveData(int sampleRate,int channels,short[] samples) { SampleRate=sampleRate; Channels=channels; Samples=samples; }

        internal static PcmWaveData Load(string path) {
            using(var stream=File.OpenRead(path)) using(var reader=new BinaryReader(stream)) {
                if(stream.Length>10*1024*1024) throw new IOException("音效不能超过 10 MB。");
                if(stream.Length<12 || Encoding.ASCII.GetString(reader.ReadBytes(4))!="RIFF") throw Invalid();
                long end=8L+reader.ReadUInt32();
                if(end>stream.Length || end<12 || Encoding.ASCII.GetString(reader.ReadBytes(4))!="WAVE") throw Invalid();
                byte[] format=null,bytes=null;
                while(stream.Position+8<=end) {
                    string id=Encoding.ASCII.GetString(reader.ReadBytes(4)); uint length=reader.ReadUInt32();
                    long next=stream.Position+length+(length&1);
                    if(next>end) throw Invalid();
                    if(id=="fmt ") format=reader.ReadBytes(checked((int)length));
                    else if(id=="data") bytes=reader.ReadBytes(checked((int)length));
                    stream.Position=next;
                }
                if(format==null || format.Length<16 || bytes==null || bytes.Length==0) throw Invalid();
                int encoding=BitConverter.ToUInt16(format,0),channels=BitConverter.ToUInt16(format,2);
                int rate=BitConverter.ToInt32(format,4),align=BitConverter.ToUInt16(format,12),bits=BitConverter.ToUInt16(format,14);
                if(encoding==65534) {
                    if(format.Length<40 || BitConverter.ToUInt16(format,16)<22) throw Invalid();
                    var subFormat=new byte[16]; Array.Copy(format,24,subFormat,0,16);
                    var subtype=new Guid(subFormat);
                    if(subtype==new Guid("00000001-0000-0010-8000-00aa00389b71")) encoding=1;
                    else if(subtype==new Guid("00000003-0000-0010-8000-00aa00389b71")) encoding=3;
                    else throw Unsupported();
                }
                if(channels<1 || channels>2 || rate<8000 || rate>192000) throw Unsupported();
                if(!((encoding==1 && (bits==8 || bits==16 || bits==24 || bits==32)) || (encoding==3 && bits==32))) throw Unsupported();
                int width=bits/8;
                if(align!=width*channels || bytes.Length%align!=0) throw Invalid();
                var samples=new short[bytes.Length/width];
                for(int i=0,offset=0;i<samples.Length;i++,offset+=width) {
                    int value;
                    if(encoding==3) {
                        float sample=BitConverter.ToSingle(bytes,offset);
                        value=float.IsNaN(sample) || float.IsInfinity(sample) ? 0 : (int)Math.Round(Math.Max(-1,Math.Min(1,sample))*32767);
                    } else if(bits==8) value=(bytes[offset]-128)<<8;
                    else if(bits==16) value=BitConverter.ToInt16(bytes,offset);
                    else if(bits==24) value=(bytes[offset+1] | (bytes[offset+2]<<8));
                    else value=BitConverter.ToInt32(bytes,offset)>>16;
                    samples[i]=unchecked((short)value);
                }
                return new PcmWaveData(rate,channels,samples);
            }
        }
        static IOException Invalid() { return new IOException("WAV 文件损坏或数据不完整。"); }
        static IOException Unsupported() { return new IOException("请使用单声道或双声道 PCM WAV（8/16/24/32 位），或 32 位浮点 WAV。"); }
        internal byte[] Render(int startFrame,int frames,double gain) {
            if(startFrame<0 || frames<0 || startFrame>Frames-frames) throw new ArgumentOutOfRangeException("frames");
            gain=double.IsNaN(gain) || double.IsInfinity(gain) ? 0 : Math.Max(0,Math.Min(1,gain));
            var bytes=new byte[frames*Channels*2];
            for(int i=0;i<frames*Channels;i++) {
                short sample=(short)Math.Round(Samples[startFrame*Channels+i]*gain);
                bytes[i*2]=(byte)sample; bytes[i*2+1]=(byte)(sample>>8);
            }
            return bytes;
        }
    }

    internal interface IPcmDevice : IDisposable
    {
        int QueuedBuffers { get; }
        void Write(byte[] samples);
    }

    internal sealed class PcmAudioOutput : IAudioOutput
    {
        readonly object gate=new object();
        readonly Func<PcmWaveData,IPcmDevice> createDevice;
        readonly Dispatcher dispatcher;
        Thread worker;
        ManualResetEvent cancel;
        PcmWaveData wave;
        double volume;
        bool muted,closed;
        int generation;
        public event Action Opened;
        public event Action<Exception> Failed;
        public double Volume { get { lock(gate) return volume; } set { lock(gate) volume=value; } }
        public bool IsMuted { get { lock(gate) return muted; } set { lock(gate) muted=value; } }
        internal PcmAudioOutput() : this(delegate(PcmWaveData data) { return new WaveOutDevice(data); }) { }
        internal PcmAudioOutput(Func<PcmWaveData,IPcmDevice> createDevice) {
            this.createDevice=createDevice; dispatcher=Dispatcher.CurrentDispatcher;
        }
        public void Open(Uri source) {
            Stop(); closed=false; wave=PcmWaveData.Load(source.LocalPath);
            if(Opened!=null) Opened();
        }
        public void Play() {
            Stop(); if(closed || wave==null) return;
            var device=createDevice(wave);
            var signal=new ManualResetEvent(false);
            int session=++generation;
            var clip=wave;
            cancel=signal;
            worker=new Thread(delegate() { Stream(clip,device,signal,session); }) { IsBackground=true,Name="ApexPing PCM playback" };
            try { worker.Start(); }
            catch { worker=null; cancel=null; signal.Dispose(); device.Dispose(); throw; }
        }
        void Stream(PcmWaveData clip,IPcmDevice device,ManualResetEvent signal,int session) {
            try {
                using(device) {
                    int cursor=0,block=Math.Max(1,clip.SampleRate/50);
                    while(!signal.WaitOne(0)) {
                        int queued=device.QueuedBuffers;
                        while(queued<3 && cursor<clip.Frames && !signal.WaitOne(0)) {
                            double gain; lock(gate) gain=muted ? 0 : volume;
                            int count=Math.Min(block,clip.Frames-cursor);
                            device.Write(clip.Render(cursor,count,gain)); cursor+=count; queued++;
                        }
                        if(cursor==clip.Frames && device.QueuedBuffers==0) break;
                        signal.WaitOne(5);
                    }
                }
            } catch(Exception error) {
                dispatcher.BeginInvoke((Action)delegate {
                    if(!closed && generation==session && Failed!=null) Failed(error);
                });
            }
        }
        public void Stop() {
            generation++;
            var previous=worker; var signal=cancel; worker=null; cancel=null;
            if(signal!=null) signal.Set();
            // The worker never waits on the UI thread; reset/close completes before reuse.
            if(previous!=null) previous.Join();
            if(signal!=null) signal.Dispose();
        }
        public void Close() { closed=true; Stop(); wave=null; }
    }

    internal sealed class WaveOutDevice : IPcmDevice
    {
        [StructLayout(LayoutKind.Sequential,Pack=2)] struct Format {
            internal ushort Tag,Channels;
            internal uint SampleRate,BytesPerSecond;
            internal ushort Align,Bits,Extra;
        }
        [StructLayout(LayoutKind.Sequential)] struct Header {
            internal IntPtr Data;
            internal uint Length,Recorded;
            internal UIntPtr User;
            internal uint Flags,Loops;
            internal IntPtr Next;
            internal UIntPtr Reserved;
        }
        sealed class Buffer {
            internal IntPtr Header,Data;
            internal bool Prepared;
        }
        [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr handle,uint device,ref Format format,IntPtr callback,IntPtr instance,uint flags);
        [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr handle,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr handle,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr handle,IntPtr header,uint size);
        [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr handle);
        [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr handle);
        [DllImport("winmm.dll")] internal static extern uint waveOutGetNumDevs();
        static readonly uint HeaderSize=(uint)Marshal.SizeOf(typeof(Header));
        readonly List<Buffer> pending=new List<Buffer>();
        IntPtr handle;
        internal WaveOutDevice(PcmWaveData data) {
            var format=new Format { Tag=1,Channels=(ushort)data.Channels,SampleRate=(uint)data.SampleRate,
                BytesPerSecond=(uint)(data.SampleRate*data.Channels*2),Align=(ushort)(data.Channels*2),Bits=16,Extra=0 };
            Check(waveOutOpen(out handle,uint.MaxValue,ref format,IntPtr.Zero,IntPtr.Zero,0),"打开音频输出");
        }
        public int QueuedBuffers {
            get {
                for(int i=pending.Count-1;i>=0;i--) {
                    var header=(Header)Marshal.PtrToStructure(pending[i].Header,typeof(Header));
                    if((header.Flags&1)!=0) { Release(pending[i]); pending.RemoveAt(i); }
                }
                return pending.Count;
            }
        }
        public void Write(byte[] samples) {
            var buffer=new Buffer();
            try {
                buffer.Data=Marshal.AllocHGlobal(samples.Length); Marshal.Copy(samples,0,buffer.Data,samples.Length);
                buffer.Header=Marshal.AllocHGlobal((int)HeaderSize);
                Marshal.StructureToPtr(new Header { Data=buffer.Data,Length=(uint)samples.Length },buffer.Header,false);
                Check(waveOutPrepareHeader(handle,buffer.Header,HeaderSize),"准备音频缓冲"); buffer.Prepared=true;
                Check(waveOutWrite(handle,buffer.Header,HeaderSize),"提交音频缓冲");
                pending.Add(buffer);
            } catch { Release(buffer); throw; }
        }
        void Release(Buffer buffer) {
            // Never free memory still owned by the device if a broken driver rejects reset.
            if(buffer.Prepared) Check(waveOutUnprepareHeader(handle,buffer.Header,HeaderSize),"释放音频缓冲");
            if(buffer.Header!=IntPtr.Zero) Marshal.FreeHGlobal(buffer.Header);
            if(buffer.Data!=IntPtr.Zero) Marshal.FreeHGlobal(buffer.Data);
            buffer.Header=buffer.Data=IntPtr.Zero; buffer.Prepared=false;
        }
        public void Dispose() {
            if(handle==IntPtr.Zero) return;
            Check(waveOutReset(handle),"停止音频输出");
            foreach(var buffer in pending) Release(buffer);
            pending.Clear(); Check(waveOutClose(handle),"关闭音频输出"); handle=IntPtr.Zero;
        }
        static void Check(uint result,string operation) {
            if(result!=0) throw new IOException(operation+"失败（Windows 音频错误 "+result+"）。请检查输出设备后重试。");
        }
    }
}
