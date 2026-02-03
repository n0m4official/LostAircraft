namespace LostAircraft.Simulation.Models;

public sealed class HeatmapGrid
{
	public required int Cols { get; init; }
	public required int Rows { get; init; }
	public required double CellSizeKm { get; init; }

	// Grid origin in local coordinates (km), relative to LKP (0,0)
	public required double MinEastKm { get; init; }
	public required double MinNorthKm { get; init; }

	// counts[row, col]
	public required int[,] Counts { get; init; }

	public int MaxCount { get; init; }
}
