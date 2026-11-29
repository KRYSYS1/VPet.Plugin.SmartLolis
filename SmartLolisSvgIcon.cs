using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;

namespace VPet.Plugin.SmartLolis
{
    internal static class SmartLolisSvgIcon
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

        internal static DrawingImage Read(Stream stream)
        {
            using var xml = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 262144
            });
            var root = XDocument.Load(xml).Root;
            if (root == null || root.Name != Svg + "svg") return null;
            var entries = root.Descendants().Take(257).ToList();
            if (entries.Count > 256) return null;
            if (entries.Prepend(root).Any(e => e.Attribute("transform") != null || e.Attribute("style") != null ||
                e.Attribute("clip-path") != null || e.Attribute("mask") != null || e.Attribute("filter") != null ||
                e.Name.LocalName is "style" or "use" or "image" or "text")) return null;
            var gradients = new Dictionary<string, Brush>(StringComparer.Ordinal);
            foreach (var node in entries.Where(e => e.Name == Svg + "linearGradient" || e.Name == Svg + "radialGradient"))
            {
                string id = Attr(node, "id");
                if (string.IsNullOrEmpty(id)) continue;
                bool absolute = Attr(node, "gradientUnits") == "userSpaceOnUse";
                GradientBrush brush;
                if (node.Name.LocalName == "linearGradient")
                    brush = new LinearGradientBrush { StartPoint = new Point(Num(node, "x1"), Num(node, "y1")), EndPoint = new Point(Num(node, "x2", 1), Num(node, "y2")) };
                else
                {
                    var center = new Point(Num(node, "cx", .5), Num(node, "cy", .5));
                    double radius = Num(node, "r", .5);
                    brush = new RadialGradientBrush { Center = center, GradientOrigin = new Point(Num(node, "fx", center.X), Num(node, "fy", center.Y)), RadiusX = radius, RadiusY = radius };
                }
                brush.MappingMode = absolute ? BrushMappingMode.Absolute : BrushMappingMode.RelativeToBoundingBox;
                foreach (var stop in node.Elements(Svg + "stop"))
                    if (Paint(Attr(stop, "stop-color") ?? "black", gradients) is SolidColorBrush color)
                    {
                        Color rgba = color.Color;
                        rgba.A = (byte)(rgba.A * Math.Clamp(Num(stop, "stop-opacity", 1), 0, 1));
                        brush.GradientStops.Add(new GradientStop(rgba, Math.Clamp(Num(stop, "offset"), 0, 1)));
                    }
                if (brush.GradientStops.Count > 0) gradients[id] = brush;
            }

            var group = Draw(root, "black", "none", 1, "nonzero", "butt", "miter", gradients, 0);
            if (group == null || group.Bounds.IsEmpty || group.Bounds.Width <= 0 || group.Bounds.Height <= 0) return null;
            var box = Numbers(Attr(root, "viewBox"));
            var bounds = box.Length == 4 && box[2] > 0 && box[3] > 0 ? new Rect(box[0], box[1], box[2], box[3]) : group.Bounds;
            group.ClipGeometry = new RectangleGeometry(bounds);
            var framed = new DrawingGroup();
            framed.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(bounds)));
            framed.Children.Add(group);
            var image = new DrawingImage(framed);
            image.Freeze();
            return image;
        }

        private static DrawingGroup Draw(XElement node, string fill, string stroke, double width, string rule, string cap, string join, Dictionary<string, Brush> gradients, int depth)
        {
            if (depth > 24 || node.Name.Namespace != Svg || Attr(node, "display") == "none" || Attr(node, "visibility") == "hidden") return null;
            fill = Attr(node, "fill") ?? fill;
            stroke = Attr(node, "stroke") ?? stroke;
            width = Num(node, "stroke-width", width);
            rule = Attr(node, "fill-rule") ?? rule;
            cap = Attr(node, "stroke-linecap") ?? cap;
            join = Attr(node, "stroke-linejoin") ?? join;
            var group = new DrawingGroup { Opacity = Math.Clamp(Num(node, "opacity", 1), 0, 1) };
            if (node.Name.LocalName is "g" or "svg")
            {
                foreach (var child in node.Elements())
                    if (Draw(child, fill, stroke, width, rule, cap, join, gradients, depth + 1) is DrawingGroup drawing) group.Children.Add(drawing);
                return group;
            }

            string points = Attr(node, "points");
            Geometry geometry = node.Name.LocalName switch
            {
                "path" when Attr(node, "d") is string d => Geometry.Parse((rule == "evenodd" ? "F0 " : "F1 ") + d),
                "rect" => new RectangleGeometry(new Rect(Num(node, "x"), Num(node, "y"), Num(node, "width"), Num(node, "height")), Num(node, "rx", Num(node, "ry")), Num(node, "ry", Num(node, "rx"))),
                "circle" => new EllipseGeometry(new Point(Num(node, "cx"), Num(node, "cy")), Num(node, "r"), Num(node, "r")),
                "ellipse" => new EllipseGeometry(new Point(Num(node, "cx"), Num(node, "cy")), Num(node, "rx"), Num(node, "ry")),
                "line" => new LineGeometry(new Point(Num(node, "x1"), Num(node, "y1")), new Point(Num(node, "x2"), Num(node, "y2"))),
                "polygon" or "polyline" when !string.IsNullOrWhiteSpace(points) => Geometry.Parse((rule == "evenodd" ? "F0 M" : "F1 M") + points + (node.Name.LocalName == "polygon" ? " Z" : "")),
                _ => null
            };
            if (geometry == null) return null;
            var lineCap = cap switch { "round" => PenLineCap.Round, "square" => PenLineCap.Square, _ => PenLineCap.Flat };
            var pen = width > 0 && WithOpacity(Paint(stroke, gradients), Num(node, "stroke-opacity", 1)) is Brush b ? new Pen(b, width)
            {
                StartLineCap = lineCap, EndLineCap = lineCap,
                LineJoin = join switch { "round" => PenLineJoin.Round, "bevel" => PenLineJoin.Bevel, _ => PenLineJoin.Miter }
            } : null;
            var fillBrush = WithOpacity(Paint(fill, gradients), Num(node, "fill-opacity", 1));
            if (pen == null && fillBrush == null) return null;
            group.Children.Add(new GeometryDrawing(fillBrush, pen, geometry));
            return group;
        }

        private static Brush WithOpacity(Brush brush, double opacity)
        {
            if (brush == null || opacity >= 1) return brush;
            var copy = brush.Clone();
            copy.Opacity = Math.Clamp(opacity, 0, 1);
            return copy;
        }

        private static Brush Paint(string value, Dictionary<string, Brush> gradients)
        {
            if (value.StartsWith("url(#", StringComparison.Ordinal) && value.EndsWith(')'))
                return gradients.TryGetValue(value[5..^1], out var brush) ? brush : null;
            if (value.StartsWith("url", StringComparison.OrdinalIgnoreCase) || value == "none") return null;
            if (value == "currentColor") value = "black";
            if (value.Length == 4 && value[0] == '#') value = $"#{value[1]}{value[1]}{value[2]}{value[2]}{value[3]}{value[3]}";
            if (value.Length == 5 && value[0] == '#') value = $"#{value[4]}{value[4]}{value[1]}{value[1]}{value[2]}{value[2]}{value[3]}{value[3]}";
            else if (value.Length == 9 && value[0] == '#') value = "#" + value[7..] + value[1..7];
            if (value.Length == 0 || !(value[0] == '#' ? value.Skip(1).All(Uri.IsHexDigit) : value.All(char.IsAsciiLetter))) return null;
            try { return ColorConverter.ConvertFromString(value) is Color color ? new SolidColorBrush(color) : null; }
            catch (FormatException) { return null; }
        }

        private static string Attr(XElement node, string name) => ((string)node.Attribute(name))?.Trim();
        private static double Num(XElement node, string name, double fallback = 0) => Attr(node, name) is string value ? Number(value) : fallback;
        private static double[] Numbers(string value) => (value ?? "").Split(new[] { ' ', ',', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(Number).ToArray();
        private static double Number(string value)
        {
            bool percent = value.EndsWith('%');
            if (percent) value = value[..^1];
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) || !double.IsFinite(result) || Math.Abs(result) > 1000000)
                throw new FormatException("Invalid SVG number.");
            return percent ? result / 100 : result;
        }
    }
}
