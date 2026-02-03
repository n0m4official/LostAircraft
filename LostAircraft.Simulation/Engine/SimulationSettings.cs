namespace LostAircraft.Simulation.Engine
{
	public sealed class SimulationSettings
	{
		public int ParticleCount { get; init; } = 1500;
		public double TimeStepSeconds { get; init; } = 60;
	}
}
