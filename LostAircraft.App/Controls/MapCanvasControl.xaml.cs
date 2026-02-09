using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using LostAircraft.Core.Models;
using LostAircraft.Simulation.Models;
using LostAircraft.Core.Cases;

namespace LostAircraft.App.Controls;

public partial class MapCanvasControl : UserControl
{
	private readonly Canvas _canvas = new();

	public MapCanvasControl()
	{
		InitializeComponent();
		Content = _canvas;

		SizeChanged += (_, _) => Redraw();
		Loaded += (_, _) => Redraw();
	}

	// Dependency Properties
	public static readonly DependencyProperty HeatmapProperty =
		DependencyProperty.Register(nameof(Heatmap), typeof(HeatmapGrid), typeof(MapCanvasControl),
			new PropertyMetadata(null, (_, __) => ((MapCanvasControl)_).Redraw()));

	public HeatmapGrid? Heatmap
	{
		get => (HeatmapGrid?)GetValue(HeatmapProperty);
		set => SetValue(HeatmapProperty, value);
	}

	public static readonly DependencyProperty ResultProperty =
		DependencyProperty.Register(nameof(Result), typeof(SimResult), typeof(MapCanvasControl),
			new PropertyMetadata(null, (_, __) => ((MapCanvasControl)_).Redraw()));

	public SimResult? Result
	{
		get => (SimResult?)GetValue(ResultProperty);
		set => SetValue(ResultProperty, value);
	}

	public static readonly DependencyProperty CaseProperty =
		DependencyProperty.Register(nameof(Case), typeof(SearchCase), typeof(MapCanvasControl),
			new PropertyMetadata(null, (_, __) => ((MapCanvasControl)_).Redraw()));

	public SearchCase? Case
	{
		get => (SearchCase?)GetValue(CaseProperty);
		set => SetValue(CaseProperty, value);
	}

	public static readonly DependencyProperty ShowHeatmapProperty =
		DependencyProperty.Register(nameof(ShowHeatmap), typeof(bool), typeof(MapCanvasControl),
			new PropertyMetadata(true, (_, __) => ((MapCanvasControl)_).Redraw()));

	public bool ShowHeatmap
	{
		get => (bool)GetValue(ShowHeatmapProperty);
		set => SetValue(ShowHeatmapProperty, value);
	}

	public static readonly DependencyProperty ShowDotsProperty =
		DependencyProperty.Register(nameof(ShowDots), typeof(bool), typeof(MapCanvasControl),
			new PropertyMetadata(true, (_, __) => ((MapCanvasControl)_).Redraw()));

	public bool ShowDots
	{
		get => (bool)GetValue(ShowDotsProperty);
		set => SetValue(ShowDotsProperty, value);
	}

	private void Redraw()
	{
		_canvas.Children.Clear();

		double w = ActualWidth;
		double h = ActualHeight;
		if (w < 40 || h < 40) return;

		_canvas.Background = new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x11));

		double cx = w / 2.0;
		double cy = h / 2.0;

		// If we have no result, just draw origin marker in center
		if (Result is null)
		{
			DrawOrigin(cx, cy);
			return;
		}

		// Decide scale using heatmap if present; otherwise use endpoints spread
		double kmPerPixel = ComputeKmPerPixel(Result, Heatmap, w, h);

		// Choose a draw radius in km (based on heatmap bounds if available)
		double maxKm = 50;
		if (Heatmap is not null && ShowHeatmap)
		{
			DrawHeatmap(Heatmap, cx, cy, kmPerPixel);
			double maxAbsE = Math.Max(Math.Abs(Heatmap.MinEastKm), Math.Abs(Heatmap.MinEastKm + Heatmap.Cols * Heatmap.CellSizeKm));
			double maxAbsN = Math.Max(Math.Abs(Heatmap.MinNorthKm), Math.Abs(Heatmap.MinNorthKm + Heatmap.Rows * Heatmap.CellSizeKm));
			maxKm = Math.Max(10, Math.Max(maxAbsE, maxAbsN));
		}
		else
		{
			// fallback rough radius from points
			var pts0 = (Result.ImpactPoints is { Count: > 0 }) ? Result.ImpactPoints : Result.Endpoints;
			if (pts0.Count > 0)
			{
				double maxE = 0, maxN = 0;
				foreach (var p in pts0)
				{
					var (e, n) = ToLocalEastNorthKm(Result.Origin, p);
					maxE = Math.Max(maxE, Math.Abs(e));
					maxN = Math.Max(maxN, Math.Abs(n));
				}
				maxKm = Math.Max(10, Math.Max(maxE, maxN));
			}
		}

		// Corridor rays
		if (Case is not null)
		{
			DrawCorridor(cx, cy, kmPerPixel, maxKm, Case.IntendedCourseDeg, Case.CourseSigmaDeg);
		}


		// Points (impact preferred)
		var pts = (Result.ImpactPoints is { Count: > 0 }) ? Result.ImpactPoints : Result.Endpoints;
		if (ShowDots)
		{			
			foreach (var p in pts)
			{
				var (e, n) = ToLocalEastNorthKm(Result.Origin, p);
				double x = cx + (e / kmPerPixel);
				double y = cy - (n / kmPerPixel);

				if (x < -5 || x > w + 5 || y < -5 || y > h + 5) continue;

				var dot = new Ellipse
				{
					Width = 2,
					Height = 2,
					Fill = Brushes.Orange,
					Opacity = 0.6,
					IsHitTestVisible = false
				};
				Canvas.SetLeft(dot, x);
				Canvas.SetTop(dot, y);
				_canvas.Children.Add(dot);
			}
		}

		// Confidence ellipse from impact points
		if (pts.Count >= 10)
		{
			var localPts = pts.Select(p => ToLocalEastNorthKm(Result.Origin, p)).ToList();
			var (mE, mN, aKm, bKm, ang) = ComputeEllipse(localPts, k: 2.0);
			DrawEllipse(cx, cy, kmPerPixel, mE, mN, aKm, bKm, ang);
		}

		// Origin last (foreground)
		DrawOrigin(cx, cy);
	}

	private void DrawOrigin(double cx, double cy)
	{
		var origin = new Ellipse
		{
			Width = 10,
			Height = 10,
			Fill = Brushes.Lime,
			IsHitTestVisible = false
		};
		Canvas.SetLeft(origin, cx - 5);
		Canvas.SetTop(origin, cy - 5);
		_canvas.Children.Add(origin);
	}

	private void DrawHeatmap(HeatmapGrid grid, double cx, double cy, double kmPerPixel)
	{
		if (grid.MaxCount <= 0) return;

		for (int r = 0; r < grid.Rows; r++)
			for (int c = 0; c < grid.Cols; c++)
			{
				int count = grid.Counts[r, c];
				if (count == 0) continue;

				double t = (double)count / grid.MaxCount;
				double opacity = 0.03 + 0.60 * Math.Pow(t, 1.2);

				double cellEast = grid.MinEastKm + (c + 0.5) * grid.CellSizeKm;
				double cellNorth = grid.MinNorthKm + (r + 0.5) * grid.CellSizeKm;

				double x = cx + (cellEast / kmPerPixel);
				double y = cy - (cellNorth / kmPerPixel);

				double sizePx = Math.Max(1.0, grid.CellSizeKm / kmPerPixel);

				var rect = new Rectangle
				{
					Width = sizePx,
					Height = sizePx,
					Fill = new SolidColorBrush(HeatColor(t)),
					Opacity = 0.85,
					IsHitTestVisible = false
				};

				Canvas.SetLeft(rect, x - sizePx / 2);
				Canvas.SetTop(rect, y - sizePx / 2);
				_canvas.Children.Add(rect);
			}
	}

	private static Color HeatColor(double t)
	{
		// clamp
		if (t < 0) t = 0;
		if (t > 1) t = 1;

		// Nonlinear boost so low values are more visible
		t = Math.Pow(t, 0.6);

		// 4-stop gradient:
		// 0.0 = dark blue
		// 0.33 = cyan
		// 0.66 = yellow
		// 1.0 = red
		return t switch
		{
		 <= 0.33 => Color.FromRgb(
				(byte)(0 + (t / 0.33) * (0 - 0)),
				(byte)(0 + (t / 0.33) * (255 - 0)),
				(byte)(128 + (t / 0.33) * (255 - 128))
			),
		 <= 0.66 => Color.FromRgb(
				(byte)(0 + ((t - 0.33) / 0.33) * (255 - 0)),
				(byte)(255 + ((t - 0.33) / 0.33) * (255 - 255)),
				(byte)(255 + ((t - 0.33) / 0.33) * (0 - 255))
			),
		 _ => Color.FromRgb(
				(byte)(255),
				(byte)(255 + ((t - 0.66) / 0.34) * (0 - 255)),
				(byte)(0)
			)
		};
	}

	private static Color Lerp(Color a, Color b, double t)
	{
		byte r = (byte)(a.R + t * (b.R - a.R));
		byte g = (byte)(a.G + t * (b.G - a.G));
		byte b2 = (byte)(a.B + t * (b.B - a.B));
		return Color.FromRgb(r, g, b2);
	}

	private static double ComputeKmPerPixel(SimResult result, HeatmapGrid? heatmap, double w, double h)
	{
		double pixelsRadius = Math.Min(w, h) * 0.45;

		// Prefer heatmap bounds (more stable than outliers)
		if (heatmap is not null)
		{
			double maxAbsE = Math.Max(Math.Abs(heatmap.MinEastKm), Math.Abs(heatmap.MinEastKm + heatmap.Cols * heatmap.CellSizeKm));
			double maxAbsN = Math.Max(Math.Abs(heatmap.MinNorthKm), Math.Abs(heatmap.MinNorthKm + heatmap.Rows * heatmap.CellSizeKm));
			double maxKm = Math.Max(maxAbsE, maxAbsN);
			return Math.Max(0.1, maxKm / pixelsRadius);
		}

		// Fallback: use points spread
		var pts = (result.ImpactPoints is { Count: > 0 }) ? result.ImpactPoints : result.Endpoints;
		if (pts.Count == 0) return 1;

		double maxE = 0, maxN = 0;
		foreach (var p in pts)
		{
			var (e, n) = ToLocalEastNorthKm(result.Origin, p);
			maxE = Math.Max(maxE, Math.Abs(e));
			maxN = Math.Max(maxN, Math.Abs(n));
		}

		double maxKm2 = Math.Max(maxE, maxN);
		return Math.Max(0.1, maxKm2 / pixelsRadius);
	}

	private static (double eastKm, double northKm) ToLocalEastNorthKm(GeoCoordinate origin, GeoCoordinate p)
	{
		const double kmPerDegLat = 110.574;
		double kmPerDegLon = 111.320 * Math.Cos(origin.Latitude * Math.PI / 180.0);

		double dLat = p.Latitude - origin.Latitude;
		double dLon = p.Longitude - origin.Longitude;

		double north = dLat * kmPerDegLat;
		double east = dLon * kmPerDegLon;
		return (east, north);
	}

	private void DrawCorridor(double cx, double cy, double kmPerPixel, double maxKm, double courseDeg, double sigmaDeg)
	{
		DrawRay(cx, cy, kmPerPixel, maxKm, courseDeg - sigmaDeg);
		DrawRay(cx, cy, kmPerPixel, maxKm, courseDeg + sigmaDeg);
	}

	/*
	private void DrawRay(double cx, double cy, double kmPerPixel, double maxKm, double bearingDeg)
	{
		var (e, n) = LostAircraft.Simulation.Geo.GeoMath.ToEastNorth(bearingDeg, maxKm);
		double x2 = cx + (e / kmPerPixel);
		double y2 = cy - (n / kmPerPixel);

		var line = new Line
		{
			X1 = cx,
			Y1 = cy,
			X2 = x2,
			Y2 = y2,
			Stroke = Brushes.DimGray,
			StrokeThickness = 1,
			Opacity = 0.35,
			IsHitTestVisible = false
		};
		_canvas.Children.Add(line);
	}
	*/

	private void DrawRay(double cx, double cy, double kmPerPixel, double maxKm, double bearingDeg)
	{
		double rad = bearingDeg * Math.PI / 180.0;
		double dx = Math.Sin(rad) * (maxKm / kmPerPixel);
		double dy = -Math.Cos(rad) * (maxKm / kmPerPixel);
		var line = new Line
		{
			X1 = cx, Y1 = cy, X2 = cx + dx, Y2 = cy + dy,
			Stroke = Brushes.DimGray,
			StrokeThickness = 1,
			Opacity = 0.7,
			IsHitTestVisible = false
		};
		_canvas.Children.Add(line);
	}

	private static (double meanE, double meanN, double aKm, double bKm, double angleRad)
		ComputeEllipse(IReadOnlyList<(double e, double n)> pts, double k = 2.0)
	{
		double meanE = pts.Average(p => p.e);
		double meanN = pts.Average(p => p.n);

		double sxx = 0, syy = 0, sxy = 0;
		foreach (var (e, n) in pts)
		{
			double x = e - meanE;
			double y = n - meanN;
			sxx += x * x;
			syy += y * y;
			sxy += x * y;
		}
		double denom = Math.Max(1, pts.Count - 1);
		sxx /= denom; syy /= denom; sxy /= denom;

		double tr = sxx + syy;
		double det = sxx * syy - sxy * sxy;
		double disc = Math.Sqrt(Math.Max(0, tr * tr / 4.0 - det));

		double l1 = tr / 2.0 + disc; // major variance
		double l2 = tr / 2.0 - disc; // minor variance

		double angle = 0.5 * Math.Atan2(2 * sxy, sxx - syy);

		double a = k * Math.Sqrt(Math.Max(0, l1));
		double b = k * Math.Sqrt(Math.Max(0, l2));

		return (meanE, meanN, a, b, angle);
	}

	private void DrawEllipse(double cx, double cy, double kmPerPixel, double meanE, double meanN, double aKm, double bKm, double angleRad)
	{
		// Center in pixels
		double x = cx + (meanE / kmPerPixel);
		double y = cy - (meanN / kmPerPixel);

		var ellipse = new Ellipse
		{
			Width = Math.Max(1, (aKm * 2) / kmPerPixel),
			Height = Math.Max(1, (bKm * 2) / kmPerPixel),
			Stroke = Brushes.LightGray,
			StrokeThickness = 1,
			Opacity = 0.65,
			IsHitTestVisible = false
		};

		Canvas.SetLeft(ellipse, x - ellipse.Width / 2);
		Canvas.SetTop(ellipse, y - ellipse.Height / 2);

		ellipse.RenderTransform = new RotateTransform(angleRad * 180.0 / Math.PI, ellipse.Width / 2, ellipse.Height / 2);

		_canvas.Children.Add(ellipse);

		// Draw ellipse center marker
		var center = new Ellipse
		{
			Width = 6,
			Height = 6,
			Fill = Brushes.LightGray,
			Opacity = 0.9,
			IsHitTestVisible = false
		};
		Canvas.SetLeft(center, x - 3);
		Canvas.SetTop(center, y - 3);
		_canvas.Children.Add(center);
	}
}
