namespace FellowshipSim.Desktop;

public sealed class App(MainPage page) : Application
{
    private const double WindowWidth = 1280;
    private const double WindowHeight = 900;

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(page) { Title = "SimFell", Width = WindowWidth, Height = WindowHeight };
}
