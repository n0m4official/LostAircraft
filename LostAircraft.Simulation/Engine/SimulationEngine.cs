using LostAircraft.Core.Cases;
using LostAircraft.Core.Models;
using LostAircraft.Simulation.Geo;
using LostAircraft.Simulation.Models;

namespace LostAircraft.Simulation.Engine;

public sealed class SimulationEngine
{
	private readonly Random _rng = new();

	public SimResult Run(SearchCase sc, SimulationSettings settings)
	{
		int steps = (int)Math.Ceiling(sc.EnduranceHours * 3600.0 / settings.TimeStepSeconds);
		var endpoints = new List<GeoCoordinate>(settings.ParticleCount);

		for (int i = 0; i < settings.ParticleCount; i++)
		{
			GeoCoordinate pos = sc.LastKnown;

			// Randomize initial intended heading (MVP: uniform 0..360)
			double heading = _rng.NextDouble() * 360.0;

			for (int s = 0; s < steps; s++)
			{
				// Sample speed (normal-ish using Box-Muller)
				double speed = Math.Max(0, SampleNormal(sc.CruiseSpeedKmh, sc.SpeedSigmaKmh));

				// Distance traveled this step (km)
				double dtHours = settings.TimeStepSeconds / 3600.0;
				double aircraftDistKm = speed * dtHours;

				// Wind "toward" bearing (also randomized a bit)
				double windBearing = GeoMath.NormDeg(SampleNormal(sc.WindBearingDeg, sc.WindBearingSigmaDeg));
				double windDistKm = sc.WindSpeedKmh * dtHours;

				// Convert to east/north
				var (aE, aN) = GeoMath.ToEastNorth(heading, aircraftDistKm);
				var (wE, wN) = GeoMath.ToEastNorth(windBearing, windDistKm);

				pos = GeoMath.OffsetKm(pos, aE + wE, aN + wN);

				// Optional: tiny random walk in heading per step (keeps paths organic)
				heading = GeoMath.NormDeg(heading + SampleNormal(0, 2.0));
			}

			endpoints.Add(pos);
		}

		return new SimResult
		{
			Origin = sc.LastKnown,
			Endpoints = endpoints
		};
	}

	private double SampleNormal(double mean, double sigma)
	{
		// Box-Muller transform
		double u1 = 1.0 - _rng.NextDouble();
		double u2 = 1.0 - _rng.NextDouble();
		double z0 = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
		return mean + z0 * sigma;
	}
}
