using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using static System.Math;

namespace GhostDesktop;

internal sealed class Sprite : FrameworkElement
{
    internal const double W = 180, H = 151, X = 90, Y = 148;
    internal Pose Pose { get; set; }
    internal int Theme { get; set; }
    internal double SizeFactor { get; set; } = 1;
    protected override void OnRender(DrawingContext dc)
    {
        dc.PushTransform(new ScaleTransform(SizeFactor, SizeFactor));
        Art.Draw(dc, Pose, Theme);
        dc.Pop();
    }
}

internal static class Art
{
    private static readonly Dictionary<string, SolidColorBrush> brushes = new();
    private static readonly Dictionary<string, Geometry> paths = new();
    private static readonly Dictionary<(string, double), Pen> pens = new();
    private const string Ink = "#373065", Pink = "#FD84A6", Gold = "#FFD55B";
    private static SolidColorBrush B(string color)
    {
        if (brushes.TryGetValue(color, out var value)) return value;
        value = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        value.Freeze();
        return brushes[color] = value;
    }
    private static Pen Line(string color, double width)
    {
        if (pens.TryGetValue((color, width), out var value)) return value;
        value = new Pen(B(color), width)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        value.Freeze();
        return pens[(color, width)] = value;
    }
    private static void Path(DrawingContext dc, string d, string? fill, string? stroke = null, double width = 3)
    {
        if (!paths.TryGetValue(d, out var shape))
        {
            shape = Geometry.Parse(d);
            shape.Freeze();
            paths[d] = shape;
        }
        dc.DrawGeometry(fill == null ? null : B(fill), stroke == null ? null : Line(stroke, width), shape);
    }
    private static void Oval(DrawingContext dc, string color, double x, double y, double rx, double ry) =>
        dc.DrawEllipse(B(color), null, new Point(x, y), rx, ry);

    private sealed record Palette(string Light, string Mid, string Edge, string Trim)
    {
        internal readonly Brush Body = Shade(Light, Mid, Edge, Trim);
        private static Brush Shade(string light, string mid, string edge, string trim)
        {
            var value = new RadialGradientBrush
            {
                Center = new Point(.43,.34), GradientOrigin = new Point(.42,.28),
                RadiusX = .61, RadiusY = .67
            };
            value.GradientStops.Add(new GradientStop(B(light).Color, 0));
            value.GradientStops.Add(new GradientStop(B(mid).Color, .68));
            value.GradientStops.Add(new GradientStop(B(edge).Color, .89));
            value.GradientStops.Add(new GradientStop(B(trim).Color, 1));
            value.Freeze();
            return value;
        }
    }

    private static readonly Palette[] colors =
    {
        new("#FFFFFF", "#F1F4FF", "#D3D7FF", "#ABADEF"),
        new("#F6FFFC", "#B6F6E9", "#80DFDD", "#58B9CB"),
        new("#FFFAF1", "#FFDACA", "#FFB7B5", "#F394A4"),
        new("#FFF7FF", "#E9D1FF", "#CEACFD", "#A98AE3")
    };

    private static StreamGeometry Body(double wave)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            void Curve(double a, double b, double x, double y, double endX, double endY) =>
                c.BezierTo(new Point(a,b), new Point(x,y), new Point(endX,endY), true, true);
            c.BeginFigure(new Point(-47, -3), true, true);
            Curve(-47,-31, -30,-49, -10,-51);
            Curve(-14,-54, -13,-59, -8,-58);
            Curve(-2,-57, 2,-54, 6,-52);
            Curve(33,-50, 47,-29, 47,-4);
            Curve(47,12, 49,20, 52+wave,31);
            Curve(57+wave,47, 43+wave,51, 35+wave,45);
            Curve(27+wave,39, 23+wave,40, 17+wave,46);
            Curve(8+wave,55, -5+wave,53, -12+wave,46);
            Curve(-20+wave,38, -23+wave,39, -32+wave,45);
            Curve(-44+wave,53, -57+wave,46, -52+wave,31);
            Curve(-48,19, -47,10, -47,-3);
        }
        g.Freeze();
        return g;
    }

    internal static void Draw(DrawingContext dc, Pose p, int theme, bool icon = false)
    {
        var palette = colors[theme];
        double t = p.Time, a = p.Age;
        bool sleep = p.Action == Act.Sleep, held = p.Action == Act.Held, pet = p.Action == Act.Pet;
        bool surprise = p.Action == Act.Boo, snack = p.Action == Act.Snack, hi = p.Action == Act.Hello;
        double chew = snack && a > .6 ? Abs(Sin((a - .6)*9)) : 0;
        double bob = icon ? 0 : sleep ? 0.9*Sin(t*2) : 3.1*Sin(t*2.85) + (p.Moving ? 1.6*Sin(t*9) : 0);
        double jump = pet ? 12*Abs(Sin(a*6))*Max(0,1-a/1.6) :
            surprise ? 13*Sin(PI*Min(1,a/.63)) : 0;
        double squish = sleep ? .73 + .018*Sin(t*2) : held ? 1.09 :
            1 + .014*Sin(t*2.85) - .035*chew + (surprise ? .08*Sin(a*11)*Exp(-a) : 0);
        double wave = sleep || icon ? 0 : 3*Sin(t*3.1) - 3*p.Lean;

        dc.PushTransform(new TranslateTransform(Sprite.X, Sprite.Y));
        if (!icon && !held)
        {
            Oval(dc, "#26342763", 0,-1.8, (sleep ? 50 : 39)+bob-jump*.4, 3.9);
            Oval(dc, "#213D3265", 0,-2.1, 29+bob, 2.4);
        }
        double center = -57 - jump + bob + (sleep ? 16 : 0) - (held ? 5 : 0);
        dc.PushTransform(new TranslateTransform(0,center));
        dc.PushTransform(new RotateTransform((held ? -16 : 7)*p.Lean +
            (pet ? 7*Sin(a*7) : surprise ? 10*Sin(a*10)*Exp(-a) : sleep ? -3 : 0)));
        dc.PushTransform(new ScaleTransform(1 + .42*(1-squish), squish));
        dc.DrawGeometry(palette.Body, Line(Ink, icon ? 5.2 : 3.5), Body(wave));
        Path(dc,"M-36,-19 Q-32,-32 -21,-36",null,"#E6FFFFFF",5.5);
        Oval(dc, "#DAFFFFFF", -38,-10,2.4,3);
        Path(dc, "M31,26 Q37,22 37,15", null,"#6DFFFFFF",3.3);
        // The small star pin stays on the same side as Boo changes direction.
        dc.PushTransform(new TranslateTransform(29,-39));
        dc.PushTransform(new RotateTransform(14 + (hi ? 9*Sin(t*7) : 0)));
        Path(dc,"M-3,-12 Q0,-19 3,-12 L6,-6 13,-5 Q19,-4 14,1 L9,6 10,13 Q11,19 5,16 L0,13 -7,16 Q-12,18 -10,11 L-9,6 -14,1 Q-19,-4 -12,-5 L-6,-6 Z",Gold, Ink, 2.9);
        Path(dc,"M-7,1 L-3,-1 0,-8",null,"#FFF9C4",3);
        Path(dc,"M-6,11 L0,7 6,10 5,4 10,0",null,"#F6A73C",2.4);
        dc.Pop();
        dc.Pop();

        dc.PushTransform(new TranslateTransform(sleep ? -2 : p.Gaze.X*3, sleep ? 3 : p.Gaze.Y*2));
        for (int i = -1; i <= 1; i+=2)
        {
            dc.PushTransform(new TranslateTransform(i*30, 8));
            Oval(dc, pet ? "#FB7EA0" : "#FF9FB5",0,0,8.5,4.7);
            Path(dc,"M-3,1 L-1,-1 M1,1 L3,-1",null,"#FFDADE",1.3);
            dc.Pop();
            dc.PushTransform(new TranslateTransform(i*19,-3));
            if (sleep || (p.Blink && !surprise && !held))
                Path(dc,"M-6,2 Q0,8 6,2",null,Ink,3.8);
            else if (pet || (hi && i == 1 && a > .52 && a < 1.03) || (snack && a > .6))
                Path(dc,"M-6,1 Q0,-10 6,1",null,Ink,4.2);
            else
            {
                double wide = surprise || held ? 1.2 : 1;
                Oval(dc, "#302755",0,0,7.3*wide,10.6*wide);
                Oval(dc, "#7866BF",.15,5,4.8*wide,4);
                dc.PushTransform(new TranslateTransform(p.Gaze.X*1.6,p.Gaze.Y*2));
                Oval(dc, "#FFFFFF",-1.7,-4.7,3.15,3.4);
                Oval(dc, "#EFF2FF",2.4,4.2,1.6,1.7);
                dc.Pop();
            }
            dc.Pop();
        }
        if (sleep || held)
            Oval(dc, Ink,0,9,sleep ? 2.7 : 4, sleep ? 2.8+Sin(t*2)*.8 : 5);
        else if (pet || hi || surprise || p.Playing || (snack && chew < .42))
        {
            Path(dc,"M-7,5 Q0,8 7,5 C7,20 -7,20 -7,5Z",Ink,Ink,2);
            Path(dc,"M-4.8,11 Q0,8 4.8,11 C3,17 -3,17 -4.8,11Z",Pink);
        }
        else Path(dc,"M-6,5 Q-3,11 0,6 Q3,11 6,5",null,Ink,3);
        dc.Pop();

        if (snack && a < 2.35)
        {
            double amount = a < .85 ? 1 : a < 1.5 ? .80 : .54;
            dc.PushTransform(new TranslateTransform(0, 27 + Max(0, .45-a)*48 - chew*3));
            dc.PushTransform(new ScaleTransform(amount,amount));
            dc.DrawEllipse(B("#F8BB6A"),Line("#763E50",3.2),new Point(),18,18);
            Path(dc,"M-13,-5 Q-10,-13 0,-14",null,"#FFE3A0",3);
            Oval(dc,"#723C4D",-7,0,3.4,3.1);
            Oval(dc,"#723C4D",5,-7,3.1,3.0);
            Oval(dc,"#723C4D",6,6,3.4,3.6);
            Oval(dc,"#BB6F41",-5,10,2,2);
            dc.Pop();
            dc.Pop();
        }
        for (int i = -1; i <= 1; i+=2)
        {
            dc.PushTransform(new ScaleTransform(i,1));
            if (sleep || snack)
            {
                dc.PushTransform(new TranslateTransform(snack ? -5 : 0, snack ? -chew*2 : 6));
                Path(dc,"M35,26 C34,38 14,40 13,29 C12,21 19,19 24,19",palette.Mid,Ink,3);
                dc.Pop();
            }
            else
            {
                double angle = hi && i == -1 ? -56 + 18*Sin(a*11) :
                    surprise || pet ? -48 + 14*Sin(a*12) : held ? 52 :
                    18 + 10*Sin(t*3+i) + p.Lean*i*29;
                dc.PushTransform(new RotateTransform(angle,42,12));
                Path(dc,"M39,3 C50,-3 62,0 63,8 C65,17 54,23 42,20",palette.Mid,Ink,3.2);
                Path(dc,"M50,3 Q56,2 58,6",null,"#CFFFFFFF",2.7);
                dc.Pop();
            }
            dc.Pop();
        }
        dc.Pop();
        dc.Pop();
        dc.Pop();

        if (!icon)
        {
            if (sleep) Snores(dc,t);
            else if (pet || (snack && a > 1.3)) Hearts(dc, pet ? a : a-1.3);
            else if (hi || surprise || p.Playing)
            {
                Spark(dc,-57,-89, 1+.22*Sin(t*6));
                Spark(dc,60,-63, .78+.25*Sin(t*6+2));
                Spark(dc,-42,-112, .48+.17*Cos(t*5));
                if (surprise) Boo(dc, a);
            }
        }
        dc.Pop();
    }

    private static void Boo(DrawingContext dc, double age)
    {
        double pop = Min(1,age*7) * Min(1,(2-age)*5);
        dc.PushTransform(new TranslateTransform(57,-119));
        dc.PushTransform(new ScaleTransform(pop,pop));
        dc.PushTransform(new RotateTransform(8 + 4*Sin(age*6)));
        Path(dc,"M-23,0 Q-23,-16 -1,-16 Q23,-16 23,0 Q23,15 1,15 L-7,15 -17,21 -15,12 Q-23,9 -23,0 Z",
            "#FFE084",Ink,2.7);
        // Hand-lettered «Бу!» so the exclamation scales with the sprite.
        Path(dc,"M-6,-7 H-13 V5 H-9 C-3,5 -3,-2 -9,-2 H-13 M-1,-3 L2,4 M6,-3 L2,6 Q1,9 -2,8 M12,-7 V0 M12,4 V5",
            null,Ink,2.6);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private static void Spark(DrawingContext dc, double x, double y, double size)
    {
        dc.PushTransform(new TranslateTransform(x,y));
        dc.PushTransform(new ScaleTransform(size,size));
        Path(dc,"M0,-10 Q1,-1 8,0 Q1,1 0,10 Q-1,1 -8,0 Q-1,-1 0,-10Z",Gold,Ink,1.5);
        dc.Pop();
        dc.Pop();
    }

    private static void Hearts(DrawingContext dc, double age)
    {
        for (int i = 0; i < 3; i++)
        {
            double u = (age-i*.26)/1.44;
            if (u <= 0 || u >= 1) continue;
            double size = (.58 + .14*i)*Min(1, u*6);
            dc.PushOpacity(Min(1,4*(1-u)));
            dc.PushTransform(new TranslateTransform((i-1)*52+5*Sin(6*u), (i==1 ? -98 : -64) - (i==1 ? 36 : 62)*u));
            dc.PushTransform(new ScaleTransform(size,size));
            Path(dc,"M0,11 C-28,-5 -9,-18 0,-8 C10,-18 28,-5 0,11Z",Pink,Ink,2.4);
            Oval(dc,"#FFF7F9",-7,-5,2.3,1.8);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }
    }

    private static void Snores(DrawingContext dc, double t)
    {
        for (int i=0; i<3; i++)
        {
            double u = (t*.35 + i/3.0)%1;
            double size = .5 + .55*u;
            dc.PushOpacity(Min(1,Sin(u*PI)*2));
            dc.PushTransform(new TranslateTransform(41+23*u + 3*Sin(u*9),-68-u*65));
            dc.PushTransform(new ScaleTransform(size,size));
            Path(dc,"M-7,-7 H6 L-6,7 H7",null,Ink,7);
            Path(dc,"M-7,-7 H6 L-6,7 H7",null,"#DCE5FF",3.4);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }
    }
}
