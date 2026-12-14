using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Collections.Generic;
using System.Web.Script.Serialization;
internal static partial class SkirkTray {
    static void LoadMavuika(JavaScriptSerializer json) {
        using(var f=new StreamReader(typeof(SkirkTray).Assembly.GetManifestResourceStream("mavuika.json"))) {
            var v=(Dictionary<string,object>)json.DeserializeObject(f.ReadToEnd());
            var rows=json.ConvertToType<object[][]>(v["events"]);
            int duration=0;var held=new HashSet<string>();
            foreach(var row in rows) {
                if(row.Length!=3 || !(row[1] is string) || !Keys.ContainsKey((string)row[1]))throw new Exception("Invalid Mavuika key");
                string key=(string)row[1],op=(string)row[0];int ms=(int)row[2];
                bool down=op.EndsWith("d");
                if(op!=(Keys[key]<3?"m":"k")+(down?"d":"u") || ms<0 || ms>10000 ||
                   (down?!held.Add(key):!held.Remove(key)))throw new Exception("Invalid overlapping plan");
                duration+=ms;
            }
            if(held.Count!=0 || rows.Length==0 || duration!=(int)v["durationMs"] || (int)v["targetFps"]!=60)
                throw new Exception("Invalid Mavuika plan");
            Mavuika=new ComboProfile {Character="玛薇卡",Name="双马头 · 试用版",Artwork="mavuika.png",
                Crop=new Rectangle(0,100,1500,462),FramesPerSecond=60,DurationMs=duration,
                EventCount=rows.Length,Events=rows,Overlapping=true,SingleCycle=true};
        }
    }
    static int RunOverlapping(object[][] rows,Action<int,bool> emit,Action<int> wait,Action<int> before,Stopwatch timer=null) {
        int due=0;var held=new Dictionary<int,int>();
        try {
            foreach(var row in rows) {
                wait(due);
                int vk=Keys[(string)row[1]];bool down=((string)row[0]).EndsWith("d");
                if(down) {
                    before(vk);
                    // Register before sending so a failed send also attempts release.
                    held.Add(vk,timer==null?due:checked((int)timer.ElapsedMilliseconds));
                    emit(vk,true);
                } else {
                    int pressed=held[vk];
                    if(timer!=null)wait(Math.Max(due,pressed+17));
                    emit(vk,false);held.Remove(vk);
                }
                due+=(int)row[2];
            }
            wait(due);return due;
        } finally {
            Exception failure=null;
            foreach(int vk in held.Keys)try{emit(vk,false);}catch(Exception ex){failure=ex;}
            if(failure!=null)throw failure;
        }
    }
    static void ReadMavuikaKey() {
        int key;
        try {mavuikaKey=int.TryParse(File.ReadAllText(configPath+".mavuika"),out key) && AllowedMavuika(key)?key:6;}
        catch(IOException){mavuikaKey=6;}catch(UnauthorizedAccessException){mavuikaKey=6;}
    }
    static bool AllowedMavuika(int key) {return Allowed(key) && key!=83;}
    static void SaveMavuikaKey(int key) {
        if(!AllowedMavuika(key))throw new ArgumentException("这个按键不可用");
        Directory.CreateDirectory(Path.GetDirectoryName(configPath));
        string target=configPath+".mavuika",temp=target+"."+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temp,key.ToString());
            if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
        } finally {if(File.Exists(temp))File.Delete(temp);}
        bool resume=enabled;mavuikaKey=key;last="";Enable(resume);
    }
}
