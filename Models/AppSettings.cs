namespace D8_Demo.Models;

public class AppSettings
{
    public int SleepTime { get; set; } = 500;
    public bool Sound { get; set; }
    public string? BackgroundThemeId { get; set; }

    public void Reset()
    {
        SleepTime = 500;
        Sound = false;
        BackgroundThemeId = null;
    }
}
