namespace TransportSandbox;

/// <summary>World settings and immutable seeded terrain snapshot.</summary>
public sealed class TerrainGenerator
{
    public WorldSettings Settings
    {
        get;
    }
    public TerrainBackend Backend
    {
        get;
    }
    public string SeedText => Settings.Seed;
    public double SeaLevel => Settings.SeaLevel;
    public uint Seed => Sampler.Seed;
    public Terrain.TerrainSampler Sampler
    {
        get;
    }
    public TerrainGenerator(WorldSettings? settings = null)
    {
        Settings = settings ?? new();
        Sampler = new(Settings.Seed, Settings.MountainHeight, Settings.HorizontalScale, Settings.SeaLevel);
        Backend = new();
        Backend.Configure(Settings.Seed, Settings.MountainHeight, Settings.HorizontalScale, Settings.SeaLevel);
    }
    public Terrain.EarthworkField? Earthworks
    {
        get; set;
    }
    public WorldSpace Space = new();
    public double Height(double x, double z) => HeightWorld(x + Space.Origin.X, z + Space.Origin.Z);
    public double HeightWorld(double x, double z)
    {
        double natural = Sampler.Height(x, z);
        return Earthworks?.Height(x, z, natural) ?? natural;
    }
}

public sealed record WorldSettings(string Seed = "the-long-way-home", double MountainHeight = 400,
    double HorizontalScale = 2, double SeaLevel = 0, string Physics = "ho", string CargoHandling = "finite", bool Christmas = false);
