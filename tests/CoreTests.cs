using System;
using System.IO;
using System.Linq;
using ApexPing;

class CoreTests
{
    static int checks;
    static void Check(bool value,string name) { checks++; if(!value) throw new Exception("FAIL: "+name); }
    static int Main(string[] args) {
        try {
            Check(WheelMath.Select(0,0,40)==-1,"center cancels");
            Check(WheelMath.Select(39,0,40)==-1,"dead zone");
            Check(WheelMath.Select(40,0,40)==2,"dead zone boundary");
            for(int i=0;i<8;i++) {
                double a=(-90+i*45)*Math.PI/180;
                Check(WheelMath.Select(Math.Cos(a)*100,Math.Sin(a)*100,40)==i,"sector "+i);
                for(int d=-20;d<=20;d+=5) {
                    double b=a+d*Math.PI/180;
                    Check(WheelMath.Select(Math.Cos(b)*500,Math.Sin(b)*500,40)==i,"sector sweep "+i+" / "+d);
                }
            }
            Check(WheelMath.Select(-1,-100,40)==0,"north wraparound");
            Check(WheelMath.ReleaseSelection(-1,false,false,100)==Catalog.Go,"quick tap go");
            Check(WheelMath.ReleaseSelection(-1,false,false,220)==-1,"long hold center cancel");
            Check(WheelMath.ReleaseSelection(-1,true,false,100)==-1,"return to center cancels even quickly");
            Check(WheelMath.ReleaseSelection(-1,false,true,50)==-1,"emote center never sends");
            Check(WheelMath.ReleaseSelection(7,true,true,1000)==7,"selected emote sends");
            Check(WheelMath.IsDoubleTap(319,20),"double tap");
            Check(!WheelMath.IsDoubleTap(321,20),"slow taps are separate");
            Check(!WheelMath.IsDoubleTap(200,33),"distant taps are separate");
            Check(!WheelMath.IsDoubleTap(-1,0),"invalid elapsed time");
            Check(Catalog.Pings[0].Id=="avoid" && Catalog.Pings[4].Id=="regroup" && Catalog.Pings[7].Id=="activity","official wheel order");
            for(int i=0;i<3;i++) {
                for(int offset=-59;offset<=59;offset+=2) {
                    double a=(-90+i*120+offset)*Math.PI/180;
                    Check(WheelMath.Select(Math.Cos(a)*150,Math.Sin(a)*150,83,3)==i,"badge sector "+i+"/"+offset);
                }
            }
            Check(WheelMath.Select(0,0,83,3)==-1 && WheelMath.Select(82,0,83,3)==-1,"badge center dead zone");
            Check(WheelMath.ReleaseBadgeSelection(-1,false,70,2)==2,"badge tap uses chosen badge");
            Check(WheelMath.ReleaseBadgeSelection(-1,false,220,2)==-1,"badge held center cancels");
            Check(WheelMath.ReleaseBadgeSelection(-1,true,70,2)==-1,"badge return to center cancels even quickly");
            Check(WheelMath.ReleaseBadgeSelection(1,true,700,2)==1,"badge selection overrides default");
            var badgeSettings=new Settings { BadgeTrigger="F8",BadgeIndex=99 };
            badgeSettings.Normalize();
            Check(badgeSettings.BadgeTrigger=="F2" && badgeSettings.BadgeIndex==0,"badge invalid settings recover");
            badgeSettings.BadgeTrigger="Disabled"; badgeSettings.BadgeIndex=2; badgeSettings.Normalize();
            Check(badgeSettings.BadgeTrigger=="Disabled" && badgeSettings.BadgeIndex==2,"badge disabled and predator setting valid");
            Check(badgeSettings.BadgeDuration==10,"badges default to ten seconds independently of signal duration");
            foreach(double duration in Catalog.BadgeDurations) {
                badgeSettings.BadgeDuration=duration; badgeSettings.Normalize();
                Check(badgeSettings.BadgeDuration==duration,"badge duration option survives normalization: "+duration);
            }
            foreach(double duration in new [] { double.NaN,double.PositiveInfinity,-10,12 }) {
                badgeSettings.BadgeDuration=duration; badgeSettings.Normalize();
                Check(badgeSettings.BadgeDuration==10,"invalid badge duration recovers: "+duration);
            }
            badgeSettings.BadgeDuration=600; badgeSettings.Duration=2.5; badgeSettings.KeepLast=false;
            Check(badgeSettings.GetMarkerDuration(true)==600 && badgeSettings.GetMarkerDuration(false)==2.5,"badge and signal lifetimes independent");
            badgeSettings.KeepLast=true;
            Check(badgeSettings.GetMarkerDuration(true)==600 && badgeSettings.GetMarkerDuration(false)==0,"keep last only persists signals");
            badgeSettings.BadgeDuration=0; badgeSettings.KeepLast=false;
            Check(badgeSettings.GetMarkerDuration(true)==0 && badgeSettings.GetMarkerDuration(false)==2.5,"permanent badges do not persist signals");
            Check(WheelMath.Clamp(-1920,-1800,0)==-1800,"negative monitor coordinates");
            var s=new Settings { PingTrigger="bad",EmoteTrigger="F7",Volume=double.NaN,Scale=100,Duration=-8,WheelScale=double.PositiveInfinity,EmoteImages=new string[1],Sounds=null };
            s.Normalize();
            Check(s.PingTrigger=="Middle" && s.EmoteTrigger=="F8","invalid triggers recover");
            Check(s.Volume==.45 && s.Scale==1.6 && s.Duration==.8 && s.WheelScale==1,"numeric settings bounded");
            Check(s.EmoteImages.Length==8 && s.Sounds.Length==10,"slots normalized");
            Check(PetSkins.Ids.SequenceEqual(new [] { "classic","starcape","jester","samurai" }) && PetSkins.Names.Length==4,"four distinct sticker costumes are selectable");
            foreach(string skin in PetSkins.Ids) {
                var petSkin=new Settings { PetSkinId=skin }; petSkin.Normalize();
                Check(petSkin.PetSkinId==skin,"sticker skin survives normalization: "+skin);
            }
            foreach(string skin in new [] { "ocean","rose","gold","midnight","missing",null }) {
                var petSkin=new Settings { PetSkinId=skin,Volume=.31,PetFollowCursor=true,PetX=-400,PetY=500,PetHasPosition=true }; petSkin.Normalize();
                Check(petSkin.PetSkinId=="classic" && petSkin.Volume==.31 && petSkin.PetFollowCursor && petSkin.PetX==-400 && petSkin.PetY==500 && petSkin.PetHasPosition,"old recolor or invalid skin falls back without losing other preferences: "+skin);
            }
            var legacy=new Settings { Sounds=new string[]{"enemy.wav","loot.wav","go.wav",null,null,null,null,"activity.wav"} }; legacy.Normalize();
            Check(legacy.Sounds[Catalog.Enemy]=="enemy.wav" && legacy.Sounds[Catalog.Go]=="go.wav" && legacy.Sounds[2]=="loot.wav" && legacy.Sounds[7]=="activity.wav","sound migration preserves meaning");
            string folder=Path.Combine(Path.GetFullPath(args[0]),Guid.NewGuid().ToString("N"));
            var store=new SettingsStore(folder); s=new Settings(); s.Volume=.32; s.EmoteImages[3]="C:\\素材\\图片.png";
            store.Save(s); var copy=store.Load();
            Check(copy.Volume==.32 && copy.EmoteImages[3]==s.EmoteImages[3],"JSON and Unicode round trip");
            s.BadgeIndex=2; s.BadgeTrigger="F3"; store.Save(s);
            Check(store.Load().BadgeIndex==2 && store.Load().BadgeTrigger=="F3","badge settings persist");
            s.BadgeDuration=0; s.PetFollowCursor=true; s.PetFileReactions=true; store.Save(s); copy=store.Load();
            Check(copy.BadgeDuration==0 && copy.PetFollowCursor && copy.PetFileReactions,"permanent badges and optional pet interactions persist");
            s.PetAppearance="sticker"; s.PetSkinId="samurai"; store.Save(s); copy=store.Load();
            Check(copy.PetAppearance=="sticker" && copy.PetSkinId=="samurai","2D appearance and costume persist independently");
            s.PetAppearance="model3d"; store.Save(s); copy=store.Load();
            Check(copy.PetAppearance=="model3d" && copy.PetSkinId=="samurai","3D mode retains the previous 2D costume");
            s.PetAppearance="unknown"; s.Normalize(); Check(s.PetAppearance=="model3d","invalid pet appearance falls back to 3D");
            s.Volume=.67; store.Save(s); Check(store.Load().Volume==.67,"atomic overwrite");
            Check(File.Exists(store.FilePath+".bak"),"previous settings retained");
            File.WriteAllText(store.FilePath,"{broken"); copy=store.Load();
            Check(copy.PingTrigger=="Middle" && store.Warning!=null,"corrupt config recover");
            Check(Directory.GetFiles(folder,"settings.invalid-*.json").Length==1,"corrupt config preserved");
            File.WriteAllText(store.FilePath,"{}"); copy=store.Load();
            Check(copy.Duration==2.5 && copy.SkipFullscreen && copy.Volume==.45,"missing JSON fields use defaults");
            Check(copy.BadgeTrigger=="F2" && copy.BadgeIndex==0,"old config gets F2 rookie defaults");
            Check(copy.BadgeDuration==10 && !copy.PetFollowCursor && !copy.PetFileReactions,"old config gets badge duration and opt-in pet defaults");
            Check(copy.PetAppearance=="model3d","old settings restore 3D by default");
            File.WriteAllText(store.FilePath,@"{""PetSkinId"":""starcape"",""PetFollowCursor"":true,""Volume"":0.17}"); copy=store.Load();
            Check(copy.PetAppearance=="model3d" && copy.PetSkinId=="starcape" && copy.PetFollowCursor && copy.Volume==.17,"3D restoration retains the selected sticker, following and volume");
            File.WriteAllText(store.FilePath,@"{""Volume"":0.0834,""VoicePackId"":""madmaggie"",""Duration"":3.51}");
            copy=store.Load();
            Check(copy.BadgeTrigger=="F2" && copy.VoicePackId=="madmaggie" && copy.Volume==.0834 && copy.Duration==3.51,"badge migration preserves existing sound and display settings");
            File.WriteAllText(store.FilePath,"null"); Check(store.Load().Scale==1,"null JSON recover");
            string asset=Path.Combine(folder,"sample.png"); File.WriteAllBytes(asset,new byte[]{1,2,3});
            string imported=store.Import(asset,"images"); Check(File.Exists(imported) && File.ReadAllBytes(imported).SequenceEqual(new byte[]{1,2,3}),"asset copy");
            Check(imported!=asset,"original file kept");
            string large=Path.Combine(folder,"large.wav"); using(var stream=File.Create(large)) stream.SetLength(10*1024*1024+1);
            bool rejected=false; try { store.Import(large,"sounds"); } catch(IOException) { rejected=true; }
            Check(rejected,"oversize asset rejected");
            string legacyFolder=Path.Combine(folder,"EarlierInstall"), renamedFolder=Path.Combine(folder,"CurrentInstall");
            var legacyStore=new SettingsStore(legacyFolder);
            var legacySettings=new Settings { Volume=.27,Duration=3.46,EmoteTrigger="F9" };
            legacySettings.EmoteImages[0]=legacyStore.Import(asset,"images");
            legacySettings.Sounds[2]=legacyStore.Import(asset,"sounds");
            legacySettings.EmoteImages[1]=asset;
            legacyStore.Save(legacySettings);
            string originalJson=File.ReadAllText(legacyStore.FilePath);
            SettingsStore.MigrateLegacy(legacyFolder,renamedFolder);
            var renamedStore=new SettingsStore(renamedFolder); var migrated=renamedStore.Load();
            Check(migrated.Volume==.27 && migrated.Duration==3.46 && migrated.EmoteTrigger=="F9","rename preserves preferences");
            Check(migrated.EmoteImages[0].StartsWith(renamedFolder) && File.Exists(migrated.EmoteImages[0]),"rename rebases image path");
            Check(migrated.Sounds[2].StartsWith(renamedFolder) && File.Exists(migrated.Sounds[2]),"rename rebases sound path");
            Check(File.ReadAllBytes(migrated.EmoteImages[0]).SequenceEqual(File.ReadAllBytes(asset)),"rename preserves asset bytes");
            Check(migrated.EmoteImages[1]==asset,"rename leaves external paths intact");
            Check(File.ReadAllText(legacyStore.FilePath)==originalJson && File.Exists(legacySettings.EmoteImages[0]),"legacy data retained");
            migrated.Volume=.81; renamedStore.Save(migrated); SettingsStore.MigrateLegacy(legacyFolder,renamedFolder);
            Check(renamedStore.Load().Volume==.81,"migration never overwrites new settings");
            var recentStore=new SettingsStore(Path.Combine(folder,"restore-recent"));
            var oldNameStore=new SettingsStore(Path.Combine(folder,"restore-same-name"));
            var recent=new Settings { Volume=.0834,VoicePackId="madmaggie",PetAppearance="sticker",PetSkinId="samurai",PetFollowCursor=true };
            recent.EmoteImages[0]=recentStore.Import(asset,"images");
            recent.Sounds[0]=recentStore.Import(asset,"sounds"); recent.EmoteImages[1]=asset;
            recentStore.Save(recent);
            oldNameStore.Save(new Settings { Volume=.45,PetEnabled=false });
            string oldNameJson=File.ReadAllText(oldNameStore.FilePath),recentJson=File.ReadAllText(recentStore.FilePath);
            string collisionFolder=Path.Combine(oldNameStore.DirectoryPath,"images"); Directory.CreateDirectory(collisionFolder);
            string collision=Path.Combine(collisionFolder,Path.GetFileName(recent.EmoteImages[0])); File.WriteAllBytes(collision,new byte[]{9,8,7});
            SettingsStore.RestoreProductName(recentStore.DirectoryPath,oldNameStore.DirectoryPath);
            var restored=oldNameStore.Load();
            Check(restored.NameMigrationVersion==1 && restored.Volume==.0834 && restored.VoicePackId=="madmaggie","restored name prefers current settings over ancient same-name installation");
            Check(restored.PetAppearance=="sticker" && restored.PetSkinId=="samurai" && restored.PetFollowCursor,"restored name preserves pet preferences");
            Check(restored.EmoteImages[0].StartsWith(oldNameStore.DirectoryPath) && File.ReadAllBytes(restored.EmoteImages[0]).SequenceEqual(new byte[]{1,2,3}),"restored name copies and rebases images");
            Check(restored.Sounds[0].StartsWith(oldNameStore.DirectoryPath) && File.ReadAllBytes(restored.Sounds[0]).SequenceEqual(new byte[]{1,2,3}),"restored name copies and rebases sounds");
            Check(restored.EmoteImages[1]==asset,"restored name preserves external paths");
            Check(File.ReadAllBytes(collision).SequenceEqual(new byte[]{9,8,7}),"restored name does not overwrite destination assets with matching names");
            Check(File.ReadAllText(recentStore.FilePath)==recentJson && File.Exists(recent.EmoteImages[0]) && File.Exists(recent.Sounds[0]),"restored name retains source config and assets");
            var restoreBackups=Directory.GetFiles(oldNameStore.DirectoryPath,"settings.before-name-restore-*.json");
            Check(restoreBackups.Length==1 && File.ReadAllText(restoreBackups[0])==oldNameJson,"restored name preserves the old target config byte-for-byte");
            restored.Volume=.26; oldNameStore.Save(restored); recent.Volume=.92; recentStore.Save(recent);
            SettingsStore.RestoreProductName(recentStore.DirectoryPath,oldNameStore.DirectoryPath);
            Check(oldNameStore.Load().Volume==.26 && Directory.GetFiles(oldNameStore.DirectoryPath,"settings.before-name-restore-*.json").Length==1,"restored name completion flag prevents repeated overwrites");

            var badSource=new SettingsStore(Path.Combine(folder,"restore-bad-source"));
            var goodTarget=new SettingsStore(Path.Combine(folder,"restore-good-target"));
            goodTarget.Save(new Settings { Volume=.19 }); string goodTargetJson=File.ReadAllText(goodTarget.FilePath);
            foreach(string invalid in new [] { "{broken","null" }) {
                File.WriteAllText(badSource.FilePath,invalid);
                SettingsStore.RestoreProductName(badSource.DirectoryPath,goodTarget.DirectoryPath);
                Check(File.ReadAllText(goodTarget.FilePath)==goodTargetJson && File.ReadAllText(badSource.FilePath)==invalid,"damaged source never replaces good target or alters source");
            }
            badSource.Save(new Settings { Volume=.12 });
            SettingsStore.RestoreProductName(badSource.DirectoryPath,goodTarget.DirectoryPath);
            Check(goodTarget.Load().Volume==.12 && goodTarget.Load().NameMigrationVersion==1,"repaired source can retry an unfinished migration");

            var retrySource=new SettingsStore(Path.Combine(folder,"restore-retry-source"));
            var retryTarget=new SettingsStore(Path.Combine(folder,"restore-retry-target"));
            var retrySettings=new Settings { Volume=.21 }; retrySettings.Sounds[0]=retrySource.Import(asset,"sounds"); retrySource.Save(retrySettings);
            retryTarget.Save(new Settings { Volume=.43 }); string retryOriginal=File.ReadAllText(retryTarget.FilePath);
            bool copyFailed=false;
            using(var locked=new FileStream(retrySettings.Sounds[0],FileMode.Open,FileAccess.Read,FileShare.None)) {
                try { SettingsStore.RestoreProductName(retrySource.DirectoryPath,retryTarget.DirectoryPath); } catch(IOException) { copyFailed=true; }
            }
            Check(copyFailed && File.ReadAllText(retryTarget.FilePath)==retryOriginal && retryTarget.Load().NameMigrationVersion==0,"asset failure leaves target config and completion flag unchanged");
            SettingsStore.RestoreProductName(retrySource.DirectoryPath,retryTarget.DirectoryPath);
            Check(retryTarget.Load().Volume==.21 && retryTarget.Load().NameMigrationVersion==1 && File.Exists(retryTarget.Load().Sounds[0]),"asset copy failure can retry safely");

            string freshTarget=Path.Combine(folder,"restore-new-install"), absentSource=Path.Combine(folder,"restore-absent-source");
            SettingsStore.RestoreProductName(absentSource,freshTarget);
            var freshStore=new SettingsStore(freshTarget);
            Check(freshStore.Load().NameMigrationVersion==1,"fresh installation records migration completion");
            new SettingsStore(absentSource).Save(new Settings { Volume=.88 });
            SettingsStore.RestoreProductName(absentSource,freshTarget);
            Check(freshStore.Load().Volume==.45,"fresh installation cannot be overwritten by legacy settings arriving later");
            Console.WriteLine("PASS: "+checks+" core checks (geometry, gestures, settings recovery, persistence, imports)"); return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
