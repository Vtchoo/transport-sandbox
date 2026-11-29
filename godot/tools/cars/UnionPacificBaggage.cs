using Godot;
namespace TransportSandbox;

public static class UnionPacificBaggage
{
    public const string Id = "up-streamlined-baggage";
    public static Node3D Build() => UnionPacificPassengerModels.BuildCar(Id, dome: false, baggage: true);
}
