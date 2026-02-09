using LostAircraft.Core.Cases;
using LostAircraft.Core.Models;
using LostAircraft.Infrastructure.Persistence;
using LostAircraft.Simulation.Engine;
using LostAircraft.Simulation.Models;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace LostAircraft.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
	public event PropertyChangedEventHandler? PropertyChanged;

	private readonly SimulationEngine _engine = new();
	private readonly CaseRepository _repo = new();

	public SearchCase CurrentCase { get; private set; } = new()
	{
		Name = "Demo Case",
		LastKnown = new GeoCoordinate(51.0447, -114.0719),
		CruiseSpeedKmh = 240,
		SpeedSigmaKmh = 20,
		EnduranceHours = 2.0,
		WindSpeedKmh = 30,
		WindBearingDeg = 90,
		WindBearingSigmaDeg = 15,
		IntendedCourseDeg = 0,
		CourseSigmaDeg = 35,
		HeadingWanderSigmaDeg = 2,
		EngineOutProbability = 0.05,
		CruiseAltitudeM = 2500,
		DescentRateMS = 6
	};

	private SimulationSettings _settings = new() { ParticleCount = 1500, TimeStepSeconds = 60 };
	public SimulationSettings Settings
	{
		get => _settings;
		set { _settings = value; OnPropertyChanged(); }
	}

	private SimResult? _result;
	public SimResult? Result
	{
		get => _result;
		private set { _result = value; OnPropertyChanged(); }
	}

	private HeatmapGrid? _heatmap;
	public HeatmapGrid? Heatmap
	{
		get => _heatmap;
		private set { _heatmap = value; OnPropertyChanged(); }
	}

	private string _status = "Ready.";
	public string Status
	{
		get => _status;
		private set { _status = value; OnPropertyChanged(); }
	}

	private bool _showHeatmap = true;
	public bool ShowHeatmap
	{
		get => _showHeatmap;
		set { _showHeatmap = value; OnPropertyChanged(); }
	}

	private bool _showDots = true;
	public bool ShowDots
	{
		get => _showDots;
		set { _showDots = value; OnPropertyChanged(); }
	}

	public ICommand RunCommand => new RelayCommand(_ =>
	{
		Status = "Running...";
		var r = _engine.Run(CurrentCase, Settings);
		Result = r;

		// Build heatmap from impact points (preferred) else endpoints
		var points = r.ImpactPoints.Count > 0 ? r.ImpactPoints : r.Endpoints;

		var local = points.Select(p => ToLocalEastNorthKm(r.Origin, p)).ToList();
		Heatmap = HeatmapBuilder.Build(local, cellSizeKm: 5.0);

		Status = $"Done. Particles: {Settings.ParticleCount:n0}";
	});

	// (Optional) wire these later using dialogs
	public ICommand SaveCommand => new RelayCommand(_ =>
	{
		// hardcode for now, you can add dialogs later
		_repo.Save("case.json", CurrentCase);
		Status = "Saved case.json";
	});

	public ICommand LoadCommand => new RelayCommand(_ =>
	{
		CurrentCase = _repo.Load("case.json");
		OnPropertyChanged(nameof(CurrentCase));
		Status = "Loaded case.json";
	});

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

	private void OnPropertyChanged([CallerMemberName] string? name = null)
		=> PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
