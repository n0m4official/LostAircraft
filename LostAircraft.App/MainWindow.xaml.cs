using LostAircraft.Core.Cases;
using LostAircraft.Core.Models;
using LostAircraft.Simulation.Engine;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace LostAircraft.App;

public partial class MainWindow : Window
{
	public MainWindow()
	{
		InitializeComponent();
		Loaded += (_, _) => DrawOriginOnly();
		SizeChanged += (_, _) => DrawOriginOnly();
	}

	private void RunSimulation_Click(object sender, RoutedEventArgs e)
	{
		var sc = _currentCase;

		var settings = new SimulationSettings
		{
			ParticleCount = (int)ParticlesSlider.Value,
			TimeStepSeconds = 60
		};

		StatusText.Text = "Running...";
		var engine = new SimulationEngine();
		var result = engine.Run(sc, settings);

		DrawResult(result, sc);
		StatusText.Text = $"Done. Endpoints: {result.Endpoints.Count:n0}";
	}

	private void SaveCase_Click(object sender, RoutedEventArgs e)
	{
		var dlg = new Microsoft.Win32.SaveFileDialog
		{
			Filter = "Case JSON (*.json)|*.json",
			FileName = "case.json"
		};
		if (dlg.ShowDialog() != true) return;

		var repo = new LostAircraft.Infrastructure.Persistence.CaseRepository();
		repo.Save(dlg.FileName, _currentCase);
		StatusText.Text = "Saved case.";
	}

	private void LoadCase_Click(object sender, RoutedEventArgs e)
	{
		var dlg = new Microsoft.Win32.OpenFileDialog
		{
			Filter = "Case JSON (*.json)|*.json"
		};
		if (dlg.ShowDialog() != true) return;

		var repo = new LostAircraft.Infrastructure.Persistence.CaseRepository();
		_currentCase = repo.Load(dlg.FileName);

		// (Optional) sync sliders to loaded case:
		EnduranceSlider.Value = _currentCase.EnduranceHours;
		WindSlider.Value = _currentCase.WindSpeedKmh;

		StatusText.Text = $"Loaded case: {_currentCase.Name}";
		DrawOriginOnly();
	}


	private void DrawOriginOnly()
	{
		MapCanvas.Children.Clear();

		var (cx, cy) = (MapCanvas.ActualWidth / 2.0, MapCanvas.ActualHeight / 2.0);

		// Origin marker
		var origin = new Ellipse { Width = 10, Height = 10, Fill = Brushes.Lime };
		Canvas.SetLeft(origin, cx - 5);
		Canvas.SetTop(origin, cy - 5);
		MapCanvas.Children.Add(origin);

		// A faint “initial uncertainty” ring (purely visual placeholder)
		var ring = new Ellipse
		{
			Width = 240,
			Height = 240,
			Stroke = Brushes.Gray,
			StrokeThickness = 1,
			Opacity = 0.4
		};
		Canvas.SetLeft(ring, cx - 120);
		Canvas.SetTop(ring, cy - 120);
		MapCanvas.Children.Add(ring);
	}

	private void DrawResult(LostAircraft.Simulation.Models.SimResult result, SearchCase sc)
	{
		MapCanvas.Children.Clear();

		double w = MapCanvas.ActualWidth;
		double h = MapCanvas.ActualHeight;
		if (w < 50 || h < 50) return;

		double cx = w / 2.0;
		double cy = h / 2.0;

		// Map scale: how many km per pixel (tweakable)
		// We set scale based on max possible distance roughly:
		double maxAircraftKm = sc.CruiseSpeedKmh * sc.EnduranceHours;
		double maxWindKm = sc.WindSpeedKmh * sc.EnduranceHours;
		double maxKm = maxAircraftKm + maxWindKm;

		// Fit into canvas with margin
		double pixelsRadius = Math.Min(w, h) * 0.45;
		double kmPerPixel = maxKm / pixelsRadius;

		// Draw origin
		var origin = new Ellipse { Width = 10, Height = 10, Fill = Brushes.Lime };
		Canvas.SetLeft(origin, cx - 5);
		Canvas.SetTop(origin, cy - 5);
		MapCanvas.Children.Add(origin);

		void DrawRay(double bearingDeg)
		{
			var (e, n) = LostAircraft.Simulation.Geo.GeoMath.ToEastNorth(bearingDeg, maxKm);
			double x2 = cx + (e / kmPerPixel);
			double y2 = cy - (n / kmPerPixel);

			var line = new System.Windows.Shapes.Line
			{
				X1 = cx,
				Y1 = cy,
				X2 = x2,
				Y2 = y2,
				Stroke = System.Windows.Media.Brushes.DimGray,
				StrokeThickness = 1,
				Opacity = 0.35
			};
			MapCanvas.Children.Add(line);
		}

		DrawRay(sc.IntendedCourseDeg - sc.CourseSigmaDeg);
		DrawRay(sc.IntendedCourseDeg + sc.CourseSigmaDeg);

		// Build heatmap from endpoints (convert to east/north km)
		var points = result.Endpoints.Select(p => ToLocalEastNorthKm(result.Origin, p)).ToList();
		var heat = LostAircraft.Simulation.Engine.HeatmapBuilder.Build(points, cellSizeKm: 5.0);
		DrawHeatmap(heat, cx, cy, kmPerPixel);

		var localPts = points; // list of (eastKm,northKm) from impact points
		var (mE, mN, aKm, bKm, ang) = ComputeConfidenceEllipse(localPts, k: 2.0);

		double centerX = cx + (mE / kmPerPixel);
		double centerY = cy - (mN / kmPerPixel);

		var ellipse = new System.Windows.Shapes.Ellipse
		{
			Width = (aKm * 2) / kmPerPixel,
			Height = (bKm * 2) / kmPerPixel,
			Stroke = System.Windows.Media.Brushes.LightGray,
			StrokeThickness = 1,
			Opacity = 0.6
		};

		Canvas.SetLeft(ellipse, centerX - ellipse.Width / 2);
		Canvas.SetTop(ellipse, centerY - ellipse.Height / 2);

		// rotate around its center
		ellipse.RenderTransform = new System.Windows.Media.RotateTransform(ang * 180.0 / Math.PI, ellipse.Width / 2, ellipse.Height / 2);

		MapCanvas.Children.Add(ellipse);

		// Draw endpoints
		foreach (var p in result.Endpoints)
		{
			// Convert lat/lon delta to local east/north km (approx)
			var (eastKm, northKm) = ToLocalEastNorthKm(result.Origin, p);

			double x = cx + (eastKm / kmPerPixel);
			double y = cy - (northKm / kmPerPixel);

			// Skip off-canvas points
			if (x < -10 || x > w + 10 || y < -10 || y > h + 10) continue;

			var dot = new Ellipse
			{
				Width = 2,
				Height = 2,
				Fill = Brushes.Orange,
				Opacity = 0.55
			};
			Canvas.SetLeft(dot, x);
			Canvas.SetTop(dot, y);
			MapCanvas.Children.Add(dot);
		}

		// Draw a max range ring for quick sanity
		var ring = new Ellipse
		{
			Width = (maxKm / kmPerPixel) * 2,
			Height = (maxKm / kmPerPixel) * 2,
			Stroke = Brushes.Gray,
			StrokeThickness = 1,
			Opacity = 0.25
		};
		Canvas.SetLeft(ring, cx - ring.Width / 2);
		Canvas.SetTop(ring, cy - ring.Height / 2);
		MapCanvas.Children.Add(ring);
	}

	private void DrawHeatmap(LostAircraft.Simulation.Models.HeatmapGrid grid, double cx, double cy, double kmPerPixel)
	{
		if (grid.MaxCount <= 0) return;

		for (int r = 0; r < grid.Rows; r++)
			for (int c = 0; c < grid.Cols; c++)
			{
				int count = grid.Counts[r, c];
				if (count == 0) continue;

				// Normalize 0..1
				double t = (double)count / grid.MaxCount;

				// Map to opacity: emphasize hotspots
				double opacity = 0.05 + 0.55 * Math.Pow(t, 0.6);

				// Cell center in local km
				double cellEast = grid.MinEastKm + (c + 0.5) * grid.CellSizeKm;
				double cellNorth = grid.MinNorthKm + (r + 0.5) * grid.CellSizeKm;

				double x = cx + (cellEast / kmPerPixel);
				double y = cy - (cellNorth / kmPerPixel);

				double sizePx = grid.CellSizeKm / kmPerPixel;

				var rect = new System.Windows.Shapes.Rectangle
				{
					Width = Math.Max(1, sizePx),
					Height = Math.Max(1, sizePx),
					Fill = System.Windows.Media.Brushes.Orange,
					Opacity = opacity,
					IsHitTestVisible = false
				};

				Canvas.SetLeft(rect, x - rect.Width / 2);
				Canvas.SetTop(rect, y - rect.Height / 2);
				MapCanvas.Children.Add(rect);
			}
	}

	private SearchCase _currentCase = new()
	{
		Name = "Demo Case",
		LastKnown = new GeoCoordinate(51.0447, -114.0719),
		CruiseSpeedKmh = 240,
		SpeedSigmaKmh = 20,
		EnduranceHours = 2.0,
		WindSpeedKmh = 30,
		WindBearingDeg = 90,
		WindBearingSigmaDeg = 15
	};

	private static (double eastKm, double northKm) ToLocalEastNorthKm(GeoCoordinate origin, GeoCoordinate p)
	{
		// Reverse of our OffsetKm approximation
		const double kmPerDegLat = 110.574;
		double kmPerDegLon = 111.320 * Math.Cos(origin.Latitude * Math.PI / 180.0);

		double dLat = p.Latitude - origin.Latitude;
		double dLon = p.Longitude - origin.Longitude;

		double north = dLat * kmPerDegLat;
		double east = dLon * kmPerDegLon;
		return (east, north);
	}

	private static (double meanE, double meanN, double a, double b, double angleRad)
	ComputeConfidenceEllipse(IReadOnlyList<(double e, double n)> pts, double k = 2.0)
	{
		// k≈2 gives a rough “~95%” feel for a normal-ish blob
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

		// Eigen decomposition of 2x2 covariance
		double tr = sxx + syy;
		double det = sxx * syy - sxy * sxy;
		double disc = Math.Sqrt(Math.Max(0, tr * tr / 4.0 - det));
		double l1 = tr / 2.0 + disc; // major variance
		double l2 = tr / 2.0 - disc; // minor variance

		// angle of major axis
		double angle = 0.5 * Math.Atan2(2 * sxy, sxx - syy);

		// semi-axes lengths (km)
		double a = k * Math.Sqrt(Math.Max(0, l1));
		double b = k * Math.Sqrt(Math.Max(0, l2));

		return (meanE, meanN, a, b, angle);
	}

}
