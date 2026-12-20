// 3D-Darstellung der Uhr mit WPF (System.Windows.Media.Media3D): Die Uhr besteht aus Dreiecksnetzen
// (Meshes), Materialien und Lichtern, die in einem Viewport3D gezeigt werden.
// Enthalten: MeshBuilder (Baukasten für Netze), AnalogClock3D (Zeigeruhr) und DigitalSlab3D (Ziffernplatte).
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace ClockNotes;

/// <summary>Kleine Hilfsklasse zum Aufbauen von Netzen (Flächen, Scheiben, Zylinder, Quader).</summary>
internal sealed class MeshBuilder
{
    /// <summary>Das entstehende Netz (Eckpunkte, Normalen, Texturkoordinaten, Dreiecke).</summary>
    public MeshGeometry3D Mesh { get; } = new();

    /// <summary>Fügt einen Eckpunkt mit Normale (Richtung der Fläche für die Beleuchtung) und optionalen Texturkoordinaten hinzu.</summary>
    private void Vertex(Point3D p, Vector3D n, Point? uv = null)
    {
        Mesh.Positions.Add(p);
        Mesh.Normals.Add(n);
        if (uv is { } t)
        {
            Mesh.TextureCoordinates.Add(t);
        }
    }

    /// <summary>Fügt ein Dreieck aus drei Eckpunkt-Nummern hinzu. Die Reihenfolge bestimmt die Vorderseite.</summary>
    private void Triangle(int a, int b, int c)
    {
        Mesh.TriangleIndices.Add(a);
        Mesh.TriangleIndices.Add(b);
        Mesh.TriangleIndices.Add(c);
    }

    /// <summary>Viereck; die Ecken stehen von außen gesehen gegen den Uhrzeigersinn.</summary>
    public void Quad(Point3D p0, Point3D p1, Point3D p2, Point3D p3, Vector3D normal, bool uv = false)
    {
        // Nummer des ersten neuen Eckpunkts merken; die Dreiecke verweisen darauf. Die Texturkoordinaten (uv)
        // legen ein Bild über das Viereck: (0,0) oben links, (1,1) unten rechts.
        var i = Mesh.Positions.Count;
        Vertex(p0, normal, uv ? new Point(0, 1) : null);
        Vertex(p1, normal, uv ? new Point(1, 1) : null);
        Vertex(p2, normal, uv ? new Point(1, 0) : null);
        Vertex(p3, normal, uv ? new Point(0, 0) : null);
        // Ein Viereck besteht aus zwei Dreiecken.
        Triangle(i, i + 1, i + 2);
        Triangle(i, i + 2, i + 3);
    }

    /// <summary>Scheibe in der XY-Ebene bei <paramref name="z"/>, mit Texturkoordinaten über den ganzen Durchmesser.</summary>
    public void Disc(double radius, double z, int segments)
    {
        // Mittelpunkt, dann ein Kreis aus Randpunkten; jedes Dreieck verbindet den Mittelpunkt mit zwei Nachbarpunkten (Tortenstücke).
        var center = Mesh.Positions.Count;
        Vertex(new Point3D(0, 0, z), new Vector3D(0, 0, 1), new Point(0.5, 0.5));
        for (var i = 0; i <= segments; i++)
        {
            // Winkel des Randpunkts; die Texturkoordinate bildet den Kreis auf das Quadrat 0..1 ab (y gespiegelt).
            var a = 2 * Math.PI * i / segments;
            Vertex(new Point3D(radius * Math.Cos(a), radius * Math.Sin(a), z), new Vector3D(0, 0, 1),
                new Point(0.5 + 0.5 * Math.Cos(a), 0.5 - 0.5 * Math.Sin(a)));
        }
        for (var i = 0; i < segments; i++)
        {
            Triangle(center, center + 1 + i, center + 2 + i);
        }
    }

    /// <summary>Ring in der XY-Ebene (Blende), Blick von +Z.</summary>
    public void Ring(double inner, double outer, double z, int segments)
    {
        // Alle Flächen der Blende zeigen zum Betrachter (+Z). Jeder Ringabschnitt ist ein Viereck zwischen Innen- und Außenradius.
        var n = new Vector3D(0, 0, 1);
        for (var i = 0; i < segments; i++)
        {
            double a = 2 * Math.PI * i / segments, b = 2 * Math.PI * (i + 1) / segments;
            var k = Mesh.Positions.Count;
            Vertex(new Point3D(inner * Math.Cos(a), inner * Math.Sin(a), z), n);
            Vertex(new Point3D(outer * Math.Cos(a), outer * Math.Sin(a), z), n);
            Vertex(new Point3D(outer * Math.Cos(b), outer * Math.Sin(b), z), n);
            Vertex(new Point3D(inner * Math.Cos(b), inner * Math.Sin(b), z), n);
            Triangle(k, k + 1, k + 2);
            Triangle(k, k + 2, k + 3);
        }
    }

    /// <summary>Zylindermantel zwischen <paramref name="zFront"/> und <paramref name="zBack"/>; innen = Normalen nach innen.</summary>
    public void Wall(double radius, double zFront, double zBack, int segments, bool inward = false)
    {
        for (var i = 0; i < segments; i++)
        {
            double a = 2 * Math.PI * i / segments, b = 2 * Math.PI * (i + 1) / segments;
            // Vier Ecken eines Mantelabschnitts: vorn (f) und hinten (b) jeweils beim Winkel a und b.
            var fa = new Point3D(radius * Math.Cos(a), radius * Math.Sin(a), zFront);
            var ba = new Point3D(fa.X, fa.Y, zBack);
            var fb = new Point3D(radius * Math.Cos(b), radius * Math.Sin(b), zFront);
            var bb = new Point3D(fb.X, fb.Y, zBack);
            // Die Normale zeigt vom Mittelpunkt des Abschnitts radial nach außen.
            var mid = (a + b) / 2;
            var n = new Vector3D(Math.Cos(mid), Math.Sin(mid), 0);
            // Innenwand (z. B. Gehäuse von innen): Normale umdrehen und Eckenreihenfolge spiegeln.
            if (inward)
            {
                Quad(fb, bb, ba, fa, -n);
            }
            else
            {
                Quad(fa, ba, bb, fb, n);
            }
        }
    }

    /// <summary>
    /// Dreht ein Profil (Radius, Höhe) um die Z-Achse. Das Profil läuft von außen nach innen;
    /// die Normalen werden an den Knickstellen gemittelt, damit gerundete Kanten glatt glänzen.
    /// </summary>
    public void Revolve(IReadOnlyList<(double R, double Z)> profile, int segments)
    {
        // 1. Für jeden Profilpunkt die Normale bestimmen: Mittel der Normalen der beiden angrenzenden Strecken.
        //    So entstehen an den gerundeten Kanten glatte Übergänge statt sichtbarer Knicke.
        var normals = new (double Nr, double Nz)[profile.Count];
        for (var i = 0; i < profile.Count; i++)
        {
            double nr = 0, nz = 0;
            foreach (var (a, b) in new[] { (i - 1, i), (i, i + 1) })
            {
                if (a < 0 || b >= profile.Count)
                {
                    continue;
                }
                // Strecke zwischen zwei Profilpunkten; die Normale steht senkrecht dazu (Drehung um 90°).
                double dr = profile[b].R - profile[a].R, dz = profile[b].Z - profile[a].Z;
                var len = Math.Sqrt(dr * dr + dz * dz);
                nr += dz / len;
                nz += -dr / len;
            }
            // Auf Länge 1 bringen; ohne Richtung (Länge 0) gilt „nach oben“.
            var l = Math.Sqrt(nr * nr + nz * nz);
            normals[i] = l > 0 ? (nr / l, nz / l) : (0, 1);
        }

        // 2. Das Profil in Segmenten um die Z-Achse drehen: pro Profilstrecke und Segment ein Viereck.
        for (var k = 0; k < segments; k++)
        {
            double a = 2 * Math.PI * k / segments, b = 2 * Math.PI * (k + 1) / segments;
            for (var i = 0; i + 1 < profile.Count; i++)
            {
                var start = Mesh.Positions.Count;
                // Vier Ecken des Vierecks (Radius, Höhe, Winkel, Nummer des Profilpunkts für die Normale).
                (double R, double Z, double Ang, int Idx)[] corners =
                    [(profile[i].R, profile[i].Z, a, i), (profile[i + 1].R, profile[i + 1].Z, a, i + 1),
                     (profile[i + 1].R, profile[i + 1].Z, b, i + 1), (profile[i].R, profile[i].Z, b, i)];
                foreach (var c in corners)
                {
                    Vertex(new Point3D(c.R * Math.Cos(c.Ang), c.R * Math.Sin(c.Ang), c.Z),
                        new Vector3D(normals[c.Idx].Nr * Math.Cos(c.Ang), normals[c.Idx].Nr * Math.Sin(c.Ang), normals[c.Idx].Nz));
                }
                Triangle(start, start + 1, start + 2);
                Triangle(start, start + 2, start + 3);
            }
        }
    }

    /// <summary>Quader zwischen zwei gegenüberliegenden Ecken; jede der sechs Seiten ist ein Viereck mit nach außen zeigender Normale.</summary>
    public void Box(double x0, double y0, double z0, double x1, double y1, double z1)
    {
        Quad(new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1), new(0, 0, 1));
        Quad(new(x0, y0, z0), new(x0, y1, z0), new(x1, y1, z0), new(x1, y0, z0), new(0, 0, -1));
        Quad(new(x1, y0, z1), new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), new(1, 0, 0));
        Quad(new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), new(x0, y1, z0), new(-1, 0, 0));
        Quad(new(x0, y1, z1), new(x1, y1, z1), new(x1, y1, z0), new(x0, y1, z0), new(0, 1, 0));
        Quad(new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1), new(0, -1, 0));
    }
}

/// <summary>Analoguhr als echtes 3D-Modell: Metallgehäuse mit Blende, vertieftes Zifferblatt, Zeiger mit Höhe.</summary>
public sealed class AnalogClock3D
{
    // Maße der Uhr in Modelleinheiten: Radius des Zifferblatts, Tiefe des Gehäuses, Höhe (Z) des vertieften Zifferblatts.
    private const double FaceRadius = 0.9;
    private const double Depth = 0.55;
    private const double FaceZ = -0.16;

    // Drehwinkel der drei Zeiger um die Z-Achse; Änderungen wirken sofort auf das Modell.
    private readonly AxisAngleRotation3D _hour = new(new Vector3D(0, 0, 1), 0);
    private readonly AxisAngleRotation3D _minute = new(new Vector3D(0, 0, 1), 0);
    private readonly AxisAngleRotation3D _second = new(new Vector3D(0, 0, 1), 0);
    // Wurzel des Uhrenmodells; die Sekundenzeiger werden zum Ausblenden entfernt und wieder hinzugefügt.
    private readonly Model3DGroup _root = new();
    private readonly GeometryModel3D _secondModel;
    private readonly GeometryModel3D _secondShadow;
    private bool _secondVisible = true;
    // Pinsel mit dem gerenderten Zifferblatt-Bild und das Datum, für das es gezeichnet wurde (Datumsfenster).
    private readonly ImageBrush _faceBrush = new() { Stretch = Stretch.Fill };
    private DateTime _lastDate;

    /// <summary>Das fertige 3D-Element; wird in das Hauptfenster eingebaut.</summary>
    public Viewport3D View { get; }

    /// <summary>Baut die Uhr: Gehäuse, Zifferblatt, Zeiger samt Schatten, Nabe, Beleuchtung und Kamera.</summary>
    /// <param name="size">Kantenlänge der Darstellung in Bildschirmpunkten.</param>
    public AnalogClock3D(double size)
    {
        // Materialien: Stahl für das Gehäuse, dunkel, weiß für Zeiger, rot für Sekundenzeiger und Nabe (Zahl = Glanz).
        var steel = MaterialOf(Color.FromRgb(0x9A, 0xA4, 0xB2), 70);
        var dark = MaterialOf(Color.FromRgb(0x2A, 0x31, 0x3D), 30);
        var white = MaterialOf(Color.FromRgb(0xF2, 0xF5, 0xF9), 40);
        var red = MaterialOf(Color.FromRgb(0xEF, 0x44, 0x44), 60);

        var body = new MeshBuilder();
        // Profil von außen hinten über die gewölbte Blende bis zum Zifferblatt-Rand.
        body.Revolve(
        [
            (1.000, -Depth), (1.000, -0.12), (0.996, -0.05), (0.982, -0.01), (0.955, 0.020),
            (0.925, 0.032), (0.900, 0.018), (0.885, -0.020), (0.880, -0.07), (0.880, FaceZ),
        ], 96);
        body.Disc(1.0, -Depth, 72);
        _root.Children.Add(new GeometryModel3D(body.Mesh, steel) { BackMaterial = steel });

        var face = new MeshBuilder();
        face.Disc(FaceRadius, FaceZ, 72);
        // Zifferblatt als Bild zeichnen (inklusive Datumsfenster) und als Textur auf die Scheibe legen.
        _lastDate = DateTime.Today;
        _faceBrush.ImageSource = RenderFace(512, _lastDate);
        var faceMaterial = new DiffuseMaterial(_faceBrush);
        _root.Children.Add(new GeometryModel3D(face.Mesh, faceMaterial));

        // Schatten der Zeiger auf dem Zifferblatt: gleiche Drehung, aber versetzt und halbtransparent.
        var shadow = new DiffuseMaterial(new SolidColorBrush(Color.FromArgb(0x70, 0, 0, 0)));
        var shadowOffset = new TranslateTransform3D(0.045, -0.06, 0);
        _root.Children.Add(Hand(0.50, 0.075, 0.10, FaceZ + 0.003, FaceZ + 0.004, shadow, _hour, shadowOffset));
        _root.Children.Add(Hand(0.78, 0.052, 0.12, FaceZ + 0.003, FaceZ + 0.004, shadow, _minute, shadowOffset));
        _secondShadow = Hand(0.84, 0.022, 0.20, FaceZ + 0.003, FaceZ + 0.004, shadow, _second, shadowOffset);
        _root.Children.Add(_secondShadow);

        // Zeiger stehen in gestaffelten Höhen deutlich über dem vertieften Zifferblatt.
        _root.Children.Add(Hand(0.50, 0.080, 0.10, -0.115, -0.075, white, _hour));
        _root.Children.Add(Hand(0.78, 0.055, 0.12, -0.070, -0.030, white, _minute));
        _secondModel = Hand(0.84, 0.022, 0.20, -0.025, 0.000, red, _second);
        _root.Children.Add(_secondModel);

        // Nabe in der Mitte, in der die Zeiger befestigt sind.
        var hub = new MeshBuilder();
        hub.Wall(0.07, 0.035, -0.115, 24);
        hub.Disc(0.07, 0.035, 24);
        _root.Children.Add(new GeometryModel3D(hub.Mesh, red) { BackMaterial = red });

        // Beleuchtung: gedämpftes Umgebungslicht, helles Hauptlicht von oben rechts, schwaches bläuliches Gegenlicht.
        var lights = new Model3DGroup();
        lights.Children.Add(new AmbientLight(Color.FromRgb(0x5A, 0x5A, 0x60)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(0xFF, 0xFA, 0xF0), new Vector3D(0.55, -0.65, -0.8)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(0x30, 0x40, 0x60), new Vector3D(-0.7, 0.5, -0.3)));

        var scene = new Model3DGroup();
        scene.Children.Add(_root);
        scene.Children.Add(lights);

        // Perspektivische Kamera vor der Uhr; der Schatten-Effekt hebt die Uhr vom Hintergrund ab.
        View = new Viewport3D
        {
            Width = size, Height = size, IsHitTestVisible = false, ClipToBounds = false,
            Camera = new PerspectiveCamera(new Point3D(0, 0, 3.1), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 38),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 16, ShadowDepth = 9, Direction = 300, Opacity = 0.65, Color = Colors.Black,
            },
        };
        View.Children.Add(new ModelVisual3D { Content = scene });
    }

    /// <summary>
    /// Stellt die Zeiger auf die angegebene Zeit. Wird von einem Zeitgeber aufgerufen.
    /// </summary>
    /// <param name="now">Aktuelle Zeit.</param>
    /// <param name="showSeconds">Sekundenzeiger anzeigen?</param>
    public void Update(DateTime now, bool showSeconds)
    {
        if (now.Date != _lastDate)
        {
            _lastDate = now.Date;
            _faceBrush.ImageSource = RenderFace(512, _lastDate); // Datumsfenster neu zeichnen
        }
        // Winkel in Grad, negativ = im Uhrzeigersinn (Blick von +Z). Stunde: 30° je Stunde plus 0,5° je Minute;
        // Minute: 6° je Minute plus 0,1° je Sekunde; Sekunde: 6° je Sekunde. Die feinen Anteile lassen die Zeiger gleiten.
        _hour.Angle = -(now.Hour % 12 * 30 + now.Minute * 0.5);
        _minute.Angle = -(now.Minute * 6 + now.Second * 0.1);
        _second.Angle = -(now.Second * 6);
        // Sekundenzeiger und sein Schatten ein- oder ausblenden, indem sie dem Modell hinzugefügt oder entnommen werden.
        if (_secondVisible != showSeconds)
        {
            _secondVisible = showSeconds;
            if (showSeconds)
            {
                _root.Children.Add(_secondShadow);
                _root.Children.Add(_secondModel);
            }
            else
            {
                _root.Children.Remove(_secondShadow);
                _root.Children.Remove(_secondModel);
            }
        }
    }

    /// <summary>
    /// Baut einen Zeiger als flachen Quader, der nach oben (+Y) zeigt, und dreht ihn über <paramref name="rotation"/>.
    /// </summary>
    /// <param name="length">Länge von der Mitte bis zur Spitze.</param>
    /// <param name="width">Breite.</param>
    /// <param name="tail">Länge des kurzen Gegenstücks hinter der Mitte.</param>
    /// <param name="z0">Untere Höhe.</param>
    /// <param name="z1">Obere Höhe.</param>
    /// <param name="material">Material des Zeigers.</param>
    /// <param name="rotation">Drehung um die Mitte (der Zeigerwinkel).</param>
    /// <param name="after">Zusätzliche Verschiebung nach der Drehung (für den Schatten).</param>
    private static GeometryModel3D Hand(double length, double width, double tail, double z0, double z1,
        Material material, AxisAngleRotation3D rotation, Transform3D? after = null)
    {
        var mesh = new MeshBuilder();
        mesh.Box(-width / 2, -tail, z0, width / 2, length, z1);
        var transform = new Transform3DGroup();
        transform.Children.Add(new RotateTransform3D(rotation));
        if (after != null)
        {
            transform.Children.Add(after);
        }
        return new GeometryModel3D(mesh.Mesh, material) { Transform = transform };
    }

    /// <summary>Material aus Grundfarbe (matt) und weißem Glanzlicht; je größer <paramref name="shininess"/>, desto enger der Glanz.</summary>
    private static Material MaterialOf(Color color, double shininess)
    {
        var group = new MaterialGroup();
        group.Children.Add(new DiffuseMaterial(new SolidColorBrush(color)));
        group.Children.Add(new SpecularMaterial(Brushes.White, shininess));
        return group;
    }

    /// <summary>Zeichnet das Zifferblatt (Verlauf, Striche, Ziffern) als Bild für die Textur.</summary>
    private static ImageSource RenderFace(int px, DateTime date)
    {
        // Das Zifferblatt wird zuerst als normales 2D-Bild gezeichnet (Canvas) und dann als Textur auf die Scheibe gelegt.
        var canvas = new Canvas { Width = px, Height = px };
        double c = px / 2.0, r = px / 2.0 - 2;
        var disc = new Ellipse
        {
            Width = 2 * r, Height = 2 * r,
            Fill = new RadialGradientBrush(Color.FromRgb(0x44, 0x52, 0x66), Color.FromRgb(0x16, 0x1D, 0x29)),
        };
        Canvas.SetLeft(disc, c - r);
        Canvas.SetTop(disc, c - r);
        canvas.Children.Add(disc);

        // 60 Striche; jeder fünfte (Stunde) länger und dicker. Sinus/Kosinus rechnen den Winkel in Bildpunkte um (0° = oben).
        for (var i = 0; i < 60; i++)
        {
            var hour = i % 5 == 0;
            var a = i * 6 * Math.PI / 180;
            var len = hour ? px * 0.055 : px * 0.022;
            canvas.Children.Add(new Line
            {
                X1 = c + Math.Sin(a) * (r - px * 0.02), Y1 = c - Math.Cos(a) * (r - px * 0.02),
                X2 = c + Math.Sin(a) * (r - px * 0.02 - len), Y2 = c - Math.Cos(a) * (r - px * 0.02 - len),
                Stroke = Brushes.White, StrokeThickness = hour ? px * 0.011 : px * 0.005,
            });
        }
        // Ziffern 1–12 auf einem Kreis; Größe messen, damit jede Ziffer mittig auf ihrer Position sitzt.
        for (var h = 1; h <= 12; h++)
        {
            var a = h * 30 * Math.PI / 180;
            var t = new TextBlock
            {
                Text = h.ToString(CultureInfo.InvariantCulture), Foreground = Brushes.White,
                FontSize = px * 0.1, FontWeight = FontWeights.SemiBold,
            };
            t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(t, c + Math.Sin(a) * r * 0.74 - t.DesiredSize.Width / 2);
            Canvas.SetTop(t, c - Math.Cos(a) * r * 0.74 - t.DesiredSize.Height / 2);
            canvas.Children.Add(t);
        }

        // Datumsfenster unterhalb der Mitte (die Zeiger laufen darüber).
        var box = new Border
        {
            Width = px * 0.27, Height = px * 0.085, CornerRadius = new CornerRadius(px * 0.012),
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x10, 0x18)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x9A, 0xA4, 0xB2)), BorderThickness = new Thickness(px * 0.004),
            Child = new TextBlock
            {
                Text = date.ToString("ddd dd.MM.", CultureInfo.CurrentCulture), Foreground = Brushes.White,
                FontSize = px * 0.052, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        Canvas.SetLeft(box, c - box.Width / 2);
        Canvas.SetTop(box, c + r * 0.36);
        canvas.Children.Add(box);

        // Layout durchführen und in ein festes Bild (Bitmap) rendern; Freeze macht es threadsicher und schneller.
        canvas.Measure(new Size(px, px));
        canvas.Arrange(new Rect(0, 0, px, px));
        var bitmap = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        bitmap.Freeze();
        return bitmap;
    }
}

/// <summary>
/// Digitale Zeit auf einer gekippten 3D-Platte mit Metallrahmen und erhabenen Ziffern.
/// Die Ziffernreihe wird als Bild gerendert und von allen Schichten gemeinsam verwendet:
/// die vorderste Schicht ist hell, die dahinter ergeben abgedunkelt die Seitenflächen der Ziffern.
/// </summary>
public sealed class DigitalSlab3D
{
    // Anzahl der übereinanderliegenden Bildschichten, die zusammen erhabene Ziffern mit sichtbaren Seitenflächen ergeben.
    private const int Layers = 14;
    private const double Raise = 0.11;  // Höhe der Ziffern über der Platte
    private const double Recess = 0.16; // Tiefe der Platte hinter dem Rahmen
    private const int Scale = 3;        // Bildpunkte pro DIP für scharfe Ziffern

    // Das Ziffernbild (Pinsel) und der Schatten desselben Bilds sowie die Größe der Ziffernreihe.
    private readonly ImageBrush _brush = new() { Stretch = Stretch.Fill };
    private readonly ImageBrush _shadowBrush = new() { Stretch = Stretch.Fill, Opacity = 0.5 };
    private readonly double _rowWidth, _rowHeight;

    /// <summary>Das fertige 3D-Element; wird in das Hauptfenster eingebaut.</summary>
    public Viewport3D View { get; }

    /// <summary>Baut die Platte mit Rahmen, vertieftem Feld, Ziffern-Schichten, Licht und Kamera.</summary>
    /// <param name="rowWidth">Breite der Ziffernreihe in Bildschirmpunkten.</param>
    /// <param name="rowHeight">Höhe der Ziffernreihe in Bildschirmpunkten.</param>
    public DigitalSlab3D(double rowWidth, double rowHeight)
    {
        _rowWidth = rowWidth;
        _rowHeight = rowHeight;

        // Das Sichtfeld der WPF-Kamera gilt horizontal. Frontale Ansicht ohne Kippung: die Tiefe
        // entsteht durch den vertieften Rahmen, die erhabenen Ziffern, Licht und Schatten.
        const double distance = 3.4, fov = 40;
        // Darstellungsfläche etwas größer als die Ziffern, damit Rahmen und Schatten Platz haben. Danach werden Bildschirmpunkte
        // in Modelleinheiten umgerechnet (unit), damit die 3D-Platte genau zur Ziffernreihe passt.
        var viewportWidth = rowWidth * 1.4 + 24;
        var viewportHeight = rowHeight * 1.95 + 12;
        var unit = viewportWidth / (2 * distance * Math.Tan(fov / 2 * Math.PI / 180)); // DIP pro Einheit
        double w = rowWidth / unit, h = rowHeight / unit, d = 0.5, frame = 0.10;
        double pw = w * 1.16, ph = h * 1.45; // Platte größer als die Ziffern

        // Materialien: glänzender Metallrahmen und dunkle, leicht glänzende Platte.
        var frameMaterial = new MaterialGroup();
        frameMaterial.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(0x9A, 0xA4, 0xB2))));
        frameMaterial.Children.Add(new SpecularMaterial(Brushes.White, 70));
        var panelMaterial = new MaterialGroup();
        panelMaterial.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(0x14, 0x1B, 0x26))));
        panelMaterial.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(0x50, 0x50, 0x50)), 25));

        // Platte liegt um „Recess“ hinter dem Rahmen-Vorderrand; so wirkt sie eingelassen.
        var front = d / 2;
        var panelZ = front - Recess;
        var body = new MeshBuilder();
        // Rückwand unter der Platte und vier Rahmenleisten, die vor der Platte stehen.
        body.Box(-pw / 2 - frame, -ph / 2 - frame, -d / 2, pw / 2 + frame, ph / 2 + frame, panelZ);
        body.Box(-pw / 2 - frame, ph / 2, panelZ, pw / 2 + frame, ph / 2 + frame, front);
        body.Box(-pw / 2 - frame, -ph / 2 - frame, panelZ, pw / 2 + frame, -ph / 2, front);
        body.Box(-pw / 2 - frame, -ph / 2, panelZ, -pw / 2, ph / 2, front);
        body.Box(pw / 2, -ph / 2, panelZ, pw / 2 + frame, ph / 2, front);
        // Das Feld, auf dem die Ziffern liegen, knapp vor der Rückwand (Abstand gegen Flackern).
        var panel = new MeshBuilder();
        panel.Quad(new(-pw / 2, -ph / 2, panelZ + 0.001), new(pw / 2, -ph / 2, panelZ + 0.001),
            new(pw / 2, ph / 2, panelZ + 0.001), new(-pw / 2, ph / 2, panelZ + 0.001), new Vector3D(0, 0, 1));

        var model = new Model3DGroup();
        model.Children.Add(new GeometryModel3D(body.Mesh, frameMaterial) { BackMaterial = frameMaterial });
        model.Children.Add(new GeometryModel3D(panel.Mesh, panelMaterial));

        // Schatten der Ziffern auf der Platte: schwarze, versetzte Kopie.
        // Schatten: dasselbe Ziffernbild, schwarz gefärbt, halbtransparent und leicht nach rechts unten versetzt.
        var shadow = new MeshBuilder();
        double sx = 0.022, sy = -0.030, sz = panelZ + 0.003;
        shadow.Quad(new(-w / 2 + sx, -h / 2 + sy, sz), new(w / 2 + sx, -h / 2 + sy, sz),
            new(w / 2 + sx, h / 2 + sy, sz), new(-w / 2 + sx, h / 2 + sy, sz), new Vector3D(0, 0, 1), uv: true);
        model.Children.Add(new GeometryModel3D(shadow.Mesh, new DiffuseMaterial(_shadowBrush) { Color = Colors.Black }));

        // Von hinten nach vorn, damit die Überblendung der transparenten Ränder stimmt.
        // Ziffern-Schichten: Jede trägt das gleiche Bild in etwas größerer Höhe. Die hinteren sind dunkler; sie ergeben
        // die Seitenflächen. Die vorderste (k == Layers) ist hell und zeigt die Ziffern selbst.
        for (var k = 1; k <= Layers; k++)
        {
            var z = panelZ + 0.006 + Raise * k / Layers;
            var layer = new MeshBuilder();
            layer.Quad(new(-w / 2, -h / 2, z), new(w / 2, -h / 2, z), new(w / 2, h / 2, z), new(-w / 2, h / 2, z),
                new Vector3D(0, 0, 1), uv: true);
            // Helligkeit der Schicht: von dunkel (hinten) nach heller (vorn), leicht bläulich.
            var tone = (byte)(0x50 + 0x28 * k / Layers);
            var material = k == Layers
                ? new DiffuseMaterial(_brush)
                : new DiffuseMaterial(_brush) { Color = Color.FromRgb(tone, (byte)(tone + 8), (byte)(tone + 24)) };
            model.Children.Add(new GeometryModel3D(layer.Mesh, material));
        }

        var lights = new Model3DGroup();
        lights.Children.Add(new AmbientLight(Color.FromRgb(0x92, 0x92, 0x96)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(0xE8, 0xE4, 0xDC), new Vector3D(0.5, -0.6, -0.8)));

        var scene = new Model3DGroup();
        scene.Children.Add(model);
        scene.Children.Add(lights);

        View = new Viewport3D
        {
            Width = viewportWidth, Height = viewportHeight, IsHitTestVisible = false, ClipToBounds = false,
            Camera = new PerspectiveCamera(new Point3D(0, 0, distance), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), fov),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 16, ShadowDepth = 9, Direction = 300, Opacity = 0.65, Color = Colors.Black,
            },
        };
        View.Children.Add(new ModelVisual3D { Content = scene });
    }

    /// <summary>Rendert die Ziffernreihe neu und legt sie als Textur auf alle Schichten.</summary>
    public void Update(FrameworkElement row)
    {
        // Die Reihe hängt in keinem Fenster; ein eigener Container gibt ihr ein Layout mit fester Größe.
        var holder = new Border { Width = _rowWidth, Height = _rowHeight, Child = row };
        holder.Measure(new Size(_rowWidth, _rowHeight));
        holder.Arrange(new Rect(0, 0, _rowWidth, _rowHeight));

        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(_rowWidth * Scale), (int)Math.Ceiling(_rowHeight * Scale),
            96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        var effect = row.Effect;
        row.Effect = null; // ein Schatteneffekt würde das Bild verschmieren
        bitmap.Render(holder);
        row.Effect = effect;
        holder.Child = null;
        bitmap.Freeze();
        _brush.ImageSource = bitmap;
        _shadowBrush.ImageSource = bitmap;
    }
}
