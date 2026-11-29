using Godot;
namespace TransportSandbox;

public static class UnionPacificCoach
{
    public const string Id = "up-streamlined-coach";
    public static Node3D Build() => UnionPacificPassengerModels.BuildCar(Id, dome: false, baggage: false);
}
