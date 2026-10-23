using System;
using System.IO;
using System.Text;
using ApexPing;
class PetTests
{
    static int checks;
    static void Check(bool condition,string message) { checks++; if(!condition) throw new Exception(message); }
    static byte[] RecycleRecord(string path,DateTime deletedUtc,bool oldFormat=false) {
        byte[] name=Encoding.Unicode.GetBytes(path+'\0');
        byte[] bytes=new byte[oldFormat ? 544 : 28+name.Length];
        Buffer.BlockCopy(BitConverter.GetBytes(oldFormat ? 1L : 2L),0,bytes,0,8);
        Buffer.BlockCopy(BitConverter.GetBytes(123L),0,bytes,8,8);
        Buffer.BlockCopy(BitConverter.GetBytes(deletedUtc.ToFileTimeUtc()),0,bytes,16,8);
        if(!oldFormat) Buffer.BlockCopy(BitConverter.GetBytes(name.Length/2),0,bytes,24,4);
        Buffer.BlockCopy(name,0,bytes,oldFormat ? 24 : 28,name.Length);
        return bytes;
    }
    static void CheckFollowAndEat() {
        var behavior=new PetBehavior(123);
        behavior.Step(1,.04,true,false,false,true,300,400);
        Check(behavior.State=="walk" && Speed(behavior)>0 && Speed(behavior)<64,"following accelerates gently toward its slow maximum speed");
        Check(behavior.Velocity>0 && behavior.VerticalVelocity>0,"following travels toward cursor in both axes");
        for(int i=0;i<20;i++) behavior.Step(2+i*.04,.04,true,false,false,true,-1000,-1000);
        Check(behavior.Velocity<0 && behavior.VerticalVelocity<0,"following settles into the cursor's new direction");
        behavior.Step(3,.04,true,false,false,true,40,30);
        Check(behavior.State=="idle" && behavior.Velocity==0 && behavior.VerticalVelocity==0,"following stops outside cursor and overrides roaming");
        behavior.Step(4,.1,false,false,false,true,92,0);
        Check(behavior.Velocity*.1<=2.0001 && behavior.Velocity>0,"following avoids overshooting stop distance");
        behavior.Step(5,.04,false,true,false,true,500,500);
        Check(behavior.State=="drag" && behavior.Velocity==0 && behavior.VerticalVelocity==0,"drag suspends following");
        behavior.Step(6,.04,false,false,true,true,500,500);
        Check(behavior.State=="idle" && behavior.Velocity==0 && behavior.VerticalVelocity==0,"hover suspends following for interaction");
        behavior.Step(7,.04,false,false,false,false,500,500);
        Check(behavior.Velocity==0 && behavior.VerticalVelocity==0,"disabled follow does not move toward supplied cursor");
        behavior.Step(8,.04,false,false,false,true,500,500); behavior.StopMotion();
        Check(behavior.State=="idle" && behavior.Velocity==0 && behavior.VerticalVelocity==0,"blocked screen boundary stops walk pose");
        behavior.React(10,"yum","eat"); behavior.Step(10.01,.04,true,false,false,true,500,500);
        Check(behavior.State=="eat" && behavior.Velocity==0 && behavior.VerticalVelocity==0 && behavior.ReactionAge>=0,"eat reaction suspends following");
        behavior.Step(12.49,.04,true,false,false,true,500,500);
        Check(behavior.State=="eat" && Math.Abs(behavior.ReactionAge-2.49)<.001,"eat reaction lasts through 2.49 seconds");
        behavior.Step(12.5,.04,true,false,false,true,500,500);
        Check(behavior.State=="walk","eat reaction ends at 2.5 seconds and following resumes");
        behavior.React(20,"yum","eat"); behavior.Step(20.1,.04,false,true,false);
        Check(behavior.State=="drag","manual drag takes precedence over eating");
    }
    static void CheckWaveAndDance() {
        foreach(string state in new [] { "wave","dance","pat","tickle","tailwag","jump" }) {
            double duration=state=="wave" ? 3 : state=="dance" ? 4.5 : state=="jump" ? 1.6 : 2.5;
            var behavior=new PetBehavior(123);
            behavior.React(10,"hello",state);
            behavior.Step(10.1,.04,true,false,false,true,500,500);
            Check(behavior.State==state && behavior.Message=="hello" && Math.Abs(behavior.ReactionAge-.1)<.001,state+" starts with the requested state and fresh timer");
            Check(behavior.Velocity==0 && behavior.VerticalVelocity==0,state+" suspends both roaming and following");
            behavior.Step(10+duration-.01,.04,true,false,true,true,500,500);
            Check(behavior.State==state,state+" is not cancelled by hover and lasts until its duration");
            behavior.Step(10+duration,.04,true,false,false,true,500,500);
            Check(behavior.State=="walk" && behavior.Velocity>0 && behavior.VerticalVelocity>0,state+" ends on time and resumes following without toggling it");

            behavior.React(30,"again",state);
            behavior.Step(30.1,.04,true,true,false,true,500,500);
            Check(behavior.State=="drag" && behavior.Velocity==0 && behavior.VerticalVelocity==0,"drag takes precedence over "+state);
            behavior.Step(30.2,.04,true,false,false,true,500,500);
            Check(behavior.State==state && Math.Abs(behavior.ReactionAge-.2)<.001,state+" retains existing reaction timing after a short drag");
            behavior.Step(30+duration+.1,.04,true,true,false,true,500,500);
            behavior.Step(30+duration+.2,.04,true,false,false,true,500,500);
            Check(behavior.State=="walk",state+" cannot restart after expiring during a drag");

            behavior.React(50,"quiet",state);
            behavior.Step(50+duration,.04,false,false,false);
            Check(behavior.State=="idle" && behavior.Velocity==0 && behavior.VerticalVelocity==0,state+" does not enable disabled movement");
            behavior.Step(61,.04,true,false,false);
            Check(behavior.State=="walk" && Math.Abs(behavior.Velocity)>0 && Math.Abs(behavior.Velocity)<24,state+" allows roaming to accelerate again on its next scheduled walk");
        }

        var replacement=new PetBehavior(123);
        replacement.React(1,"dance","dance"); replacement.Step(1.2,.04,true,false,false);
        replacement.React(2,"wave","wave"); replacement.Step(2.1,.04,true,false,false);
        Check(replacement.State=="wave" && Math.Abs(replacement.ReactionAge-.1)<.001,"a new reaction replaces an active dance and resets its timer");
        replacement.React(3,"food","eat"); replacement.Step(5.49,.04,true,false,false,true,500,500);
        Check(replacement.State=="eat","eating after a longer animation keeps the original 2.5-second duration");
        replacement.Step(5.5,.04,true,false,false,true,500,500);
        Check(replacement.State=="walk","eating ends at 2.5 seconds after replacing a longer animation");
        replacement.React(10,"fallback","unknown"); replacement.Step(10.1,.04,false,false,false);
        Check(replacement.State=="happy","unsupported reaction states retain the happy fallback");
        replacement.Step(12.5,.04,false,false,false);
        Check(replacement.State=="idle","happy fallback keeps its original 2.5-second duration");
    }
    static double Speed(PetBehavior behavior) { return Math.Sqrt(behavior.Velocity*behavior.Velocity+behavior.VerticalVelocity*behavior.VerticalVelocity); }
    static void CheckSmoothMotion() {
        const double dt=.04;
        var start=new PetBehavior(123);
        double lastX=0,lastY=0,previousSpeed=0;
        bool monotonic=true,bounded=true;
        for(int i=0;i<25;i++) {
            start.Step(i*dt,dt,false,false,false,true,300,400);
            double speed=Speed(start),dx=start.Velocity-lastX,dy=start.VerticalVelocity-lastY;
            monotonic&=speed>=previousSpeed-.000001;
            bounded&=Math.Sqrt(dx*dx+dy*dy)<=180*dt+.000001 && speed<=64.000001;
            lastX=start.Velocity; lastY=start.VerticalVelocity; previousSpeed=speed;
        }
        Check(monotonic && bounded,"diagonal follow gains speed monotonically with bounded vector acceleration");
        Check(Math.Abs(Speed(start)-64)<.000001,"far follow reaches its 64 DIP/s cruise speed");
        Check(Math.Abs(start.Velocity/Speed(start)-.6)<.000001 && Math.Abs(start.VerticalVelocity/Speed(start)-.8)<.000001,"diagonal acceleration preserves the intended direction");

        var reversal=new PetBehavior(123);
        for(int i=0;i<25;i++) reversal.Step(i*dt,dt,false,false,false,true,1000,0);
        double before=reversal.Velocity;
        reversal.Step(1,dt,false,false,false,true,-1000,0);
        Check(reversal.Velocity>0 && reversal.Velocity<before,"cursor reversal first slows the previous direction without teleporting velocity");
        bounded=true; bool passedNearZero=false;
        lastX=reversal.Velocity;
        for(int i=1;i<=25;i++) {
            reversal.Step(1+i*dt,dt,false,false,false,true,-1000,0);
            bounded&=Math.Abs(reversal.Velocity-lastX)<=180*dt+.000001 && Speed(reversal)<=64.000001;
            passedNearZero|=Math.Abs(reversal.Velocity)<=180*dt;
            lastX=reversal.Velocity;
        }
        Check(bounded && passedNearZero && Math.Abs(reversal.Velocity+64)<.000001,"reversal passes through rest and reaches the opposite cruise speed smoothly");

        var arrival=new PetBehavior(123);
        double x=-400,y=0,peakSpeed=0; bool outside=true,braked=false;
        for(int i=0;i<400;i++) {
            double distance=Math.Sqrt(x*x+y*y);
            arrival.Step(i*dt,dt,false,false,false,true,-x,-y);
            double speed=Speed(arrival);
            peakSpeed=Math.Max(peakSpeed,speed);
            if(distance<110 && speed>0 && speed<peakSpeed-1) braked=true;
            x+=arrival.Velocity*dt; y+=arrival.VerticalVelocity*dt;
            outside&=Math.Sqrt(x*x+y*y)>=90-.000001;
        }
        Check(outside && braked && peakSpeed==64,"following brakes before the cursor boundary and never crosses it");
        Check(arrival.State=="idle" && Speed(arrival)==0 && Math.Abs(x)>=90 && Math.Abs(x)<=91.000001,"arrival settles outside the cursor without endlessly creeping");
        arrival.Step(17,dt,false,false,false,true,1000,0);
        Check(Speed(arrival)>0 && Speed(arrival)<64,"moving the cursor away restarts softly after arrival");
        arrival.Step(17.04,dt,false,false,false,true,0,0);
        Check(arrival.State=="idle" && Speed(arrival)==0,"cursor jumping inside the exclusion radius stops immediately");

        var diagonal=new PetBehavior(123); x=-240; y=-320; outside=true;
        for(int i=0;i<400;i++) {
            diagonal.Step(i*dt,dt,false,false,false,true,-x,-y);
            x+=diagonal.Velocity*dt; y+=diagonal.VerticalVelocity*dt;
            outside&=Math.Sqrt(x*x+y*y)>=90-.000001 && Speed(diagonal)<=64.000001;
        }
        Check(outside && diagonal.State=="idle" && Speed(diagonal)==0,"diagonal arrival respects the same circular boundary and speed limit");

        foreach(string stop in new [] { "drag","hover","reaction","disabled","boundary" }) {
            var cancel=new PetBehavior(123);
            for(int i=0;i<25;i++) cancel.Step(i*dt,dt,false,false,false,true,1000,0);
            if(stop=="reaction") cancel.React(1,"hello","pat");
            else if(stop=="boundary") cancel.StopMotion();
            else cancel.Step(1,dt,false,stop=="drag",stop=="hover",stop!="disabled",1000,0);
            Check(Speed(cancel)==0,stop+" stops physical movement immediately even while cruising");
            cancel.Step(4,dt,false,false,false,true,1000,0);
            Check(Speed(cancel)>0 && Speed(cancel)<64,stop+" resumes with a soft start instead of old momentum");
        }

        var roam=new PetBehavior(123); double maxRoam=0; bool startsSoft=false,endsSoft=false;
        previousSpeed=0; bounded=true;
        for(int i=0;i<500;i++) {
            roam.Step(i*dt,dt,true,false,false);
            double speed=Speed(roam);
            if(previousSpeed==0 && speed>0) startsSoft|=speed<24;
            if(previousSpeed==24 && speed>0 && speed<24) endsSoft=true;
            bounded&=speed<=24.000001 && Math.Abs(speed-previousSpeed)<=100*dt+.000001;
            maxRoam=Math.Max(maxRoam,speed); previousSpeed=speed;
        }
        Check(startsSoft && endsSoft && bounded && maxRoam==24,"scheduled stroll accelerates, cruises at 24 DIP/s, and brakes before stopping");
        Check(roam.State=="idle" && Speed(roam)==0,"scheduled stroll finishes at rest");

        var edge=new PetBehavior(123);
        for(int i=0;i<10;i++) edge.Step(10+i*dt,dt,true,false,false);
        before=edge.Velocity; edge.Turn();
        Check(edge.Velocity==before,"screen-edge turn keeps velocity continuous at the moment of contact");
        bounded=true; lastX=before;
        for(int i=0;i<20;i++) {
            edge.Step(10.4+i*dt,dt,true,false,false);
            bounded&=Math.Abs(edge.Velocity-lastX)<=100*dt+.000001 && Speed(edge)<=24.000001;
            if(edge.Velocity*before>0) edge.Turn();
            lastX=edge.Velocity;
        }
        Check(bounded && edge.Velocity*before<0,"repeated edge contact keeps steering inward until the soft reversal completes");

        var fast=new PetBehavior(123); var slow=new PetBehavior(123);
        for(int i=0;i<12;i++) fast.Step(i*.02,.02,false,false,false,true,300,400);
        for(int i=0;i<6;i++) slow.Step(i*.04,.04,false,false,false,true,300,400);
        Check(Math.Abs(fast.Velocity-slow.Velocity)<.000001 && Math.Abs(fast.VerticalVelocity-slow.VerticalVelocity)<.000001,"acceleration depends on elapsed time instead of frame count");
    }
    static void CheckRecycleSignals() {
        string desktop=@"C:\Synthetic\Desktop", item=desktop+@"\笔记.txt", other=desktop+@"\second.txt";
        var now=new DateTime(2026,10,22,10,0,0,DateTimeKind.Utc);
        string path; DateTime deleted;
        byte[] record=RecycleRecord(item,now);
        Check(RecycledDesktopItem.TryParse(record,out path,out deleted) && path==item && deleted==now,"Windows 10/11 recycle metadata parses Unicode original path and UTC time");
        Check(RecycledDesktopItem.TryParse(RecycleRecord(item,now,true),out path,out deleted) && path==item,"legacy recycle metadata parses padded UTF16 path");
        Check(!RecycledDesktopItem.TryParse(new byte[12],out path,out deleted),"incomplete metadata is rejected");
        byte[] unknown=(byte[])record.Clone(); unknown[0]=3;
        Check(!RecycledDesktopItem.TryParse(unknown,out path,out deleted),"unknown recycle format is rejected");
        byte[] truncated=new byte[record.Length-2]; Buffer.BlockCopy(record,0,truncated,0,truncated.Length);
        Check(!RecycledDesktopItem.TryParse(truncated,out path,out deleted),"truncated path is rejected until writer completes");
        byte[] overflow=(byte[])record.Clone(); Buffer.BlockCopy(BitConverter.GetBytes(int.MaxValue),0,overflow,24,4);
        Check(!RecycledDesktopItem.TryParse(overflow,out path,out deleted),"oversized path declaration is rejected");
        byte[] badTime=(byte[])record.Clone(); Buffer.BlockCopy(BitConverter.GetBytes(long.MaxValue),0,badTime,16,8);
        Check(!RecycledDesktopItem.TryParse(badTime,out path,out deleted),"invalid deletion timestamp is rejected");
        Check(!RecycledDesktopItem.TryParse(RecycleRecord(@"\\server\share\note.txt",now),out path,out deleted),"unsupported network recycle paths are ignored");
        Check(RecycledDesktopItem.IsDirectDesktopItem(item.ToUpperInvariant(),new [] {desktop}),"desktop path matching is case insensitive");
        Check(!RecycledDesktopItem.IsDirectDesktopItem(desktop+@"\folder\inside.txt",new [] {desktop}),"nested desktop folder files are excluded");
        Check(!RecycledDesktopItem.IsDirectDesktopItem(@"C:\",new [] {desktop}),"drive root is safely excluded");
        var match=new DesktopRecycleMatch(new [] {desktop});
        match.RecordDesktopDeletion(item,now);
        Check(!match.Consume(now),"a disappearance alone never interprets move or permanent delete as recycling");
        match.RecordRecycle(other,now,now);
        Check(!match.Consume(now),"a different recycle entry cannot corroborate desktop disappearance");
        match.RecordRecycle(item,now,now);
        Check(match.Consume(now) && !match.Consume(now),"matching desktop and recycle signals emit exactly once");
        match.RecordDesktopDeletion(other,now.AddSeconds(1));
        Check(!match.Consume(now.AddSeconds(1)),"batch recycling is throttled");
        Check(!match.Consume(now.AddSeconds(4)),"throttled records are consumed instead of replayed later");
        var reverse=new DesktopRecycleMatch(new [] {desktop});
        reverse.RecordRecycle(item,now,now); Check(!reverse.Consume(now),"recycle signal alone never reacts");
        reverse.RecordDesktopDeletion(item,now.AddMilliseconds(100));
        Check(reverse.Consume(now.AddMilliseconds(200)),"either event ordering can confirm recycle");
        reverse.RecordRecycle(item,now.AddMinutes(-1),now.AddSeconds(10)); reverse.RecordDesktopDeletion(item,now.AddSeconds(10));
        Check(!reverse.Consume(now.AddSeconds(10)),"historical recycle records do not trigger");
        reverse.RecordRecycle(item,now.AddSeconds(20),now.AddSeconds(20));
        Check(!reverse.Consume(now.AddSeconds(20)),"expired desktop disappearance cannot match later deletion of reused name");
        reverse.RecordDesktopDeletion(item,now.AddSeconds(20)); reverse.Clear();
        Check(!reverse.Consume(now.AddSeconds(20)),"watcher overflow clears incomplete correlation state");
        reverse.RecordRecycle(@"C:\Elsewhere\note.txt",now,now); reverse.RecordDesktopDeletion(@"C:\Elsewhere\note.txt",now);
        Check(!reverse.Consume(now),"files outside desktop never trigger");
    }
    static int Main(string[] args) {
        try {
            CheckFollowAndEat(); CheckWaveAndDance(); CheckSmoothMotion(); CheckRecycleSignals();
            var first=PetLayout.Place(0,0,false,0,0,1920,1040,1,1);
            Check(first.Left>=0 && first.Top>=0 && first.Left+first.Width<=1920 && first.Top+first.Height<=1040,"default pet stays in work area");
            var left=PetLayout.Place(-1900,-100,true,-1920,0,1920,1040,1,1);
            Check(left.Left==-1920 && left.Top==0,"negative monitor clamps top-left");
            var high=PetLayout.Place(9999,9999,true,1920,-400,2560,1400,1.8,1.5);
            Check(high.Width==648 && high.Height==675,"size accounts for monitor DPI");
            Check(high.Left+high.Width==4480 && high.Top+high.Height==1000,"high DPI bounds avoid taskbar");
            var small=PetLayout.Place(200,200,true,0,0,180,140,1.8,2);
            Check(small.Left==0 && small.Top==0 && small.Width==180 && small.Height==140,"tiny display remains recoverable");
            var anchor=PetLayout.Place(500,800,true,0,0,1920,1040,.8,1);
            var resized=PetLayout.Place(anchor.X,anchor.Y,true,0,0,1920,1040,1.4,1);
            Check(anchor.X==resized.X && anchor.Y==resized.Y,"resize keeps bottom anchor");
            var behavior=new PetBehavior(123);
            behavior.Step(0,.04,true,false,false); Check(behavior.State=="idle" && behavior.Velocity==0,"starts idle");
            behavior.Step(11,.04,true,false,false); Check(behavior.State=="walk" && Math.Abs(behavior.Velocity)>0 && Math.Abs(behavior.Velocity)<24,"idle turns into a gently accelerating walk");
            double before=behavior.Velocity; behavior.Turn(); Check(behavior.Velocity==before,"screen boundary schedules a smooth turn");
            behavior.Step(12,.04,true,true,false); Check(behavior.State=="drag" && behavior.Velocity==0,"drag stops autonomous movement");
            behavior.Step(12.1,.04,true,false,true); Check(behavior.State=="idle" && behavior.Velocity==0,"hover makes pet easy to pick up");
            behavior.React(15,"fish");
            behavior.Step(15.2,.04,true,false,false); Check(behavior.State=="happy" && behavior.Message=="fish" && Math.Abs(behavior.ReactionAge-.2)<.001,"feeding reaction");
            behavior.Step(19,.04,true,false,false); Check(behavior.State=="idle","reaction finishes");
            behavior.Step(50,.04,false,false,false); Check(behavior.State=="sleep" && behavior.Velocity==0,"stationary idle sleeps");
            behavior.React(51,"hello"); behavior.Step(51.1,.04,false,false,false); Check(behavior.State=="happy","click wakes sleeping pet");
            foreach(double time in new [] { 60.0,75,110,150 }) {
                behavior.Step(time,.1,false,false,false);
                Check(behavior.Velocity==0,"roaming toggle prevents movement after idle "+time);
            }
            var settings=new Settings { PetScale=99,PetX=double.NaN,PetY=double.PositiveInfinity,PetHasPosition=true,PetSkinId="missing" };
            settings.Normalize(); Check(settings.PetScale==1.8 && !settings.PetHasPosition && settings.PetX==0 && settings.PetY==0 && settings.PetSkinId=="classic","invalid saved pet state recovers");
            string folder=Path.Combine(Path.GetFullPath(args[0]),Guid.NewGuid().ToString("N"));
            var store=new SettingsStore(folder);
            File.WriteAllText(store.FilePath,"{\"Volume\":0.0834,\"VoicePackId\":\"madmaggie\",\"BadgeIndex\":2}");
            settings=store.Load();
            Check(settings.PetEnabled && settings.PetRoam && !settings.PetFollowCursor && !settings.PetFileReactions && settings.PetScale==1 && !settings.PetHasPosition && settings.PetSkinId=="classic","old settings gain safe pet defaults with new interactions disabled");
            Check(settings.Volume==.0834 && settings.VoicePackId=="madmaggie" && settings.BadgeIndex==2,"old sound and badge settings preserved");
            settings.PetEnabled=false; settings.PetRoam=false; settings.PetFollowCursor=true; settings.PetFileReactions=true; settings.PetScale=.8; settings.PetHasPosition=true; settings.PetX=-700; settings.PetY=900; settings.PetSkinId="starcape"; store.Save(settings);
            var saved=store.Load();
            Check(!saved.PetEnabled && !saved.PetRoam && saved.PetScale==.8 && saved.PetHasPosition && saved.PetX==-700 && saved.PetY==900 && saved.PetSkinId=="starcape","costume skin, pet settings and negative coordinates round trip");
            Check(saved.PetFollowCursor && saved.PetFileReactions,"follow and desktop reaction settings round trip");
            Console.WriteLine("PASS: "+checks+" pet checks (placement, DPI, follow, reactions, recycle correlation, persistence, migration)"); return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
