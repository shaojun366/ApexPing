using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace ApexPing
{
    public sealed class PingKind
    {
        public readonly string Id, Name, English, Color, Description;
        public readonly int Icon;
        public PingKind(string id, string name, string english, string color, string description, int icon)
        { Id = id; Name = name; English = english; Color = color; Description = description; Icon = icon; }
    }

    public static class Catalog
    {
        // Clockwise from twelve o'clock, as shown in EA's Arsenal ping-system update.
        public const int Go = 8, Enemy = 9;
        public static readonly PingKind[] Pings = {
            new PingKind("avoid", "避开这里", "AVOID", "#FFB52B", "不要前往这片区域。", 0),
            new PingKind("audio", "敌人声音", "ENEMY AUDIO", "#FF3B30", "这里传来了敌人的声音。", 1),
            new PingKind("loot", "搜索物资", "LOOTING", "#FFB52B", "我要搜索这片区域。", 2),
            new PingKind("attack", "进攻这里", "ATTACK", "#FF3B30", "进攻这个位置。", 3),
            new PingKind("regroup", "在此集合", "REGROUP", "#FFB52B", "在这个位置集合。", 4),
            new PingKind("defend", "防守这里", "DEFEND", "#FFB52B", "防守这片区域。", 5),
            new PingKind("watch", "观察这里", "WATCHING", "#FFB52B", "我会观察这个方向。", 6),
            new PingKind("activity", "敌人活动", "ENEMY ACTIVITY", "#FF3B30", "敌人曾在这里活动。", 7),
            new PingKind("go", "前往这里", "GO", "#FFB52B", "建议前往这个位置。", 8),
            new PingKind("enemy", "发现敌人", "ENEMY", "#FF3B30", "这里有敌人！", 9)
        };
        public static readonly string[] BadgeIds = { "rookie", "master", "predator" };
        public static readonly string[] BadgeNames = { "菜鸟", "大师", "猎杀" };
        public static readonly string[] BadgeEnglish = { "ROOKIE", "MASTER", "APEX PREDATOR" };
        public static readonly string[] BadgeColors = { "#D9B884", "#C091FF", "#FF5C56" };
        public static readonly string[] BadgeTriggers = { "F2", "F3", "Disabled" };
        public static readonly string[] BadgeTriggerNames = { "F2", "F3", "关闭徽章快捷键" };
        public static readonly double[] BadgeDurations = { 2.5, 10, 60, 300, 600, 0 };
        public static readonly string[] BadgeDurationNames = { "2.5 秒", "10 秒", "1 分钟", "5 分钟", "10 分钟", "永久显示" };
        public static readonly string[] Emoji = { "GG", "♥", "!", "✓", "?", "★", "↑", "☺" };
        public static readonly string[] EmoteNames = { "打得漂亮", "感谢队友", "注意一下", "收到", "什么情况", "本场冠军", "冲就完了", "快乐游戏" };
        public static readonly string[] PingTriggers = { "Middle", "AltMiddle", "X1", "X2", "F6", "F7" };
        public static readonly string[] PingTriggerNames = { "鼠标中键", "Alt + 鼠标中键", "鼠标侧键 4", "鼠标侧键 5", "F6", "F7" };
        public static readonly string[] EmoteTriggers = { "F8", "F9", "Disabled" };
        public static readonly string[] EmoteTriggerNames = { "F8", "F9", "关闭表情快捷键" };
        public static string TriggerLabel(string id) {
            int n = Array.IndexOf(PingTriggers, id);
            if (n >= 0) return PingTriggerNames[n];
            n = Array.IndexOf(EmoteTriggers, id);
            return n >= 0 ? EmoteTriggerNames[n] : id;
        }
    }

    public static class WheelMath
    {
        public static int Select(double dx, double dy, double deadZone)
        {
            return Select(dx, dy, deadZone, 8);
        }
        public static int Select(double dx, double dy, double deadZone, int sectors)
        {
            if (sectors < 1) throw new ArgumentOutOfRangeException("sectors");
            if (dx * dx + dy * dy < deadZone * deadZone) return -1;
            double degrees = (Math.Atan2(dy, dx) * 180 / Math.PI + 90 + 360) % 360;
            double step = 360.0 / sectors;
            return (int)Math.Floor((degrees + step / 2) / step) % sectors;
        }
        public static double Clamp(double n, double lo, double hi) { return Math.Max(lo, Math.Min(hi, n)); }
        public static int ReleaseSelection(int selected, bool moved, bool emote, double milliseconds)
        { return selected >= 0 ? selected : (!moved && !emote && milliseconds < 220 ? Catalog.Go : -1); }
        public static int ReleaseBadgeSelection(int selected, bool moved, double milliseconds, int current)
        { return selected >= 0 ? selected : (!moved && milliseconds < 220 ? current : -1); }
        public static bool IsDoubleTap(double milliseconds,double distance) { return milliseconds >= 0 && milliseconds <= 320 && distance <= 32; }
    }

    public static class PetAppearances
    {
        public static readonly string[] Ids = { "model3d", "sticker" };
        public static readonly string[] Names = { "3D 小水怪", "2D 换装贴纸" };
        public static int IndexOf(string id) {
            int index=Array.IndexOf(Ids,id);
            return index<0 ? 0 : index;
        }
    }
    public static class PetSkins
    {
        public static readonly string[] Ids = { "classic", "starcape", "jester", "samurai" };
        public static readonly string[] Names = { "经典绿", "星星披风", "音乐小丑", "赤甲武士" };
        public static int IndexOf(string id) {
            int index=Array.IndexOf(Ids,id);
            return index<0 ? 0 : index;
        }
    }

    [DataContract]
    public sealed class Settings
    {
        [DataMember] public string PingTrigger = "Middle";
        [DataMember] public string EmoteTrigger = "F8";
        [DataMember] public string BadgeTrigger = "F2";
        [DataMember] public int BadgeIndex;
        [DataMember] public double BadgeDuration = 10;
        [DataMember] public bool PetEnabled = true;
        [DataMember] public bool PetRoam = true;
        [DataMember] public bool PetFollowCursor;
        [DataMember] public bool PetFileReactions;
        [DataMember] public string PetAppearance = "model3d";
        [DataMember] public string PetSkinId = "classic";
        [DataMember] public double PetScale = 1;
        [DataMember] public bool PetHasPosition;
        [DataMember] public double PetX, PetY;
        [DataMember] public double Volume = 0.45;
        [DataMember] public double Duration = 2.5;
        [DataMember] public double Scale = 1;
        [DataMember] public double WheelScale = 1;
        [DataMember] public bool Muted;
        [DataMember] public bool SkipFullscreen = true;
        [DataMember] public bool KeepLast;
        [DataMember] public string[] EmoteImages = new string[8];
        [DataMember] public string[] Sounds = new string[10];
        [DataMember] public string VoicePackId = "";
        // Saved atomically with the migrated preferences, so an interrupted migration can retry.
        [DataMember] public int NameMigrationVersion;
        [OnDeserializing] void Defaults(StreamingContext context) {
            PingTrigger = "Middle"; EmoteTrigger = "F8"; BadgeTrigger = "F2"; BadgeIndex = 0; BadgeDuration = 10; Volume = .45; Duration = 2.5;
            PetEnabled = true; PetRoam = true; PetFollowCursor = false; PetFileReactions = false; PetScale = 1; PetSkinId = "classic"; PetAppearance = "model3d";
            Scale = 1; WheelScale = 1; SkipFullscreen = true; VoicePackId = "";
        }
        public void Normalize() {
            if (!Catalog.PingTriggers.Contains(PingTrigger)) PingTrigger = "Middle";
            if (!Catalog.EmoteTriggers.Contains(EmoteTrigger)) EmoteTrigger = "F8";
            if (!Catalog.BadgeTriggers.Contains(BadgeTrigger)) BadgeTrigger = "F2";
            if (BadgeIndex < 0 || BadgeIndex >= Catalog.BadgeIds.Length) BadgeIndex = 0;
            if (!Catalog.BadgeDurations.Contains(BadgeDuration)) BadgeDuration = 10;
            PetScale = Finite(PetScale, 1, .6, 1.8);
            PetAppearance = PetAppearances.Ids[PetAppearances.IndexOf(PetAppearance)];
            PetSkinId = PetSkins.Ids[PetSkins.IndexOf(PetSkinId)];
            if (double.IsNaN(PetX) || double.IsNaN(PetY) || double.IsInfinity(PetX) || double.IsInfinity(PetY) || Math.Abs(PetX)>100000 || Math.Abs(PetY)>100000) {
                PetHasPosition = false; PetX = PetY = 0;
            }
            Volume = Finite(Volume, .45, 0, 1);
            Duration = Finite(Duration, 2.5, .8, 6);
            Scale = Finite(Scale, 1, .7, 1.6);
            WheelScale = Finite(WheelScale, 1, .75, 1.25);
            if (EmoteImages == null || EmoteImages.Length != 8) EmoteImages = new string[8];
            if (Sounds != null && Sounds.Length == 8) {
                var old = Sounds; Sounds = new string[10];
                Sounds[9]=old[0]; Sounds[2]=old[1]; Sounds[8]=old[2]; Sounds[3]=old[3]; Sounds[5]=old[4]; Sounds[6]=old[5]; Sounds[7]=old[7];
            }
            if (Sounds == null || Sounds.Length != 10) Sounds = new string[10];
            if (VoicePackId == null) VoicePackId = "";
        }
        // Zero is persistent; badges deliberately do not inherit signal settings.
        public double GetMarkerDuration(bool badge) { return badge ? BadgeDuration : (KeepLast ? 0 : Duration); }
        static double Finite(double value, double fallback, double lo, double hi) {
            return double.IsNaN(value) || double.IsInfinity(value) ? fallback : WheelMath.Clamp(value, lo, hi);
        }
    }

    public sealed class SettingsStore
    {
        public readonly string DirectoryPath;
        public string Warning { get; private set; }
        public string FilePath { get { return Path.Combine(DirectoryPath, "settings.json"); } }
        public SettingsStore(string directory) { DirectoryPath = directory; Directory.CreateDirectory(directory); }
        public static void RestoreProductName(string legacyDirectory, string directory) {
            if(string.Equals(Path.GetFullPath(legacyDirectory).TrimEnd(Path.DirectorySeparatorChar),
                Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)) return;
            string targetFile=Path.Combine(directory,"settings.json"), sourceFile=Path.Combine(legacyDirectory,"settings.json");
            var current=ReadForMigration(targetFile);
            if(current!=null && current.NameMigrationVersion>=1) return;
            if(!File.Exists(sourceFile)) {
                // A genuinely new installation must not import stale settings that appear later.
                if(File.Exists(targetFile) && current==null) return;
                var fresh=current ?? new Settings(); fresh.NameMigrationVersion=1;
                new SettingsStore(directory).Save(fresh); return;
            }
            var previous=ReadForMigration(sourceFile);
            // Never replace a working target with defaults produced by a damaged source.
            if(previous==null) return;
            var destination=new SettingsStore(directory);
            var copied=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string category in new [] { "images", "sounds" }) {
                string sourceFolder=Path.Combine(legacyDirectory,category);
                if(!Directory.Exists(sourceFolder)) continue;
                string targetFolder=Path.Combine(directory,category); Directory.CreateDirectory(targetFolder);
                foreach(string source in Directory.GetFiles(sourceFolder)) {
                    string hash=FileHash(source);
                    string target=Path.Combine(targetFolder,"restored-"+hash+Path.GetExtension(source).ToLowerInvariant());
                    if(File.Exists(target) && !string.Equals(FileHash(target),hash,StringComparison.Ordinal))
                        target=Path.Combine(targetFolder,"restored-"+hash+"-"+Guid.NewGuid().ToString("N")+Path.GetExtension(source).ToLowerInvariant());
                    if(!File.Exists(target)) {
                        string temporary=target+".copy-"+Guid.NewGuid().ToString("N");
                        try { File.Copy(source,temporary,false); File.Move(temporary,target); }
                        finally { if(File.Exists(temporary)) File.Delete(temporary); }
                    }
                    copied[Path.GetFullPath(source)]=target;
                }
            }
            foreach(var slots in new [] { previous.EmoteImages,previous.Sounds }) {
                for(int i=0;i<slots.Length;i++) {
                    if(string.IsNullOrEmpty(slots[i]) || !Path.IsPathRooted(slots[i])) continue;
                    string replacement;
                    if(copied.TryGetValue(Path.GetFullPath(slots[i]),out replacement)) slots[i]=replacement;
                }
            }
            // Keep the older same-name installation as a separately named, byte-exact backup.
            // All asset copies finish before either the target preferences or completion flag changes.
            if(File.Exists(targetFile)) File.Copy(targetFile,Path.Combine(directory,
                "settings.before-name-restore-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N")+".json"),false);
            previous.NameMigrationVersion=1;
            destination.Save(previous);
        }
        static Settings ReadForMigration(string path) {
            if(!File.Exists(path)) return null;
            try {
                using(var stream=File.OpenRead(path)) {
                    var settings=(Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(stream);
                    if(settings!=null) settings.Normalize(); return settings;
                }
            } catch(SerializationException) { return null; }
            catch(System.Xml.XmlException) { return null; }
        }
        static string FileHash(string path) {
            using(var stream=File.OpenRead(path)) using(var hash=SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
        }
        public static void MigrateLegacy(string legacyDirectory, string directory) {
            if(File.Exists(Path.Combine(directory,"settings.json")) || !File.Exists(Path.Combine(legacyDirectory,"settings.json"))) return;
            var legacy=new SettingsStore(legacyDirectory);
            var settings=legacy.Load();
            var destination=new SettingsStore(directory);
            if(legacy.Warning!=null) {
                // Let the normal loader report the damaged file; keep the original.
                File.Copy(legacy.FilePath,destination.FilePath,false); return;
            }
            foreach(string category in new [] { "images", "sounds" }) {
                string source=Path.Combine(legacyDirectory,category), target=Path.Combine(directory,category);
                if(!Directory.Exists(source)) continue;
                Directory.CreateDirectory(target);
                foreach(string file in Directory.GetFiles(source)) {
                    string copy=Path.Combine(target,Path.GetFileName(file));
                    if(!File.Exists(copy)) File.Copy(file,copy,false);
                }
            }
            string prefix=Path.GetFullPath(legacyDirectory).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            foreach(var slots in new [] { settings.EmoteImages, settings.Sounds }) {
                for(int i=0;i<slots.Length;i++) {
                    if(string.IsNullOrEmpty(slots[i]) || !Path.IsPathRooted(slots[i])) continue;
                    string oldPath=Path.GetFullPath(slots[i]);
                    if(!oldPath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) continue;
                    string replacement=Path.Combine(directory,oldPath.Substring(prefix.Length));
                    if(File.Exists(replacement)) slots[i]=replacement;
                }
            }
            // Settings are written last, so a failed asset copy can be retried.
            destination.Save(settings);
        }
        public Settings Load() {
            if (!File.Exists(FilePath)) return new Settings();
            try {
                using (var stream = File.OpenRead(FilePath)) {
                    var settings = (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(stream);
                    if (settings == null) throw new SerializationException("设置文件为空");
                    settings.Normalize(); return settings;
                }
            } catch (Exception ex) {
                if (!(ex is SerializationException || ex is IOException || ex is UnauthorizedAccessException || ex is System.Xml.XmlException)) throw;
                Warning = "设置文件无法读取，已使用默认值。原文件已保留为 settings.invalid-*.json。";
                File.Copy(FilePath, Path.Combine(DirectoryPath, "settings.invalid-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff") + ".json"), true);
                return new Settings();
            }
        }
        public void Save(Settings settings) {
            settings.Normalize();
            string temp = FilePath + ".tmp";
            using (var stream = File.Create(temp)) new DataContractJsonSerializer(typeof(Settings)).WriteObject(stream, settings);
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, FilePath + ".bak");
            else File.Move(temp, FilePath);
        }
        public string Import(string source, string category) {
            var info = new FileInfo(source);
            if (info.Length > 10 * 1024 * 1024) throw new IOException("素材不能超过 10 MB。");
            string folder = Path.Combine(DirectoryPath, category);
            Directory.CreateDirectory(folder);
            string destination = Path.Combine(folder, Guid.NewGuid().ToString("N") + Path.GetExtension(source).ToLowerInvariant());
            File.Copy(source, destination);
            return destination;
        }
    }
}
