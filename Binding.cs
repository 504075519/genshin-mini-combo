using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using VK=System.Windows.Forms.Keys;
internal static partial class SkirkTray {
    static string configPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GenshinMiniCombo","trigger.txt");
    static void ReadSelection() {
        int v=0;
        try {int.TryParse(File.ReadAllText(configPath+".profile"),out v);}
        catch(IOException){} catch(UnauthorizedAccessException){}
        selection=v>=0 && v<=4?v:0;
    }
    static void SaveSelection(int value) {
        if(value<0 || value>4)throw new ArgumentOutOfRangeException("value");
        Directory.CreateDirectory(Path.GetDirectoryName(configPath));
        string target=configPath+".profile", temp=target+"."+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temp,value.ToString());
            if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
        } finally {if(File.Exists(temp))File.Delete(temp);}
        bool resume=enabled || !Ready;
        selection=value;last="";Enable(resume);
    }
    static bool Allowed(int v) {
        if((v!=83 && Keys.ContainsValue(v)) || v==Panic) return false;
        return (v>=4 && v<=6) || v==8 || v==32 ||
            (v>=33 && v<=40) || v==45 || v==46 ||
            (v>=48 && v<=57) || (v>=65 && v<=90) ||
            (v>=96 && v<=135) || (v>=186 && v<=192) || (v>=219 && v<=222);
    }
    static string KeyName(int v) {
        switch(v) {
            case 0:return "未绑定";
            case 4:return "鼠标中键";
            case 5:return "鼠标后退键";
            case 6:return "鼠标前进键";
            case 32:return "空格";
            case 37:return "左方向键";
            case 38:return "上方向键";
            case 39:return "右方向键";
            case 40:return "下方向键";
        }
        if(v>=48 && v<=57) return ((char)v).ToString();
        return new KeysConverter().ConvertToString((VK)v);
    }
    static void ReadKey() {
        ReadRouteKeys();
        ReadMavuikaKey();
        int v=0;
        try { if(File.Exists(configPath)) int.TryParse(File.ReadAllText(configPath),out v); }
        catch(IOException) {v=0;} catch(UnauthorizedAccessException){v=0;}
        trigger=Allowed(v)?v:0; Enable(Ready);
    }
    static void ReadRouteKeys() {
        int noQ=6, q=5;
        try {
            string[] values=File.ReadAllText(configPath+".routes").Split(',');
            int a,b;
            if(values.Length==2 && int.TryParse(values[0],out a) && int.TryParse(values[1],out b) &&
               Allowed(a) && Allowed(b) && a!=b) {noQ=a;q=b;}
        } catch(IOException){} catch(UnauthorizedAccessException){}
        routeKeys=(q<<8)|noQ;
    }
    static void SaveRouteKey(bool q,int v) {
        if(!Allowed(v))throw new ArgumentException("这个按键不可用");
        int noQ=RouteKey(1,false), withQ=RouteKey(1,true);
        if(v==(q?noQ:withQ))throw new ArgumentException("有 Q 和无 Q 不能绑定同一个按键");
        if(q)withQ=v;else noQ=v;
        Directory.CreateDirectory(Path.GetDirectoryName(configPath));
        string target=configPath+".routes",temp=target+"."+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temp,noQ+","+withQ);
            if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
        } finally {if(File.Exists(temp))File.Delete(temp);}
        bool resume=enabled;
        routeKeys=(withQ<<8)|noQ;last="";Enable(resume);
    }
    static void SaveKey(int v) {
        if(!Allowed(v)) throw new ArgumentException("这个按键不可用");
        Directory.CreateDirectory(Path.GetDirectoryName(configPath));
        string temp=configPath+"."+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temp,v.ToString());
            if(File.Exists(configPath)) File.Replace(temp,configPath,null);
            else File.Move(temp,configPath);
        } finally {if(File.Exists(temp)) File.Delete(temp);}
        bool resume=trigger==0 || enabled;
        trigger=v;last="";Enable(resume);
    }
    static Button ActionButton(string label,int x,int y,bool primary) {
        return new FlatAction(primary){Bounds=new Rectangle(x,y,90,38),Text=label};
    }

    sealed class Picker : Form,IMessageFilter {
        internal readonly Button ok=ActionButton("确定",284,147,true);
        readonly Button cancel=ActionButton("取消",184,147,false);
        internal readonly Label field=new CaptionLabel();
#if TEST
        protected override bool ShowWithoutActivation {get{return true;}}
#endif
        readonly System.Windows.Forms.Timer poll=new System.Windows.Forms.Timer();
        int previous;
        readonly int blocked;
        readonly bool reserveS;
        internal int candidate;
        public Picker(int blocked=0,string caption="请输入你想绑定的按键",bool reserveS=false) {
            this.blocked=blocked;
            this.reserveS=reserveS;
            Text="绑定按键"; ShowInTaskbar=false; StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=MinimizeBox=false;
            AutoScaleMode=AutoScaleMode.None;ShowIcon=false;
            ClientSize=new Size(400,208);BackColor=Color.White;
            Controls.Add(new Glyph(26,20,true));
            Controls.Add(new CaptionLabel{Text=caption,Bounds=new Rectangle(77,20,300,40),
              TextAlign=ContentAlignment.MiddleLeft,ForeColor=Ink,Font=Face(17,true)});
            field.Bounds=new Rectangle(26,76,348,54);field.TextAlign=ContentAlignment.MiddleCenter;
            field.BackColor=Wash;field.ForeColor=Muted;field.Text="等待按键…";
            field.Font=Face(16,true);
            Controls.AddRange(new Control[]{field,cancel,ok});
            ok.Enabled=false;ok.DialogResult=DialogResult.OK;cancel.DialogResult=DialogResult.Cancel;
            CancelButton=cancel;AcceptButton=ok;
            poll.Interval=15;poll.Tick+=(s,e)=>{
                if(ActiveForm!=this)return;
                int current=ButtonsDown();
                for(int i=4;i<=6;i++) if(((current & ~previous) & (1<<i))!=0) Pick(i);
                previous=current;
            };
            Activated+=(s,e)=>{previous=ButtonsDown();};
            Shown+=(s,e)=>{Application.AddMessageFilter(this);poll.Start();};
        }
        static int ButtonsDown() {
            int mask=0;for(int i=4;i<=6;i++) if(Down(i)) mask|=1<<i;return mask;
        }
        internal void Pick(int key) {
            candidate=Allowed(key) && key!=blocked && !(reserveS && key==83)?key:0;
            ok.Enabled=candidate!=0;
            field.ForeColor=ok.Enabled?Color.FromArgb(27,114,100):Color.FromArgb(158,63,62);
            field.Text=ok.Enabled?KeyName(key):key==blocked?"另一条连招已用此键，请换一个":key==Panic?"F10 已用于紧急暂停":
                Keys.ContainsValue(key)?"连招已使用此键，请换一个":"此键不可用，请换一个";
        }
        public bool PreFilterMessage(ref Message m) {
            if(ActiveForm!=this)return false;
            if(m.Msg==0x207) {Pick(4);return true;}
            if(m.Msg==0x20B) {Pick((((long)m.WParam>>16)&65535)==2?6:5);return true;}
            if(m.Msg==0x100) {
                int k=m.WParam.ToInt32();
                if(k==27 || k==13 || k==9)return false;
                Pick(k);return true;
            }
            return false;
        }
        protected override void Dispose(bool disposing) {
            if(disposing){poll.Dispose();Application.RemoveMessageFilter(this);}
            base.Dispose(disposing);
        }
    }
}
