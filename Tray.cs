using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("原神小连招")]
[assembly: AssemblyProduct("原神小连招")]
[assembly: AssemblyVersion("2.5.0.0")]
internal static partial class SkirkTray {
    const string Title="原神小连招";
    sealed class Window:Form {
#if TEST
        protected override bool ShowWithoutActivation {get{return true;}}
        public void TestWindows() {
            if(trigger!=0 || toggle.Enabled || keyName.Text!="未绑定")throw new Exception("first launch");
            using(var p=new Picker()) {
                p.Pick(6);
                if(!p.ok.Enabled || p.field.Text!="鼠标前进键" || trigger!=0)throw new Exception("capture");
                foreach(int key in new[]{1,2,69,81,87,121}) {
                    p.Pick(key);if(p.ok.Enabled) throw new Exception("reserved "+key);
                }
                p.Pick(6);SaveKey(p.candidate);
            }
            trigger=0;enabled=false;ReadKey();RefreshStatus();
            if(trigger!=6 || !enabled || keyName.Text!="鼠标前进键") throw new Exception("storage");
            using(var p=new Picker()) p.Pick(5);
            ReadKey();if(trigger!=6)throw new Exception("cancel");
            SaveKey(119);ReadKey();if(trigger!=119) throw new Exception("replace");
            SaveKey(6);ReadKey();RefreshStatus();
            WindowState=FormWindowState.Minimized;
            Application.DoEvents();
            if(Visible)throw new Exception("minimize");
            Restore();Application.DoEvents();
            if(!Visible || WindowState!=FormWindowState.Normal || !Screen.FromControl(this).WorkingArea.Contains(Location))
                throw new Exception("recover");
            var m=Message.Create(Handle,0x112,(IntPtr)0xf020,IntPtr.Zero);
            WndProc(ref m);
            if(Visible)throw new Exception("native minimize");
            Restore();
            if(!Visible || WindowState!=FormWindowState.Normal)throw new Exception("native restore");
            Console.WriteLine("PASS: empty startup, X2, reserved keys, cancel, persist & replace, minimize & restore");
        }
        public void CheckTray() {
            if(Visible || quit || IsDisposed) throw new Exception("close to tray");
            menu.Items[0].PerformClick();
            if(!Visible || !enabled) throw new Exception("restore");
            flip.PerformClick();
            if(enabled) throw new Exception("tray pause");
            flip.PerformClick();
            if(!enabled) throw new Exception("tray resume");
            Hide();
            menu.Items[3].PerformClick();
            if(!quit || !IsDisposed) throw new Exception("tray exit");
        }
        public void TestProfilesUI() {
            int oldKey=trigger;
            character.SelectedIndex=1;
            for(int i=0;i<3;i++) {
                constellation.SelectedIndex=i;
                if(selection!=i+1 || !Ready || !choose.Visible || !chooseQ.Visible || !qKeyName.Visible || !constellation.Enabled)throw new Exception("Profile UI");
                ReadSelection();if(selection!=i+1)throw new Exception("Profile persistence");
                if(RouteKey(selection,false)!=6 || RouteKey(selection,true)!=5)throw new Exception("Side keys");
                RefreshStatus();Refresh();Capture(this,"weisna-"+i);
            }
            SaveRouteKey(false,119);SaveRouteKey(true,120);RefreshStatus();
            if(keyName.Text!="无 Q · F8" || qKeyName.Text!="有 Q · F9")throw new Exception("Custom binding labels");
            Refresh();Capture(this,"weisna-custom");
            SaveRouteKey(false,6);SaveRouteKey(true,5);RefreshStatus();
            int token=epoch;SaveSelection(2);
            if(epoch==token)throw new Exception("Switch cancellation");
            character.SelectedIndex=2;ReadSelection();RefreshStatus();
            if(selection!=4 || chooseQ.Visible || qKeyName.Visible || constellation.Visible || !choose.Visible || !keyName.Text.Contains("鼠标前进键"))throw new Exception("Mavuika UI");
            SaveMavuikaKey(119);RefreshStatus();
            if(keyName.Text!="F8")throw new Exception("Mavuika UI binding");
            SaveMavuikaKey(6);RefreshStatus();Refresh();Capture(this,"mavuika");
            character.SelectedIndex=0;ReadSelection();
            if(selection!=0 || trigger!=oldKey || !choose.Visible || chooseQ.Visible || qKeyName.Visible || constellation.Enabled)throw new Exception("Skirk restore");
            Console.WriteLine("PASS: role/constellation selectors, saved choice, two side keys, switch cancels, Skirk binding retained");
        }
#endif
        public Switch toggle=new Switch();
        readonly Label status,signal,mode,keyName,qKeyName;
        readonly Button choose=ActionButton("选择",386,335,false);
        readonly Button chooseQ=ActionButton("更换",386,385,false);
        readonly Button instructions=ActionButton("使用说明",384,172,false);
        readonly Panel footer=new Panel{BackColor=Wash};
        readonly ComboBox character=new ComboBox(),constellation=new ComboBox();
        readonly PictureBox banner=new PictureBox();
        readonly Label routeDetail,profileHint;
        Picker picker;
        readonly NotifyIcon tray=new NotifyIcon();
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        readonly ToolStripItem flip;
        readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
        Bitmap artwork;
        bool exiting,sync;
        Label Line(Control parent,string text,int x,int y,int w,int h,int size,Color color,bool bold=false) {
            var l=new CaptionLabel{Text=text,Bounds=new Rectangle(x,y,w,h),ForeColor=color,
              Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel),
              TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,BackColor=Color.Transparent};
            parent.Controls.Add(l);return l;
        }
        public Window(EventWaitHandle reopen, bool test) {
            Text=Title; StartPosition=FormStartPosition.CenterScreen;
            AutoScaleMode=AutoScaleMode.None; FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false;ClientSize=new Size(500,500);BackColor=Color.White;
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            artwork=Banner(Current);
            banner.Image=artwork;banner.Bounds=new Rectangle(0,0,500,154);Controls.Add(banner);
            Line(this,"角色",26,174,40,30,14,Muted);
            character.Items.AddRange(new object[]{"丝柯克 · 双丝头","薇斯纳","玛薇卡 · 双马头"});
            character.Bounds=new Rectangle(72,176,210,30);character.DropDownStyle=ComboBoxStyle.DropDownList;character.Font=Face(14);
            constellation.Items.AddRange(new object[]{"0 命","1 命","2 命"});
            constellation.Bounds=new Rectangle(346,176,128,30);constellation.DropDownStyle=ComboBoxStyle.DropDownList;constellation.Font=Face(14);
            Controls.Add(character);Controls.Add(constellation);
            Controls.Add(instructions);
            instructions.Click+=(s,e)=>MessageBox.Show(this,
                "双马头 · 60 帧 · 原作者时序试用版\n\n"+
                "先自行进入摩托骑乘状态，再按住绑定键。每次最多执行一轮；松开立即停止，下次按从头开始。F10 可暂停。\n\n"+
                "本宏只执行普攻/重击、闪避和 S 后退，不自动释放 E 或 Q，不切换队友。请贴近目标并调整朝向。\n\n"+
                "原文约 13.06 秒；程序将每次右键点按明确为一帧（17 ms），整轮约 13.26 秒。原作者未给出右键按住时长，这一项属于移植假设。\n\n"+
                "0/1/2 命：原作者未分版本，不能据此保证相同效果。1 命增加夜魂上限；2 命加强伤害，未写延长 Q 强化期。\n"+
                "超载/融化：本次没有收录专用轴，也不保证融化次数。\n\n"+
                "重要：Q 强化期约 7 秒，这条 13.26 秒时序不是全程 Q 强化轴。骑乘提前结束时请松开；不要当成已验证的深渊完整循环。\n\n"+
                "程序模拟输入测试已过，未在游戏实测。来源：B站 _在回忆中回忆_，BV1x7pr6HEjC 评论 320667375520。机制参考：KQM Mavuika Quick Guide（keqingmains.com/q/mavuika-quickguide/）。",
                "玛薇卡 · 使用说明",MessageBoxButtons.OK,MessageBoxIcon.Information);
            character.SelectedIndex=selection==4?2:selection==0?0:1;constellation.SelectedIndex=selection>0 && selection<4?selection-1:0;
            character.SelectedIndexChanged+=(s,e)=>ChangeProfile();constellation.SelectedIndexChanged+=(s,e)=>ChangeProfile();
            Controls.Add(new Panel{Bounds=new Rectangle(26,222,448,1),BackColor=Wash});
            Controls.Add(new Glyph(25,250,false));
            mode=Line(this,"",78,244,285,26,17,Ink,true);
            status=Line(this,"",78,270,313,24,14,Muted);
            toggle.Location=new Point(416,251);Controls.Add(toggle);
            Controls.Add(new Panel{Bounds=new Rectangle(26,310,448,1),BackColor=Color.FromArgb(228,234,240)});
            Controls.Add(new Glyph(25,334,true));
            Line(this,"绑定按键",78,328,280,26,17,Ink,true);
            keyName=Line(this,"",78,354,300,24,14,Muted);
            qKeyName=Line(this,"",78,404,300,24,14,Muted);
            routeDetail=Line(this,"",26,390,448,24,12,Muted);
            profileHint=Line(this,"",26,416,448,24,12,Muted);
            Controls.Add(choose);Controls.Add(chooseQ);
            choose.Click+=(s,e)=>ChooseKey(false);chooseQ.Click+=(s,e)=>ChooseKey(true);
            footer.Bounds=new Rectangle(0,454,500,46);
            Controls.Add(footer);
            signal=Line(footer,"",23,0,264,46,13,Muted);
            Line(footer,"仅在原神前台生效",287,0,190,46,13,Muted).TextAlign=ContentAlignment.MiddleRight;
            menu.Items.Add("显示主窗口",null,(s,e)=>Restore());
            flip=menu.Items.Add("",null,(s,e)=>{Enable(!enabled);RefreshStatus();});
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("彻底退出",null,(s,e)=>{exiting=true;quit=true;Close();});
            tray.Icon=Icon;tray.ContextMenuStrip=menu;
            tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left) Restore();};
            toggle.CheckedChanged+=(s,e)=>{if(!sync){Enable(toggle.Checked);RefreshStatus();}};
            Resize+=(s,e)=>{
                if(!restoring && IsHandleCreated && WindowState==FormWindowState.Minimized)
                    BeginInvoke(new Action(()=>{if(WindowState==FormWindowState.Minimized) Park();}));
            };
            FormClosing+=(s,e)=>{
                if(!exiting && e.CloseReason==CloseReason.UserClosing) {e.Cancel=true;Park();}
                else quit=true;
            };
            RefreshStatus();
            if(!test) {
                tray.Visible=true;
                tick.Interval=140;
                tick.Tick+=(s,e)=>{if(reopen.WaitOne(0)) Restore();RefreshStatus();};
                tick.Start();
            }
        }
        void ChangeProfile() {
            if(sync || mode==null)return;
            try {SaveSelection(character.SelectedIndex==2?4:character.SelectedIndex==0?0:constellation.SelectedIndex+1);}
            catch(Exception ex) {MessageBox.Show(this,"选择未保存："+ex.Message,Title);}
            sync=true;character.SelectedIndex=selection==4?2:selection==0?0:1;constellation.SelectedIndex=selection>0 && selection<4?selection-1:0;sync=false;
            var old=artwork;artwork=Banner(Current);banner.Image=artwork;old.Dispose();
            RefreshStatus();
        }
        void ChooseKey(bool q) {
            if(picker!=null)return;
            binding=true;Interlocked.Increment(ref epoch);
            bool dual=selection>0 && selection<4;
            try {
                using(picker=new Picker(dual?RouteKey(selection,!q):0,
                    dual?(q?"请按下有 Q 连招的触发键":"请按下无 Q 连招的触发键"):"请输入你想绑定的按键",selection==4)) {
                    if(picker.ShowDialog(this)==DialogResult.OK) {
                        if(dual)SaveRouteKey(q,picker.candidate);else if(selection==4)SaveMavuikaKey(picker.candidate);else SaveKey(picker.candidate);
                    }
                }
            } catch(Exception ex) {MessageBox.Show(this,ex.Message,Title);}
            finally {
                picker=null; Interlocked.Increment(ref epoch);binding=false;RefreshStatus();
            }
        }
        bool restoring;
        void Park() {
            Hide();
            WindowState=FormWindowState.Normal;
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x112 && (m.WParam.ToInt64()&0xfff0)==0xf020) {Park();return;}
            base.WndProc(ref m);
        }
        void Restore() {
            if(picker!=null) {picker.Activate();return;}
            restoring=true;
            try {
                Show();
                WindowState=FormWindowState.Normal;
                var area=Screen.FromControl(this).WorkingArea;
                if(!area.Contains(new Rectangle(Left,Top,Width,35)))
                    Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
#if !TEST
                BringToFront();Activate();
#endif
            } finally {restoring=false;}
        }
        public void RefreshStatus() {
            sync=true;toggle.Checked=enabled;sync=false;
            toggle.Enabled=flip.Enabled=Ready;
            constellation.Enabled=selection>0 && selection<4;
            constellation.Visible=selection!=4;
            instructions.Visible=selection==4;
            bool dual=selection>0 && selection<4;
            chooseQ.Visible=qKeyName.Visible=dual;
            int extra=dual?50:0;
            if(ClientSize.Height!=500+extra)ClientSize=new Size(500,500+extra);
            routeDetail.Top=390+extra;profileHint.Top=416+extra;footer.Top=454+extra;
            keyName.Text=dual?"无 Q · "+KeyName(RouteKey(selection,false)):KeyName(RouteKey(selection,false));
            qKeyName.Text=dual?"有 Q · "+KeyName(RouteKey(selection,true)):"";
            routeDetail.Text=selection==4?String.Format("先手动进入骑乘，再按住打一轮（{0:0.00} 秒）· 松开即停",Current.DurationMs/1000.0):selection==0?"按住循环 · 松开停止 · F10 紧急暂停":
                String.Format("无 Q {0:0.00} 秒 / 有 Q {1:0.00} 秒 · 按住循环，松开即停",Current.DurationMs/1000.0,RoutePlan(selection,true).DurationMs/1000.0);
            profileHint.Text=selection==4?"60 帧 · 原作者未区分命座/配队 · 尚未实战验证":selection==0?"关闭窗口会留在托盘；右键托盘可彻底退出":
                "60 帧试用时序 · 待游戏验证 · 18 秒一轮 · F10 暂停";
            mode.Text=!Ready?"连招待绑定":!enabled?"连招已关闭":playing?"连招执行中":"连招已开启";
            mode.ForeColor=enabled?Accent:Ink;
            choose.Text=selection==0 && trigger==0?"选择":"更换";
            status.Text=!Ready?"请选择触发键":!enabled?"按键触发已暂停":note;
            signal.Text=last==""?(selection==4?"按住打一轮 · 松开停止":"按住循环 · 松开停止"):last;
            string tip=Title+" · "+mode.Text;
            if(tray.Text!=tip) tray.Text=tip;
            flip.Text=enabled?"关闭连招":"开启连招";
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {tick.Dispose();tray.Visible=false;tray.Dispose();menu.Dispose();artwork.Dispose();}
            base.Dispose(disposing);
        }
    }

#if !TEST
    [STAThread]
    static void Main() {
        try {
            Application.EnableVisualStyles();
            using(var single=new Mutex(false,@"Local\SkirkOnce_OneRun"))
            using(var reopen=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\SkirkTray_Restore")) {
                try {if(!single.WaitOne(0)){reopen.Set();return;}} catch(AbandonedMutexException){}
                try {
                    ReadSelection();ReadKey();
                    Load();
                    using(var form=new Window(reopen,false)) {
                        var worker=new Thread(()=>Watch()){IsBackground=false,Name="Input"};
                        worker.Start();
                        try {Application.Run(form);}
                        finally {quit=true;worker.Join();}
                    }
                } finally {single.ReleaseMutex();}
            }
        } catch(Exception ex) {MessageBox.Show(ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
#endif
}
