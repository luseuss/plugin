using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace MR2Hub;

public sealed class GalleryPreviewConverter : IValueConverter
{
    private const int Width = 360;
    private const int Height = 200;
    private static readonly Dictionary<string, ImageSource> Previews = new(StringComparer.OrdinalIgnoreCase);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var id = value as string ?? string.Empty;
        if (Previews.TryGetValue(id, out var existing)) return existing;
        var group = new DrawingGroup();
        using (var art = group.Open())
        {
            art.PushClip(new RectangleGeometry(new Rect(0, 0, Width, Height)));
            Draw(art, id);
            art.Pop();
        }
        var preview = new DrawingImage(group);
        preview.Freeze();
        Previews[id] = preview;
        return preview;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static void Draw(DrawingContext art, string id)
    {
        switch (id.ToLowerInvariant())
        {
            case "mr2.typography":
                Background(art, "#1C2525", "#334542");
                Lettering(art);
                break;
            case "mr2.transition":
                Scene(art, "#A86B60", "#E7AF8B", "#384653", "#EBC5A6");
                art.PushClip(new RectangleGeometry(new Rect(185, 0, 175, Height)));
                Scene(art, "#37585C", "#8CA8A1", "#183B36", "#DBEEE0");
                art.Pop();
                art.DrawLine(Line("#F2F0E8"), new Point(185, 0), new Point(185, Height));
                Circle(art, 185, 100, 14, Paint("#EDEDE5"));
                Polygon(art, Paint("#37413C"), new(181, 95), new(191, 100), new(181, 105));
                break;
            case "mr2.autolayout":
                Background(art, "#222826", "#38443D");
                Layout(art);
                break;
            case "mr2.wip.studio":
            case "mr2.wipstudio":
            case "mr2.wip-studio":
                Background(art, "#252C32", "#333E46");
                Wireframe(art);
                break;
            case "mr2.motion":
                Background(art, "#20272F", "#303E4B");
                Motion(art);
                break;
            case "mr2.bokeh.native":
            case "mr2.bokehoverlay.native":
                Background(art, "#161E29", "#333C44");
                Bokeh(art, id == "mr2.bokeh.native" ? 22 : 31);
                break;
            case "mr2.atmosphere.native":
                Scene(art, "#71818E", "#CBD4C6", "#405456", "#F5ECDA");
                art.DrawRectangle(new LinearGradientBrush(ColorAt("#00445152"), ColorAt("#BEAAB9B3"), 90), null, new Rect(0, 75, Width, 110));
                art.DrawRectangle(new LinearGradientBrush(ColorAt("#00949B90"), ColorAt("#489EA59A"), 4), null, new Rect(0, 98, Width, 39));
                break;
            case "mr2.chromatic.native":
                Background(art, "#1B252A", "#384248");
                Prism(art, -9, "#B87173");
                Prism(art, 9, "#70ACB5");
                Prism(art, 0, "#E8E5DB");
                break;
            case "mr2.impactshake.native":
                Background(art, "#282831", "#48404A");
                Prism(art, -24, "#506B79");
                Prism(art, 17, "#795460");
                Prism(art, 0, "#EEE3D8");
                break;
            case "mr2.duotone.native":
                Scene(art, "#353857", "#CD99A3", "#35314D", "#F3BE9C");
                break;
            case "mr2.vignette.native":
                Scene(art, "#7F8B92", "#DBBA96", "#525F55", "#F2CBA1");
                art.DrawRectangle(new RadialGradientBrush(new GradientStopCollection
                {
                    new(ColorAt("#001B201E"), 0.36),
                    new(ColorAt("#F0141817"), 1)
                }), null, new Rect(0, 0, Width, Height));
                break;
            case "mr2.pulse.native":
                Background(art, "#1B2C34", "#22363C");
                Pulse(art);
                break;
            case "mr2.shimmer":
            case "mr2.shimmer.native":
                Background(art, "#242A30", "#353D41");
                Shimmer(art, id == "mr2.shimmer.native");
                break;
            default:
                Background(art, "#2A2B2A", "#3B3D39");
                Text(art, "MR2", 35, 143, 75, "#D6D7D1");
                break;
        }
    }

    private static void Scene(DrawingContext art, string sky, string horizon, string land, string sun)
    {
        Background(art, sky, horizon);
        Circle(art, 257, 61, 22, Paint(sun));
        Polygon(art, Paint(land), new(0, 132), new(63, 79), new(105, 111), new(169, 52), new(243, 113),
            new(291, 87), new(360, 112), new(360, 200), new(0, 200));
        Polygon(art, Paint("#74303B3B"), new(0, 155), new(97, 128), new(186, 147), new(264, 119),
            new(360, 150), new(360, 200), new(0, 200));
        Polygon(art, Paint("#B2212C2D"), new(0, 167), new(78, 145), new(171, 176), new(295, 146),
            new(360, 170), new(360, 200), new(0, 200));
    }

    private static void Lettering(DrawingContext art)
    {
        Text(art, "MOTION", 54, 58, 59, "#46736A");
        Text(art, "MOTION", 54, 72, 59, "#739B8D");
        Text(art, "MOTION", 54, 86, 59, "#EBEDE0");
        art.DrawLine(Line("#8CBBB0"), new Point(58, 153), new Point(297, 153));
    }

    private static void Layout(DrawingContext art)
    {
        var colors = new[] { "#EBD9BF", "#B8CBB7", "#728B85", "#A7B9AA" };
        for (var i = 0; i < 12; i++)
        {
            var x = 72 + i % 4 * 56;
            var y = 32 + i / 4 * 49;
            art.DrawRoundedRectangle(Paint(colors[i % colors.Length]), null, new Rect(x, y, 48, 41), 4, 4);
        }
    }

    private static void Wireframe(DrawingContext art)
    {
        var stroke = Line("#A6C5C2");
        Point[] vertices = [new(59, 64), new(149, 47), new(192, 115), new(100, 134), new(133, 88), new(246, 67), new(299, 134), new(184, 155)];
        for (var i = 0; i < 4; i++)
        {
            var next = (i + 1) % 4;
            art.DrawLine(stroke, vertices[i], vertices[next]);
            art.DrawLine(stroke, vertices[i + 4], vertices[next + 4]);
            art.DrawLine(stroke, vertices[i], vertices[i + 4]);
            Circle(art, vertices[i].X, vertices[i].Y, 3, Paint("#E2E6DE"));
            Circle(art, vertices[i + 4].X, vertices[i + 4].Y, 3, Paint("#E2E6DE"));
        }
    }

    private static void Motion(DrawingContext art)
    {
        var curve = new StreamGeometry();
        using (var path = curve.Open())
        {
            path.BeginFigure(new Point(47, 150), false, false);
            path.BezierTo(new Point(150, 150), new Point(204, 54), new Point(313, 54), true, false);
        }
        art.DrawLine(Line("#687874"), new Point(47, 150), new Point(313, 150));
        art.DrawGeometry(null, Line("#E1EDDB", 3), curve);
        Circle(art, 47, 150, 6, Paint("#E1EDDB"));
        Circle(art, 313, 54, 6, Paint("#E1EDDB"));
    }

    private static void Bokeh(DrawingContext art, int count)
    {
        var random = new Random(24);
        string[] colors = ["#C8EBC184", "#A2CF886D", "#92A1C1BA", "#B0DAC9BB"];
        for (var i = 0; i < count; i++)
        {
            var x = random.Next(0, Width);
            var y = random.Next(0, Height);
            var radius = random.Next(4, 25);
            var color = ColorAt(colors[i % colors.Length]);
            var clear = Color.FromArgb(0, color.R, color.G, color.B);
            Circle(art, x, y, radius * 1.23, new RadialGradientBrush(color, clear));
            Circle(art, x, y, radius * 0.7, new SolidColorBrush(Color.FromArgb((byte)(color.A / 2), color.R, color.G, color.B)));
        }
    }

    private static void Prism(DrawingContext art, double offset, string color)
    {
        var outline = new StreamGeometry();
        using (var path = outline.Open())
        {
            path.BeginFigure(new Point(181 + offset, 36), false, true);
            path.LineTo(new Point(267 + offset, 153), true, false);
            path.LineTo(new Point(95 + offset, 153), true, false);
        }
        art.DrawGeometry(null, Line(color, 3), outline);
    }

    private static void Pulse(DrawingContext art)
    {
        for (var i = 0; i < 4; i++)
        {
            var radius = 18 + i * 19;
            art.DrawEllipse(null, Line(i == 0 ? "#DBE6CC" : "#6D9C95", 2), new Point(180, 101), radius * 1.18, radius);
        }
        Circle(art, 180, 101, 8, Paint("#E9EFDA"));
    }

    private static void Shimmer(DrawingContext art, bool native)
    {
        var objectFill = new LinearGradientBrush(ColorAt(native ? "#6C8790" : "#9F997E"), ColorAt("#252D30"), 90);
        art.DrawRoundedRectangle(objectFill, null, new Rect(51, 54, 258, 93), 12, 12);
        var sweep = new LinearGradientBrush(new GradientStopCollection
        {
            new(ColorAt("#00FFF2D9"), 0), new(ColorAt("#E8F5EAD4"), 0.52), new(ColorAt("#00FFF2D9"), 1)
        }, 12);
        Polygon(art, sweep, new(139, 54), new(234, 54), new(207, 147), new(112, 147));
    }

    private static void Background(DrawingContext art, string first, string second) =>
        art.DrawRectangle(new LinearGradientBrush(ColorAt(first), ColorAt(second), 96), null, new Rect(0, 0, Width, Height));

    private static void Polygon(DrawingContext art, Brush brush, Point first, params Point[] rest)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(first, true, true);
            path.PolyLineTo(rest, true, false);
        }
        art.DrawGeometry(brush, null, shape);
    }

    private static void Circle(DrawingContext art, double x, double y, double radius, Brush fill) =>
        art.DrawEllipse(fill, null, new Point(x, y), radius, radius);

    private static void Text(DrawingContext art, string content, double size, double x, double y, string color)
    {
        var type = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var text = new FormattedText(content, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, type, size, Paint(color), 1);
        art.DrawText(text, new Point(x, y));
    }

    private static Color ColorAt(string code) => (Color)ColorConverter.ConvertFromString(code);
    private static SolidColorBrush Paint(string code) => new(ColorAt(code));
    private static Pen Line(string code, double thickness = 1) => new(Paint(code), thickness);
}
