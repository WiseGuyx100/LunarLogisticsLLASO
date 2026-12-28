namespace LLASO.PlayMode
{
    // For every script that makes or changes something when Play starts. LLASO > Transform to Play Mode calls this on all of them,
    // so the Scene view shows the same thing. Anything new that only exists in Play has to be shown here too:
    //
    //   Transform here = look.Group("My Things");          make it under here, with the same code Play uses. It is never saved
    //   look.Hide(something);                               for what Play switches off
    //   PlaySpot place = look.Spot("My Place", at, turn, draw);     for a place that can be dragged. Play asks PlaySpot.Find for it
    //   look.Mark("Truck", middle, turn, size);             a box of lines, for what only comes later in the game
    //
    // It runs outside Play: no Awake or Start came before it, and things are thrown away with PlayLook.Discard, not Destroy.
    public interface IPlayModeLook
    {
        void ShowInScene(PlayLook look);
    }
}
