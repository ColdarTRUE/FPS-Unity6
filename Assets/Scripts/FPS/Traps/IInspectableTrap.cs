namespace FPS.Systems
{
    public interface IInspectableTrap
    {
        string GetInspectText();
    }

    public enum TrapPlacementSurface
    {
        Floor,
        Wall
    }
}
