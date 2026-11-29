using Godot;
namespace TransportSandbox;

public static class UnionPacificDome
{
    public const string Id = "up-dome-coach";
    public static Node3D Build() => UnionPacificPassengerModels.BuildCar(Id, dome: true, baggage: false);
}
