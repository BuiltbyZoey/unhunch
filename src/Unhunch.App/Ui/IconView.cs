using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using Path = System.Windows.Shapes.Path;

namespace Unhunch.App;

/// <summary>
/// Shows one icon by name. It looks in the user's own Icons folder first (.png or .svg), then in the app's
/// Icons folder, so any icon can be swapped by dropping in a file with the same name.
/// Drawn icons (.svg) take the theme's text colour. Only simple shapes are understood: path and circle.
/// </summary>
internal sealed class IconView : Viewbox
{
    public static string UserFolder = "";
    private static string AppFolder => System.IO.Path.Combine(AppContext.BaseDirectory, "Icons");

    public IconView() => Stretch = Stretch.Uniform;

    public IconView(string name, double size) : this()
    {
        Width = Height = size;
        Set(name);
    }

    public void Set(string name)
    {
        // A swapped-in file might be broken. Then fall through to the next candidate.
        foreach (var folder in (string[])[UserFolder, AppFolder])
            foreach (var type in (string[])[".png", ".svg"])
                if (TryLoad(System.IO.Path.Combine(folder, name + type)) is { } found) { Child = found; return; }
        if (name != "own") Set("own"); else Child = null;
    }

    private static UIElement? TryLoad(string file)
    {
        try
        {
            if (!File.Exists(file)) return null;
            if (file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                var picture = new BitmapImage();
                picture.BeginInit();
                picture.CacheOption = BitmapCacheOption.OnLoad;   // don't keep the file locked
                picture.UriSource = new Uri(file);
                picture.DecodePixelWidth = 256;
                picture.EndInit();
                return new Image { Source = picture };
            }
            return Draw(XDocument.Load(file).Root!);
        }
        catch (Exception e) when (e is IOException or XmlException or FormatException or NotSupportedException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static Canvas Draw(XElement svg)
    {
        double Num(XElement e, string name, double other = 0) =>
            e.Attribute(name) is { } a ? double.Parse(a.Value, CultureInfo.InvariantCulture) : other;

        var box = (svg.Attribute("viewBox")?.Value ?? "0 0 48 48").Split(' ');
        var canvas = new Canvas { Width = double.Parse(box[2], CultureInfo.InvariantCulture), Height = double.Parse(box[3], CultureInfo.InvariantCulture) };
        foreach (var e in svg.Descendants())
        {
            Geometry? shape = e.Name.LocalName switch
            {
                "path" => Geometry.Parse(e.Attribute("d")!.Value),
                "circle" => new EllipseGeometry(new Point(Num(e, "cx"), Num(e, "cy")), Num(e, "r"), Num(e, "r")),
                _ => null,
            };
            if (shape is null) continue;
            var path = new Path
            {
                Data = shape, StrokeThickness = Num(svg, "stroke-width", 2.6),
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            };
            path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Text");
            canvas.Children.Add(path);
        }
        if (canvas.Children.Count == 0) throw new FormatException("No shapes found");
        return canvas;
    }
}
