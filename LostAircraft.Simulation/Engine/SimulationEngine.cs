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
		var impacts = new List<GeoCoordinate>(settings.ParticleCount);

		for (int i = 0; i < settings.ParticleCount; i++)
		{
			GeoCoordinate pos = sc.LastKnown;

			// Initial heading sampled from corridor
			double heading = GeoMath.NormDeg(SampleNormal(sc.IntendedCourseDeg, sc.CourseSigmaDeg));

			// Decide engine-out ONCE per particle
			bool engineOut = EventHappens(sc.EngineOutProbability);

			// If engine-out happens, pick a step where it occurs; otherwise it occurs at the end (normal)
			int engineOutStep = engineOut ? _rng.Next(0, steps) : steps;

			// Powered flight until engineOutStep
			for (int s = 0; s < engineOutStep; s++)
			{
				double dtHours = settings.TimeStepSeconds / 3600.0;

				// Sample speed
				double speed = Math.Max(0, SampleNormal(sc.CruiseSpeedKmh, sc.SpeedSigmaKmh));
				double aircraftDistKm = speed * dtHours;

				// Wind for this step (toward bearing)
				double windBearingStep = GeoMath.NormDeg(SampleNormal(sc.WindBearingDeg, sc.WindBearingSigmaDeg));
				double windDistKmStep = sc.WindSpeedKmh * dtHours;

				// Convert to east/north
				var (aE, aN) = GeoMath.ToEastNorth(heading, aircraftDistKm);
				var (wE, wN) = GeoMath.ToEastNorth(windBearingStep, windDistKmStep);

				pos = GeoMath.OffsetKm(pos, aE + wE, aN + wN);

				// Heading wander
				heading = GeoMath.NormDeg(heading + SampleNormal(0, sc.HeadingWanderSigmaDeg));
			}

			// Endpoint = where powered flight ended (either end of fuel or engine-out moment)
			endpoints.Add(pos);

			// Now compute impact point:
			// - If engineOut = true -> glide from altitude to ground
			// - If engineOut = false -> "impact" just equals endpoint for now (or later: forced landing logic)
			GeoCoordinate impact = pos;

			if (engineOut)
			{
				// Time to descend from altitude at descent rate
				double glideSeconds = sc.CruiseAltitudeM / sc.DescentRateMS;
				double glideHours = glideSeconds / 3600.0;

				// Glide speed and distance
				double glideSpeedKmh = sc.CruiseSpeedKmh * 0.7;
				double glideDistKm = glideSpeedKmh * glideHours;

				// Wind drift during glide
				double windBearingGlide = GeoMath.NormDeg(SampleNormal(sc.WindBearingDeg, sc.WindBearingSigmaDeg));
				double windDistKmGlide = sc.WindSpeedKmh * glideHours;

				var (gE, gN) = GeoMath.ToEastNorth(heading, glideDistKm);
				var (wE2, wN2) = GeoMath.ToEastNorth(windBearingGlide, windDistKmGlide);

				impact = GeoMath.OffsetKm(pos, gE + wE2, gN + wN2);
			}

			impacts.Add(impact);
		}

		return new SimResult
		{
			Origin = sc.LastKnown,
			Endpoints = endpoints,
			ImpactPoints = impacts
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

	private bool EventHappens(double probability) => _rng.NextDouble() < probability;
}
