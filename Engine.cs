using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;

internal static partial class SkirkTray {
    sealed class ComboProfile {
        public string Character, Name, Artwork, Resource;
        public Rectangle Crop;
        public int FramesPerSecond, DurationMs, EventCount, RepeatIntervalMs;
        public object[][] Events;
        public bool Overlapping, SingleCycle;
    }
    static readonly ComboProfile Skirk=new ComboProfile {
        Character="丝柯克", Name="双丝头", Artwork="skirk.png", Resource="plan.json",
        Crop=new Rectangle(519,126,664,204), FramesPerSecond=60, DurationMs=12660, EventCount=88
    };
    static readonly ComboProfile[] Weisna=new ComboProfile[6];
    static ComboProfile Mavuika;
    static volatile int mavuikaKey=6;
    // 0 = Skirk; 1..3 = Weisna C0..C2; 4 = Mavuika. One value makes selection atomic.
    static volatile int selection;
    static volatile int routeKeys=(5<<8)|6;
    static ComboProfile Current {get{return RoutePlan(selection,false);}}
    static bool Ready {get{return selection!=0 || trigger!=0;}}
    static int RouteKey(int selected,bool q) {int keys=routeKeys;return selected==4?mavuikaKey:selected==0?trigger:q?(keys>>8)&255:keys&255;}
    static ComboProfile RoutePlan(int selected,bool q) {return selected==4?Mavuika:selected==0?Skirk:Weisna[(selected-1)*2+(q?1:0)];}
    [StructLayout(LayoutKind.Explicit, Size=40)]
    struct Input {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort vk;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint keyFlags;
        [FieldOffset(20)] public uint mouseFlags;
    }
    [DllImport("user32.dll", SetLastError=true)] static extern uint SendInput(uint count, Input[] input, int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
    static readonly Dictionary<string,int> Keys = new Dictionary<string,int> {
        {"left",1},{"right",2},{"e",69},{"q",81},{"w",87},{"s",83}
    };
    static bool Down(int vk) { return GetAsyncKeyState(vk)<0; }
    static object[][] Load() {
        using(var f=new StreamReader(typeof(SkirkTray).Assembly.GetManifestResourceStream(Skirk.Resource))) {
            var json=new JavaScriptSerializer();
            object[][] rows=json.ConvertToType<object[][]>(((Dictionary<string,object>)json.DeserializeObject(f.ReadToEnd()))["events"]);
            Validate(rows,Skirk.EventCount,Skirk.DurationMs);
            Skirk.Events=rows;
            using(var extra=new StreamReader(typeof(SkirkTray).Assembly.GetManifestResourceStream("weisna.json"))) {
                var variants=(object[])json.DeserializeObject(extra.ReadToEnd());
                if(variants.Length!=6)throw new Exception("Invalid variants");
                for(int n=0;n<variants.Length;n++) {
                    var v=(Dictionary<string,object>)variants[n];
                    if((int)v["constellation"]!=n/2 || (bool)v["q"]!=(n%2==1)) throw new Exception("Invalid variant order");
                    var events=json.ConvertToType<object[][]>(v["events"]);
                    int duration=(int)v["durationMs"];
                    Validate(events,events.Length,duration);
                    Weisna[n]=new ComboProfile {Character="薇斯纳",Name=n/2+" 命 · "+(n%2==0?"无 Q":"有 Q"),
                        Artwork="weisna.png",Crop=new Rectangle(240,75,1460,450),
                        FramesPerSecond=(int)v["targetFps"],DurationMs=duration,EventCount=events.Length,Events=events,
                        RepeatIntervalMs=(int)v["repeatIntervalMs"]};
                    if(Weisna[n].FramesPerSecond!=60 || Weisna[n].RepeatIntervalMs<duration)
                        throw new Exception("Invalid 60 FPS plan");
                }
            }
            LoadMavuika(json);
            return rows;
        }
    }
    static void Validate(object[][] rows,int count,int expectedDuration) {
            int duration=0;
            if(rows.Length!=count || rows.Length==0 || rows.Length%2!=0 || IntPtr.Size!=8) throw new Exception("Invalid plan or platform");
            for(int i=0;i<rows.Length;i++) {
                if(rows[i].Length!=3 || !(rows[i][1] is string) || !Keys.ContainsKey((string)rows[i][1])) throw new Exception("Invalid key");
                string key=(string)rows[i][1];
                int ms=(int)rows[i][2];
                if((string)rows[i][0]!=(Keys[key]<3?"m":"k")+(i%2==0?"d":"u") ||
                   (i%2!=0 && key!=(string)rows[i-1][1]) || ms<0 || ms>10000)
                    throw new Exception("Invalid event "+i);
                duration+=ms;
            }
            if(duration!=expectedDuration) throw new Exception("Invalid duration");
    }
    static void Emit(int vk,bool down) {
        Input input=new Input();
        if(vk<3) input.mouseFlags=(uint)((vk==1?2:8)*(down?1:2));
        else {
            input.type=1; input.vk=(ushort)vk;
            input.scan=(ushort)(vk==69?0x12:vk==81?0x10:vk==83?0x1F:0x11);
            input.keyFlags=down?0u:2u;
        }
        for(int attempt=0;;attempt++) {
            if(SendInput(1,new[]{input},40)==1) return;
            int err=Marshal.GetLastWin32Error();
            if(down || attempt>=2) throw new Exception("SendInput failed vk="+vk+" down="+down+" error="+err);
            Thread.Sleep(2);
        }
    }
    static int Run(object[][] plan,int limit,Action<int,bool> emit,Action<int> wait,Action<int> before,Stopwatch timer=null) {
        int due=0;
        for(int i=0;i<limit;i+=2) {
            int vk=Keys[(string)plan[i][1]];
            wait(due);
            before(vk);
            emit(vk,true);
            try {
                due+=(int)plan[i][2];
                int minRelease=timer==null?due:checked((int)timer.ElapsedMilliseconds+(int)plan[i][2]);
                wait(Math.Max(due,minRelease));
            } finally { emit(vk,false); }
            due+=(int)plan[i+1][2];
        }
        if(limit==plan.Length) wait(due);
        return due;
    }
    static void RunCycle(ComboProfile profile,Action<int,bool> emit,Action<int> wait,Action<int> before,Stopwatch timer=null) {
        int duration=profile.Overlapping?RunOverlapping(profile.Events,emit,wait,before,timer):Run(profile.Events,profile.EventCount,emit,wait,before,timer);
        if(profile.RepeatIntervalMs>duration) {
            note="本轮完成，等待技能冷却 · 松开即停";
            wait(profile.RepeatIntervalMs);
        }
    }

    const int Panic=121;
    static volatile bool quit, enabled, playing, binding;
    static volatile int trigger;
    static volatile string last="", note="等待切回原神";
    static int epoch;
    static void Enable(bool on) {
        enabled=on && Ready; Interlocked.Increment(ref epoch);
        note=on?"等待切回原神":"已关闭连招";
    }
    static bool Game(IntPtr window) {
        int pid;
        if(window==IntPtr.Zero || GetWindowThreadProcessId(window,out pid)==0) return false;
        try {
            using(var p=Process.GetProcessById(pid)) {
                string name=p.ProcessName;
                return String.Equals(name,"YuanShen",StringComparison.OrdinalIgnoreCase) ||
                       String.Equals(name,"GenshinImpact",StringComparison.OrdinalIgnoreCase);
            }
        } catch(Exception) { return false; }
    }
    sealed class Hold {
        bool ready;
        public bool Start(bool allowed,bool down) {
            if(!down) { ready=true; return false; }
            bool fire=ready && allowed;
            ready=false;
            return fire;
        }
        public static bool Continue(bool active,bool focus,bool pressed,bool panic) {
            return active && focus && pressed && !panic;
        }
    }
    static void Play(ComboProfile profile, IntPtr window,int token,int hotkey,int otherKey) {
        bool fine=timeBeginPeriod(1)==0;
        playing=true;
        try {
            Action check=()=>{
                bool panic=Down(Panic);
                if(panic) Enable(false);
                if(!Hold.Continue(!quit && enabled && !binding && token==Volatile.Read(ref epoch),
                   GetForegroundWindow()==window,Down(hotkey) && (otherKey==0 || !Down(otherKey)),panic))
                    throw new OperationCanceledException();
            };
            do {
                check();
                note="正在执行"+profile.Character+"连招 · 松开即停";
                var timer=Stopwatch.StartNew();
                RunCycle(profile,Emit,due=>{
                    while(true) {
                        check();
                        long left=due-timer.ElapsedMilliseconds;
                        if(left < -150) throw new Exception("系统忙，本次已停止");
                        if(left<=0) return;
                        Thread.Sleep(1);
                    }
                },key=>{
                    if(Down(key)||Down(16)||Down(17)||Down(18)||Down(91)||Down(92))
                        throw new Exception("按键被占用，本次已停止");
                    check();
                },timer);
                if(profile.SingleCycle) {note="本轮完成 · 松开后可重新触发；请先确认骑乘状态";return;}
            } while(true);
        } finally {
            playing=false;
            if(fine) timeEndPeriod(1);
        }
    }
    static void Watch() {
        var holds=new[]{new Hold(),new Hold()};
        var previous=new[]{true,true};
        int seen=-1;
        while(!quit) {
            int token=Volatile.Read(ref epoch);
            int selected=selection;
            if(seen!=token) {seen=token;holds=new[]{new Hold(),new Hold()};previous=new[]{true,true};}
            if(!Ready || binding || !enabled) {Thread.Sleep(30);continue;}
            var window=GetForegroundWindow();
            bool panic=Down(Panic);
            if(panic && enabled && Game(window)) Enable(false);
            for(int route=0;route<(selected==0 || selected==4?1:2);route++) {
            int hotkey=RouteKey(selected,route==1), otherKey=selected==0 || selected==4?0:RouteKey(selected,route==0);
            bool pressed=Down(hotkey);
            bool conflict=otherKey!=0 && Down(otherKey);
            bool start=holds[route].Start(enabled && !panic && !conflict && token==Volatile.Read(ref epoch),pressed);
            if(pressed && !previous[route]) last=KeyName(hotkey)+"  "+DateTime.Now.ToString("HH:mm:ss");
            previous[route]=pressed;
            if(start) {
                if(Game(window)) {
                    note="已接收按键";
                    try { Play(RoutePlan(selected,route==1),window,token,hotkey,otherKey); }
                    catch(OperationCanceledException) {
                        if(enabled) note="已停止，再按从头开始";
                        if(!Down(hotkey)) {holds[route].Start(false,false);previous[route]=false;}
                    }
                    catch(Exception ex) {note=ex.Message.StartsWith("SendInput")?"发送失败，请检查权限":ex.Message;}
                } else note="已收到按键，原神不在前台";
            }
            }
            Thread.Sleep(8);
        }
    }
}
