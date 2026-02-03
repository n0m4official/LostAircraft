using LostAircraft.Core.Models;

namespace LostAircraft.Simulation.Models;

public sealed class SimResult
{
	public required GeoCoordinate Origin { get; init; }
	public required IReadOnlyList<GeoCoordinate> Endpoints { get; init; }
	public required IReadOnlyList<GeoCoordinate> ImpactPoints { get; init; }

}
