using System;
using System.IO;
using System.Linq;
using System.Text;
using ApexPing;

class VoicePackTests
{
    static int checks;
    static void Check(bool value,string message) { checks++; if(!value) throw new Exception("FAIL: "+message); }
    static void Wav(string path,byte tag) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using(var w=new BinaryWriter(File.Create(path))) {
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(40);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(48000); w.Write(96000); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(4); w.Write(new byte[]{tag,0,tag,0});
        }
    }
    static string Entry(string root,string id,byte marker) {
        // Deliberately reverse the track order to verify mapping by signal ID.
        return "{\"id\":\""+id+"\",\"name\":\"角色"+id+"\",\"english_name\":\""+id+"\",\"language\":\"zh-CN\",\"tracks\":["+
            string.Join(",",Catalog.Pings.Reverse().Select(p=>{
                string path=Path.Combine(root,id,p.Id+".wav"); Wav(path,marker);
                return "{\"signal_id\":\""+p.Id+"\",\"file\":\""+id+"/"+p.Id+".wav\"}";
            })) + "]}";
    }
    static void CatalogFile(string root,params string[] entries) {
        File.WriteAllText(Path.Combine(root,"catalog.json"),"{\"schema_version\":1,\"packs\":["+string.Join(",",entries)+"]}");
    }
    static int Main(string[] args) {
        try {
            string root=Path.Combine(Path.GetFullPath(args[0]),Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string a=Entry(root,"alpha",11), b=Entry(root,"beta",22);
            CatalogFile(root,a,b);
            var library=new VoicePackLibrary(root);
            Check(library.Packs.Count==2 && library.Warning==null,"two complete packs loaded");
            var settings=new Settings();
            var store=new SettingsStore(Path.Combine(root,"user"));
            string custom=Path.Combine(root,"custom.wav"); Wav(custom,33);
            settings.Sounds[Catalog.Go]=store.Import(custom,"sounds");
            string customPath=settings.Sounds[Catalog.Go];
            Check(library.Resolve(settings,Catalog.Go)==customPath,"legacy custom audio preserved");
            foreach(var pack in library.Packs) {
                library.Select(settings,pack.Id);
                for(int i=0;i<10;i++) Check(library.Resolve(settings,i)==Path.Combine(root,pack.Id,Catalog.Pings[i].Id+".wav"),"correct role/slot "+pack.Id+"/"+i);
            }
            Check(settings.Sounds[Catalog.Go]==customPath,"switching roles retains saved custom audio");
            library.Select(settings,VoicePackLibrary.Builtin);
            Check(Enumerable.Range(0,10).All(i=>library.Resolve(settings,i)==null),"builtin bypasses custom and role audio");
            library.Select(settings,"");
            Check(library.Resolve(settings,Catalog.Go)==customPath,"returning to custom restores saved audio");
            library.Select(settings,"alpha"); store.Save(settings);
            var loaded=store.Load();
            Check(loaded.VoicePackId=="alpha" && library.Resolve(loaded,9)==library.Find("alpha").FileFor(9),"role survives restart");
            string english=Entry(root,"alpha-en",44).Replace("\"language\":\"zh-CN\"","\"language\":\"en-US\"");
            CatalogFile(root,a,b,english);
            library=new VoicePackLibrary(root);
            Check(library.Packs.Count==3 && library.Warning==null,"Chinese and English coexist");
            Check(library.Find("alpha").Language=="zh-CN" && library.Find("alpha-en").Language=="en-US","language metadata retained");
            Check(library.Find("alpha").ToString().Contains("中文") && library.Find("alpha-en").ToString().Contains("English"),"language visible in selector");
            library.Select(settings,"alpha-en"); store.Save(settings);
            loaded=store.Load();
            for(int i=0;i<Catalog.Pings.Length;i++)
                Check(File.ReadAllBytes(library.Resolve(loaded,i))[44]==44,"English mapping and saved choice "+i);
            library.Select(settings,"alpha");
            Check(File.ReadAllBytes(library.Resolve(settings,0))[44]==11,"switching back retains Chinese files");
            CatalogFile(root,a,english.Replace("en-US","fr-FR"));
            var unsupported=new VoicePackLibrary(root);
            Check(unsupported.Packs.Count==1 && unsupported.Warning!=null,"unsupported language skipped without breaking Chinese");
            CatalogFile(root,a,b,english);
            library.ReplaceCustomSound(settings,store,3,custom);
            Check(settings.VoicePackId=="" && File.ReadAllBytes(settings.Sounds[3])[44]==33,"single override activates custom");
            for(int i=0;i<10;i++) if(i!=3)
                Check(settings.Sounds[i].StartsWith(store.DirectoryPath) && File.ReadAllBytes(settings.Sounds[i])[44]==11,"other slot snapshotted "+i);
            library.Select(settings,"beta"); library.ReplaceCustomSound(settings,store,9,null);
            Check(settings.VoicePackId=="" && library.Resolve(settings,9)==null && File.ReadAllBytes(settings.Sounds[0])[44]==22,"reset one slot preserves rest of selected role");
            library.Select(settings,"alpha");
            string prior=settings.VoicePackId; var priorSounds=settings.Sounds;
            bool rejected=false;
            try { library.ReplaceCustomSound(settings,store,2,Path.Combine(root,"missing.wav")); } catch(IOException) { rejected=true; }
            Check(rejected && settings.VoicePackId==prior && object.ReferenceEquals(settings.Sounds,priorSounds),"failed import cannot partly change selection");
            File.Delete(library.Find("alpha").FileFor(9));
            Check(library.Resolve(settings,9)==null,"deleted role clip falls back to synthesized tone, not a different role");
            rejected=false; try { library.Select(settings,"alpha"); } catch(IOException) { rejected=true; }
            Check(rejected,"incomplete role cannot be selected");
            library=new VoicePackLibrary(root);
            Check(library.Packs.Count==2 && library.Find("beta")!=null && library.Find("alpha-en")!=null && library.Warning!=null,"one broken Chinese role does not disable other roles or its English pack");
            string invalid=b.Replace("\"id\":\"beta\"","\"id\":\"unsafe\"").Replace("beta/avoid.wav","../outside.wav");
            CatalogFile(root,invalid,b);
            library=new VoicePackLibrary(root);
            Check(library.Packs.Count==1 && library.Find("unsafe")==null,"path escape rejected");
            CatalogFile(root,b.Replace("\"signal_id\":\"avoid\"","\"signal_id\":\"enemy\""),b);
            library=new VoicePackLibrary(root);
            Check(library.Packs.Count==1 && library.Warning!=null,"duplicate signal rejected");
            CatalogFile(root,b,b);
            library=new VoicePackLibrary(root);
            Check(library.Packs.Count==1 && library.Warning!=null,"duplicate role rejected");
            File.WriteAllText(Path.Combine(root,"catalog.json"),"{broken");
            library=new VoicePackLibrary(root);
            Check(library.Packs.Count==0 && library.Warning!=null,"corrupt catalog does not crash startup");
            settings.VoicePackId="missing";
            Check(library.Resolve(settings,0)==null,"missing pack does not use unrelated saved custom audio");
            library=new VoicePackLibrary(Path.Combine(root,"absent"));
            Check(library.Packs.Count==0 && library.Warning==null,"app works without optional local voice library");
            File.WriteAllText(store.FilePath,"{\"Volume\":0.3}");
            loaded=store.Load();
            Check(loaded.VoicePackId=="" && loaded.Volume==.3,"old config without voice selection keeps custom mode");
            Console.WriteLine("PASS: "+checks+" voice pack checks (switching, mapping, persistence, custom edits, missing/corrupt packs)");
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
