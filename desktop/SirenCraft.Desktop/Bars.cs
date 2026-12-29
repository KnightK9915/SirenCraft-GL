using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SirenCraft.Core;
using SirenCraft.Solver;

namespace SirenCraft.Desktop;

internal static class Paint
{
    public static readonly Brush Text = Of(0xF2F3F5), Faint = Of(0xA9B0B8), Warn = Of(0xFFBF4D), Win = Of(0x4CAF6E), Made = Of(0xD9B44A), Fail = Of(0xB8504A), Back = Of(0xFFFFFF, 0.09), Dark = Of(0x0F1114);
    public static readonly Brush[] Phase = [Of(0x5FA8E8), Of(0x9B8CF0), Of(0xF0A25C)];

    public static Brush Of(uint rgb, double alpha = 1)
    {
        var b = new SolidColorBrush(Color.FromArgb((byte)(alpha * 255), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        b.Freeze();
        return b;
    }

    public static readonly Typeface Face = new("Microsoft YaHei UI");

    public static FormattedText Words(string s, double size, Brush color) => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Face, size, color, 1);
}

/// <summary>进展、品质、耐久、制作力四条。</summary>
internal sealed class Meters : FrameworkElement
{
    private (string Name, int Now, int Max, Brush Color)[] _rows = [];
    private static readonly Brush Progress = Paint.Of(0x5FB8A8), Quality = Paint.Of(0x6F9BF0), Durability = Paint.Of(0xD0A060), Points = Paint.Of(0xC078D8);
    private const double Row = 19;

    public Meters() => Height = Row * 4;

    public void Set(in CraftState st, CraftSpec s)
    {
        (string, int, int, Brush)[] rows = [("进展", st.Progress, s.MaxProgress, Progress), ("品质", st.Quality, s.MaxQuality, Quality), ("耐久", st.Durability, s.MaxDurability, Durability), ("制作力", st.CP, s.MaxCP, Points)];
        if (rows.SequenceEqual(_rows)) return;
        _rows = rows;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        const double left = 48, right = 92;
        for (var i = 0; i < _rows.Length; i++)
        {
            var (name, now, max, color) = _rows[i];
            var y = i * Row;
            var w = Math.Max(0, ActualWidth - left - right);
            d.DrawText(Paint.Words(name, 12, Paint.Faint), new(0, y));
            d.DrawRoundedRectangle(Paint.Back, null, new(left, y + 5, w, 7), 3.5, 3.5);
            if (max > 0 && now > 0) d.DrawRoundedRectangle(color, null, new(left, y + 5, Math.Max(7, w * Math.Min(1, now / (double)max)), 7), 3.5, 3.5);
            var t = Paint.Words($"{now} / {max}", 12, Paint.Text);
            d.DrawText(t, new(ActualWidth - t.Width, y));
        }
    }
}

/// <summary>前期、中期、后期三段进度。</summary>
internal sealed class PhaseBar : FrameworkElement
{
    private double _done;
    public PhaseBar() => Height = 20;

    public void Set(double done)
    {
        if (Math.Abs(done - _done) < 1e-3) return;
        _done = done;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        var (now, w) = ((int)Phases.Of(_done), (ActualWidth - 6) / 3);
        for (var i = 0; i < 3; i++)
        {
            var (x, fill) = (i * (w + 3), w * Math.Clamp(_done * 3 - i, 0, 1));
            d.DrawRoundedRectangle(Paint.Back, null, new(x, 0, w, 20), 3, 3);
            d.PushOpacity(i == now ? 1 : 0.55);
            if (fill > 0) d.DrawRoundedRectangle(Paint.Phase[i], null, new(x, 0, fill, 20), 3, 3);
            d.Pop();
            var name = Phases.Name((Phase)i);
            var t = Paint.Words(name, 12, Paint.Text);
            d.DrawText(Paint.Words(name, 12, fill > (w + t.Width) / 2 ? Paint.Dark : i == now ? Paint.Text : Paint.Faint), new(x + (w - t.Width) / 2, (20 - t.Height) / 2));
            if (i == now) d.DrawRoundedRectangle(null, new(Paint.Phase[i], 1.5), new(x + 0.75, 0.75, w - 1.5, 18.5), 3, 3);
        }
    }
}

/// <summary>到顶、做成、失败三段，相当于引擎的胜、和、负。</summary>
internal sealed class OddsBar : FrameworkElement
{
    private double _win, _made;
    public OddsBar() => Height = 18;

    public void Set(double win, double made)
    {
        if ((win, made) == (_win, _made)) return;
        (_win, _made) = (win, made);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        var x = 0.0;
        void Part(double share, Brush color)
        {
            var w = ActualWidth * share;
            if (w < 0.5) return;
            d.DrawRectangle(color, null, new(x, 0, w, 18));
            var t = Paint.Words($"{share * 100:0}%", 12, Paint.Dark);
            if (t.Width + 6 < w) d.DrawText(t, new(x + (w - t.Width) / 2, (18 - t.Height) / 2));
            x += w;
        }
        d.PushClip(new RectangleGeometry(new(0, 0, ActualWidth, 18), 3, 3));
        Part(_win, Paint.Win);
        Part(_made - _win, Paint.Made);
        Part(1 - _made, Paint.Fail);
        d.Pop();
    }
}
