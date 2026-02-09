using LostAircraft.Simulation.Models;

namespace LostAircraft.Simulation.Engine;

public static class HeatmapBuilder
{
	public static HeatmapGrid Build(
		IReadOnlyList<(double eastKm, double northKm)> points,
		double cellSizeKm,
		double paddingKm = 10,
		int blurRadiusCells = 2)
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

		// 1) Bin points into cells
		foreach (var (e, n) in points)
		{
			int c = (int)Math.Floor((e - minE) / cellSizeKm);
			int r = (int)Math.Floor((n - minN) / cellSizeKm);

			if (r < 0 || r >= rows || c < 0 || c >= cols) continue;
			counts[r, c]++;
		}

		// 2) Blur/smooth to look like probability density
		if (blurRadiusCells > 0)
			counts = BlurCounts(counts, blurRadiusCells);

		// 3) Find max after smoothing
		int maxCount = 0;
		for (int r = 0; r < rows; r++)
			for (int c = 0; c < cols; c++)
				if (counts[r, c] > maxCount) maxCount = counts[r, c];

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

	// Simple separable-ish blur using integer weights (fast, good enough)
	// This approximates a gaussian by using a distance-based falloff.
	private static int[,] BlurCounts(int[,] src, int radius)
	{
		int rows = src.GetLength(0);
		int cols = src.GetLength(1);

		var dst = new int[rows, cols];

		// Precompute weights by squared distance
		// weight = max(0, radius^2 - d^2 + 1)
		int r2 = radius * radius;
		var offsets = new List<(int dr, int dc, int w)>();

		for (int dr = -radius; dr <= radius; dr++)
			for (int dc = -radius; dc <= radius; dc++)
			{
				int d2 = dr * dr + dc * dc;
				if (d2 > r2) continue;

				int w = (r2 - d2) + 1;
				offsets.Add((dr, dc, w));
			}

		for (int r = 0; r < rows; r++)
		{
			for (int c = 0; c < cols; c++)
			{
				long sum = 0;
				long wsum = 0;

				foreach (var (dr, dc, w) in offsets)
				{
					int rr = r + dr;
					int cc = c + dc;
					if (rr < 0 || rr >= rows || cc < 0 || cc >= cols) continue;

					sum += (long)src[rr, cc] * w;
					wsum += w;
				}

				// Normalize back into an int grid
				dst[r, c] = wsum > 0 ? (int)Math.Round((double)sum / wsum) : 0;
			}
		}

		return dst;
	}
}
