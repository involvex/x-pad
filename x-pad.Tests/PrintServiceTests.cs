using x_pad.Services;

namespace x_pad.Tests;

public class PrintServiceTests
{
    [Fact]
    public void GetPrinters_returns_list_without_throwing()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var printers = new PrintService().GetPrinters();
        Assert.NotNull(printers);
        Assert.All(printers, name => Assert.False(string.IsNullOrWhiteSpace(name)));
    }
}
