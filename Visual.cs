using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

internal static partial class SkirkTray {
    static readonly Color Ink=Color.FromArgb(32,42,64), Muted=Color.FromArgb(92,106,128),
        Accent=Color.FromArgb(19,130,123), Wash=Color.FromArgb(242,246,249);
    static Font Face(int size,bool bold=false) {
        return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    static GraphicsPath Round(float x,float y,float w,float h,float r) {
        var p=new GraphicsPath();float d=2*r;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();
        return p;
    }
    sealed class Switch : CheckBox {
        public Switch() {
            AutoSize=false;Size=new Size(62,38);BackColor=Color.White;
            Cursor=Cursors.Hand;AccessibleName="连招开关";DoubleBuffered=true;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);
        }
        protected override void OnCheckedChanged(EventArgs e) {base.OnCheckedChanged(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            using(var buffer=new Bitmap(Width*4,Height*4))
            using(var c=Graphics.FromImage(buffer)) {
                c.Clear(BackColor);c.ScaleTransform(4,4);c.SmoothingMode=SmoothingMode.AntiAlias;
                Color fill=!Enabled?Color.FromArgb(213,220,229):Checked?Accent:Color.FromArgb(139,151,171);
                using(var path=Round(3,4,56,30,15))
                using(var brush=new SolidBrush(fill)) c.FillPath(brush,path);
                c.FillEllipse(Brushes.White,Checked?32:6,7,24,24);
                if(Focused && ShowFocusCues) using(var path=Round(1,2,60,34,17))
                using(var pen=new Pen(Accent,1)) c.DrawPath(pen,path);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.DrawImage(buffer,ClientRectangle,0,0,buffer.Width,buffer.Height,GraphicsUnit.Pixel);
            }
        }
    }
    static void Caption(Graphics g,string text,Font font,Color color,Rectangle bounds,ContentAlignment align) {
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using(var brush=new SolidBrush(color))
        using(var format=new StringFormat()) {
            format.Alignment=align==ContentAlignment.MiddleLeft?StringAlignment.Near:
                align==ContentAlignment.MiddleRight?StringAlignment.Far:StringAlignment.Center;
            format.LineAlignment=StringAlignment.Center;
            format.FormatFlags=StringFormatFlags.NoWrap;
            format.Trimming=StringTrimming.EllipsisCharacter;
            g.DrawString(text,font,brush,bounds,format);
        }
    }
    sealed class CaptionLabel : Label {
        public CaptionLabel(){DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e) {
            Caption(e.Graphics,Text,Font,ForeColor,ClientRectangle,TextAlign);
        }
    }
    sealed class FlatAction : Button {
        bool hover,pressed;
        readonly bool primary;
        public FlatAction(bool primary) {
            this.primary=primary;DoubleBuffered=true;FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;BackColor=Color.White;Font=Face(14,true);Cursor=Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=pressed=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
            var fill=!Enabled?Color.FromArgb(230,235,240):primary?
                (pressed?Color.FromArgb(10,86,84):hover?Color.FromArgb(14,111,107):Accent):
                (pressed?Color.FromArgb(199,222,224):hover?Color.FromArgb(215,236,237):Color.FromArgb(233,245,244));
            using(var path=Round(1,1,Width-2,Height-2,7))
            using(var brush=new SolidBrush(fill)) {
                g.FillPath(brush,path);
                if(Focused && ShowFocusCues)g.DrawPath(Pens.MidnightBlue,path);
            }
            Caption(g,Text,Font,!Enabled?Muted:primary?Color.White:Color.FromArgb(14,106,100),
                ClientRectangle,ContentAlignment.MiddleCenter);
        }
    }

    static Bitmap Banner(ComboProfile profile) {
        var result=new Bitmap(500,154);
        using(var g=Graphics.FromImage(result)) {
            g.Clear(Color.FromArgb(22,32,55));
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(profile.Artwork!=null) {
                using(var stream=typeof(SkirkTray).Assembly.GetManifestResourceStream(profile.Artwork))
                using(var art=new Bitmap(stream))g.DrawImage(art,new Rectangle(0,0,500,154),profile.Crop,GraphicsUnit.Pixel);
            } else {
                using(var glow=new LinearGradientBrush(new Rectangle(0,0,500,154),Color.FromArgb(28,73,80),Color.FromArgb(28,36,62),15f))
                    g.FillRectangle(glow,0,0,500,154);
                using(var pen=new Pen(Color.FromArgb(45,159,232,212),2)) {
                    g.DrawEllipse(pen,350,-70,230,230);g.DrawEllipse(pen,380,-40,170,170);
                    g.DrawLine(pen,320,120,480,10);
                }
            }
            using(var shade=new LinearGradientBrush(new Rectangle(0,0,335,154),
                Color.FromArgb(240,16,28,51),Color.FromArgb(0,16,28,51),0f))
                g.FillRectangle(shade,0,0,334,154);
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            using(var ice=new SolidBrush(Color.FromArgb(190,235,246)))
            using(var label=Face(15,true))
            using(var name=Face(30,true))
            using(var spec=Face(14))
            using(var rule=new Pen(Color.FromArgb(165,190,235,246))) {
                g.FillPolygon(ice,new Point[]{new Point(34,23),new Point(36,30),new Point(42,33),
                    new Point(36,36),new Point(34,43),new Point(32,36),new Point(26,33),new Point(32,30)});
                g.DrawString(profile.Character,label,ice,46,22);
                float end=52+g.MeasureString(profile.Character,label).Width;
                g.DrawLine(rule,end,33,end+43,33);
                bool dual=profile.Character=="薇斯纳";
                g.DrawString(dual?profile.Name.Replace("无 Q","双连招"):profile.Name,name,Brushes.White,22,48);
                g.DrawString(dual?"60 帧   ·   无 Q / 有 Q 独立绑定":String.Format("{0} 帧   ·   {1:0.00} 秒 / 轮",profile.FramesPerSecond,profile.DurationMs/1000.0),spec,Brushes.White,25,105);
            }
        }
        return result;
    }
    sealed class Glyph : Control {
        readonly bool keyboard;
        public Glyph(int x,int y,bool keyboard) {
            this.keyboard=keyboard;Bounds=new Rectangle(x,y,40,40);DoubleBuffered=true;
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var bg=new SolidBrush(Color.FromArgb(231,245,244)))
            using(var pen=new Pen(Accent,1.8f))
            using(var brush=new SolidBrush(Accent)) {
                g.FillEllipse(bg,0,0,39,39);
                pen.StartCap=pen.EndCap=LineCap.Round;
                if(keyboard) {
                    using(var outline=Round(9.5f,12.5f,20,14,2.5f)) g.DrawPath(pen,outline);
                    for(int x=13;x<28;x+=4)for(int y=16;y<21;y+=3)g.FillRectangle(brush,x,y,1.6f,1.6f);
                    g.DrawLine(pen,16,23.5f,23,23.5f);
                } else {
                    g.DrawArc(pen,11,11,17,17,-51,282);g.DrawLine(pen,19.5f,9,19.5f,18);
                }
            }
        }
    }
}
