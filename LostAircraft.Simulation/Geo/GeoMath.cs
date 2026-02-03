using LostAircraft.Core.Models;

namespace LostAircraft.Simulation.Geo
{
	public static class GeoMath
	{
		public static GeoCoordinate OffsetKm(GeoCoordinate origin, double eastKm, double northKm)
		{
			const double kmPerDegLat = 110.574;
			double kmPerDegLon = 111.320 * Math.Cos(origin.Latitude * Math.PI / 180);

			double dLat = northKm / kmPerDegLat;
			double dLon = eastKm / kmPerDegLon;

			return new GeoCoordinate(origin.Latitude + dLat, origin.Longitude + dLon);
		}

		public static (double eastKm, double northKm) ToEastNorth(double bearingDeg, double distanceKm)
		{
			double rad = bearingDeg * Math.PI / 180;
			double north = Math.Cos(rad) * distanceKm;
			double east = Math.Sin(rad) * distanceKm;
			return (east, north);
		}

		public static double NormDeg(double deg)
		{
			deg %= 360.0;
			if (deg < 0)
			{
				deg += 360.0;
			}
			return deg;
		}
	}
}
