public interface IComputerLinkRobot
{
    void TakeControl();
    bool IsControlled { get; }
}