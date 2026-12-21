using System.Drawing.Drawing2D;

namespace Descent;

internal sealed class Plot : Control
{
    private List<Step> steps = [];
    private Quadratic? function;
    private double zoom = 1;
    private double focusX, focusY, scale;

    public Plot()
    {
        DoubleBuffered = ResizeRedraw = true;
        BackColor = Color.White;
        MouseDown += (_,_) => Focus();
        MouseDoubleClick += (_,_) => Fit();
        MouseWheel += (_,e) =>
        {
            if (function == null || scale <= 0) return;
            double next = Math.Clamp(zoom*Math.Pow(1.25,e.Delta/120.0),1,10000);
            if (next == 1) { Fit(); return; }
            double shift = (1-zoom/next)/scale;
            focusX += (e.X-Width/2.0)*shift;
            focusY -= (e.Y-Height/2.0)*shift;
            zoom = next;
            Invalidate();
        };
    }

    public void ShowSteps(List<Step> data, Quadratic? q=null)
    {
        steps=data;
        function=q;
        Fit();
    }

    private void Fit()
    {
        zoom=1;
        focusX=focusY=0;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (function is not Quadratic q || steps.Count==0 || Width<200 || Height<150) return;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int pad=Font.Height*3;
        var area=new Rectangle(pad+12,pad,Width-2*pad-24,Height-2*pad);
        if(area.Width<=0 || area.Height<=0) return;
        var min=q.Minimum;
        double left=(double)steps.Min(t=>t.Position.X), right=(double)steps.Max(t=>t.Position.X);
        double low=(double)steps.Min(t=>t.Position.Y), high=(double)steps.Max(t=>t.Position.Y);
        left=Math.Min(left,(double)min.X); right=Math.Max(right,(double)min.X);
        low=Math.Min(low,(double)min.Y); high=Math.Max(high,(double)min.Y);
        double range=Math.Max(right-left,high-low);
        if(range==0) range=2;
        scale=zoom*.84*Math.Min(area.Width/Math.Max(range*.01,right-left),
                                 area.Height/Math.Max(range*.01,high-low));
        double cx=(left+right)/2+focusX, cy=(low+high)/2+focusY;
        float X(double x)=>(float)(Width*.5+(x-cx)*scale);
        float Y(double y)=>(float)(Height*.5-(y-cy)*scale);
        PointF Map(Point2 p)=>new(X((double)p.X),Y((double)p.Y));
        using var center=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
        using var grid=new Pen(Color.FromArgb(229,236,244));
        using var axis=new Pen(Color.FromArgb(144,163,184),1.4f);
        double desired=pad*1.6/scale;
        double power=Math.Pow(10,Math.Floor(Math.Log10(desired)));
        double tick=power*((desired/power) switch { <=1=>1, <=2=>2, <=5=>5, _=>10 });
        for(int i=-20;i<=20;i++)
        {
            double x=(Math.Round(cx/tick)+i)*tick, y=(Math.Round(cy/tick)+i)*tick;
            if(X(x)>=area.Left && X(x)<=area.Right)
            {
                g.DrawLine(x==0?axis:grid,X(x),area.Top,X(x),area.Bottom);
                g.DrawString(x.ToString("G5"),Font,Brushes.SlateGray,X(x),area.Bottom+pad*.3f,center);
            }
            if(Y(y)>=area.Top && Y(y)<=area.Bottom)
            {
                g.DrawLine(y==0?axis:grid,area.Left,Y(y),area.Right,Y(y));
                g.DrawString(y.ToString("G5"),Font,Brushes.SlateGray,pad/2,Y(y),center);
            }
        }
        g.DrawString("X",Font,Brushes.MidnightBlue,area.Right+19,area.Bottom,center);
        g.DrawString("Y",Font,Brushes.MidnightBlue,area.Left,area.Top-15,center);
        var state=g.Save();
        g.SetClip(area);
        // Линии уровня в главных осях квадратичной формы.
        double a=(double)q.A,b=(double)q.B,c=(double)q.C;
        var (sin,cos)=Math.SinCos(.5*Math.Atan2(c,a-b));
        double major=(a+b+Math.Sqrt((a-b)*(a-b)+c*c))/2;
        double ratio=2*major/Math.Sqrt((double)q.Determinant);
        var origin=Map(min);
        using var contour=new Pen(Color.FromArgb(115,183,199),1.2f);
        var points=new PointF[241];
        double spacing=Math.Min(area.Width,area.Height)/13.0;
        double distance=Math.Abs((origin.X-Width*.5)*cos-(origin.Y-Height*.5)*sin);
        int first=Math.Max(1,(int)((distance-area.Width-area.Height)/spacing));
        for(int k=first;k<first+32;k++)
        {
            double r=k*spacing;
            for(int j=0;j<points.Length;j++)
            {
                var (sy,sx)=Math.SinCos(Math.Tau*j/240);
                points[j]=new(origin.X+(float)(r*(sx*cos-ratio*sy*sin)),
                              origin.Y-(float)(r*(sx*sin+ratio*sy*cos)));
            }
            g.DrawLines(contour,points);
        }
        using var route=new Pen(Color.FromArgb(32,75,170),3);
        using var arrow=new Pen(route.Color,3) { EndCap=LineCap.ArrowAnchor };
        void Segment(PointF p,PointF t)
        {
            g.DrawLine(route,p,t);
            if(Math.Abs(t.X-p.X)+Math.Abs(t.Y-p.Y)>30)
                g.DrawLine(arrow,p,new PointF((p.X+t.X)/2,(p.Y+t.Y)/2));
        }
        var start=Map(steps[0].Position);
        var prev=start;
        foreach(var step in steps.Skip(1))
        {
            var next=Map(step.Position);
            var mid=new PointF(next.X,prev.Y);
            Segment(prev,mid);
            Segment(mid,next);
            prev=next;
        }
        g.FillEllipse(Brushes.MidnightBlue,start.X-8,start.Y-8,16,16);
        g.FillEllipse(Brushes.White,start.X-5,start.Y-5,10,10);
        g.FillEllipse(Brushes.Crimson,prev.X-5,prev.Y-5,10,10);
        g.Restore(state);
        g.DrawString("○ Старт",Font,Brushes.MidnightBlue,area.Left+58,16,center);
        g.DrawString("● Итог",Font,Brushes.Crimson,area.Left+132,16,center);
        g.DrawString("Колесо — масштаб   •   Двойной клик — сброс",Font,Brushes.SlateGray,Width/2,Height-10,center);
    }
}

