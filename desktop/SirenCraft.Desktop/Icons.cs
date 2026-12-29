using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SirenCraft.Core;
using SirenCraft.Memory;

namespace SirenCraft.Desktop;

/// <summary>技能图标，从玩家自己的游戏文件里读；读不到就画技能名的头两个字。</summary>
public sealed class Icons(GameData data)
{
    private GameTextures? _files;
    private readonly Dictionary<int, ImageSource?> _all = [];

    /// <param name="client">游戏主程序的路径；换了游戏就重新读</param>
    public void Open(string client)
    {
        _all.Clear();
        try { _files = new(client); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { _files = null; }
    }

    public ImageSource? Of(CraftAction a, int job)
    {
        var id = data.IconId(a, job);
        if (id == 0 || _files == null) return null;
        if (_all.TryGetValue(id, out var had)) return had;
        ImageSource? made = null;
        try
        {
            if (_files.Icon(id) is { } p) { made = BitmapSource.Create(p.Width, p.Height, 96, 96, PixelFormats.Bgra32, null, p.Bgra, p.Width * 4); made.Freeze(); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { /* 这一个用文字代替 */ }
        return _all[id] = made;
    }
}

/// <summary>一个技能图标。</summary>
internal sealed class IconBox : FrameworkElement
{
    private ImageSource? _image;
    private string _name = "";
    private readonly bool _button;

    public IconBox(double size, bool button = false)
    {
        (Width, Height, _button) = (size, size, button);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        if (!button) return;
        Cursor = System.Windows.Input.Cursors.Hand;
        MouseEnter += (_, _) => InvalidateVisual();
        MouseLeave += (_, _) => InvalidateVisual();
    }

    public void Set(ImageSource? image, string name)
    {
        if (ReferenceEquals(image, _image) && name == _name) return;
        (_image, _name) = (image, name);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        var (box, round) = (new Rect(0, 0, Width, Height), Width / 9);
        if (_image != null)
        {
            d.PushClip(new RectangleGeometry(box, round, round));
            d.DrawImage(_image, box);
            d.Pop();
        }
        else
        {
            d.DrawRoundedRectangle(Paint.Back, null, box, round, round);
            var t = Paint.Words(_name.Length > 2 ? _name[..2] : _name, Width * 0.36, Paint.Text);
            d.DrawText(t, new((Width - t.Width) / 2, (Height - t.Height) / 2));
        }
        if (_button) d.DrawRoundedRectangle(null, new(IsMouseOver ? Paint.Warn : Paint.Back, 2), new(1, 1, Width - 2, Height - 2), round, round);
    }
}

/// <summary>几个候选技能各自的变化：把握、一串图标、步数。</summary>
internal sealed class LinesView : System.Windows.Controls.StackPanel
{
    private const int Rows = 3, Shown = 9;
    private readonly (System.Windows.Controls.StackPanel Row, System.Windows.Controls.TextBlock Chance, IconBox[] Icons, System.Windows.Controls.TextBlock More)[] _rows;

    public LinesView()
    {
        _rows = [.. Enumerable.Range(0, Rows).Select(_ =>
        {
            var row = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new(0, 3, 0, 0) };
            System.Windows.Controls.TextBlock Text(double w) => new() { Width = w, FontSize = 12, Foreground = Paint.Faint, VerticalAlignment = VerticalAlignment.Center };
            var (chance, more) = (Text(38), Text(40));
            more.TextAlignment = TextAlignment.Right;
            var icons = Enumerable.Range(0, Shown).Select(_ => new IconBox(24) { Margin = new(0, 0, 3, 0) }).ToArray();
            row.Children.Add(chance);
            foreach (var i in icons) row.Children.Add(i);
            row.Children.Add(more);
            Children.Add(row);
            return (row, chance, icons, more);
        })];
    }

    public void Set(IReadOnlyList<(double Chance, CraftAction[] Actions)> lines, Func<CraftAction, ImageSource?> icon)
    {
        for (var r = 0; r < Rows; r++)
        {
            var (row, chance, icons, more) = _rows[r];
            row.Visibility = r < lines.Count ? Visibility.Visible : Visibility.Collapsed;
            if (r >= lines.Count) continue;
            var (c, actions) = lines[r];
            (chance.Text, more.Text) = ($"{c:P0}", $"看 {actions.Length} 步");
            for (var i = 0; i < Shown; i++)
            {
                icons[i].Visibility = i < actions.Length ? Visibility.Visible : Visibility.Hidden;
                if (i >= actions.Length) continue;
                var name = ActionInfo.Of(actions[i]).Name;
                icons[i].Set(icon(actions[i]), name);
                icons[i].ToolTip = name;
            }
        }
    }
}
