using System;
using System.Windows.Forms;
using System.Drawing;
internal static partial class SkirkTray {
    static void Test(object[][] plan) {
        // Interrupt at every edge and during the final 400 ms settling interval.
        for(int stop=0;stop<=plan.Length+1;stop++) {
            int held=0, count=0, ticks=0;
            try {
                int duration=Run(plan,plan.Length,(vk,down)=>{
                    if((down && held!=0)||(!down && held!=vk)) throw new Exception("Unpaired");
                    held=down?vk:0; count++;
                },ms=>{if(ticks++==stop) throw new OperationCanceledException();},vk=>{});
                if(stop!=plan.Length+1 || duration!=12660 || count!=plan.Length) throw new Exception("Plan mismatch");
            } catch(OperationCanceledException) {
                if(count!=stop+stop%2) throw new Exception("Failed stop "+stop);
            }
            if(held!=0) throw new Exception("Stuck input");
        }
        int probe=0;
        Run(plan,6,(vk,down)=>{probe++; if(vk!=(probe<=2?69:1)) throw new Exception("Probe");},ms=>{},vk=>{});
        if(probe!=6) throw new Exception("Probe length");

        var t=new Hold();
        if(t.Start(true,true)||t.Start(true,false)||!t.Start(true,true)||t.Start(true,true)||
           t.Start(true,false)||t.Start(false,true)||t.Start(true,true)||t.Start(true,false)||!t.Start(true,true))
            throw new Exception("press gate");
        for(int i=0;i<16;i++)
            if(Hold.Continue((i&1)!=0,(i&2)!=0,(i&4)!=0,(i&8)!=0)!=(i==7)) throw new Exception("stop gate");
        int events=0;
        for(int i=0;i<3;i++) Run(plan,plan.Length,(v,d)=>{
            if(events++%88==0 && (v!=69 || !d))throw new Exception("bad repeat");
        },ms=>{},v=>{});
        if(events!=264) throw new Exception("repeat");
        Console.WriteLine("PASS: 3 cycles; 89 interruptions; E restart; stop/press gates");
    }
    [STAThread] static int Main() {
        configPath=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"combo-test-"+Guid.NewGuid().ToString("N")+".txt");
        try {ReadKey();Check();return 0;}
        catch(Exception e){Console.WriteLine(e);return 1;}
        finally{System.IO.File.Delete(configPath);System.IO.File.Delete(configPath+".profile");System.IO.File.Delete(configPath+".routes");System.IO.File.Delete(configPath+".mavuika");}
    }
    static void Capture(Form form,string name) {
        using(var b=new Bitmap(form.Width,form.Height)){
            form.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));
            b.Save(name+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void Check() {
        Test(Load());
        TestProfiles();
        TestRouteBindings();
        TestMavuika();
        Application.EnableVisualStyles();
        using(var w=new Window(null,true)){
            w.StartPosition=FormStartPosition.Manual;
            w.Location=new Point(-30000,-30000);
            w.Opacity=0;
            w.ShowInTaskbar=false;
            w.Show();
            w.Refresh();
            Capture(w,"preview");
            using(var p=new Picker()) {
                p.StartPosition=FormStartPosition.Manual;
                p.Location=new Point(-30000,-30000);
                p.Opacity=0;
                p.Show();
                p.Pick(6);
                p.Refresh();
                Capture(p,"picker");
            }
            w.TestWindows();
            Capture(w,"bound");
            w.TestProfilesUI();
            if(!w.toggle.Checked) throw new Exception("startup");
            w.toggle.Checked=false;
            if(enabled)throw new Exception("pause");
            Capture(w,"paused");
            w.toggle.Checked=true;
            if(!enabled)throw new Exception("resume");
            w.Close();
            w.CheckTray();
            Console.WriteLine("PASS: start enabled, toggle, close to tray, restore, tray toggle and exit");
        }
    }
    static void TestProfiles() {
        int[] expectedE={6,6,7,7,7,7};
        for(int i=0;i<6;i++) {
            var p=Weisna[i];int qs=0,es=0;
            if(p.FramesPerSecond!=60 || p.RepeatIntervalMs!=18000 || p.DurationMs>=15000)
                throw new Exception("60 FPS/cooldown budget "+i);
            for(int edge=0;edge<p.Events.Length;edge++) {
                var row=p.Events[edge];
                if((string)row[0]!="kd")continue;
                if((string)row[1]=="q")qs++;
                if((string)row[1]=="e")es++;
                if((string)row[1]=="w")throw new Exception("Unexpected movement");
                bool adjustedTail=(i==2 || i==4) && edge==p.Events.Length-2;
                if((int)row[2]!=(adjustedTail?100:34))throw new Exception("Unexpected keyboard tap duration");
            }
            if(i==2 || i==4) {
                var release=p.Events[p.Events.Length-3];
                var finalE=p.Events[p.Events.Length-2];
                if((string)release[0]!="mu" || (string)release[1]!="left" || (int)release[2]!=100 ||
                   (string)finalE[0]!="kd" || (string)finalE[1]!="e" || p.DurationMs!=12089)
                    throw new Exception("No-Q charged attack to final E timing");
            }
            if(qs!=i%2 || es!=expectedE[i])throw new Exception("Weisna variant keys "+i);
            // Fake emit only. Test every cancellation boundary, including held clicks.
            for(int stop=0;stop<=p.EventCount+1;stop++) {
                int ticks=0,held=0,count=0;
                try {
                    int duration=Run(p.Events,p.EventCount,(vk,down)=>{
                        if((down && held!=0)||(!down && held!=vk))throw new Exception("Overlapping route");
                        held=down?vk:0;count++;
                    },ms=>{if(ticks++==stop)throw new OperationCanceledException();},vk=>{});
                    if(duration!=p.DurationMs || count!=p.EventCount)throw new Exception("Variant duration");
                } catch(OperationCanceledException){
                    if(count!=stop+stop%2)throw new Exception("Variant missed cancellation "+i+"/"+stop);
                }
                if(held!=0)throw new Exception("Variant stuck key "+i+"/"+stop);
            }
            int sent=0;
            for(int cycle=0;cycle<2;cycle++)Run(p.Events,p.EventCount,(vk,down)=>{
                if(sent++%p.EventCount==0 && (vk!=69 || !down))throw new Exception("Variant restart");
            },ms=>{},vk=>{});
            if(sent!=p.EventCount*2)throw new Exception("Variant repeat");
            int finalWait=0,cycleHeld=0;
            RunCycle(p,(vk,down)=>{cycleHeld=down?vk:0;},due=>{finalWait=due;},vk=>{});
            if(finalWait!=18000 || cycleHeld!=0)throw new Exception("Cooldown repeat timing");
            bool canceled=false;
            try {
                RunCycle(p,(vk,down)=>{cycleHeld=down?vk:0;},due=>{
                    if(due==18000)throw new OperationCanceledException();
                },vk=>{});
            } catch(OperationCanceledException){canceled=true;}
            if(!canceled || cycleHeld!=0)throw new Exception("Cooldown stop");
        }
        var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
        if(serializer.Serialize(Weisna[2].Events)!=serializer.Serialize(Weisna[4].Events))throw new Exception("C1/C2 no Q differs");
        if(serializer.Serialize(Weisna[3].Events)==serializer.Serialize(Weisna[5].Events))throw new Exception("C1/C2 Q timing lost");
        if(RouteKey(1,false)!=6 || RouteKey(1,true)!=5 || RoutePlan(3,true)!=Weisna[5])throw new Exception("Route");
        System.IO.File.WriteAllText(configPath+".profile","999");ReadSelection();
        if(selection!=0)throw new Exception("Invalid persisted profile");
        System.IO.File.Delete(configPath+".profile");
        Console.WriteLine("PASS: 6 variants at 60 Hz, Q/E counts, all interruption boundaries, cooldown/release, 2 repeats each, C1/C2 distinction, routing & persistence");
    }
    static void TestRouteBindings() {
        int originalTrigger=trigger,token=epoch;
        SaveRouteKey(false,119);SaveRouteKey(true,120);
        if(epoch==token || enabled || trigger!=originalTrigger)throw new Exception("Binding cancellation/state isolation");
        routeKeys=(5<<8)|6;ReadRouteKeys();
        for(int selected=1;selected<=3;selected++)
            if(RouteKey(selected,false)!=119 || RouteKey(selected,true)!=120)throw new Exception("Saved route bindings");
        string saved=System.IO.File.ReadAllText(configPath+".routes");
        foreach(int key in new[]{120,1,2,69,81,87,121}) {
            bool rejected=false;
            try{SaveRouteKey(false,key);}catch(ArgumentException){rejected=true;}
            if(!rejected || System.IO.File.ReadAllText(configPath+".routes")!=saved || RouteKey(1,false)!=119)
                throw new Exception("Invalid binding mutated storage");
        }
        using(var picker=new Picker(120)) {
            picker.Pick(120);if(picker.ok.Enabled)throw new Exception("Duplicate picker key");
            picker.Pick(6);if(!picker.ok.Enabled)throw new Exception("Valid picker key");
        }
        foreach(string invalid in new[]{"broken","6,6","6,121","1,5","6,5,4"}) {
            System.IO.File.WriteAllText(configPath+".routes",invalid);ReadRouteKeys();
            if(RouteKey(1,false)!=6 || RouteKey(1,true)!=5)throw new Exception("Invalid route config fallback");
        }
        System.IO.File.Delete(configPath+".routes");ReadRouteKeys();
        Console.WriteLine("PASS: independent Q/no-Q rebinding, persistence across all constellations, duplicate/reserved rejection, disabled state, corrupt config fallback");
    }
    static void TestMavuika() {
        if(!Allowed(83) || AllowedMavuika(83))throw new Exception("Existing S binding compatibility");
        using(var picker=new Picker(0,"Mavuika",true)) {
            picker.Pick(83);if(picker.candidate!=0)throw new Exception("Mavuika picker S rejection");
        }
        var p=Mavuika;
        if(!p.SingleCycle || !p.Overlapping || p.EventCount!=62 || p.DurationMs!=13264)throw new Exception("Mavuika source shape");
        int index=0,maxHeld=0,waitCount=0,sCount=0,rCount=0;var held=new System.Collections.Generic.HashSet<int>();
        RunCycle(p,(vk,down)=>{
            var row=p.Events[index++];
            if(vk!=Keys[(string)row[1]] || down!=((string)row[0]).EndsWith("d"))throw new Exception("Mavuika order");
            if(down){if(!held.Add(vk))throw new Exception("Duplicate down");}else if(!held.Remove(vk))throw new Exception("Unexpected up");
            maxHeld=Math.Max(maxHeld,held.Count);
            if(vk==83 && down)sCount++;if(vk==2 && down)rCount++;
            if(vk==69 || vk==81)throw new Exception("Unexpected E/Q");
        },due=>{waitCount++;},vk=>{});
        if(index!=62 || held.Count!=0 || maxHeld<2 || sCount!=6 || rCount!=12)throw new Exception("Mavuika overlap/counts");
        for(int stop=0;stop<waitCount;stop++) {
            int ticks=0;held.Clear();bool canceled=false;
            try {RunCycle(p,(vk,down)=>{
                if(down)held.Add(vk);else if(!held.Remove(vk))throw new Exception("Stop pairing");
            },due=>{if(ticks++==stop)throw new OperationCanceledException();},vk=>{});}
            catch(OperationCanceledException){canceled=true;}
            if(!canceled || held.Count!=0)throw new Exception("Mavuika cancellation "+stop);
        }
        // A key-send failure must attempt to release all keys, including concurrent LMB/S.
        held.Clear();bool failed=false;
        try {RunCycle(p,(vk,down)=>{
            if(down){held.Add(vk);if(vk==83)throw new Exception("fake send failure");}
            else held.Remove(vk);
        },due=>{},vk=>{});}catch(Exception){failed=true;}
        if(!failed || held.Count!=0)throw new Exception("Mavuika failure release");
        int skirkKey=trigger,routes=routeKeys;bool active=enabled;
        SaveMavuikaKey(119);mavuikaKey=6;ReadMavuikaKey();
        if(mavuikaKey!=119 || trigger!=skirkKey || routeKeys!=routes || enabled!=active)throw new Exception("Mavuika saved key isolation");
        foreach(int key in new[]{1,2,69,81,83,87,121}) {
            bool rejected=false;try{SaveMavuikaKey(key);}catch(ArgumentException){rejected=true;}
            if(!rejected || mavuikaKey!=119)throw new Exception("Mavuika reserved key");
        }
        SaveMavuikaKey(6);SaveSelection(4);ReadSelection();
        if(selection!=4 || RoutePlan(4,false)!=p || RouteKey(4,false)!=6)throw new Exception("Mavuika route persistence");
        SaveSelection(0);enabled=false;
        Console.WriteLine("PASS: Mavuika source order, 12 dashes, 6 S holds, simultaneous inputs, every cancellation, failed-send cleanup, single-cycle profile, independent saved binding");
    }
}
