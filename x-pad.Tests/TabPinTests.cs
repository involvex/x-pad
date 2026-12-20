using x_pad.Services;
using x_pad.ViewModels;

namespace x_pad.Tests;

public class TabPinTests
{
    [Fact]
    public void Pinned_Title_Shows_Pin_Prefix_Without_Polluting_BaseTitle()
    {
        var tab = new DocumentViewModel();
        tab.SetUntitled("Untitled 1");

        Assert.Equal("Untitled 1", tab.BaseTitle);
        Assert.Equal("Untitled 1", tab.Title);

        tab.IsPinned = true;

        Assert.Equal("Untitled 1", tab.BaseTitle);
        Assert.StartsWith("📌 ", tab.Title);
    }

    [Fact]
    public void Session_Round_Trips_IsPinned()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xpad-pin-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var sessionPath = Path.Combine(dir, "session.json");
        try
        {
            var service = new SessionService(sessionPath);
            var state = new SessionState
            {
                SelectedIndex = 0,
                Tabs =
                [
                    new SessionTabState { Path = "", Title = "Untitled 1", Text = "hi", IsDirty = true, IsPinned = true },
                    new SessionTabState { Path = "", Title = "Untitled 2", Text = "yo", IsDirty = true, IsPinned = false },
                ]
            };
            service.SaveSession(state);

            var loaded = service.LoadSession();
            Assert.Equal(2, loaded.Tabs.Count);
            Assert.True(loaded.Tabs[0].IsPinned);
            Assert.False(loaded.Tabs[1].IsPinned);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* ignore */ }
        }
    }
}
