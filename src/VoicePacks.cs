using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace ApexPing
{
    [DataContract]
    sealed class VoiceCatalogDocument
    {
        [DataMember(Name="schema_version")] public int Version { get; set; }
        [DataMember(Name="packs")] public VoicePackDocument[] Packs { get; set; }
    }
    [DataContract]
    sealed class VoicePackDocument
    {
        [DataMember(Name="id")] public string Id { get; set; }
        [DataMember(Name="name")] public string Name { get; set; }
        [DataMember(Name="english_name")] public string EnglishName { get; set; }
        [DataMember(Name="language")] public string Language { get; set; }
        [DataMember(Name="tracks")] public VoiceTrackDocument[] Tracks { get; set; }
    }
    [DataContract]
    sealed class VoiceTrackDocument
    {
        [DataMember(Name="signal_id")] public string Signal { get; set; }
        [DataMember(Name="file")] public string File { get; set; }
    }
    public sealed class VoicePack
    {
        public readonly string Id, Name, EnglishName, Language;
        readonly string[] files;
        internal VoicePack(string id,string name,string englishName,string language,string[] files) {
            Id=id; Name=name; EnglishName=englishName; Language=language; this.files=files;
        }
        public string FileFor(int signal) { return files[signal]; }
        public override string ToString() { return Name+" / "+EnglishName+" · "+(Language=="en-US" ? "English" : "中文"); }
    }
    public sealed class VoicePackLibrary
    {
        public const string Builtin = "builtin";
        readonly List<VoicePack> packs = new List<VoicePack>();
        public ReadOnlyCollection<VoicePack> Packs { get { return packs.AsReadOnly(); } }
        public string Warning { get; private set; }

        public VoicePackLibrary(string directory) {
            string root=Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            string catalog=Path.Combine(root,"catalog.json");
            if(!File.Exists(catalog)) return;
            try {
                if(new FileInfo(catalog).Length>1024*1024) throw new InvalidDataException("语音包目录过大。");
                VoiceCatalogDocument document;
                using(var stream=File.OpenRead(catalog))
                    document=(VoiceCatalogDocument)new DataContractJsonSerializer(typeof(VoiceCatalogDocument)).ReadObject(stream);
                if(document==null || document.Version!=1 || document.Packs==null || document.Packs.Length>100)
                    throw new InvalidDataException("语音包目录格式不受支持。");
                int skipped=0;
                foreach(var entry in document.Packs) {
                    try {
                        var pack=ReadPack(entry,root);
                        if(Find(pack.Id)!=null) throw new InvalidDataException("角色语音包重复。");
                        packs.Add(pack);
                    } catch(Exception ex) { if(!Recoverable(ex)) throw; skipped++; }
                }
                if(skipped>0) Warning=skipped+" 个语音包不完整或无法读取，已跳过。";
            } catch(Exception ex) {
                if(!Recoverable(ex)) throw;
                Warning="角色语音库无法读取，仍可使用内置提示音和自定义音效。";
            }
        }
        static bool Recoverable(Exception ex) {
            return ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is SerializationException ||
                ex is System.Xml.XmlException || ex is ArgumentException || ex is NotSupportedException;
        }
        static VoicePack ReadPack(VoicePackDocument entry,string root) {
            if(entry==null || string.IsNullOrWhiteSpace(entry.Id) || entry.Id.Length>80 ||
                entry.Id==Builtin || entry.Id.Any(c=>!(c>='a' && c<='z') && !(c>='0' && c<='9') && c!='-' && c!='_') ||
                string.IsNullOrWhiteSpace(entry.Name) || entry.Name.Length>60 ||
                string.IsNullOrWhiteSpace(entry.EnglishName) || entry.EnglishName.Length>60 ||
                (entry.Language!="zh-CN" && entry.Language!="en-US") || entry.Tracks==null || entry.Tracks.Length!=Catalog.Pings.Length)
                throw new InvalidDataException("角色语音包信息不完整。");
            var files=new string[Catalog.Pings.Length];
            foreach(var track in entry.Tracks) {
                if(track==null) throw new InvalidDataException("信号映射缺失。");
                int index=Array.FindIndex(Catalog.Pings,p=>p.Id==track.Signal);
                if(index<0 || files[index]!=null || string.IsNullOrWhiteSpace(track.File) ||
                    Path.IsPathRooted(track.File) || track.File.Contains(":"))
                    throw new InvalidDataException("信号映射无效。");
                string path=Path.GetFullPath(Path.Combine(root,track.File));
                if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase) || !path.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("语音文件必须位于语音包目录。");
                var info=new FileInfo(path);
                if(!info.Exists || info.Length<44 || info.Length>10*1024*1024) throw new InvalidDataException("语音文件缺失或过大。");
                using(var reader=new BinaryReader(File.OpenRead(path))) {
                    if(new string(reader.ReadChars(4))!="RIFF") throw new InvalidDataException("无效 WAV。");
                    reader.ReadUInt32();
                    if(new string(reader.ReadChars(4))!="WAVE") throw new InvalidDataException("无效 WAV。");
                }
                files[index]=path;
            }
            return new VoicePack(entry.Id,entry.Name,entry.EnglishName,entry.Language,files);
        }
        public VoicePack Find(string id) { return packs.Find(p=>p.Id==id); }
        public void Select(Settings settings,string id) {
            id=id ?? "";
            if(id!="" && id!=Builtin) {
                var pack=Find(id);
                if(pack==null || Enumerable.Range(0,Catalog.Pings.Length).Any(i=>!File.Exists(pack.FileFor(i))))
                    throw new IOException("这个角色的语音文件不完整，请恢复语音包后再选择。");
            }
            settings.VoicePackId=id;
        }
        // Null means the synthesized fallback. A missing role never falls back to another role.
        public string Resolve(Settings settings,int index) {
            if(index<0 || index>=Catalog.Pings.Length) throw new ArgumentOutOfRangeException("index");
            string file;
            if(string.IsNullOrEmpty(settings.VoicePackId)) file=settings.Sounds[index];
            else {
                var pack=Find(settings.VoicePackId);
                file=pack==null ? null : pack.FileFor(index);
            }
            return !string.IsNullOrWhiteSpace(file) && File.Exists(file) ? file : null;
        }
        // Editing one slot snapshots the active role, so the other nine keep their current voice.
        public void ReplaceCustomSound(Settings settings,SettingsStore store,int index,string source) {
            if(index<0 || index>=Catalog.Pings.Length) throw new ArgumentOutOfRangeException("index");
            var sounds=new string[Catalog.Pings.Length];
            for(int i=0;i<sounds.Length;i++) {
                if(i==index) sounds[i]=source==null ? null : store.Import(source,"sounds");
                else if(string.IsNullOrEmpty(settings.VoicePackId)) sounds[i]=settings.Sounds[i];
                else {
                    string current=Resolve(settings,i);
                    sounds[i]=current==null ? null : store.Import(current,"sounds");
                }
            }
            settings.Sounds=sounds;
            settings.VoicePackId="";
        }
    }
}
