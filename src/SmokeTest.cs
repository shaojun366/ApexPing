using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ApexPing
{
    // Runs the real WPF app and native hooks with an isolated data directory.
    internal static class SmokeTest
    {
        static void Check(bool condition,string message) { if(!condition) throw new Exception(message); }
        public static void Run(AppHost host,string folder) {
            var log=new StringBuilder();
            try {
                var window=Application.Current.MainWindow;
                log.AppendLine("Hotkey: "+host.HotkeyDiagnostic);
                window.UpdateLayout(); Capture(window,Path.Combine(folder,"settings.png"));
                log.AppendLine("PASS: settings window rendered");
                var settingsWindow=(SettingsWindow)window;
                settingsWindow.ShowPageForTest(1); Capture(window,Path.Combine(folder,"emotes.png"));
                settingsWindow.ShowPageForTest(2); Capture(window,Path.Combine(folder,"preferences.png"));
                var volumeSlider=VisualChildren(window).OfType<System.Windows.Controls.Slider>().First(s=>s.Maximum==100);
                double savedVolume=host.Settings.Volume; bool savedMuted=host.Settings.Muted;
                host.Settings.Muted=false; volumeSlider.Value=13;
                host.Audio.Play(Catalog.Go);
                var media=host.Audio.CurrentOutput;
                Check(media!=null && Math.Abs(media.Volume-.13)<.0001 && !media.IsMuted,"first PCM playback starts at selected sample gain");
                volumeSlider.Value=7;
                Check(Math.Abs(media.Volume-.07)<.0001,"volume slider updates PCM sample gain immediately");
                volumeSlider.Value=0;
                Check(media.Volume==0 && media.IsMuted,"zero slider silences PCM output");
                host.Audio.Stop(); host.Settings.Muted=savedMuted; volumeSlider.Value=savedVolume*100;
                host.Audio.ApplyVolume();
                log.AppendLine("PASS: first PCM playback gain, live volume slider and zero-volume silence");
                if(host.VoicePacks.Packs.Count>0) {
                    var selector=VisualChildren(window).OfType<System.Windows.Controls.ComboBox>().First(c=>c.Name=="VoicePackSelector");
                    Check(selector.Items.Count==host.VoicePacks.Packs.Count+2,"voice role selector entries");
                    string previous=host.Settings.VoicePackId;
                    foreach(int choice in new [] { 2, selector.Items.Count-1 }) {
                        selector.SelectedIndex=choice;
                        var chosen=host.VoicePacks.Packs[choice-2];
                        Check(host.Settings.VoicePackId==chosen.Id,"voice selection event");
                        for(int i=0;i<Catalog.Pings.Length;i++) Check(host.VoicePacks.Resolve(host.Settings,i)==chosen.FileFor(i),"all role signal mappings");
                        host.Store.Save(host.Settings);
                        Check(host.Store.Load().VoicePackId==chosen.Id,"voice selection persisted");
                    }
                    selector.SelectedIndex=0;
                    Check(Enumerable.Range(0,10).All(i=>host.VoicePacks.Resolve(host.Settings,i)==null),"builtin selector fallback");
                    selector.SelectedIndex=1;
                    Check(host.Settings.VoicePackId=="","custom selector");
                    int pathfinder=host.VoicePacks.Packs.ToList().FindIndex(v=>v.Id=="pathfinder");
                    selector.SelectedIndex=pathfinder>=0 ? pathfinder+2 : 2;
                    window.UpdateLayout(); Capture(window,Path.Combine(folder,"voices.png"));
                    int englishPathfinder=host.VoicePacks.Packs.ToList().FindIndex(v=>v.Id=="pathfinder-en");
                    if(englishPathfinder>=0) {
                        selector.SelectedIndex=englishPathfinder+2;
                        Check(host.Settings.VoicePackId=="pathfinder-en","English role selectable without replacing Chinese");
                        window.UpdateLayout(); Capture(window,Path.Combine(folder,"voices-english.png"));
                    }
                    host.VoicePacks.Select(host.Settings,previous);
                    log.AppendLine("PASS: role selector switched all ten signals, restored builtin/custom modes and persisted selection");
                }
                settingsWindow.ShowPageForTest(4);
                Check(VisualChildren(window).OfType<BadgeView>().Count()==3,"three badge cards render");
                int oldBadge=host.Settings.BadgeIndex;
                var selectBadge=VisualChildren(window).OfType<System.Windows.Controls.Button>().First(b=>b.Name=="BadgeDefault2");
                selectBadge.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                Check(host.Settings.BadgeIndex==2,"badge default button selects predator");
                host.Store.Save(host.Settings);
                Check(host.Store.Load().BadgeIndex==2,"badge default persists");
                window.UpdateLayout(); Capture(window,Path.Combine(folder,"badges.png"));
                if(Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"badges")))
                    Check(BadgeArt.HasGameImages,"three local game badge textures loaded");
                host.Settings.BadgeIndex=oldBadge;
                double savedBadgeDuration=host.Settings.BadgeDuration;
                var badgeDurationSelector=VisualChildren(window).OfType<System.Windows.Controls.ComboBox>().First(c=>c.Name=="BadgeDurationSelector");
                badgeDurationSelector.SelectedIndex=Array.IndexOf(Catalog.BadgeDurations,600.0);
                Check(host.Settings.BadgeDuration==600,"badge duration selector sets ten minutes");
                host.Store.Save(host.Settings);
                Check(host.Store.Load().BadgeDuration==600,"badge duration persists");
                host.Settings.BadgeDuration=savedBadgeDuration;
                log.AppendLine("PASS: badge page, artwork, default button and persistence");
                settingsWindow.ShowPageForTest(5);
                window.UpdateLayout(); Capture(window,Path.Combine(folder,"pet-settings.png"));
                bool petEnabled=host.Settings.PetEnabled,petRoam=host.Settings.PetRoam,skipFull=host.Settings.SkipFullscreen;
                bool petFollow=host.Settings.PetFollowCursor,petFiles=host.Settings.PetFileReactions;
                string petSkin=host.Settings.PetSkinId;
                string petAppearance=host.Settings.PetAppearance;
                double petScale=host.Settings.PetScale;
                host.Settings.SkipFullscreen=false; host.Settings.PetEnabled=true; host.Settings.PetRoam=false;
                IntPtr beforePet=Native.GetForegroundWindow(); host.Pet.Configure(false);
                Check(host.Pet.IsVisible,"pet is enabled and visible");
                Check(Native.GetForegroundWindow()==beforePet,"pet reveal preserves foreground");
                long petStyles=Native.GetWindowLongPtr(host.Pet.Window.Handle,-20).ToInt64();
                Check((petStyles&0x08000080)==0x08000080,"pet tool window and no activate styles");
                var petView=host.Pet.Window.PetView;
                host.Settings.PetAppearance="model3d"; host.Pet.Configure(false); host.Pet.Window.UpdateLayout();
                if(NessieMesh.Shared!=null) {
                    Check(petView.UsesGameModel && !petView.UsesStickerImage,"restored 3D model is selected and hides the sticker");
                    double previewTime=0;
                    foreach(string pose in new [] { "idle","walk","wave","dance","eat","sleep","drag","pat","tickle","tailwag","jump" }) {
                        for(int frame=0;frame<24;frame++) { previewTime+=1.0/30; petView.Pose(previewTime,pose,0,pose=="idle" || pose=="walk" || pose=="sleep" || pose=="drag" ? -1 : frame/30.0,"动作预览"); }
                        petView.UpdateLayout(); Capture(petView,Path.Combine(folder,"nessie-3d-"+pose+".png"));
                        Check(!petView.HitCreature(new Point(5,5)),"3D transparent corner stays click-through: "+pose);
                    }
                    int modelHits=0;
                    for(int x=30;x<220;x+=15) for(int y=50;y<230;y+=15) if(petView.HitCreature(new Point(x,y))) modelHits++;
                    Check(modelHits>5,"3D mesh is clickable");
                    CheckPetClicks(host,"model3d");
                }
                settingsWindow.ShowPageForTest(5);
                var waveButton=VisualChildren(window).OfType<System.Windows.Controls.Button>().First(b=>b.Name=="PetWave");
                waveButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); Check(host.Pet.State=="wave","settings wave action");
                var danceButton=VisualChildren(window).OfType<System.Windows.Controls.Button>().First(b=>b.Name=="PetDance");
                danceButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); Check(host.Pet.State=="dance","settings dance action");
                var jumpButton=VisualChildren(window).OfType<System.Windows.Controls.Button>().First(b=>b.Name=="PetJump");
                jumpButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); Check(host.Pet.State=="jump","settings jump action");
                var patButton=VisualChildren(window).OfType<System.Windows.Controls.Button>().First(b=>b.Name=="PetPat");
                patButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); Check(host.Pet.State=="pat","settings pat action");
                var appearanceSelector=VisualChildren(window).OfType<System.Windows.Controls.ComboBox>().First(c=>c.Name=="PetAppearanceSelector");
                appearanceSelector.SelectedIndex=1;
                Check(host.Settings.PetAppearance=="sticker" && petView.Appearance=="sticker","appearance selector switches to 2D");
                host.Store.Save(host.Settings); Check(host.Store.Load().PetAppearance=="sticker","appearance selection persists");
                window.UpdateLayout(); Capture(window,Path.Combine(folder,"pet-settings-2d.png"));
                Check(!petView.UsesGameModel,"desktop Nessie uses 2D sticker artwork");
                if(Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pet-assets","stickers")))
                    Check(petView.UsesStickerImage,"packaged pet uses the new transparent image");
                host.Pet.Window.UpdateLayout();
                int hits=0;
                for(int px=30;px<220;px+=15) for(int py=70;py<235;py+=15) if(petView.HitCreature(new Point(px,py))) hits++;
                Check(hits>5 && !petView.HitCreature(new Point(0,0)),"creature hit testing excludes transparent margins");
                host.Pet.Feed();
                Check(host.Pet.State=="happy","feeding starts reaction");
                petView.UpdateLayout(); Capture(petView,Path.Combine(folder,"nessie.png"));
                settingsWindow.ShowPageForTest(5);
                var followToggle=VisualChildren(window).OfType<System.Windows.Controls.CheckBox>().First(c=>c.Name=="PetFollowCursorToggle");
                followToggle.IsChecked=true; followToggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                host.Store.Save(host.Settings);
                Check(host.Settings.PetFollowCursor && host.Store.Load().PetFollowCursor,"follow cursor toggle applies and persists");
                followToggle.IsChecked=false; followToggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                var filesToggle=VisualChildren(window).OfType<System.Windows.Controls.CheckBox>().First(c=>c.Name=="PetFileReactionsToggle");
                filesToggle.IsChecked=true; filesToggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                host.Store.Save(host.Settings);
                Check(host.Settings.PetFileReactions && host.Store.Load().PetFileReactions,"desktop file reaction toggle applies and persists");
                filesToggle.IsChecked=false; filesToggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                var home=host.Pet.Placement;
                Check(!host.Pet.ReactToFileAt(home.X-160,home.Y-120,false),"disabled file watcher reactions are ignored");
                Check(host.Pet.ReactToFileAt(home.X-160,home.Y-120,true) && host.Pet.State=="eat","safe preview starts eating without touching files");
                host.Pet.RememberPosition();
                Check(Math.Abs(host.Settings.PetX-home.X)<.1 && Math.Abs(host.Settings.PetY-home.Y)<.1,"transient eating position is not saved as home");
                petView.Pose(1,"eat",0,.6,"啊呜，吃饱啦！"); petView.UpdateLayout(); Capture(petView,Path.Combine(folder,"nessie-eating.png"));
                host.Pet.Wave();
                Check(Math.Abs(host.Pet.Placement.X-home.X)<.1 && Math.Abs(host.Pet.Placement.Y-home.Y)<.1,"interrupting eating restores its original location");
                Check(host.Pet.State=="wave","wave interrupts eating after returning home");
                host.Pet.ReactToFileAt(home.X-160,home.Y-120,true); host.Pet.Dance();
                Check(host.Pet.State=="dance" && Math.Abs(host.Pet.Placement.X-home.X)<.1 && Math.Abs(host.Pet.Placement.Y-home.Y)<.1,"dance interrupts eating after returning home");
                var skinControl=VisualChildren(window).OfType<System.Windows.Controls.ComboBox>().First(c=>c.Name=="PetSkinSelector");
                skinControl.SelectedIndex=2;
                Check(host.Settings.PetSkinId==PetSkins.Ids[2] && petView.SkinId==PetSkins.Ids[2],"skin selector updates desktop sticker");
                host.Store.Save(host.Settings);
                Check(host.Store.Load().PetSkinId==PetSkins.Ids[2],"skin selection persists");
                for(int skin=0;skin<PetSkins.Ids.Length;skin++) {
                    settingsWindow.ShowPageForTest(5);
                    var selector=VisualChildren(window).OfType<System.Windows.Controls.ComboBox>().First(c=>c.Name=="PetSkinSelector");
                    selector.SelectedIndex=skin;
                    Check(petView.SkinId==PetSkins.Ids[skin],"skin switches immediately: "+PetSkins.Ids[skin]);
                    CheckPetClicks(host,PetSkins.Ids[skin]);
                    if(Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pet-assets","stickers")))
                        Check(petView.UsesStickerImage,"skin image loads: "+PetSkins.Ids[skin]);
                    foreach(double facing in new [] { -55.0,75.0 }) {
                        petView.Pose(0,"idle",facing,-1,"");
                        Check(!petView.HitCreature(new Point(5,5)) && !petView.HitCreature(new Point(235,245)),"transparent corners pass clicks: "+PetSkins.Ids[skin]);
                        int opaque=0;
                        for(int x=30;x<220;x+=15) for(int y=50;y<230;y+=15) if(petView.HitCreature(new Point(x,y))) opaque++;
                        Check(opaque>5,"visible skin is clickable in each direction: "+PetSkins.Ids[skin]);
                    }
                    petView.Pose(0,"idle",0,-1,"");
                    petView.UpdateLayout(); Capture(petView,Path.Combine(folder,"nessie-"+PetSkins.Ids[skin]+".png"));
                    foreach(string pose in new [] { "walk","wave","dance","eat","pat","tickle","tailwag","jump" }) {
                        petView.Pose(1.25,pose,0,.7,"动作预览"); petView.UpdateLayout(); Capture(petView,Path.Combine(folder,"nessie-"+PetSkins.Ids[skin]+"-"+pose+".png"));
                    }
                }
                CheckPetClickCancellation(host);
                log.AppendLine("PASS: 3D and all four 2D skins respond to head/body/tail clicks and double-click jump; drag, capture loss, menus, hiding and mode changes cancel pending clicks");
                var petMenu=host.Pet.Window.ContextMenu;
                petMenu.PlacementTarget=petView; petMenu.IsOpen=true; petMenu.UpdateLayout();
                if(petMenu.ActualWidth>0 && petMenu.ActualHeight>0) Capture(petMenu,Path.Combine(folder,"pet-menu.png"));
                var feedItem=petMenu.Items.OfType<System.Windows.Controls.MenuItem>().First(i=>(string)i.Header=="喂一条小鱼");
                feedItem.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                Check(host.Pet.State=="happy","context menu feeds pet");
                var roamingItem=petMenu.Items.OfType<System.Windows.Controls.MenuItem>().First(i=>i.IsCheckable);
                roamingItem.IsChecked=true; roamingItem.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                Check(host.Settings.PetRoam,"context menu changes roaming");
                var skinsMenu=petMenu.Items.OfType<System.Windows.Controls.MenuItem>().First(i=>(string)i.Header=="切换皮肤");
                var secondSkin=skinsMenu.Items.OfType<System.Windows.Controls.MenuItem>().First(i=>(string)i.Header==PetSkins.Names[1]);
                secondSkin.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
                Check(host.Settings.PetSkinId==PetSkins.Ids[1] && petView.SkinId==PetSkins.Ids[1],"context menu switches skin");
                petMenu.IsOpen=false; host.Settings.PetRoam=false; host.Pet.Configure(false);
                var petBounds=host.Pet.Placement;
                host.Pet.MoveTo(petBounds.X-80,petBounds.Y-30,true);
                host.Store.Save(host.Settings);
                var petSaved=host.Store.Load();
                Check(petSaved.PetHasPosition && Math.Abs(petSaved.PetX-host.Pet.Placement.X)<.1,"pet drag position persists");
                window.UpdateLayout();
                var sizeControl=VisualChildren(window).OfType<System.Windows.Controls.Slider>().First(s=>s.Minimum==.6);
                sizeControl.Value=1.2;
                Check(host.Settings.PetScale==1.2 && host.Pet.Placement.Width>petBounds.Width,"pet size slider updates desktop window");
                host.Settings.SkipFullscreen=true; host.Pet.UpdateVisibility(true);
                Check(!host.Pet.IsVisible,"fullscreen hides pet");
                host.Pet.UpdateVisibility(false); Check(host.Pet.IsVisible,"leaving fullscreen restores pet");
                host.TogglePause(); Check(!host.Pet.IsVisible,"global pause hides pet");
                host.TogglePause(); host.Pet.UpdateVisibility(false); Check(host.Pet.IsVisible,"resume restores pet");
                settingsWindow.ShowPageForTest(5);
                var showPet=VisualChildren(window).OfType<System.Windows.Controls.CheckBox>().First(c=>c.Name=="PetEnabledToggle");
                showPet.IsChecked=false; showPet.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Check(!host.Settings.PetEnabled && !host.Pet.IsVisible,"settings toggle hides pet");
                host.Pet.ResetPosition();
                var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)host.Pet.Placement.X,(int)host.Pet.Placement.Y)).WorkingArea;
                Check(host.Pet.Placement.Left>=area.Left && host.Pet.Placement.Top>=area.Top && host.Pet.Placement.Y<=area.Bottom,"recall stays in monitor work area");
                var invalidPet=Path.Combine(folder,"invalid-pet"); Directory.CreateDirectory(invalidPet);
                File.WriteAllBytes(Path.Combine(invalidPet,"nessie.mesh"),new byte[]{1,2,3});
                Check(NessieMesh.Load(invalidPet)==null && NessieMesh.Load(Path.Combine(folder,"missing-pet"))==null,"missing and damaged pet models fall back");
                string invalidPng=Path.Combine(invalidPet,"damaged.png"); File.WriteAllBytes(invalidPng,new byte[]{1,2,3});
                Check(PetSprite.Load(invalidPng,"classic")==null && PetSprite.Load(Path.Combine(invalidPet,"missing.png"),"classic")==null,"missing and damaged sticker images fall back");
                host.Settings.PetEnabled=petEnabled; host.Settings.PetRoam=petRoam; host.Settings.PetScale=petScale; host.Settings.PetSkinId=petSkin; host.Settings.SkipFullscreen=skipFull;
                host.Settings.PetFollowCursor=petFollow; host.Settings.PetFileReactions=petFiles; host.Settings.PetAppearance=petAppearance; host.Pet.Configure(false);
                log.AppendLine("PASS: restored 3D, independent appearance selection, rigged 2D skins, wave/dance actions, transparent clicks, no activation, follow/file toggles, eating interruption and return, position, size, fullscreen and pause");
                settingsWindow.ShowPageForTest(0);
                var image=Art.LoadImage(Path.Combine(folder,"settings.png"));
                Check(image!=null && image.PixelWidth==256,"image decoder and resize");
                Check(Art.LoadImage(Path.Combine(folder,"missing.png"))==null,"missing image fallback");
                for(int sound=0;sound<10;sound++) AudioService.ValidateWav(Path.Combine(folder,"generated-audio","ping-"+sound+".wav"));
                log.AppendLine("PASS: emotes/preferences rendered; image decode, missing asset fallback, ten WAV files validated");
                var screen=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                var pt=new Native.Point(screen.Left+screen.Width/2,screen.Top+screen.Height/2);
                IntPtr focused=Native.GetForegroundWindow();
                host.Overlays.Gesture(new GestureEvent { Phase="begin",Origin=pt,Position=pt });
                var overlay=host.Overlays.Windows.First(w=>w.IsVisible);
                long styles=Native.GetWindowLongPtr(overlay.Handle,-20).ToInt64();
                Check((styles&0x20)!=0,"overlay must be click-through");
                Check((styles&0x08000000)!=0,"overlay must not activate");
                Check((styles&0x80)!=0,"overlay must be hidden from taskbar");
                Check(focused==Native.GetForegroundWindow(),"overlay stole foreground focus");
                log.AppendLine("PASS: native click-through, toolwindow, no-activate styles and foreground preserved");
                var local=overlay.Local(pt);
                Check(Math.Abs(local.X-overlay.ActualWidth/2)<3 && Math.Abs(local.Y-overlay.ActualHeight/2)<3,"physical screen to WPF mapping");
                log.AppendLine("PASS: screen/DPI coordinate conversion");
                host.Overlays.Gesture(new GestureEvent { Phase="move",Origin=pt,Position=new Native.Point(pt.X,pt.Y-100),Moved=true });
                Check(overlay.Surface.Selected==0,"north should select avoid");
                overlay.UpdateLayout(); Capture(overlay.Surface,Path.Combine(folder,"overlay.png"));
                host.Overlays.Gesture(new GestureEvent { Phase="end",Origin=pt,Position=new Native.Point(pt.X,pt.Y-100),Moved=true,Elapsed=400 });
                Check(!overlay.Surface.WheelVisible && overlay.Surface.Markers.Count==1 && overlay.Surface.Markers[0].Kind==0,"release should send avoid");
                log.AppendLine("PASS: real overlay begin/move/release");
                host.Overlays.Gesture(new GestureEvent { Phase="begin",Origin=pt,Position=pt });
                host.Overlays.Gesture(new GestureEvent { Phase="cancel",Origin=pt,Position=pt });
                Check(!overlay.Surface.WheelVisible && overlay.Surface.Markers.Count==1,"cancel should not send");
                host.Overlays.Gesture(new GestureEvent { Phase="begin",Origin=pt,Position=pt });
                host.Overlays.Gesture(new GestureEvent { Phase="end",Origin=pt,Position=new Native.Point(pt.X+(int)(70*overlay.DpiScale),pt.Y),Moved=true,Elapsed=400 });
                Check(overlay.Surface.Markers.Count==1,"the entire visible inner circle must cancel");
                host.TogglePause(); Check(host.Paused && host.Overlays.Windows.All(w=>w.Surface.Markers.Count==0),"pause should clear all markers");
                host.TogglePause(); Check(!host.Paused,"resume"); log.AppendLine("PASS: cancel, pause, clear and resume");
                for(int i=0;i<2;i++) {
                    host.Overlays.Gesture(new GestureEvent { Phase="begin",Origin=pt,Position=pt });
                    host.Overlays.Gesture(new GestureEvent { Phase="end",Origin=pt,Position=pt,Elapsed=70 });
                }
                Check(overlay.Surface.Markers.Count==1 && overlay.Surface.Markers[0].Kind==Catalog.Enemy,"double tap replaces location with enemy");
                log.AppendLine("PASS: double tap enemy replaces the first waypoint");
                host.Overlays.Clear();
                int savedBadge=host.Settings.BadgeIndex;
                host.Settings.BadgeIndex=1;
                host.Overlays.Gesture(new GestureEvent { Phase="begin",Badge=true,Origin=pt,Position=pt });
                host.Overlays.Gesture(new GestureEvent { Phase="end",Badge=true,Origin=pt,Position=pt,Elapsed=70 });
                Check(overlay.Surface.Markers.Count==1 && overlay.Surface.Markers[0].Badge && overlay.Surface.Markers[0].Kind==1,"F2 tap throws chosen master badge");
                host.Overlays.Clear();
                host.Overlays.Gesture(new GestureEvent { Phase="begin",Badge=true,Origin=pt,Position=pt });
                var badgeDirection=new Native.Point(pt.X-(int)(120*overlay.DpiScale),pt.Y+(int)(70*overlay.DpiScale));
                host.Overlays.Gesture(new GestureEvent { Phase="move",Badge=true,Origin=pt,Position=badgeDirection,Moved=true });
                Check(overlay.Surface.Selected==2 && overlay.Surface.WheelVisible && overlay.Surface.Badge,"three-way wheel selects predator");
                overlay.UpdateLayout(); Capture(overlay.Surface,Path.Combine(folder,"badge-wheel.png"));
                host.Overlays.Gesture(new GestureEvent { Phase="end",Badge=true,Origin=pt,Position=badgeDirection,Moved=true,Elapsed=500 });
                Check(overlay.Surface.Markers.Count==1 && overlay.Surface.Markers[0].Badge && host.Settings.BadgeIndex==2,"badge wheel throws and remembers choice");
                host.Overlays.Gesture(new GestureEvent { Phase="begin",Badge=true,Origin=pt,Position=pt });
                host.Overlays.Gesture(new GestureEvent { Phase="end",Badge=true,Origin=pt,Position=pt,Moved=true,Elapsed=500 });
                Check(overlay.Surface.Markers.Count==1,"badge center release cancels");
                host.Overlays.Gesture(new GestureEvent { Phase="begin",Badge=true,Origin=pt,Position=pt });
                host.Overlays.Gesture(new GestureEvent { Phase="cancel",Badge=true,Origin=pt,Position=pt });
                Check(overlay.Surface.Markers.Count==1 && !overlay.Surface.WheelVisible,"badge explicit cancellation");
                host.Overlays.Clear();
                for(int i=0;i<3;i++) host.Overlays.ThrowBadge(i,new Native.Point(pt.X+(i-1)*260,pt.Y));
                foreach(var marker in overlay.Surface.Markers) marker.Born-=1;
                overlay.Surface.InvalidateVisual(); overlay.UpdateLayout(); Capture(overlay.Surface,Path.Combine(folder,"badge-throws.png"));
                var corner=host.Overlays.ThrowBadge(0,new Native.Point(screen.Left,screen.Top));
                Check(corner.Point.X>=110*host.Settings.Scale && corner.Point.Y>=230*host.Settings.Scale,"badges avoid screen edges");
                for(int i=0;i<20;i++) host.Overlays.ThrowBadge(i%3,pt);
                Check(overlay.Surface.Markers.Count==16,"badge spam is bounded");
                host.Settings.KeepLast=true; host.Overlays.ThrowBadge(1,pt);
                Check(host.Overlays.Windows.Sum(w=>w.Surface.Markers.Count(m=>m.Badge))==16,"signal keep-last does not clear badge markers");
                host.Settings.KeepLast=false;
                host.Settings.BadgeDuration=0;
                foreach(var marker in overlay.Surface.Markers) marker.Born-=700;
                typeof(OverlayManager).GetMethod("Tick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(host.Overlays,null);
                Check(overlay.Surface.Markers.Count==16,"permanent badges survive beyond ten minutes");
                host.Overlays.Ping(Catalog.Go,false,pt);
                host.Overlays.ClearBadges();
                Check(overlay.Surface.Markers.Count==1 && !overlay.Surface.Markers[0].Badge,"clear badges preserves pings");
                host.Overlays.Clear(); host.Settings.BadgeDuration=10;
                var timedBadge=host.Overlays.ThrowBadge(1,pt); timedBadge.Born-=11;
                typeof(OverlayManager).GetMethod("Tick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(host.Overlays,null);
                Check(overlay.Surface.Markers.Count==0,"badges expire at their own configured duration");
                host.Overlays.ThrowBadge(2,pt); host.TogglePause();
                Check(host.Overlays.Windows.All(w=>w.Surface.Markers.Count==0),"pause clears badges"); host.TogglePause();
                host.Settings.BadgeIndex=savedBadge;
                host.Settings.BadgeDuration=savedBadgeDuration;
                log.AppendLine("PASS: F2 tap, three-way wheel, remembered choice, cancel, edges, bounded count, lifetime and pause");
                host.Store.Save(host.Settings); Check(File.Exists(host.Store.FilePath),"settings persistence");
                log.AppendLine("PASS: settings persisted"); log.AppendLine("SMOKE TEST PASSED");
            } catch(Exception ex) { log.AppendLine("SMOKE TEST FAILED: "+ex); Environment.ExitCode=1; }
            File.WriteAllText(Path.Combine(folder,"smoke-test.txt"),log.ToString());
        }
        static void RestPet(NessieView pet,double facing=0) {
            for(int i=0;i<40;i++) pet.Pose(i/30.0,"idle",facing,-1,"");
            pet.UpdateLayout();
        }
        static Point PetRegionPoint(NessieView pet,string region) {
            var points=new System.Collections.Generic.List<Point>();
            for(int x=12;x<235;x+=5) for(int y=30;y<240;y+=5) {
                var point=new Point(x,y);
                if(pet.InteractionRegion(point)==region) points.Add(point);
            }
            Check(points.Count>0,"visible interaction region: "+region+" / "+pet.Appearance+" / "+pet.SkinId);
            double mx=points.Average(p=>p.X),my=points.Average(p=>p.Y);
            return points.OrderBy(p=>(p.X-mx)*(p.X-mx)+(p.Y-my)*(p.Y-my)).First();
        }
        static void CheckPetClicks(AppHost host,string label) {
            var window=host.Pet.Window; var pet=window.PetView;
            var events=new System.Collections.Generic.List<string>();
            Action<string> record=events.Add; window.Interacted+=record;
            double delay=System.Windows.Forms.SystemInformation.DoubleClickTime/1000.0,now=100;
            IntPtr foreground=Native.GetForegroundWindow();
            try {
                string[] regions={"head","body","tail"},states={"pat","tickle","tailwag"};
                for(int i=0;i<regions.Length;i++) {
                    // Turn the 3D plush to expose its short tail, which the torso can occlude head-on.
                    window.CancelDrag(); RestPet(pet,i==2 && pet.UsesGameModel ? 75 : 0); events.Clear();
                    Point local=PetRegionPoint(pet,regions[i]),screen=pet.PointToScreen(local);
                    Check(window.BeginPointer(now,screen,local),label+" accepts "+regions[i]+" press");
                    Check(window.IsPressed && !window.Dragging,label+" press stays distinct from drag");
                    window.EndPointer(now+delay*.1,screen);
                    Check(events.Count==0,label+" single waits for possible double click");
                    window.AdvancePointer(now+delay+.01);
                    Check(events.SequenceEqual(new [] { regions[i] }) && host.Pet.State==states[i],label+" mapped "+regions[i]+" response");
                    now+=5;
                }
                RestPet(pet); events.Clear();
                var point=PetRegionPoint(pet,"body"); var physical=pet.PointToScreen(point);
                window.BeginPointer(now,physical,point); window.EndPointer(now+delay*.1,physical);
                window.BeginPointer(now+delay*.4,physical,point); window.EndPointer(now+delay*.5,physical);
                window.AdvancePointer(now+delay+1);
                Check(events.SequenceEqual(new [] { "jump" }) && host.Pet.State=="jump",label+" double click jumps exactly once without a single-click reaction");
                Check(foreground==Native.GetForegroundWindow(),label+" pointer interactions preserve foreground");
            } finally { window.CancelDrag(); window.Interacted-=record; }
        }
        static void CheckPetClickCancellation(AppHost host) {
            var window=host.Pet.Window; var pet=window.PetView;
            int events=0; Action<string> record=delegate { events++; }; window.Interacted+=record;
            double now=500,delay=System.Windows.Forms.SystemInformation.DoubleClickTime/1000.0;
            try {
                RestPet(pet); var local=PetRegionPoint(pet,"body"); var physical=pet.PointToScreen(local);
                Check(!window.BeginPointer(now,pet.PointToScreen(new Point(0,0)),new Point(0,0)),"transparent padding cannot begin a pet interaction");
                window.BeginPointer(now,physical,local); window.EndPointer(now+delay*.1,physical);
                Check(!host.Pet.ReactToFileAt(physical.X,physical.Y,true),"file reaction waits while a click is pending");
                window.BeginPointer(now+delay*.4,physical,local);
                var moved=new Point(physical.X-35,physical.Y-20); window.MovePointer(now+delay*.5,moved);
                Check(window.Dragging,"second press can become a real drag");
                window.EndPointer(now+delay*.6,moved); window.AdvancePointer(now+delay+1);
                Check(events==0 && !window.IsPressed && host.Settings.PetHasPosition,"drag cancels pending single and double, then saves position");

                now+=5; RestPet(pet); local=PetRegionPoint(pet,"body"); physical=pet.PointToScreen(local);
                window.BeginPointer(now,physical,local);
                window.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0) { RoutedEvent=System.Windows.Input.Mouse.LostMouseCaptureEvent });
                window.EndPointer(now+delay*.1,physical); window.AdvancePointer(now+delay+1);
                Check(events==0 && !window.IsPressed,"lost capture cancels press without interaction");

                now+=5; window.BeginPointer(now,physical,local); window.EndPointer(now+delay*.1,physical);
                window.ContextMenu.PlacementTarget=pet; window.ContextMenu.IsOpen=true;
                window.AdvancePointer(now+delay+1); window.ContextMenu.IsOpen=false;
                Check(events==0,"opening the menu cancels a delayed single click");

                now+=5; window.BeginPointer(now,physical,local); window.EndPointer(now+delay*.1,physical);
                window.Hide(); window.AdvancePointer(now+delay+1); host.Pet.Configure(false);
                Check(events==0,"hiding cancels a delayed single click");

                now+=5; RestPet(pet); local=PetRegionPoint(pet,"body"); physical=pet.PointToScreen(local);
                window.BeginPointer(now,physical,local); window.EndPointer(now+delay*.1,physical);
                string previous=host.Settings.PetAppearance;
                host.Settings.PetAppearance=previous=="sticker" ? "model3d" : "sticker"; host.Pet.Configure(false);
                window.AdvancePointer(now+delay+1);
                Check(events==0,"switching appearance cancels a delayed single click");
                host.Settings.PetAppearance=previous; host.Pet.Configure(false);
            } finally { window.CancelDrag(); window.Interacted-=record; }
        }
        static System.Collections.Generic.IEnumerable<DependencyObject> VisualChildren(DependencyObject parent) {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++) {
                var child=VisualTreeHelper.GetChild(parent,i); yield return child;
                foreach(var nested in VisualChildren(child)) yield return nested;
            }
        }
        static void Capture(FrameworkElement element,string path) {
            var bitmap=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),96,96,PixelFormats.Pbgra32);
            bitmap.Render(element); var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var stream=File.Create(path)) encoder.Save(stream);
        }
    }
}
