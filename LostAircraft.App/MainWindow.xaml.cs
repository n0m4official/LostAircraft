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
		// Example: somewhere near Calgary (adjust whenever)
		var sc = new SearchCase
		{
			Name = "Demo Case",
			LastKnown = new GeoCoordinate(51.0447, -114.0719),
			CruiseSpeedKmh = 240,
			SpeedSigmaKmh = 20,
			EnduranceHours = EnduranceSlider.Value,
			WindSpeedKmh = WindSlider.Value,
			WindBearingDeg = 90,
			WindBearingSigmaDeg = 15
		};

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
}
