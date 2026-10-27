using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace ApexPing
{
    internal sealed class SettingsWindow : Window
    {
        readonly AppHost host;
        readonly Grid body = new Grid();
        readonly List<Button> navigation = new List<Button>();
        readonly TextBlock status = Text("准备就绪 · 设置自动保存",11,"#919AA7");
        readonly Button pause = new Button();
        readonly TextBlock state = Text("●  桌面信号已就绪",11,"#8BD9B4");
        public bool Exiting;
        int currentPage;
        readonly int[] navigationPages = { 0, 4, 5, 1, 2, 3 };
        public SettingsWindow(AppHost host) {
            this.host = host; Title = "ApexPing · 桌面信号";
            Width = 1060; Height = 790; MinWidth = 960; MinHeight = 720;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Art.Brush("#10151D");
            FontFamily = new FontFamily("Microsoft YaHei UI");
            SourceInitialized+=delegate { int dark=1; Native.DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(this).Handle,20,ref dark,4); };
            Icon=new DrawingImage(new GeometryDrawing(Art.Brush("#FFB52B"),null,Geometry.Parse("M 16,0 L 28,16 16,32 4,16 Z M 16,7 L 10,16 16,25 22,16 Z")));
            var root = new Grid(); root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) }); root.ColumnDefinitions.Add(new ColumnDefinition()); Content = root;
            var sidebar = new Border { Background = Art.Brush("#171D26"), BorderBrush = Art.Brush("#2C3440"), BorderThickness = new Thickness(0,0,1,0) };
            root.Children.Add(sidebar);
            var rail = new DockPanel { Margin = new Thickness(20,28,20,20) }; sidebar.Child = rail;
            var bottom = new StackPanel(); DockPanel.SetDock(bottom,Dock.Bottom); rail.Children.Add(bottom);
            bottom.Children.Add(Text("WINDOWS EDITION",10,"#707B8A"));
            bottom.Children.Add(Text("v0.9.0  /  本机模式",11,"#A0A8B3",new Thickness(0,8,0,0)));
            var brand = new StackPanel(); DockPanel.SetDock(brand,Dock.Top); rail.Children.Add(brand);
            var mark = new StackPanel { Orientation = Orientation.Horizontal };
            mark.Children.Add(new IconView(Catalog.Enemy,28)); mark.Children.Add(Text("APEX",24,"#F1F0EC",new Thickness(8,0,0,0),true)); brand.Children.Add(mark);
            brand.Children.Add(Text("PING / 桌面信号",10,"#939CAA",new Thickness(4,8,0,34)));
            string[] labels = { "信号轮盘", "徽章投掷", "桌面宠物", "图片表情", "偏好设置", "使用说明" };
            for(int i=0;i<labels.Length;i++) {
                int n=navigationPages[i]; var b = Button(labels[i],delegate { Page(n); });
                b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0,0,0,9); b.Padding = new Thickness(14,12,14,12);
                navigation.Add(b); brand.Children.Add(b);
            }
            var main = new DockPanel { Margin = new Thickness(30,26,30,18) }; Grid.SetColumn(main,1); root.Children.Add(main);
            var top = new DockPanel { LastChildFill = true, Margin = new Thickness(0,0,0,22) }; DockPanel.SetDock(top,Dock.Top); main.Children.Add(top);
            var tray = Button("收起到托盘",delegate { Hide(); }); DockPanel.SetDock(tray,Dock.Right); top.Children.Add(tray);
            pause.Content = "暂停"; pause.Click += delegate { host.TogglePause(); }; pause.Margin = new Thickness(12,0,8,0); DockPanel.SetDock(pause,Dock.Right); top.Children.Add(pause);
            state.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(state);
            DockPanel.SetDock(status,Dock.Bottom); status.Margin = new Thickness(0,16,0,0); main.Children.Add(status); main.Children.Add(body);
            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (!Exiting) { e.Cancel = true; Hide(); } };
            Page(0);
            if (!string.IsNullOrEmpty(host.Store.Warning)) Status(host.Store.Warning);
            else if (!string.IsNullOrEmpty(host.VoicePacks.Warning)) Status(host.VoicePacks.Warning);
        }
        static TextBlock Text(string value, double size, string color, Thickness? margin = null, bool bold = false) {
            return new TextBlock { Text = value, FontSize = size, Foreground = Art.Brush(color), Margin = margin ?? new Thickness(0), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        }
        static Button Button(string label, Action action) { var b = new Button { Content = label }; b.Click += delegate { action(); }; return b; }
        static Border Card(UIElement child, Thickness? padding = null) {
            return new Border { Child = child, Background = Art.Brush("#1A212B"), BorderBrush = Art.Brush("#303946"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = padding ?? new Thickness(20) };
        }
        StackPanel Header(string eyebrow, string title, string description) {
            var p = new StackPanel(); p.Children.Add(Text(eyebrow,10,"#F17E73",new Thickness(0,0,0,8),true));
            p.Children.Add(Text(title,28,"#F2F0EB",new Thickness(0,0,0,9),true));
            p.Children.Add(Text(description,12,"#9BA5B3",new Thickness(0,0,0,22))); return p;
        }
        void Page(int n) {
            currentPage=n; body.Children.Clear();
            for (int i=0;i<navigation.Count;i++) { navigation[i].Background = Art.Brush(navigationPages[i]==n ? "#3D292C" : "#171D26"); navigation[i].BorderBrush = Art.Brush(navigationPages[i]==n ? "#99514E" : "#171D26"); }
            if(n==0) Home(); else if(n==1) Emotes(); else if(n==2) Preferences(); else if(n==4) Badges(); else if(n==5) PetPage(); else Help();
        }
        public void RefreshState() { pause.Content = host.Paused ? "恢复" : "暂停"; state.Text = host.Paused ? "●  已暂停 · 快捷键已释放" : "●  桌面信号已就绪"; state.Foreground = Art.Brush(host.Paused ? "#F6C66A" : "#8BD9B4"); }
        public void Status(string message) { status.Text = message; }
        internal void ShowPageForTest(int page) { Page(page); UpdateLayout(); }
        void Changed() { host.Save(); }
        void Preview(int i, bool emote) { host.Overlays.Preview(i,emote); Status("已预览 · " + (emote ? Catalog.EmoteNames[i] : Catalog.Pings[i].Name)); }
        void Home() {
            var p = Header("APEXPING / ARSENAL LAYOUT","熟悉的信号，来到桌面。","按 EA 官方轮盘参考图重绘 · 橙黄色战术信号 / 红色敌情信号");
            body.Children.Add(new ScrollViewer { Content = p });
            var hint = new DockPanel();
            var key = Text(Catalog.TriggerLabel(host.Settings.PingTrigger),13,"#FFB3A8",new Thickness(0,0,20,0),true); DockPanel.SetDock(key,Dock.Left); hint.Children.Add(key);
            hint.Children.Add(Text("单击标位置  /  双击报敌人  /  按住轮盘，松开发送",12,"#D5D9DF"));
            var banner = Card(hint,new Thickness(18,14,18,14)); banner.Margin = new Thickness(0,0,0,18); p.Children.Add(banner);
            var grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2,GridUnitType.Star) }); grid.ColumnDefinitions.Add(new ColumnDefinition()); p.Children.Add(grid);
            var previewPanel = new StackPanel(); previewPanel.Children.Add(Text("信号轮盘",13,"#E5E8ED",new Thickness(18,16,0,0),true));
            var wheel = new WheelPreview(); wheel.Pick += delegate(int i) { Preview(i,false); };
            var viewbox = new Viewbox { Child = wheel, Stretch = Stretch.Uniform, MaxHeight = 320 }; previewPanel.Children.Add(viewbox);
            previewPanel.Children.Add(Text("点击任意扇区，试听并预览",11,"#8B96A5",new Thickness(0,0,0,18))); ((TextBlock)previewPanel.Children[2]).TextAlignment = TextAlignment.Center;
            var previewCard = Card(previewPanel,new Thickness(0)); previewCard.Margin = new Thickness(0,0,18,0); grid.Children.Add(previewCard);
            var signals = new StackPanel(); Grid.SetColumn(signals,1); grid.Children.Add(signals);
            for(int i=0;i<8;i++) {
                int n=i; var kind=Catalog.Pings[i]; var row = new DockPanel(); var icon = new IconView(i,30) { Margin = new Thickness(0,0,10,0) }; DockPanel.SetDock(icon,Dock.Left); row.Children.Add(icon);
                var chevron = Text("↗",14,"#697687"); DockPanel.SetDock(chevron,Dock.Right); row.Children.Add(chevron);
                var text = new StackPanel(); text.Children.Add(Text(kind.Name,12,"#E4E8EE",null,true)); text.Children.Add(Text(kind.English,8,"#8390A2",new Thickness(0,3,0,0))); row.Children.Add(text);
                var b=Button("",delegate { Preview(n,false); }); b.Content=row; b.ToolTip=kind.Description; b.HorizontalContentAlignment=HorizontalAlignment.Stretch; b.Margin=new Thickness(0,0,0,i==7?0:5); b.Padding=new Thickness(12,5,12,5); signals.Children.Add(b);
            }
            var foot = new Grid { Margin = new Thickness(0,18,0,0) }; foot.ColumnDefinitions.Add(new ColumnDefinition()); foot.ColumnDefinitions.Add(new ColumnDefinition()); p.Children.Add(foot);
            var f1=Text("01  按 Esc 或右键取消\n      回到中心，松开也可取消",11,"#909CAB"); foot.Children.Add(f1);
            var f2=Text("02  "+host.PauseShortcutLabel+" 暂停 / 恢复\n      关闭窗口后仍在托盘运行",11,"#909CAB"); Grid.SetColumn(f2,1); foot.Children.Add(f2);
        }
        public void RefreshBadges() { if(currentPage==4) Page(4); }
        void Badges() {
            string trigger=host.Settings.BadgeTrigger=="Disabled" ? "快捷键已关闭，可使用下方预览" : "轻按 "+host.Settings.BadgeTrigger+" 丢出当前徽章；按住并移动选择，松开投掷。";
            var p=Header("DROP YOUR RANK.", "把段位，丢在桌面上。", trigger);
            body.Children.Add(new ScrollViewer { Content=p });
            var grid=new UniformGrid { Columns=3 }; p.Children.Add(grid);
            for(int i=0;i<Catalog.BadgeIds.Length;i++) {
                int n=i; bool selected=host.Settings.BadgeIndex==i;
                var slot=new StackPanel();
                slot.Children.Add(Text(Catalog.BadgeEnglish[i],10,Catalog.BadgeColors[i],new Thickness(0,0,0,12),true));
                slot.Children.Add(new BadgeView(i,142) { HorizontalAlignment=HorizontalAlignment.Center, Margin=new Thickness(0,8,0,14) });
                var name=Text(Catalog.BadgeNames[i]+"徽章",19,"#F2F0EB",new Thickness(0,0,0,6),true);
                name.TextAlignment=TextAlignment.Center; slot.Children.Add(name);
                var hint=Text(selected ? "当前轻按投掷" : "可在轮盘中选择",10,selected ? Catalog.BadgeColors[i] : "#8995A5",new Thickness(0,0,0,20));
                hint.TextAlignment=TextAlignment.Center; slot.Children.Add(hint);
                var select=Button(selected ? "已设为默认" : "设为默认",delegate { host.Settings.BadgeIndex=n; Changed(); Page(4); });
                select.Name="BadgeDefault"+i; select.IsEnabled=!selected; slot.Children.Add(select);
                var preview=Button("投掷预览",delegate { host.Overlays.PreviewBadge(n); Status("已投掷 · "+Catalog.BadgeNames[n]+"徽章"); });
                preview.Name="BadgePreview"+i; preview.Margin=new Thickness(0,8,0,0); slot.Children.Add(preview);
                var card=Card(slot,new Thickness(16)); card.Margin=new Thickness(0,0,i==2?0:12,18);
                if(selected) card.BorderBrush=Art.Brush(Catalog.BadgeColors[i]);
                grid.Children.Add(card);
            }
            var controls=new StackPanel();
            controls.Children.Add(Row("徽章快捷键",Choices(Catalog.BadgeTriggerNames,Array.IndexOf(Catalog.BadgeTriggers,host.Settings.BadgeTrigger),delegate(int n) {
                host.Settings.BadgeTrigger=Catalog.BadgeTriggers[n]; Changed(); Page(4);
            }),"如果 F2 与其他软件冲突，可以改用 F3 或关闭"));
            var duration=Choices(Catalog.BadgeDurationNames,Array.IndexOf(Catalog.BadgeDurations,host.Settings.BadgeDuration),delegate(int n) {
                host.Settings.BadgeDuration=Catalog.BadgeDurations[n]; Changed();
            });
            duration.Name="BadgeDurationSelector";
            controls.Children.Add(Row("徽章显示时间",duration,"单独设置菜鸟、大师和猎杀徽章的停留时间"));
            controls.Children.Add(Button("清除桌面徽章",delegate { host.Overlays.ClearBadges(); Status("桌面徽章已清除"); }));
            controls.Children.Add(Text("轮盘：上方菜鸟 / 右下大师 / 左下猎杀。选择后会记住该徽章，下一次轻按即可再次投掷。",11,"#A2AEBD",new Thickness(0,0,0,10)));
            controls.Children.Add(Text("移回中心后松开、Esc 或右键取消。永久显示的徽章可在此清除，暂停或退出也会清除。",11,"#A2AEBD"));
            Section(p,"投掷方式",controls);
            p.Children.Add(Text(BadgeArt.HasGameImages ? "使用本机游戏中的 S29 全息喷漆贴图，带桌面投掷与投影动画。" : "当前使用内置简化徽章图形。",10,"#738195"));
        }
        public void RefreshPet() { if(currentPage==5) Page(5); }
        void PetPage() {
            var p=Header("A LITTLE FRIEND. ALWAYS HERE.", "小水怪，来陪你了。", "摸摸头、挠挠肚子，或双击让它跳一下。3D 和四款 2D 都会回应你。");
            body.Children.Add(new ScrollViewer { Content=p });
            var grid=new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1.3,GridUnitType.Star) });
            var display=new StackPanel();
            display.Children.Add(new NessiePreview(host.Settings.PetSkinId,host.Settings.PetAppearance));
            var name=Text("NESSIE / 小水怪",16,"#C5E4C6",new Thickness(0,4,0,8),true); name.TextAlignment=TextAlignment.Center; display.Children.Add(name);
            bool modelMode=host.Settings.PetAppearance=="model3d";
            string appearanceLabel=modelMode ? (NessieMesh.Shared!=null ? "3D 小水怪 · 头颈、鳍脚与尾巴联动" : "未找到 3D 素材，暂用贴纸显示") : "2D 贴纸 · "+PetSkins.Names[PetSkins.IndexOf(host.Settings.PetSkinId)];
            var subtitle=Text(appearanceLabel,10,"#899B92",new Thickness(0,0,0,12)); subtitle.TextAlignment=TextAlignment.Center; display.Children.Add(subtitle);
            var clickTips=Text("在桌面上点击它\n头部 · 摸摸    身体 · 挠痒\n尾巴 · 摇尾巴    双击 · 跳一下",12,"#B6C4BD",new Thickness(0,8,0,8)); clickTips.TextAlignment=TextAlignment.Center; display.Children.Add(clickTips);
            var picture=Card(display,new Thickness(12)); picture.Margin=new Thickness(0,0,16,0); grid.Children.Add(picture);
            var controls=new StackPanel();
            var enabled=Toggle("显示桌面小水怪",host.Settings.PetEnabled,delegate(bool value) { host.Settings.PetEnabled=value; Changed(); Page(5); });
            enabled.Name="PetEnabledToggle"; controls.Children.Add(enabled);
            var appearance=Choices(PetAppearances.Names,PetAppearances.IndexOf(host.Settings.PetAppearance),delegate(int index) {
                host.Settings.PetAppearance=PetAppearances.Ids[index]; Changed(); Page(5); Status("已切换 · "+PetAppearances.Names[index]);
            });
            appearance.Name="PetAppearanceSelector";
            controls.Children.Add(Row("显示模式",appearance,"3D 与 2D 可随时切换，分别保留外观"));
            var roam=Toggle("让它在附近走走",host.Settings.PetRoam,delegate(bool value) { host.Settings.PetRoam=value; Changed(); });
            roam.Name="PetRoamToggle"; controls.Children.Add(roam);
            var follow=Toggle("慢慢跟随鼠标",host.Settings.PetFollowCursor,delegate(bool value) { host.Settings.PetFollowCursor=value; Changed(); });
            follow.Name="PetFollowCursorToggle"; follow.Margin=new Thickness(0,10,0,0); controls.Children.Add(follow);
            controls.Children.Add(Text("在当前屏幕内朝光标慢慢走，靠近后停下；拖动可换到另一块屏幕。",11,"#8F9F96",new Thickness(0,8,0,16)));
            var skinSelector=Choices(PetSkins.Names,PetSkins.IndexOf(host.Settings.PetSkinId),delegate(int index) {
                host.Settings.PetSkinId=PetSkins.Ids[index]; Changed(); Page(5); Status("已切换小水怪皮肤 · "+PetSkins.Names[index]);
            });
            skinSelector.Name="PetSkinSelector";
            skinSelector.IsEnabled=!modelMode;
            controls.Children.Add(Row("2D 贴纸皮肤",skinSelector,modelMode ? "切换到 2D 模式后可选择四款换装" : "经典绿、星星披风、音乐小丑、赤甲武士"));
            controls.Children.Add(Text("桌宠大小",12,"#DCE1E7",new Thickness(0,0,0,12)));
            controls.Children.Add(Slider(host.Settings.PetScale,.6,1.8," 倍",delegate(double value) { host.Settings.PetScale=value; Changed(); }));
            var actions=new WrapPanel { Margin=new Thickness(0,20,0,8) };
            var pat=Button("摸摸头",delegate { host.Pet.Pat(); Status("小水怪向你冒出了爱心"); }); pat.Name="PetPat"; pat.IsEnabled=host.Settings.PetEnabled; actions.Children.Add(pat);
            var feed=Button("喂小鱼",delegate { host.Pet.Feed(); Status("投喂成功 · 小水怪很开心"); }); feed.Name="PetFeed"; feed.IsEnabled=host.Settings.PetEnabled; feed.Margin=new Thickness(8,0,0,0); actions.Children.Add(feed);
            var wave=Button("招招手",delegate { host.Pet.Wave(); }); wave.Name="PetWave"; wave.IsEnabled=host.Settings.PetEnabled; wave.Margin=new Thickness(8,0,0,0); actions.Children.Add(wave);
            var dance=Button("跳个舞",delegate { host.Pet.Dance(); }); dance.Name="PetDance"; dance.IsEnabled=host.Settings.PetEnabled; dance.Margin=new Thickness(8,0,0,0); actions.Children.Add(dance);
            controls.Children.Add(actions);
            var jump=Button("跳一下",delegate { host.Pet.Jump(); }); jump.Name="PetJump"; jump.IsEnabled=host.Settings.PetEnabled; jump.Margin=new Thickness(0,0,0,8); controls.Children.Add(jump);
            controls.Children.Add(Button("召回到屏幕右下角",delegate { host.Settings.PetEnabled=true; host.Pet.ResetPosition(); Changed(); Page(5); Status("小水怪已回到当前屏幕"); }));
            var options=Card(controls); Grid.SetColumn(options,1); grid.Children.Add(options); p.Children.Add(grid);
            var fileReaction=new StackPanel();
            var fileToggle=Toggle("删除桌面文件时，让小水怪回应",host.Settings.PetFileReactions,delegate(bool value) { host.Settings.PetFileReactions=value; Changed(); });
            fileToggle.Name="PetFileReactionsToggle"; fileReaction.Children.Add(fileToggle);
            fileReaction.Children.Add(Text("桌面文件移入回收站后，小水怪会来到鼠标附近，表演吃纸片。批量删除会合并成一次动画。",11,"#A2AEBD",new Thickness(0,10,0,8)));
            fileReaction.Children.Add(Text("不会改动你的文件；Shift + Delete 永久删除暂不触发。",11,"#8F9F96",new Thickness(0,0,0,10)));
            var reactionPreview=Button("预览吃纸片",delegate { host.Pet.PreviewFileReaction(); });
            reactionPreview.Name="PetFileReactionPreview"; reactionPreview.IsEnabled=host.Settings.PetEnabled; fileReaction.Children.Add(reactionPreview);
            var reactionCard=Card(fileReaction); reactionCard.Margin=new Thickness(0,18,0,0); p.Children.Add(reactionCard);
            var tips=new StackPanel();
            tips.Children.Add(Text("单击头部会蹭蹭，戳身体会扭一扭，点尾巴会摇尾巴；快速双击任意部位会跳一下。单击会稍等一下，以便区分双击。",12,"#B6C4BD",new Thickness(0,0,0,12)));
            tips.Children.Add(Text("按住左键移动仍是拖动，松开后自动记住位置。右键菜单也能互动、喂鱼、切换走动或隐藏。",12,"#B6C4BD",new Thickness(0,0,0,12)));
            tips.Children.Add(Text("暂停 ApexPing 时会一起隐藏；全屏避让跟随偏好设置。收起设置窗口后仍会留在桌面，退出 ApexPing 才会一起关闭。",11,"#8F9F96"));
            var tipCard=Card(tips); tipCard.Margin=new Thickness(0,18,0,0); p.Children.Add(tipCard);
        }
        void Emotes() {
            var p=Header("A LITTLE MORE PERSONAL.","让表情，替你说话。","按住 " + Catalog.TriggerLabel(host.Settings.EmoteTrigger) + "，移动选择，松开发送。点击卡片上的按钮预览或更换图片。");
            body.Children.Add(new ScrollViewer { Content=p });
            var grid=new UniformGrid { Columns=4 }; p.Children.Add(grid);
            for(int i=0;i<8;i++) {
                int n=i; var slot = new StackPanel();
                slot.Children.Add(Text("0"+(i+1)+"  /  "+Catalog.EmoteNames[i],10,"#A2ACBA",new Thickness(0,0,0,14)));
                var image=host.Overlays.Images[i];
                if(image!=null) slot.Children.Add(new Image { Source=image,Width=58,Height=58,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,0,10) });
                else { var emoji=Text(Catalog.Emoji[i],36,Catalog.Pings[i].Color,new Thickness(0,0,0,10),true); emoji.Height=58; emoji.TextAlignment=TextAlignment.Center; slot.Children.Add(emoji); }
                var test=Button("预览",delegate { Preview(n,true); }); test.Margin=new Thickness(0,0,0,6); test.Padding=new Thickness(8,6,8,6); slot.Children.Add(test);
                var import=Button("更换图片",delegate { ImportImage(n); }); import.Padding=new Thickness(8,6,8,6); slot.Children.Add(import);
                var reset=Button("恢复默认",delegate { host.Settings.EmoteImages[n]=null; host.Overlays.ReloadImages(); Changed(); Page(1); }); reset.Margin=new Thickness(0,6,0,0); reset.Padding=new Thickness(8,6,8,6); slot.Children.Add(reset);
                var card=Card(slot,new Thickness(12)); card.Margin=new Thickness(0,0,9,12); grid.Children.Add(card);
            }
            p.Children.Add(Text("支持 PNG、JPG、BMP 和 GIF（静态首帧），单张不超过 10 MB。图片会复制到本机素材目录，原文件移动后仍可使用。",11,"#8F9AAA",new Thickness(0,6,0,0)));
        }
        void ImportImage(int index) {
            var dialog=new OpenFileDialog { Title="选择表情图片",Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
            if(dialog.ShowDialog(this)!=true) return;
            try {
                if(new FileInfo(dialog.FileName).Length>10*1024*1024) throw new IOException("图片不能超过 10 MB。");
                if(Art.LoadImage(dialog.FileName)==null) throw new IOException("无法读取这张图片，请选择 PNG、JPG、BMP 或 GIF。");
                host.Settings.EmoteImages[index]=host.Store.Import(dialog.FileName,"images"); host.Overlays.ReloadImages(); Changed(); Page(1); Status("表情图片已导入");
            } catch(Exception ex) { Error(ex); }
        }
        void Section(StackPanel parent, string title, UIElement child) {
            var p = new StackPanel(); p.Children.Add(Text(title,14,"#F0F0EF",new Thickness(0,0,0,16),true)); p.Children.Add(child);
            var card=Card(p); card.Margin=new Thickness(0,0,0,14); parent.Children.Add(card);
        }
        UIElement Row(string label, UIElement control, string description=null) {
            var grid=new Grid { Margin=new Thickness(0,0,0,12) }; grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
            var text=new StackPanel { VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,20,0) }; text.Children.Add(Text(label,12,"#DCE1E7"));
            if(description!=null) text.Children.Add(Text(description,10,"#8793A3",new Thickness(0,5,0,0)));
            grid.Children.Add(text); Grid.SetColumn(control,1); grid.Children.Add(control); return grid;
        }
        ComboBox Choices(string[] names,int selected,Action<int> changed) {
            var box=new ComboBox { ItemsSource=names,SelectedIndex=selected }; box.SelectionChanged+=delegate { if(box.SelectedIndex>=0) changed(box.SelectedIndex); }; return box;
        }
        UIElement Slider(double value,double min,double max,string suffix,Action<double> changed) {
            var row=new StackPanel { Orientation=Orientation.Horizontal }; var label=Text(value.ToString("0.0")+suffix,11,"#BBC5D1",new Thickness(12,0,0,0)); label.Width=50; label.VerticalAlignment=VerticalAlignment.Center;
            var slider=new Slider { Minimum=min,Maximum=max,Value=value,Width=210,SmallChange=.05,LargeChange=.1 };
            slider.ValueChanged+=delegate { label.Text=slider.Value.ToString("0.0")+suffix; changed(slider.Value); }; row.Children.Add(slider); row.Children.Add(label); return row;
        }
        CheckBox Toggle(string label,bool value,Action<bool> changed) {
            var box=new CheckBox { Content=label,IsChecked=value }; box.Click+=delegate { changed(box.IsChecked==true); }; return box;
        }
        void Preferences() {
            var p=Header("MAKE IT FEEL RIGHT.","按你的习惯来。","设置自动保存。快捷键在暂停状态下会原样交还给其他程序。"); body.Children.Add(new ScrollViewer { Content=p });
            SoundPreferences(p);
            var input=new StackPanel();
            input.Children.Add(Row("信号触发键",Choices(Catalog.PingTriggerNames,Array.IndexOf(Catalog.PingTriggers,host.Settings.PingTrigger),delegate(int n) { host.Settings.PingTrigger=Catalog.PingTriggers[n]; Changed(); }),"单独使用所选按键；组合键保留给系统"));
            input.Children.Add(Row("表情触发键",Choices(Catalog.EmoteTriggerNames,Array.IndexOf(Catalog.EmoteTriggers,host.Settings.EmoteTrigger),delegate(int n) { host.Settings.EmoteTrigger=Catalog.EmoteTriggers[n]; Changed(); })));
            input.Children.Add(Row("徽章触发键",Choices(Catalog.BadgeTriggerNames,Array.IndexOf(Catalog.BadgeTriggers,host.Settings.BadgeTrigger),delegate(int n) { host.Settings.BadgeTrigger=Catalog.BadgeTriggers[n]; Changed(); })));
            input.Children.Add(Text("暂停 / 恢复："+host.PauseShortcutLabel+"    ·    取消：Esc / 右键",11,"#A0ABB9")); Section(p,"输入与快捷键",input);
            var appearance=new StackPanel();
            appearance.Children.Add(Row("信号停留",Slider(host.Settings.Duration,.8,6," 秒",delegate(double v) { host.Settings.Duration=v; Changed(); })));
            appearance.Children.Add(Row("信号大小",Slider(host.Settings.Scale,.7,1.6," 倍",delegate(double v) { host.Settings.Scale=v; Changed(); })));
            appearance.Children.Add(Row("轮盘大小",Slider(host.Settings.WheelScale,.75,1.25," 倍",delegate(double v) { host.Settings.WheelScale=v; Changed(); })));
            appearance.Children.Add(Toggle("保留最后一个信号，直到发出下一个或暂停",host.Settings.KeepLast,delegate(bool v) { host.Settings.KeepLast=v; host.Overlays.Clear(); Changed(); })); Section(p,"显示与动画",appearance);
            var behavior=new StackPanel(); behavior.Children.Add(Toggle("在全屏程序中自动暂停",host.Settings.SkipFullscreen,delegate(bool v) { host.Settings.SkipFullscreen=v; Changed(); }));
            behavior.Children.Add(Toggle("登录 Windows 时启动并隐藏到托盘",host.AutostartEnabled,delegate(bool v) { try { host.SetAutostart(v); Status(v?"已启用登录启动":"已关闭登录启动"); } catch(Exception ex) { Error(ex); Page(2); } }));
            behavior.Children.Add(Text("多显示器自动跟随鼠标。共享整个屏幕时可展示信号；只共享单个窗口时通常不会显示。",11,"#8F9AAA",new Thickness(0,10,0,0))); Section(p,"桌面行为",behavior);
        }
        void SoundPreferences(StackPanel parent) {
            var sound=new StackPanel();
            var ids=new List<string> { VoicePackLibrary.Builtin, "" };
            var names=new List<string> { "内置提示音", "自定义音效" };
            foreach(var pack in host.VoicePacks.Packs) { ids.Add(pack.Id); names.Add(pack.ToString()); }
            string selected=host.Settings.VoicePackId ?? "";
            if(!ids.Contains(selected)) { ids.Add(selected); names.Add("当前语音包不可用"); }
            var roles=new ComboBox { Name="VoicePackSelector", ItemsSource=names, SelectedIndex=ids.IndexOf(selected), MinWidth=270, MaxDropDownHeight=320 };
            roles.SelectionChanged+=delegate {
                if(roles.SelectedIndex<0) return;
                try {
                    host.VoicePacks.Select(host.Settings,ids[roles.SelectedIndex]);
                    host.Audio.Stop(); Changed(); Status("已切换 · "+names[roles.SelectedIndex]);
                } catch(Exception ex) { Error(ex); Page(2); }
            };
            sound.Children.Add(Row("角色语音",roles,"切换全部 10 种信号，立即生效"));
            int chinese=host.VoicePacks.Packs.Count(pack=>pack.Language=="zh-CN");
            int english=host.VoicePacks.Packs.Count(pack=>pack.Language=="en-US");
            sound.Children.Add(Text("中文 "+chinese+" 套 · English "+english+" 套 · 每套含全部 10 种信号",11,"#A0ABB9",new Thickness(0,0,0,16)));
            if(host.VoicePacks.Warning!=null) sound.Children.Add(Text(host.VoicePacks.Warning,11,"#F6C66A",new Thickness(0,0,0,12)));
            if(selected!="" && selected!=VoicePackLibrary.Builtin && host.VoicePacks.Find(selected)==null)
                sound.Children.Add(Text("当前角色语音不可用，暂用内置提示音。请选择其他角色。",11,"#F6C66A",new Thickness(0,0,0,12)));
            sound.Children.Add(Row("音量",Slider(host.Settings.Volume*100,0,100," %",delegate(double v) { host.Settings.Volume=v/100; Changed(); })));
            sound.Children.Add(Toggle("静音",host.Settings.Muted,delegate(bool v) { host.Settings.Muted=v; if(v) host.Audio.Stop(); Changed(); }));
            var choices=new ComboBox { Name="VoiceSignalSelector",ItemsSource=Array.ConvertAll(Catalog.Pings,k=>k.Name),SelectedIndex=0,MinWidth=130,Margin=new Thickness(0,0,8,0) };
            var buttons=new WrapPanel { Margin=new Thickness(0,10,0,0) }; buttons.Children.Add(choices);
            buttons.Children.Add(Button("试听",delegate { host.Audio.Play(choices.SelectedIndex); Status(host.Audio.LastError ?? (host.Settings.Muted || host.Settings.Volume<=0 ? "请先取消静音并提高音量" : "试听 · "+Catalog.Pings[choices.SelectedIndex].Name)); }));
            var import=Button("导入 WAV",delegate { ImportSound(choices.SelectedIndex); }); import.Margin=new Thickness(8,0,0,0); buttons.Children.Add(import);
            var reset=Button("此项用提示音",delegate {
                try { host.VoicePacks.ReplaceCustomSound(host.Settings,host.Store,choices.SelectedIndex,null); host.Audio.Stop(); Changed(); Page(2); Status("已恢复此信号的内置提示音"); }
                catch(Exception ex) { Error(ex); }
            }); reset.Margin=new Thickness(8,0,0,0); buttons.Children.Add(reset);
            sound.Children.Add(buttons);
            sound.Children.Add(Text("单独导入或重置一个信号时，会切换为自定义音效，其余信号保留当前声音。",10,"#8793A3",new Thickness(0,12,0,0)));
            Section(parent,"声音与角色语音",sound);
        }
        void ImportSound(int index) {
            var dialog=new OpenFileDialog { Title="选择信号音效",Filter="WAV 音效|*.wav" }; if(dialog.ShowDialog(this)!=true) return;
            try { AudioService.ValidateWav(dialog.FileName); host.VoicePacks.ReplaceCustomSound(host.Settings,host.Store,index,dialog.FileName); host.Audio.Stop(); Changed(); Page(2); Status("已导入 · "+Catalog.Pings[index].Name+" 音效"); }
            catch(Exception ex) { Error(ex); }
        }
        void Help() {
            var p=Header("READY WHEN YOU ARE.","桌面，就是你的地图。","ApexPing 0.9.0 · Windows 10 / 11 · 本机离线工具"); body.Children.Add(new ScrollViewer { Content=p });
            var instructions=new StackPanel();
            string[] steps={"01   单击信号键标记位置，快速双击发送「发现敌人」。","02   按住信号键，移动到某个方向，松开发送。","03   返回中心松开、按 Esc 或点右键，取消本次信号。","04   按住表情键，移向一个方向，松开发送图片表情。","05   轻按徽章键投掷；按住并移动选择菜鸟、大师或猎杀。","06   点击小水怪的头、身体或尾巴互动；双击跳一下，拖动调整位置。","07   "+host.PauseShortcutLabel+" 暂停或恢复；托盘菜单也可以操作。"};
            foreach(var line in steps) instructions.Children.Add(Text(line,12,"#C9D0DA",new Thickness(0,0,0,16)));
            Section(p,"从第一个信号开始",instructions);
            var limits=new StackPanel();
            limits.Children.Add(Text("录屏与共享",13,"#E5E8EC",new Thickness(0,0,0,8),true)); limits.Children.Add(Text("选择整个显示器 / 显示器采集，才能一起捕获桌面信号。游戏采集、单窗口共享及部分录制软件的捕获方式可能不包含透明叠加层。",12,"#A2AEBD",new Thickness(0,0,0,18)));
            limits.Children.Add(Text("全屏与系统窗口",13,"#E5E8EC",new Thickness(0,0,0,8),true)); limits.Children.Add(Text("默认在全屏应用前台时暂停触发。独占全屏、锁屏、UAC 安全桌面及部分管理员窗口不保证可用。多屏边缘处轮盘会向内避让，方向仍按鼠标起点计算。",12,"#A2AEBD")); Section(p,"使用边界",limits);
            var about=new StackPanel(); about.Children.Add(Text("桌面交互创意参考 lolPing。轮盘布局与图标形状参考 EA 官方 Arsenal 更新图，使用矢量代码重绘；并非从游戏提取的原始贴图。内置提示音为合成音效；可在偏好设置切换本机中文角色语音包，也可导入自己的 WAV。",12,"#A2AEBD",new Thickness(0,0,0,12)));
            about.Children.Add(Text("无需账户，不联网，不收集遥测，不读取或修改游戏。图片和声音保存在本机。ApexPing 与 EA / Respawn Entertainment 无关联。",12,"#A2AEBD",new Thickness(0,0,0,12)));
            about.Children.Add(Text("设置位置："+host.Store.DirectoryPath,10,"#7D8B9F")); Section(p,"关于 ApexPing",about);
            p.Children.Add(Button("退出 ApexPing",delegate { host.Exit(); }));
        }
        void Error(Exception ex) { Status("操作未完成 · "+ex.Message); MessageBox.Show(this,ex.Message,"ApexPing",MessageBoxButton.OK,MessageBoxImage.Information); }
    }
}
