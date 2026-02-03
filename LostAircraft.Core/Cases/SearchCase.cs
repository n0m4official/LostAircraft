using LostAircraft.Core.Models;
using System.Runtime.CompilerServices;

namespace LostAircraft.Core.Cases
{
	public sealed class SearchCase
	{
		public string Name { get; set; } = "Untitled Case";

		// Last known coordinates of the lost aircraft
		public GeoCoordinate LastKnown { get; set; }

		// Aircraft motion
		public double CruiseSpeedKmh { get; set; } = 240; // simple default
		public double SpeedSigmaKmh { get; set; } = 20; // speed randomness
		public double EnduranceHours { get; set; } = 2.0; // how long it can fly

		// Wind (constant for simplicity)
		public double WindSpeedKmh { get; set; } = 30;
		public double WindBearingDeg { get; set; } = 90; // 90 east (blowing toward)
		public double WindBearingSigmaDeg { get; set; } = 15; // wind direction randomness
	}
}
