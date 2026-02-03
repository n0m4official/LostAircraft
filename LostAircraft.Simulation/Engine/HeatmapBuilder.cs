using LostAircraft.Simulation.Models;

namespace LostAircraft.Simulation.Engine;

public static class HeatmapBuilder
{
	public static HeatmapGrid Build(
		IReadOnlyList<(double eastKm, double northKm)> points,
		double cellSizeKm,
		double paddingKm = 10)
	{
		if (points.Count == 0)
		{
			return new HeatmapGrid
			{
				Cols = 1,
				Rows = 1,
				CellSizeKm = cellSizeKm,
				MinEastKm = -cellSizeKm / 2,
				MinNorthKm = -cellSizeKm / 2,
				Counts = new int[1, 1],
				MaxCount = 0
			};
		}

		double minE = points.Min(p => p.eastKm) - paddingKm;
		double maxE = points.Max(p => p.eastKm) + paddingKm;
		double minN = points.Min(p => p.northKm) - paddingKm;
		double maxN = points.Max(p => p.northKm) + paddingKm;

		int cols = Math.Max(1, (int)Math.Ceiling((maxE - minE) / cellSizeKm));
		int rows = Math.Max(1, (int)Math.Ceiling((maxN - minN) / cellSizeKm));

		var counts = new int[rows, cols];
		int maxCount = 0;

		foreach (var (e, n) in points)
		{
			int c = (int)Math.Floor((e - minE) / cellSizeKm);
			int r = (int)Math.Floor((n - minN) / cellSizeKm);

			if (r < 0 || r >= rows || c < 0 || c >= cols) continue;

			int v = ++counts[r, c];
			if (v > maxCount) maxCount = v;
		}

		return new HeatmapGrid
		{
			Cols = cols,
			Rows = rows,
			CellSizeKm = cellSizeKm,
			MinEastKm = minE,
			MinNorthKm = minN,
			Counts = counts,
			MaxCount = maxCount
		};
	}
}
