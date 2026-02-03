using System.Text.Json;
using LostAircraft.Core.Cases;

namespace LostAircraft.Infrastructure.Persistence;

public sealed class CaseRepository
{
	private static readonly JsonSerializerOptions Options = new()
	{
		WriteIndented = true
	};

	public void Save(string path, SearchCase sc)
	{
		var json = JsonSerializer.Serialize(sc, Options);
		File.WriteAllText(path, json);
	}

	public SearchCase Load(string path)
	{
		var json = File.ReadAllText(path);
		var sc = JsonSerializer.Deserialize<SearchCase>(json, Options);
		return sc ?? throw new InvalidOperationException("Failed to deserialize case JSON.");
	}
}
